# Player guide

## Install and remove

Open the setup file and choose Install. It needs no administrator rights. A newer setup file updates the app and keeps your data. To remove it, open Windows Settings, Apps. The portable zip needs no installation: unpack it and run `Arcminute.exe`.

## First start

1. Pick your game and enter your DPI, in-game sensitivity and field of view. If your game is missing, choose the custom setup and measure a turn with a ruler.
2. Enter the sensitivity for each sight as your game has it. For Siege that is Mouse Aim Sensitivity: choose Global for one value, or Custom for a value per magnification.
3. Home shows how far you move the mouse for a full turn. "Practice only" means the game's formula was published by others but not confirmed. A ruler check makes it "calibrated" for your PC.

## Finding out whether to change your sensitivity

- **Quick check**, about 3 minutes. An early sign.
- **Full test**, about 13 minutes. Take breaks between blocks when you want. You can stop and continue later.
- The answer is one of three: try a setting, keep yours, or more data needed. Keeping yours is a normal result.
- Your saved setting never changes by itself. "Save to my setup" records the new one in Arcminute. You change it in the game yourself.

## Training

- **Aim Training** has six drills for each game. Play one, or start a 5, 10 or 20 minute session.
- After a run, "Worth another try" lists three rounds. Watch the replay in slow motion, or practise that exact round. After a few repeats it changes sides, heights and timing.
- **Editors** build your own aim drills, audio drills, strategies and maps. Files are plain data and cannot run code, also when they come from others.
- **Benchmarks** has a daily drill, challenge files for friends and head to head on one PC. Scores from files are marked as unverified.

### The score while you play

Every drill shows your score, accuracy, streak, the rounds left and your best so far. Settings, Live score changes the size, opacity and position of each part, or switches it off.

### Siege drills

Everything made for Siege takes place on a Siege map. Before you start you can choose a random map, the last one, your favourite, or one map with its floor and area. The choice is kept for each drill. If an area does not suit a drill, you get another area of the same map, and if the whole map does not, you can pick another Siege map. Playlists and routines can change the map after every drill. The drills for every game stay as they were outside the Siege pages.

Results from before this change stay in your history under "Before it moved to Siege maps". They are not compared with new ones, because the places are different.

## Guns and sights

- Before each drill you choose the gun, the sight, the barrel and the grip. Each drill remembers its choice. A drill you have not played yet starts with the last gun you used and with its own sight.
- There are 97 guns from Rainbow Six Siege with their fire rate, magazine, reload time and recoil. With a Siege setup, drills start with the R4-C. In other games they start with the drill's own weapon, and you can still pick a Siege gun.
- Pull the mouse against the recoil, as in the game. When you stop firing, the view settles again.
- With a sight chosen, only hits while aiming count, and your sensitivity for that magnification applies. A round then lasts longer by the time it takes to aim.
- Listening rounds that end with a shot offer the same choice. Their benchmarks do not, so that benchmark results stay comparable.
- Drills built around another kind of weapon, such as a bow, a beam or a charged shot, keep it. You can still choose the sight.
- Every gun has its own leaderboard. The sight stands next to each score.
- In a room with friends, the host chooses the gun and sight for everybody.
- The sensitivity test uses plain weapons without Siege recoil, so that only the setting makes a difference.

**Where the numbers come from.** Ubisoft does not publish recoil in numbers. Fire rates, magazines and recoil come from the community site [siegedex.com](https://siegedex.com/weapons) for Y11S4.1. Fire rates and magazines were compared with [siegeradar.com](https://siegeradar.com/weapons), and the few that differ are listed in `data/guns/r6siege.json`. Nobody has checked them against the game for Arcminute. How fast the view settles after a spray is Arcminute's own value. Which attachments fit which gun is not checked. Shotguns that fire pellets are missing, because their spread is not documented.

**Magnification.** The 1.0x and 2.5x sights use a table Ubisoft published in 2020. 3.5x comes from a community calculator, and 8.0x is an estimate.

## Map training

Train, Map Training has 21 buildings to aim, listen and walk in. They are our own designs, not copies of maps from games.

- Pick a building, then an exercise and a level. A combined round lets you hear someone first and then shoot.
- "Train any room" makes a new exercise from the room you choose.
- In free roam, Tab opens the map and tools. Place targets and sounds, measure distances, or save the spot as an exercise.
- Editors, Maps builds your own map or brings in a 3D model that you made or may use.

## Friends and leaderboards

- Friends, Play with Friends: open a room and send the code, or join with a code. [How it works](FRIENDS.md).
- Friends, Leaderboards has one for every drill, quiz and level. The Leaderboard button on a drill or a result opens the right one.

## Siege Academy

- Guides for 27 Rainbow Six Siege maps and 103 bomb sites, 78 operators and 625 strategies. Choose attack or defence and a role to read only your part.
- Every strategy says what it rests on. Most are our own plans. None is a professional team's real playbook.
- Team Training makes a five-stack from the operators your friends play, and prints a sheet for each player.
- The guides describe the season named at the top of the page. The game changes, so check what matters in a private match.

## Finding things

Ctrl+K searches the whole app: drills, maps, sites, operators and pages. The star keeps something in your favourites.

## Keys

| Key | Does |
| --- | --- |
| Escape or Start | Pause a run |
| Backspace or F5, View on a controller | Restart the run at once |
| Escape or B | Go back in menus |
| Tab, arrows or D-pad | Move through menus |
| Enter or A | Press |
| LB and RB | Previous and next page |
| F11 | Fullscreen or window |

Everything else can be changed in Settings, Controls.

## Comfort

Settings, Comfort has colour-safe targets, a high contrast range, a dim range, no flashes, still previews and written sound cues. Interface size is under Video. Stop if your hand or wrist hurts.

## Your data

Everything stays on your PC. Settings, Data shows the folder and has export, backup, restore and delete. The network is used while you are in a room with friends ([what is sent](FRIENDS.md#what-is-sent)) and to look for a new version.

## Updates

Arcminute asks GitHub for the newest version when it starts and every two hours while it is open, but never during a run. To check at any time, press "Check for updates" in Settings, About.

When there is a new version, "Update available" appears in the top bar. Nothing is downloaded until you press "Update now". Arcminute then downloads the installer from its GitHub releases, checks that it is exactly the file GitHub lists, closes, updates and opens again. Your settings, history and drills stay. The portable version opens the download page instead.

The question contains only the name and version of the program, nothing about you or your results. As with any download, GitHub sees your internet address. Without a connection, everything except rooms works as usual.
