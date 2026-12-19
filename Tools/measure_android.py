"""Collect Android SurfaceFlinger presentation times and PSS without changing device settings."""
import argparse
import csv
import datetime
import json
import math
import re
import shutil
import subprocess
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SDK_ADB = Path("D:/Unity/Editor/6000.7.1f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe")


def parse_pss(output):
    match = re.search(r"TOTAL PSS:\s*(\d+)|^\s*TOTAL\s+(\d+)", output, re.M)
    return int(match[1] or match[2]) if match else None


def timestamps(output):
    # The second column is actual presentation time in nanoseconds.
    result = set()
    for line in output.splitlines():
        fields = line.split()
        if len(fields) == 3 and fields[1].isdigit():
            value = int(fields[1])
            if 0 < value < 2**63 - 1:
                result.add(value)
    return sorted(result)


def deltas(previous, samples):
    if not samples:
        return None, [], 1
    if previous is None or previous not in samples:
        # The ring buffer may have rolled over. Never invent a delta across a gap.
        return samples[-1], [], int(previous is not None)
    fresh = samples[samples.index(previous):]
    return fresh[-1], [(b-a)/1e6 for a,b in zip(fresh, fresh[1:])], 0


def summary(frames, memory, gaps, seconds, status):
    ordered = sorted(frames)
    return dict(status=status, elapsed_s=round(seconds, 2), frame_intervals=len(frames),
                observed_s=round(sum(frames)/1000, 3), gaps=gaps,
                fps=round(1000*len(frames)/sum(frames), 2) if frames else None,
                p95_ms=round(ordered[math.ceil(.95*len(frames))-1], 3) if frames else None,
                max_ms=round(max(frames), 3) if frames else None,
                pss_samples=len(memory), peak_pss_kib=max(memory, default=None))


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--adb", default=shutil.which("adb") or str(SDK_ADB))
    p.add_argument("--serial")
    p.add_argument("--package", default="com.UnityTechnologies.URPBlank")
    p.add_argument("--seconds", type=int, default=60)
    args = p.parse_args()
    if args.seconds < 1 or not re.fullmatch(r"[a-zA-Z0-9_.]+", args.package):
        p.error("Invalid duration or package")
    base = [args.adb] + (["-s",args.serial] if args.serial else [])
    devices = subprocess.run([args.adb,"devices"], capture_output=True, check=True,
                             text=True, timeout=15).stdout.splitlines()
    ready = [row.split()[0] for row in devices if row.split()[1:] == ["device"]]
    if not ready:
        p.error("No authorized Android device. Check USB debugging and adb devices.")
    if args.serial and args.serial not in ready:
        p.error("Requested device is offline or unauthorized")
    if not args.serial:
        if len(ready) > 1:
            p.error("Select one device with --serial")
        base.extend(["-s",ready[0]])

    def shell(*command):
        return subprocess.run(base+["shell",*command], check=True, capture_output=True,
                              encoding="utf8", errors="replace", timeout=10).stdout.strip()

    def pid():
        return shell("pidof", args.package)

    process = pid()
    if not process:
        p.error("Open the game first")
    layers = [s for s in shell("dumpsys", "SurfaceFlinger", "--list").splitlines()
              if args.package in s and "SurfaceView" in s and "Background" not in s]
    if not layers:
        p.error("No SurfaceView found. Keep the arena in the foreground.")
    def read(layer):
        quoted = "'" + layer.replace("'", "'\"'\"'") + "'"
        return timestamps(shell("dumpsys","SurfaceFlinger","--latency",quoted))

    initial, layer = max(((read(s),s) for s in layers), key=lambda v: v[0][-1] if v[0] else 0)
    previous = initial[-1] if initial else None
    folder = ROOT / "Builds/Reports" / datetime.datetime.now().strftime("Android-%Y%m%d-%H%M%S-%f")
    folder.mkdir(parents=True)
    print(folder, flush=True)
    frames, memory = [], []
    gaps = 0
    status = "interrupted"
    start = time.monotonic()
    next_memory = 0
    missing_memory = 0
    try:
        with (folder/"samples.csv").open("w", newline="") as file:
            rows = csv.writer(file)
            rows.writerow(["elapsed_s","pss_kib","gap","intervals_ms"])
            while True:
                elapsed = time.monotonic()-start
                pss = None
                if elapsed >= next_memory:
                    if pid() != process:
                        raise RuntimeError("Game process changed")
                    pss = parse_pss(shell("dumpsys","meminfo",args.package))
                    if pss is not None:
                        memory.append(pss)
                    else:
                        missing_memory += 1
                    next_memory = elapsed+10
                previous, batch, lost = deltas(previous,read(layer))
                gaps += lost
                frames.extend(batch)
                rows.writerow([round(elapsed,3),pss,lost," ".join(map(str,batch))])
                file.flush()
                if elapsed >= args.seconds:
                    break
                time.sleep(min(.75,args.seconds-elapsed))
        if pid() != process:
            raise RuntimeError("Game process changed")
        status = "collected" if frames and memory and not gaps and not missing_memory and sum(frames)>=950*args.seconds else "partial"
    finally:
        report = summary(frames,memory,gaps,time.monotonic()-start,status)
        report.update(package=args.package, requested_s=args.seconds, missing_pss=missing_memory)
        data = json.dumps(report, indent=2)
        (folder/"summary.json").write_text(data,encoding="utf8")
        print(data)
    if status != "collected":
        raise SystemExit(2)


if __name__ == "__main__":
    try:
        main()
    except (OSError, subprocess.SubprocessError, RuntimeError) as exc:
        raise SystemExit(f"Check adb devices, game process and SurfaceFlinger access: {exc}")
