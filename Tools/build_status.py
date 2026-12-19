"""Read Unity Android logs and artifacts without starting or modifying Unity."""

import argparse
from datetime import datetime
import os
from pathlib import Path
import re
import sys
import time
import zipfile

ROOT = Path(__file__).resolve().parents[1]
REPORTS = ROOT / "Builds/Reports"
OBJECTS = ROOT / "Game/Library/Bee/artifacts/Android"


def clock(ts):
    return datetime.fromtimestamp(ts).strftime("%H:%M:%S")


def duration(seconds):
    minutes, seconds = divmod(round(seconds), 60)
    return f"{minutes} phút {seconds:02d} giây"


def summary(log):
    result = re.findall(r"^\[AndroidBuildBuilder\] Result=(\w+).*", log, re.M)
    exits = re.findall(r"Application will exit with return code (-?\d+)", log)
    if exits and int(exits[-1]) != 0:
        return "Lỗi Unity", 1
    if result and result[-1] != "Succeeded":
        return "Build thất bại", 1
    if result:
        return "Unity đã build thành công", 0
    if exits:
        return "Unity đã thoát, thiếu kết quả build", 1
    stages = re.findall(r"^DisplayProgressbar: (.+)", log, re.M)
    return (stages[-1] if stages else "Khởi tạo Unity"), None


def verify_apk(apk, start):
    if not apk.is_file() or apk.stat().st_mtime < start:
        raise ValueError(f"Chưa tìm thấy APK mới của lượt này tại {apk}")
    with zipfile.ZipFile(apk) as bundle:
        bad = bundle.testzip()
        if bad:
            raise ValueError(f"File hỏng trong APK: {bad}")
        for abi, machine in (("arm64-v8a", 183), ("armeabi-v7a", 40)):
            with bundle.open(f"lib/{abi}/libil2cpp.so") as stream:
                data = stream.read(20)
            if data[:4] != b"\x7fELF" or int.from_bytes(data[18:20], "little") != machine:
                raise ValueError(f"Kiến trúc không khớp {abi}")
    print(f"APK {apk.name} · {apk.stat().st_size / 1048576:.2f} MiB · CRC, ARM64 và ARMv7 đạt")


def inspect(path, verify):
    log = path.read_text(encoding="utf-8-sig", errors="replace")
    match = re.search(r"^Date: (\S+Z)", log, re.M)
    start = datetime.fromisoformat(match[1].replace("Z", "+00:00")).timestamp() if match else None
    stage, status = summary(log)
    print(f"{path.name} · log cập nhật {clock(path.stat().st_mtime)} · {stage}")
    if status is None and start:
        print(f"Từ lúc mở Unity {duration(time.time() - start)}. Chưa có kết quả cuối.")
        for folder in OBJECTS.glob("*"):
            if not folder.is_dir():
                continue
            stamps = []
            with os.scandir(folder) as entries:
                for entry in entries:
                    if entry.name.endswith(".o"):
                        try:
                            stamp = entry.stat().st_mtime
                        except FileNotFoundError:
                            continue
                        if stamp >= start:
                            stamps.append(stamp)
            if stamps:
                print(f"  Bee/{folder.name} · {len(stamps)} file .o mới cập nhật, gần nhất {clock(max(stamps))}")
    if status == 1:
        errors = [s for s in log.splitlines() if re.search(r"error CS|^FAILURE:|BuildFailedException|fatal error", s)]
        for line in errors[-4:]:
            print(line[:300])
    if status == 0:
        details = re.search(r"DurationSec=([\d.,]+) Errors=(\d+) Warnings=(\d+) Output=(.+)", log)
        if details:
            print(f"Build {duration(float(details[1].replace(',', '.')))} · {details[2]} lỗi · {details[3]} cảnh báo")
        if verify:
            if not details or not start:
                raise ValueError("Thiếu thời điểm bắt đầu hoặc đường dẫn APK trong log")
            verify_apk(Path(details[4].strip()), start)
    return status


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("log", nargs="?", type=Path, help="Mặc định chọn log build Android mới nhất")
    parser.add_argument("--watch", action="store_true", help="Kiểm tra lại sau mỗi 15 giây")
    parser.add_argument("--verify", action="store_true", help="Kiểm tra CRC và hai kiến trúc IL2CPP")
    args = parser.parse_args()
    path = args.log or max(REPORTS.glob("android*build*.log"), key=lambda x: x.stat().st_mtime, default=None)
    if not path:
        parser.error("Không tìm thấy log build Android")
    while True:
        status = inspect(path, args.verify)
        if status is not None:
            return status
        if not args.watch:
            return 2
        time.sleep(15)


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", line_buffering=True)
    try:
        sys.exit(main())
    except (OSError, ValueError, KeyError, zipfile.BadZipFile) as error:
        sys.exit(str(error))
