# Measured performance

Release build 1.1.0, 31 December 2026, on the developer's computer: AMD Ryzen 7 9850X3D, Radeon RX 9060 XT 8 GB, Windows 11. Display at 1920 x 1080 and 165 Hz.

How: `Arcminute.exe -- --perf --seconds 3 --drills <ids> --look <look> --out report.txt`. A scripted player plays the exercise while replay recording is on. Window 1920 x 1061, 4x edge smoothing, no limit, no VSync. Three to four seconds each, so read them as a snapshot.

## Training maps, Immersive look, the heaviest

Frame times in milliseconds. 240 FPS is 4.17 ms, 500 FPS is 2 ms.

| Exercise | Average FPS | Median | 99% under | 99.9% under | Longest | Frames over 4.17 ms |
|---|---:|---:|---:|---:|---:|---:|
| Canal Works, Start Lane Peeks | 853 | 0.90 | 3.24 | 3.76 | 3.98 | 0 |
| Customs Terminal, Border Road Windows | 818 | 0.91 | 3.98 | 4.38 | 4.50 | 10 |
| Rail Depot, Side Alley Doorways | 947 | 0.83 | 3.35 | 4.14 | 4.79 | 2 |
| Financial Centre, Tellers' Door Transfer | 1266 | 0.77 | 1.13 | 2.55 | 2.97 | 0 |
| Dry Dock, Stern Quay Doorways | 1394 | 0.70 | 1.12 | 2.25 | 4.39 | 1 |
| Twin Gardens, B Garden Heads | 1389 | 0.69 | 1.40 | 2.65 | 5.48 | 1 |
| Geothermal Ridge, Ash Flats Runner | 1144 | 0.69 | 3.10 | 4.08 | 7.77 | 3 |
| Industrial Compound, Spine Corridor Heads | 784 | 0.94 | 4.33 | 4.79 | 4.80 | 38 |
| Harbour Market, B Site Crossfire | 875 | 0.83 | 3.89 | 4.68 | 4.94 | 8 |
| Mountain Retreat, Loft Rail Gap | 777 | 1.03 | 3.70 | 4.14 | 4.36 | 2 |
| Cliffside Observatory, Up the Cliffside | 885 | 0.86 | 3.44 | 3.84 | 4.03 | 0 |
| Hillside Village, Olive Yard Windows | 911 | 0.82 | 3.66 | 4.20 | 4.23 | 3 |
| Coastal Resort, Beachfront Heads | 1078 | 0.77 | 3.45 | 4.35 | 4.55 | 6 |
| Rural Residence, Front Hall Heights | 1283 | 0.76 | 1.14 | 2.48 | 2.72 | 0 |
| Sandstone Quarter, Defender Start Heads | 1370 | 0.71 | 1.32 | 2.53 | 2.87 | 0 |
| Breaker Yard, Crane Yard Close Up | 1226 | 0.70 | 3.00 | 4.21 | 6.19 | 4 |
| Skyport Terraces, Apron Runner | 893 | 0.82 | 4.00 | 4.73 | 5.11 | 12 |
| Pottery Hill, Rooftops from the Cart Yard | 907 to 1343 | 0.72 to 0.82 | 1.44 to 3.95 | 3.44 to 4.58 | 6.14 | 3 and 20 |
| Tramway Avenue, Flower Market Runner | 922 to 989 | 0.76 to 0.78 | 3.30 to 4.60 | 4.17 to 5.13 | 7.20 | 86 and 4 |
| Heronwater Sawmill, Long Look at the Cabin | 835 to 1254 | 0.77 to 0.89 | 1.67 to 4.04 | 2.90 to 4.69 | 4.88 | 21 and 0 |
| Disused Laundry, Long Corridor Slices | 764 to 1248 | 0.76 to 0.93 | 1.41 to 3.95 | 4.60 to 6.06 | 16.96 | 14 and 5 |

The last four were measured later, twice each, in a window of 1920 x 1080. Longest is the longer of the two runs.

The same map can give 700 in one run and 1400 in the next, with single frames of 3 to 5 ms in the slower one. The look made no clear difference. The cause was not found. Full screen was not measured.

## Other looks and more pixels

| | Average FPS, lowest to highest |
|---|---|
| Competitive, 3 maps | 715 to 927 |
| Balanced, 3 maps | 1252 to 1412 |
| Immersive, 4 maps, drawn with the pixel count of 2560 x 1440 | 860 to 1282 |

## Against the targets

| Target | Result |
|---|---|
| 240 FPS | Met on average everywhere, 715 or more. In the slower runs up to 2.3% of frames took longer than 4.17 ms |
| 500 FPS, optional | Met on average. Not steady: in most runs the slowest 1 in 100 frames took 3 to 4.6 ms |
| 2560 x 1440 at 500 Hz | Not measured. The display was running at 1080p and 165 Hz |

## Compared with 1.0.0

Two Heights on the aim range, both release builds run in turns, three rounds of two 3 second runs each:

| Build | Average FPS, lowest to highest | 99% under |
|---|---|---|
| 1.0.0 | 1034 to 1549 | 1.06 to 3.18 ms |
| 1.1.0 | 1013 to 1418 | 1.47 to 3.07 ms |

Both swing by about the same amount, so the swing comes from the computer or the window and not from this version. No clear slowdown was found. The 1594 FPS in the 1.0.0 report came from one of the fast runs.

## Live score and Sixth Sense

Version 1.5.0, 1 January 2027, same computer, measured without a picture while other programs were busy. A microsecond is a thousandth of a millisecond.

| | Time |
|---|---:|
| One look at the running score, aim drill | 0.17 to 0.23 microseconds |
| One look at the running score, Sixth Sense | 0.04 to 0.07 microseconds |
| Sixth Sense rules, movement and the scripted player, for one picture | 0.5 to 11 microseconds |

A look at the score leaves nothing behind for the memory to clean up, which a test checks. The display draws again only when something on it changes.

The same scripted minute of Sixth Sense gives the same score, 17,999 points, at 60, 120, 144, 165, 240, 360 and 500 pictures a second.

Frame times with the new display on screen have not been measured yet.

## Loading

Development build with optimised code, on the same computer.

| | Before | Now |
|---|---:|---:|
| Opening a map page for the first time | up to 1272 ms | up to 109 ms |
| Audio Training for the first time | 1167 ms | 64 ms |
| First listening routine | 958 ms | 32 ms |
| First page of a Siege drill, 1.5.0 | up to 2825 ms | up to 359 ms |
| Leaderboards for the first time, 1.5.0 | 8 to 11 s on a busy computer | 0.3 to 0.6 s |

Drawing a large map for the first time takes one to two seconds. The exercise shows "Preparing the map" during that time and the window keeps responding.

The app used 530 to 660 MB of memory with several maps loaded, and 200 to 230 MB of graphics memory.
