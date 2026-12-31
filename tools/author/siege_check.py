"""Checks Siege map guides. Usage: python tools/author/siege_check.py [map id ...]"""
import json, re, sys, pathlib, collections, difflib
sys.stdout.reconfigure(encoding="utf-8")
R = pathlib.Path(__file__).resolve().parents[2] / "data" / "siege"
OPS = {o["id"]: o for o in json.loads((R / "loadouts.json").read_text(encoding="utf8"))["operators"]}
EV = {}
if (R / "evidence.json").exists():
    for r in json.loads((R / "evidence.json").read_text(encoding="utf8"))["rounds"]: EV[r["id"]] = r
ATK = "entry second breach support flex intel flank clear vertical".split(); DEF = "anchor anchor2 roam shallow intel deny projectile area flex support".split()
STY = "ranked coordinated beginner aggressive intel utility bans".split(); EVI = "tournament explained adaptation ranked original historical review".split()
AT = "plan intel entry utility breach vertical flank time plant post switch solo".split(); DT = "plan openings hatches vertical intel deny area roam anchor late retake solo".split()

def check(p):
    e = []; T = lambda ok, s: ok or e.append(s); d = json.loads(p.read_text(encoding="utf8"))
    def txt(o, k, w, lo=20, hi=900):
        v = o.get(k); T(isinstance(v, str) and lo <= len(v) <= hi, f"{w}: '{k}' missing, too short or too long ({len(v) if isinstance(v,str) else 'none'})")
    T(d.get("schema") == "arcminute.siege-map/1", "schema"); T(d.get("id") == p.stem, "id must match the file"); txt(d, "about", "map", 60); T(re.fullmatch(r"\d{4}-\d\d-\d\d", d.get("checked", "")), "checked date"); T(isinstance(d.get("unsure"), list), "unsure list")
    rooms = {r["name"] for f in d["floors"] for r in f["rooms"]}; T(len(rooms) >= 8, "too few rooms"); T(all(f["id"] in ("B", "1F", "2F", "3F", "4F") for f in d["floors"]), "floor ids"); names = [r["name"] for f in d["floors"] for r in f["rooms"]]
    dup = [n for n, c in collections.Counter(names).items() if c > 1]; T(not dup, f"rooms used twice: {dup}")
    for l in d.get("links", []): T(l["from"] in rooms and l["to"] in rooms and l["kind"] in ("above", "stairs", "hatch"), f"link {l.get('from')} > {l.get('to')} names an unknown room or kind")
    src = {s["id"]: s for s in d["sources"]}; T(len(src) == len(d["sources"]) and len(src) >= 2, "needs two or more sources with unique ids")
    for s in d["sources"]: T(s["url"].startswith("https://") and s["kind"] in ("official", "match", "player", "guide", "community") and s.get("claim") and s.get("accessed"), f"source {s.get('id')}")
    allnames = []; ids = set()
    for s in d["sites"]:
        w = s["id"]; T(w.startswith(d["id"] + "-") and w not in ids, f"{w}: site id"); ids.add(w); T(set(s["rooms"]) <= rooms and len(s["rooms"]) == 2, f"{w}: rooms not in floors: {set(s['rooms']) - rooms}"); T(s["floor"] in ("B", "1F", "2F", "3F", "4F"), f"{w}: floor"); txt(s, "overview", w, 80); T(len(s["key"]) >= 3, f"{w}: key")
        for k in AT: txt(s["attack"], k, w + " attack")
        for k in DT: txt(s["defend"], k, w + " defend")
        T(len(s["attack"]["mistakes"]) >= 3 and len(s["attack"]["counter"]) >= 3, f"{w}: attack mistakes and counter need 3"); T(len(s["defend"]["mistakes"]) >= 3 and len(s["defend"]["adapt"]) >= 4 and len(s["defend"]["walls"]) >= 3, f"{w}: defend needs 3 mistakes, 4 adapt, 3 walls")
        for c in s["attack"]["counter"] + s["defend"]["adapt"]: T(c.get("if") and c.get("do"), f"{w}: if/do pair")
        for c in s["defend"]["walls"]: T(c.get("what") and c.get("why") and c.get("who"), f"{w}: wall entry")
        for sd, k in (("attack", "attack"), ("defence", "defend")):
            l = s["ops"][k]; T(len(l) >= 5 and len({o["op"] for o in l}) == len(l), f"{w}: ops.{k} needs 5 different operators")
            for o in l: T(o["op"] in OPS and OPS[o["op"]]["side"] == sd and len(o.get("why", "")) > 20, f"{w}: ops.{k} {o['op']}")
        T(len(s["audio"]) >= 3 and all(a.get("hear") and a.get("means") and a.get("do") for a in s["audio"]), f"{w}: audio")
        T(len(s["quiz"]) >= 4, f"{w}: quiz needs 4")
        for q in s["quiz"]: T(len(q["options"]) >= 3 and len(set(q["options"])) == len(q["options"]) and 0 <= q["right"] < len(q["options"]) and len(q.get("why", "")) > 15, f"{w}: quiz '{q.get('q','')[:40]}'")
        T({x["side"] for x in s["sense"]} >= {"attack", "defend"}, f"{w}: sense needs both sides")
        for x in s["sense"]: T(len(x["options"]) >= 3 and sum(o["mark"] >= 2 for o in x["options"]) >= 2 and all(o.get("do") and o.get("good") and o.get("bad") and 0 <= o["mark"] <= 3 for o in x["options"]) and x.get("state") and x.get("ask") and x.get("more") and x.get("flip"), f"{w}: sense '{x.get('ask','')[:40]}'")
        by = collections.Counter(x["side"] for x in s["strategies"]); T(by["attack"] >= 3 and by["defend"] >= 3, f"{w}: strategies {dict(by)}"); teams = {}
        for x in s["strategies"]:
            v = x["id"]; atk = x["side"] == "attack"; T(v.startswith(f"{w}-{'a' if atk else 'd'}-") and v not in ids, f"{v}: id"); ids.add(v); allnames.append(x["name"]); T(x["style"] in STY and x["evidence"] in EVI and x["level"] in (1, 2, 3) and x["named"] in ("arcminute", "community"), f"{v}: style, evidence, level or named")
            for k in "basis summary needs prep early mid late beat planb why weak good".split(): txt(x, k, v, 15)
            T(x["evidence"] in ("original", "review") or x["refs"], f"{v}: evidence '{x['evidence']}' needs refs")
            for r in x.get("refs", []): T(r in src or r in EV, f"{v}: unknown ref {r}")
            if x["evidence"] == "tournament": T(any(r in EV or src.get(r, {}).get("kind") == "match" for r in x["refs"]), f"{v}: tournament needs a match")
            if x["evidence"] == "explained": T(any(src.get(r, {}).get("kind") == "player" for r in x["refs"]), f"{v}: explained needs a player or coach source")
            T(len(x["turns"]) >= 2 and all(t.get("if") and t.get("do") for t in x["turns"]) and len(x["say"]) >= 2 and len(x["mistakes"]) >= 2 and len(x["bans"]) >= 1, f"{v}: turns, say, mistakes or bans too few")
            t = x["team"]; o5 = [m["op"] for m in t]; T(len(t) == 5 and len(set(o5)) == 5, f"{v}: five different operators needed"); key = tuple(sorted(o5)); T((x["side"], key) not in teams, f"{v}: same five as {teams.get((x['side'], key))}"); teams[(x["side"], key)] = v; side = "attack" if atk else "defence"
            for b in x["bans"]: T(b["op"] in o5 and b["swap"] in OPS and OPS[b["swap"]]["side"] == side and b["swap"] not in o5 and b.get("change"), f"{v}: ban swap {b.get('op')} > {b.get('swap')}")
            for m in t:
                q = f"{v}/{m['op']}"; T(m["op"] in OPS and OPS[m["op"]]["side"] == side, f"{q}: wrong side or unknown");
                if m["op"] not in OPS: continue
                T(m["gear"] in OPS[m["op"]]["gadgets"], f"{q}: gear '{m['gear']}' not in {OPS[m['op']]['gadgets']}"); T(m["role"] in (ATK if atk else DEF), f"{q}: role {m['role']}"); T(m["alt"] in OPS and OPS[m["alt"]]["side"] == side and m["alt"] not in o5, f"{q}: alt {m['alt']}")
                for k in "also job prep early mid late say swap".split(): txt(m, k, q, 6, 400)
    dup = [n for n, c in collections.Counter(allnames).items() if c > 1]; T(not dup, f"strategy names used twice: {dup}")
    # The same sentence in two sites means it was not written for the site.
    seen = {}
    def walk(o, site):
        if isinstance(o, dict): [walk(v, site) for v in o.values()]
        elif isinstance(o, list): [walk(v, site) for v in o]
        elif isinstance(o, str) and len(o) > 60:
            if o in seen and seen[o] != site: e.append(f"same text in {seen[o]} and {site}: {o[:70]}")
            seen[o] = site
    for s in d["sites"]: walk(s, s["id"])
    words = len(re.findall(r"\w+", json.dumps(d["sites"], ensure_ascii=False))); return e, len(d["sites"]), sum(len(s["strategies"]) for s in d["sites"]), words

if __name__ == "__main__":
    bad = 0
    for p in ([R / "maps" / f"{a}.json" for a in sys.argv[1:]] or sorted((R / "maps").glob("*.json"))):
        try: e, a, b, c = check(p)
        except Exception as x: e, a, b, c = [f"cannot read: {type(x).__name__} {x}"], 0, 0, 0
        bad += len(e); print(f"{p.stem}: {a} sites, {b} strategies, {c} words, {len(e)} problems"); [print("  -", x) for x in e[:40]]
    sys.exit(bool(bad))
