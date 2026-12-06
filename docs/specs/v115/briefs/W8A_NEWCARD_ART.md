# W8A brief: default-style illustration drafts for the three V1.1.5 cards (Codex)

Owner: Codex (image generation). Coordinator and reviewer: Claude. Input version: branch `codex/v1.1.5`,
plan `docs/specs/v115/UPDATE_PLAN.md` §4.5, §9.3 (Q3 recommendation A: new art, default style first, CP1 before the
other five styles).

## Goal

One accepted-for-review draft illustration in the DEFAULT style for each new card, made with the standard pipeline,
so the user can judge them at checkpoint CP1. Nothing goes into the game in this task.

| Card | Working name (final name is the user's, Q2) | What the card does | Subject to draw |
| --- | --- | --- | --- |
| C159 | 步步高升 (rising step by step) | rare straight core card: on a straight the score is multiplied, more for every extra consecutive pip | a tall bamboo stalk with clearly marked joints growing straight up, one die perched on each of four joints so the dice sit higher and higher from the bottom to the top, short upward strokes beside the tip |
| C160 | 回音壁 (echo wall) | every time a die is counted again (a retrigger) the hand gains base points | a curved round stone wall seen from slightly above, a single die standing in the open middle, several curved sound-wave arcs travelling out from the die, bouncing off the wall and coming back toward it |
| C161 | 水涨船高 (rising tide lifts the boat) | grows when other cards grow | a tall wooden measuring post standing in water, several plain tick marks and older water lines below the present surface, a small round tub-like boat with one die in it floating high near the top of the post, small ripples |

Look-alikes to stay clear of (from `ArtSource/Art11/subjects.json`): C29 dice on a staircase, C40 dice on a hinged rule,
C107 vine with growing dice, C83 boat with stepped dice and a bamboo pole, C08 one die with an oar, C55 measuring jug
with beads, C66 die with fading echo copies, C158 boomerang, C65 spotlit stage. Tick marks only, never digits or
letters. Pips are allowed but need not read as any specific numbers.

## Steps

1. Read `docs/art/AI_ART_PIPELINE.md` (§4 commands, §5 review checklist, §7 naming) and `docs/art/STYLE_GUIDE.md`.
   Follow them; they win over this brief if anything differs. Run `E:\anaconda3\python.exe tools/art_gen/artgen.py verify-kit` first.
2. Create `ArtSource/AIConcepts/v115-newcards/C159/job.json`, `.../C160/job.json`, `.../C161/job.json` in the format of
   `ArtSource/AIConcepts/v10-illustrations/C104/job.json`, with `"jobId": "V115-ART-C159"` etc. and
   `"category": "illustration"`. OMIT `contentId`: the cards are not in P0Config.json yet (artgen would refuse them).
   Put the subject from the table above (you may tighten the wording, keep objects, action and relations only).
3. `artgen.py prompt --job ...` for each, then `artgen.py generate --job ...` one card at a time (never in parallel).
4. Review each revision against the §5 checklist and its review sheet. If a revision fails a check (INVALID_RUN) or
   clearly misses the subject / reads as one of the look-alikes, generate the next revision with a corrected subject.
   At most 3 revisions per card; stop early when one is good.
5. Write `ArtSource/AIConcepts/v115-newcards/REPORT.md`: per card the revisions made, which one you propose and why,
   the checklist result, run-check status from record.json, and any problem. Be factual: do not call anything approved.

## Rules

- Do not edit anything outside `ArtSource/AIConcepts/v115-newcards/` (no production assets, no P0Config, no code, no
  docs, no style kit). Do not commit; do not run git commands that change the repository.
- No Unity, no Blender, no simulator, no other heavy process. One generation at a time.
- If image generation is unavailable or the quota is exhausted, stop and say so in REPORT.md.
