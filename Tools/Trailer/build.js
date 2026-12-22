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
const FPS = 30;

// Narration: trim silence, warm it up, and time-compress only as much as needed to fit.
const trim = 'silenceremove=start_periods=1:start_threshold=-45dB,areverse,silenceremove=start_periods=1:start_threshold=-45dB,areverse';
const trimmed = JSON.parse(fs.readFileSync(path.join(__dirname, 'lines.json'), 'utf8')).map((_, i) => { const o = `${TMP}/v${i}.wav`; ff('-i', `${voiceDir}/${String(i).padStart(2, '0')}.wav`, '-af', trim, '-ar', '48000', '-ac', '1', o); return o; });
const raw = trimmed.map(dur);
// Every scene lasts as long as its line plus "hold" seconds of picture. "silent" scenes have no line, only their hold.
const LEAD = 0.3, TAIL = 0.35;
const voice = trimmed.map((f, i) => { const o = `${TMP}/voice${i}.wav`; ff('-i', f, '-af', 'asetrate=48000*0.94,aresample=48000,highpass=f=65,bass=g=4:f=130,acompressor=threshold=-20dB:ratio=3:makeup=2,aecho=0.9:0.5:45|90:0.12|0.07', o); return o; });
let spoken = 0;
const lineOf = scenes.map((s) => (s.silent ? -1 : spoken++));
const spokenFor = lineOf.map((v) => (v < 0 ? 0 : LEAD + raw[v] / 0.94 + TAIL)); // the voice is slowed and deepened by 6%
if (spoken !== voice.length) throw new Error(`${voice.length} lines for ${spoken} speaking scenes`);

// Scene boundaries snapped to whole frames.
const frameAt = [0];
scenes.forEach((s, i) => frameAt.push(frameAt[i] + Math.round((spokenFor[i] + (s.hold || 0)) * FPS)));
const TOTAL = frameAt[scenes.length] / FPS;

const marks = {};
for (const s of new Set(scenes.flatMap((x) => (x.clips || []).map((c) => c.src)))) {
  marks[s] = {};
  for (const m of fs.readFileSync(`${RAW}/${s}.log`, 'utf8').matchAll(/MARK (\S+) (\d+)/g)) marks[s][m[1]] = +m[2];
}

// The narration makes promises, so refuse footage where balance changes broke them.
for (const [shot, expected] of [
  ['conquest', 'finished=True winner=Entente reason=Trench Sectors Captured'],
  ['conquest', 'metz owner=Entente'],
  ['conquest', 'campaign winner=Entente'],
]) {
  const log = fs.readFileSync(`${RAW}/${shot}.log`, 'utf8');
  if (!log.includes(expected)) throw new Error(`shot '${shot}' needs "${expected}" but got:\n${log.split('\n').filter((l) => /winner=|owner=/.test(l)).join('\n')}\nAdjust its armies or plan in Scripts/App/Trailer*.cs`);
}

const esc = (t) => t.replace(/\\/g, '\\\\').replace(/'/g, '\u2019').replace(/:/g, '\\:').replace(/,/g, '\\,');
const fadeA = (a, b) => `alpha='min(1,max(0,min((t-${a})/0.25,(${b}-t)/0.25)))'`;
// Names sit in the lower left, clear of the subject; "hud" labels go in a box under the game's top bar.
const label = (t, a, b, hud) => hud
  ? `drawtext=fontfile=font.ttf:text='${esc(t)}':fontsize=44:fontcolor=0xF3DFAE:x=(w-tw)/2:y=150:box=1:boxcolor=0x0A0C12@0.72:boxborderw=18:${fadeA(a, b)}`
  : `drawtext=fontfile=font.ttf:text='${esc(t)}':fontsize=54:fontcolor=0xF3DFAE:shadowcolor=black@0.9:shadowx=3:shadowy=3:x=110:y=h-170:${fadeA(a, b)}`;
const GRADE = 'eq=contrast=1.06:saturation=1.08,vignette=PI/7';
// Cinematic takes get a cold dusk grade; takes with the interface stay close to what the player sees.
const DUSK = 'eq=gamma=1.32:contrast=1.15:saturation=1.3,colorbalance=rs=-.05:bs=.07:rh=.06:bh=-.05', PLAY = 'eq=gamma=1.6:contrast=1.08:saturation=1.2';
const look = (c) => (/entente|central|destruction/.test(c.src) || /^sector/.test(c.mark) ? [DUSK] : /^(plan|advance)/.test(c.mark) ? [PLAY] : []);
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
    const speed = c.speed || 1, d = f / FPS, o = `${TMP}/s${i}_${k}.mkv`;
    const ss = mark / FPS + (c.until ? -d * speed : c.off || 0); // "until" ends the clip exactly at its mark
    const next = Math.min(...Object.values(marks[c.src]).filter((m) => m > mark)) / FPS; // the take ends where the next one starts
    if (!c.until && ss + d * speed > next + 0.01) throw new Error(`clip ${c.src}/${c.mark} runs ${(ss + d * speed - next).toFixed(2)}s into the next take; lower its "w", "off" or the scene's "hold"`);
    if (ss + d * speed > dur(`${RAW}/${c.src}.avi`)) throw new Error(`clip ${c.src}/${c.mark} runs past the end of its footage`);
    const vf = ['scale=1920:1080', ...(speed === 1 ? [] : [`setpts=PTS/${speed}`]), ...look(c), GRADE];
    if (c.label) vf.push(label(c.label, 0.25, d - 0.1, c.hud));
    if (k === 0) vf.push('fade=t=in:st=0:d=0.15');
    ff('-ss', ss.toFixed(4), '-i', `${RAW}/${c.src}.avi`, '-vf', vf.join(','), '-af', `${speed === 1 ? '' : `atempo=${speed},`}afade=t=in:d=0.05,afade=t=out:st=${(d - 0.08).toFixed(3)}:d=0.08,apad`, '-frames:v', String(f), '-t', String(d), ...ENC, o);
    parts.push(o);
  });
});
fs.writeFileSync(`${TMP}/list.txt`, parts.map((p) => `file '${p.replace(/\\/g, '/')}'`).join('\n'));
ff('-f', 'concat', '-safe', '0', '-i', `${TMP}/list.txt`, '-c', 'copy', `${TMP}/picture.mkv`);

const at = (i) => frameAt[i] / FPS, n = scenes.length - 1;
const cues = (name) => scenes.map((s, i) => (s.cue === name ? at(i) : -1)).filter((t) => t >= 0);
const [drumsIn, whistle, drumsOut] = [cues('drumsIn')[0], cues('whistle'), cues('drumsOut')[0]];
const timeline = { total: TOTAL, music: { drumsIn, drumsFull: whistle[0], drumsOut, final: at(n), whistles: whistle, hits: [2.05, drumsIn, whistle[0] + 0.9, ...cues('hit')] } };
fs.writeFileSync('timeline.json', JSON.stringify(timeline, null, 1));
execFileSync('node', [path.join(__dirname, 'score.js'), 'timeline.json', `${TMP}/score.wav`], { stdio: 'inherit' });

// Mix: narration on top, music and battle sound ducked underneath it.
const inputs = ['-i', `${TMP}/picture.mkv`, '-i', `${TMP}/score.wav`, ...voice.flatMap((v) => ['-i', v])];
const vo = voice.map((_, i) => `[${i + 2}:a]aresample=48000,adelay=${Math.round((at(lineOf.indexOf(i)) + (i === voice.length - 1 ? 0.5 : LEAD)) * 1000)}:all=1[v${i}]`).join(';');
ff(...inputs, '-filter_complex',
  `${vo};${voice.map((_, i) => `[v${i}]`).join('')}amix=inputs=${voice.length}:normalize=0,volume=2.1,apad,atrim=0:${TOTAL},asplit=2[vo][key];` +
  `[0:a]volume=0.32[game];[1:a]aresample=48000,volume=0.55[mus];[game][mus]amix=inputs=2:normalize=0[bed];` +
  `[bed][key]sidechaincompress=threshold=0.03:ratio=7:attack=20:release=350,asplit=2[duck][stemB];` +
  `[vo]pan=stereo|c0=c0|c1=c0,asplit=2[vos][stemV];[duck][vos]amix=inputs=2:normalize=0,loudnorm=I=-15:TP=-1.5:LRA=11,afade=t=out:st=${TOTAL - 0.8}:d=0.8[a]`,
  '-map', '0:v', '-map', '[a]', '-c:v', 'libx264', '-crf', '23', '-preset', 'slow', '-pix_fmt', 'yuv420p', '-c:a', 'aac', '-b:a', '192k', '-ar', '48000', '-t', String(TOTAL), '-movflags', '+faststart', outFile,
  '-map', '[stemV]', '-t', String(TOTAL), `${TMP}/stemV.wav`, '-map', '[stemB]', '-t', String(TOTAL), `${TMP}/stemB.wav`);
console.log(`done ${outFile} ${dur(outFile)}s`);
console.log('scene starts', frameAt.map((f) => (f / FPS).toFixed(2)).join(' '));
