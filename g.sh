#!/usr/bin/env bash
# Runs the development build with the pinned engine. Arguments after -- go to the game.
# Windows refuses to start programs from very long paths, so set ARC_ROOT to a short link to this folder if needed.
R="${ARC_ROOT:-$(cd "$(dirname "$0")" && pwd -W)}"; "$R/.toolchain/godot/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe" --path "$R/game" "$@"
