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

Round UW1 (2026-12-08): the vertex guard. A body over GLYPHS_SAFE glyphs (see glyphs() below) stops the import and the check
alike (exit 2, naming the topic and its count): NGUI would draw nothing for it with an outlined label (AshfallUI's default label
style), as the Facilities page did at 4,526 glyphs. Split such a topic in two; DEVELOPER.md has the measurement.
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

# Round UW1: NGUI draws a panel's widgets that share a material in one draw call of fewer than 65,000 vertices
# (UIDrawCall.UpdateGeometry: else "Too many vertices on one panel" and nothing at all). A label draws 4 vertices a quad
# (NGUIText.Print: a quad a glyph, none for a space, a line break or a BBCode tag it reads), and an outline draws the label
# 5 times (UILabel.ApplyShadow 4 times): 20 a quad, so 3,249 quads at most. The import allows 80% of that, room for a longer
# edit. The window counts the same way (XUiC_ScCommunityGuide.cs: GuideSymbol and Glyphs; keep the two in step).
VERTEX_LIMIT = 65000
VERTS_OUTLINE = 20
GLYPHS_MAX = (VERTEX_LIMIT - 1) // VERTS_OUTLINE         # 3249
GLYPHS_SAFE = GLYPHS_MAX * 4 // 5                         # 2599
NO_QUAD = {0x20, 0x2009, 0x200A, 0x200B}                 # NGUIText.IsSpace: drawn as an advance, no quad
HEX = set("0123456789abcdefABCDEF")


def _is(ch, lower):
    return ch == lower or ch == lower.upper()


def symbol(text, index, state):
    """NGUIText.ParseSymbol (3.4), test for test (fix round 1): the index after the tag at index, or -1 when none starts there
    (the '[' is drawn). state is a dict with 'bold', 'underline' and 'strike', set as NGUI sets them. A bare [url] draws as text:
    an open url is only a lower case "url=" or an upper case "URL" and any character, up to the next ']' or the text's end."""
    length = len(text)
    if index + 3 > length or text[index] != "[":
        return -1
    c, c2 = text[index + 1], text[index + 2]
    if c2 == "]":
        if c in "-IiCcTt":
            return index + 3
        for k, key in (("b", "bold"), ("u", "underline"), ("s", "strike")):
            if _is(c, k):
                state[key] = True
                return index + 3
    if index + 4 > length:
        return -1
    c3 = text[index + 3]
    if c3 == "]":
        if c == "/":
            if c2 in "IiCcTt":
                return index + 4
            for k, key in (("b", "bold"), ("u", "underline"), ("s", "strike")):
                if _is(c2, k):
                    state[key] = False
                    return index + 4
        if c in HEX and c2 in HEX:
            return index + 4
    if index + 5 > length:
        return -1
    c4 = text[index + 4]
    if c4 == "]" and _is(c, "s") and _is(c2, "u") and (_is(c3, "b") or _is(c3, "p")):
        return index + 5
    if index + 6 > length:
        return -1
    if text[index + 5] == "]" and c == "/":
        if _is(c2, "s") and _is(c3, "u"):
            if _is(c4, "b") or _is(c4, "p"):
                return index + 6
        elif _is(c2, "u") and _is(c3, "r") and _is(c4, "l"):
            return index + 6
    if (c4 == "=" and c == "u" and c2 == "r" and c3 == "l") or (c == "U" and c2 == "R" and c3 == "L"):
        close = text.find("]", index + 4)
        return close + 1 if close != -1 else length
    if index + 8 > length:
        return -1
    if text[index + 7] == "]":
        return index + 8 if all(ch in HEX for ch in text[index + 1:index + 7]) else -1
    if index + 10 > length:
        return -1
    if text[index + 9] == "]":
        return index + 10 if all(ch in HEX for ch in text[index + 1:index + 9]) else -1
    return -1


def glyphs(text):
    """The quads a label draws for text (NGUIText.Print): one a glyph; none for a control character or a tag; none for a space,
    but under [u] or [s] a space is drawn ('_' or '-') and every glyph there gets a line quad too (2 a glyph); bold as a bitmap
    font draws it (4 a glyph, 8 with a line). An upper bound, never under: a dynamic font draws bold once, and a character the
    font lacks draws nothing. The guide's own words have no [b] (bold is written as gold)."""
    n, i = 0, 0
    state = {"bold": False, "underline": False, "strike": False}
    while i < len(text):
        ch = text[i]
        if ord(ch) < 32:
            i += 1
            continue
        nxt = symbol(text, i, state)
        if nxt >= 0:
            i = nxt
            continue
        line = state["underline"] or state["strike"]
        if line or ord(ch) not in NO_QUAD:
            n += (4 if state["bold"] else 1) * (2 if line else 1)
        i += 1
    return n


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
    # round UW1: the vertex guard (before anything is written)
    sizes = [(k, glyphs(body_text(b))) for k, _t, b in topics]
    over = [(k, n) for k, n in sizes if n > GLYPHS_SAFE]
    for k, n in over:
        print("guide_import: the topic %r is %d glyphs, over the limit of %d (%d with an outline: NGUI draws a panel under"
              " %d vertices, 20 a glyph) - split it" % (k, n, GLYPHS_SAFE, GLYPHS_MAX, VERTEX_LIMIT))
    if over:
        sys.exit(2)
    big = max(sizes, key=lambda s: s[1])
    print("guide_import: the longest body is %r, %d glyphs (limit %d)" % (big[0], big[1], GLYPHS_SAFE))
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
