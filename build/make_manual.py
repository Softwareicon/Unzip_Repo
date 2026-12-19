"""
Converts docs/USER_MANUAL.md into the HTML manual shipped with the application
(src/ZipMaster.App/Docs/ZIPMASTER User Manual.html). Requires: pip install markdown
"""
import base64
import os

import markdown

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCE = os.path.join(ROOT, "docs", "USER_MANUAL.md")
TARGET = os.path.join(ROOT, "src", "ZipMaster.App", "Docs", "ZIPMASTER User Manual.html")
LOGO = os.path.join(ROOT, "src", "ZipMaster.App", "Assets", "LogoMark.png")

CSS = """
:root { --accent:#5B4CF0; --text:#1B1D26; --muted:#5D6170; --line:#E3E5EC; --bg:#F3F4F8; --card:#fff; }
@media (prefers-color-scheme: dark) {
  :root { --accent:#AFA6FF; --text:#F2F3F7; --muted:#B5B8C4; --line:#2F313A; --bg:#17181D; --card:#22232A; }
}
* { box-sizing: border-box; }
body { margin:0; background:var(--bg); color:var(--text);
       font: 15px/1.6 "Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif; }
header { background: linear-gradient(135deg,#4F6BFF,#7C3AED); color:#fff; padding:28px 0; }
header .wrap { display:flex; align-items:center; gap:18px; }
header img { width:56px; height:56px; border-radius:14px; background:rgba(255,255,255,.15); padding:4px; }
header h1 { margin:0; font-size:28px; }
header p { margin:2px 0 0; opacity:.9; }
.wrap { max-width: 920px; margin: 0 auto; padding: 0 24px; }
main { background:var(--card); border:1px solid var(--line); border-radius:12px; padding: 8px 36px 32px; margin: 24px auto 48px; }
h1 { font-size: 28px; } h2 { margin-top: 36px; padding-top: 8px; border-top: 1px solid var(--line); font-size: 21px; }
h3 { font-size: 17px; margin-top: 24px; }
a { color: var(--accent); }
table { border-collapse: collapse; width: 100%; margin: 12px 0 18px; font-size: 14px; }
th, td { border-bottom: 1px solid var(--line); padding: 8px 10px; text-align: left; vertical-align: top; }
th { color: var(--muted); font-weight: 600; font-size: 13px; }
code { background: rgba(91,76,240,.08); padding: 1px 6px; border-radius: 4px; font-family: "Cascadia Code", Consolas, monospace; font-size: 13px; }
blockquote { margin: 16px 0; padding: 10px 16px; border-left: 4px solid var(--accent); background: rgba(91,76,240,.06); border-radius: 0 8px 8px 0; }
hr { border: 0; border-top: 1px solid var(--line); margin: 24px 0; }
"""


def main():
    with open(SOURCE, encoding="utf-8") as f:
        text = f.read()
    # Drop the H1 and version line; they are shown in the header.
    lines = text.splitlines()
    body_md = "\n".join(lines[3:]) if lines and lines[0].startswith("# ") else text
    body = markdown.markdown(body_md, extensions=["tables", "fenced_code", "sane_lists"])
    with open(LOGO, "rb") as f:
        logo = base64.b64encode(f.read()).decode()
    html = f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>ZIPMASTER User Manual</title><style>{CSS}</style></head>
<body><header><div class="wrap"><img alt="" src="data:image/png;base64,{logo}"><div><h1>ZIPMASTER User Manual</h1>
<p>Version 1.0.0 · ZIPMASTER Software</p></div></div></header>
<div class="wrap"><main>{body}</main></div></body></html>
"""
    os.makedirs(os.path.dirname(TARGET), exist_ok=True)
    with open(TARGET, "w", encoding="utf-8") as f:
        f.write(html)
    print("Wrote", TARGET)


if __name__ == "__main__":
    main()
