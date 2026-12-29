"""One-off helper: converts the project owner's master index (Markdown) into content/source/master-index.txt."""
import re, sys, json
text = None
for line in open(sys.argv[1], encoding="utf-8"):
    if "Complete English Grammar Master Index" not in line: continue
    try: o = json.loads(line)
    except ValueError: text = open(sys.argv[1], encoding="utf-8").read(); break
    c = o.get("message", {}).get("content") if isinstance(o.get("message"), dict) else None
    if isinstance(c, list): c = "\n".join(x.get("text", "") for x in c if isinstance(x, dict))
    if isinstance(c, str) and "### **80." in c: text = c; break
part, sec, out, n = "", 0, [], 0
for l in text.splitlines():
    if m := re.match(r"#+ \*\*Part (\d+)\. (.+?)\*\*", l):
        part = m[1]
        if int(part) > 11: break
        out.append(f"P|{part}|{m[2]}")
    elif m := re.match(r"### \*\*(\d+)\. (.+?)\*\*", l): sec = int(m[1]); out.append(f"S|{sec}|{m[2]}")
    elif sec and (m := re.match(r"- (.+)", l)): out.append(f"I|{m[1].strip()}"); n += 1
open(sys.argv[2], "w", encoding="utf-8").write("\n".join(out) + "\n"); print(n, "items")
