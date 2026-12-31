# Map editor and import

Open Editors, Maps. Start with a new building, or change a copy of any map in the app. Built-in maps are never changed.

## Editor

Rooms, doors, openings, windows, soft walls, hatches, stairs, furniture, lights, places to stand, routes, targets and sounds. Click to select, drag to move. A room takes along everything in it, and a neighbour's wall follows when walls are joined.

| Key | Does |
|---|---|
| Ctrl+Z, Ctrl+Y | Undo, redo |
| Ctrl+D | Copy the selection |
| Ctrl+G | Group or ungroup objects |
| Ctrl+S | Save |
| Delete | Remove it |

The page can also group objects, snap to a grid, set materials, light, background sound and how much sound an object stops. "Walk" lets you try the map at once. "Check the whole map" runs the same measurements as for the built-in maps.

Layers hide or lock kinds of parts. Leaving the page keeps unsaved changes until Arcminute closes, and it asks before closing. If the file changed somewhere else in the meantime, Save says so before it replaces anything.

An imported model cannot be cut. While you drag something in it, the 3D picture is redrawn when you let go. Rooms drawn over it name its areas and set how they sound.

## Import a model

1. Choose a `.glb`, `.gltf` or `.obj` file that you made or may use.
2. Choose the unit it was made in, and which way is up. The page shows the size next to a standing person.
Materials are matched by their name: "oak_floor" becomes wood, and a name that says nothing becomes concrete. The material decides how steps sound and how much sound passes through, so name them before you export.
3. Set the scale: click two points and type the distance you know. Three distances in more than one direction, all within 1%, make it verified. Everything placed in the map moves along with the scale.

Compressed models (Draco, Meshopt) are refused with an explanation. Pictures and animations in the file are ignored, since maps here are plain greybox surfaces.

## Deleting

Exercises you made in a map stay in your pack when the map is deleted. They are left out of the lists and come back if the map does.

## Sharing

Export writes one `.arcmap` file. Whoever opens it gets their own copy under a new id when that id is taken. A file is checked before anything is stored, and it cannot contain code or point to other files.

Only share models you are allowed to share.
