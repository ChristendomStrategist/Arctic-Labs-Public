#!/usr/bin/env python3
"""Build the three player guides and plain text installation guide from Markdown.
The pages are for reading with VoiceOver: in Safari it goes from heading to heading. Bold is left out of
them, because VoiceOver stops at every piece of bold text there, instead of reading the line in one go.
Both packagers run this script. Edit the Markdown in docs/ to change a guide.

Only what the documents use is understood (headings, paragraphs, lists of one level, bold, code and links); anything
else stops it.

usage: make-docs.py [output-directory]"""
import html, pathlib, re, sys

DOCS = pathlib.Path(__file__).resolve().parents[2] / "docs"

PAGE = """<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{title}</title>
<style>
:root {{ color-scheme: light dark; }}
body {{ font: 18px/1.5 -apple-system, "Segoe UI", sans-serif; max-width: 45em; margin: 0 auto; padding: 1em; }}
h2 {{ margin-top: 2em; border-bottom: 1px solid; }}
li {{ margin: 0.3em 0; }}
</style>
</head>
<body>
<main>
{body}
</main>
</body>
</html>
"""


def words(text):
    """One line of text: links stay, bold and code become plain"""
    out, at = [], 0
    for link in re.finditer(r"\[([^\]]+)\]\(([^)\s]+)\)", text):
        out += [plain(text[at:link.start()]), f'<a href="{html.escape(page(link[2]))}">{plain(link[1])}</a>']
        at = link.end()
    return "".join(out) + plain(text[at:])


def plain(text):
    text = re.sub(r"\*\*(.+?)\*\*", r"\1", text)
    text = re.sub(r"`([^`]+)`", r"\1", text)
    if re.search(r"[*`\[\]]", text):
        sys.exit(f"make-docs: not understood: {text}")
    return html.escape(text, quote=False)


def page(address):
    return address[:-3] + ".html" if address.endswith(".md") and "/" not in address else address


def convert(source):
    title, body, names, list_tag = None, [], set(), None
    for number, line in enumerate(source.split("\n"), 1):
        if not line:
            continue
        item = re.match(r"(-|\d+\.) (.+)", line)
        tag = ("ul" if item[1] == "-" else "ol") if item else None
        if list_tag and tag != list_tag:
            body.append(f"</{list_tag}>")
            list_tag = None
        heading = re.fullmatch(r"(#{1,3}) (.+)", line)
        if heading:
            level, text = len(heading[1]), plain(heading[2])
            if (level == 1) != (title is None):
                sys.exit(f"make-docs: line {number}: the first heading, and only that one, is the title")
            title = title or text
            name = re.sub(r"[^a-z0-9]+", "-", heading[2].lower().replace("'", "")).strip("-")
            if name in names:
                sys.exit(f"make-docs: line {number}: two headings have the name {heading[2]!r}")
            names.add(name)
            body.append(f'<h{level} id="{name}">{text}</h{level}>')
        elif item:
            if not list_tag:
                list_tag = tag
                body.append(f"<{tag}>")
            body.append(f"<li>{words(item[2])}</li>")
        elif re.match(r"[\s#|>+]|\d+\.\s|-{3}", line):
            sys.exit(f"make-docs: line {number}: not understood: {line}")
        else:
            body.append(f"<p>{words(line)}</p>")
    if list_tag:
        body.append(f"</{list_tag}>")
    return PAGE.format(title=title, body="\n".join(body))


def quick_install(source):
    """Put download addresses on separate lines so readers can skip or copy them."""
    text = re.sub(r"^#{1,3} ", "", source, flags=re.M).replace("**", "").replace("`", "")
    lines = []
    for line in text.splitlines():
        links = re.findall(r"\[([^\]]+)\]\(([^)\s]+)\)", line)
        for label, address in links:
            line = line.replace(f"[{label}]({address})", label)
        lines.append(line)
        lines.extend("   " + page(address) for _, address in links)
    return "\n".join(lines) + "\n"


if len(sys.argv) > 2:
    sys.exit("usage: make-docs.py [output-directory]")
out = pathlib.Path(sys.argv[1]) if len(sys.argv) == 2 else DOCS.parent / "rewrite/dist/docs"
out.mkdir(parents=True, exist_ok=True)
for name in ("features", "installation", "key-bindings"):
    source = DOCS / (name + ".md")
    markdown = source.read_text(encoding="utf-8")
    target = out / (name + ".html")
    target.write_text(convert(markdown), encoding="utf-8")
    print(f"Made {target.name}")
    if source.name == "installation.md":
        guide = out / "Quick-Install.txt"
        guide.write_text(quick_install(markdown), encoding="utf-8")
        print(f"Made {guide.name}")
