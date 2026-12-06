# V1.1.5 W5B 仓库模拟器的搭配试算（combos）：说明

交接包：[briefs/W5B_COMBOS.md](briefs/W5B_COMBOS.md)。起点：试算副本 `artifacts/cache/v115/sim115r4/src/` 的 `Combos.cs`、`combos_report.py`、`run_combos.ps1` 与 `Program.cs` 里 combos 的接线
（只读；为了编译，把它整个复制到 `artifacts/cache/v115/w5b/scratch_src/` 再编译，副本目录本身没有动）。规则以游戏代码为准（W5 的快速计分，见 [W5_NOTES](W5_NOTES.md)）。
工具说明在 `tools/balance_sim/README.md` 的“搭配试算（`combos`，W5B）”一节。全部证据在 `artifacts/cache/v115/w5b/`。

## 1 输入版本

- 分支 `codex/v1.1.5`，开工时 HEAD `eaef0de8`。`DicePrototype/Assets/Game/Core` 与 `P0Config.json` 自 `107577fb` 起没有变（`git diff 107577fb HEAD` 为空，工作区也没有改动），
  配置 SHA-256 `4b3c5cd6ba1f8969315d4f9a969c85e59a0d336fe6c473ad2c86511525e21fc4`（p1.1.5，与 W5 的证据同一份）。`Fast.cs`、`Runner.cs` 没有改。
- p1.1.4 配置（副本对照用）：`d1997d8c` 的 `P0Config.json`，取出为 `w5b/P0Config_p114_d1997d8c.json`，SHA-256 `a8808ca5…`，与 `full_base.jsonl` / `full_r4e.jsonl` 的 meta 一致。
- 副本参数：`artifacts/cache/v115/sim115r4/notes/r4f.params.txt`（`CAND=r3`，副本 run 脚本的用法）。
- .NET SDK 10.0.403。仓库版编译到 `w5b/bin`（`dotnet build tools/balance_sim/BalanceSim.csproj -c Release -o artifacts/cache/v115/w5b/bin`），副本编译到 `w5b/scratch_bin`。
- 每个模拟进程 4 线程以内、Idle 优先级（`w5b/run_w5b.ps1` 启动并设优先级）；没有跑整份 `full_c`。

## 2 搬了什么

| 文件 | 内容 |
| --- | --- |
| `tools/balance_sim/Combos.cs` | 副本的 combos 与 addOne 两种模式：规格解析（`defaults`、`phases`、骰子、栏位、提交次数、投掷、等级、钱包、道具、固定卡、候选池、`choose`、`poolState`、`poolFirst`、`maxCards`、`exclusive`、`candidates` / `exclude` / `"all"`、`growthDefaults: "mid"`、`targets`、`boss`、`c156Target`、`previousPrimary`、`allowDuplicates`）、组合枚举、构筑（`Program.Fresh` / `Program.Ctl`，与 `scen` 同一条路）、逐行测量（`Program.Measure` 的手循环逐句照抄，另记留池骰与主牌型）、每个条目第一行对 `Program.Measure` 的自检、按枚举顺序写出 jsonl。行字段与副本相同（见 §3 的 `chain`） |
| `tools/balance_sim/Program.cs` | 只加一行：`case "combos": return Combos.Run(args, cfg, P, Par, ConfigSha, Difficulty);` |
| `tools/balance_sim/combos_report.py` | 副本的 Markdown 报告（一份或两份并排，原样搬，标签按 `cand` 或“配置版本 + 档位”取）；新加 `compare` 命令算 B09、B11（§5） |
| `tools/balance_sim/README.md` | 新加“搭配试算（`combos`，W5B）”一节：命令、参数、规格、输出、比较、已知限制 |

`run_combos.ps1` 没有搬：它的内容主要是设 `CAND` / `CAND_FILE` / `CAND_OVR` 与副本的 bin 目录，仓库里用 README 的 `dotnet $sim combos …` 直接跑；
Idle 优先级与线程数由跑的人决定（W5B 用的启动脚本 `w5b/run_w5b.ps1` 留在证据目录，不进仓库）。

## 3 去掉了什么、接口上的改动

去掉的（仓库模拟器只有游戏的真实规则）：

- 规则开关：副本 Program 里对 combos 的 `CAND` 守卫、meta 的 `cand` / `candOvr` 两项；仓库版不读任何 `CAND*` 环境变量（对照时副本照常读）。
- `chain`（`ChainLog` 连携计数，副本 r4 才加的输出，W5 没有搬 `ChainLog`，见 W5_NOTES §3）：行里没有这一项。`full_base.jsonl` 本来就没有它。
- 两个直接写 `Build` 字段的口子：规格的 `buildFields`，以及 `handLevels` 里配置没有的牌型名转成 `Build.<名>Lv`（副本为“散点还不在对局状态里”留的）。p1.1.5 的散点就在对局状态里，
  所以前者在规格里出现就报规格错误，后者（配置没有的牌型名）也直接报错，不再警告后忽略。自检因此不再有“跳过”的情形。

接口上的改动：

- `Combos.Run` 多一个参数 `difficulty`（`Program` 的 `--difficulty`，缺省 D1）。`Program.Fresh()` 本来就按它开局；Combos 用它读目标：
  `targets` 的 `"STAGE_xx"` = 这一档的普通目标（`GameConfig.StageNormalTarget`），`"STAGE_xx:risk"` = `StageRiskTarget`（高压关 1.5 倍），`reachesStageTarget` 同样按这一档；
  C156 缺省比较的目标仍是第 1 关的（`Build.From` 按对局难度读）。meta 多一项 `difficulty`。得分本身与档位无关。
- `Simulate` 不再接 `Entry`（没有字段微调了）。用到的 `Program.Fresh / Ctl / Measure / MidGrowth`、`Build`、`Planner`、`Params`、`StageCtx` 在仓库里本来就是 public，没有为此暴露新方法。
- `scatterPct` 的含义照旧：主牌型为 −1 的手（散点，或没有有效提交）。仓库的 `Program.Measure` 另把散点记到 `prim[13]`，但 Combos 自己数，输出与副本口径相同；散点行（下标 13）不会出现在 `primaryPct` 里。

## 4 验证（命令与真实结果）

全部在 `artifacts/cache/v115/w5b/`，工作目录是仓库根；`run_w5b.ps1 -Tag <名> -Dll <bin> -SimArgs @(...)` 以 Idle 优先级启动一个进程。

| # | 项 | 命令（要点） | 结果 | 文件 |
| --- | --- | --- | --- | --- |
| 1 | 行数（`--dry-run`） | 仓库：`combos --spec artifacts/cache/v115/sim115r4/specs/full_c.spec.json --hands 500 --threads 4 --dry-run`；副本：同一规格，`--config w5b/P0Config_p114_d1997d8c.json` | 两边都是 50 个条目、**1,733 行**；50 行“条目 / 模式 / 固定卡数 / 池 / choose / 行数”逐字相同（0 处不同）；与 `full_r4e.jsonl` meta 的 1,733 行一致；无警告 | `dryrun_full_c.log`，`scratch_dryrun_full_c.log` |
| 2 | 可重复 | 仓库版同一命令跑两次：`combos --spec w5b/small_cmp.spec.json --hands 100 --threads 4 --seed 99` | **逐字节相同**（两份 SHA-256 都是 `ee800a09…`，见下文） | `repo_small_a.jsonl`，`repo_small_b.jsonl` |
| 3 | 与副本对照 | 同一份 91 行规格、100 手、种子 99；仓库版在 p1.1.5 配置（D1）上，副本 `CAND=r3` + `r4f.params.txt` 在 p1.1.4 配置上；`w5b/cmp_rows.py` 按行身份配对逐值比较 | 91 行里 **76 行逐值相同，15 行不同，全部是已知原因**（见下） | `scratch_small_r4f.jsonl`，`repo_small_a.jsonl`，`cmp_scratch_repo.txt`，`cmp_scratch_repo_diff.tsv` |
| 4 | 比较命令 | `python tools/balance_sim/combos_report.py compare artifacts/cache/v115/sim115r4/results/full_base.jsonl artifacts/cache/v115/sim115r4/results/full_r4e.jsonl` | 1,733 对全部配上；**B09 86 组**（限 90）、去掉三类后 **25 组**（限 20）；**B11 0.992** | `compare_base_r4e.md` / `.json` |

另跑了两项不在交接包里的检查：

- 规格的其余写法（`feature_smoke.spec.json`，13 行、20 手、`--seed-per-row --difficulty D3`）：addOne、`boss`、`c156Target`、改栏位 / 提交 / 投掷（走 `StageCtx`）、临时骰、`each` 改骰面与金面加重、
  道具、`previousPrimary`、`handLevels` 带散点、`colorLevels`、`growthDefaults: "mid"`（C51 取 320）、`phases`、`poolFirst`、`allowDuplicates`、`exclusive`、`maxCards`（跳过 12 个组合）、
  `"STAGE_05:risk"` 与数字目标都按预期写出（D3 的第 5 关 3,000、高压 4,500）；3 个条目的自检都是 ok，退出码 0。`feature_smoke.jsonl` / `.log`。
- 去掉的写法确实被拒：`buildFields`（`bad_buildfields.spec.json`）与配置没有的牌型名（`bad_hand.spec.json`）都以规格错误退出（退出码 2）。

全部运行的每个条目自检（第一行与 `Program.Measure` 逐值相同）都是 ok，没有失败行。

### 对照规格

`small_cmp.spec.json`（SHA-256 `f4134581…`，91 行）从 `full_c.spec.json` 取条目（骰子、等级、固定卡照抄，池缩小）：对子前期 15、葫芦中期 10（C11 成长 1500）、同点后期 10（8 颗全 6）、
顺子前期 10（含 C29）、顺子中期 10（固定一张 C29，池里还有一张 C29，`allowDuplicates`：4 行两个 C29 来源、6 行一个，另有 C159）、红中期 15（6 颗全红骰）、再计前期 21（C158 C64 C65 C109 C68 C147 C74）。
比较的字段：`capacity cards chosen dice entry fixed growth hands mean median mode nDice p10 p90 phase poolDice primaryPct role rolls row scatterPct seed stageTotal submissions type`。
不比的：`targets` 与 `reachesStageTarget`（副本读 p1.1.4 的目标，仓库读 D1 的目标，两边不同是应该的）、`chain`（只有副本有）。

### 15 行不一致，逐条

| 行 | 条目 | 原因 | 证明 |
| --- | --- | --- | --- |
| 75 80 84 87 89 90 | 再计前期，含 C74 的 6 行（C74 与 C158 / C64 / C65 / C109 / C68 / C147 各一行；仓库 ÷ 副本 1.38–2.43） | **C74**：游戏是加成 +4 且 ×1.5（同一个条件），副本 r4f 是 ×2、不加（W5_NOTES §3，交接包列出的已知差异） | 副本加 `CAND_OVR="C74.additiveBonus100=400;C74.scoreMultiplier100=150"` 重跑再计前期 21 行：与仓库版 **21 行逐值相同**（`scratch_echo_r4f_c74game.jsonl`，`cmp_diag_c74.txt`） |
| 0–4 | 对子前期，含 C11 的 5 行（C11 与 C86 / C28 / C84 / C143 / C106；0.956–1.066） | **机器人**：副本的规划器在持有 C11 时还提供旧 C11（p1.1.4“两颗 2 两颗 3”）的锁骰候选（副本 `Fast.cs` 第 1450 行，r4f 下也在）；W5 把它删了（W5_NOTES §2“删掉旧 C11 的候选”）。计分相同，打法不同。交接包的已知差异里没有列这一条 | 把副本复制一份、只删这一行（`scratch_src_noC11/`，编译到 `scratch_bin_noC11/`），同样 r4f 重跑对子前期与葫芦中期 25 行：与仓库版 **25 行逐值相同**（`scratchNoC11_pairfh_r4f.jsonl`，`cmp_diag_noC11.txt`） |
| 17 20 22 24 | 葫芦中期，含 C11 的 4 行（0.966–1.017） | 同上 | 同上 |

除这两个原因以外没有不一致。交接包列的另外几项已知差异在这份规格上的情况：

- C29 叠加的写法（所需长度照 `HandEvaluator.RequiredStraightLength`）：顺子前期 4 行含 C29、顺子中期 10 行有一到两个 C29 来源（两个来源的 4 行要靠叠加：所需长度 3），全部逐值相同。
- C147 的次数上限（min(3, 留池 × 1)）：再计前期 C147 与 C158 / C64 / C65 / C109 / C68 的 5 行逐值相同（第 6 行同时有 C74，见上）。这几行是否真的碰到过 3 次的上限，输出里看不出来。
- C34 / C35 的触发：两张卡不在 `full_c` 的任何池里，这份规格也没有它们，**没有对照**。

### 可重复

同一命令（`small_cmp.spec.json`、100 手、种子 99、4 线程）跑两次：`repo_small_a.jsonl` 与 `repo_small_b.jsonl` 都是 62,095 字节，SHA-256 都是
`ee800a09619626098cca945e612b8d3e199a76f44c8a8c5336fd1a67040ff51c`，逐字节比较相同。两次的耗时不同（592 秒与 1,367 秒，机器负载不同），文件里不含耗时与线程数。

## 5 比较命令（B09、B11）的定义与依据

`combos_report.py compare <现行> <新>`：两份按行的身份（条目、阶段、角色、选中的卡，卡按 id 排序）配对，比值 = 新 `stageTotal` ÷ 现行 `stageTotal`。
比的是一关得分而不是对目标的比，因为 p1.1.4 与 p1.1.5 各档的目标不同；副本的统计（`specs/regress.py`）比的是对同一个目标的比，两个文件目标相同时与这里等价。
行号也核对（不同就警告），手数 / 种子不同、规格文件不同、有没配上的行、新文件不是 D1、配对数不是 1,733 都会警告。

- **B09**（方案 §11）：比值 < 0.9 的配对数（“低于现行 0.9 倍”，严格小于，与 `regress.py` 相同），限 90；去掉 `straight/E`（顺子前期）、`red/L`（红组后期）、`same/E` 与 `fullhouse/E`
  （同点与葫芦前期）之后的配对数，限 20。归类照 §3.6 表的“来源”：红组后期 = `red/L`；顺子前期 = `straight/E`；少交 / 留池前期 = `few/E` + `pool/E`；同点 / 葫芦前期 = `same/E` + `fullhouse/E`；
  其余都是“其他”。B09 的第二个数只去掉 §11 点名的三类，所以少交 / 留池前期与“其他”都算在里面。`fullhouse8`、`same5` 只有后期，不在“前期”里。
- **B11**（方案 §11）：`same/L`（8 颗骰全是 6、后期固定卡 C129 C101 C53 C58 C21 C22、池 C31 C87 C32 C85 C84 C30 C93 取 4）里最好一行的新 `stageTotal` ÷ 现行最好一行的，限 ≥ 0.95。
  取“最好一行”是因为 §11 写的是“同点后期**上限**”，§3.6 的表比的也是最好搭配（同点后期 19.3 → 19.1）。同时列出每对比值的最低、几何平均、最高与低于 0.95 的对数，供复核者按另一种读法判断。

在 `full_base.jsonl`（副本，p1.1.4 规则，`full.spec.json`）对 `full_r4e.jsonl`（副本，r4e，`full_c.spec.json`）上的实际输出（`compare_base_r4e.md`）：

| 类别 | 低于 0.9 / 配对 | 最低 | 第二个数里去掉 |
| --- | --- | --- | --- |
| 红组后期 | 35 / 70 | 0.786 | 是 |
| 顺子前期 | 11 / 28 | 0.338 | 是 |
| 少交 / 留池前期 | 19 / 83 | 0.757 | 否 |
| 同点 / 葫芦前期 | 15 / 49 | 0.690 | 是 |
| 其他（对子前期 2、散点前期 3、红组前期 1） | 6 / 1,503 | 0.593 | 否 |

合计 86 组，与 §3.6 的“低于现行 0.9 倍的有 86 组”相同，各类组数与 §3.6 的表逐项相同（35、11、19、15、6）。去掉三类后 25 组 = 少交 / 留池前期 19 + 其他 6。
§11 B09 括号里的“试算为 14 组”是空城计改成最终写法（+4 且 ×1.5）之后的数（§3.6：少交 / 留池前期 19 → 8，加其他 6）；`full_r4e.jsonl` 里空城计还是 ×2，所以这里是 25。
B11：两边最好的都是 C31 + C87 + C32 + C93，617,287,584 → 612,582,117，比值 0.992；35 对的比值 0.959–0.994（几何平均 0.974），没有低于 0.95 的。

`compare` 对这两份会警告“规格文件不同”：`full_base.jsonl` 是用 `full.spec.json` 跑的（副本当时的临时目录，现已不在），两份结果的 1,733 行在输出里有的构筑字段
（`cards`、`nDice`、`capacity`、`submissions`、`rolls`、`hands`、`seed`）上逐行相同，`growth` 只在 C11、C83、C81 的成长值上不同（11 个条目的 262 行，例如对子中期 C11 800 → 1500）；骰面不在输出里，没法从结果比对。这三张卡在 p1.1.4 不是成长卡（`gKind` 为 0），成长值不计分，
所以这一处不同在 p1.1.4 下不影响得分。这是推断（读快速计分的写法），没有拿 `full_c` 在 p1.1.4 下重跑来证实。

## 6 已知差异（仓库版相对副本）

1. C74：游戏 +4 且 ×1.5，副本 r4f ×2（§4，证明见上）。
2. 机器人：没有旧 C11 的锁骰候选（W5 的改动；§4，证明见上）。这一条不在交接包的已知清单里，所以单独列出。
3. 目标：仓库按 `--difficulty` 的档位读（`targets`、`reachesStageTarget`、C156 的缺省目标），副本读 p1.1.4 的关卡目标。
4. 输出：行没有 `chain`；meta 没有 `cand` / `candOvr`，多 `difficulty`。
5. 规格：`buildFields` 与“配置没有的牌型名”从警告 / 透传改为报错（§3）。

## 7 没做或拿不准的

- **没有跑整份 `full_c`**（交接包规定由协调者在冻结配置定下来后跑），所以 p1.1.5 上的 B09、B11 还没有数；本包只证明了工具在小规格上与副本一致（除已知差异）、比较命令在副本的两份整份结果上给出与方案相同的数。
- 速度：机器很忙、Idle 优先级时每行 100 手约 4–130 秒（`repo_small_a.log` 与 `repo_small_b.log`，同一规格两次 592 秒与 1,367 秒；红组、再计条目最慢）；
  按此推算整份 `full_c`（1,733 行、每行 500 手）要十几个小时以上，推算未实跑，与机器负载关系很大。
- 可重复只比了同一命令（同线程数）的两次；不同线程数下逐字相同是副本文件头的设计说明，本包没有另跑来证实。
- C34 / C35 的触发差异没有在对照里出现过（§4）。C147 的上限有没有在对照行里被碰到，输出看不出来。
- B11 取“最好一行 ÷ 最好一行”是我对“上限”的读法；`compare` 同时给出逐对的比值，复核者可以换读法。B09 的分类按 (条目, 阶段) 写死在脚本里，规格换了条目名就要改脚本。
- 对照规格只有 91 行、每行 100 手，覆盖了交接包点名的六类流派，但没有覆盖蓝、奇偶、散点、少交、留池、时机、经济、常见卡这些条目（它们在 `full_c` 里，用的是同一套代码路径）。
