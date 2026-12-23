"""Builds the 2-minute getting-started video: narration, picture, titles, subtitles.

    python Tools/build_tutorial_video.py             record the voice and edit existing footage
    python Tools/build_tutorial_video.py --film      also refilm the game's interface first (opens the game window)
    python Tools/build_tutorial_video.py --no-voice  keep the voice files that are there, only edit

Chapters, wording, clips and callouts are in Tools/Tutorial/chapters.json. A clip starts at a "[Trailer] MARK" of its log
(plus "off" seconds) and ends before the next mark, unless it may run "through". "max" seconds of it are used, and "hold"
freezes its last frame to fill the time. "w" is its share of the beat, "crop" the width kept from the top left.
Interface footage comes from artifacts/tutorial/raw, battle scenes from the trailer's artifacts/trailer/raw.
Needs ffmpeg, ffprobe and node. Without the Piper voice it writes each chapter's text and length, and stops:
put one recording per line in artifacts/tutorial/voice (00.wav, 01.wav, ...) and run again with --no-voice.
"""
import argparse, json, os, re, shutil, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
WORK, TRAILER = ROOT / "artifacts/tutorial", ROOT / "artifacts/trailer"
RAW, VOICE, TMP = WORK / "raw", WORK / "voice", WORK / "tmp"
OUT = ROOT / "Playtests/tutorial_getting_started.mp4"
FPS, SR = 30, 48000
LEAD, TAIL, SENTENCE_GAP = 0.45, 0.45, 0.16   # seconds of picture around a chapter's speech, and between sentences
LENGTH_SCALE = "0.95"                         # the trailer reads at 1.05; a tutorial can go a little faster
GODOT = [shutil.which("godot"), r"C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe",
         r"C:\Users\My computer\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"]
SHOTS = {s: f"--trailer-shot={s}" for s in ("menu", "campaign", "review-campaign-ui", "review-battle-ui", "conquest")}
SHOTS["playtest-review"] = "--capture-playtest-review"
# WarRoomTheme colours: slate panel, brass frame, parchment text
SLATE, BRASS, PARCHMENT, GOLD = "0x14191F", "0xC4A366", "0xE6D9BD", "0xEBC775"
DUSK = "eq=gamma=1.32:contrast=1.15:saturation=1.3,colorbalance=rs=-.05:bs=.07:rh=.06:bh=-.05"  # the trailer's battle look
BRIGHT = "eq=gamma=1.35:contrast=1.06:saturation=1.15"                                          # battle with interface
ENC = ["-c:v", "libx264", "-crf", "14", "-preset", "fast", "-pix_fmt", "yuv420p", "-r", str(FPS), "-c:a", "pcm_s16le", "-ar", str(SR), "-ac", "2"]


def ff(*args):
    subprocess.run(["ffmpeg", "-v", "error", "-y", *map(str, args)], check=True, cwd=WORK)


def duration(f):
    return float(subprocess.check_output(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(f)]))


def film():
    godot = next((g for g in GODOT if g and Path(g).exists()), None) or sys.exit("Godot 4.8 .NET was not found (see AGENTS.md).")
    subprocess.run(["dotnet", "build", str(ROOT / "OverTheVeil.csproj"), "--nologo", "-v", "q"], check=True)
    override = ROOT / "override.cfg"  # films at 1080p, as Tools/Trailer/reshoot.ps1 does
    if override.exists():
        sys.exit(f"{override} already exists; move it away before filming.")
    try:
        override.write_text("[display]\nwindow/size/window_width_override=1920\nwindow/size/window_height_override=1080\n")
        for shot, arg in SHOTS.items():
            print("Filming", shot, flush=True)
            with open(RAW / f"{shot}.log", "w", encoding="utf8") as log:
                subprocess.run([godot, "--path", str(ROOT), "--fixed-fps", str(FPS), "--write-movie", str(RAW / f"{shot}.avi"), "--", arg],
                               stdout=log, stderr=subprocess.STDOUT, check=True)
    finally:
        override.unlink(missing_ok=True)


def record(lines, chapters, voice_dir):
    model, piper = Path(voice_dir) / "alan.onnx", next(Path(voice_dir).rglob("piper.exe"), None)
    if not (piper and model.exists()):
        for n, c in enumerate(chapters, 1):
            text = "\n".join(s for b in c["beats"] for s in b["say"])
            (VOICE / f"ch{n:02}.txt").write_text(f"Target: {c['seconds']} seconds\n\n{text}\n", encoding="utf8")
        sys.exit(f"No Piper voice in {voice_dir}. Chapter texts are in {VOICE}; see the top of this script.")
    (VOICE / "lines.json").write_text(json.dumps(lines), encoding="utf8")
    subprocess.run(["node", str(ROOT / "Tools/Trailer/narrate.js"), str(piper), str(model), str(VOICE), str(VOICE / "lines.json"), LENGTH_SCALE], check=True)


def treat_voice(count):
    """The trailer's narrator sound: 6% deeper with some room, but at normal speed and with less echo. Returns lengths."""
    trim = "silenceremove=start_periods=1:start_threshold=-45dB"
    lengths = []
    for i in range(count):
        out = TMP / f"line{i:02}.wav"
        ff("-i", VOICE / f"{i:02}.wav", "-af", f"aresample={SR},{trim},areverse,{trim},areverse,asetrate={SR}*0.94,aresample={SR},atempo=1/0.94,"
           "highpass=f=65,bass=g=3:f=130,acompressor=threshold=-20dB:ratio=3:makeup=2".replace("1/0.94", "1.06383"), "-ac", "1", out)
        lengths.append(duration(out))
    return lengths


def schedule(chapters, lengths):
    """Spreads each chapter's beats over its fixed length. Adds start/end (picture) and cues (speech) to every beat."""
    line, t0, too_long = 0, 0.0, []
    for c in chapters:
        spoken = []
        for b in c["beats"]:
            own = lengths[line:line + len(b["say"])]
            line += len(own)
            spoken.append(own)
        speech = sum(sum(o) + SENTENCE_GAP * (len(o) - 1) for o in spoken)
        gap = (c["seconds"] - LEAD - TAIL - speech) / max(1, len(spoken) - 1)
        if gap < 0.2:
            too_long.append(f"{c['title']}: {speech:.1f}s of speech does not fit in {c['seconds']}s; shorten the text.")
            continue
        spare, gap = max(0, gap - 0.9), min(gap, 0.9)  # pauses stay natural; what is left over goes to the chapter's edges
        t = t0 + LEAD + spare * (len(spoken) - 1) / 2
        c["start"], c["end"] = t0, t0 + c["seconds"]
        for b, own in zip(c["beats"], spoken):
            b["cues"] = []
            for text, n in zip(b["say"], own):
                b["cues"].append((t, t + n, text))
                t += n + SENTENCE_GAP
            t += gap - SENTENCE_GAP
        for k, b in enumerate(c["beats"]):
            b["start"] = t0 if k == 0 else c["beats"][k - 1]["end"]
            b["end"] = c["end"] if k == len(c["beats"]) - 1 else round((b["cues"][-1][1] + c["beats"][k + 1]["cues"][0][0]) / 2 * FPS) / FPS
        t0 = c["end"]
        print(f"{c['title']}: {speech:.1f}s of speech in {c['seconds']}s, pauses {gap:.2f}s")
    if too_long:
        sys.exit("\n".join(too_long))
    return t0


def source(clip):
    name = clip["src"]
    folder = TRAILER / "raw" if name.startswith("trailer/") else RAW
    return folder / f"{name.split('/')[-1]}.avi"


def cut(clip, frames, out):
    src = source(clip)
    if not src.exists():
        sys.exit(f"Missing footage {src}. Run with --film, or Tools/Trailer/reshoot.ps1 for the trailer's battles.")
    end = duration(src)
    if "at" in clip:
        start = clip["at"]
    else:
        marks = {m[0]: int(m[1]) / FPS for m in re.findall(r"MARK (\S+) (\d+)", src.with_suffix(".log").read_text(encoding="utf8", errors="replace"))}
        start = marks[clip["mark"]] + clip.get("off", 0)
        if not clip.get("through"):
            end = min([m for m in marks.values() if m > marks[clip["mark"]] + 0.01] + [end])
    need, have = frames / FPS, end - start
    have = min(have, clip.get("max", have))
    if need > have + 0.01 and not clip.get("hold"):
        sys.exit(f"{clip['src']} {clip.get('mark', '')}: needs {need:.2f}s, has {have:.2f}s. Change its 'w' or 'off', or add 'hold'.")
    zoom = [f"crop={clip['crop']}:{clip['crop'] * 9 // 16}:0:0"] if "crop" in clip else []  # closer on the top left, where the bars are
    vf = [*zoom, "scale=1920:1080", f"fps={FPS}"]
    if need > have:
        vf = [f"trim=duration={have - 0.04:.3f}", *vf, f"tpad=stop_mode=clone:stop_duration={need - have + 0.5:.3f}"]
    if clip["src"].startswith("trailer/") or str(clip.get("mark")).startswith("sector"):
        vf.append(DUSK)
    elif clip["src"] in ("review-battle-ui", "playtest-review") or clip.get("mark") in ("plan", "advance"):
        vf.append(BRIGHT)
    ff("-ss", f"{start:.4f}", "-i", src, "-vf", ",".join(vf), "-af", f"atrim=duration={min(need, have):.3f},afade=t=in:d=0.08,afade=t=out:st={max(0, min(need, have) - 0.12):.3f}:d=0.12,apad",
       "-frames:v", frames, "-t", f"{need:.4f}", *ENC, out)


def framed(text, a, b, size, x, y, colour):
    """Text on a slate plate with a brass edge: the same text twice, the first only for its slightly larger box."""
    text = text.replace("\\", "").replace("'", "\u2019").replace(":", "\\:").replace(",", "\\,").replace("%", "\\%")
    fade = f"enable='between(t,{a:.3f},{b:.3f})':alpha='min(1,max(0,min((t-{a:.3f})/0.25,({b:.3f}-t)/0.25)))'"
    base = f"drawtext=fontfile=font.ttf:expansion=none:text='{text}':fontsize={size}:x={x}:y={y}:box=1:{fade}"
    return [f"{base}:fontcolor={BRASS}:boxcolor={BRASS}:boxborderw=21", f"{base}:fontcolor={colour}:boxcolor={SLATE}:boxborderw=18"]


def overlays(chapters, total):
    vf = []
    for c in chapters:
        vf += framed(c["title"], c["start"] + 0.3, c["start"] + 4.6, 50, 80, c.get("titleY", 660), GOLD)
        for b in c["beats"]:
            if "callout" in b:
                vf += framed(b["callout"], b["start"] + 0.35, b["end"] - 0.1, 34, "(w-tw)/2", b.get("calloutY", 180), PARCHMENT)
        # chapters part with a short dip to black
        if c["start"] > 0:
            vf.append(f"fade=t=in:st={c['start']:.3f}:d=0.25:enable='between(t,{c['start']:.3f},{c['start'] + 0.3:.3f})'")
        if c["end"] < total:
            vf.append(f"fade=t=out:st={c['end'] - 0.25:.3f}:d=0.25:enable='between(t,{c['end'] - 0.25:.3f},{c['end'] - 0.001:.3f})'")
    return vf + ["fade=t=in:st=0:d=0.5", f"fade=t=out:st={total - 0.8:.3f}:d=0.8"]


def subtitles(chapters, captions, path):
    def stamp(t):
        ms = round(t * 1000)
        return f"{ms // 3600000:02}:{ms // 60000 % 60:02}:{ms // 1000 % 60:02},{ms % 1000:03}"
    cues = []
    for a, b, text in (q for c in chapters for beat in c["beats"] for q in beat["cues"]):
        for spoken, written in captions.items():
            text = text.replace(spoken, written)
        parts = [text]
        if len(text) > 84:  # two cues, split at the comma nearest the middle, or else at a space
            spots = [m.end() for m in re.finditer(r", ", text) if 20 < m.end() < len(text) - 15] or [m.end() for m in re.finditer(" ", text)]
            k = min(spots, key=lambda i: abs(i - len(text) / 2))
            parts = [text[:k].strip(), text[k:].strip()]
        t = a
        for p in parts:
            end = t + (b - a) * len(p) / sum(map(len, parts))
            if len(p) > 42:
                k = min((m.start() for m in re.finditer(" ", p)), key=lambda i: abs(i - len(p) / 2))
                p = p[:k] + "\n" + p[k + 1:]
            cues.append([t, end, p])
            t = end
    for this, nxt in zip(cues, cues[1:]):
        this[1] = min(this[1] + 0.25, nxt[0])  # linger a little, never overlap
    path.write_text("\n".join(f"{i}\n{stamp(a)} --> {stamp(b)}\n{p}\n" for i, (a, b, p) in enumerate(cues, 1)), encoding="utf8")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--film", action="store_true")
    ap.add_argument("--no-voice", action="store_true")
    ap.add_argument("--voice-dir", default=r"C:\Game Screenshots\voice")
    ap.add_argument("--out", type=Path, default=OUT)
    args = ap.parse_args()
    args.out = args.out.resolve()
    for d in (RAW, VOICE, TMP, args.out.parent):
        d.mkdir(parents=True, exist_ok=True)
    (WORK / ".gdignore").touch()  # keeps Godot from importing footage
    shutil.copy(Path(os.environ.get("WINDIR", "C:/Windows")) / "Fonts/georgiab.ttf", WORK / "font.ttf")  # drawtext cannot take a drive colon
    plan = json.loads((ROOT / "Tools/Tutorial/chapters.json").read_text(encoding="utf8"))
    chapters = plan["chapters"]
    lines = [s for c in chapters for b in c["beats"] for s in b["say"]]
    if args.film:
        film()
    if not args.no_voice:
        record(lines, chapters, args.voice_dir)
    total = schedule(chapters, treat_voice(len(lines)))
    beats = [b for c in chapters for b in c["beats"]]

    parts = []
    for i, b in enumerate(beats):
        frames = round(b["end"] * FPS) - round(b["start"] * FPS)
        weight, seen, used = sum(c.get("w", 1) for c in b["clips"]), 0, 0
        for k, clip in enumerate(b["clips"]):
            seen += clip.get("w", 1)
            upto = round(frames * seen / weight)
            parts.append(TMP / f"b{i:02}_{k}.mkv")
            cut(clip, upto - used, parts[-1])
            used = upto
    (TMP / "list.txt").write_text("".join(f"file '{p.as_posix()}'\n" for p in parts), encoding="utf8")
    ff("-f", "concat", "-safe", "0", "-i", TMP / "list.txt", "-c", "copy", TMP / "picture.mkv")

    # Narration: one file per chapter, then all of it on one track
    cues = [q for b in beats for q in b["cues"]]
    first = 0
    for n, c in enumerate(chapters, 1):
        own = [q for b in c["beats"] for q in b["cues"]]
        inputs = [x for i in range(len(own)) for x in ("-i", TMP / f"line{first + i:02}.wav")]
        delays = ";".join(f"[{i}:a]adelay={round((q[0] - c['start']) * 1000)}:all=1[a{i}]" for i, q in enumerate(own))
        ff(*inputs, "-filter_complex", f"{delays};{''.join(f'[a{i}]' for i in range(len(own)))}amix=inputs={len(own)}:normalize=0,apad,atrim=0:{c['seconds']}[a]", "-map", "[a]", VOICE / f"ch{n:02}.wav")
        first += len(own)
    ff(*[x for n in range(len(chapters)) for x in ("-i", VOICE / f"ch{n + 1:02}.wav")], "-filter_complex",
       "".join(f"[{n}:a]" for n in range(len(chapters))) + f"concat=n={len(chapters)}:v=0:a=1,loudnorm=I=-16:TP=-2:LRA=7,aresample={SR}[a]", "-map", "[a]", TMP / "narration.wav")

    # The trailer's own music generator: drums from the first battle chapter to the last chapter
    battle, final = chapters[2]["start"], chapters[-1]["beats"][-1]["start"]
    music = {"drumsIn": battle, "drumsFull": chapters[3]["start"], "drumsOut": chapters[4]["start"], "final": final, "whistles": [battle], "hits": [final]}
    (TMP / "timeline.json").write_text(json.dumps({"total": total, "music": music}), encoding="utf8")
    subprocess.run(["node", str(ROOT / "Tools/Trailer/score.js"), str(TMP / "timeline.json"), str(TMP / "score.wav")], check=True)

    srt = args.out.with_suffix(".srt")
    subtitles(chapters, plan["captions"], srt)
    graph = (
        f"[0:v]{','.join(overlays(chapters, total))}[v];"
        f"[1:a]pan=stereo|c0=c0|c1=c0,apad,atrim=0:{total},asplit=2[vo][key];[0:a]volume=0.30[game];[2:a]aresample={SR},volume=0.22[mus];"
        f"[game][mus]amix=inputs=2:normalize=0[bed];[bed][key]sidechaincompress=threshold=0.03:ratio=8:attack=20:release=400[duck];"
        f"[duck][vo]amix=inputs=2:normalize=0,alimiter=limit=0.8,loudnorm=I=-15:TP=-1.5:LRA=11,aresample={SR},afade=t=out:st={total - 0.8}:d=0.8[a]")
    ff("-i", TMP / "picture.mkv", "-i", TMP / "narration.wav", "-i", TMP / "score.wav", "-i", srt, "-filter_complex", graph,
       "-map", "[v]", "-map", "[a]", "-map", "3:s", "-c:s", "mov_text", "-metadata:s:s:0", "language=eng", "-disposition:s:0", "0",
       "-c:v", "libx264", "-crf", "23", "-preset", "slow", "-pix_fmt", "yuv420p", "-r", FPS, "-c:a", "aac", "-b:a", "192k", "-t", total, "-movflags", "+faststart", args.out)
    print(f"{args.out} {duration(args.out):.2f}s, {len(cues)} spoken lines, subtitles in {srt.name}")


if __name__ == "__main__":
    main()
