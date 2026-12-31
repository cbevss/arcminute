# Content validation

`arcminute-tool siege` checks all learning content. The tests run the same rules, and so does the app before it installs an update or opens a shared file.

## What it checks

- Every map on Ubisoft's list has a guide. Every site has all parts, three or more strategies a side, five or more operators a side, sounds, questions and decisions.
- Room names used by sites and links exist on that map.
- A strategy has five different operators of the right side. Each one's gadget is in their real loadout, their replacement is not already in the team, and every phase has an instruction.
- Ban answers and references point to things that exist. A label that claims evidence has a source of the right kind.
- Every operator has a guide and is used somewhere.
- Every question has one right answer that exists. Every decision has at least two good options.
- Situations are tried with every number they can take, and no placeholder is left in the text.
- No long passage is used for two sites, and no two strategies share a summary.
- Practice plans have steps, a length and a way to measure them.
- Guides that were not reviewed for 200 days are reported, and the app shows that to the player.

There is no field that could lock content. A test fails if one is added.

## Last result, 31 December 2026

27 of 27 maps, 103 sites, 625 strategies, 78 operators, 127 rounds, 24 situations. 0 problems, 0 repeated passages.

A rule can only find what is missing or contradictory. Whether advice is good was reviewed by reading, not proven.

## Files from others

Strategies, maps, drills and content updates are data. They are limited in size and depth, checked as a whole and refused with a reason. They cannot contain code, and paths to other files are not followed.

Documents that list content are written by `arcminute-tool docs`, `arcminute-tool siege --write` and `arcminute-tool maps --write`. Do not edit those by hand.
