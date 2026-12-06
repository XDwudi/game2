# W5 brief: the balance simulator follows the p1.1.5 rules

Owner: an implementation subagent. Coordinator and reviewer: Claude. Branch `codex/v1.1.5`. Read this whole file first.

## Goal

`tools/balance_sim` (the .NET 10 simulator that compiles the real `DicePrototype/Assets/Game/Core/Rules` and `Core/Session`)
must simulate p1.1.5 exactly as the game does, so W6 can calibrate the five difficulty curves on it:

1. **Fast scorer** (`Fast.cs`): `Build.Score` and everything it reads must give the same score as
   `ScoreCalculator.Evaluate` for every submission under the p1.1.5 configuration. `BalanceSim verify` must report
   **0 differences over at least 200,000 hands**, with a coverage counter for every new rule that is not 0 (see below).
2. **Bot** (`Runner.cs`): plays p1.1.5 sensibly: it values the 50 changed cards and C159-C161 with their p1.1.5 effects,
   estimates the growth of the new growth kinds (hand-multiplier growth C11 C81 C83 C84 C85; conditional additive growth
   C08 C14 C18 C28 C40 C75 C77 C102 C144 C148 C153 C156 C161; C135 per item), and can upgrade `scatter` like any hand.
   Its self-check "predicted submission score = session's actual score" must stay at 0 differences.
3. **Difficulty**: `run` (and `trace`, and anything else that starts a run) takes `--difficulty D1..D5` (default D1) and
   sends it in the NewRun command (`SessionCommand.difficultyId`). Run JSON output records the difficulty.
4. **Granted start**: `run --grant C159,C29` starts every run with those cards (as the scratch copy below does), for W6's
   granted-start tests. Keep or port whatever the copy needs for that.
5. `ConfigValidationRelaxed.cs`, the 13-hand arrays in `Program.cs`, and anything else pinned to p1.1.4 follow the
   p1.1.5 config: 14 hands (scatter is the 14th, structural priority 0), colours as hand-multiplier terms, 153 cards,
   `difficulties` instead of stage targets. The relaxed validation used by `calibrate.py` candidate configs must accept a
   config whose difficulty targets differ from the shipped ones (same rules as `ConfigValidation.ValidateDifficulties`).
6. `calibrate.py` and `make_targets.py` (and `make_candidate.py` if it touches targets) work on one difficulty tier at a
   time: they read `difficulties[i].normalTargets` and write a candidate config in which only that tier's targets change.
   `summary | predict | solve` must read a p1.1.5 run JSON. Update `tools/balance_sim/README.md` for every changed command.

## The rules (authoritative sources, in this order)

1. The game's code at HEAD: `DicePrototype/Assets/Game/Core/Rules/ScoreCalculator.cs`, `ScoreExplanation.cs`,
   `ControllerRules.cs`, `Core/Session/*.cs`. **The fast scorer must match this code**, whatever any document says. If you
   believe the game code is wrong, report it; do not change Core.
2. `docs/specs/v115/RULES_DELTA.md` (what changed and why) and `docs/specs/v115/UPDATE_PLAN.md` §4, §8.2.
3. A starting point you may copy from: the scratch simulator copy in `artifacts/cache/v115/sim115r4/src/` (`Fast.cs`,
   `Runner.cs`, `Program.cs`, `ConfigValidationRelaxed.cs`). It implements the same rules behind parameter switches read
   from `artifacts/cache/v115/sim115r4/notes/r4f.params.txt` through a patched Core copy (`Core/Rules/R2.cs`). **Do not
   copy the switches.** Port only the final behaviour, written directly against the configuration (no `R2`, no `CAND`,
   no params file), and delete everything the user rejected: the short / long straight (`straight.short*`,
   `straight.long*`), the global retrigger bonus (`retrigger.bonusBase`), the linear C158 (`linearPer100`),
   `C83.minRun`, `C26.firstDieEachStage`, `removecard`, `bot.pairLookahead`, `C29.lengthBonus`, C40 as a hand-growth card,
   the r2 colour-as-additive path, C147 / C139 / C152 as power cards. Where the copy and the game code differ (for
   example C74 is `+4 and x1.5` in the game, `x2` in r4f.params.txt), the game code wins.

## Coverage counters `verify` must show above 0

scatter as primary hand (levelled); colour term in H (red, blue, C18 both); stacked C29 (1, 2, 3 sources); C159 factor;
C160 base add; each new retrigger source (C03, C20, C80, C92, C106, C109 even, C137, C147 capped); C68 on the first
submission; "exactly" triggers of C84 / C85; C86 power; C103 third tier; each growth kind's value in a score; C135 with a
grown value; C34 / C35 / C24 per-die adds; BaseAddHalf with C160; MultiplierHalf with C159.

## Rules for you

- Write only under `tools/balance_sim/` (and its README). Never edit `DicePrototype/**`, `docs/**` (except notes you
  add in `docs/specs/v115/W5_NOTES.md`), `tests/**` outside `tools/balance_sim`, or the scratch copy.
- Build into your own output folder (`-o artifacts/cache/v115/w5/bin`) so you never collide with a running simulator.
- CPU: at most one simulator process at a time, 4 threads, normal priority is fine (no Unity runs during W5). A 300-run
  `run` takes 30-40 minutes: you do not need one; a 20-run smoke per difficulty is enough.
- Do not pipe simulator output through `Select-Object -First` (it kills the process before it writes its JSON). Read run
  JSON files (7-15 MB) with short Python scripts, never with PowerShell `ConvertFrom-Json`.
- Windows PowerShell 5.1; Python `E:\anaconda3\python.exe`; git
  `C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe` (not on PATH).
- Commit in small working pieces, only your paths: `git -c maintenance.auto=false -c gc.auto=0 commit -F <file> -- <paths>`,
  message file UTF-8 without BOM, last line `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Check `git status`
  first: the coordinator commits Core, UI and tests in the same checkout. Never push, never switch branches.

## Deliverables and report

1. The working simulator (commits), `tools/balance_sim/README.md` updated, `docs/specs/v115/W5_NOTES.md` (what changed,
   what you removed, any place where you think the game code and RULES_DELTA disagree).
2. Evidence in `artifacts/cache/v115/w5/`: the `verify` output (hands, differences, every coverage counter), one 20-run
   `run` per difficulty D1-D5 (win counts only, they are not calibration), the bot self-check result.
3. A short English report: commits, verify numbers, coverage counters, smoke results, anything unfinished.
