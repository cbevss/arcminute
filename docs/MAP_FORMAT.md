# Map format

Plain JSON. Numbers and names from fixed lists, nothing that can run and no paths to other files.

Built-in maps are `arcminute.room/1` files in `data/maps`. A map you made is one `.arcmap` file with `schema` `arcminute.map/1`, the same description under `env`, and the points and triangles of an imported model as base64 in `v`, `i` and `m`.

Metres. x is right, y is up, z is forward. A box is `[x0, y0, z0, x1, y1, z1]`.

| Field | Meaning |
|---|---|
| `id`, `name`, `about` | Own maps have an id that starts with `own-` |
| `ambience`, `noise`, `light`, `outdoor` | Background sound, its level in dB, brightness |
| `rooms` | `{id, name, box, wall, floor, ceil, open, patches, t, zone}`. `open` lists sides without a wall: `x0 x1 z0 z1 top`. `t` is wall thickness, `patches` are areas of another floor material |
| `doors` | `{id, name, kind, at, n, w, h, a, b, open, leaf, walk}`. `kind` is `door`, `opening`, `window`, `panel` or `hatch`. `n` is the axis it faces, `a` and `b` the rooms it joins, `open` from 0 to 1 |
| `stairs` | `{id, a, b, at, yaw, run, w, mat}` from room `a` up to room `b` |
| `props` | `{p, at, s, yaw, name, mat, stop, group}`. `p` is a shape from `core/audio/Shapes.cs` |
| `lights`, `stands`, `routes` | Lamps, places to stand, named ways through the map |
| `marks` | Targets and sounds that are there in free roam: `{kind, at, to, low, sound, every}`. `kind` is `target` or `sound`, a target with `to` moves between two points |
| `mesh` | Set when an imported model is included |
| `map` | `{games, setting, v, by, licence, source, scale, body}`. `body` is standing eye height, crouched eye height and body radius |

## Scale

`scale` is `{status, unit, perUnit, note, checks}`. A check is two points and the distance you know between them. The app works the status out again when a file is opened and refuses one that claims more than its own checks support.

| Status | When |
|---|---|
| Designed in metres | Built-in original maps |
| Verified scale | Three or more known dimensions, in more than one direction, all within 1% |
| User-calibrated scale | Known dimensions, all within 2% |
| Approximate scale | The unit was guessed, or known dimensions disagree |
| Unverified scale | The file states a unit and nothing confirms it |

## Limits

80 rooms, 1500 objects, 200 lights, 80 places to stand, 60 routes. A model may have 1.2 million triangles and 160 MB. A map file may have 80 million characters, and points must lie within 500 m.
