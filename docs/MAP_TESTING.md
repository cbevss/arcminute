# Map testing

| Command | What it proves |
|---|---|
| `bash tests/run.sh` | All tests, a few minutes. `MapTests`, `MapSoundTests` and `OpenAccessTests` need a free computer or a run of their own |
| `bash tests/siege.sh` | Starts every Siege exercise from every page, list and link that can start it, and fails if one opens anywhere but on a Siege map. Writes [SIEGE_COVERAGE.md](SIEGE_COVERAGE.md) |
| `arcminute-tool places --part 1/8` | Plays the saved spots of every Siege drill again, in parts because it takes long |
| `arcminute-tool siegedrills` | Makes the finished Siege aim drills again and compares them with the saved ones |
| `arcminute-tool sixth` | Shows where the circle of Sixth Sense fits on each map |
| `bash tests/open.sh` | A new player with no history can open every page, exercise and guide, and search finds them. Runs the real app, two to three minutes |
| `arcminute-tool maps --write` | Measures every map and writes [MAP_VERIFICATION.md](MAP_VERIFICATION.md) |
| `arcminute-tool mapdrills` | Rebuilds every aim exercise and plays it at each level on 8 layouts |
| `arcminute-tool content --pack maps --seeds 20` | Plays the finished exercises on 20 layouts |
| `arcminute-tool mapsounds --seeds 3` | Plays every listening and combined exercise |

`arcminute-tool` is `dotnet cli/bin/Release/net8.0/arcminute-tool.dll`, after `dotnet build cli -c Release`.

## What is checked

- **Geometry:** blocks inside each other, gaps, doors a person cannot pass, stairs with uneven steps, ceilings that are too low, rooms that cannot be reached, surfaces that only exist in the picture.
- **Walking:** a scripted walker pushes against every wall of all 21 maps and never gets through, falls out or gets stuck.
- **Aim exercises:** a precise player can finish every round, an ordinary player scores well above constant fire and doing nothing, no target is buried and no two exercises share a shape.
- **Listening:** the exact player is right in every round, an ordinary one scores lower, routes only use places people can walk.
- **Looks:** none of the three changes a block.
- **Import:** damaged, oversized, compressed and hostile files are refused with a reason.

## Last results, 1 January 2027, version 1.5.0

| Check | Result |
|---|---|
| Tests | 617 of 617 |
| Open access | Passed |
| Siege exercises on Siege maps | 366 starts, 366 on a Siege map |
| Saved spots of Siege drills | 6 maps, every spot played again, no problems |
| Finished Siege aim drills | 468, the same as the maps give |
| Maps | 21, no errors, no warnings |
| Aim exercises | 130 exercises, 3120 runs, no problems |
| Listening and combined | 157 exercises, 471 runs, no problems |
| Every aim drill in the app | 329 drills, 2961 runs, no problems |

Found and fixed along the way: walkers could leave the edge of open maps, eight maps had places the sound network could not reach, and one round in each of three walking exercises was only just possible. Four listening exercises used too few ways through a building, and distant steps could be too quiet to hear.

Run `tests/open.sh` alone. Beside other heavy checks it can run out of its time limit.

## Not tested

No person has walked, aimed or listened in these maps yet. Difficulty comes from scripted players.
