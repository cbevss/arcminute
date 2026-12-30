# Audio testing

What was checked, how, and what was not. Numbers are from 2026-12-30 on the development build: Ryzen 7 9850X3D, RX 9060 XT, Windows 11.

**No person has played or listened to any of this.** Every result below comes from arithmetic on the sound or from a scripted player.

## Run the checks

| Command | Checks | Takes |
| --- | --- | --- |
| `bash tests/run.sh` | everything, side by side | about 30 s |
| `bash tests/run.sh AudioEngineTests AudioDrillTests AudioDataTests AudioMoreTests` | audio only | about 25 s |
| `arcminute-tool.dll mix` | mixer time with 22 moving sources | a few seconds |
| `arcminute-tool.dll device` | the real output device, silently | a few seconds |
| `arcminute-tool.dll sounds --out out/sounds` | writes every sound as WAV to listen to | 10 s |

Last full run: 407 of 407 passed (Sensitivity 55, Sim 30, ReplayStore 21, Experiment 17, Content 40, AudioEngine 38, AudioDrill 96, AudioData 58, AudioMore 52).

The tool is `dotnet cli/bin/Release/net8.0/arcminute-tool.dll`.

## What covers what

| Topic | Tests |
| --- | --- |
| Left and right, reversed channels | `RightIsLouderAndEarlierInTheRightEar`, `ChannelsCanBeReversed` |
| Front and behind | `AheadAndBehindAreCentredButColouredDifferently` |
| Height | `HeightMovesTheEarNotch`, `LookingUpTurnsSoundAheadIntoSoundBelow` |
| Turning, moving listener, moving sources | `TurningTheHeadIsTheSameAsMovingTheSourceTheOtherWay`, `MovingTheListenerMovesTheSound`, `ASourcePassesFromLeftToRightSmoothly` |
| Distance | `LevelFallsWithDistanceAsStated` |
| Walls, doors, corners, echo | `WallsMakeSoundQuieterAndDuller`, `ConcreteBlocksMoreThanGlass`, `ShuttingADoorMakesTheWayRoundQuieter`, `SoundRoundACornerComesFromTheDoorway`, `ReverbRingsAsLongAsTheRoom`, `EchoFollowsTheSizeAndRingOfEveryRoom` |
| Output modes | `SurroundSendsEachDirectionToItsOwnSpeaker` |
| Many sounds, clipping | `ManySoundsAtOnceAddUp`, `LoudScenesNeverClip` |
| Exact timing | `SoundStartsOnTheExactFrame`, `LateSoundsSayHowLateTheyWere`, `AJumpOfTheOutputClockCountsOnce` |
| Angles and errors | `AnglesWrapAroundTheBack`, `IdenticalPointsGiveExactlyZero`, `ErrorsAreSignedTowardsWhereThePlayerAimed` |
| Scoring | `APerfectListenerScoresHighAndAPoorOneLow`, `PressingEarlyCountsAsAnAnticipation` |
| Same result at 60, 120, 144, 165, 240, 360 and 500 frames a second | `FrameRateChangesNothing` |
| Replays | `ReplaysAreExact`, `DamagedReplaysAreRefused` |
| Rounds | `EveryRoundIsSound`, `RoundsDependOnlyOnTheSeed`, `DirectionsAreBalanced`, `AMirroredRoundIsTheSameTheOtherWayRound` |
| Interruptions | `PausingVoidsTheRoundAndAddsAnother`, `LateSoundsVoidTheRoundAndSmallDelaysMoveTheClock` |
| The picture does not give the answer, in all twelve drills | `WhatYouSeeDoesNotSayWhereTheSoundIs`, `WhatCanBeSeenDoesNotGiveTheAnswer`, `EveryFloorComesUpAndSurfacesDoNotGiveItAway` |
| Benchmarks | `ABenchmarkLayoutCanOnlyBeStartedOnce`, `AdaptingChangesPracticeButNeverABenchmark`, `ARepeatedBenchmarkLayoutDoesNotCount`, `DailyAndWeeklyAreTheSameForEveryone` |
| Saving, bad settings, imports | `RunsAndReplaysAreKept`, `BadConfigurationsAreBroughtBackIntoRange`, `BadPlayerMadeDrillsAreRefusedWithAReason`, `RefusedFilesSayWhyInPlainWords` |
| Coach | `TheCoachFindsAPlantedWeaknessAndNothingElse`, `ChanceAloneRarelyBecomesAdvice` |
| Settings and presets do what their text says | `PresetsDoWhatTheirTextSays`, `TheRearAndSideSharesAreKept`, `TheStairShareIsKept`, `StraightApproachesChangeDistanceMoreThanDirection`, `MovesHaveARunUpAndTheirOwnPace`, `AFightInTheDistanceIsHeardButIsNotTheTask`, `OtherPeopleWalkAcrossTheOneToFollow` |
| Room settings, sources that point one way | `ThickerWallsStopMoreAndSoftRoomsRingLess`, `TheRoomOfAnOwnDifficultyIsUsed`, `ASourceThatPointsAwayIsQuieterAndDuller` |
| Volume of each kind of sound, too many sounds | `EveryVolumeSliderChangesOnlyItsOwnSounds`, `WhenTooMuchPlaysBackgroundGivesWayToFootsteps` |
| Measurements | `TrackingMeasuresTheTimeOnTheSource`, `ATargetSplitsListeningFromMouseControl`, `DrillNumbersAddUp`, `EveryDrillHasItsOwnNumbersAfterARun` |
| Adaptive runs | `AdaptiveRunsStartWithTheWeakSidesFromEarlierRuns`, `HarderAdaptiveRoundsUseMoreComplexPlaces` |
| Sensitivity finder stays separate | `AudioResultsNeverReachTheSensitivityFinder` |

## Checked in the running program with the scripted player

- All twelve drills played to a saved result with a working replay.
- Every audio page, the wizard and the editor fit at 1920×1080 at 100% and 160%, and at 1024×768 at 130%. Every control can be reached without a mouse.
- With the view held still, pictures taken while listening were compared pixel by pixel. Only the question text changed.
- Pausing, losing focus and an output device restarting in the middle of a round: the round was void, another was added, the run finished.
- Minimised and restored during a round: the run finished.
- Escape leaves every audio screen, and asks first when there is unsaved work.
- A benchmark, an adaptive run, a run with the direction ring, a routine mixing audio, rest and aim, export and import of a drill and a routine, and a harmful file that was refused.
- Starting and leaving a drill 40 times: no leftover nodes, and engine memory stayed at 58.6 MB from the eighth time on.
- Several walls and people selected, grouped, duplicated, deleted and undone in the editor.
- One replay compared with two other runs of the same rounds.
- The calibration picture hides the sound while a question is open and shows it after the answer.

## Performance

Measured alone, windowed at 1920×1080 without a frame limit, development build.

| | Behind the Partition | Two Routes |
| --- | --- | --- |
| Average frame | 0.78 ms (1285 a second) | 0.73 ms (1367 a second) |
| 99% of frames under | 1.23 ms | 1.97 ms |
| 99.9% of frames under | 1.55 ms | 2.48 ms |
| Longest frame | 18.7 ms | 7.8 ms |
| Frames over 4.17 ms (240 a second) | 3 of 24886 | 1 of 24135 |
| Sound dropouts | 0 | 0 |

The mixer needs a median of 0.24 ms, and 0.46 ms at 99.9%, of each 2.67 ms block with 22 voices.

This is a fast computer. **Audio drills have not been measured on a slower one, on the release build, or at full screen on a 240 Hz display.** The aim range on the release build averaged 1594 frames a second in the same window size, with 99.9% of frames under 1.31 ms. When five or six copies ran at once, single dropouts did occur.

## The output device

On the default output here (a virtual surround device, 96 kHz, 8 channels) sound is handed over about 20 ms ahead and the clock error stays under 1 ms. One run in five had a hiccup with a 16 ms jump. Rounds caught by such a jump are now void.

## Not verified

- Whether a person hears the directions, heights and distances as intended.
- Whether the sounds are convincing.
- Real headphones pulled out during a run. Only a simulated restart was tested.
- Total delay from click to ear.
- Aiming with a real controller.
- Sessions longer than a few minutes.

## Check it yourself

**Calibration** is the verification tool. It plays sounds whose direction only the program knows, asks where they were, and shows how many you got right for left and right, front and behind, height and distance. Half right on front and behind means guessing. It can also compare ear profiles blind.
