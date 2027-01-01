# How runs are scored

The rules live in `core/Scoring.cs` (scoring version 1). The same code scores live play, replays and the scripted test players.

## One round

Every round gets a score from 0 to 1.

**Shooting rounds.** `completion x speed x care`

- Completion is 1 when every required hit landed. Otherwise it is half the share of hits you landed. No hits scores 0.
- Speed is `1 - SpeedShare x time used / time allowed`. SpeedShare is set per drill, 0.5 by default.
- Care multiplies the score by the drill's miss factor (0.8 by default) for each shot that hit nothing and each shot fired before a target was there. Holding the trigger therefore loses to aiming.

**Sustained fire.** Care is `0.25 + 0.75 x share of shots that hit`, because single misses are normal there.

**Tracking.** 70% is the share of visible time spent on the target. 30% is how close the crosshair stayed when it was off. Time behind cover is not counted against you, but a round is judged over at least 30% of its window, so waiting for the target to hide does not help.

**Protected targets.** Hitting one multiplies the round by 0.25. Hitting a target in the wrong order multiplies it by 0.6. Touching a hazard while moving multiplies it by 0.8.

**Hold-fire rounds.** Full score for not shooting. Hitting the protected target scores 0.

## One run

The run score is 1000 times the average of the shooting rounds. If the drill has hold-fire rounds, that is multiplied by `0.4 + 0.6 x hold-fire average`. Refusing to shoot and shooting at everything both lose.

Rounds cut short by a pause, lost focus or a frame stall are not scored. They stay in the record with their reason and are shown as "not counted".

## The score while you play

Every drill shows its score at the top of the screen. Questions and matching show it beside their title, out of 100. It is the same score that is saved at the end, filling up as you play: each round adds its share once it is over. Aim drills fill up to 1000, listening drills to 100. While you follow a target, its share grows as you follow it and is marked as not final until the round ends. Listening benchmarks show that share only at the end of a round, because it would tell you whether you are aiming the right way. Only [Sixth Sense](SIXTH_SENSE.md) counts points without an upper limit and multiplies them by a streak.

The score is hidden in the blind blocks of the sensitivity test, where knowing it could change the answer. Size, opacity, position and each part can be changed in Settings, Live score. Replays show the score of every moment.

## Fairness rules

- **Order grace.** In drills with an order, a target that has just become valid cannot make a shot at another target "wrong" for 0.35 s. That covers reaction time.
- **Shots on their way.** A projectile fired before the order changed is not counted as wrong when it lands.
- **Weapon ready.** Every round starts with a loaded weapon that can fire at once.
- **The frame you saw.** A shot is resolved against the picture that was on screen when you pressed, not against a later simulation step.

## What is compared with what

Personal bests, trends and leaderboards only compare runs with the same drill version, difficulty, length, input type and sight. Tuned runs, test blocks and controller runs are kept apart. Leaderboards with friends show the sight beside a score instead of splitting by it.

## Playing with friends

Every round gives up to 100 points, so different kinds of drills count the same.

| Kind | Points |
|---|---|
| Aim | The score divided by 10, times the share of rounds that were played |
| Listening | The score, times the share of rounds that counted. Two interrupted rounds are free |
| Questions | The share that was right |

Everybody plays the same layouts. The host plays every aim and listening result again from the recorded mouse movement and uses the score that comes out. Questions cannot be checked. "Not checked" does not mean that somebody cheated. A changed or automated input that was recorded normally would pass, so play with people you trust.

## How drills are checked

`arcminute-tool content` plays every drill at every difficulty with scripted players. A precise player must be able to finish. Ordinary play must beat firing constantly and must beat doing nothing. These are simulated players. They show that a drill can be completed and cannot be cheated in those two ways, not that it is fun or that it improves your aim.
