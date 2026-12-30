# How the sensitivity test decides

The rules live in `core/Experiment.cs` (rules version 2). Measured error rates are in [STUDY.md](STUDY.md).

## What is compared

A test compares turn speeds, written as ratios of your current one. Each is moved to the nearest value the game accepts, and values that land on the same setting are dropped. Settings outside your comfort limits, or where a half turn would not fit on your mouse pad, are never tried.

| Test | Settings | Blocks |
| --- | --- | --- |
| Quick check | 0.85, 1, 1.15 | Two matched passes |
| Full test | 0.75, 0.87, 1, 1.15, 1.33, then two close to the leader | Two matched passes, one closer pass, then four fresh pairs |
| Scope test | The same five steps for one sight, hipfire unchanged | As the full test |
| A/B retest | Two settings | Four fresh pairs, with a blind preference question |

If the leader sits at the edge of the range, one further step is offered when it is still inside your limits.

## Keeping it fair

- **Matched layouts.** Within a pass every setting gets the same targets, mirrored for every other setting.
- **Order.** The second pass runs in reverse order. Steady learning or tiredness then affects the settings about equally.
- **Settling.** An unscored run follows every change of setting, and it is equally long each time.
- **Hidden values.** Labels are neutral and the values stay hidden until the end.
- **Fresh final rounds.** The final pairs use layouts that were not used in the search. The search picks who goes to the final. Only the final decides.
- **Interrupted blocks** are replayed on a new layout. The interrupted one is kept with its reason.
- **Same pace.** Test rounds have shorter waits than practice rounds. All settings get the same pace.

## Picking the finalist

Each pass is scored against its own average, using your skill weights. The leader is chosen from 40% of its own result and 60% of a smooth curve through all settings, so one lucky block does not win.

## The decision

For each final pair the test takes the difference in weighted score, on a scale of 0 to 100.

- The spread of the differences is blended with a starting value of 5 points worth 3 pairs. A few similar pairs cannot look more certain than they are.
- The smallest change worth making is 3 points, or 30% of how much your own setting varied, whichever is larger.

| Result | When |
| --- | --- |
| **Try this setting** | The average gain reaches that minimum, stays above zero after subtracting 2.45 standard errors, at least 70% of pairs agree, and accuracy did not clearly drop |
| **Keep your setting** | The gain is most likely below the minimum, your setting is clearly better, or the alternative was faster but clearly less accurate |
| **More data** | Anything else. Two more pairs can be added, up to ten |

Each extra pair raises the bar by 0.07 standard errors, because looking repeatedly raises the chance of a lucky result. If more than a quarter of the blocks were interrupted, the test does not decide.

A quick check uses the search passes themselves and a stricter 2.8 standard errors. Its answer is always marked as an early sign.

No percentage of confidence is shown. The test cannot honestly give one for a single person.

## Measured error rates

From 1000 simulated tests per row (rows are players with a known best setting):

- A clear optimum 25% away was found in 93 to 95% of full tests, and 99% when extra pairs were played.
- A modest optimum was found in 41%, or 73% with extra pairs. Most of the rest ended as "more data".
- A player with no real difference was told to change in 1.7%, or 3.1% with extra pairs. For a very uneven player with a tie it was 6.5% and 9.0%.
- The quick check found a clear optimum in 53 to 60%.

These numbers describe simulated players. They have not been measured with people.

## Which drills are used

Each test uses flicks, tracking and one precision or switching task. Eight games use one of their own drills for the third task: Siege, Counter-Strike 2, Destiny 2, Titanfall 2, Delta Force, Insurgency Sandstorm, Black Ops 7 and Halo Infinite. The other 24 use the shared task. Their own drills were tried, but either the scripted player's score hardly changed with sensitivity or a round took too long for the promised test length.

## Length

Shown lengths come from the actual schedule. `data/pace.json` holds how much of each round's time ordinary play uses, measured with the scripted player, plus 15% for people. Rebuild it with `arcminute-tool pace` after editing drills.
