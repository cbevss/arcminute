# Audio roadmap

In order. The first group decides whether the rest is worth doing.

## Needs a person

1. Listen to the library (`arcminute-tool.dll sounds --out out/sounds`) and mark sounds that do not convince.
2. Do the calibration with real headphones. If most people score near half on front and behind while turning, the head model needs work.
3. Play each drill at each level and correct the difficulty. All levels were set by reasoning and a scripted player.
4. Pull the headphones out during a round, and switch device in Windows during a run.
5. Aim with a real controller.

## Needs the release build

1. Performance on the release build, at full screen, on a 240 Hz display and on a slower computer.
2. A session of an hour or more.
3. The same checks from a fresh folder without a network.

## Would make it better

- Rank thresholds from real scores. They are chosen numbers today.
- Import of a measured head model file (SOFA), for players who have one.
- Learning the player's best ear profile from ordinary drills, not only from calibration.
- Built-in sounds that point one way, once someone has listened to the ones set in the editor.
- Drills where the player walks.
- Travel-time delay as an option, off by default.

## Left out on purpose

- **Sounds or maps from games.** They belong to others.
- **Copying a game's audio mix.** Nobody outside can confirm it, so presets change situations only.
- **A worldwide leaderboard.** It would need a server and accounts. Friends compare scores in a room or with a file, see [Friends](FRIENDS.md).
- **Changing the Windows volume.**
