"""Install pinned releases over the checked base bundle in a fresh packaging directory."""
import gzip
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tarfile
import tempfile
import zipfile


def checked_asset(pin, cache):
    name = pin["url"].rsplit("/", 1)[1]
    path = cache / name
    # A caller-supplied cache is read-only. Never re-bless a changed archive.
    if not path.exists():
        if os.environ.get("V2PN_CORE_CACHE"):
            raise FileNotFoundError(path)
        subprocess.run(["curl", "-fsSL", "--retry", "3", "--max-time", "180",
                        "--proto", "=https", "-o", str(path), pin["url"]], check=True)
    if hashlib.sha256(path.read_bytes()).hexdigest() != pin["sha256"]:
        raise ValueError(f"SHA-256 mismatch for {name}")
    return path


def copy_file(source, destination, executable=False):
    with source, destination.open("wb") as output:
        shutil.copyfileobj(source, output)
    if executable:
        destination.chmod(0o755)


def stage(target, root):
    pins = json.loads(Path(__file__).with_name("core-releases.lock.json").read_text(encoding="utf-8"))[target]
    windows = target.startswith("win-")
    sing = root / "bin" / "sing_box"
    mihomo = root / "bin" / "mihomo" / ("mihomo.exe" if windows else "mihomo")
    if not (sing / ("sing-box.exe" if windows else "sing-box")).is_file() or not mihomo.is_file():
        raise ValueError(f"Unexpected base bundle layout for {target}")
    with tempfile.TemporaryDirectory() as work:
        cache = Path(os.environ.get("V2PN_CORE_CACHE") or work)
        box = checked_asset(pins["sing-box"], cache)
        meta = checked_asset(pins["mihomo"], cache)
        # Extract only the expected files. Keep the names V2pn uses in a clean install.
        if windows:
            with zipfile.ZipFile(box) as archive:
                for name in ("sing-box.exe", "libcronet.dll", "LICENSE"):
                    copy_file(archive.open(f"{box.stem}/{name}"), sing / name)
            with zipfile.ZipFile(meta) as archive:
                name = "mihomo-windows-amd64-v1.exe" if target == "win-x64" else "mihomo-windows-arm64.exe"
                copy_file(archive.open(name), mihomo)
        else:
            with tarfile.open(box, "r:gz") as archive:
                for name in ("sing-box", "LICENSE"):
                    member = archive.getmember(f"{box.name[:-7]}/{name}")
                    if not member.isfile():
                        raise ValueError(f"Expected a regular file for {name}")
                    copy_file(archive.extractfile(member), sing / name, name == "sing-box")
            copy_file(gzip.open(meta, "rb"), mihomo, True)
        print(f"{target}: {box.name}, {meta.name} verified and staged")


if __name__ == "__main__":
    stage(sys.argv[1], Path(sys.argv[2]))
