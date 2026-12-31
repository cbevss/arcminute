"""What each operator can do for a team, as weights from 1 (a little) to 3 (the reason to pick them). Writes data/siege/jobs.json."""
import json, pathlib
R = pathlib.Path(__file__).resolve().parents[2] / "data" / "siege"
JOBS = {
 "wall": ["attack", "Opens reinforced walls", "hard breach"], "hatch": ["attack", "Opens reinforced hatches", "hatch breach"], "soft": ["attack", "Opens soft walls and floors", "soft breach"], "clear": ["attack", "Destroys placed gadgets", "utility removal"], "emp": ["attack", "Switches off electronics", "electronics denial"], "scout": ["attack", "Finds defenders", "intel"], "flank": ["attack", "Watches the way behind", "flank watch"], "entry": ["attack", "Goes in first", "entry"], "cover": ["attack", "Blocks sightlines", "cover"], "plant": ["attack", "Helps the plant", "plant support"], "hold": ["attack", "Holds after the plant", "post-plant"],
 "deny": ["defence", "Stops hard breaches", "breach denial"], "drone": ["defence", "Stops drones", "drone denial"], "catch": ["defence", "Stops thrown gadgets", "projectile denial"], "watch": ["defence", "Finds attackers", "intel"], "slow": ["defence", "Slows or hurts a push", "area denial"], "trap": ["defence", "Punishes a careless entry", "traps"], "block": ["defence", "Closes doors and sightlines", "barriers"], "anchor": ["defence", "Stays and holds the site", "anchor"], "roam": ["defence", "Wastes time away from site", "roam"], "stall": ["defence", "Stops a late plant", "plant denial"], "heal": ["defence", "Keeps teammates alive", "healing"],
}
T = """
ace: wall3 hatch2 flank1 entry1 clear1 | thermite: wall3 plant2 hatch1 cover1 | hibana: wall2 hatch3 entry1 flank1 | maverick: wall2 hatch2 soft1 flank1 clear1
thatcher: emp3 clear1 flank1 soft1 | twitch: emp1 clear3 scout2 flank1 | brava: clear2 emp2 scout1 flank1 | flores: clear3 soft1 scout1 | kali: clear3 hatch1 soft1 flank1 | ram: clear2 soft3 cover1
zero: scout3 clear2 hold2 flank1 wall1 | iq: scout2 clear2 flank1 hold1 | dokkaebi: scout3 clear1 cover1 hold1 | jackal: scout3 entry2 flank1 | lion: scout3 plant2 entry1 flank1 | deimos: scout3 entry2 wall1 | solid-snake: scout3 entry2 clear1 hold1 | iana: scout3 entry3 clear1 | grim: scout2 hold2 plant1 flank1 wall1
nomad: flank3 hold3 entry1 soft1 | gridlock: flank3 hold3 plant1 clear1 cover1 | sens: cover3 plant3 wall1 flank1 | osa: cover3 plant2 hold2 flank1 | rauora: cover3 plant2 flank1 soft1 | glaz: cover2 scout1 hold1 flank1 | montagne: plant3 cover2 scout2 wall1 | blitz: entry3 cover1 scout1 | fuze: clear3 plant1 cover1 soft1 wall1
ash: entry3 soft3 clear1 flank1 | buck: soft3 clear1 entry1 flank1 | sledge: soft3 clear2 entry1 | zofia: soft2 clear2 entry2 wall1 flank1 | blackbeard: entry2 soft2 hold1 flank1 | capitao: plant3 hold2 cover2 clear1 wall1 | finka: entry2 plant1 clear2 cover1 | ying: entry3 plant2 cover1 wall1 | amaru: entry3 hatch1 wall1 | nokk: entry2 flank1 clear1 wall1 | striker: soft1 clear1 flank1 entry1 hatch1 cover1
bandit: deny3 roam1 slow1 stall1 | kaid: deny3 anchor2 slow1 stall1 | mute: deny2 drone3 anchor1 stall1 | mozzie: drone3 watch1 roam1 stall1 | solis: drone1 watch3 roam2 | vigil: roam3 drone1 | alibi: roam2 watch1 trap1 block1
jager: catch3 roam2 | wamai: catch3 anchor1 stall1 | aruni: catch2 slow2 watch1 anchor1 | azami: block3 anchor2 slow1 | castle: block3 anchor1 | mira: watch3 block2 anchor3 stall1 | goyo: stall3 slow2 block1 trap1 | smoke: stall3 slow3 anchor2 block1 | tachanka: stall3 slow2 anchor2 | noor: stall3 slow3 anchor2 block1 | tubarao: stall2 slow2 deny2 | echo: watch3 stall3 anchor2 | maestro: watch3 slow1 stall2 anchor3 | valkyrie: watch3 stall2 roam1 | skopos: watch3 anchor2 block1 | pulse: watch3 roam2 stall2 | warden: anchor2 stall1 watch1 block1
lesion: trap3 slow2 watch2 roam1 | ela: trap2 slow2 roam2 | kapkan: trap3 watch1 roam1 | frost: trap3 block1 anchor1 | thorn: trap2 slow3 watch1 anchor1 | fenrir: slow3 trap2 anchor2 watch1 | denari: slow3 trap2 watch1 roam1 block1 | melusi: slow3 watch2 anchor1 | clash: slow3 watch2 block2 anchor1 | caveira: roam3 watch1 | oryx: roam3 heal1 | rook: heal2 anchor3 stall1 | doc: heal3 anchor2 | thunderbird: heal3 anchor1 watch1 | sentry: anchor1 slow1 block1 stall1 trap1
"""
out = {}
for part in T.replace("\n", "|").split("|"):
    if ":" not in part: continue
    k, v = part.split(":"); out[k.strip()] = {x[:-1]: int(x[-1]) for x in v.split()}
ops = {o["id"]: o for o in json.loads((R / "loadouts.json").read_text(encoding="utf8"))["operators"]}
assert set(out) == set(ops), (set(ops) - set(out), set(out) - set(ops))
for k, v in out.items():
    for j in v: assert JOBS[j][0] == ops[k]["side"], (k, j)
    if "Hard Breach Charge" in ops[k]["gadgets"] and "wall" not in v and k != "capitao": print("note: could carry a hard breach charge:", k)
(R / "jobs.json").write_text(json.dumps({"schema": "arcminute.siege-jobs/1", "note": "Our own judgement of each operator's kit in Y11S4, not a statistic.", "jobs": [{"id": k, "side": a, "name": b, "short": c} for k, (a, b, c) in JOBS.items()], "operators": out}, indent=1), encoding="utf8", newline="\n"); print(len(out), "operators")
