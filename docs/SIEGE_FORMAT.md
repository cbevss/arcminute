# Siege guide format

One JSON file per map in `data/siege/maps`, named after the map id. `python tools/author/siege_check.py <map id>` checks it. The app runs the same rules in `core/learn/LearnCheck.cs`.

Everything is plain data. Operator ids come from `data/siege/loadouts.json`, which holds Ubisoft's own loadouts for the season in its `season` field.

## Map

| Field | Meaning |
|---|---|
| `schema` | `arcminute.siege-map/1` |
| `id`, `name` | Ubisoft's id from the map page address, and the name shown in the app |
| `about` | How the map plays, two or three sentences |
| `version` | Which build of the map this describes, such as "June 2026 update" |
| `floors` | List of `{id, name, rooms: [{name, alt: [other callouts], note}]}`. `id` is `B`, `1F`, `2F`, `3F` or `4F` |
| `links` | Vertical facts: `{from, to, kind, note}`, kind is `above`, `stairs` or `hatch`. `from` is the lower room |
| `spawns` | Attacker spawn names |
| `sites` | See below. Empty only for a map with no Bomb mode |
| `sources` | List of `{id, url, kind, claim, accessed}`. `kind` is `official`, `match`, `player`, `guide` or `community` |
| `unsure` | Sentences naming anything that could not be confirmed on the current version |
| `checked` | Date of the last review, `YYYY-MM-DD` |

## Site

| Field | Meaning |
|---|---|
| `id` | `<map id>-<short room>-<short room>` |
| `name`, `floor`, `rooms` | Rooms must be listed under `floors` |
| `overview` | What decides this site |
| `key` | Three to six places or walls that matter, each with why |
| `attack` | `{plan, intel, entry, utility, breach, vertical, flank, time, plant, post, switch, solo, mistakes: [], counter: [{if, do}]}` |
| `defend` | `{plan, walls: [{what, why, who}], openings, hatches, vertical, intel, deny, area, roam, anchor, late, retake, solo, mistakes: [], adapt: [{if, do}]}` |
| `ops` | `{attack: [{op, why}], defend: [{op, why}]}`, five or more each, tied to this site |
| `audio` | `[{hear, means, do}]`, three or more |
| `quiz` | `[{q, options, right, why}]`, four or more. `right` is an index |
| `sense` | `[{side, state, ask, options: [{do, good, bad, mark}], more, flip}]`, two or more, one per side. `mark` is 0 to 3. At least two options score 2 or 3. `more` is what extra information would help, `flip` is what would change the answer |
| `strategies` | Three or more attacking and three or more defending |

## Strategy

| Field | Meaning |
|---|---|
| `id` | `<site id>-<a or d>-<slug>` |
| `name` | Short, memorable, not a team's name |
| `named` | `arcminute`, or `community` with a source when players already use the name |
| `side` | `attack` or `defend` |
| `style` | `ranked`, `coordinated`, `beginner`, `aggressive`, `intel`, `utility` or `bans` |
| `level` | 1 to 3, how much teamwork it needs |
| `evidence` | `tournament`, `explained`, `adaptation`, `ranked`, `original`, `historical` or `review` |
| `refs` | Source ids, or round ids from `evidence.json`. Needed for everything except `original` and `review` |
| `basis` | One sentence: what the source shows, and what is our own reading |
| `summary`, `needs` | The idea, and what it depends on |
| `prep`, `early`, `mid`, `late` | The four phases for the whole team |
| `turns` | Decision points, `[{if, do}]`, two or more |
| `say` | Two or more real callouts using this site's names |
| `mistakes` | Two or more |
| `beat` | How the other side beats it |
| `planb` | What to do when it fails |
| `why`, `weak`, `good` | Why these five, what the team lacks, what it is good against |
| `bans` | `[{op, swap, change}]`: if `op` is banned take `swap`, and what changes |
| `team` | Exactly five different operators of this side |

Team member: `{op, role, also, gear, job, prep, early, mid, late, say, alt, swap}`. `gear` must be in that operator's own gadget list. `alt` is a replacement operator not already in the team, `swap` says exactly what changes.

Attack roles: `entry`, `second`, `breach`, `support`, `flex`, `intel`, `flank`, `clear`, `vertical`.
Defence roles: `anchor`, `anchor2`, `roam`, `shallow`, `intel`, `deny`, `projectile`, `area`, `flex`, `support`.

## Rules

- Only claim what a source shows. Match logs name a few operators and results. They do not show a setup, so `tournament` is used only for facts in the round itself. A plan built around such a round is an `adaptation`.
- Anything not confirmed on the current version of the map goes in `unsure`, and the text avoids relying on it.
- No pick rates, win rates or team claims without a source.
- Write in our own words. Do not copy sentences, diagrams or setup lists from guides.
