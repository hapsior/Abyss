#!/usr/bin/env python3
"""Generates docs/CODEMAP.md: every C# file with its types and documented public members,
enemy/boss keys, tests, command-line flags and data files.

Run after changing code:  python3 tools/gen_codemap.py
Check only (CI):          python3 tools/gen_codemap.py --check   (exit code 1 when files, types, members or
                          summaries changed; line numbers alone do not count)

The map is built from the code itself (/// <summary> comments, [EnemyType], [Test], Boot.cs flags),
so it stays correct no matter who edits the project. Keep summaries on public types and members.
"""
import html
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / "docs" / "CODEMAP.md"

TYPE_RE = re.compile(r"^\s*(?:\[[^\]]*\]\s*)*(?:public|internal|private|protected)?\s*(?:(?:static|sealed|abstract|partial|readonly|ref)\s+)*"
                     r"(record\s+struct|record\s+class|class|record|struct|enum|interface)\s+(\w+)")
MEMBER_RE = re.compile(r"^\s*public\s+(?:(?:static|override|virtual|abstract|readonly|const|sealed|async|new|partial)\s+)*"
                       r"([\w<>\[\],.? ()]+?)\s+(\w+)\s*(\(|\{|=|;|=>)")
ENEMY_RE = re.compile(r'\[EnemyType\("([^"]+)"\)\]')
TEST_RE = re.compile(r"\[Test\]")
SECTION_RE = re.compile(r"^\s*//\s*[=\-─]{10,}\s*(.+?)\s*$")


def clean_summary(lines):
    text = " ".join(l.strip() for l in lines)
    text = re.sub(r"</?summary>", "", text)
    text = re.sub(r'<see cref="([^"]+)"\s*/>', r"`\1`", text)
    text = re.sub(r"<paramref name=\"([^\"]+)\"\s*/>", r"`\1`", text)
    text = re.sub(r"<param name=\"([^\"]+)\">", r"(\1: ", text).replace("</param>", ")")
    text = re.sub(r"<[^>]+>", "", text)
    text = html.unescape(re.sub(r"\s+", " ", text).strip())
    return text


def first_sentence(text, limit=240):
    """Shortens a summary to whole sentences that fit in `limit` characters."""
    if len(text) <= limit:
        return text
    cut = text[:limit]
    ends = [m.start() for m in re.finditer(r"[.:;]\s+(?=[A-ZĄĆĘŁŃÓŚŹŻ„(\-])", cut + " X")]
    ends = [e for e in ends if 60 < e <= limit]
    return cut[: ends[-1] + 1] if ends else cut.rstrip() + "…"


def strip_strings(line):
    """Removes string/char literals and // comments so braces inside them are not counted."""
    line = re.sub(r'@?\$?"(?:[^"\\]|\\.)*"', '""', line)
    line = re.sub(r"'(?:[^'\\]|\\.)'", "''", line)
    return line.split("//", 1)[0]


def parse_cs(path):
    """Returns (types, members, enemy_keys, tests) for one file. Nested types are tracked by brace depth."""
    types, members, enemies, tests, sections = [], [], [], [], []
    doc, pending_enemy, pending_test = [], None, False
    stack = []          # (type name, depth of its body)
    depth = 0
    pending_type = None
    for no, raw in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        line = raw.strip()
        if line.startswith("///"):
            doc.append(line[3:])
            continue
        sec = SECTION_RE.match(raw)
        if sec:
            sections.append((no, sec.group(1)))
            continue
        m = ENEMY_RE.search(line)
        if m:
            pending_enemy = m.group(1)
        if TEST_RE.search(line):
            pending_test = True
        code = strip_strings(raw)
        if line.startswith("[") and line.endswith("]"):
            continue
        owner = stack[-1][0] if stack else None
        tm = TYPE_RE.match(raw)
        if tm and not line.startswith("//"):
            kind = re.sub(r"\s+", " ", tm.group(1))
            name = tm.group(2)
            types.append((kind, ".".join([t for t, _ in stack] + [name]), first_sentence(clean_summary(doc)) if doc else ""))
            if pending_enemy:
                enemies.append((pending_enemy, name))
            pending_enemy = None
            pending_type = name
            doc = []
        else:
            mm = MEMBER_RE.match(raw)
            if mm and not line.startswith("//"):
                name = mm.group(2)
                if pending_test:
                    tests.append((owner, name))
                    pending_test = False
                members.append((owner, name, mm.group(3) == "(", first_sentence(clean_summary(doc), 160) if doc else ""))
        for ch in code:
            if ch == "{":
                depth += 1
                if pending_type:
                    stack.append((pending_type, depth))
                    pending_type = None
            elif ch == "}":
                if stack and stack[-1][1] == depth:
                    stack.pop()
                depth -= 1
        if pending_type and code.rstrip().endswith(";"):
            pending_type = None   # positional record / one-line declaration without a body
        if line and not line.startswith("//"):
            doc = []
    return types, members, enemies, tests, sections


def cli_flags():
    boot = (ROOT / "src" / "Core" / "Boot.cs").read_text(encoding="utf-8")
    flags = []
    for l in boot.splitlines():
        m = re.match(r"\s*///\s+(--[\w-]+.*?)\s{2,}(.*)$", l)
        if m:
            flags.append((m.group(1).strip(), m.group(2).strip()))
        else:
            m2 = re.match(r"\s*///\s{10,}(.*)$", l)
            if m2 and flags:
                flags[-1] = (flags[-1][0], flags[-1][1] + " " + m2.group(1).strip())
    return flags


def player_stats():
    """JSON stat names (snake_case) = public float fields of PlayerSim in its "statystyki" section."""
    src = (ROOT / "src" / "Sim" / "Player.cs").read_text(encoding="utf-8").splitlines()
    names, inside = [], False
    for l in src:
        sec = SECTION_RE.match(l)
        if sec:
            inside = sec.group(1).startswith("statystyki (")
            continue
        if inside:
            m = re.match(r"\s*public float ([^()]+);", l)
            if m:
                for part in m.group(1).split(","):
                    name = part.split("=")[0].strip()
                    names.append(re.sub(r"(?<!^)([A-Z])", r"_\1", name).lower())
    return names


def data_summary():
    rows = []
    for f in sorted((ROOT / "data").glob("*.json")):
        d = json.loads(f.read_text(encoding="utf-8"))
        if isinstance(d, list):
            keys = [str(x.get("key") or x.get("api") or x.get("name") or "?") for x in d if isinstance(x, dict)]
            fields = sorted({k for x in d if isinstance(x, dict) for k in x.keys()})
            rows.append((f.name, len(d), keys, fields))
        else:
            rows.append((f.name, len(d), list(d.keys())[:20], []))
    return rows


def main():
    sections = {}
    all_enemies, all_tests = [], []
    for path in sorted(list((ROOT / "src").rglob("*.cs")) + list((ROOT / "tests").rglob("*.cs"))):
        rel = path.relative_to(ROOT).as_posix()
        types, members, enemies, tests, secs = parse_cs(path)
        all_enemies += [(k, t, rel) for k, t in enemies]
        all_tests += [(t, n, rel) for t, n in tests]
        lines = sum(1 for _ in path.open(encoding="utf-8"))
        sections.setdefault(str(pathlib.Path(rel).parent), []).append((rel, lines, types, members, secs))

    out = ["# Code map (generated)",
           "",
           "> Generated by `python3 tools/gen_codemap.py` from `/// <summary>` comments, `[EnemyType]`, `[Test]` and `src/Core/Boot.cs`.",
           "> Do not edit by hand – fix the comment in the code and regenerate. Start with [`AGENTS.md`](../AGENTS.md) for the architecture.",
           ""]
    out.append("## Files")
    for folder in sorted(sections):
        out.append(f"\n### `{folder}/`\n")
        for rel, n, types, members, secs in sections[folder]:
            out.append(f"- **`{rel}`** ({n} lines)")
            if secs:
                out.append("  - sections: " + " · ".join(f"{t} (L{no})" for no, t in secs))
            for kind, name, summ in types:
                out.append(f"  - {kind} `{name}`" + (f" – {summ}" if summ else ""))
            documented = [m for m in members if m[3]]
            for owner, name, is_method, summ in documented[:20]:
                out.append(f"    - `{owner}.{name}{'()' if is_method else ''}` – {summ}")
            if len(documented) > 20:
                out.append(f"    - … {len(documented) - 20} more documented members")
            other = sorted({f"{name}()" for owner, name, is_method, summ in members
                            if is_method and not summ and not name.startswith("_") and name not in ("ToString", "Equals", "GetHashCode")})
            if other and not rel.startswith("tests/"):
                out.append(f"  - other public methods: {', '.join(other[:40])}" + (" …" if len(other) > 40 else ""))

    out.append("\n## Enemy and boss classes (`[EnemyType]` → class)\n")
    out.append("| Key (data/enemies.json, data/bosses.json) | Class | File |")
    out.append("|---|---|---|")
    for k, t, rel in sorted(all_enemies):
        out.append(f"| `{k}` | `{t}` | `{rel}` |")

    out.append("\n## Command-line flags (`src/Core/Boot.cs`)\n")
    out.append("Pass after `--`, e.g. `godot --headless --path . -- --run-tests`.\n")
    out.append("| Flag | What it does |")
    out.append("|---|---|")
    for f, d in cli_flags():
        out.append(f"| `{f}` | {d} |")

    out.append("\n## Player stats usable in data (`fx.stat`, `stats`, `upgrades.stat`)\n")
    out.append("snake_case names of the public float fields of `PlayerSim` (src/Sim/Player.cs, section \"statystyki\"):\n")
    out.append(", ".join(f"`{n}`" for n in player_stats()))

    out.append("\n## Data files (`data/`)\n")
    out.append("| File | Entries | Fields | Keys |")
    out.append("|---|---|---|---|")
    for name, n, keys, fields in data_summary():
        ks = ", ".join(keys[:40]) + (" …" if len(keys) > 40 else "")
        out.append(f"| `{name}` | {n} | {', '.join(fields)} | {ks} |")

    out.append(f"\n## Tests ({len(all_tests)})\n")
    for t, n, rel in all_tests:
        out.append(f"- `{t}.{n}` (`{rel}`)")
    text = "\n".join(out) + "\n"

    if "--check" in sys.argv:
        old = OUT.read_text(encoding="utf-8") if OUT.exists() else ""
        # line counts and section line numbers drift with every edit – only structural changes count as stale
        strip = lambda t: re.sub(r"\((?:\d+ lines|L\d+)\)", "", t)
        if strip(old) != strip(text):
            print("docs/CODEMAP.md is out of date – run: python3 tools/gen_codemap.py")
            sys.exit(1)
        print("docs/CODEMAP.md is up to date")
        return
    OUT.write_text(text, encoding="utf-8")
    print(f"wrote {OUT.relative_to(ROOT)} ({len(text.splitlines())} lines)")


if __name__ == "__main__":
    main()
