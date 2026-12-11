#!/usr/bin/env python3
"""Recalculate the progress block in REWRITE-CHECKLIST.md."""
from __future__ import annotations

import re
import sys
from collections import OrderedDict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CHECKLIST = ROOT / "REWRITE-CHECKLIST.md"
ITEM = re.compile(r"^- \[(x|~| )\] ([A-Z]\d{2}) ", re.MULTILINE)
SECTION = re.compile(r"^## (.+)$", re.MULTILINE)
START = "<!-- progress:start -->"
END = "<!-- progress:end -->"


def main() -> int:
    text = CHECKLIST.read_text(encoding="utf-8")
    statuses: dict[str, str] = {}
    section_counts: OrderedDict[str, list[int]] = OrderedDict()
    current = "未分类"
    for line in text.splitlines():
        match = SECTION.match(line)
        if match and not match.group(1).startswith("当前进度"):
            current = match.group(1).strip()
            section_counts.setdefault(current, [0, 0, 0])
            continue
        match = ITEM.match(line)
        if match:
            status, item = match.groups()
            statuses[item] = status
            counts = section_counts.setdefault(current, [0, 0, 0])
            if status == "x":
                counts[0] += 1
            elif status == "~":
                counts[1] += 1
            else:
                counts[2] += 1

    values = list(statuses.values())
    done = values.count("x")
    pending_verification = values.count("~")
    pending = values.count(" ")
    total = len(values)
    weighted = (done + pending_verification * 0.5) / total * 100 if total else 0.0

    rows = [
        START,
        "## 当前进度",
        "",
        f"- 已完成：{done}",
        f"- 待验证：{pending_verification}",
        f"- 未开始：{pending}",
        f"- 总项目：{total}",
        f"- 加权进度：{weighted:.1f}%（待验证按 0.5 计）",
        "",
        "| 阶段 | 已完成 | 待验证 | 未开始 |",
        "| --- | ---: | ---: | ---: |",
    ]
    for section, (section_done, section_verify, section_pending) in section_counts.items():
        if section_done + section_verify + section_pending == 0:
            continue
        rows.append(
            f"| {section} | {section_done} | {section_verify} | {section_pending} |"
        )
    rows.append(END)
    block = "\n".join(rows)
    updated = re.sub(
        re.escape(START) + r".*?" + re.escape(END),
        block,
        text,
        count=1,
        flags=re.DOTALL,
    )
    if "--check" in sys.argv:
        if updated != text:
            print("checklist progress block is out of date; run scripts/update_checklist_progress.py", file=sys.stderr)
            return 1
    elif updated != text:
        CHECKLIST.write_text(updated, encoding="utf-8")
    print(
        f"total={total} done={done} pending_verification={pending_verification} "
        f"pending={pending} weighted={weighted:.1f}%"
    )
    for section, counts in section_counts.items():
        if sum(counts):
            print(f"{section}: done={counts[0]} verify={counts[1]} pending={counts[2]}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
