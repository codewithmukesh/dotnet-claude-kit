"""Shared Markdown code-fence parsing for the content-freshness scripts.

Used by check_package_freshness.py and compile_samples.py. Not a CLI.

The BAD/DON'T convention (what the kit's content actually does):

  1. A fenced block is wholly "bad" when the nearest non-blank line before the
     fence starts with a marker word (BAD, DON'T, WRONG, AVOID, or a cross
     emoji), after stripping Markdown decoration such as '#', '**', '>' and '-'.
  2. Inside a block, a line whose first token after the comment opener
     ('//', '#', '--' or '<!--') is BAD, DON'T, WRONG, AVOID or a cross emoji
     starts a bad region. The region runs to the end of the block, or until a
     line whose comment starts with DO, GOOD, RIGHT, OK or a tick emoji.
  3. A code line ending in a '// BAD' or '// DON'T' comment is a bad line on
     its own.
  4. A block preceded (anywhere on the previous non-blank line) by the HTML
     comment '<!-- compile: skip -->' is skipped by the sample compiler.

Bad lines are blanked, never removed, so line numbers stay stable.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field
from pathlib import Path

BAD_WORD = r"(?:BAD|DON'T|DONT|WRONG|AVOID|❌)"
GOOD_WORD = r"(?:DO|GOOD|RIGHT|OK|✅|✓)"

FENCE_RE = re.compile(r"^(?P<indent>[ \t]*)(?P<fence>`{3,}|~{3,})[ \t]*(?P<info>[^`\n]*)$")
BLOCK_BAD_RE = re.compile(rf"^{BAD_WORD}(?![\w'])")
LINE_BAD_RE = re.compile(rf"^(?://|#|--|<!--)\s*{BAD_WORD}(?![\w'])")
LINE_GOOD_RE = re.compile(rf"^(?://|#|--|<!--)\s*{GOOD_WORD}(?![\w'])")
TRAILING_BAD_RE = re.compile(rf"\S\s+//\s*{BAD_WORD}(?![\w'])")
PROSE_BAD_RE = re.compile(r"\b(?:BAD|DON'T)\b")
SKIP_RE = re.compile(r"<!--\s*compile:\s*skip\s*-->")


@dataclass
class Block:
    path: str            # repo-relative, forward slashes
    lang: str            # lower-case info string head, '' when absent
    start: int           # 1-based line number of the first content line
    lines: list[str]
    bad: list[bool]      # per line, True when excluded by the BAD/DON'T rule
    skip: bool = False   # explicit <!-- compile: skip -->
    ordinal: int = 0     # 1-based index among the file's code blocks

    @property
    def end(self) -> int:
        return self.start + max(len(self.lines) - 1, 0)

    def good_lines(self) -> list[str]:
        """Lines with bad ones blanked (line numbers preserved)."""
        return ["" if b else ln for ln, b in zip(self.lines, self.bad)]

    def has_good_code(self) -> bool:
        return any(ln.strip() and not b for ln, b in zip(self.lines, self.bad))


def _plain(text: str) -> str:
    return re.sub(r"^[\s#>*_`\-]+", "", text).replace("**", "").strip()


def _mark_bad(lines: list[str], whole_block_bad: bool) -> list[bool]:
    if whole_block_bad:
        return [True] * len(lines)
    flags: list[bool] = []
    in_bad = False
    for raw in lines:
        stripped = raw.strip()
        if LINE_BAD_RE.match(stripped):
            in_bad = True
        elif LINE_GOOD_RE.match(stripped):
            in_bad = False
        flags.append(in_bad or bool(TRAILING_BAD_RE.search(raw)))
    return flags


def iter_blocks(path: Path, root: Path) -> list[Block]:
    rel = path.relative_to(root).as_posix()
    text = path.read_text(encoding="utf-8")
    all_lines = text.splitlines()
    blocks: list[Block] = []
    i = 0
    while i < len(all_lines):
        m = FENCE_RE.match(all_lines[i])
        if not m:
            i += 1
            continue
        fence, indent = m.group("fence"), len(m.group("indent"))
        info = m.group("info").strip()
        lang = info.split()[0].lower() if info else ""
        # nearest non-blank line before the fence
        j = i - 1
        while j >= 0 and not all_lines[j].strip():
            j -= 1
        prev = all_lines[j] if j >= 0 else ""
        body: list[str] = []
        k = i + 1
        while k < len(all_lines):
            c = FENCE_RE.match(all_lines[k])
            if c and c.group("fence")[0] == fence[0] and len(c.group("fence")) >= len(fence) and not c.group("info").strip():
                break
            body.append(all_lines[k][indent:] if all_lines[k][:indent].strip() == "" else all_lines[k])
            k += 1
        blocks.append(
            Block(
                path=rel,
                lang=lang,
                start=i + 2,
                lines=body,
                bad=_mark_bad(body, bool(BLOCK_BAD_RE.match(_plain(prev))) or "❌" in prev),
                skip=bool(SKIP_RE.search(prev)),
                ordinal=len(blocks) + 1,
            )
        )
        i = k + 1
    for n, b in enumerate(blocks, 1):
        b.ordinal = n
    return blocks


def prose_lines(path: Path) -> list[tuple[int, str]]:
    """Non-fenced lines (1-based), excluding lines that carry a BAD/DON'T marker."""
    out: list[tuple[int, str]] = []
    fence: str | None = None
    for n, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        m = FENCE_RE.match(line)
        if m and (fence is None or (m.group("fence")[0] == fence[0] and not m.group("info").strip())):
            fence = None if fence else m.group("fence")
            continue
        if fence is None and not PROSE_BAD_RE.search(line):
            out.append((n, line))
    return out


def markdown_files(root: Path, patterns: list[str]) -> list[Path]:
    seen: dict[Path, None] = {}
    for pat in patterns:
        for p in sorted(root.glob(pat)):
            if p.is_file():
                seen[p] = None
    return list(seen)
