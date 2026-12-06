# W5B 任务书：仓库模拟器加“搭配试算”（combos）模式

协调者：Claude。分支 `codex/v1.1.5`（不要切换分支，不要推送）。可以提交，只提交你的路径，提交说明 UTF-8 无 BOM，结尾 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；用 `git -c maintenance.auto=false -c gc.auto=0 commit -F <说明文件> -- <路径>`。git 在 `C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe`（不在 PATH 上）。

## 1 为什么

验收 V115-B09（1,733 组流派搭配里低于现行 0.9 倍的不超过 90 组；除顺子前期、红组后期、同点与葫芦前期外不超过 20 组）与 V115-B11（8 骰同点情景的一关得分不低于 p1.1.4 的 0.95 倍，搭配试算的 same/L 行）要用“搭配试算”量。方案 §11 规定模拟条件一律用通过 `verify` 的仓库内模拟器（`tools/balance_sim`）在冻结配置上跑。试算时的 combos 模式只在仓库外的副本里（`artifacts/cache/v115/sim115r4/src/Combos.cs`、`combos_report.py`、`run_combos.ps1`），W5 没有搬（见 [W5_NOTES](../W5_NOTES.md) §3）。本任务把它搬进仓库模拟器。

## 2 输入（只读）

- 副本：`artifacts/cache/v115/sim115r4/src/`（`Combos.cs`、`combos_report.py`、`run_combos.ps1`、`Program.cs` 里 combos 的接线）；规格 `artifacts/cache/v115/sim115r4/specs/full_c.spec.json`（1,733 行）；现行规则下的结果 `artifacts/cache/v115/sim115r4/results/full_base.jsonl`（副本在 p1.1.4 规则下跑的，方案 §1 说副本与真实规则在现行内容上对拍 0 差异）与 `full_r4e.jsonl`；副本说明 `artifacts/cache/v115/sim115r4/notes/README_R3.md`、`README_R4.md` 里 combos 的部分。
- 仓库模拟器：`tools/balance_sim/`（W5 版，`Fast.cs`、`Runner.cs`、`Program.cs`、README）。规则以游戏代码为准（`DicePrototype/Assets/Game/Core/**`）。
- 方案 [UPDATE_PLAN](../UPDATE_PLAN.md) §3.6（试算的表与“低于现行 0.9 倍”的分类）、§11 的 B09、B11。

## 3 要做的

1. `tools/balance_sim/Combos.cs`：把副本的 combos（与 addOne）模式搬过来，接到仓库 `Fast` / `Runner` 的接口上；`Program.cs` 只加 `case "combos"` 的接线。**不要带任何规则开关**（`R2`、`CAND`、params 文件、`-Ovr`）：仓库模拟器只有游戏的真实规则。输出格式（jsonl 每行的字段）保持与副本一致，好与 `full_base.jsonl` 逐行对比。
2. `tools/balance_sim/combos_report.py`：搬副本的报告脚本，加一个比较命令：给“现行”与“新”两份 jsonl，按行 id 配对，输出 B09 的两个数（低于 0.9 倍的组数；去掉顺子前期、红组后期、同点与葫芦前期之后的组数，分类照方案 §3.6 的表）与 B11 的数（same/L 行，8 骰同点情景的一关得分比）。分类规则写进脚本并在说明里写清依据。
3. `tools/balance_sim/README.md` 加 combos 一节（命令、输出、比较、已知限制）。
4. 验证（都要真实跑，写进说明）：
   - `--dry-run`（或副本的等价开关）对 `full_c.spec.json` 得到的行数与副本相同（1,733）。
   - 可重复：同一种子同一规格跑两次，输出逐字相同。
   - 与副本对照：选一份小规格（50–100 行，涵盖对子、葫芦、同点、顺子、红、再计各流派），仓库版在当前 p1.1.5 配置上跑，副本用 `r4f` 参数（`notes/r4f.params.txt`，见副本的 run 脚本）在同一配置、同一种子上跑；逐行比较。不一致的行逐条解释（已知：C74 副本 ×2 不加、游戏 +4 且 ×1.5；C34/C35 的触发；C29 叠加写法；C147 次数上限——见 W5_NOTES §3），除了这些已知差异以外不能有不一致。
   - 比较命令在 `full_base.jsonl` 对 `full_r4e.jsonl` 上跑一遍，结果应与方案 §3.6 的“86 组”同一量级（写出实际数；不一致时说明原因）。

## 4 限制

- 同时运行的有五档校准（W6），机器很忙：每次模拟最多 4 线程、进程设为 Idle 优先级，只跑小规格；**不要跑 `full_c` 的整份 1,733 行**（协调者在冻结配置定下来后自己跑）。
- 可写路径只有：`tools/balance_sim/Combos.cs`、`tools/balance_sim/Program.cs`（只加接线）、`tools/balance_sim/combos_report.py`、`tools/balance_sim/README.md`（只加一节）、`docs/specs/v115/W5B_NOTES.md`，以及你的运行输出放 `artifacts/cache/v115/w5b/`。不改 `Fast.cs`、`Runner.cs`（真要暴露一个辅助方法，在说明里写明并保持行为不变）、不改游戏代码与配置、不改 `tools/balance_sim/candidates/`、不碰 `artifacts/cache/v115/w6/` 与副本目录。
- 编译到自己的目录：`dotnet build tools/balance_sim/BalanceSim.csproj -c Release -o artifacts/cache/v115/w5b/bin`（别的进程占着别的 bin）。
- 一次提交一块能编译、能跑的内容，别留大段未提交的改动。

## 5 交付

`docs/specs/v115/W5B_NOTES.md`：搬了什么、去掉了什么、接口上的改动、四项验证的命令与真实结果、已知差异逐条、还没做或拿不准的。最终回报里给出提交号与这四项验证的结论。
