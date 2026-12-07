"""Restore the third-party art assets that are kept out of git.

Run this once after cloning, BEFORE opening the project in Unity, so that the
committed .meta files (which carry the asset GUIDs and import settings) find
their assets:

    python Tools/ThirdPartyAssets/fetch_third_party.py

Reads manifest.json next to this script and downloads each file into
Assets/ThirdParty/. Existing files are never overwritten; a file whose size
already matches is skipped. HTTP(S)_PROXY from the environment is honoured.
"""
import concurrent.futures as cf
import json
import os
import sys
import time
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
DEST = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "ThirdParty"))
UA = "asset-fetch/1.0"


def fetch(item):
    out = os.path.join(DEST, item["path"].replace("/", os.sep))
    if os.path.exists(out):
        ok = os.path.getsize(out) == item["size"]
        return ("skip" if ok else "MISMATCH", item["path"])
    os.makedirs(os.path.dirname(out), exist_ok=True)
    part = out + ".part"
    last = None
    for attempt in range(4):
        try:
            req = urllib.request.Request(item["url"], headers={"User-Agent": UA})
            with urllib.request.urlopen(req, timeout=60) as r, open(part, "wb") as f:
                while True:
                    chunk = r.read(1 << 20)
                    if not chunk:
                        break
                    f.write(chunk)
            if os.path.getsize(part) != item["size"]:
                raise IOError("size mismatch")
            os.rename(part, out)
            return ("ok", item["path"])
        except Exception as e:  # noqa: BLE001
            last = e
            time.sleep(2 + attempt * 3)
    if os.path.exists(part):
        os.remove(part)
    return ("FAIL", f"{item['path']}: {last}")


def main():
    manifest = json.load(open(os.path.join(HERE, "manifest.json"), encoding="utf-8"))
    total = sum(i["size"] for i in manifest)
    print(f"{len(manifest)} files, {total / 1048576:.0f} MB -> {DEST}")
    counts = {}
    with cf.ThreadPoolExecutor(6) as ex:
        for n, (status, info) in enumerate(ex.map(fetch, manifest), 1):
            counts[status] = counts.get(status, 0) + 1
            if status in ("FAIL", "MISMATCH"):
                print(status, info)
            if n % 25 == 0 or n == len(manifest):
                print(f"[{n}/{len(manifest)}] {counts}")
    sys.exit(1 if counts.get("FAIL") or counts.get("MISMATCH") else 0)


if __name__ == "__main__":
    main()
