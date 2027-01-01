# Audio training: player guide

Audio training is a section of its own in the top bar. It teaches you to hear where something is, how far away it is and what it is, and to aim there. It works offline, needs no account, and every part is free.

Use headphones. On loudspeakers only the plain stereo and surround output modes make sense.

## Start here

1. Open **Audio Training, Calibration**. It takes a few minutes and checks volume, left and right, front and behind, height, distance, and which ear profile suits you. In two of the steps you can drag a sound round your head and hear it move.
2. If your headset software adds its own surround effect, turn that effect off for Arcminute or choose **External** as the output mode. Two effects on top of each other blur direction. Arcminute warns you when the output device looks like one of these.
3. Play **Behind the Partition**. The three-round tutorial in its details page saves nothing.

Arcminute never changes the Windows volume. Its own volume starts at 50%, and a limiter stops sudden peaks.

## The twelve drills

| Drill | What you do | How a round scores |
| --- | --- | --- |
| Behind the Partition | Aim at the person you heard walking behind the walls | 80% direction, 20% distance when it is asked. Full marks within 5°, none beyond 60° |
| Blind Turn | Turn to a sound anywhere around you and shoot | 85% direction, 15% speed |
| Which Floor? | Say above, level or below | Right or wrong. With aiming: 70% floor, 30% direction |
| Follow the Steps | Keep the crosshair on someone you cannot see | 70% time inside the circle, 30% average distance |
| Near or Far | Judge distance in ranges or metres | By ratio: 20 m for 10 m is as far off as 5 m |
| On the Tone | React to the right tone, ignore the rest | Full marks at 180 ms, none at 700 ms. Waiting correctly also scores |
| Pick the Signal | Find the sound you were asked for | 60% the right sound, 40% direction |
| Open or Blocked | Say how the sound reached you, then aim | 35% clear or blocked, 25% the route, 40% aim |
| Hold the Exit | Aim at the opening they will use, then shoot | 50% the right opening, 20% how close, 30% the shot |
| Two Routes | Follow one person among several | 60% time on them, 25% distance, 15% not drifting to another |
| Sound to Sight | Turn to a sound, then hit the target that appears | 40% placement, 60% the shot |
| Echo Order | Shoot where the sounds were, in order | 60% order, 40% direction |

A run's score is the average of its rounds, from 0 to 100. A round you interrupt, or one where the sound came late, does not count and another is added.

While you listen, the picture shows only the room, where you stand and where you look. It never depends on the answer. After you answer, the walls turn see-through and show what really happened.

**Levels.** Beginner, Intermediate, Advanced, Expert and Custom. Custom exposes the numbers behind a drill, such as distance, noise, answer time and the share of sounds behind you, and the room: size, height, materials, wall thickness, echo and light.

**Adaptive difficulty** makes practice harder when you score above about 68 and easier below that, gives your weaker sides more rounds, asks for more accuracy as it gets harder, and picks more complex places. Game-specific drills adapt too. It never applies to benchmarks, and adaptive runs do not count towards your rating.

**Direction ring** is a help for players who need one: it draws where sounds are. Runs with it are kept apart.

## Sixth Sense

Six targets round you, one of them makes a sound: turn, shoot it, and go on until the time is up. Unlike the twelve drills it is a game against the clock with points and a streak. Rules, points and levels: [SIXTH_SENSE.md](SIXTH_SENSE.md).

## Game-specific training

32 games have 155 named drills between them, 16 of them for Rainbow Six Siege. They change the situation, not the sound: which rooms, which movements, how far away, how much noise. Arcminute contains no sounds, maps or names of maps from any game and does not know how a game mixes its audio. A preset is practice for a kind of situation, not a copy of the game.

The 16 for Rainbow Six Siege, and every other listening drill you open from a Siege page, take place on one of six Siege maps. You choose the map, floor and area before you start.

## Benchmarks and rating

See [AUDIO_BENCHMARKS.md](AUDIO_BENCHMARKS.md).

## Personalised training

The coach reads your own answers on this computer. It speaks only when it has enough of them, the difference is big enough to matter, and chance is an unlikely explanation. Every piece of advice shows its numbers. If you accept one, only answers given afterwards are used to say whether it changed.

## Results and replays

**Practise this sound** on a result or replay repeats that sound three times, then mirrored, slower, faster, with other recordings, with more noise and from other routes. Those runs are kept apart from your scores.

Replays let you see the room from your own view or from outside, play one sound alone, slow down, repeat a round, and compare with one other run or with up to five runs of the same rounds.

**Statistics** has filters, maps of your errors, and a page called Each drill with the measures that belong to it, such as reaction to a turn in Follow the Steps or time from target to hit in Sound to Sight. Personal bests are listed apart for each difficulty, game drill and output mode.

## Your own drills and routines

**Custom audio drills** opens an editor: place sounds and walls in a room, set when they play on a timeline, choose the question and how it is scored, group things that belong together, test it, and export it as a file. Files hold only numbers and names of sounds that come with Arcminute. Anything else in the file is refused, with the reason.

**Routines** are lists of audio drills, aim drills and rests played one after another. Start from a ready one or make your own.

## What the sound can and cannot do

- Left and right are the most certain. Front and behind are weaker, and height is the weakest. Turning your view while the sound plays helps with all three.
- The 3D sound uses a general head model, not a measurement of your ears.
- Footsteps and equipment are equally loud on every side of the source. Only sounds you set to point one way in the editor are quieter from behind.
- You stand still in every drill and only turn your view.
- Sound arrives without travel-time delay: a source 100 m away is heard at once.
- Reaction times include your headphones' own delay, which Arcminute cannot measure. Wireless headphones can add 100 ms or more. You can enter a known delay in **Audio Settings**.
- Audio results never influence the sensitivity test.
