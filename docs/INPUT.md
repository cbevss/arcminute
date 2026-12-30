# Mouse input

## The path from hand to picture

1. **Raw Input** (`game/src/RawMouse.cs`) reads the mouse on its own thread and stamps each report with the high-resolution clock on arrival.
2. Reports are only accepted while a run has captured the mouse and Arcminute is the window in front. Nothing is read in the background.
3. The simulation (`core/Sim.cs`) applies every report once, at its own time, on a fixed 2 ms grid. Movement is counts times gain. It is never multiplied by frame time, smoothed or accelerated.
4. The picture is drawn from the latest state. A shot is resolved against the picture that was on screen when you pressed.

There is one movement source at a time. While Raw Input is active the engine's mouse events are ignored. If Windows refuses Raw Input, the game says so and uses the engine's events, with event merging turned off.

## Turn distance

`cm for a full turn = 360 / (degrees per count x DPI) x 2.54`

Arcminute cannot read your mouse's DPI. You enter it, and a ruler check can confirm the result in both directions.

## What is tested automatically

- The same input gives the same run at different frame rates, including 60, 144, 240 and 500.
- Every count is applied once. Turning does not depend on field of view or resolution.
- Two shots inside one frame are both resolved.
- Pausing and losing focus, during the countdown and during a run.

## What needs your mouse

These cannot be shown with simulated input. They are **not verified yet**:

- physical counts against Raw Input and against the engine's own events
- moving between monitors and changing display scaling during a run
- counts lost at high polling rates under load

Settings, Video, Run performance check writes a report with frame times and any lost reports while you move the mouse.
