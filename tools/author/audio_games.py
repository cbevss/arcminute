"""Writes data/audio/games/*.json: how each supported game's audio training differs. Run from the project folder."""
import json, os
OUT = "data/audio/games"; G = {}
def game(id, about, *presets): G[id] = dict(schema="arcminute.audio-game/1", game=id, about=about, presets=list(presets))
def p(id, name, about, drill, env, focus, level="intermediate", set=None, scale=None, moves=None, sounds=None, distract=None, room=None, full=None, none=None, speed=None, trials=None):
    t = {}
    for k, v in (("set", set), ("scale", scale), ("moves", moves), ("sounds", sounds), ("distract", distract), ("full", full), ("none", none), ("speed", speed)):
        if v is not None: t[k] = v
    o = dict(id=id, name=name, about=about, drill=drill, env=env, level=level, focus=focus, tune=t)
    if room: o["room"] = room
    if trials: o["trials"] = trials
    return o
STEPS_IN = ["walk", "crouch", "slow"]

game("r6siege", "Tight indoor rooms on several floors. Sound comes through floors, soft walls and doorways, and one step often decides a round.",
 p("above_below", "Boards Above, Concrete Below", "Someone moves on the floor above or below you. Every floor is the same wood, so only height tells them apart.", "whichfloor", "townhouse", ["vertical"], set=dict(similar=1, exact=1), moves=["walk", "crouch", "run"], room=dict(floor="wood")),
 p("overhead", "Straight Overhead", "Steps very close to straight above or below, the hardest place to judge.", "whichfloor", "office", ["vertical"], "advanced", dict(near=.5, far=4.5, similar=.5, window=5)),
 p("crouch", "Crouch Behind Drywall", "Slow, quiet crouch steps behind thin walls.", "partition", "bungalow", ["environment", "direction"], "advanced", dict(near=2, far=8, length=4, window=6), moves=["crouch", "slow"], room=dict(wall="plaster", floor="wood")),
 p("sprint", "Sprint and Freeze", "A sprint through the building that stops without warning. Aim where it stopped, not where it was going.", "partition", "office", ["environment", "tracking"], set=dict(length=3, speed=1.1, window=4), moves=["sprint", "run"], room=dict(floor="hollow")),
 p("creep", "Slow Creep", "The quietest movement, with long gaps between steps.", "partition", "townhouse", ["environment"], "advanced", dict(near=1.5, far=6, length=4.5, window=7), moves=["slow"], room=dict(floor="carpet"), full=8),
 p("stairs", "Stair Read", "Someone uses the stairs. Say which floor they end on.", "whichfloor", "townhouse", ["vertical"], "advanced", dict(length=3.5, window=5), moves=["walk", "run"], room=dict(floor="hollow")),
 p("doors", "Doorway Hold", "Several doors, a balcony and a window. Pre-aim the one they will use.", "exit", "kit", ["preaim"], set=dict(fakes=.35, size=.85, window=1.8), moves=["walk", "crouch", "run"], room=dict(wall="plaster", floor="wood")),
 p("fakes", "Shoulder and Rotate", "They stop at one door, then go round to another.", "exit", "kit", ["preaim", "tracking"], "advanced", dict(fakes=1, length=6, size=.8, window=1.6), moves=["run", "sprint"], room=dict(floor="hollow")),
 p("gadget", "Gadget Sounds", "Pick a device being placed or switched on out of steps and other equipment.", "signal", "office", ["discrimination"], set=dict(near=2, far=9, distract=3), sounds=["eq.deploy", "eq.activate", "eq.interact", "eq.throw", "step"]),
 p("reload", "Reload Behind the Wall", "Find a reload among other handling sounds, at close range.", "signal", "bungalow", ["discrimination"], "advanced", dict(near=2, far=7, distract=4, repeats=2, similar=1), sounds=["eq.reload", "eq.magout", "eq.swap", "eq.ads", "eq.rattle"]),
 p("pair", "Two Attackers", "Follow the first person while a second joins on the same ground.", "routes", "yard", ["multi"], set=dict(sources=2, similar=1, near=3, far=9), moves=["walk", "run"], room=dict(floor="concrete", size=.7)),
 p("corner", "Corner by Ear", "A person steps out close to the last sound you heard. Small target, little time.", "sight", "warehouse", ["preaim", "direction"], "advanced", dict(near=3, far=9, size=.75, window=1.3, delay0=.5, delay1=1.6), sounds=["step", "eq.gear", "eq.reload"], room=dict(floor="wood")),
 p("opening", "Hole, Hatch or Wall", "Did it come through a wall, a floor or an opening? Then aim at the opening.", "blocked", "townhouse", ["environment"], set=dict(block=.85, near=2, far=9), sounds=["eq.reload", "eq.deploy", "eq.interact"]),
 p("nearfar", "Next Room or Two Rooms Away", "Judge short indoor distances through open and closed rooms.", "nearfar", "office", ["distance"], set=dict(near=1.5, far=16, block=.5, exact=1), moves=["walk"]),
 p("noise", "Movement Under Fire", "Footsteps during distant shots and falling debris.", "partition", "townhouse", ["environment"], "advanced", dict(noise=12, near=2, far=9, window=5), moves=["walk", "run"], room=dict(ambience="machine")),
 p("approach", "Coming or Going", "Keep your crosshair on someone who closes in and backs off through rooms.", "follow", "townhouse", ["tracking"], set=dict(near=2, far=10, silence=.25, tol=18), moves=["walk", "crouch", "run"]))

game("valorant", "Clear, short-range footsteps in tight lanes. Walking is silent beyond a few metres, so the last loud step matters.",
 p("lane", "First Loud Step", "One short run, then silence. Aim at where it stopped.", "partition", "bungalow", ["direction", "environment"], set=dict(length=2.2, near=3, far=12, window=3.5), moves=["run"], room=dict(floor="concrete", wall="concrete")),
 p("walk", "Slow Walk", "Quiet walking close to you.", "blindturn", "yard", ["direction"], "advanced", dict(near=2, far=6, elev=0, repeats=4, length=.4), sounds=["step.concrete.slow", "step.tile.slow", "step.wood.slow"]),
 p("angle", "Hold by Sound", "Hold a tight angle and be on the right opening when they swing.", "exit", "kit", ["preaim"], set=dict(size=.75, window=1.2, fakes=.4, moving=.8), moves=["run", "slow"], room=dict(floor="tile", wall="concrete")),
 p("push", "Three Coming In", "Several runners arrive at once. Stay on the first.", "routes", "ring", ["multi"], "advanced", dict(sources=3, near=4, far=14, similar=.8), moves=["run"]),
 p("ability", "Ability Cue", "Pick one short device sound out of similar ones.", "signal", "yard", ["discrimination"], set=dict(near=4, far=14, distract=3, similar=1, repeats=2), sounds=["eq.activate", "eq.deploy", "eq.throw", "eq.swap", "eq.reload"]),
 p("reload", "Punish the Reload", "A reload close by, then a target. Fast shots count.", "sight", "yard", ["preaim", "reaction"], set=dict(near=4, far=12, delay0=.4, delay1=1, window=1.4, size=.8), sounds=["eq.reload"], room=dict(floor="concrete")),
 p("short", "Short Range Reads", "Quick left, right and rear calls at close range.", "blindturn", "calibration", ["direction"], set=dict(near=2, far=6, elev=0, length=.3, repeats=2, window=2.6), speed=.35))

game("cs2", "Steps differ clearly by surface, and running, walking and landing each tell you something.",
 p("surface", "Metal, Stone or Wood", "Find the steps on the ground you are told about.", "signal", "yard", ["discrimination"], set=dict(near=4, far=14, distract=2, similar=1, repeats=4), sounds=["step.metal.run", "step.concrete.run", "step.wood.run", "step.gravel.run", "step.tile.run"]),
 p("runwalk", "Run Then Walk", "They run, then drop to a walk. Track them through the quiet part.", "follow", "yard", ["tracking"], set=dict(silence=.3, near=4, far=14, tol=18), moves=["run", "slow"], room=dict(floor="concrete")),
 p("site", "Into the Site", "Wait on the entrance they choose. Fast, narrow peeks.", "exit", "kit", ["preaim"], "advanced", dict(size=.8, window=1.1, fakes=.5, moving=1), moves=["run", "walk"], room=dict(floor="concrete", wall="brick")),
 p("bomb", "Which One Was It", "Similar handling sounds from different directions.", "signal", "warehouse", ["discrimination"], "advanced", dict(near=4, far=16, distract=4, similar=1), sounds=["eq.magout", "eq.magin", "eq.swap", "eq.deploy", "eq.throw"]),
 p("distance", "Long, Mid or Close", "Running steps on concrete at map distances.", "nearfar", "yard", ["distance"], set=dict(near=4, far=28, exact=0, repeats=4), sounds=["step.concrete.run", "step.metal.run"]),
 p("tunnel", "Tunnel Echo", "Steps in hard, echoing passages where the room smears direction.", "partition", "tunnels", ["environment"], set=dict(near=4, far=16, length=3), moves=["run"], room=dict(reverb=1.4)),
 p("land", "Drop Down", "A single landing. Turn to it at once.", "blindturn", "yard", ["direction", "reaction"], "advanced", dict(near=3, far=14, elev=0, repeats=1, length=.4, window=2.4), sounds=["step.concrete.land", "step.metal.land", "step.wood.land"], speed=.3))

game("apex", "Fast movement in every direction, with slides, drops and several squads at once.",
 p("slide", "Slide Past", "Sliding and sprinting around you without a pause.", "follow", "ring", ["tracking"], set=dict(speed=1.25, near=3, far=16, tol=24, length=14), moves=["sprint", "slide", "run"]),
 p("climb", "Up and Over", "Quick changes between floors.", "whichfloor", "carpark", ["vertical"], set=dict(length=1.8, window=3.5, speed=1.2), moves=["sprint", "run"]),
 p("air", "Landing Zone", "Jumps and landings above and below you.", "blindturn", "ring", ["direction", "vertical"], set=dict(elev=55, near=4, far=24, repeats=2, length=.5), sounds=["step.dirt.land", "step.metal.land", "step.dirt.jump", "step.metal.slide"]),
 p("third", "Third Squad", "Three groups move at once. Stay on the first.", "routes", "ring", ["multi"], "advanced", dict(sources=4, near=5, far=22, speed=1.25, tol=20), moves=["sprint", "run"]),
 p("swap", "Swap Sides", "Sound, target, next sound. Little time between them.", "sight", "yard", ["preaim", "reaction"], set=dict(near=6, far=24, delay0=.3, delay1=.8, window=1.6, moving=1, size=1.1), sounds=["step", "eq.reload", "eq.activate"]),
 p("fight", "Fight in the Distance", "Name how far away a fight is.", "nearfar", "ring", ["distance"], set=dict(near=10, far=100, exact=1), sounds=["fight.burst", "fight.auto", "fight.far"]))

game("warzone", "From shots across a field to steps in the next room, with heavy background noise.",
 p("far", "Across the Map", "Shots between 20 and 100 metres away.", "nearfar", "ring", ["distance"], set=dict(near=20, far=100, exact=1, repeats=2), sounds=["fight.far", "fight.auto", "fight.burst"]),
 p("room", "Next Room", "Fast steps through a building.", "partition", "bungalow", ["environment"], set=dict(near=2, far=11, length=2.6, window=3.2), moves=["sprint", "run"], room=dict(floor="hollow")),
 p("floors", "Stairwell Push", "Which floor are they on? Fast movement, short time.", "whichfloor", "office", ["vertical"], set=dict(speed=1.2, length=2, window=3.2), moves=["sprint", "run", "walk"]),
 p("busy", "Steps Under Gunfire", "Find footsteps while weapons fire around you.", "signal", "yard", ["discrimination"], "advanced", dict(near=3, far=14, distract=5, noise=12), sounds=["step"], distract=["fight.far", "fight.burst", "fight.auto", "env.vehicle", "fight.explosion"]),
 p("squad", "Whole Squad", "Four people around you. Keep the first.", "routes", "yard", ["multi"], "advanced", dict(sources=4, near=4, far=20, speed=1.15), moves=["sprint", "run", "walk"]),
 p("chase", "Closing In", "Someone approaches and backs away. Stay on them.", "follow", "yard", ["tracking"], set=dict(near=3, far=22, speed=1.15, silence=.15), moves=["sprint", "run", "crouch"], room=dict(floor="gravel")))

game("fortnite", "Quick height changes, hollow structures and fights that turn around you in a second.",
 p("floors", "Above the Ramp", "Fast steps on hollow boards above, level or below.", "whichfloor", "townhouse", ["vertical"], set=dict(length=1.6, window=3, speed=1.2, near=.5, far=7), moves=["run", "sprint", "land"], room=dict(floor="hollow", wall="wood")),
 p("box", "Boxed In", "Someone circles a small wooden room. Aim through the wall.", "partition", "bungalow", ["environment"], set=dict(near=1.5, far=6, length=2.4, window=2.8), moves=["run", "sprint"], room=dict(wall="wood", floor="hollow", size=.8)),
 p("turns", "Quick Turns", "Close steps that change direction often.", "follow", "ring", ["tracking"], "advanced", dict(near=2, far=8, speed=1.2, tol=22), moves=["run", "sprint"]),
 p("build", "Build or Break", "Tell breaking material from handling sounds and steps.", "signal", "yard", ["discrimination"], set=dict(near=3, far=12, distract=3), sounds=["env.break", "env.wallhit", "eq.deploy", "step.hollow.run", "eq.reload"]),
 p("height", "High Ground", "Sounds well above and below you.", "blindturn", "ring", ["vertical", "direction"], set=dict(elev=65, near=3, far=14, repeats=3), sounds=["step.hollow.land", "eq.reload", "env.break", "eq.deploy"]),
 p("edit", "Open Then Shoot", "A sound right beside you, then a target.", "sight", "yard", ["preaim", "reaction"], set=dict(near=3, far=9, delay0=.3, delay1=.7, window=1.2, size=1.2), sounds=["eq.activate", "step", "env.break"], room=dict(floor="hollow")))

game("tarkov", "Quiet, slow and tense. Cloth, a loose strap or one careful step is all you get.",
 p("quiet", "One Careful Step", "Very quiet movement on noisy ground, with long pauses.", "partition", "office", ["environment"], "advanced", dict(near=2, far=10, length=5, window=8), moves=["slow", "crouch"], room=dict(floor="debris")),
 p("gear", "Cloth and Straps", "Small equipment sounds among each other.", "signal", "bungalow", ["discrimination"], "advanced", dict(near=2, far=9, distract=3, similar=1, repeats=3, window=7), sounds=["eq.gear", "eq.rattle", "eq.ads", "eq.click", "eq.magout"]),
 p("ground", "What They Walk On", "Find the steps on the ground you are told about.", "signal", "yard", ["discrimination"], set=dict(near=4, far=16, distract=3, similar=1, repeats=5, window=7), sounds=["step.gravel.walk", "step.glass.walk", "step.wood.walk", "step.metal.walk", "step.grass.walk"]),
 p("inout", "In From Outside", "Movement between a street and the shops beside it.", "partition", "street", ["environment"], set=dict(near=3, far=16, length=5, window=7), moves=["walk", "slow", "run"]),
 p("rooms", "Three Rooms Deep", "Through walls, doorways or straight: say which, then aim.", "blocked", "office", ["environment"], "advanced", dict(near=4, far=18, block=.85, repeats=2), sounds=["eq.gear", "eq.reload", "env.dooropen"]),
 p("stop", "They Stopped Too", "Steps go silent whenever you might notice.", "follow", "yard", ["tracking"], "advanced", dict(silence=.45, near=4, far=16, tol=20, length=16), moves=["walk", "slow"], room=dict(floor="gravel")))

game("hunt", "Mostly silence. A twig, a splash or a shot far away carries a long way.",
 p("far", "One Shot, Far Off", "Judge a single distant shot.", "nearfar", "woods", ["distance"], set=dict(near=15, far=58, repeats=1, exact=1, window=9), sounds=["fight.close", "fight.quiet"]),
 p("water", "Through the Shallows", "Pick steps in water, mud or on boards.", "signal", "woods", ["discrimination"], set=dict(near=6, far=24, distract=2, similar=1, repeats=5, window=8), sounds=["step.water.walk", "step.mud.walk", "step.hollow.walk", "step.grass.walk"]),
 p("twig", "Something Moved", "One quiet sound from any side, in wind and rain.", "blindturn", "woods", ["direction"], "advanced", dict(near=8, far=30, elev=0, repeats=2, noise=6, window=6), sounds=["step.debris.crouch", "eq.rattle", "eq.gear", "step.water.slow"], distract=["env.wind", "env.rain", "env.water"]),
 p("stalk", "Stalked", "Slow steps circle you in the trees.", "follow", "woods", ["tracking"], set=dict(near=6, far=20, silence=.35, speed=.85, length=16, tol=20), moves=["walk", "crouch", "slow"]),
 p("signs", "Read the Compound", "Doors, glass and chains: find the one you were told about.", "signal", "street", ["discrimination"], set=dict(near=6, far=20, distract=3, window=7), sounds=["env.dooropen", "env.glass", "eq.rattle", "env.fall", "env.break"]))

game("arcraiders", "Machines and people share the same open ground.",
 p("machine", "Person or Machine", "Find human steps under the noise of machines.", "signal", "yard", ["discrimination"], set=dict(near=5, far=20, distract=3, noise=10), sounds=["step", "eq.interact"], distract=["env.machine", "env.hum", "env.vehicle", "fight.mech"]),
 p("scrap", "Scrap Yard", "Someone crosses debris behind cover.", "partition", "warehouse", ["environment"], set=dict(near=4, far=18, length=4), moves=["run", "walk", "crouch"], room=dict(floor="debris")),
 p("above", "Overhead Threat", "Sounds high above and level with you.", "blindturn", "ring", ["vertical", "direction"], set=dict(elev=70, near=6, far=30, repeats=3), sounds=["fight.mech", "eq.activate", "fight.burst"]),
 p("exit", "Before the Exit", "Someone reaches the way out first. Which way will they come?", "exit", "kit", ["preaim"], set=dict(fakes=.3, length=6, size=1, window=2.2), moves=["run", "walk"], room=dict(floor="metal", wall="metal", ambience="machine")))
game("arenabreakout", "Slow indoor searches with heavy gear and many surfaces.",
 p("search", "Someone Searching", "Handling sounds from another room.", "blocked", "bungalow", ["environment"], set=dict(near=3, far=12, block=.8), sounds=["eq.interact", "eq.gear", "eq.magin"]),
 p("heavy", "Heavy Gear", "Weighty steps that stop and start.", "partition", "office", ["environment"], set=dict(near=3, far=14, length=4.5, window=6), moves=["heavy", "crouch"], room=dict(floor="concrete")),
 p("floor", "One Flight Up", "Heavy steps above or below in a concrete block.", "whichfloor", "office", ["vertical"], set=dict(length=3, window=6), moves=["heavy", "walk"], room=dict(floor="concrete")),
 p("range", "How Far Is That Shot", "Quiet and loud shots at 8 to 45 metres.", "nearfar", "yard", ["distance"], set=dict(near=8, far=30, exact=1), sounds=["fight.quiet", "fight.close"]))
game("bf2042", "Vehicles, wind and huge distances hide the few steps that matter.",
 p("vehicle", "Engine Nearby", "Steps next to a running vehicle.", "signal", "yard", ["discrimination"], "advanced", dict(noise=16, distract=3, near=4, far=16), sounds=["step"], distract=["env.vehicle", "env.wind", "fight.far"]),
 p("range", "Open Field", "Fire between 25 and 100 metres.", "nearfar", "ring", ["distance"], set=dict(near=25, far=100, exact=1), sounds=["fight.auto", "fight.explosion", "fight.far"]),
 p("sprint", "Sprint Past Cover", "Fast movers on open ground.", "follow", "ring", ["tracking"], set=dict(near=6, far=26, speed=1.15, noise=6), moves=["sprint", "run"]),
 p("storm", "In the Storm", "Direction calls in rain and wind.", "blindturn", "ring", ["direction"], set=dict(noise=15, near=5, far=30, repeats=3, elev=20), distract=["env.rain", "env.wind", "env.thunder"]))
game("bf6", "Close street fights inside a loud battle.",
 p("street", "Side Street", "Movement between shops and a road.", "partition", "street", ["environment"], set=dict(near=4, far=18, length=3, noise=8), moves=["run", "sprint"]),
 p("breach", "Which Wall Breaks", "Breaking material from any side.", "blindturn", "yard", ["direction", "reaction"], set=dict(near=3, far=14, repeats=1, window=2.8, elev=15), sounds=["env.break", "env.wallhit", "fight.explosion"], speed=.3),
 p("clear", "Clear the Room", "Hold the ways in while the battle goes on.", "exit", "kit", ["preaim"], set=dict(noise=10, length=4, fakes=.3, window=1.7), moves=["run", "sprint"], room=dict(wall="brick", floor="debris")),
 p("squad", "Squad Steps", "Follow one runner among several.", "routes", "yard", ["multi"], set=dict(sources=3, near=4, far=18, noise=5), moves=["run", "sprint"], room=dict(floor="debris")))
game("bo7", "Very fast rooms: slides, dives and doors on every side.",
 p("slide", "Slide In", "Sliding and sprinting between rooms.", "partition", "bungalow", ["environment"], set=dict(length=1.8, near=2, far=9, window=2.4, speed=1.2), moves=["sprint", "slide"], room=dict(floor="tile"), none=45),
 p("peek", "Door Peek", "The way in is open for less than a second and a half.", "exit", "kit", ["preaim", "reaction"], "advanced", dict(window=1.1, length=3, speed=1.25, moving=1, fakes=.2), moves=["sprint", "run"], room=dict(size=.85, floor="tile")),
 p("spin", "Behind You", "Short sounds, answered within two seconds.", "blindturn", "yard", ["direction", "reaction"], set=dict(near=2, far=10, elev=0, repeats=1, window=2, length=.4), speed=.4),
 p("chain", "Next One", "A sound and a target, again and again.", "sight", "yard", ["preaim"], set=dict(delay0=.3, delay1=.6, window=1.1, near=4, far=14, moving=1), sounds=["step", "eq.reload"]))
game("mw3_2023", "Quick lanes with loud boots and frequent reloads.",
 p("boots", "Loud Boots", "Heavy running from one room to the next.", "partition", "office", ["environment"], set=dict(length=2.4, near=3, far=14, window=3), moves=["sprint", "heavy"], room=dict(floor="metal")),
 p("reload", "Caught Reloading", "A reload, then a moving target.", "sight", "warehouse", ["preaim", "reaction"], set=dict(near=5, far=16, delay0=.4, delay1=.9, window=1.3, moving=1), sounds=["eq.reload", "eq.magout"]),
 p("lanes", "Two Lanes", "Two runners in parallel lanes.", "routes", "yard", ["multi"], set=dict(sources=2, near=5, far=16, speed=1.2, similar=1), moves=["sprint", "run"], room=dict(floor="concrete")),
 p("vent", "Under the Vent", "Sort steps from a loud machine room.", "signal", "warehouse", ["discrimination"], set=dict(noise=12, distract=3, near=4, far=14), sounds=["step", "eq.reload"], distract=["env.vent", "env.machine", "env.hum"]))
game("dayz", "Long waits in quiet country, broken by one clue.",
 p("wait", "Long Wait", "Up to eight seconds of nothing, then one sound.", "blindturn", "woods", ["direction"], set=dict(delay0=3, delay1=8, near=6, far=35, repeats=1, elev=0, window=6), sounds=["step.grass.walk", "env.fall", "eq.reload", "step.debris.walk"], trials=10),
 p("treeline", "Steps in the Trees", "Follow slow steps on grass and dirt.", "follow", "woods", ["tracking"], set=dict(near=6, far=24, speed=.9, silence=.25, length=18), moves=["walk", "run"], room=dict(floor="grass")),
 p("shot", "Count the Metres", "Single shots from 15 to 58 metres.", "nearfar", "woods", ["distance"], "advanced", dict(near=15, far=58, repeats=1, exact=1), sounds=["fight.close", "fight.quiet"]),
 p("house", "Someone in the House", "Slow steps on old boards, above or below.", "whichfloor", "townhouse", ["vertical"], set=dict(length=4, window=8, similar=1), moves=["walk", "slow"], room=dict(floor="hollow")))
game("deadlock", "Three lanes, rooftops and movement above you.",
 p("roof", "On the Roof", "Movement above, level and below.", "whichfloor", "carpark", ["vertical"], set=dict(length=2.4, window=4, speed=1.15), moves=["run", "sprint", "slide"]),
 p("dash", "Dash and Slide", "Fast arcs around you.", "follow", "ring", ["tracking"], set=dict(near=4, far=18, speed=1.3, tol=24), moves=["sprint", "slide"]),
 p("cast", "Which Effect", "Pick one short effect from similar ones.", "signal", "street", ["discrimination"], set=dict(near=5, far=18, distract=3, similar=.7), sounds=["eq.activate", "eq.throw", "eq.deploy", "fight.mech", "env.wallhit"]),
 p("order", "What Happened Where", "Remember a fight's sounds in order.", "echo", "ring", ["memory"], set=dict(seq=5, near=6, far=18, elev=30), sounds=["eq.activate", "fight.burst", "fight.impact", "env.wallhit"]))
game("deltaforce", "Wide fields that end in tight buildings.",
 p("field", "Shots From the Field", "Fire at 20 to 100 metres.", "nearfar", "ring", ["distance"], set=dict(near=20, far=100, exact=0), sounds=["fight.auto", "fight.close", "fight.burst"]),
 p("indoor", "Inside the Bunker", "Steps along hard corridors.", "partition", "tunnels", ["environment"], set=dict(near=4, far=16, length=3.4), moves=["run", "walk", "crouch"]),
 p("way", "Wall or Corridor", "Say how the sound reached you.", "blocked", "tunnels", ["environment"], set=dict(near=4, far=18), sounds=["eq.reload", "fight.quiet", "eq.deploy"]),
 p("team", "Three Operators", "Stay with the first of three.", "routes", "ring", ["multi"], set=dict(sources=3, near=5, far=18), moves=["run", "walk"]))
game("destiny2", "Bright, layered fights with jumps and floating targets.",
 p("layers", "Under the Effects", "Steps below a wash of effects.", "signal", "warehouse", ["discrimination"], set=dict(noise=9, distract=4, near=4, far=16), sounds=["step", "eq.reload"], distract=["fight.mech", "eq.activate", "fight.burst", "env.hum"]),
 p("jump", "Jump and Land", "Take-off and landing around you.", "blindturn", "ring", ["direction", "vertical"], set=dict(elev=40, near=4, far=16, repeats=2), sounds=["step.concrete.jump", "step.concrete.land", "step.metal.land"]),
 p("slide", "Shoulder Slide", "Slides that end in a doorway.", "exit", "kit", ["preaim"], set=dict(speed=1.2, length=3.4, window=1.5, moving=.8), moves=["sprint", "slide"], room=dict(floor="metal", wall="metal")),
 p("special", "Heard the Swap", "A swap or a charge, then the target.", "sight", "yard", ["preaim"], set=dict(near=5, far=18, delay0=.7, delay1=1.6, moving=.8, window=1.8), sounds=["eq.swap", "eq.activate"]))
game("doometernal", "Constant movement with a dozen threats and no quiet moment.",
 p("horde", "In the Horde", "Four movers at close range.", "routes", "ring", ["multi"], set=dict(sources=4, near=3, far=12, speed=1.3, tol=26, length=11), moves=["sprint", "heavy", "land"]),
 p("order", "Kill Order", "Hold a row of sounds in your head.", "echo", "ring", ["memory"], "advanced", dict(seq=6, near=5, far=14, elev=30, delay0=.3, window=10), sounds=["fight.mech", "env.wallhit", "fight.impact", "eq.activate"]),
 p("behind", "Behind You, Now", "Loud, short sounds, answered in under two seconds.", "blindturn", "ring", ["direction", "reaction"], set=dict(near=2, far=9, repeats=1, window=1.9, elev=35), sounds=["fight.impact", "env.wallhit", "step.metal.land"], speed=.45, full=10, none=75),
 p("orbit", "Orbit", "Keep a fast heavy mover centred.", "follow", "ring", ["tracking"], set=dict(near=3, far=10, speed=1.35, tol=28), moves=["heavy", "sprint"]))
game("haloinfinite", "Mid-range arenas with ramps, lifts and long jumps.",
 p("ramp", "Ramp Above", "Movement on the ramps around you.", "whichfloor", "carpark", ["vertical"], set=dict(length=2.6, window=4), moves=["run", "heavy"], room=dict(floor="metal")),
 p("strafe", "Strafing Steps", "Steady movement at mid range.", "follow", "yard", ["tracking"], set=dict(near=6, far=16, tol=16), moves=["run"], room=dict(floor="metal")),
 p("pickup", "Who Took It", "A pick-up sound on the far side.", "signal", "yard", ["discrimination"], set=dict(near=7, far=20, distract=3), sounds=["eq.interact", "eq.swap", "eq.activate", "step.metal.run"]),
 p("ways", "Four Ways In", "Hold the middle and read each entrance.", "exit", "kit", ["preaim"], set=dict(length=5, window=2.4, size=1.15, moving=.6), moves=["run"], room=dict(floor="metal", wall="concrete", size=1.2)))
game("helldivers2", "Swarms from all sides under constant explosions.",
 p("swarm", "Edges of the Swarm", "Which side is the nearest one on?", "blindturn", "ring", ["direction"], set=dict(noise=14, near=3, far=16, distract=2, elev=0, repeats=4), sounds=["step.dirt.heavy", "step.sand.heavy", "fight.mech"], distract=["fight.explosion", "fight.auto", "env.wind"]),
 p("heavy", "The Big One", "One heavy walker among light ones.", "routes", "ring", ["multi"], set=dict(sources=3, near=5, far=20, speed=.8, similar=0), moves=["heavy", "light", "run"]),
 p("range", "Danger Close", "How far away did that land?", "nearfar", "ring", ["distance"], set=dict(near=5, far=80, exact=0, repeats=1), sounds=["fight.explosion"]),
 p("under", "Under the Barrage", "Pick a device out of a barrage.", "signal", "ring", ["discrimination"], "advanced", dict(noise=16, distract=5), sounds=["eq.activate", "eq.deploy", "eq.reload"], distract=["fight.explosion", "fight.auto", "fight.burst"]))
game("marvelrivals", "Loud team fights with flyers and quick flanks.",
 p("flyer", "Flyer", "Sounds high above and passing by.", "blindturn", "ring", ["vertical", "direction"], set=dict(elev=70, near=5, far=22, repeats=3), sounds=["eq.activate", "fight.mech", "fight.burst"]),
 p("flank", "Flank From Behind", "Fast steps, often behind you.", "sight", "street", ["preaim"], set=dict(near=4, far=14, delay0=.4, delay1=1, window=1.6, moving=1, size=1.2), sounds=["step"]),
 p("ult", "One Voice in the Noise", "One effect to find while everyone fights.", "signal", "street", ["discrimination"], "advanced", dict(distract=5, noise=12, similar=.5), sounds=["eq.activate", "fight.mech", "eq.throw", "env.wallhit"]),
 p("team", "Peel for One", "Follow one runner through a team fight.", "routes", "ring", ["multi"], set=dict(sources=4, near=4, far=15, noise=6), moves=["run", "sprint", "heavy"]))
game("overwatch2", "Every character sounds different, and enemies come from above.",
 p("who", "Light or Heavy", "Find the weight of step you were told about.", "signal", "yard", ["discrimination"], set=dict(distract=3, similar=1, repeats=4, near=4, far=14), sounds=["step.concrete.heavy", "step.concrete.light", "step.concrete.run", "step.concrete.slide"]),
 p("high", "High Ground", "Which level are they on?", "whichfloor", "carpark", ["vertical"], set=dict(length=2.2, window=3.6), moves=["heavy", "light", "run"]),
 p("flank", "Flanker", "Steps that slip round behind you.", "follow", "street", ["tracking"], set=dict(near=3, far=13, silence=.2, tol=20), moves=["light", "run"]),
 p("order", "Call Them Out", "Remember where each cue came from.", "echo", "calibration", ["memory"], set=dict(seq=5, near=4, far=7, delay0=1), sounds=["eq.activate", "eq.deploy", "eq.throw", "fight.mech"]))
game("pubg", "Long quiet stretches, then steps on the stairs.",
 p("crack", "Where Was That Shot", "Direction of single shots far away.", "blindturn", "ring", ["direction"], set=dict(near=25, far=90, repeats=1, elev=0, window=5), sounds=["fight.close", "fight.far", "fight.quiet"]),
 p("range", "Range the Shot", "Metres, from one shot.", "nearfar", "ring", ["distance"], "advanced", dict(near=20, far=100, repeats=1, exact=1), sounds=["fight.close", "fight.far"]),
 p("stairs", "On the Stairs", "Bare wooden stairs in a small house.", "whichfloor", "townhouse", ["vertical"], set=dict(length=3, window=5, exact=1), moves=["walk", "run", "crouch"], room=dict(floor="wood")),
 p("grass", "Crawling Closer", "Quiet steps in grass, close to you.", "follow", "woods", ["tracking"], set=dict(near=3, far=10, speed=.7, silence=.2, tol=20), moves=["crouch", "slow"], room=dict(floor="grass")))
game("quakechampions", "Item timing and jump sounds in a hard, echoing arena.",
 p("item", "Item Taken", "A pick-up somewhere in the arena.", "blindturn", "warehouse", ["direction"], set=dict(near=5, far=18, repeats=1, window=2.6, elev=25), sounds=["eq.interact", "eq.activate", "tone.beep"], speed=.35),
 p("jump", "Jump Rhythm", "Follow landings at high speed.", "follow", "ring", ["tracking"], "advanced", dict(speed=1.5, near=5, far=18, tol=22), moves=["land", "sprint"]),
 p("levels", "Three Levels", "Above, level or below at full speed.", "whichfloor", "carpark", ["vertical"], "advanced", dict(length=1.4, window=2.6, speed=1.4), moves=["sprint", "land"], room=dict(floor="metal")),
 p("intercept", "Meet Them There", "Pre-aim the way out of the corridor.", "exit", "kit", ["preaim"], set=dict(speed=1.4, length=3.5, window=1.2, moving=1), moves=["sprint"], room=dict(floor="metal", wall="metal", reverb=1.3)))
game("readyornot", "Slow, careful rooms where a voice, a door or a safety catch matters.",
 p("door", "Behind This Door", "Closed rooms: through the door or round it?", "blocked", "bungalow", ["environment"], set=dict(near=2, far=10, block=.9), sounds=["eq.click", "eq.interact", "eq.rattle"]),
 p("still", "Someone Is Here", "One very quiet sound in a silent house.", "partition", "townhouse", ["environment"], "advanced", dict(near=1.5, far=9, length=2.5, window=9), moves=["slow", "crouch"], room=dict(floor="carpet", noise=-60), full=8),
 p("tell", "Surrender or Draw", "Tell a dropped object from a weapon being readied.", "signal", "bungalow", ["discrimination"], set=dict(near=2, far=8, distract=2, similar=1, repeats=2), sounds=["env.fall", "eq.swap", "eq.magin", "eq.click"]),
 p("wait", "Do Not Rush", "React only to the right sound. Many rounds are traps.", "tone", "calibration", ["reaction"], "advanced", dict(silence=.3, distract=1, choices=2, delay0=1.5, delay1=6, window=1.2)))
game("rust", "Open ground, sudden shots and people outside your walls.",
 p("outside", "Outside the Walls", "Steps circle a small metal building. Aim through the wall.", "partition", "bungalow", ["environment"], set=dict(near=3, far=10, length=4), moves=["run", "walk", "crouch"], room=dict(wall="metal", floor="wood", size=.8)),
 p("shot", "Shot From Where", "Shots from any side at long range.", "blindturn", "ring", ["direction"], set=dict(near=15, far=80, repeats=1, elev=0), sounds=["fight.close", "fight.auto", "fight.quiet"]),
 p("door", "Door Camper", "Someone waits by one of the ways in.", "exit", "kit", ["preaim"], set=dict(length=6, fakes=.6, window=1.6), moves=["walk", "crouch"], room=dict(floor="gravel", wall="metal")),
 p("ground", "Gravel or Grass", "Follow steps from one surface to another.", "signal", "yard", ["discrimination"], set=dict(distract=2, similar=1, repeats=5, near=4, far=16), sounds=["step.gravel.run", "step.grass.run", "step.sand.run", "step.metal.run"]))
game("sandstorm", "Hard-hitting indoor fights with loud weapons and thin walls.",
 p("thin", "Thin Walls", "Steps through plaster and wood.", "partition", "bungalow", ["environment"], set=dict(near=2, far=11, length=3, noise=5), moves=["walk", "run", "crouch"], room=dict(wall="plaster", floor="debris")),
 p("after", "After the Blast", "Hear steps again after an explosion.", "signal", "street", ["discrimination"], "advanced", dict(distract=3, noise=10, near=3, far=12), sounds=["step", "eq.reload"], distract=["fight.explosion", "env.break", "fight.auto"]),
 p("stack", "Stacked Outside", "They wait, then come in together with a sound.", "exit", "kit", ["preaim"], set=dict(length=4, fakes=.4, window=1.5, size=.9), moves=["walk", "heavy"], room=dict(wall="brick", floor="debris")),
 p("floor", "Floor Above", "Boots on concrete above and below.", "whichfloor", "office", ["vertical"], set=dict(length=2.8, window=5, noise=5), moves=["heavy", "run"], room=dict(floor="concrete")))
game("squad", "Large distances and long patience, with vehicles in the background.",
 p("contact", "Contact, How Far", "Fire at 30 to 100 metres.", "nearfar", "ring", ["distance"], "advanced", dict(near=30, far=100, exact=1, repeats=2), sounds=["fight.burst", "fight.far", "fight.auto"]),
 p("bearing", "Give a Bearing", "Very precise direction calls. Accuracy counts, speed does not.", "blindturn", "ring", ["direction"], set=dict(near=20, far=90, repeats=4, elev=0, window=8), sounds=["fight.burst", "fight.far"], full=2, none=30, speed=0),
 p("wood", "Patrol in the Wood", "Several people pass through the trees.", "routes", "woods", ["multi"], set=dict(sources=4, near=8, far=24, speed=.9, length=16), moves=["walk", "run"], room=dict(floor="grass")),
 p("vehicle", "Vehicle or Not", "Pick steps next to engines and wind.", "signal", "woods", ["discrimination"], set=dict(noise=9, distract=3, near=5, far=20), sounds=["step", "eq.gear"], distract=["env.vehicle", "env.wind"]))
game("tf2", "Clear, exaggerated cues: a cloak, a sapper, a rocket jump.",
 p("spy", "Something Uncloaked", "A short cue behind you, answered fast.", "blindturn", "yard", ["direction", "reaction"], set=dict(near=2, far=9, repeats=1, window=2.2, elev=0), sounds=["eq.activate", "eq.click", "eq.swap"], speed=.4),
 p("rocket", "Rocket Jump", "Landings from high above.", "blindturn", "ring", ["vertical"], set=dict(elev=70, near=4, far=16, repeats=2), sounds=["step.concrete.land", "fight.explosion", "fight.impact"]),
 p("order", "Cue Memory", "Remember the order of loud cues.", "echo", "ring", ["memory"], set=dict(seq=6, near=5, far=14, elev=20), sounds=["fight.impact", "eq.activate", "env.glass", "eq.deploy"]),
 p("nest", "Around the Nest", "Machines hum while someone walks.", "signal", "warehouse", ["discrimination"], set=dict(noise=9, distract=3), sounds=["step", "eq.interact"], distract=["env.machine", "fight.mech", "env.hum"]))
game("thefinals", "Buildings change, walls fall and floors open up.",
 p("collapse", "Falling Building", "Steps while material breaks around you.", "signal", "warehouse", ["discrimination"], "advanced", dict(noise=9, distract=4), sounds=["step", "eq.interact"], distract=["env.break", "env.wallhit", "fight.explosion", "env.glass"]),
 p("levels", "Any Floor", "Above, level or below, with floors of one material.", "whichfloor", "office", ["vertical"], set=dict(similar=1, length=2, window=3.4, speed=1.15), moves=["sprint", "heavy", "light"]),
 p("vault", "Hold the Vault", "Open doors on every side.", "exit", "kit", ["preaim"], set=dict(length=3.6, window=1.5, fakes=.3, moving=.9), moves=["sprint", "heavy", "slide"], room=dict(doors=1, floor="tile")),
 p("wall", "Through the New Hole", "Which opening did it come through?", "blocked", "office", ["environment"], set=dict(block=.9, near=3, far=14), sounds=["eq.interact", "eq.reload", "fight.quiet"]))
game("titanfall2", "Wall runs and long slides at high speed, with heavy machines nearby.",
 p("wallrun", "Wall Run", "Very fast passes around you.", "follow", "ring", ["tracking"], "advanced", dict(speed=1.7, near=5, far=20, tol=26), moves=["sprint", "slide"]),
 p("drop", "Drop In", "Landings above and around you.", "blindturn", "ring", ["direction", "vertical"], set=dict(elev=60, near=4, far=26, repeats=1, window=3), sounds=["step.metal.land", "step.dirt.land", "fight.impact"]),
 p("giant", "Next to a Giant", "Light steps beside heavy ones.", "routes", "ring", ["multi"], set=dict(sources=3, near=5, far=18, similar=0, speed=1.2), moves=["light", "heavy", "sprint"]),
 p("catch", "Catch the Landing", "A sound, then a target already moving.", "sight", "ring", ["preaim"], set=dict(near=8, far=28, delay0=.3, delay1=.8, moving=1, window=1.7, size=1.3), sounds=["step", "eq.activate"]))

os.makedirs(OUT, exist_ok=True)
for id, g in G.items(): json.dump(g, open(f"{OUT}/{id}.json", "w", encoding="utf-8", newline="\n"), indent=1, ensure_ascii=False)
print(len(G), "games,", sum(len(g["presets"]) for g in G.values()), "presets")
