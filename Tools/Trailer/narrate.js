// Records lines.json (or another list of lines) with Piper: node narrate.js <piper.exe> <voice.onnx> <outDir> [lines.json] [lengthScale]
// Newer voices treat paired vowels (the "eye" in "nineteen") as one sound, which piper.exe cannot read.
// So: let Piper turn the text into phonemes, merge the pairs, then have it speak the phonemes directly.
const fs = require('fs');
const path = require('path');
const { spawnSync } = require('child_process');
const [, , PIPER, MODEL, OUT, LINES = path.join(__dirname, 'lines.json'), LENGTH_SCALE = '1.05'] = process.argv;
const SENTENCE_GAP = 0.42;

const lines = JSON.parse(fs.readFileSync(LINES, 'utf8'));
const config = JSON.parse(fs.readFileSync(`${MODEL}.json`, 'utf8'));
const rate = config.audio.sample_rate;
const tmp = path.join(OUT, 'phonemes');
fs.mkdirSync(tmp, { recursive: true });

// Give each paired vowel a private single-character stand-in.
const single = {}, readable = {}, pairs = [];
for (const [symbol, ids] of Object.entries(config.phoneme_id_map)) {
  if ([...symbol].length === 1) { single[symbol] = readable[symbol] = ids; continue; }
  const stand = String.fromCodePoint(0xe000 + pairs.length);
  pairs.push([symbol, stand]);
  single[stand] = ids;
}

function piper(name, overrides, input, extra) {
  const cfg = path.join(tmp, `${name}.json`);
  fs.writeFileSync(cfg, JSON.stringify({ ...config, ...overrides }));
  const r = spawnSync(PIPER, ['--model', MODEL, '--config', cfg, '--length_scale', LENGTH_SCALE, ...extra], { input, encoding: 'utf8', maxBuffer: 1 << 26 });
  if (r.status !== 0) throw new Error(`Piper failed (${r.status ?? r.error}): ${r.stderr}`);
  return r.stderr;
}

function samples(file) {
  const b = fs.readFileSync(file);
  for (let p = 12; p < b.length;) {
    const size = b.readUInt32LE(p + 4);
    if (b.toString('latin1', p, p + 4) === 'data') return b.subarray(p + 8, p + 8 + size);
    p += 8 + size + (size % 2);
  }
  throw new Error(`no audio in ${file}`);
}

const jobs = [];
lines.forEach((line, i) => {
  const log = piper('text', { phoneme_id_map: readable }, `${line}\n`, ['--debug', '--output_file', path.join(tmp, 'discard.wav')]);
  const sentences = [...log.matchAll(/phoneme\(s\) to ids: (.+)/g)].map((m) => m[1].trim());
  if (!sentences.length) throw new Error(`Piper gave no phonemes for line ${i}`);
  sentences.forEach((s, j) => {
    for (const [symbol, stand] of pairs) s = s.split(symbol).join(stand);
    const unknown = [...s].filter((c) => !single[c]);
    if (unknown.length) throw new Error(`voice cannot say "${unknown.join(' ')}" in line ${i}`);
    jobs.push({ line: i, text: s, output_file: path.join(tmp, `${i}_${j}.wav`) });
  });
});
piper('phonemes', { phoneme_type: 'text', phoneme_id_map: single }, jobs.map((j) => JSON.stringify({ text: j.text, output_file: j.output_file })).join('\n') + '\n', ['--json-input', '--sentence_silence', '0']);

const gap = Buffer.alloc(Math.round(rate * SENTENCE_GAP) * 2);
lines.forEach((_, i) => {
  const parts = jobs.filter((j) => j.line === i).flatMap((j, n) => (n ? [gap, samples(j.output_file)] : [samples(j.output_file)]));
  const pcm = Buffer.concat(parts);
  const h = Buffer.alloc(44);
  h.write('RIFF', 0); h.writeUInt32LE(36 + pcm.length, 4); h.write('WAVEfmt ', 8);
  h.writeUInt32LE(16, 16); h.writeUInt16LE(1, 20); h.writeUInt16LE(1, 22);
  h.writeUInt32LE(rate, 24); h.writeUInt32LE(rate * 2, 28); h.writeUInt16LE(2, 32); h.writeUInt16LE(16, 34);
  h.write('data', 36); h.writeUInt32LE(pcm.length, 40);
  fs.writeFileSync(path.join(OUT, `${String(i).padStart(2, '0')}.wav`), Buffer.concat([h, pcm]));
});
console.log(`Narrated ${lines.length} lines`);
