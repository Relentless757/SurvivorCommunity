#!/usr/bin/env python3
"""
Round gd1 (2026-11-30): imports the Community Guide's words into Config/Localization.csv. Run from anywhere:

    python Tools/guide_import.py <the guide's draft .md> [--check]

The draft is Markdown, one section per topic, in the order the guide's topic list shows them:

    ## <key> | <Title>
    <the body: paragraphs separated by a blank line; a line starting "- " is a bullet>

<!-- ... --> comments (one line or several) and everything from a "## Notes for the reviewer" section on are never shipped, nor is
anything before the first topic. A key is lower case letters, digits and _. **Bold** shows gold. Paragraphs' own line breaks are
joined with spaces; bullets keep a line each, drawn with a gold dash.

It writes, and owns, every row whose key starts with scGuide_ (nothing else in the file changes):
    scGuide_order          the topics' keys in the draft's order, a comma list (NoTranslate: the window reads it, never shows it)
    scGuide_<key>_title    the topic's title (the list's row and the page's heading)
    scGuide_<key>_body     its text (line breaks written as \\n, which the game's CSV reader turns into new lines)
The rows go where the old scGuide_ rows were (else after scUiGuideEmpty, the guide's own words; else at the end). Running it again on
the same draft leaves the file byte for byte as it is, so a reviewed draft can be imported again at any time. --check writes nothing
and says whether the file is up to date (exit 1 when not).

The window (XUiC_ScCommunityGuide.cs) shows the topics in scGuide_order's order, 16 to a page; a client needs nothing from the server
(each machine's own Localization).
"""

import io
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
MOD = os.path.dirname(HERE)
CSV = os.path.join(MOD, "Config", "Localization.csv")

PREFIX = "scGuide_"
ORDER_KEY = PREFIX + "order"
ANCHOR = "scUiGuideEmpty"
GOLD = "CEB278"                          # the window's gold (206,178,120)
KEY_RE = re.compile(r"^[a-z][a-z0-9_]*$")
TOPIC_RE = re.compile(r"^##\s+([^|]+?)\s*\|\s*(.+?)\s*$")
NOTES_RE = re.compile(r"^##\s+Notes for the reviewer\s*$", re.I)


def strip_comments(text):
    """Every <!-- ... --> (across lines too) goes."""
    return re.sub(r"<!--.*?-->", "", text, flags=re.S)


def parse(draft):
    """The draft's topics: [(key, title, [body lines])], in order."""
    topics = []
    cur = None
    for line in strip_comments(draft).replace("\r\n", "\n").split("\n"):
        if NOTES_RE.match(line):
            break
        m = TOPIC_RE.match(line)
        if m:
            key, title = m.group(1).strip(), m.group(2).strip()
            if not KEY_RE.match(key):
                raise SystemExit("guide_import: bad topic key %r (lower case letters, digits and _ only)" % key)
            if any(k == key for k, _t, _b in topics):
                raise SystemExit("guide_import: the topic key %r appears twice" % key)
            cur = (key, title, [])
            topics.append(cur)
            continue
        if line.startswith("## "):
            raise SystemExit("guide_import: a section heading without ' | ': %r" % line)
        if cur is not None:
            cur[2].append(line.rstrip())
    return topics


def inline(s):
    """**bold** shows gold; nothing else is markup."""
    return re.sub(r"\*\*(.+?)\*\*", lambda m: "[%s]%s[-]" % (GOLD, m.group(1)), s)


def body_text(lines):
    """Paragraphs (their own line breaks joined with spaces) and bullet lines, as the label shows them: blocks apart by a blank line,
    bullets of one list on lines of their own."""
    blocks, para, bullets = [], [], []

    def flush():
        if para:
            blocks.append(" ".join(p.strip() for p in para))
            del para[:]
        if bullets:
            blocks.append("\n".join(bullets))
            del bullets[:]

    for raw in lines:
        s = raw.strip()
        if not s:
            flush()
            continue
        if s.startswith("- "):
            if para:
                flush()
            bullets.append("[%s]-[-] %s" % (GOLD, inline(s[2:].strip())))
            continue
        if bullets:
            if raw.startswith("  "):           # a bullet's wrapped line
                bullets[-1] += " " + inline(s)
                continue
            flush()
        para.append(inline(s))
    flush()
    return "\n\n".join(b for b in blocks if b)


def cell(v):
    if any(c in v for c in ',"'):
        return '"' + v.replace('"', '""') + '"'
    return v


def row(key, value, no_translate=False):
    if "\\" in value:
        raise SystemExit("guide_import: %s holds a backslash, which the game's CSV reader would take as an escape" % key)
    if "\n\n\n" in value:
        value = re.sub(r"\n{3,}", "\n\n", value)
    return "%s,UI,Guide,,%s,,%s" % (key, "x" if no_translate else "", cell(value.replace("\n", "\\n")))


def rows_for(topics):
    out = [row(ORDER_KEY, ",".join(k for k, _t, _b in topics), no_translate=True)]
    for key, title, body in topics:
        text = body_text(body)
        if not text:
            raise SystemExit("guide_import: the topic %r has no text" % key)
        if "{" in text or "}" in text or "{" in title:
            print("guide_import: warning - %r has a brace; the window shows it as written" % key)
        out.append(row(PREFIX + key + "_title", title))
        out.append(row(PREFIX + key + "_body", text))
    return out


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    check = "--check" in sys.argv
    if len(args) != 1:
        raise SystemExit(__doc__)
    with io.open(args[0], "r", encoding="utf-8") as f:
        topics = parse(f.read())
    if not topics:
        raise SystemExit("guide_import: no topics ('## key | Title') in %s" % args[0])
    with io.open(CSV, "r", encoding="utf-8-sig", newline="") as f:
        text = f.read()
    if "\r\n" in text:
        raise SystemExit("REFUSING: %s has CRLF lines" % CSV)
    lines = text.split("\n")
    first = next((i for i, l in enumerate(lines) if l.startswith(PREFIX)), None)
    kept = [l for l in lines if not l.startswith(PREFIX)]
    if first is not None:
        at = first                                   # where the old rows began (nothing before them was removed)
    else:
        anchor = next((i for i, l in enumerate(kept) if l.startswith(ANCHOR + ",")), None)
        at = anchor + 1 if anchor is not None else (len(kept) - 1 if kept and kept[-1] == "" else len(kept))
    new = rows_for(topics)
    out = "\n".join(kept[:at] + new + kept[at:])
    words = sum(len(re.sub(r"\[[0-9A-F]{6}\]|\[-\]", "", body_text(b)).split()) for _k, _t, b in topics)
    if check:
        same = out == text
        print("guide_import: %d topics, %d words - Localization.csv is %s" % (len(topics), words, "up to date" if same else "NOT up to date"))
        sys.exit(0 if same else 1)
    if out != text:
        with io.open(CSV, "w", encoding="utf-8-sig", newline="") as f:
            f.write(out)
    print("guide_import: %d topics (%s), %d words, %d rows - Localization.csv %s"
          % (len(topics), ", ".join(k for k, _t, _b in topics), words, len(new), "written" if out != text else "already up to date"))


if __name__ == "__main__":
    main()
