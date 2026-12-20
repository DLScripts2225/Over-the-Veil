// Scores how smoothly units move in a MotionProbe recording: node motion.js <probe.csv>
// Per drawn model it measures per-frame speed changes, stalls, teleports, height pops, turn snaps
// and (for infantry) whether the stride matches the ground speed. Rates assume 30 fps.
const fs = require('fs');
const FPS = 30, DEG = 180 / Math.PI;
const rows = fs.readFileSync(process.argv[2], 'utf8').trim().split('\n').slice(1).map((l) => l.split(','));

const tracks = new Map();
for (const r of rows) {
  if (r[2] === 'SIM') continue; // the followed squad's raw simulation state, not a drawn model
  const key = `${r[2]}/${r[4]}/${r[5]}`;
  if (!tracks.has(key)) tracks.set(key, { unit: r[3], frames: [] });
  tracks.get(key).frames.push({ f: +r[0], x: +r[6], y: +r[7], z: +r[8], yaw: +r[9], pitch: +r[10], roll: +r[11], phase: +r[12], step: +r[13] });
}
const wrap = (a) => Math.atan2(Math.sin(a), Math.cos(a));
const median = (a) => { const s = [...a].sort((p, q) => p - q); return s.length ? s[s.length >> 1] : 0; };

const byUnit = new Map();
for (const { unit, frames } of tracks.values()) {
  const u = byUnit.get(unit) ?? { models: 0, moving: 0, stall: 0, jerk: 0, teleport: 0, pop: 0, snap: 0, tilt: 0, glide: 0, march: 0, ratio: [], speeds: [], worst: [] };
  byUnit.set(unit, u);
  u.models++;
  const vehicle = /markiv|golem|canon|minenwerfer|vickers/.test(unit);
  for (let i = 2; i < frames.length; i++) {
    const a = frames[i - 2], b = frames[i - 1], c = frames[i];
    if (c.f !== b.f + 1 || b.f !== a.f + 1) continue; // gaps: hidden or died
    const v1 = Math.hypot(b.x - a.x, b.z - a.z) * FPS, v2 = Math.hypot(c.x - b.x, c.z - b.z) * FPS;
    const d = v2 / FPS;
    if (d > 1.0) { u.teleport++; u.worst.push(`teleport ${d.toFixed(2)}m @${c.f}`); continue; }
    const moving = Math.max(v1, v2) > 0.4;
    if (moving) { u.moving++; u.speeds.push(v2); }
    const accel = Math.abs(v2 - v1) * FPS;
    if (moving && accel > 20) { u.jerk++; if (accel > 60) u.worst.push(`speed ${v1.toFixed(1)}→${v2.toFixed(1)} m/s @${c.f}`); }
    if (v1 > 1.0 && v2 < 0.15 * v1) u.stall++;
    const dy = Math.abs(c.y - b.y);
    if (dy > 0.08) { u.pop++; if (dy > 0.25) u.worst.push(`height ${dy.toFixed(2)}m @${c.f}`); }
    const turn = Math.abs(wrap(c.yaw - b.yaw)) * DEG;
    if (turn > (vehicle ? 6 : 15)) { u.snap++; if (turn > 30) u.worst.push(`turn ${turn.toFixed(0)}° @${c.f}`); }
    if (Math.abs(c.pitch - b.pitch) * DEG > 2.5 || Math.abs(wrap(c.roll - b.roll)) * DEG > 2.5) u.tilt++;
    if (c.step > 0 || b.step > 0) {
      let dp = c.phase - b.phase; if (dp < -Math.PI) dp += 2 * Math.PI;
      const feet = (dp / Math.PI) * c.step * FPS; // one step per half stride cycle
      if (v2 > 0.6) { u.march++; if (feet < 0.15 * v2) u.glide++; else u.ratio.push(v2 / feet); }
    }
  }
}

const pct = (n, d) => (d ? `${((100 * n) / d).toFixed(1)}%` : '-');
console.log('unit            models moving  jerk   stall  pops  turn-snaps tilt  teleports  stride/ground  glide');
for (const [unit, u] of [...byUnit].sort()) {
  const r = u.ratio.length ? median(u.ratio).toFixed(2) : '-';
  console.log(`${unit.padEnd(15)} ${String(u.models).padStart(5)} ${String(u.moving).padStart(7)} ${pct(u.jerk, u.moving).padStart(6)} ${String(u.stall).padStart(6)} ${String(u.pop).padStart(5)} ${String(u.snap).padStart(9)} ${String(u.tilt).padStart(6)} ${String(u.teleport).padStart(9)} ${r.padStart(12)} ${pct(u.glide, u.march).padStart(7)}`);
  if (u.worst.length) console.log(`   worst: ${u.worst.slice(0, 6).join('; ')}${u.worst.length > 6 ? ` (+${u.worst.length - 6})` : ''}`);
}
