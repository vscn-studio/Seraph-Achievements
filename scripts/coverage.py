"""Compare the catalog with a mod pack, export a CSV or refresh the public achievement tables.

    python -X utf8 scripts/coverage.py Mods --docs --extra-mods OptionalMods
"""
import argparse
import csv
import fnmatch
import json
import re
import zipfile
from collections import Counter
from itertools import groupby
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
INFO = json.loads((ROOT / "modinfo.json").read_text(encoding="utf-8"))


def field(text, key):
    # Some modinfo files allow unquoted keys, single quotes and trailing commas.
    match = re.search(r"""(?i)(?<!\w)["']?""" + key +
                      r"""["']?\s*:\s*("(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|[^,\n}]+)""", text)
    if not match:
        return ""
    value = match[1].strip()
    return json.loads(value) if value.startswith('"') else value.strip("'")


def version_key(version):
    core, _, prerelease = version.partition("+")[0].partition("-")
    numbers = tuple(int(n) for n in core.split("."))
    parts = tuple((0, int(n)) if n.isdigit() else (1, n) for n in prerelease.split("."))
    return numbers, not prerelease, parts


def read_mods(directory):
    result = {}
    for path in sorted(directory.glob("*.zip")):
        with zipfile.ZipFile(path) as archive:
            entry = next((name for name in archive.namelist() if name.lower() == "modinfo.json"), None)
            if not entry:
                continue
            text = archive.read(entry).decode("utf-8-sig")
        mid = field(text, "modid")
        if mid == INFO["modid"]:
            continue
        if not mid:
            raise ValueError(f"Missing mod ID in {path}")
        version = field(text, "version")
        # The game loads only the highest version when old ZIPs remain in Mods.
        if mid in result:
            current = version_key(result[mid][1])
            candidate = version_key(version)
            if candidate == current:
                raise ValueError(f"Duplicate {mid} version {version} in {path}")
            if candidate < current:
                continue
        result[mid] = (field(text, "name"), version, path.name)
    return result


def read_catalog():
    for line in (ROOT / "src/achievements.txt").read_text(encoding="utf-8").splitlines():
        if line.startswith("#"):
            chapter = line[1:].strip()
        elif line.startswith(">"):
            branch = line[1:].strip()
        elif "|" in line:
            aid, _, rule, title, condition, flavor, *extra = line.split("|")
            gate = extra[0] if extra else ""
            mid = gate.lstrip("~@") if gate and gate != "!lore" else "game"
            kind = ("客户端挑战" if gate.startswith("@") else "场景挑战" if gate.startswith("~")
                    else "原版" if mid == "game" else "模组")
            yield dict(chapter=chapter, branch=branch, id=aid, rule=rule, title=title,
                       condition=condition, flavor=flavor, gate=gate, mod=mid, kind=kind)


def write_csv(path, header, rows):
    path.parent.mkdir(exist_ok=True)
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(header)
        writer.writerows(rows)


def visibility(row):
    if row["gate"] == "!lore":
        return "世界开启传说"
    if row["mod"] == "game":
        return "原版"
    if row["mod"] == "yttenhancedinteractionfiltering":
        return "服务端同时启用该模组和 yangtransport"
    if row["mod"] == "cartcarryonpatch":
        return "服务端同时启用该模组、cartwrightscaravan 和 carryon"
    if row["id"] == "polishedtiles":
        return "服务端同时启用该模组和 bricklayers"
    if row["mod"] == "attributerenderinglibrary":
        return "服务端同时启用该模组和 modularbeds"
    if row["rule"].split()[1].startswith("vsslssmod:timber"):
        return "服务端启用含木工自动化的 vsslssmod"
    return "客户端启用该模组" if row["gate"].startswith("@") else "服务端启用该模组"


def write_docs(rows, names):
    folder = ROOT / "docs"
    folder.mkdir(exist_ok=True)
    total = len(rows)
    base = sum(row["mod"] == "game" for row in rows)
    mod_count = len({row["mod"] for row in rows} - {"game"})
    for locale in ("zh-cn", "en"):
        zh = locale == "zh-cn"
        lang = json.loads((ROOT / f"assets/vssamod/lang/{locale}.json").read_text(encoding="utf-8"))
        if zh:
            heading = "炽天使：成就清单"
            links = "[返回说明](../README.md) · [English](achievements_en.md) · [按模组 ID 排序的 CSV 表格](achievements.csv)"
            intro = (f"共 {total} 项，其中原版 {base} 项，{mod_count} 个可选模组对应 {total-base} 项。"
                     "下表按游戏章节排列。用浏览器搜索模组 ID 可以查到同一模组在不同章节的成就。")
            note = ("「成就介绍」收录游戏中的趣味文本。解锁时请看「达成条件」。"
                    "部分条目需要开启世界传说或启用对应模组，具体要求见 CSV 的「显示条件」列。")
            columns = "模组名称 | 模组 ID | 成就名称 | 成就介绍 | 达成条件 | 成就 ID"
        else:
            heading = "Seraph Achievements"
            links = "[Back to README](../README_en.md) · [简体中文](achievements.md) · [CSV sorted by mod ID](achievements.csv)"
            lang.setdefault("source-mod-vscnlangpack", "Chinese Community Language Pack")
            intro = (f"The journal contains {total} achievements, including {base} for the base game and "
                     f"{total-base} across {mod_count} optional mods. Search for a mod ID to find its entries across chapters.")
            note = ("The description is the flavor text shown in the journal. The requirement tells you how to unlock the achievement. "
                    "Some entries depend on world lore settings or enabled mods.")
            columns = "Mod name | Mod ID | Achievement | Description | Requirement | Achievement ID"

        sections = []
        for chapter, group in groupby(rows, key=lambda row: row["chapter"]):
            entries = list(group)
            label = lang["chapter-" + entries[0]["id"]]
            if zh and label != chapter:
                raise ValueError(f"Chapter mismatch for {chapter}")
            table = [f"## {label}", "", f"| {columns} |", "|" + " --- |" * 6]
            for row in entries:
                mid, aid = row["mod"], row["id"]
                name = lang.get("source-mod-" + mid, names[mid])
                title, flavor, condition = (lang[f"achievement-{aid}-{k}"] for k in ("title", "flavor", "condition"))
                if zh:
                    if (title, flavor, condition) != (row["title"], row["flavor"], row["condition"]):
                        raise ValueError(f"Chinese text differs from the catalog for {aid}")
                else:
                    row.update(en_name=name, en_title=title, en_flavor=flavor, en_condition=condition)
                cells = [name, f"`{mid}`", title, flavor, condition, f"`{aid}`"]
                table.append("| " + " | ".join(s.replace("|", r"\|").replace("\n", " ") for s in cells) + " |")
            sections.append((label, len(entries), "\n".join(table)))
        index = " · ".join(f"[{label} ({count})](#{label.lower().replace(' ', '-')})" for label, count, _ in sections)
        text = [f"# {heading} · {INFO['version']}", links, intro, note, index, *(table for _, _, table in sections)]
        filename = "achievements.md" if zh else "achievements_en.md"
        (folder / filename).write_bytes(("\n\n".join(text) + "\n").encode("utf-8"))

    ordered = sorted(rows, key=lambda row: (row["mod"] != "game", row["mod"]))
    write_csv(folder / "achievements.csv",
              ["模组名称", "模组ID", "成就名称", "成就介绍", "达成条件", "成就ID", "章节", "分支", "显示条件",
               "Mod name", "Achievement", "Description", "Requirement"],
              ([names[r["mod"]], r["mod"], r["title"], r["flavor"], r["condition"], r["id"], r["chapter"],
                r["branch"], visibility(r), r["en_name"], r["en_title"], r["en_flavor"], r["en_condition"]] for r in ordered))


def check_registry(directory, rows, mods):
    def lines(name):
        return (directory / (name + ".txt")).read_text(encoding="utf-8-sig").splitlines()

    enabled = set(lines("enabled"))
    items, blocks, entities = lines("items"), lines("blocks"), lines("entities")
    print(directory, len(items), len(entities), "absent mods:", sorted(set(mods) - enabled))
    for row in rows:
        op, key, *rest = row["rule"].split()
        if op in ("signal", "client") or row["mod"] not in enabled:
            continue
        pool = items
        if op in ("kill", "ride", "look"):
            pool = entities
        elif op in ("place", "use", "break", "stand", "aim"):
            pool = blocks
        found = set()
        for pattern in key.split(","):
            matches = fnmatch.filter(pool, pattern if ":" in pattern else "game:" + pattern)
            if op == "groups":
                if matches:
                    found.add(pattern)
            else:
                found.update(matches)
        if len(found) < (int(rest[0]) if op in ("kinds", "groups") else 1):
            print("unmatched", row["id"], row["rule"], len(found))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pack", type=Path, help="Directory containing the mod ZIP files")
    parser.add_argument("registry", nargs="*", type=Path, help="RegistryProbe export directories")
    parser.add_argument("--compare", action="store_true", help="Allow differences between the pack and catalog")
    parser.add_argument("--docs", action="store_true", help="Write the bilingual tables and CSV under docs/")
    parser.add_argument("--extra-mods", type=Path, help="Read missing display names from additional ZIP files")
    args = parser.parse_intermixed_args()
    mods = read_mods(args.pack)
    rows = list(read_catalog())
    covered = {r["mod"] for r in rows} - {"game"}
    if set(mods) != covered:
        print("Pack only:", sorted(set(mods) - covered), "Catalog only:", sorted(covered - set(mods)))
        if not args.compare and not args.docs:
            raise SystemExit("Pack differs from catalog. Use --compare to export the comparison.")
    print(len(mods), "mods,", len(rows), "achievements", Counter(r["kind"] for r in rows))
    if args.docs:
        sources = read_mods(args.extra_mods) if args.extra_mods else {}
        sources.update(mods)
        missing = sorted(mid for mid in covered if mid not in sources or not sources[mid][0])
        if missing:
            raise SystemExit(f"Missing mod names, supply --extra-mods: {missing}")
        names = {mid: sources[mid][0] for mid in covered}
        names["game"] = "Vintage Story"
        write_docs(rows, names)
    else:
        sources = {**mods, "game": ("原版", "", "")}
        write_csv(ROOT / "artifacts/achievements.csv",
                  "章节 分支 成就ID 名称 条件 趣味文本 类型 来源ID 名称或原版 版本 文件 触发规则".split(),
                  ([r["chapter"], r["branch"], r["id"], r["title"], r["condition"], r["flavor"],
                    r["kind"], r["mod"], *sources.get(r["mod"], ("未安装", "", "")), r["rule"]] for r in rows))
    for directory in args.registry:
        check_registry(directory, rows, mods)


if __name__ == "__main__":
    main()
