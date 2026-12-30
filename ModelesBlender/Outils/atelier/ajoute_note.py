import json, sys
p = "C:/Users/alike/Documents/GitHub/Tunis-Noir/docs/Preuves/notes.json"
d = json.load(open(p, encoding="utf-8"))
for l in sys.stdin.buffer.read().decode("utf-8").strip().splitlines():
    n, note, zero, m = [x.strip() for x in l.split("|", 3)]
    d.setdefault(n, []).append({"note": int(note), "zeros": int(zero), "recu": int(note) >= 11 and zero == "0", "manque": m})
json.dump(d, open(p, "w", encoding="utf-8", newline="\n"), ensure_ascii=False, indent=2)
print({k: [(e["note"], e["recu"]) for e in v] for k, v in d.items()})
