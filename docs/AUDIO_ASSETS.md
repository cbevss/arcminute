# Audio assets

**Every sound in audio training is made by Arcminute's own code** in `core/audio/Synth.cs`. There are no recordings, no downloaded files and nothing taken from a game, so there is nothing to license or credit. The rooms are data files written for this project.

Nobody has listened to the library yet. The tests check numbers, not whether a sound is convincing.

## The library

364 sounds in 2663 recordings ("takes"), about 29 minutes in total.

| Group | Sounds | What |
| --- | --- | --- |
| `step` | 304 | 19 surfaces, 16 movements each |
| `env` | 16 | doors, windows, glass, falling objects, vents, machines, rain, thunder, vehicles |
| `eq` | 12 | reload, swap, aim, deploy, throw, gear, magazine in and out, interact |
| `fight` | 9 | near, far and quiet shots, bursts, impacts, ricochet, explosion, mechanism |
| `bed` | 9 | background: city, forest, indoor, machines, outdoor, rain, underground, ventilation, wind |
| `tone` | 7 | plain test tones |
| `ui` | 7 | answers, countdown, left and right for calibration |

**Surfaces:** concrete, wood, metal, glass, carpet, tile, gravel, grass, sand, dirt, mud, snow, shallow water, plastic, rubber, debris, hollow boards, metal stairs, wooden stairs.

**Movements:** walk, run, sprint, crouch, slow, light, heavy, start, stop, turn, jump, land, slide, vault, stairs up, stairs down.

## How a sound is made

1. A recipe adds layers: a short contact, a body, a tail, and friction or cloth where it fits. Each layer has its own frequency band and envelope.
2. Each take varies timing, pitch and balance from a fixed seed. The same version always produces the same samples.
3. The result is levelled, faded at both ends and checked.

Sounds are made in memory when first needed. Nothing is written to disk. To save them all as WAV files and listen:

```
dotnet cli/bin/Release/net8.0/arcminute-tool.dll sounds --out out/sounds
```

## What the tests check on every sound

No clipping, no offset, silent ends, level within its group, takes that differ from each other, the same samples every time, and surfaces that can be told apart by their spectrum.

## Rooms

Twelve files in `data/audio/rooms`: bungalow, calibration room, car park, training building (`kit`), office, ring, street, townhouse, tunnels, warehouse, woods and yard. A room lists boxes, materials, doors, windows, stairs, props and standing points. Walking routes, sound paths and the picture are all worked out from the same file, so what you hear and what you later see always agree.

## Adding something

- **A sound:** add a case in `Synth.cs` and its name to the list in the same file. The tests pick it up.
- **A room:** add a JSON file. `EnvLibrary.Check` refuses unknown materials, rooms that cannot be walked and unknown fields.
- **A recording from somewhere else:** not supported on purpose. If that changes, its licence must allow redistribution and be listed in `NOTICES.md`.
