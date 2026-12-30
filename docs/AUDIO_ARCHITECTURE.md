# Audio architecture

For whoever works on this next. Player-facing text is in [AUDIO_TRAINING.md](AUDIO_TRAINING.md).

## The idea in five lines

- Our own sound engine in `core/audio`, with no libraries and nothing to license. It does not know about Godot, so tests run it without a sound card.
- Time in a drill is the time a sound **leaves the output**, not the time it was asked for. Reactions are measured from there.
- The simulation runs on a 2 ms grid and sees only timed events, so frame rate cannot change a result.
- While the player listens, the picture never depends on where a sound is.
- One room file feeds walking, sound paths and drawing.

## Files

| File in `core/audio` | Holds |
| --- | --- |
| `Dsp.cs` | filters, resampler, limiter, reverb |
| `Hrtf.cs` | head model and the five ear profiles |
| `Synth.cs` | every sound, made in code |
| `Env.cs`, `Paths3.cs` | materials, rooms, walking routes, sound paths |
| `Engine.cs` | voices, mixing, `SoundConfig` |
| `Wasapi.cs` | Windows output and its clock |
| `Drills.cs`, `Trials.cs`, `Gen.cs` | drill rules, run settings, making rounds |
| `AudioSim.cs` | playing and scoring a round |
| `AudioReplay.cs`, `AudioBot.cs` | replays, scripted players |
| `AudioData.cs` | saved results, settings, calibrations, files |
| `Rating.cs`, `Stats.cs`, `Coach.cs` | rating, statistics, advice |
| `Scene.cs`, `Routines.cs` | player-made drills, routines |
| `AudioTool.cs`, `Words.cs` | command-line checks, shared wording |

`game/src/audio` holds the screens. `Speaker.cs` is the only place that talks to the output, `AudioRunner.cs` plays a drill, `RoomView.cs` draws rooms, `AudioFlow.cs` starts and saves runs, `Hub.cs` is the section itself.

## Sound path

1. **Voice.** A take, a position or moving route, a level. Positions are worked out on the audio thread for each block, so movement does not depend on frames.
2. **Paths** (`Acoustics`): the direct line with losses per wall in three bands, ways round through openings, and up to six first reflections.
3. **Pointing.** A sound with `Face` set loses up to 2, 8 and 16 dB in the low, middle and high band when it points away.
4. **Direction.** Head model: 128-tap filters on a 5° by 10° grid, blended between points. Other output modes pan to speakers.
5. **Room.** A reverb whose ring time comes from the room's size and materials. Its level follows the usual formula for a room of that size and ring time, 11 dB drier so direction stays clear. A test holds every enclosed room within 5 dB of that.
6. **Limiter,** then the resampler if the device does not run at 48 kHz.

Inside, everything is 48 kHz in blocks of 128 frames. Up to 22 voices were used in the load check.

### Head model

Computed, not measured: delay and shadow of a sphere, a shoulder echo, and outer-ear peaks and notches that move with height. Profiles: medium, small, large, narrow head with large ears, and strong cues. The model is the same for everyone, so height and front or back are the least certain.

### Falloff

Level falls with distance to the power 0.75 by default, 1.0 as in free air, or 0.55. Travel time is **not** modelled: it would add up to 0.3 s that players cannot react to.

## Clock

`Wasapi.cs` opens the device in shared mode at its shortest reliable period and follows the device's own clock. Some virtual devices take audio faster than their clock runs; this is detected and the normal buffer is used instead.

Sounds are handed over up to 250 ms early, each with an exact start frame. The engine reports the frame at which each really started, and the simulation gets it as a `Heard` event. More than 40 ms late, or any stall, and the round is void and replaced. A jump of the output clock by more than 5 ms also voids the round, at most three times a run so that a device with a poor clock can still finish.

Settings show delay in parts: buffer, what the driver reports, and an **unknown** part for headphones. The unknown part is never guessed.

## Drills

A run is an `AudioSpec` (drill, level, seed, answer mode, changes). `Gen` turns a spec and round number into a `Trial`: room, sounds with routes, questions, true answers. `AudioSim` takes trials and input events.

Phases: Lead, Listen, Reveal, Gap, Done. The view resets at the start of each round.

Difficulty is one number D from 0 to 1 that moves every drill number between its easy and hard end: Beginner .15, Intermediate .4, Advanced .65, Expert .9. Adaptive practice moves D after each round towards an average score of 68, starts from the weak sides of earlier runs, tightens the angles for full and no marks, and picks rooms with more openings as D rises. Presets and custom settings are an `AudioTune` that scales or replaces those numbers. It can also hold an `EnvTweak`, the changes to a room: size, height, materials, wall thickness, absorption, echo.

`Emit.Back` marks sounds that are surroundings, such as a fight far off. They are never part of the question or the tracking score.

**No visual leaks.** `RoomView` is given sounds only after the answer. Doors in Open or Blocked are drawn at random without looking at the answer; an earlier version gave it away, and a test now covers that.

## Replays

A replay holds the spec and the input events with their times, not sound or video. Playing it runs the same simulation, and the result must match exactly. This makes replays small and comparison honest, but a change to `Gen` or scoring needs a new drill version (`AudioDrill.V`).

## Data and safety

Files are under `audio` in the data folder: settings, results, replays and player-made drills. Imported drills and routines are plain data. Unknown fields, unknown names, out-of-range numbers and files over the size limit are refused. Nothing in a file can name a path or run anything.

Audio results are a separate record type. The sensitivity finder reads only aim results, and a test checks it.

## Traps

- Core world is x right, y up, z forward in metres. Godot's z is flipped only in `RangeView.G()`.
- A clean-up of memory can pause the program for several milliseconds, longer than a short buffer holds. `AudioRunner` therefore cleans up before a run starts, never during one.
- Mark a key as handled **before** leaving a screen. Afterwards the screen is no longer in the tree and the key reaches the next one.
- Build every control you create into the page. A node made and not added is never freed.
- `Ask`, `Engine`, `Material` and `Environment` also exist in Godot. Write the full name in `game`.
