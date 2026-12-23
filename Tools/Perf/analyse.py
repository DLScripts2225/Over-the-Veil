"""Sums up a run of run_perf_capture.ps1:  python Tools/Perf/analyse.py artifacts/perf_capture/battle [other runs...]"""
import csv, json, os, sys
from collections import Counter, defaultdict

WARM_UP = 30  # frames: the first ones still build the scene


def pct(values, p):
    v = sorted(values)
    return v[min(len(v) - 1, int(len(v) * p))]


def mean(values):
    return sum(values) / len(values) if values else 0.0


def low_fps(ms, share):
    """Average FPS of the slowest share of the frames."""
    worst = sorted(ms, reverse=True)[:max(1, int(len(ms) * share))]
    return 1000 / mean(worst)


def corr(a, b):
    ma, mb = mean(a), mean(b)
    top = sum((x - ma) * (y - mb) for x, y in zip(a, b))
    low = (sum((x - ma) ** 2 for x in a) * sum((y - mb) ** 2 for y in b)) ** 0.5
    return top / low if low else 0.0


def load(folder):
    with open(os.path.join(folder, 'frames.csv'), encoding='utf-8-sig') as f:
        rows = [{k: float(v) for k, v in r.items()} for r in csv.DictReader(f)]
    with open(os.path.join(folder, 'events.csv'), encoding='utf-8-sig') as f:
        events = list(csv.DictReader(f))
    with open(os.path.join(folder, 'info.json'), encoding='utf-8-sig') as f:
        info = json.load(f)
    return rows, events, info


def report(folder):
    rows, events, info = load(folder)
    opening = max(rows[1:WARM_UP], key=lambda r: r['frame_ms'])
    rows = rows[WARM_UP:]
    ms = [r['frame_ms'] for r in rows]
    col = lambda k: [r[k] for r in rows]
    sections = [k[:-3] for k in rows[0] if k.endswith('_ms') and k[:-3] + '_kb' in rows[0]]
    result = f"{info['winner']}, {info['reason']}" if info['finished'] else 'unfinished'

    print(f"== {folder}: {len(rows)} frames, battle {info['battleSeconds']:.1f} s, {result}")
    print(f"avg {1000 / mean(ms):.1f} fps | 1% low {low_fps(ms, .01):.1f} | 0.1% low {low_fps(ms, .001):.1f} | "
          f"p50 {pct(ms, .5):.1f} p95 {pct(ms, .95):.1f} p99 {pct(ms, .99):.1f} max {max(ms):.1f} ms")
    print(f"opening {WARM_UP} frames left out of these figures; the worst of them took {opening['frame_ms']:.1f} ms "
          f"at {opening['battle_s']:.2f} s (Sim {opening['Sim_ms']:.1f}, of which AI {opening['Sim_Ai_ms']:.1f}; ArtilleryView {opening['ArtilleryView_ms']:.1f})")
    print(f"frames over 33 ms {sum(m > 33.3 for m in ms)}, over 50 ms {sum(m > 50 for m in ms)}, over 100 ms {sum(m > 100 for m in ms)}")
    for k in ('gpu_ms', 'render_cpu_ms', 'render_setup_ms', 'draw_calls', 'shadow_draw_calls', 'objects', 'primitives',
              'shadow_primitives', 'vram_mb', 'lights', 'smoke_clouds', 'spells', 'men', 'alloc_kb'):
        print(f"  {k:18s} avg {mean(col(k)):12.2f}  p99 {pct(col(k), .99):12.2f}  max {max(col(k)):12.2f}")
    print('  collections gen0/1/2:', *(int(sum(col(k))) for k in ('gc0', 'gc1', 'gc2')), f"| pause total {sum(col('gc_pause_ms')):.1f} ms, worst {max(col('gc_pause_ms')):.1f} ms",
          f"| allocated {sum(col('alloc_kb')) / 1024:.0f} MB | pipelines compiled {int(sum(col('pipelines')))}")

    slow = sorted(rows, key=lambda r: -r['frame_ms'])[:max(1, len(rows) // 100)]
    print('\nsection            avg ms   p99 ms   max ms   in slowest 1%   KB/frame   total MB')
    for s in sections:
        v, kb = col(s + '_ms'), col(s + '_kb')
        print(f"{s:17s} {mean(v):7.3f} {pct(v, .99):8.2f} {max(v):8.2f} {mean([r[s + '_ms'] for r in slow]):15.2f} {mean(kb):10.2f} {sum(kb) / 1024:10.1f}")

    print('\ncamera  frames  avg fps  1% low    p99 ms   gpu ms  draws  prims M  shadow prims M')
    for c in sorted(set(col('camera'))):
        r = [x for x in rows if x['camera'] == c]
        f = [x['frame_ms'] for x in r]
        print(f"{int(c):6d} {len(r):7d} {1000 / mean(f):8.1f} {low_fps(f, .01):7.1f} {pct(f, .99):9.1f} {mean([x['gpu_ms'] for x in r]):8.1f} "
              f"{mean([x['draw_calls'] for x in r]):6.0f} {mean([x['primitives'] for x in r]) / 1e6:8.2f} {mean([x['shadow_primitives'] for x in r]) / 1e6:8.2f}")

    print('\ngpu_ms moves with (correlation, all cameras):')
    for k in ('smoke_clouds', 'spells', 'lights', 'men', 'draw_calls', 'primitives', 'shadow_primitives'):
        print(f"  {k:18s} {corr(col('gpu_ms'), col(k)):6.2f}")

    print('\n30 s of battle: fps, 1% low, gpu ms, men, smoke, spells, lights')
    parts = defaultdict(list)
    for r in rows:
        parts[int(r['battle_s'] // 30)].append(r)
    for i, r in sorted(parts.items()):
        f = [x['frame_ms'] for x in r]
        print(f"  {i * 30:4d}  {1000 / mean(f):6.1f} {low_fps(f, .01):6.1f} " + ' '.join(f"{mean([x[k] for x in r]):7.1f}" for k in ('gpu_ms', 'men', 'smoke_clouds', 'spells', 'lights')))

    by_frame = defaultdict(list)
    for e in events:
        by_frame[int(e['frame'])].append(e['kind'] + (f"({e['detail']})" if e['kind'] in ('spell', 'squad_destroyed', 'breakthrough', 'structure') else ''))
    print('\nworst spikes (events within 2 frames before):')
    shown = []
    for r in sorted(rows, key=lambda r: -r['frame_ms']):
        if any(abs(r['frame'] - x) < 10 for x in shown):
            continue
        shown.append(r['frame'])
        near = Counter(e for d in range(-2, 1) for e in by_frame[int(r['frame']) + d])
        cost = sorted(((r[s + '_ms'], s) for s in sections), reverse=True)[:6]
        print(f"  {r['battle_s']:6.1f} s  frame {int(r['frame'])}  {r['frame_ms']:6.1f} ms  gpu {r['gpu_ms']:.1f}  gc {r['gc_pause_ms']:.1f}  alloc {r['alloc_kb']:.0f} KB  pipelines {int(r['pipelines'])}  camera {int(r['camera'])}")
        print('           ' + ', '.join(f"{s} {v:.1f}" for v, s in cost if v > .3))
        print('           ' + ', '.join(f"{n}x {e}" for e, n in near.most_common(8)))
        if len(shown) == 15:
            break
    print()


for path in sys.argv[1:]:
    report(path)
