#!/usr/bin/env python3
"""Compile the C# samples in the kit's content against the current packages.

Usage: compile_samples.py [--list] [--output report.md] [--keep] [--configuration Release]

Extracts ```csharp / ```cs fenced blocks from a curated list of Markdown files
(CURATED below; add a path or glob to grow coverage), turns each into a
generated source file under .github/samples/Generated/, builds the harness
project .github/samples/Samples.csproj (net10.0, SDK pinned by global.json,
packages floating to the newest stable on purpose: the point is to catch API
drift), and maps every compiler error back to file:line of the Markdown block.

What is compiled (see content_blocks.py for the BAD/DON'T rule):
  - lines marked BAD / DON'T are blanked out; the rest of the block is compiled
  - a block with only bad lines is skipped
  - a block preceded by <!-- compile: skip --> is skipped
  - SKIP below skips a block by (file, 1-based ordinal) with a reason, for
    illustrative snippets that cannot compile on their own

How a block is wrapped:
  unit       starts with namespace/using/type/attribute declarations: compiled
             as a file. With its own namespace it is compiled as written. With
             none it goes into `namespace Samples.<FileStem>;`, which every
             block sees through a generated global using, so the blocks of one
             file (building-blocks.md, outbox.md) form one project.
  members    starts with a modifier (public, private, ...): placed inside a class
             deriving Samples.Ambient.
  statements anything else: placed inside `async Task Run()` of such a class.
Ambient (.github/samples/Stubs/Ambient.cs) provides the free variables the
snippets assume (db, builder, app, id, ct, ...), plus domain stubs.

Exit 1 when any block fails to compile or the harness itself does not build.
Warnings never fail the run. Works on Windows (git bash) and ubuntu-latest.
"""

from __future__ import annotations

import argparse
import re
import shutil
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True  # keep .github/scripts free of __pycache__
import content_blocks as cb  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
SAMPLES = ROOT / ".github" / "samples"
GENERATED = SAMPLES / "Generated"

# Curated files (paths or globs, repo-relative). Grow this list as content gets checked.
CURATED = [
    ".claude/rules/*.md",
    "skills/modular-slices/references/building-blocks.md",
    "skills/modular-slices/references/outbox.md",
    "skills/testing/references/advanced-testing.md",
    "skills/resource-authorization/SKILL.md",
    "skills/api-hardening/SKILL.md",
    "skills/rate-limiting/SKILL.md",
]

# Always compiled: the harness stubs (Stubs/Ambient.cs) derive from the kit building blocks.
REQUIRED = [
    "skills/modular-slices/references/building-blocks.md",
    "skills/modular-slices/references/outbox.md",
    "skills/resource-authorization/SKILL.md",   # Ambient.user is its ICurrentUser
]

# (file, 1-based block ordinal among ALL code blocks in the file) -> reason.
SKIP: dict[tuple[str, int], str] = {
    ("skills/testing/references/advanced-testing.md", 5): "statements mixed with a test method; no single wrapper fits",
    ("skills/modular-slices/references/outbox.md", 6): "a class followed by a registration statement, and needs Billing stubs",
    ("skills/testing/references/advanced-testing.md", 15): "a Program.cs with top-level statements; a project has only one",
}

CSHARP_LANGS = {"csharp", "cs", "c#"}
UNIT_START_RE = re.compile(
    r"^(?:\[|namespace\b|using\b(?!\s*(?:\(|var\b))|(?:(?:public|internal|private|protected|static|sealed|abstract|partial|file|readonly|unsafe|ref)\s+)*"
    r"(?:class|record|struct|interface|enum|delegate)\b)"
)
MEMBER_START_RE = re.compile(r"^(?:public|private|protected|internal|static|override|async|required|readonly|const|extern|new|abstract|virtual|sealed)\b")
USING_RE = re.compile(r"^\s*using\s+(?!var\b|\()[\w.= ]+;\s*$")
NAMESPACE_NAME_RE = re.compile(r"^\s*namespace\s+([\w.]+)\s*[;{]", re.M)
NAMESPACE_RE = re.compile(r"^\s*namespace\s+[\w.]+\s*[;{]", re.M)
ERROR_RE = re.compile(r"^(?P<file>.+?)\((?P<line>\d+),(?P<col>\d+)\): error (?P<code>[A-Z]+\d+): (?P<msg>.*?)(?: \[[^\]]+\])?$")


def first_code_line(lines: list[str]) -> str:
    for ln in lines:
        s = ln.strip()
        if s and not s.startswith(("//", "/*", "*", "#")):
            return s
    return ""


def classify(lines: list[str]) -> str:
    first = first_code_line(lines)
    if UNIT_START_RE.match(first):
        return "unit"
    if MEMBER_START_RE.match(first):
        return "members"
    # a method/property written without modifiers is rare in the content; treat as statements
    return "statements"


def file_stem(block: cb.Block) -> str:
    """Identifier for a content file. Every skill's file is SKILL.md, so a
    SKILL.md is named after its directory (skills/rate-limiting -> rate_limiting)."""
    path = Path(block.path)
    name = path.parent.name if path.stem == "SKILL" else path.stem
    return re.sub(r"\W+", "_", name).strip("_")


def tag_for(block: cb.Block) -> str:
    return f"{file_stem(block)}_B{block.ordinal:02d}"


def file_namespace(block: cb.Block) -> str:
    return "Samples." + file_stem(block)


def render(block: cb.Block, mode: str) -> str:
    tag = tag_for(block)
    lines = block.good_lines()
    header = f"// Generated from {block.path}:{block.start}. Do not edit.\n"
    if mode == "unit":
        has_ns = bool(NAMESPACE_RE.search("\n".join(lines)))
        prefix = "" if has_ns else f"namespace {file_namespace(block)};\n"
        return f'{header}{prefix}#line {block.start} "{block.path}"\n' + "\n".join(lines) + "\n"
    # hoist using directives so they stay legal at file scope
    hoisted = [ln if USING_RE.match(ln) else "" for ln in lines]
    body = ["" if USING_RE.match(ln) else ln for ln in lines]
    opener, closer = ("", "") if mode == "members" else ("    async System.Threading.Tasks.Task Run()\n    {\n", "\n    }")
    return (
        f"{header}namespace Samples.{tag};\n"
        f'#line {block.start} "{block.path}"\n'
        + "\n".join(hoisted)
        + f"\n#line hidden\ninternal sealed class {tag} : Samples.Ambient\n{{\n{opener}"
        + f'#line {block.start} "{block.path}"\n'
        + "\n".join(body)
        + f"\n#line hidden{closer}\n}}\n"
    )


def extract() -> tuple[list[tuple[cb.Block, str]], list[str]]:
    """Return ([(block, mode)], skipped descriptions)."""
    picked: list[tuple[cb.Block, str]] = []
    skipped: list[str] = []
    for md in cb.markdown_files(ROOT, REQUIRED + CURATED):
        for block in cb.iter_blocks(md, ROOT):
            if block.lang not in CSHARP_LANGS:
                continue
            where = f"{block.path}:{block.start}"
            if block.skip:
                skipped.append(f"{where} (compile: skip)")
            elif (block.path, block.ordinal) in SKIP:
                skipped.append(f"{where} ({SKIP[(block.path, block.ordinal)]})")
            elif not block.has_good_code():
                skipped.append(f"{where} (only BAD/DON'T code)")
            else:
                picked.append((block, classify(block.good_lines())))
    return picked, skipped


def dotnet() -> str:
    exe = shutil.which("dotnet")
    if not exe:
        sys.exit("dotnet SDK not found on PATH")
    return exe


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--list", action="store_true", help="show the extracted blocks and exit")
    ap.add_argument("--output", help="also write the Markdown report to this file")
    ap.add_argument("--keep", action="store_true", help="keep Generated/ after the run (always kept on failure)")
    ap.add_argument("--configuration", default="Release")
    args = ap.parse_args()

    picked, skipped = extract()
    if args.list:
        for block, mode in picked:
            print(f"{block.path}:{block.start}-{block.end}  #{block.ordinal}  {mode}")
        for s in skipped:
            print(f"SKIPPED {s}")
        return 0

    if GENERATED.exists():
        shutil.rmtree(GENERATED)
    GENERATED.mkdir(parents=True)
    namespaces = {m for b, _ in picked for m in NAMESPACE_NAME_RE.findall("\n".join(b.good_lines()))}
    namespaces |= {file_namespace(b) for b, mode in picked if mode == "unit" and not NAMESPACE_RE.search("\n".join(b.good_lines()))}
    namespaces = sorted(namespaces)
    (GENERATED / "_Namespaces.cs").write_text(
        "// Generated: every namespace the compiled blocks declare, visible to all blocks.\n"
        + "".join(f"global using {n};\n" for n in namespaces),
        encoding="utf-8",
        newline="\n",
    )
    for block, mode in picked:
        (GENERATED / f"{tag_for(block)}.cs").write_text(render(block, mode), encoding="utf-8", newline="\n")

    proc = subprocess.run(
        [dotnet(), "build", str(SAMPLES / "Samples.csproj"), "-c", args.configuration, "-nologo", "-v", "q", "-clp:NoSummary", "-p:TreatWarningsAsErrors=false"],
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        cwd=SAMPLES,
    )
    output = proc.stdout + proc.stderr

    failures: dict[str, list[str]] = {}
    harness: list[str] = []
    seen: set[str] = set()
    for raw in output.splitlines():
        line = raw.strip()
        if " error " not in line or line in seen:
            continue
        seen.add(line)
        m = ERROR_RE.match(line)
        if not m:
            harness.append(line)
            continue
        file = m.group("file").replace("\\", "/")
        if file.endswith(".md"):
            # #line paths resolve relative to the generated file's directory
            file = file.split(".github/samples/Generated/")[-1]
            if file.startswith(ROOT.as_posix() + "/"):
                file = file[len(ROOT.as_posix()) + 1 :]
            ln = int(m.group("line"))
            owner = next((b for b, _ in picked if b.path == file and b.start <= ln <= b.end), None)
            head = f"block at {file}:{owner.start}" if owner else "block"
            failures.setdefault(f"{file}:{owner.start if owner else ln}", []).append(f"`{file}:{ln}` {m.group('code')}: {m.group('msg')} ({head})")
        else:
            harness.append(line)

    ok = proc.returncode == 0 and not failures and not harness
    lines = ["# Sample compile report", ""]
    lines.append(f"{len(picked)} C# blocks compiled, {len(skipped)} skipped, {len(failures)} failing block(s)" + (", harness errors present." if harness else "."))
    lines.append("")
    if failures:
        lines += ["## Failing blocks", ""]
        for key in failures:
            lines.append(f"### {key}")
            lines += [f"- {e}" for e in failures[key]]
            lines.append("")
    if harness:
        lines += ["## Harness errors (not a block; fix .github/samples/)", ""]
        lines += [f"- `{h}`" for h in harness[:30]]
        lines.append("")
    if proc.returncode != 0 and not failures and not harness:
        lines += ["## Build output", "", "```", output.strip()[-3000:], "```", ""]
    if skipped:
        lines += ["## Skipped", ""] + [f"- {s}" for s in skipped] + [""]
    text = "\n".join(lines)
    print(text)
    if args.output:
        Path(args.output).write_text(text, encoding="utf-8")

    if ok and not args.keep:
        shutil.rmtree(GENERATED, ignore_errors=True)
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
