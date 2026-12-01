#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""校验从 GitHub 拉取后的仓库是否完整、无缺漏（比对 SHA256SUMS.txt）。"""
import sys
import hashlib
from pathlib import Path

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

ROOT = Path(__file__).resolve().parents[1]
SUMS = ROOT / "SHA256SUMS.txt"


def main():
    if not SUMS.exists():
        print("[FAIL] 缺少 SHA256SUMS.txt，无法校验。")
        return 1
    expected = {}
    for line in SUMS.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        h, rel = line.split(None, 1)
        expected[rel.strip()] = h.strip()

    ok, missing, mismatch = 0, [], []
    for rel, h in expected.items():
        f = ROOT / rel
        if not f.exists():
            missing.append(rel)
            continue
        actual = hashlib.sha256(f.read_bytes()).hexdigest()
        if actual != h:
            mismatch.append(rel)
        else:
            ok += 1

    tracked = set(expected)
    extra = [p.relative_to(ROOT).as_posix() for p in ROOT.rglob("*")
             if p.is_file() and not p.relative_to(ROOT).as_posix().startswith(".git/")
             and p.relative_to(ROOT).as_posix() not in tracked
             and p.name != "SHA256SUMS.txt"]

    print(f"校验文件数: {len(expected)}")
    print(f"  通过    : {ok}")
    print(f"  缺失    : {len(missing)}")
    print(f"  内容不符: {len(mismatch)}")
    print(f"  未登记  : {len(extra)}")
    for r in missing:
        print(f"  [缺失] {r}")
    for r in mismatch:
        print(f"  [改动] {r}")
    for r in extra[:20]:
        print(f"  [新增] {r}")
    if missing or mismatch:
        print("\n结论: 不完整。请重新从 GitHub 拉取或补齐缺失文件。")
        return 1
    print("\n结论: 完整，与打包时一致 —— Unity 工程资产无缺漏，可直接打开开发。")
    return 0


if __name__ == "__main__":
    sys.exit(main())
