# Arcminute

A free trainer for Windows that trains offline: aim, listening, map knowledge and Rainbow Six Siege strategy, with a blind sensitivity test that can tell you to keep the setting you have. No account, no adverts, no server.

**[Download the installer](https://github.com/cbevss/arcminute/releases/latest)**

![The home screen, showing a Rainbow Six Siege setup and how far the mouse moves for a full turn](docs/images/home.png)

## What it does

- **Sensitivity test.** You play short blocks without being told which setting is active. The answer is one of three: try another setting, keep yours, or more data needed. [How it decides](docs/ALGORITHM.md) and its [measured error rates](docs/STUDY.md).
- **Aim drills.** 192 drills, six for each of 32 games, from Rainbow Six Siege to Team Fortress 2. Replays in slow motion, and a button to practise the exact round you missed.
- **Siege guns and sights.** Choose one of 97 guns with their fire rate and recoil, and a sight with your own sensitivity for each magnification, before any drill. [Where the numbers come from](docs/GUIDE.md#guns-and-sights).
- **Audio training.** 12 listening drills and 155 game-specific versions: which side, which floor, through a wall or through a door, near or far. [Guide](docs/AUDIO_TRAINING.md).
- **Sixth Sense.** Six targets round you, one of them makes a sound. Turn, shoot, and keep your streak until the time is up. [Rules and points](docs/SIXTH_SENSE.md).
- **Live score** in every drill, with your streak, accuracy and personal best while you play.
- **Siege drills on Siege maps.** All six Siege aim drills and 16 Siege listening drills take place in six original buildings, behind their real doors, corners and floors. Choose the map, floor and area, or take a random one.
- **Map training.** 21 original buildings with 287 exercises: aim round real corners, listen through walls, or both in one round. Walk through them freely, build your own or import a model. [Guide](docs/MAP_TRAINING.md).
- **Siege Academy.** Guides for 27 maps, 103 bomb sites and 78 operators, 625 strategies with a part for each of five players, and 127 rounds from professional matches with sources. [Guide](docs/SIEGE_ACADEMY.md).
- **Editors** for your own aim and audio drills, a daily drill, challenge files for friends and head to head on one PC.
- **Play with friends.** One of you opens a room, up to seven others join with its code: race, last one standing, teams, a shared goal, or a walk through a map. [Guide](docs/FRIENDS.md).
- **Leaderboards** for every drill, quiz and level, with you and the friends you have played with.
- **Comfort settings:** colour-safe targets, high contrast, no flashes, written sound cues, adjustable interface size, full keyboard and controller menus.

| | |
| --- | --- |
| ![An aim drill with a target beside a wall](docs/images/drill.png) | ![The audio training overview](docs/images/audio.png) |
| ![The audio drill editor with sounds placed round the player](docs/images/editor.png) | |

## Install

64-bit Windows with a graphics card that supports Vulkan, and about 190 MB of disk space. Tested on Windows 11 only.

1. Download `Arcminute-1.5.0-setup.exe` from the [latest release](https://github.com/cbevss/arcminute/releases/latest) and open it.
2. Windows may say "Windows protected your PC", because the installer is not signed with a paid certificate. Compare the file with `SHA256SUMS.txt` in the release if you want to be sure, then choose More info, Run anyway.
3. It installs for your account only and does not ask for administrator rights.

To remove it, open Windows Settings, Apps. Your settings and history stay unless you tick the box to delete them.

Prefer not to install? Unpack `Arcminute-1.5.0-portable.zip` and run `Arcminute.exe`. That copy keeps its data in its own folder.

## Your data

Everything stays on your PC, in `%APPDATA%\Arcminute`. Arcminute uses the network for two things: rooms with friends, which connect only your computers ([what is sent](docs/FRIENDS.md#what-is-sent)), and [looking for a new version](docs/GUIDE.md#updates) on GitHub. Settings, Data has export, backup, restore and delete.

## Known limits

These things are not proven yet:

- **Turn distances come from published formulas** that nobody has confirmed with a measurement we can trace, so every game is marked "Practice only" for hipfire. A ruler check in the app calibrates it for your PC. [What is confirmed for each game](docs/COVERAGE.md).
- **Drills were tested with scripted players, not people.** Difficulty levels and rank thresholds are chosen, not measured from real players.
- **Nobody has judged the audio by ear yet.** Direction, height and distance were checked by measurement. The 3D sound uses a general head model, so height and front or back are the hardest to hear. [What was tested](docs/AUDIO_TESTING.md).
- **Gun recoil and fire rates come from community sites**, not from Ubisoft, and have not been compared with the game by us. The 8.0x sight is an estimate. [Details](docs/GUIDE.md#guns-and-sights).
- **The training maps are original, not real game maps.** Player speeds and sizes in them are Arcminute's own.
- **Siege guides were written from public sources and not tried out in the game.** Each guide lists what could not be confirmed. [Sources](docs/STRATEGY_SOURCES.md).
- **Rooms were tested with copies on one PC.** Playing over a home network or the internet, and opening a port in a router, have not been tried yet.
- Aiming with a controller, slower PCs and long sessions have not been tested.

[Reports](https://github.com/cbevss/arcminute/issues) about any of these are welcome.

## Build it yourself

Needs the .NET SDK version in `global.json`, Python 3 and [Godot 4.7.2 .NET](https://github.com/godotengine/godot/releases/tag/4.7.2-stable) unpacked into `.toolchain/godot`. Commands are for Git Bash, from this folder.

| Command | Does |
| --- | --- |
| `./b.sh` | Development build |
| `./g.sh -- --windowed` | Run it |
| `bash tests/run.sh` | All tests |
| `dotnet build cli -c Release`, then `dotnet cli/bin/Release/net8.0/arcminute-tool.dll content` | Check every drill with scripted players |
| `bash tools/release.sh` | Installer, portable zip and checksums in `dist` |
| `bash tests/installer.sh` | Install, update and remove the built installer in a temporary folder |

For a release, also put `windows_release_x86_64.exe` from the Godot 4.7.2 .NET export templates in `.toolchain/templates`. `Arcminute.exe -- --perf --seconds 30 --out report.txt` measures performance and writes a report.

`core` holds the simulation, sound engine, sensitivity maths, scoring and test design, and does not know about Godot. `game` is the Godot app. `data` holds game profiles, guns and drill packs. `installer` is the Windows installer. `cli` and `tests` use only `core`.

More: [map design](docs/MAP_ARCHITECTURE.md), [map files](docs/MAP_FORMAT.md), [measured performance](docs/PERFORMANCE.md), [roadmap](docs/ROADMAP.md), [scoring](docs/SCORING.md), [mouse input](docs/INPUT.md), [audio engine](docs/AUDIO_ARCHITECTURE.md), [audio benchmarks](docs/AUDIO_BENCHMARKS.md), [sounds and rooms](docs/AUDIO_ASSETS.md), [audio plans](docs/AUDIO_ROADMAP.md).

## Licence

[MIT](LICENSE). Third-party parts are listed in [NOTICES.md](NOTICES.md).

Game names only say which settings a profile describes. Arcminute is not made or endorsed by their publishers and contains none of their files.
