# Patches and content updates

Content is written for Y11S4, Operation Vital Signal, released 1 December 2026, and was checked on 31 December 2026.

## In the app

- Every guide shows the version it describes and its review date. After 200 days it says that the map or its operators may have changed.
- Siege Academy has "Install an update file" for one JSON file that replaces a map guide, the operator guides, the loadouts, the job table, the match evidence or the map list. It must pass every check in [CONTENT_VALIDATION.md](CONTENT_VALIDATION.md). An older file does not replace a newer one, and removing an update brings the built-in content back.
- Your notes, favourites, results and own strategies are kept apart from content and survive updates.

## After a new season

1. Compare Ubisoft's operator pages with `data/siege/loadouts.json`, and set `season` and `checked`.
2. For each changed operator, the library lists every strategy, site and guide that mentions them (`TouchedByOperator`). For a reworked map it lists every site and strategy on it (`TouchedByMap`).
3. Give anything in doubt the label `review`, or `historical` when it belongs to an old version. The app shows both plainly.
4. Update `data/siege/catalogue.json` for the ranked pool.
5. Compare `data/guns/r6siege.json` with the sources it names, and set `build` and `checked`. Changed recoil makes old replays of that gun play differently, so add a new gun id when the numbers change.
6. Run `arcminute-tool siege --write`, `arcminute-tool docs` and the tests.

## App versions

| Data | Rule |
|---|---|
| Aim drills | A changed drill gets a higher `v`. Old results stay and are not compared with new ones |
| Audio drills and map sounds | The same, with `AudioDrill.V` |
| Saved files | Each has a `schema`. Unknown ones are refused, never guessed |
| Settings from 1.0.0 to 1.3.0 | Open in 1.4.0. New settings take their usual value. Siege sights that the game no longer has are dropped, the others keep their value |
| Results from before 1.4.0 | Stay, on the leaderboard for the drill's own weapon |
| Challenge files with a gun or sight | Need 1.4.0 or later |
| Rooms | Everybody needs the same version of Arcminute. Others are told so when they join |
| Score files | Open in later versions. A changed drill has its own leaderboard |
