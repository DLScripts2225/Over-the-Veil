// Original synthesized trailer score: drone, war drums, brass-like swells, hits and risers.
// Usage: node score.js timeline.json out.wav
const fs = require('fs');
const [, , timelinePath, outPath] = process.argv;
const tl = JSON.parse(fs.readFileSync(timelinePath, 'utf8'));
const SR = 48000, N = Math.round(tl.total * SR);
const L = new Float32Array(N), R = new Float32Array(N);
let seed = 1914;
const rnd = () => ((seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296) * 2 - 1;

function add(t0, dur, fn, pan = 0) {
  const s = Math.round(t0 * SR), n = Math.round(dur * SR);
  const gl = Math.cos((pan + 1) * Math.PI / 4) * 1.414, gr = Math.sin((pan + 1) * Math.PI / 4) * 1.414;
  for (let i = 0; i < n; i++) {
    const k = s + i;
    if (k < 0 || k >= N) continue;
    const v = fn(i / SR, i / n);
    L[k] += v * gl; R[k] += v * gr;
  }
}
const TAU = 2 * Math.PI;

function drum(t, gain, pan = 0) { // deep taiko-style hit
  let lp = 0;
  add(t, 0.9, (x) => {
    const f = 46 + 70 * Math.exp(-x * 28);
    lp += 0.12 * (rnd() - lp);
    return gain * (Math.sin(TAU * f * x) * Math.exp(-x * 5.5) + lp * 1.6 * Math.exp(-x * 30));
  }, pan);
}
function boom(t, gain) { // cinematic impact with long tail
  let lp = 0, phase = 0;
  add(t, 3.2, (x) => {
    phase += TAU * (30 + 50 * Math.exp(-x * 6)) / SR;
    lp += 0.04 * (rnd() - lp);
    return gain * (Math.sin(phase) * Math.exp(-x * 1.6) + lp * 2.2 * Math.exp(-x * 2.4));
  });
}
function riser(tEnd, dur, gain) { // filtered-noise swell that cuts on the hit
  let lp = 0, hp = 0;
  add(tEnd - dur, dur, (x, p) => {
    const a = 0.02 + 0.4 * p * p;
    lp += a * (rnd() - lp); hp += 0.01 * (lp - hp);
    return gain * (lp - hp) * p * p * p;
  });
}
function brass(t, dur, freq, gain, pan = 0) { // detuned saws through a swelling low-pass
  const det = [0.994, 1, 1.0065], ph = [0, 0.3, 0.7];
  let l1 = 0, l2 = 0;
  add(t, dur, (x, p) => {
    let s = 0;
    for (let k = 0; k < 3; k++) { ph[k] = (ph[k] + freq * det[k] / SR) % 1; s += 2 * ph[k] - 1; }
    const env = Math.min(1, x / 0.25) * Math.pow(1 - p, 0.7);
    const a = 0.015 + 0.09 * env;
    l1 += a * (s / 3 - l1); l2 += a * (l1 - l2);
    return gain * l2 * env;
  }, pan);
}

function whistle(t, gain) { // officer's trench whistle: two close tones with a rolling pea
  let a = 0, b = 0;
  add(t, 1.15, (x, p) => {
    const bend = 1 - 0.05 * Math.exp(-x * 18), trill = 0.65 + 0.35 * Math.sin(TAU * 34 * x);
    a += TAU * 2350 * bend / SR; b += TAU * 2510 * bend / SR;
    return gain * (Math.sin(a) + 0.7 * Math.sin(b) + 0.15 * rnd()) * trill * Math.min(1, x / 0.03) * Math.min(1, (1 - p) / 0.12);
  }, 0.15);
}

// Drone bed in D minor, breathing slowly.
for (const [f, g, pan] of [[36.7, 0.16, 0], [73.4, 0.08, -0.4], [110, 0.045, 0.4], [146.8, 0.02, 0]])
  add(0, tl.total, (x, p) => g * (Math.sin(TAU * f * x) + 0.4 * Math.sin(TAU * f * 1.004 * x))
    * (0.7 + 0.3 * Math.sin(TAU * 0.07 * x + pan)) * Math.min(1, x / 2) * Math.min(1, (1 - p) * tl.total / 1.5), pan);

// War drums build from the first battle to the finale (100 BPM).
const beat = 0.6, { drumsIn, drumsFull, drumsOut } = tl.music;
for (let t = drumsIn, b = 0; t < drumsOut; t += beat / 2, b++) {
  const full = t >= drumsFull, step = b % 8;
  if (step === 0) drum(t, full ? 0.55 : 0.42);
  else if (step === 3 || step === 6) drum(t, full ? 0.36 : 0.2, step === 3 ? -0.35 : 0.35);
  else if (full && step % 2) drum(t, 0.13, step === 1 ? 0.5 : -0.5);
}
// Minor progression: Dm - Bb - Gm - A, two bars each.
const chords = [[73.4, 110, 146.8, 174.6], [58.3, 116.5, 146.8, 174.6], [49, 98, 146.8, 196], [55, 110, 138.6, 164.8]];
for (let t = drumsIn, c = 0; t < drumsOut - 0.5; t += beat * 8, c++) {
  const g = t >= drumsFull ? 0.34 : 0.2, dur = Math.min(beat * 8.2, tl.total - t);
  chords[c % 4].forEach((f, k) => brass(t, dur, f, g * (k === 0 ? 1.2 : 0.7), (k - 1.5) * 0.4));
}
for (const t of tl.music.hits) { boom(t, 0.6); riser(t, 1.3, 0.5); }
for (const t of tl.music.whistles || []) whistle(t, 0.16);
chords[0].forEach((f, k) => brass(tl.music.final, tl.total - tl.music.final, f, 0.5, (k - 1.5) * 0.4));

// Soft clip and write 16-bit stereo.
let peak = 0;
for (let i = 0; i < N; i++) { L[i] = Math.tanh(L[i] * 1.1); R[i] = Math.tanh(R[i] * 1.1); peak = Math.max(peak, Math.abs(L[i]), Math.abs(R[i])); }
const buf = Buffer.alloc(44 + N * 4);
buf.write('RIFF', 0); buf.writeUInt32LE(36 + N * 4, 4); buf.write('WAVEfmt ', 8);
buf.writeUInt32LE(16, 16); buf.writeUInt16LE(1, 20); buf.writeUInt16LE(2, 22); buf.writeUInt32LE(SR, 24);
buf.writeUInt32LE(SR * 4, 28); buf.writeUInt16LE(4, 32); buf.writeUInt16LE(16, 34); buf.write('data', 36); buf.writeUInt32LE(N * 4, 40);
for (let i = 0; i < N; i++) {
  buf.writeInt16LE(Math.round(L[i] / peak * 30000), 44 + i * 4);
  buf.writeInt16LE(Math.round(R[i] / peak * 30000), 46 + i * 4);
}
fs.writeFileSync(outPath, buf);
console.log(`score ${tl.total}s written`);
