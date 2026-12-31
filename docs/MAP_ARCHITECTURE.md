# Map architecture

One rule decides the design: the picture, shots, sight, walking and sound all use the same blocks. If something looks solid, it is solid for all five.

```
data/maps/*.json ─┐
own .arcmap file ─┼─► EnvDef ──► EnvInst ──► RoomMesh (picture)
.glb .gltf .obj  ─┘   (numbers)   (blocks,    Body     (walking)
                                   tree)      Sight    (what can be seen)
                                              Nav      (where someone can stand)
                                              Engine   (sound paths)
```

| File | Does |
|---|---|
| `core/audio/Env.cs` | Reads and checks an environment and turns it into solid blocks with a search tree. Rays, room lookup, doors, the network that sound exercises walk on |
| `core/audio/Shapes.cs` | Furniture and other objects as blocks |
| `core/map/TriMesh.cs` | Triangles of an imported model with a tree, used by rays and walking |
| `core/map/ModelFile.cs` | GLB, GLTF and OBJ readers, scale rules, the `.arcmap` file |
| `core/map/Body.cs` | Walking, stepping, crouching, leaning, climbing. The end of the ground acts as a wall |
| `core/map/Nav.cs` | 30 cm grid of places a person can stand, joined where they can walk |
| `core/map/Lanes.cs` | Finds real cover, openings, stairs and walks seen from a place |
| `core/map/DrillMaker.cs` | Builds an aim exercise of a kind from what `Lanes` finds |
| `core/map/SoundMaker.cs` | Kinds of listening and combined exercise |
| `core/learn/Exercise.cs` | Finds the exercise a lesson names, in the open range, in a map or in audio training |
| `core/map/Verify.cs` | Measures a map and looks for mistakes |
| `core/map/MapDoc.cs` | A map being edited: selection, undo, every change |
| `game/src/map/*` | The pages, free roam, overhead map, importer and editor |

## How exercises are made

`tools/author/drills/<map>.json` says what is wanted: a kind, a place and a direction. `arcminute-tool mapdrills --write` finds the cover, builds the rounds, has three scripted players play every exercise at every level on eight layouts, and writes `data/mapdrills`. `skip` in the order leaves out a round that proved only just possible.

Listening exercises are orders in `data/mapsounds`. Their rounds are made while playing by `core/audio/Gen.cs`, from the seed of the run.

## Loading

- An `EnvInst` takes a few milliseconds. Its walking network takes up to 0.3 s and is only built when a sound exercise asks for it.
- The picture is worked out on other threads. Exercises show "Preparing the map" and start when it is done, so the window never stops responding.
- Everything in `core` works without Godot, which is how the tests play full exercises.
