// Cuts the trailer to the narration. Usage: node build.js <voiceDir> <out.mp4> (normally run by reshoot.ps1)
const { execFileSync } = require('child_process');
const fs = require('fs');
const path = require('path');
const [voiceDir, outFile] = process.argv.slice(2).map((p) => path.resolve(p));
const ROOT = path.resolve(__dirname, '../..'), WORK = path.join(ROOT, 'artifacts/trailer');
const RAW = path.join(WORK, 'raw'), TMP = path.join(WORK, 'tmp');
const ART = path.join(ROOT, 'ui/textures/title_backdrop_1914.png');
fs.mkdirSync(TMP, { recursive: true });
process.chdir(WORK); // drawtext needs a font path without a drive colon
fs.copyFileSync(path.join(process.env.WINDIR || 'C:/Windows', 'Fonts/georgiab.ttf'), 'font.ttf');
const ff = (...a) => execFileSync('ffmpeg', ['-v', 'error', '-y', ...a], { stdio: ['ignore', 'inherit', 'inherit'] });
const dur = (f) => parseFloat(execFileSync('ffprobe', ['-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', f]).toString());

const scenes = JSON.parse(fs.readFileSync(path.join(__dirname, 'scenes.json'), 'utf8'));
// A scene's "hold" is extra seconds on screen after its narration; holds lengthen the trailer instead of rushing the rest.
const hold = scenes.map((s) => s.hold || 0), HOLDS = hold.reduce((a, b) => a + b, 0);
const BASE = 60, TOTAL = BASE + HOLDS, OUTRO = 3.4, FPS = 30;

// Narration: trim silence, warm it up, and time-compress only as much as needed to fit.
const trim = 'silenceremove=start_periods=1:start_threshold=-45dB,areverse,silenceremove=start_periods=1:start_threshold=-45dB,areverse';
const trimmed = scenes.map((_, i) => { const o = `${TMP}/v${i}.wav`; ff('-i', `${voiceDir}/${String(i).padStart(2, '0')}.wav`, '-af', trim, '-ar', '48000', '-ac', '1', o); return o; });
const raw = trimmed.map(dur);
const LEAD = 0.3, MIN_TAIL = 0.25, body = BASE - OUTRO;
const n = scenes.length - 1; // the last line plays over the logo
const speech = raw.slice(0, n).reduce((a, b) => a + b, 0);
const tempo = Math.max(1, speech / (body - n * (LEAD + MIN_TAIL)));
const tail = (body - speech / tempo) / n - LEAD;
console.log(`tempo ${tempo.toFixed(3)} tail ${tail.toFixed(2)}s`);
const voice = trimmed.map((f, i) => { const o = `${TMP}/voice${i}.wav`; ff('-i', f, '-af', `atempo=${tempo.toFixed(4)},highpass=f=70,bass=g=4:f=130,acompressor=threshold=-20dB:ratio=3:makeup=2,aecho=0.9:0.5:45|90:0.12|0.07`, o); return o; });

// Scene boundaries snapped to whole frames.
const starts = [0];
for (let i = 0; i < n; i++) starts.push(starts[i] + LEAD + raw[i] / tempo + tail + hold[i]);
starts[n] = TOTAL - OUTRO;
const frameAt = starts.map((s) => Math.round(s * FPS)).concat(TOTAL * FPS);

const marks = {};
for (const s of new Set(scenes.flatMap((x) => (x.clips || []).map((c) => c.src)))) {
  marks[s] = {};
  for (const m of fs.readFileSync(`${RAW}/${s}.log`, 'utf8').matchAll(/MARK (\S+) (\d+)/g)) marks[s][m[1]] = +m[2];
}

// The narration makes promises, so refuse footage where balance changes broke them.
for (const [shot, expected] of [
  ['central', 'finished=True winner=CentralPowers'],
  ['defeat', 'finished=True winner=CentralPowers'],
  ['conquest', 'finished=True winner=Entente reason=Trench Sectors Captured'],
  ['conquest', 'metz owner=Entente'],
  ['conquest', 'campaign winner=Entente'],
]) {
  const log = fs.readFileSync(`${RAW}/${shot}.log`, 'utf8');
  if (!log.includes(expected)) throw new Error(`shot '${shot}' needs "${expected}" but got:\n${log.split('\n').filter((l) => /winner=|owner=/.test(l)).join('\n')}\nAdjust its armies or plan in Scripts/App/Trailer*.cs`);
}

const esc = (t) => t.replace(/\\/g, '\\\\').replace(/'/g, '\u2019').replace(/:/g, '\\:').replace(/,/g, '\\,');
const fadeA = (a, b) => `alpha='min(1,max(0,min((t-${a})/0.25,(${b}-t)/0.25)))'`;
const label = (t, a, b, size = 50, y = 165, color = '0xF3DFAE') =>
  `drawtext=fontfile=font.ttf:text='${esc(t)}':fontsize=${size}:fontcolor=${color}:x=(w-tw)/2:y=${y}:box=1:boxcolor=0x0A0C12@0.72:boxborderw=20:${fadeA(a, b)}`;
const GRADE = 'eq=contrast=1.06:saturation=1.08,vignette=PI/7';
const ENC = ['-c:v', 'libx264', '-crf', '14', '-preset', 'fast', '-pix_fmt', 'yuv420p', '-r', String(FPS), '-c:a', 'pcm_s16le', '-ar', '48000', '-ac', '2'];

const parts = [];
scenes.forEach((sc, i) => {
  const frames = frameAt[i + 1] - frameAt[i], len = frames / FPS;
  if (sc.art) {
    const o = `${TMP}/s${i}.mkv`;
    const zoom = sc.art === 'open' ? `1.02+0.16*on/${frames}` : `1.18-0.10*on/${frames}`;
    const flash = sc.art === 'open' ? ",eq=brightness='0.30*(between(t,2.05,2.12)+0.6*between(t,2.22,2.27)+0.8*between(t,4.0,4.06))':eval=frame" : '';
    const text = sc.texts.map((t) => `drawtext=fontfile=font.ttf:text='${esc(t.text)}':fontsize=${t.size}:fontcolor=${t.color}:shadowcolor=black@0.9:shadowx=4:shadowy=4:x=(w-tw)/2:y=${t.y}:${fadeA(t.from * len, (t.to ?? 2) * len)}`).join(',');
    const end = sc.art === 'close' ? `,fade=t=out:st=${len - 0.7}:d=0.7` : ',fade=t=in:st=0:d=0.8';
    ff('-loop', '1', '-i', ART, '-f', 'lavfi', '-i', 'anullsrc=r=48000:cl=stereo', '-filter_complex',
      `[0:v]scale=5376:3024,zoompan=z='${zoom}':x='iw/2-(iw/zoom/2)':y='(ih-ih/zoom)*0.3':d=${frames}:s=1920x1080:fps=${FPS}${flash},${text}${end}[v]`,
      '-map', '[v]', '-map', '1:a', '-frames:v', String(frames), '-t', String(len), ...ENC, o);
    parts.push(o);
    return;
  }
  const w = sc.clips.reduce((a, c) => a + (c.w || 1), 0);
  let used = 0, acc = 0;
  sc.clips.forEach((c, k) => {
    acc += c.w || 1;
    const upto = k === sc.clips.length - 1 ? frames : Math.round(frames * acc / w);
    const f = upto - used; used = upto;
    const mark = marks[c.src][c.mark];
    if (mark === undefined) throw new Error(`no mark ${c.src}/${c.mark}`);
    const d = f / FPS, o = `${TMP}/s${i}_${k}.mkv`;
    const ss = mark / FPS + (c.until ? -d : c.off || 0); // "until" ends the clip exactly at its mark
    if (ss + d > dur(`${RAW}/${c.src}.avi`)) throw new Error(`clip ${c.src}/${c.mark} runs past the end of its footage`);
    const vf = ['scale=1920:1080', ...((/entente|central|defeat/.test(c.src) || /^(plan|advance|sector)/.test(c.mark)) ? ['eq=gamma=1.6:contrast=1.08:saturation=1.2'] : []), GRADE];
    if (c.label) vf.push(label(c.label, 0.1, d + 1, c.size));
    if (k === 0) vf.push('fade=t=in:st=0:d=0.15');
    ff('-ss', ss.toFixed(4), '-i', `${RAW}/${c.src}.avi`, '-vf', vf.join(','), '-af', `afade=t=in:d=0.05,afade=t=out:st=${(d - 0.08).toFixed(3)}:d=0.08,apad`, '-frames:v', String(f), '-t', String(d), ...ENC, o);
    parts.push(o);
  });
});
fs.writeFileSync(`${TMP}/list.txt`, parts.map((p) => `file '${p.replace(/\\/g, '/')}'`).join('\n'));
ff('-f', 'concat', '-safe', '0', '-i', `${TMP}/list.txt`, '-c', 'copy', `${TMP}/picture.mkv`);

const at = (i) => frameAt[i] / FPS;
const timeline = { total: TOTAL, music: { drumsIn: at(1), drumsFull: at(4), drumsOut: at(n), final: at(n), hits: [2.05, at(1), at(4), at(6), at(8), at(n)] } };
fs.writeFileSync('timeline.json', JSON.stringify(timeline, null, 1));
execFileSync('node', [path.join(__dirname, 'score.js'), 'timeline.json', `${TMP}/score.wav`], { stdio: 'inherit' });

// Mix: narration on top, music and battle sound ducked underneath it.
const inputs = ['-i', `${TMP}/picture.mkv`, '-i', `${TMP}/score.wav`, ...voice.flatMap((v) => ['-i', v])];
const vo = voice.map((_, i) => `[${i + 2}:a]aresample=48000,adelay=${Math.round((at(i) + (i === n ? 0.5 : LEAD)) * 1000)}:all=1[v${i}]`).join(';');
ff(...inputs, '-filter_complex',
  `${vo};${voice.map((_, i) => `[v${i}]`).join('')}amix=inputs=${voice.length}:normalize=0,volume=2.1,apad,atrim=0:${TOTAL},asplit=2[vo][key];` +
  `[0:a]volume=0.32[game];[1:a]aresample=48000,volume=0.55[mus];[game][mus]amix=inputs=2:normalize=0[bed];` +
  `[bed][key]sidechaincompress=threshold=0.03:ratio=7:attack=20:release=350,asplit=2[duck][stemB];` +
  `[vo]pan=stereo|c0=c0|c1=c0,asplit=2[vos][stemV];[duck][vos]amix=inputs=2:normalize=0,loudnorm=I=-15:TP=-1.5:LRA=11,afade=t=out:st=${TOTAL - 0.8}:d=0.8[a]`,
  '-map', '0:v', '-map', '[a]', '-c:v', 'libx264', '-crf', '23', '-preset', 'slow', '-pix_fmt', 'yuv420p', '-c:a', 'aac', '-b:a', '192k', '-ar', '48000', '-t', String(TOTAL), '-movflags', '+faststart', outFile,
  '-map', '[stemV]', '-t', String(TOTAL), `${TMP}/stemV.wav`, '-map', '[stemB]', '-t', String(TOTAL), `${TMP}/stemB.wav`);
console.log(`done ${outFile} ${dur(outFile)}s`);
console.log('scene starts', frameAt.map((f) => (f / FPS).toFixed(2)).join(' '));
