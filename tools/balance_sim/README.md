# 平衡模拟器（balance_sim）

为平衡性方案提供数据的离线工具（v0.8 起用，现已升级到规则 p1.2.0）。它直接编译游戏的规则核心
（`DicePrototype/Assets/Game/Core/Rules` 与 `Core/Session`），不修改游戏工程里的任何文件，也不被游戏加载。

p1.2.0（23 张联动卡、新阶梯、六套骰组的商店偏向、更快的搜索）的改动写在下面“p1.2.0 的改动与测量”一节。
p1.1.7（八面骰、特性、七套骰组、红组与特性统计）的改动写在下面“p1.1.7 的改动与测量”一节。
p1.1.6（卡牌星级、钻石卡、自动合成、首领奖励“钻石升级”）的改动写在下面“p1.1.6 的改动与测量”一节，起始骰组（`--start-set`）在“p1.1.6 起始骰组（W5B）”一节，
p1.1.5 的在“p1.1.5 的改动与测量”一节，p1.1.1 的在“p1.1.1 的改动与测量”一节；更早版本的小节保留原文。凡有不一致，以版本最新的一节为准。无尽模式（`run --endless`、`run --dump-won`、`endless`、`b11check`）在“p1.1.6 无尽模式（W5C）”一节。

## 它做什么

| 模式 | 用途 |
| --- | --- |
| `verify` | 把模拟器内部的快速计分模型与游戏真实的 `ScoreCalculator.Evaluate` 逐次对拍，并打印每张控制器、每个首领减益、每种计分效果的覆盖次数 |
| `cards` | 每张控制器在两个参照构筑里的等效倍率（有它 ÷ 没它的期望整关得分）与触发率；成长卡各列两行（成长 0 与标明的中期成长值）；改骰面的卡另列“正常打 6 关 / 12 关之后”两行 |
| `scen` | 手工搭好的场景：骰面养成的终态、乘区四件套、裸装过关概率，以及 v1.0 各新流派的成型状态 |
| `run` | 机器人通过真实的 `GameSession` 用合法命令打完整局，输出逐关到达率、通过率、金币收支、购买统计、死亡分布，以及 v1.0 的关卡类型、首领减益、战利品、高压挑战统计。p1.1.5：`--difficulty D1..D5` 选难度（缺省 D1） |
| `diamond` | p1.1.6：读 `run --dump-states` 写出的通关局状态，对每张持有的卡给出“升成钻石”与“换成三张一星”的实力（见 p1.1.6 一节） |
| `endless` | p1.1.6 W5C：读 `run --dump-won` 存下的通关局，各自进入无尽打到止步；配置只许 `endless` 一节不同（见“p1.1.6 无尽模式（W5C）”） |
| `b11check` | p1.1.6 W5C：一个存下的通关局，把 B11 的四个实力（通关、止步 × 原样、去掉附魔）用规则核心逐手重算一遍，与快速估计对照 |
| `trace` | 把机器人指定种子的一局命令录成 JSON。`--steps` 指定前缀长度，`--full` 录到胜利或失败，供打包后的游戏回放并截图。p1.1.5：同样接受 `--difficulty` |
| `seeds` | p1.1.7：从一个起始种子往上找，给出满足条件的最小种子（见“发行回放记录”） |

## 运行

需要 .NET SDK 10。`BalanceSim.csproj` 显式编译真实 Core/Rules 与 Core/Session（仅用 ConfigValidationRelaxed 替代钉死发布数值的校验）；关闭共享编译服务，避免其他 worktree 的编译服务权限干扰。从仓库根目录执行（`--threads` 限制并行度，默认最多 8）：

```powershell
# 若要求所有缓存也留在本 worktree，先设置：
$env:DOTNET_CLI_HOME = "$PWD/tools/balance_sim/.dotnet"
$env:NUGET_PACKAGES = "$PWD/tools/balance_sim/.nuget/packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = "false"
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = "false"
New-Item -ItemType Directory -Force artifacts/cache/v115/w5 | Out-Null
# 输出目录用自己的（-o），不会与正在运行的另一个模拟器争用同一个 dll
dotnet build tools/balance_sim/BalanceSim.csproj -c Release -o artifacts/cache/v115/w5/bin
$sim = "artifacts/cache/v115/w5/bin/BalanceSim.dll"
dotnet $sim verify --n 300000 --out artifacts/cache/v115/w5/verify_p115.json --log artifacts/cache/v115/w5/verify_p115.log
# cards / scen 是独立分析命令（p1.1.5 下能运行，W5 只各跑过一次小样本确认不报错，没有留证据）；目标按 --difficulty 读。
dotnet $sim cards --hands 3000 --threads 4 --out cards_p115.json --log cards_p115.log
dotnet $sim scen --hands 2000 --threads 4 --difficulty D3 --out scen_p115.json --log scen_p115.log
# 日常 smoke：每档 20 局；300 局由 W6 另行排期。--difficulty 缺省 D1。
dotnet $sim run --first 5000 --seeds 20 --threads 4 --difficulty D3 --out artifacts/cache/v115/w5/run_p115_D3_smoke.json --log artifacts/cache/v115/w5/run_p115_D3_smoke.log
# 送卡开局（W6）：每局开局就持有 C159 与 C29
dotnet $sim run --first 5000 --seeds 4 --threads 4 --difficulty D3 --grant C159,C29 --out run_grant.json --log run_grant.log
dotnet $sim trace --seed 5000 --full --difficulty D2 --out artifacts/cache/v115/w5/trace_p115_D2_5000.json --log artifacts/cache/v115/w5/trace_p115_D2_5000.log
```

- 所有模式都接受 `--config <路径>`（模拟候选数值）、`--difficulty D1..D5`（p1.1.5，缺省 D1，未知档位报错退出）和 `--log <文件>`（把屏幕输出同时写成 UTF-8 文件）。
  `run` 与 `trace` 另接受 `--start-set <骰组>`（p1.1.6 W5B，缺省 `std`；编号按配置的 `startingSets` 校验，不认识的报错退出；其他模式给了它也报错退出），见“p1.1.6 起始骰组（W5B）”。
  不要用 PowerShell 的 `>` 重定向来存日志（中文会变成乱码），也不要接 `Select-Object -First N`（进程会在写出 JSON 之前被杀掉）。
- 一次 300 局的 `run` 在 8 线程下约 20–40 分钟；结果与线程数无关（每个种子自成一局）。
  p1.1.1 实测：20 局、4 线程用了约 3.5 分钟，平均每局 31.3 秒（最慢的一局 119 秒，时间几乎都花在商店估值上）；按此推算 300 局在 4 线程下约 40 分钟（推算，未实跑）。
- 结果里的 `NaN`（例如空集合的中位数）在 JSON 里写成 `null`。

### 实测用的两个开关（p1.0.0 实测报告加的；本轮 W07 不运行）

```powershell
# 减益对照实验：每个首领关开打前，拿这一局此刻的构筑，把本周期池子里的每个减益都套一遍，记下“实力掉了百分之几”
dotnet $sim run --first 5000 --seeds 300 --threads 10 --lab --out evidence/v11/balance/run_lab_5000.json --log evidence/v11/balance/run_lab_5000.log
# 会准备的玩家：进首领关之前，按即将遇到的减益重排控制器顺序（只影响“最左失效”这一类）
dotnet $sim run --first 5000 --seeds 300 --threads 10 --prepared --out evidence/v11/balance/run_prepared_5000.json --log evidence/v11/balance/run_prepared_5000.log
```

- `--lab` 不改变机器人的任何决定（同一批种子的通关结果与不带它时相同），只在 JSON 里多出 `bossLab`，日志里多一张“modifier lab”表。
  这是**同一批构筑对全部减益**的比较，没有“强构筑才走得到后面、才遇到重减益”的选择偏差。
- `--prepared` 会改变对局（调序是真实命令），所以与普通机器人按种子成对比较，见 `v10_report_tables.py paired`。
- p1.1.1 另有一个只用于测试的开关 `--grant I13,C154`：每局开局就持有列出的道具 / 卡牌（按会话自己的办法造实例）。它用来走到机器人平时很少碰到的机制（钥匙串解锁），**不用于任何平衡测量**。
- `--lab`、`--prepared`、`trace --full`、`cards`、`scen`、`probe` 在 p1.1.1 下各小样本运行过一次（均无报错、无被拒命令、规划自检 0 不一致），没有留证据文件。`v10_report_tables.py` 没有在 p1.1.1 的输出上运行过。
- 实测报告的表由 `v10_report_tables.py` 的 `pool / tension / gold / bosspool / pressure / lab / paired / cardwin / diversity` 模式生成，
  除 `lab`、`paired` 外都可以一次给多份 `run` 的 JSON，按局合并。
- 历史回放使用 `--steps N` 截取前 N 条命令。p1.1.0 发布验证用 `trace --full --seed 5000 --out <整局记录.json>`。模拟器逐步重放命令，记录重排顺序、终局关号与阶段，以及首次进入各类界面和领取战利品的截图顺序，供 Windows 玩家包逐项核对。
  Windows 包生成后，在仓库根目录运行 `python tools/replay_v11.py --trace <整局记录.json> --out evidence/v11/replays/final`。运行器在新目录解压已核验的包，依次回放六套风格，保存截图、玩家日志和发布索引。

### 关卡目标候选与校准（p1.1.5：一次一档）

p1.1.5 的目标只在配置的 `difficulties[i].normalTargets`（D1…D5，各 24 个）里；关卡本身不再存目标，高压目标 = 普通目标 × 1.5（规则算出）。
两个脚本一次只处理一档：读这一档的目标，写出一份**只有这一档目标变了**的候选配置，其余（另外四档、卡牌、商店……）原样复制。

```powershell
# 24 个数 = 这一档第 1..24 关的普通目标
python tools/balance_sim/make_targets.py --difficulty D3 --name v115_d3_t1 --targets 150,300,480,...
# 只给第 7..24 关的 18 个数；--keep-anchors 在前几关被改动时报错
python tools/balance_sim/make_targets.py --difficulty D3 --name v115_d3_t1 --from 7 --keep-anchors 150,300,480 --targets 14000,...
# 在上一份候选上再改另一档（--source 缺省是游戏的 P0Config.json）
python tools/balance_sim/make_targets.py --difficulty D4 --name v115_d34_t1 --source tools/balance_sim/candidates/v115_d3_t1.json --from 7 --targets ...
dotnet $sim run --config tools/balance_sim/candidates/v115_d3_t1.json --difficulty D3 --first 5000 --seeds 300 --threads 4 --out run_v115_d3_t1.json --log run_v115_d3_t1.log
python tools/balance_sim/calibrate.py summary run_p115_d3_300.json run_v115_d3_t1.json
python tools/balance_sim/calibrate.py predict --fit run_p115_d3_300.json --base run_p115_d3_300.json --difficulty D3 --from 7 --targets 14000,...
python tools/balance_sim/calibrate.py solve   --fit run_p115_d3_300.json --base run_p115_d3_300.json --difficulty D3 --from 7 --win 0.30 --boss-gap 0.03 --round --write v115_d3_t2
```

- `make_targets.py --difficulty Dk`（必填）：源配置必须是 p1.1.5（关卡里还有 `normalTarget` 的旧文件直接拒绝）。写出前对**整份结果**按游戏的
  `ConfigValidation.ValidateDifficulties` 复查（模拟器的宽松校验 `ConfigValidationRelaxed.cs` 也按同样的规则查，候选目标与发布值不同照样接受）：
  每档 24 个正的偶数十进制串；每关是上一关的 1.10–2.80 倍；同一关的目标随档位不降（D1 ≤ D2 ≤ … ≤ D5）；首领关目标在每个 TargetPercent 减益下仍是偶数
  （`目标 × amount % 200 == 0`；现行 160% 与 250% 合起来要求首领目标是 20 的倍数）。一档改到越过相邻档时会报错，相邻档要在同一份候选里一起改（用 `--source` 串起来）。
- `calibrate.py`：`summary` 给每份 `run` 标出难度（`difficulty`，p1.1.5 之前的 `run` 显示 `-`）与 `--grant`；`predict` / `solve` 只针对 `--base` 那份 `run` 的档位工作
  （`--difficulty` 给了就必须与它一致，否则报错），固定的前几关取自它的 `summary.targets`；`--fit` 可以混用各档的 `run`（拟合的是“实力 ÷ 目标 → 通过率”，与档位无关），输出会列出用到的档位。
  `solve` 求出的目标是偶数，首领关再取到 TargetPercent 要求的倍数（按 `--source` 里的减益算，现行为 20）。`--write <名字>` 把显示的 24 个目标写进 `--source` 的副本、只换这一档
  （走 `make_targets.build`，同样的检查），写到 `tools/balance_sim/candidates/<名字>.json`。
  W5 在每档 20 局的 p1.1.5 冒烟输出上跑通了 `summary`、`summary --md`、`predict`、`solve`（`artifacts/cache/v115/w5/calibrate_summary_smoke.txt`），在更小的样本上跑通了 `predict --write`
  与 `make_targets.py --source` 串联，并确认越档、奇数、步长越界都会报错、模拟器能读入写出的候选并拒绝违规的配置；拟合没有统计意义，只说明脚本能跑。
- `calibrate.py summary` 汇总若干次 `run`：通关率、每四关一段的死亡占比、逐关与分关卡类型的通过率、高压接受率、最后一关（终局减益生效前）的实力 ÷ 目标。
- `calibrate.py predict / solve` 是挑候选时用的纸面估算，**只用于选候选，不是证据**，每个候选都要真跑：
  用已有模拟拟合“实力 ÷ 目标 → 通过率”（全部 24 关），再把每个种子按新目标重走一遍。高压关按机器人自己的规则重新决定接不接
  （保守实力 ≥ 1.3 × 1.5 × 目标）；首领关沿用该种子记录下来的“带减益 ÷ 不带减益”比例。它不知道目标变了以后机器人会怎样改变购物。
  `solve` 按目标反推：给定通关率，让六个四关段的死亡数相等、首领关比同段其他关难 `--boss-gap`、任何一关不低于 `--min-clear`。
- `make_candidate.py`、`fill_plan.py` 与 `report_tables.py` 是 v0.8 方案用的旧脚本，输入是 `baseline/` 里冻结的旧配置。

## p1.2.0 的改动与测量

规则来源：`docs/specs/v12/RULES_DELTA.md`。配置和前面一样，缺省读游戏的 `P0Config.json`。

### 快速计分（`Build.Score`）

- 23 张卡的新算法都写进去了：C69、C146 的红组倍率整手只乘一次；C142 按“比需要的长度多几个点”加重复；C108、C70、C50、C76、C06、C27 从整手加分改成加在某一颗骰子上；C49、C91、C19、C105、C148、C153、C137 带固定重复；C102 让最后一次提交同时算第一次；C104 触发时 C18 也触发；C63 改读桌上的骰子数。
- C137 的点数候选是手里骰面上出现最多的点数。
- 起始骰组多给的提交栏经 `Build.SetCapacityDelta` 读配置，整局、`combos` 的固定栏位都算上。

### 机器人

- 排顺序时会考虑新的首颗、末颗、中间加分和重复；C105 多试一种顺序，让最大的红骰和最大的蓝骰在交界处相邻。
- C46 的位置：把它放在右边那张成长卡的左侧，商店结束前和进关前各排一次。
- 估成长时算上 C46 的加倍、C161 数到的其他成长、C57 的新增量（`extraRed`）、C102 带来的“第一次提交”。

### 记住算过的提交（`Planner.Value`）

同一副骰面会在不同的试投和不同的手里反复出现，点数、颜色等都一样的骰子可以互换。估实力时把算过的提交记下来，不再重算。

- 键是按点数排好的骰子类别、剩余和已用投掷、弃置池读数、本手的情况（第几次提交、用过的牌型、星点），只放这副构筑真正会读的项。
- 真正打出的那一手不走这条路，仍按原来的方法找顺序。
- `--memo off` 不记；`--memo exact` 保持骰子原来的顺序，结果必须和不记时完全一样；`--memo check` 每次命中都重算一遍，不同就报错。
- 缺省的写法会先按点数排骰子，顺序类构筑的估值和旧机器人有很小的差别，所以 V1.2 的基线都用同一份程序重跑，不和旧数字混用。

### `verify`

覆盖表新增以 `v120` 开头的行，每条新规则至少要出现一次，否则按覆盖不足报错。

## p1.1.7 的改动与测量

规则依据 `docs/specs/v117/RULES_DELTA.md`。规则核心照旧直接编译，骰子种类的读法（`Core/Rules/DieKinds.cs`）两边用同一份。

### 骰组与命令

`--start-set` 现在认 `std / red / elite / ladder / pairs / gold / oct`（`blue`、`crowd` 已从规则里拿掉）。下文 W5B 一节里 `blue`、`crowd` 和旧 `elite`、`ladder` 的数字只属于 p1.1.6。

```powershell
$sim = "artifacts/cache/v117/r1/bin_sim/BalanceSim.dll"
dotnet $sim verify --n 400000 --out artifacts/cache/v117/r1/verify.json --log artifacts/cache/v117/r1/verify.log
dotnet $sim run --first 5000 --seeds 300 --threads 8 --difficulty D1 --start-set oct --out artifacts/cache/v117/r1/run_oct.json --log artifacts/cache/v117/r1/run_oct.log
```

### 快速计分

- 一颗骰子有几个面就存几个面（`FDie.pip.Length` 是 6 或 8），`FDie.maxPip` 是它的最高点。面序号换面编号只走 `FDie.FaceId` / `FaceAt`。
- “乾坤颠倒”每颗按自己的种类翻：六面骰 7−x，八面骰 9−x。
- 特性是全场第一个来源（`Build.Sources`、`Build.From`），不占栏位，也不会被首领减益关掉；空栏位、同名卡、普通卡张数都看不见它。
- C137 的客串点数在规划里从 1 抽到持有骰子的最高点（`Build.StarRange`）。

### `verify` 新增的覆盖

八面骰与特性从自己的随机流里抽（种子 9118）。五例里两例可能带八面骰，`oct` 的样例总带；牌型目标点数上移 0–2，让顺子、同点能到 7 和 8。特性一半取所属骰组的，四分之一取六种之一，四分之一没有；C81、C83 带 0–200 的成长。所有 `v117 …` 覆盖行都必须至少出现一次，否则算缺口、退出码 1。

### 机器人

- 加点封顶、八面骰报价、改面卡的投影都按每颗骰子的种类算；铁匠铺里卖的八面骰照实际面估值。
- 会成长的特性（C81、C83）像持有的同名卡一样预估成长。
- 机器人仍不用道具 I03、I04、I05（以前也不用），所以“改到 7、8 点”“偏向最大点”没有整局数据。

### `run` 的新输出（RULES_DELTA 8-b、8-c）

顶层 `v117`，分通关局、失败局两份：

| 字段 | 意思 |
| --- | --- |
| `redLedRuns` / `redLedPct` | 以红组为主的局：红组参与的提交超过一半 |
| `redHandsPct` / `redHandShareMedianPct` | 红组参与的提交占比（合计、每局中位） |
| `redScoreShareMedianPct` | 得分里由红组倍率带来的份额：每手 得分 ×（1 − 1 ÷ 红组倍率），再按局求和。只作参考 |
| `goldFaces*` / `permanentDice*` / `eightSidedDice*` | 终局永久骰上的黄金面、永久骰颗数、其中的八面骰 |
| `traitGrowth*` / `traitGrowthByStageMedian` | 终局的特性成长值；每关进入时的中位数 |

“红组参与”的读法：这一手的红组倍率大于 ×1，或触发了只给红组骰子计分的 C24、C69。规则写的“红组基础分”在内核里没有同名的项，这是待确认的读法（`docs/specs/v117/R1_NOTES.md`）。

每局日志新增 `trait`、`finalTraitGrowth`、`finalGoldFaces`、`finalPermanentDice`、`finalEightSidedDice`；每关新增 `traitGrowth`、`eightSidedDice`、`hands`、`redHands`、`handScore`、`redScore`。`startDice` 里黄金面多一个 `g`。

### 发行回放记录（`seeds`、`trace --w9`）

打包后的游戏要回放九局。`tools/v117_record_traces.py record` 编译模拟器、选种子、录两遍、核对并写入 `evidence/v117/balance/`，平时只用它。单独查种子：

```powershell
dotnet $sim seeds --difficulty D1 --start-set oct --need won,d8-bought,d8-face-upgraded,d8-rolled-7,d8-rolled-8,d8-scored-7,d8-scored-8 --first 5000 --count 64 --threads 8 --out artifacts/cache/v117/seeds_oct.json
```

- 路线和 `trace` 一样写：默认打完主线，`--through-three` 打到第 4 关预览，`--endless` 通关后打到止步。
- 结果是满足条件的最小种子，与线程数无关。退出码 0 = 找到，5 = `--count` 个种子里没有。写错条件名会列出认识的名字并退出 2。
- 条件名：`won` 通关；`merge-full`、`diamond-upgrade` 是记录里 `purchase` 的两种结果；`d8-…`、`face-upgraded` 是步骤上的 `marks`；`plain-opening` 是前三关只有普通命令，第 1、3 关由玩家结束。
- `trace --w9 --full` 的文件头写开局的骰子种类、特性、栏位和占用数，步骤上写 `marks`。判断用的代码是 `Runtime/Verification/ReplayState117.cs`，游戏里的回放编译的是同一份。

### 新旧规则逐步对照（`compare116/`）

证明标准骰组的对局与 p1.1.6 逐步相同（RULES_DELTA 9，R-1）。分两个程序：

1. `record/` 编译一份旧提交的内核和旧模拟器，让旧机器人打完整局，把每条命令和之后的状态哈希写成一行一局。
2. `replay/` 编译本检出的内核，重放同一串命令，逐步比哈希。哈希由 `P116Recordings.StateHash` 算：只去掉版本号、存档结构号和空特性。

```powershell
$c = "$PWD/artifacts/cache/v117/r1"   # 旧提交的文件先用 git archive cba211f97 导出到 $c/old/tree
dotnet build tools/balance_sim/compare116/record/Record.csproj -c Release -o $c/bin_record "-p:OldRoot=$c/old/tree" "-p:BaseIntermediateOutputPath=$c/obj_record/"
dotnet build tools/balance_sim/compare116/replay/Replay.csproj -c Release -o $c/bin_replay "-p:BaseIntermediateOutputPath=$c/obj_replay/"
# 参数：旧配置 输出 首个种子 每档局数 无尽局数 线程
dotnet $c/bin_record/Record.dll $c/old/tree/DicePrototype/Assets/Game/Data/P0Config.json $c/r1_games.jsonl 710000 45 30 8
# 参数：新配置 对局文件 线程；退出码 0 = 全部相同，1 = 有差异，2 = 没有对局
dotnet $c/bin_replay/Replay.dll DicePrototype/Assets/Game/Data/P0Config.json $c/r1_games.jsonl 8
```

## p1.1.6 无尽模式（W5C）

工作包 W5C（`docs/specs/v116/briefs/W5C_SIM_ENDLESS.md`）。规则依据：`docs/specs/v116/RULES_DELTA.md` §10、§11、`docs/specs/v116/M3_NOTES.md`（§6 是写给本包的清单）与会话代码
（`Core/Rules/StageTable.cs`、`Core/Session/GameSession.Endless.cs`、`ControllerRules` 的多附魔）。做法、查过的读取点、机器人的无尽打法与已知局限在 `docs/specs/v116/W5C_NOTES.md`。
进入无尽、组计划、目标、贿赂、止步、多附魔都由会话决定（模拟器编译的就是它），这里只补模拟器**自己算**、**自己假设只有 24 关**或**自己决定**的地方。

```powershell
New-Item -ItemType Directory -Force artifacts/cache/v116/w5c | Out-Null
dotnet build tools/balance_sim/BalanceSim.csproj -c Release -o artifacts/cache/v116/w5c/bin
$sim = "artifacts/cache/v116/w5c/bin/BalanceSim.dll"
# 通关局进入无尽打到止步（组数上限缺省 30，打满上限按错误报告）；--dump-won 另把每个通关局在 RunWon、进入无尽之前存成 won_<种子>.json
dotnet $sim run --endless --endless-max-groups 30 --dump-won artifacts/cache/v116/w5c/won_D3 --first 5000 --seeds 16 --threads 4 --difficulty D3 --out run_endless_D3.json --log run_endless_D3.log
# 只存通关局、不进无尽（之后用 endless 命令换无尽参数反复接着打）
dotnet $sim run --dump-won artifacts/cache/v116/w5c/won_D3 --first 5000 --seeds 300 --threads 4 --difficulty D3 --out run_D3.json --log run_D3.log
# 从存下的通关局接着打无尽；--config 只许 endless 一节与存状态时不同，否则整批拒绝（退出码 2）
dotnet $sim endless --states artifacts/cache/v116/w5c/won_D3 --config <只改了 endless 的候选配置> --threads 4 --out endless_D3.json --log endless_D3.log
# B11 的手算核对：一个通关局的四个实力用规则核心逐手重算
dotnet $sim b11check --states artifacts/cache/v116/w5c/won_D3 --seed 5003
```

- **参数**：`run --endless`：通关后先问 `GameSession.EnterEndlessError()`，可以进入就发 `EnterEndless`，之后照常打，到 `EndlessEnded` 结束。`--endless-max-groups <n>`（缺省 30，1–999，只能与 `--endless` 一起给，或给 `endless` 命令）：
  打完第 n 组的对局在第 n + 1 组第 1 关的关卡预览处停下，记为错误（每局记录的 `endless.endlessCapped`、汇总的 `capped`，计入顶层 `errors`，退出码 1），不是悄悄截断。不带 `--endless` 时行为与改动前相同（W5C-2）。
  `--endless` 只给 `run`（`trace` 等给了就报错退出）。
- **`run --dump-won <目录>`**（带不带 `--endless` 都可以）：每个通关局在 `RunWon`、发 `EnterEndless` 之前写一个 `won_<种子>.json`（`WonState`）：去掉命令回执、上一条命令的效果与随机记录的完整 `RunState`（没有规则读它们；命令编号由 `seq` 接着数），
  机器人在 `RunState` 之外、影响以后决定的内存（命令计数、两个规划器的随机流、钻石来历、最后记下的一手、本次的开关与人格脚本是否仍生效；见 W5C_NOTES §5），主线的整局记录（商店估计读的“习惯”来自它的各关记录），
  配置文件的 SHA-256 与**去掉 `endless` 一节后的散列**（把 JSON 解析后删掉顶层 `endless`，各对象的成员按序号排序、去掉空白、数字照原文写，再取 SHA-256；所以只改了 `endless` 的副本不管怎么写出来散列都相同，改了别处就不同）。
  已有的 `--dump-states`（进入第 24 关时的状态，`diamond` 命令读）不变。
- **`endless --states <目录> --out <文件> [--config] [--endless-max-groups] [--threads] [--limit N]`**：读目录里全部 `won_*.json`，各自从存下的状态发 `EnterEndless` 接着打，输出与 `run --endless` 的无尽部分同格式（顶层 `endless` 汇总、`logs[].endless`）。
  配置去掉 `endless` 后的散列与任何一个文件不同就整批拒绝（退出码 2）；一个目录只能是一个难度、一个骰组、同一组机器人开关（`--weak`、`--prepared`、`--lab`、`--persona`、`--no-diamond-pick`、`--grant`），这些都从文件里取，命令行给了就拒绝。
  同一配置下每局的无尽结果与 `run --endless` 逐局相同（W5C-4）。输出顶层的 `errors` 与 `run` 的同义（无尽部分的异常加打满上限的局数），另有 `sameConfigBytes`（与存状态时字节相同的文件数）。
  32 局以内的小批量（`run` 与 `endless` 都是）在每一组开始时打印一行（种子、组、已用秒数），长的无尽局能与卡住的局分开。
- **`b11check --states <目录> --seed <种子>`**：见下面 B11。
- **关卡读取**：`Runner.cs`、`Fast.cs` 不再按下标读 `cfg.stages`，也不再自己用 `stageIndex / 3` 算周期：关卡、类型、目标、高压目标、周期都走 `StageTable`（`At`、`NormalTarget`、`RiskTarget`、`CycleOf`、`EndlessModifierPool`），
  快速计分器的“这一关是不是首领关、目标多少”在无尽里读无尽关本身（主线上仍停在第 24 关，与改动前相同）。`Program.cs`、`Combos.cs` 里剩下的读法只在分析命令与主线汇总里（24 关）。逐处清单在 W5C_NOTES §3。
- **机器人的无尽打法**：沿用主线。会话决定贿赂首领（一轮最后一组既不上架也不能买）、附魔台与点化的对象（还缺被允许种类的卡）、首领奖励的种类（L7 的无尽权重与每 3 个首领的保底），机器人照常从货架与奖励里看到什么估什么。
  无尽没有“最后一关”：估值里数“还剩几关、几家店、几个首领”的地方（经济卡、成长预估的视野、玻璃骰、扩充货架 O05、扩充栏位 O08、利息上限 O10）在无尽里把下一关之后第 6 关（`EndlessStagesAhead`，两组，与成长预估的视野 6 关相同）当作最后一关，与主线对第 24 关的处理相同。
  附魔台（O11）、点化（C114）的估值沿用现有启发式（不按实力估值），理由见 W5C_NOTES §4。
- **每关自检**：每个无尽关的预览处，会话给的本关目标（首领的目标百分比减益已乘上）与周期面板上本组三关的普通、高压、高压挑战目标，和 `StageTable.EndlessTargets` 以及模拟器自己按规则细则 10.2-b–d 写的算法（`Runner.IndependentEndlessTargets`，不经 `StageTable`）三方对照，
  不同就计入 `targetMismatch`；金币、得分为负，目标或实力估计不是有限正数，计入 `badNumbers`。两者与原有的计划自检、被拒命令、预告不一致、每手投掷自检一样应为 0，非 0 时退出码 1。
- **输出**：每个通关局的 `logs[].endless`（`EndlessLog`）：`entered` / `refusal`、`endlessStagesCleared`（`RunState.EndlessStagesCleared()`）、`endlessGroupsCleared`（其中的整组数）、`endlessStoppedAt`（“止步第 N 关”的 N，打满上限时 0）、`stopReason`（会话的 `failureReason`，或 `capped`）、
  `endlessCapped`、`error`、`entryLoot` 与 `groupPlan`（每组的“减益:奖励”）、`powerOverTarget`（每个无尽关的实力 ÷ 目标）、`goldAtStop`、`enchantsAtStop` / `enchantsAtWin`（止步与通关时每张卡的附魔数）、`diamondPicks`（无尽里的钻石升级，`GOLD` 是折现）、`mergedCards`、`entryShop`（进入时那家店）、`run`（无尽部分的 `RunLog`：
  `stages` 的 `stage` 是位置 + 1，无尽第 1 关是 25，另有 `endlessStage`、`endlessGroup`；每关的 `power`、`target` 等与主线同义，“实力 ÷ 目标”= `power / target`；`merges`、`diamondLoot`、各项自检、终局的 `finalBuild`）、`b11`、`seconds`。
  `logs[]` 其余字段是主线到 `RunWon` 为止的记录（终局的卡、等级、钻石也是 `RunWon` 时的），与不带 `--endless` 时相同。顶层 `endless` 汇总：通关、进入、拒绝进入、错误、打满上限、实际打的局数；
  止步组数与关数的中位数、九成位（最近秩）、最大值与直方图；每组的到达数、通过数、通过率（`group1PassPct` 单列）；每个无尽关的到达、通过、实力 ÷ 目标的中位数；止步原因；止步与通关时每张卡附魔数的分布；止步时的金币；
  无尽里的钻石升级与合成；B11；各项自检。屏幕日志有同样的摘要。“实力”沿用现有口径：机器人进关时的估计（每手均分 × 提交次数，带本关减益，不带成长预支）。
- **B11**：每个通关局在通关状态（`RunWon`，按无尽第 1 关估）与止步状态（止步那一关的预览，按那一关估；打满上限时是上限之后第 1 关）各量一次“去掉全部卡牌附魔后的实力 ÷ 原实力”（`b11.wonRatio`、`stopRatio`；附魔贡献 = 1 − 比值）。
  实力 = `Runner.MeasurePower`（256 手，每局一个种子，两种构筑同一批模拟手，不带首领减益，不预支成长），由另一个 `Runner` 量，不动机器人的状态。去掉附魔时卡全部保留（原来不占栏位的卡也留着，哪怕放不下）；
  投掷、提交次数、容量由规则核心按去掉附魔后的卡重算（少了投掷附魔、提交附魔的次数），空栏位按 `max(0, 栏位 − 占用)`（留白、C48 因此可能读 0）。汇总给两处比值、附魔贡献及其差（`enchantShareGain` = 通关比值 − 止步比值，即无尽里附魔贡献的增量）的分布。
  `b11check` 把一局的这四个实力再算一遍：同一批模拟手，每一手按手牌造 `SubmissionSnapshot` 交给 `ScoreCalculator.Evaluate` 计分，次数与容量问 `ControllerRules`，与快速估计及记录里的数逐项对照（构筑里有 C53、C137 时拒绝，换一局）。
- **`verify`**：三分之一的样例是“无尽样例”：其中每张卡一半的概率带 2 到它允许的全部种类（计分卡 5 种、不计分的卡 3 种，`ControllerRules.AllowedEnchantments`）的附魔，次序随机；这部分抽取用单独的随机流（种子 9117），其余抽取不变。
  覆盖表新增 `v116 endless enchantments:` 开头的条目（任何一条为 0 即失败）：计分卡 2、3、4、5 个附魔且触发；不计分的卡 2、3 个；C34 / C35 带 2–3 个时触发；计分附魔在列表第 3–5 位；四五个附魔里两种计分附魔都在；
  触发的钻石带四五个；沉默下、没触发、被禁用的卡带四五个；模仿一张带四五个附魔的卡（不复制附魔，11-f）；不占栏位在列表第 3–5 位时留白或 C48 触发。快速计分器本来就按附魔列表读（`AbilitySource.HasEnchantment`，投掷、提交、不占栏位由 `ControllerRules` 按卡算），没有改。

### W5C 的测量

细节见 `docs/specs/v116/W5C_NOTES.md` §7（原始输出与核对脚本在 `artifacts/cache/v116/w5c/`，不入库）。这些只是冒烟的量（一档 9 个、三档 4 个通关局），不是校准数据。

- `verify --n 400000`：不一致 0，最大相对误差 9.40e-15，覆盖缺口 0；15 条 `v116 endless enchantments:` 计数都在 3,000 以上（最少的是“沉默下带四五个”3,128）。
- 主线不变：三档种子 5000–5015，改动前的模拟器、改动后不带 `--endless`、改动后带 `--endless` 三份的主线记录逐局相同（16 局）。
- 无尽冒烟（种子 5000–5015）：一档 9 个、三档 4 个通关局全部进入无尽并打到止步，0 错误、0 打满上限、0 条被拒命令、计划自检 0 误判、目标自检 292 关 0 不一致、0 个负数或非有限数。
  打完的组数：一档 4、5、5、8、8、8、8、9、9（中位 8），三档 3、4、7、8；第 1 组通过率两档都是 100%。止步时每张卡平均 1.1–1.4 个附魔（通关时 0.7–0.8），最多 5 个。
  B11：去掉附魔的实力 ÷ 原实力，通关时中位 0.69（一档）/ 0.53（三档），止步时 0.45 / 0.41。

## p1.1.6 起始骰组（W5B）

工作包 W5B（`docs/specs/v116/briefs/W5B_SIM_SETS.md`）。规则依据：`docs/specs/v116/RULES_DELTA.md` §9、`docs/specs/v116/M2_NOTES.md` §7 与会话代码（`GameSession.CreateRun`、`SetRollsDelta`、O08 的可买条件）。
做法、查过的读取点与已知局限在 `docs/specs/v116/W5B_NOTES.md`。会话本身已按骰组开局、算投掷预算、管栏位上限（模拟器编译的就是它），所以这里只补模拟器**自己算**的地方。

```powershell
New-Item -ItemType Directory -Force artifacts/cache/v116/w5b | Out-Null
dotnet build tools/balance_sim/BalanceSim.csproj -c Release -o artifacts/cache/v116/w5b/bin
$sim = "artifacts/cache/v116/w5b/bin/BalanceSim.dll"
# 一个骰组整局：std / red / blue / ladder / elite / crowd（缺省 std）
dotnet $sim run --start-set elite --first 5000 --seeds 8 --threads 4 --difficulty D3 --out run_elite_D3.json --log run_elite_D3.log
dotnet $sim trace --start-set ladder --seed 5000 --full --difficulty D3 --out trace_ladder_D3_5000.json
dotnet $sim verify --n 400000 --out verify_w5b.json --log verify_w5b.log   # 随机状态本身覆盖六个骰组，不接受 --start-set
```

- **参数**：`--start-set <id>` 只给 `run`、`trace`（会经 NewRun 开局的命令；`--grant` 是 `run` 的开关，照样可以同时用）。不写时 NewRun 不带骰组（与 M2 之前的命令相同，会话开标准骰组），
  写 `std` 时 NewRun 带 `std`；两者逐局相同（W5B-2）。开局后核对会话开出的骰组，不符就报错。`cards`、`scen`、`stack`、`combos`、`probe`、`diamond`、`verify` 给了它就报错退出：
  前五个从手搭的标准状态出发，`diamond` 读的状态文件自带骰组，`verify` 自己抽骰组。
- **模拟器自己算的预算**：`Build.From`（实力估计与规划用的每手投掷）、`CheckQuotes`（关前预告的对照）都把本局骰组的投掷（`Build.SetRollsDelta`，读 `RunState.startingSetId`，没有骰组即标准）
  传给 `ControllerRules.RollBudget`，所以精兵骰组 +1、首领的固定投掷次数压过它、破咒符或替罪羊解除后还回来，都由规则核心的同一个函数决定；过路费首领的预留按本局骰组的基础投掷算。
  宁缺毋滥（C157）仍按配置的 5 颗（规则细则 9.1-f）。栏位上限、O08 的上架与可买、开局骰子、颜色等级、开局卡全由会话决定，模拟器不另算。
- **每手的自检**：会话每发一手（`HandReady`，还没掷），机器人拿自己的预算（`Build.rollsPerHand`）与会话给的投掷次数比，不同就计入 `rollMismatch`（与预告不一致、被拒命令一样，应为 0，非 0 时退出码 1）。
- **输出**：`run` 的 JSON 顶层与 `summary` 有 `startSet`；顶层另有 `startingSet`（各局开局的骰子、卡、颜色等级、栏位，终局栏位与买栏位次数，每手发到的投掷次数按情形计数：
  无投掷类减益且无道具投掷时按计入的投掷附魔数分、首领的固定次数、首领的增减、道具加的次数）与 `rollMismatches`；`logs[]` 每局有 `startSet`、`startDice`（每颗 F01–F06 的点数与颜色，如 `1r2b3b4r5b6b`）、
  `startCards`、`startColorLevels`、`startSlots`、`finalSlots`、`slotPurchases`、`rollMismatch`，每关 `handRolls`（每手的 `rolls`、`enchants`、`bonus`、`mod`、`fixedRolls`、`rollsDelta`、`mine`）。
  屏幕摘要多四行（每手自检、开局骰子、开局卡与颜色等级与栏位、每手投掷）。`trace` 文件头与 NewRun 一步带 `startingSetId`，离线重放核对开出的骰组；`run --dump-states` 的文件带 `startSet`。
  `calibrate.py summary` 显示每份 `run` 的骰组（Markdown 表的档位一栏在非标准骰组时写成 `D3 elite`），`predict` / `solve` 列出 `--base` 与 `--fit` 的骰组。
- **`verify`**：每例属于六个骰组之一（骰组相关的抽取用单独的随机流，其余抽取照旧）：颜色等级从骰组的起始等级起抽（深蓝的全蓝 2–12），栏位从骰组的起点抽到上限（人海 5–6），剩余投掷抽到骰组的预算（精兵 0–4）。
  一半的样例前几颗骰子换成骰组印好的骰子（`DiceFactory.CreateFromSet`），其中一半再把永久骰数设成骰组的颗数（精兵 4、人海 6，宁缺毋滥与精兵简政读它）、把骰组的开局卡（阶梯的 C83，一星、无附魔、成长 0）插进卡列。
  覆盖表新增 `v116 set ` 开头的条目（每个骰组都登记，任何一条为 0 即判失败）：每个骰组“印好的骰子被提交”“全部印好的骰子都在”；赤红、深蓝、阶梯“提交了与标准骰不同的面”；阶梯“对面点数不是 7 减本面”；
  深蓝“全蓝在起始等级 2 计分 / 高于起始等级 / 只用骰组的骰子”；阶梯“开局卡 C83 与骰组骰子一起触发”；精兵“剩 4 次投掷”、精兵与人海“宁缺毋滥 / 精兵简政读骰组的永久骰数”；人海“在栏位上限 6”“留白在栏位上限 6”。
- `ConfigValidationRelaxed.cs` 补了 M2 加的五个骰组读取函数（照抄）与骰组的结构校验（照真实 `ValidateStartingSets`，不查显示文字）。`tests/test_v116_balance_sim.py` 钉住：真实校验文件里被编译代码用到的成员替身都有、
  五个骰组函数逐字相同、模拟器里每一处 `RollBudget` 都传骰组的投掷、`totalRollsPerHand` / 配置的栏位 / `initialDiceCount` 只在规则允许的地方读。

### W5B 的测量

细节见 `docs/specs/v116/W5B_NOTES.md` §5（原始输出在 `artifacts/cache/v116/w5b/out/`，不入库）。

- `verify --n 400000`：不一致 0，最大相对误差 9.40e-15，覆盖缺口 0；27 条 `v116 set` 计数全部大于 0（最少的是人海“留白在栏位上限 6”468）。
- 标准骰组不变：三档 16 局（种子 5000–5015），改动前的模拟器、不写 `--start-set`、写 `std` 三份逐局相同；与 M2 之前的模拟器与 Core 也逐局相同。
- 六个骰组各三档 8 局（种子 5000–5007）：0 错误、1,471 次预测 0 误判、0 条被拒命令、每手自检 2,444 手 0 不一致；开局骰子、阶梯的 C83、深蓝的全蓝 2 级、精兵每手 4 次（一张投掷附魔 5 次、孤掷下 2 次）、人海栏位最多 6 且 O08 每局至多 1 次，都与规则细则 9.2 一致。
- 把骰组的投掷从模拟器自己的预算里拿掉（变异检查）：精兵 2 局的每手自检 88 手全部不一致、预告不一致 12 处。

## p1.1.6 的改动与测量（W5A）

工作包 W5A（`docs/specs/v116/briefs/W5A_SIMULATOR.md`）。规则依据：游戏代码（`Core/Rules/ScoreCalculator.cs`、`ScoreExplanation.cs`、`ControllerRules.cs`、`Core/Session`），
其次 `docs/specs/v116/RULES_DELTA.md` 与 `DIAMOND_PARAMS.md`。实施备注、与试算副本的差别、已知局限在 `docs/specs/v116/W5A_NOTES.md`。
试算副本（`artifacts/cache/v116/sim116w0`）的开关（`W0`、params 文件、`-Ovr`）、它自带的 Core 拷贝、“钻石 = 四个一星来源”的算法都没有搬。

```powershell
New-Item -ItemType Directory -Force artifacts/cache/v116/w5a | Out-Null
dotnet build tools/balance_sim/BalanceSim.csproj -c Release -o artifacts/cache/v116/w5a/bin
$sim = "artifacts/cache/v116/w5a/bin/BalanceSim.dll"
dotnet $sim verify --n 400000 --out artifacts/cache/v116/w5a/verify_p116.json --log artifacts/cache/v116/w5a/verify_p116.log
# 整局：每局的合成、钻石升级、终局钻石卡都在 JSON 里；--dump-states 另把每个通关局进入最后一关时的状态写成 state_<种子>.json
dotnet $sim run --first 5000 --seeds 16 --threads 8 --difficulty D3 --dump-states artifacts/cache/v116/w5a/states_D3 --out run_p116_D3.json --log run_p116_D3.log
# 每个状态、每张卡：现状 / 升成钻石 / 换成三张一星 的实力（JSON 行）
dotnet $sim diamond --states artifacts/cache/v116/w5a/states_D3 --out diamond_D3.jsonl --hands 300 --threads 8
dotnet $sim diamond --states artifacts/cache/v116/w5a/states_D3 --out pairs.jsonl --hands 300 --pairs "C158,C68;C158,C64"
# 对照：不合成的候选配置（diamondRules.mergeCopies 改成 99）加上“钻石升级一律折现”，整局里不出现钻石卡
dotnet $sim run --config <不合成的候选配置> --no-diamond-pick --first 5000 --seeds 24 --threads 8 --difficulty D3 --out run_nodiamond.json
```

### 快速计分（`Build.Score`）

- **一个来源读自己星级的参数**（规则细则 2.2-a，`ControllerRules.Parameters`）。`Params.D` 是同一张参数表按钻石参数（`ParametersFor(2)`）读出来的一份；`Build.cnt2[a]` 是能力 a 的来源里读钻石的个数。
  凡是按来源算的量都写成“一星来源数 × 一星值 + 钻石来源数 × 钻石值”（`Build.S`，乘法因子用 `Split`）：逐骰加分、再计次数、整手基础分、加成、固定倍率、按步累乘的倍率。
  钻石仍是一个来源，所以千年老二没有 5 点时只乘一次 ×0.5、附魔每种一次、控制欲 / 留白 / 草根逆袭把钻石算 1 张，都不需要特别处理。
- **读法与游戏一致、由构造函数核对的前提**：钻石参数不改触发门槛（点数、颗数、下标、金币花费等，`Params` 构造时逐项比较，不同就报错停下）；配置里出现快速计分不认识的钻石参数键也报错停下
  （`Params.KnownDiamondKeys`，`tests/test_v116_balance_sim.py` 在不运行模拟器的情况下核对同一件事）。
- **成长**（2.3、2.4-a）：状态照一星累计；先把“已成长”的部分减半（GrowthHalf），再按星级换算。非唯一成长卡的钻石读 4 倍（`gRead`，含囤积居奇的每道具基础分与成长两部分、昙花一现的起始与衰减）；
  唯一成长倍率卡（C54 C58 C100 C125）的钻石读 1 + 1.5 ×（一星倍率 − 1）（`gExcess`）。MultiplierHalf、BaseAddHalf 都作用在换算之后的读数上（逐来源）。
- **错乱乘积 C53**（2.5-e）：每个真实持有者抽表里的一个位置，它的每个来源（自己与模仿）按各自读的星级查表。计划时的期望 = 对 9 个位置取平均（每个位置是各来源因子的乘积），
  冻结后按记录的位置算；记录里没有位置（−1）时各来源直接读 `units2`。一星模仿复制钻石 C53、抽到第一格时原卡 ×1、模仿 ×0.5。
- **回旋镖 C158**（6.1）：重复计分次数先按原算法数出来（`Build.lastRepeated`，`verify` 拿它与真实计分的 `repeatedScores` 比），计倍率时取 min(次数, `maxRepeatedScores`)；上限一星与钻石相同。
  表里如一 C94 的钻石每颗未封印骰算 4 次。**留白 C151**（6.2）的新数值直接从配置读。
- **附魔列表**（11-b）：来源带的是附魔列表，基础分附魔、加成附魔各算一次（一张卡可以两种都有）；`eb / em` 记一星来源、`eb2 / em2` 记钻石来源（两者的触发条件可能不同）。
  投掷、提交、不占栏位三种由 `ControllerRules.RollBudget / SubmissionBudget / OrdinaryUsed` 按卡算，模拟器直接调用它们。
- **钻石才有的计分效果**（7-d 与逐卡规则）：骰子复制 C07 在 2 颗及以上触发、红色扩散 C15 含两端、红色主义 C26 在 1–2 颗触发（这三张只影响“触发了没有”，即附魔是否计入）；
  增加提交 C21、大量提交 C22 每颗提交骰 +5 / +10（钻石每次提交都算触发，一星永不触发）；不要奇数 C12 给“翻转后仍是奇数、被它 +1 的骰子”+20；灌铅 C124 给“朝上面已是最高权重”的骰子 +10；
  简单顺子 C29 成顺时加成 +3.00，所需长度按“一星来源 × 1 + 钻石来源 × 3”缩短；场外红人 C73 每颗并入红组的池中红骰加成 +1.00；养精蓄锐 C126 每颗留池骰基础分 +10；
  表里如一 C94 加对面点数的 4 倍；锦上添红 C146 的红组加数取来源里最大的一个（一星 1、钻石 2，不相加），钻石红运当头 C25 再加 1。逐骰加分照旧被再计重复、被 BaseAddHalf 逐来源减半。
- 改骰面的钻石卡（扩大目标、直接设到上限等）是计分之后的改写，不进入得分；它们由会话执行，模拟器不另算。

### `verify`

判定标准在 p1.1.5 的基础上多一项：快速计分数出的重复计分次数必须等于真实计分的 `repeatedScores`。随机构筑新增：

- 每张卡五分之一的概率是钻石（百变模仿也是）；带附魔的卡三分之一的概率再带 1–2 个对它合法的其他附魔。
- 一半的样本在卡列上再随机插 1–3 张 p1.1.6 有专门规则的卡（`Program.V116Cards`，四分之三的概率是钻石），其中四分之一的概率在它左边再放一张百变模仿（星级各半）。
- C53 的冻结结果抽的是位置（`units2` = 一星表在该位置的值）；八分之一的结果不带位置。期望值的穷举核对加了四个带钻石的构筑（共 7 个构筑、1,071 个冻结结果）。
- 覆盖表新增 150 条 `v116 ` 开头的条目，任何一条为 0 即判失败：钻石来源触发（唯一 / 非唯一）、同名钻石与一星同时触发、A / B / U 各类的每一种数值、每张固定倍率卡与按步累乘卡的钻石因子、
  每种成长类别的钻石读数、GrowthHalf / MultiplierHalf / BaseAddHalf 与钻石、百变模仿的四种星级组合与模仿链、C53 的位置规则、C158 上限（超过、恰好、钻石、一星与钻石并存）、C151、
  附魔列表（两种计分附魔同在一张卡、不在列表首位、三个附魔、钻石、沉默、没有触发的卡）、上面“钻石才有的计分效果”逐条（含“持有但不满足”的反例）、C137 / C138 的星级混合、计分后计划里的 C01 / C43。

### 机器人

| 机制 | 做法 |
| --- | --- |
| 买卡估值 | “如果买下”的构筑经过与会话相同的合成（`Runner.MergeIn`：`ControllerRules.MergeCopies / Merge / ApplyMerge`，留最左、状态与附魔照规则合并、重复附魔折现的金币入账），所以第三张按合成后的钻石估值 |
| 栏位满 | 会立刻合成的第三张直接买（会话不查栏位与 10 张上限，规则细则 3-f）；其余照旧（先卖最不可惜的一张） |
| 钻石升级（L7） | 每个候选按“这张卡升成钻石后的构筑”估值（实力的对数增量 + 经济启发式的增量），与折现（15 金币 × 每金币 0.04，危险时 0.012）比较，取大的 |
| 经济启发式 | 以“一星张数”为单位：钻石来源按会话读的数量比折算（存钱罐、铁饭碗、利滚利、以战养战、砍价、聚宝盆、百宝袋、点化、招兵买马、赏金猎人、成长基金等为 4；牌型提升按升级级数）；杂货郎 / 铁匠铺按会话的可领数；回心转意取最大次数；替罪羊按剩余次数；钻石回收大王另算每卖一张 +3 金币；逆流而上按各自星级的倍率 |
| 卖出估值 | 用会话的报价（钻石 = 3 × 基础价 + 各附魔加价，本店合成的上限已在内），加上钻石回收大王另给的金币 |
| 其余 | 雇佣兵的临时骰按星级与临时骰上限；钻石替罪羊在用完之前留在卡牌列里；昙花一现按星级；再来三次按星级给次数。成长事件、手牌策略、调序都不变 |

机器人**不会为了以后合成而提前买第二张**：第二张只按“多一张一星”估值，凑到两张之后第三张才按钻石估值。它也不知道改骰面的钻石卡扩大了目标（仍按一星估）。

### `run` 的输出

- `logs[]`：`merges`（`stage` = 商店所在的关、`id`、`instanceId` = 留下的实例、`by` = shelf / loot）、`diamondLoot`（每次钻石升级的决定：`cycle`、`stage`、`pick` = 卡的编号或 GOLD、`unique`、`options` 与 `offered`）、
  `diamondsFinal`（终局的钻石卡与来历 `merge` / `upgrade`）、`lootPlan`（本局 8 个周期的奖励种类）；`CardSnap` 多 `diamond`（0/1）与 `enchants`（全部附魔；`value` 仍是一星读数）；`StageLog.merged`。
- `v116`（顶层）：完成过合成的局占比（全部 / 通关 / 未通关）、每局合成次数、合成发生在哪四关段、经由货架还是奖励、被合成的卡；钻石升级的排期数、决定次数、折现次数（其中没有可升级的卡）、
  选中唯一卡的次数、按周期的分布、选中的卡；终局钻石卡的张数与来源构成（通关局 / 全部局）、通关局终局钻石卡的分布。屏幕日志有同样的四行摘要。
- `run --dump-states <目录>`：每个通关局在进入最后一关（关卡预览）时的完整 `RunState`，写成 `state_<种子>.json`（去掉了命令回执与上一条命令的效果记录，状态仍能通过会话校验）。
- `run --no-diamond-pick`：对照用，机器人把钻石升级一律折现。配合“不合成”的候选配置（`diamondRules.mergeCopies` 设成 99）得到没有任何钻石卡的对局，用来与改动前的模拟器逐局比较。
- 32 局以内的小批量每结束一局打印一行（种子、结果、秒数）。

### `diamond --states`

每个状态、每张活着的卡一行 JSON：`base`（现状）、`up`（这张卡升成钻石，其余不动，即钻石升级的效果）、`three`（非唯一卡：这张卡保持一星，右边再放两张同名一星，状态相同、不带附魔、不管栏位）、
`asOne`（已是钻石的卡退回一星）、`upOverBase`（钻石 ÷ 一星）、`diamondVsThree`（钻石 ÷ 三张）、`cls`（A / B / U / X，取自 `docs/specs/v116/diamond_params.json`）、`countReaders`（构筑里数卡牌张数的卡 C47 / C151 / C152）。
实力 = 机器人的实力估计（`Runner.MeasurePower`：同一批模拟手牌、不用缓存、不重排模仿、不预支成长），最后一关、不带首领减益，同一个状态的所有比较用同一个种子。
`three` 多放了两张卡，数张数的卡会多读 2 张，而规则细则 7-e 的比较口径是张数固定，所以 `countReaders` 非空的行不能直接当作“钻石弱于三张”的证据。改骰面的卡在一次实力估计里没有价值，它们的 `up` 等于 `base`。

### W5A 的测量

细节与口径见 `docs/specs/v116/W5A_NOTES.md` §5–§6（原始输出在 `artifacts/cache/v116/w5a/`，不入库）。

- `verify --n 400000`：不一致 0，最大相对误差 7.61e-15；C53 期望 7 个构筑 1,071 个冻结结果 0 不一致；150 条 `v116` 计数全部大于 0（最少 15）；覆盖缺口 0。
  在快速计分里故意写错六处（成长先乘后减半、锦上添红相加、一星模仿读钻石的 C53 表、回旋镖不设上限、只认第一个附魔、钻石千年老二减半四次），2 万例的 `verify` 全部报出不一致。
- 一星回归：不合成的候选配置加 `--no-diamond-pick`，与改动前的模拟器逐局比较，三档 24 局、一档 12 局，0 局不同。
- 三档 16 局冒烟：0 错误、544 次预测 0 误判、0 条被拒命令；合成 4 次、钻石升级 16 次。
- 三档 300 局（种子 5000–5299，12 线程约 70 分钟）：通关 49.3%；通关局完成过合成的 31.1%；钻石升级 270 次里 268 次选了卡（53% 是经济卡，唯一卡 1 次）；9,426 次预测 0 误判。

## p1.1.5 的改动与测量（W5）

工作包 W5（`docs/specs/v115/briefs/W5_SIMULATOR.md`）。规则依据：游戏代码（`Core/Rules/ScoreCalculator.cs`、`ScoreExplanation.cs`、`ControllerRules.cs`、`Core/Session`），
其次 `docs/specs/v115/RULES_DELTA.md`。实施备注、删掉的试算开关与读法问题在 `docs/specs/v115/W5_NOTES.md`。试算副本（`artifacts/cache/v115/sim115r4`）的参数开关
（`R2`、`CAND`、params 文件）一概没有搬：每个数都直接读配置，与 `ScoreCalculator.Evaluate` 读法相同。

### 快速计分（`Build.Score`）

得分 = B × H × R × (1 + A) × M × G；**H = max(1, 同点牌型 + 顺子 + 散点 + 颜色 + 卡牌的牌型倍率加值)**，之后 NoRepeatHand（散点不受）、HandHalf。

- **牌型表 14 行**，散点是第 14 行（下标 13，`Params.SCATTER`），结构优先级最低；`Score` 的主牌型 −1 仍表示散点。主牌型是散点时 H 加散点这一行按等级的值（ZeroLevels / LevelsDown 照常）。
  `Build.prev`（上一手主牌型）−2 = 还没有，−1 = 散点：C43 对重复的散点也触发。
- **颜色是 H 的一项**（读配置：全红 150 + 150 × 等级，全蓝 100 + 100 × 等级）；NoRed / NoBlue 只清对应项。C18 触发时颜色项 = 全红项 + 全蓝项（各自被取消时为 0，只算一次）。加成区 A 不再有颜色。
- **顺子**：所需长度 = max(C29 的 `minimumStraightLength`, 5 − 生效 C29 来源数 × `lengthReductionPerSource`)，模仿算来源；最长连续段 L 含封印骰；顺子行始终是完整值。
- **新卡**：C159 每个来源一个因子 (150 + 200 × (L − 所需长度)) / 100；C160 = 再计事件数 E（未封印骰的再计次数之和，表里如一不算）× 25 × 触发来源数，一笔整手基础分，BaseAddHalf 合计减半一次；C161 是条件加成成长卡，每次提交都触发。
- **新的再计来源**：C03（第一颗）、C20（最后一颗是 6 时，不要求满栏）、C80（和为 7 的点数对，每个点数最靠左的 m 颗）、C92（六面同色骰）、C106（首尾两颗）、
  C109（任何颗数：奇数颗中间一颗 2 次，偶数颗中间两颗各 1 次）、C137（明星点数的骰，按来源）、C147（第一颗，每个来源 min(3, 留池骰数) 次）。C68 在本关第一次提交也触发；C65、C66、C67 的次数与点数读配置。
- **其他卡**：C84 / C85 “恰好”2 / 3 颗；C11 / C86 按 pairKinds；C86 一个因子 2^(pairKinds − 1)；C103 三档（≤3 ×5、4 ×3、5 ×1.5）；C82 / C149 / C142 走固定乘法，C74 同时 +4 与 ×1.5；
  C06 整手基础分 = 不同点数 × 12（每次都触发）；C36 / C37 不再要求空格。
- **成长类别**（`Params.gKind`）：1 加成、2 基础分、3 乘法（原有）；**4 牌型倍率**（C11 C81 C83 C84 C85：触发时成长值加进 H）；**5 条件加成**（C08 C14 C18 C28 C40 C75 C77 C102 C144 C148 C153 C156 C161：
  触发时成长值加进 A，C148 另加每剩 1 次投掷 +1）；**6 每道具基础分**（C135：每个来源 道具数 × (25 + 成长值)，BaseAddHalf 按来源减半，`Build.g135Full / g135Half`）。成长值 = 起步 + 追赶 + 已成长（GrowthHalf 读一半），新类别没有追赶值。
- **逐骰加分**：C34 / C35 目标点数 +5、C24 红色 1 点 +10，与 C10、C92 一样属于骰子贡献（再计与骰子倍率都作用在它上面），BaseAddHalf 逐来源减半。
- `Build.lastRetrigEvents / lastRun / lastReqLen / lastStraight / lastFlags` 是上一次 `Score` 的附带输出（`verify` 与机器人的成长估计读，不影响得分）；`lastFlags` 是各张新成长卡的触发条件（`Build.GrowthFlag`），不论是否持有。

### `verify`

判定标准不变（精确有理数相对误差 ≤ 1e-9、取整分数、主牌型、触发能力集合、来源实例顺序、加成合计），另加三项：快速计分的再计事件数、最长连续段、所需长度必须分别等于真实计分的
`retriggerEvents`、`straightRunLength`、`straightRequiredLength`。

随机构筑新增：一半的样本在抽好的卡列上再随机插 1–3 张 p1.1.5 改动或新增的卡（`Program.V115Cards`，54 张：50 张改动卡、C43、三张新卡）；持有 C29 的样本一半再加 1–2 张 C29（2、3 个来源）；
三种新的引导形状：13 = 长 2–6 的连续点数（持有 C29 / C159 / C83 / C142 的样本一半用它），14 = 和为 7 的点数对（C80），15 = 指定大小的同点组（4+2、3+2、3+3、2+2+2、4+1、2+1+1、3+1+1、2+2+2+2、4、3+2+2；
C84 / C85 / C86 / C11 / C28 / C82）。新成长类别不抽追赶值（规则里恒为 0），成长值照旧 0–1200。C34 / C35 仍在配置的 `nonSubmitControllerIds` 里（不能带计分附魔，W4 读法 G-03），
但现在逐骰计分，覆盖表把它们当计分卡（要求出现且触发、两张同时触发）。原 `v111` 条目里与颜色进加成区有关的改成读 `colorHandMult100`，C103 的两条改按永久骰数分档。

覆盖表里以 `v115 ` 开头的条目与原来的表一样，任何一项为 0 即判失败：散点作为主牌型（0 级 / 升过级）、C43 重复散点；H 里的颜色项（全红、全蓝、C18 两色、C18 一色被取消、被 NoRed / NoBlue 取消）与加成区没有颜色；
C29 1 / 2 / 3 个来源各自“只有叠加才成立的顺子”、4 个以上到下限；C159 因子（L = 所需长度、L 更长、两个来源）；C160 加基础分 / 持有但没有再计；每个新的再计来源（C03、C20、C80、C92、C106、C137、C147、C147 封顶、
C109 偶数颗、C109 一颗）；C68 本关第一次提交；C65 三次、C66 再计 3 点 / C67 再计 2 或 4 点；C84“恰好两颗”旁边有更大的同点组、持有 C84 但只有四条不触发；C85 葫芦里的恰好三颗、持有 C85 但只有四条不触发；
C86 三种以上对子的幂；C103 第三档；C74 加成与乘法；C82 / C149 / C142 的因子；C81 一颗；C06 基础分；每张牌型倍率成长卡与条件加成成长卡带着已成长值计分；C135 带着已成长值；模仿新类别成长卡；
GrowthHalf 减半新类别的已成长值；C34 / C35 / C24 的逐骰加分（读真实计分的逐骰解释步骤）、BaseAddHalf 下的逐骰加分；BaseAddHalf 与 C160；MultiplierHalf 与 C159。

实测见下面“W5 的测量”。

### 难度与开局送卡

- 开一局的模式（`run`、`trace`，以及 `cards` / `scen` / `stack` 的起始状态）都接受 `--difficulty D1..D5`（缺省 D1），NewRun 带 `difficultyId`，会话开出的难度与要求不符时报错。
  关卡目标一律按本局难度读（`GameConfig.StageNormalTarget / StageRiskTarget`，在 `ConfigValidationRelaxed.cs` 里照抄游戏的实现）。
- `run` 的 JSON 顶层与 `summary` 都有 `difficulty`，`summary.targets` 与 `stages[].target` 是这一档的目标；顶层 `grant` 列出 `--grant`；`logs[]` 每局多 `difficulty` 与 `finalLevels`（终局大于 0 的牌型 / 颜色等级，含散点）；
  `CardSnap.growthKind` 多了 `handAdd`、`conditionalAdditive`、`perItemBase`。
- `trace` 的 NewRun 一步带 `difficultyId`，文件头有 `difficultyId`；离线重放后核对会话确实开在这一档。`trace` 不接受 `--grant`（送卡不是命令，重放不出来）。
- `run --grant C159,C29`：每局开局就持有列出的卡 / 道具（p1.1.1 起就有；W6 的送卡开局测试用它），送的卡没有附魔、成长为 0；不存在的 id 报错退出。

### 机器人

| 机制 | 做法 |
| --- | --- |
| 新的成长类别 | 见下表；与原有成长卡一样只在商店估值时按视野（≤ 6 关，危险时 2 关）预支成长，没有上限 |
| 散点 | 模拟手牌的主牌型统计里散点照常计数（下标 13），研习按“这个牌型占模拟手牌至少 1/8”挑，散点也在内；货架的 `up:scatter` 照常估值 |
| 规划器 | 锁骰候选多一个“最长连续段”（锁定与刚掷出的骰子里最长的一段连续点数，每个点数一颗），段长 ≥ max(2, 所需长度 − 2) 时提供（试算 r4f 的做法；C29 叠加后所需长度变短，C159 想要更长的段）；去掉了旧 C11 的“两颗 2 两颗 3”候选 |
| 提交顺序 | C147、C03 的再计算在第一个位置，C109 偶数颗时算在中间两个位置；C20、C65 不再只在满栏时考虑最后一个位置 |
| 其余 | 不变；规划器自检（预测分 = 会话实得分）照旧，应为 0 |

新成长类别怎么估值（S = 最近各关平均用掉的提交次数；“占比”= 模拟手牌里满足这张卡触发条件的提交占比，来自 `Build.lastFlags`）：

| 卡 | 每关成长 |
| --- | --- |
| C11 C81 C83 C84 C85（牌型倍率）；C08 C14 C144 C40 C28 C156 C75 C77 C18（条件加成） | 每次的成长 × S × 占比 |
| C153 开门红 | 每次的成长 × 1（每关都有第一次提交） |
| C102 背水一战 | 每次的成长 × 已过各关里用到了最后一次提交的占比（先验 0.3；机器人过关即停） |
| C148 见好就收 | 每次的成长 × S × 模拟手牌提交时的平均剩余投掷次数（它按剩余次数 × 0.1 成长） |
| C161 水涨船高 | 每次的成长 × S × 每次提交里其他会成长的真实卡数（C55 1、C56 无红占比、C57 红组 ≥3 占比、C54 同牌型占比、C153 1/S、C102 上一行/S、其余新成长卡按各自占比；模仿、C135、C60、C61、C62 不算） |
| C135 囤积居奇 | 每次的成长 × 最近各关平均使用的道具数（钥匙串每用一次算一次，与 C134 相同） |
| C60 千锤百炼 | 原有“每笔骰面改造 +50”之外，再加 30 × 每关“卡牌改骰面”的时点数。这是声明的估计：S × 至少一张持有的改面卡在这次提交里改面的概率（各卡独立：C38 C117 C118 C119 C122 C124 0.9，C123 C127 C36 C37 0.8，C126 0.7，C07 0.5 / S，C15 0.3，C26 0.2），持有 C115 / C120 / C121 再加 1；它不管骰面改完没有，后期偏高 |

已持有的卡用当前构筑的模拟手牌算占比；只是候选的卡（货架、战利品、赠礼）会改变打法，所以用“加上这张卡（按起步值）的构筑”再估一次实力时的占比（每个这样的候选多一次实力估计，`powerSecondsBy` 里记为 `growth-rate`）。

### W5 的测量（证据在 `artifacts/cache/v115/w5/`，细节见 `docs/specs/v115/W5_NOTES.md`）

- `verify_p115.json` / `.log`（300000 例）：不一致 0，最大相对误差 4.67e-15；129 张计分卡全部“出现且触发”、两张同时触发（最少 C155：235 / 31）；70 条 `v115` 计数全部大于 0，
  最少的是 MultiplierHalf 与 C159（28）、C18 一色被取消（33）、BaseAddHalf 与 C160（77）；首领减益里改变得分最少的 B21（195），计分效果里最少的 NoRepeatHand（195）。
- 每档 20 局冒烟（`run_p115_D1..D5_smoke.json` / `.log`，种子 5000–5019，4 线程，只说明能跑，不是校准）：通关 D1 12、D2 9、D3 8、D4 3、D5 0；每局 47–112 秒；
  规划器自检合计 3,476 次提交 0 不一致；被拒命令、预告不一致、运行错误全部为 0。
- `run_p115_D3_grant_C159_C29.json`（`--grant C159,C29`，4 局）：开局都持有两张卡，自检 0 不一致；机器人会把送的卡当普通卡对待，可能卖掉。
- `trace_p115_D2_5000.json`（`trace --full --difficulty D2`）：328 步全部重放接受，重放开在 D2。

## 搭配试算（`combos`，W5B）

工作包 W5B（`docs/specs/v115/briefs/W5B_COMBOS.md`）。`Combos.cs` 与 `combos_report.py` 从试算副本 `artifacts/cache/v115/sim115r4/src/` 搬来，接在本模拟器的
`Fast` / `Runner` 接口上（`Program.cs` 只加了 `case "combos"`）。**只有游戏的真实规则**：副本的 `CAND`、`CAND_OVR`、params 文件一概没有；搬了什么、去掉了什么、
与副本对照的结果见 `docs/specs/v115/W5B_NOTES.md`。

每一行是一个手工搭好的构筑，量法与 `scen` 的一行完全相同（`Program.Measure`）：规划器用快速计分打 N 手，手按本关提交位置轮转，一关得分 = 平均每手 × 每关提交次数。
缺省每行都用种子 99（同一批骰子，行与行、线程与线程互不影响）；每个条目的第一行另用 `Program.Measure` 重算一遍做自检。

```powershell
$sim = "artifacts/cache/v115/w5b/bin/BalanceSim.dll"   # dotnet build tools/balance_sim/BalanceSim.csproj -c Release -o <自己的目录>
# 只列条目与行数，不跑（full_c：50 个条目 1,733 行）
dotnet $sim combos --spec artifacts/cache/v115/sim115r4/specs/full_c.spec.json --hands 500 --dry-run
# B09 / B11 的测量：冻结配置、D1、每行 500 手、种子 99（与试算的 full_base.jsonl 同口径）
dotnet $sim combos --spec artifacts/cache/v115/sim115r4/specs/full_c.spec.json --hands 500 --seed 99 --difficulty D1 --threads 4 --out full_p115.jsonl --log full_p115.log
python tools/balance_sim/combos_report.py compare artifacts/cache/v115/sim115r4/results/full_base.jsonl full_p115.jsonl --out compare_p115.md --json compare_p115.json
# Markdown 报告：一份，或两份并排（先基线后新）
python tools/balance_sim/combos_report.py full_p115.jsonl --out report_p115.md
python tools/balance_sim/combos_report.py artifacts/cache/v115/sim115r4/results/full_base.jsonl full_p115.jsonl --labels p114,p115 --out report_p114_p115.md
```

- 参数：`--spec`（必填）、`--hands`（缺省 1000，至少 10）、`--seed`（缺省 99，每行同一个）、`--seed-per-row`（种子再混入这一行身份的哈希）、`--only id[,id/phase…]`、
  `--max-rows`（缺省 20000，超过就不跑）、`--dry-run`、`--no-selfcheck`，以及所有模式共有的 `--config`、`--difficulty`、`--threads`、`--log`。
  退出码：0 正常；1 有行失败（该行写成带 `error` 的行）；2 规格错误或构筑造不出来；3 自检与 `Program.Measure` 不一致。
- `--difficulty` 只决定 `targets`、`reachesStageTarget` 与 C156 缺省比较的目标读哪一档；得分本身与档位无关。
- 规格（JSON，可带 `//` 注释与尾逗号）：`defaults` + `entries`；每个条目给骰子、栏位、提交次数、等级、钱包、道具、固定卡、候选池与 `choose`（池里每个 k 张的组合各一行），
  或 `mode: "addOne"`（固定构筑加候选卡各一张）。字段全表在 `Combos.cs` 文件头。p1.1.5 的散点等级是对局状态的一项，`handLevels` 的数字也作用于散点；
  配置里没有的牌型名直接报错。副本的 `buildFields`（直接写 `Build` 字段）没有搬，规格里出现就报错。

**输出**（jsonl）：第 1 行 `type: meta`（配置路径、SHA-256、版本、`difficulty`、手数、种子、规格路径与 SHA-256、各条目、卡名、牌型名）；之后每个构筑一行 `type: row`，
按枚举顺序写，与线程数无关、没有耗时，所以同一命令重跑逐字相同。行的字段与副本相同（`row entry phase mode role fixed chosen cards growth hands seed nDice capacity
submissions rolls mean median p10 p90 dice poolDice stageTotal reachesStageTarget targets scatterPct primaryPct`），只是没有副本 r4 才加的 `chain`。
`scatterPct` 是主牌型为 −1 的手（散点，或没有有效提交）的占比；散点这一行（下标 13）因此不会出现在 `primaryPct` 里。meta 里没有副本的 `cand` / `candOvr`，多了 `difficulty`。

**比较**（`combos_report.py compare <现行.jsonl> <新.jsonl>`）：两份按行的身份（条目、阶段、角色、选中的卡）配对，比值 = 新 `stageTotal` ÷ 现行 `stageTotal`
（比的是一关得分，不是对目标的比：p1.1.4 与 p1.1.5 各档的目标不同）。

| 输出 | 定义 | 依据 |
| --- | --- | --- |
| B09 第一个数 | 比值 < 0.9 的配对数（限 90） | 方案 §11 B09 |
| B09 第二个数 | 同上，去掉 `straight/E`（顺子前期）、`red/L`（红组后期）、`same/E` 与 `fullhouse/E`（同点与葫芦前期）（限 20） | §11 B09 的三类；归类按 §3.6 表的“来源”，`few/E`、`pool/E`（少交 / 留池前期）与其余各组都算在第二个数里 |
| B11 | `same/L`（8 颗全 6 的骰子、后期固定卡）里最好一行的新 `stageTotal` ÷ 现行最好一行的（限 ≥ 0.95）；另列每对的最低、几何平均、最高比值 | §11 B11“同点后期上限”“搭配试算的 same/L 行”；§3.6 的表比的也是最好搭配 |

它同时列出 §3.6 各类的组数与最低比值、每个有低于 0.9 的组，以及警告：两份的手数 / 种子不同、规格文件不同、有没配上的行、新文件不是 D1、配对数不是 1,733。
在试算的 `full_base.jsonl`（p1.1.4）对 `full_r4e.jsonl`（r4e）上跑：B09 86 组（§3.6 写的 86 组）、去掉三类后 25 组（§3.6 的少交 / 留池前期 19 组加其他 6 组），B11 0.992。

**已知限制**

- 与 `scen` 相同：机器人是规划器（不是人），快速计分不模拟成长——成长卡的值是规格给的（`g`、`growth`，或 `growthDefaults: "mid"` 取 `Program.MidGrowth`；
  `MidGrowth` 没有给 p1.1.5 的新成长类别补条目，见 W5_NOTES §2），C161、C135、C60 之类“别的事件带来的成长”在一行里看不到。
- `full_base.jsonl` 是副本在 p1.1.4 规则下用 `full.spec.json` 跑的；从两份结果看，`full_c.spec.json` 只在 C11、C83、C81 的成长值上与它不同。这三张卡在 p1.1.4 不是成长卡，
  成长值不计分，所以这一处不同在 p1.1.4 下不影响得分（推断，见 W5B_NOTES §5；`compare` 仍会提示规格文件不同）。
- 与副本 r4f 的差别（逐行对照见 W5B_NOTES）：C74 按游戏是 +4 且 ×1.5（副本 ×2、不加）；机器人去掉了旧 C11 的“两颗 2 两颗 3”锁骰候选（W5），所以持有 C11 的行打法不同。
- 速度：机器很忙、进程设为 Idle 时，每行 100 手约 4–130 秒（W5B 的 91 行小规格，4 线程，同一规格两次分别 10 分钟与 23 分钟；红组、再计条目最慢）。整份 `full_c` 是 1,733 行、
  每行 500 手，按这个速度推算要十几个小时以上（推算，未实跑；与机器负载关系很大）。

## 快速计分模型与对拍（`Fast.cs`）

**p1.1.5 的公式与状态见“p1.1.5 的改动与测量”一节，p1.1.1 的见“p1.1.1 的改动与测量”一节**；本节以下是 p1.0.0 / p1.1.0 写下的覆盖范围与判定办法，判定办法至今不变，
但其中的数值口径（颜色倍率、黄金翻倍、成长值 0–200、等级 0–8、`GrowthZero`、C90 等）已被 p1.1.1 取代。

`Build.Score` 用 double 复刻 `ScoreCalculator.Evaluate`。p1.0.0 覆盖：

- 全部 150 张控制器：留池骰、本手已投次数、剩余投掷、本关剩余提交、永久骰数量、逐骰事实（纹理、整骰同色、整骰同点、对面点数、临时骰）、
  再计、牌型倍率加值、场外红人与锦上添红的红组数量、成长值、百变模仿与被复制卡共用成长值、昙花一现的衰减、
  一掷千金按冻结钱包从左到右占用预算（只有前 ⌊钱包 ÷ 3⌋ 个来源触发，附魔也只算这些来源的）。
- 首领减益的全部计分效果（`ModFx`）：八种封印、禁顺、小打小闹、不重样、半吊子、打回原形、褪红、褪蓝、慢热、强弩之末、釜底抽薪、成长归零、附魔沉默。
- 本关失效的控制器（不是来源，但仍计入控制欲、草根逆袭的件数与留白的占用栏位）、蓝色浪潮、灵光一闪、关卡类型、背包道具数、普通栏位数、本关已用过的主牌型。
- 能力覆盖集合 `HitSet` 是 192 位，只表示该能力至少一个来源触发；`lastSourceHits` 按来源索引保留每个实例的触发，不能用能力集合计副本数。

`verify` 的判定：快速值与真实计分的**精确有理数**（`scoreNumerator / scoreDenominator`）相对误差 ≤ 1e-9，向下取整后的分数一致，
主牌型一致，并且**触发能力集合、按顺序排列的来源实例 ID**与真实计分完全一致。
p1.1.0 随机构筑按六类轮换：无重复对照、双持、三持、双持加 C41、三持加两张相邻 C41、放回抽样。定义、附魔、状态与位置仍随机，总张数最多 10。
`duplicateBuilds` 是至少一个定义出现两张的构筑数，`twoCopyBuilds` 是存在恰好两张的定义，`threeCopyBuilds` 是存在至少三张的定义；后两项可重叠，不能相加。
`duplicateMimicBuilds` 为含重复且含 C41，`duplicateCopiedByMimicBuilds` 要求有效 C41 正在复制一个重复定义。
每张计分类卡还必须在至少两个真实副本存在的样本中出现并触发；覆盖缺项则失败。成长卡带 0–200 的独立成长值，昙花一现 0–3；1–10 颗骰子，随机点数 / 颜色 / 纹理 / 黄金 / 玻璃 / 骰面权重 / 临时骰，含整骰同色与整骰同点；
留池骰 0–5 颗；已投 1–6 次；剩余提交 1–4；永久骰数量 0–8；钱包 0–129；提交栏容量一半取自控制器、一半随机 1–8；
五分之三的样本带一个随机首领减益（39 个等概率）及它造成的失效控制器，另有六分之一的样本再随机失效一两张；
随机的关卡类型、背包道具数、普通栏位数、本关已用牌型、红 / 蓝浪潮、灵光一闪；
三分之二的样本把朝上的面往某种形状凑（同点、对子、三条、顺子、回文、全偶数、+1 递增、恰好一对；颜色交替、红在左、单色），保证牌型类与顺序类卡片有足够触发次数。

输出末尾三张覆盖表，任何一项为 0 则判失败：每张控制器“出现 / 触发”；每个首领减益“出现 / 去掉它之后精确分数不同”；
每种计分效果“出现 / 真的起了作用”（例如禁顺要求去掉减益后确实有顺子）。另有“失效控制器改变了结果”的计数。

## p1.1.1 的改动与测量

工作包 W5a（`docs/specs/v111/briefs/W5A_SIMULATOR.md`），规则依据 `docs/specs/v111/RULES_DELTA.md`。实施备注在 `docs/specs/v111/W5A_NOTES.md`。

### 快速计分（`Build.Score`）

得分 = B × H × R × (1 + A) × M × G，与规格 §2 一一对应：

- **A（加成合计，百分单位）**：颜色（全蓝 25 + 50 × 等级、全红 50 + 50 × 等级；`NoRed` / `NoBlue` 只清掉对应的颜色项）、每颗提交的黄金面 +50（封印骰与 `PipsOnly` 下照给）、
  触发的加成卡（固定值直接读配置的 `additiveBonus100`；C19、C47、C49、C63、C137、C139、C141、C147、C148、C150、C151、C152 各有自己的算法）、加成类成长卡、每个触发来源的倍率附魔 +150。
- **M（控制器侧连乘）**：固定乘法卡读配置的 `scoreMultiplier100`；C49 没有 5 点时每个来源 ×1/2；C53、C71、C87、C89、C103（≤3 颗 ×3、4 颗 ×2）、C155（四个 4 点 ×2，再有两个 1 点 ×4）；乘法类成长卡。
- **成长值** = 起步 + 追赶 + 事件累计；`GrowthHalf`（返璞归真）时每个来源的事件累计先整除 2。`Build.From` 为每个技能预先算好“全值”与“半值”两套（`gFull` / `gHalf`）。
- **C137** 逐来源读状态所有者的明星点数（`star137`，0 = 未抽，不触发），与 C138 一样按来源记触发与附魔；**C156** 读 `Build.stageScore` / `stageTarget`（冻结累计分与有效目标）。
- 黄金面不再让骰子贡献翻倍；玻璃仍然 ×3。C90、C128、C145 已移除；C154 不计分。
- `Build.lastAdditive` 是上一次 `Score` 的加成合计，`verify` 用它与真实计分的 `additiveTotal100` 逐例核对。

### `verify`

判定标准不变（精确有理数相对误差 ≤ 1e-9、取整分数、主牌型、触发能力集合、来源实例顺序），另加一条：加成合计必须等于 `additiveTotal100`。
随机构筑新增：成长卡的事件累计 0–1200（含奇数，检验减半取整）与追赶值（0–7 个周期步长，四分之一样本取 0–400 的任意值）、
C137 明星点数 0–6、养成卡的改面计数 0–24、骰面的 `cultivated` 标记、牌型与颜色等级 0–12、背包里的钥匙串（剩余 1–3 次）、
冻结累计分与有效目标（三分之一从 0 起、三分之一任意、三分之一落在半分线上下 ±1；四分之一样本用奇数目标）。
朝上面的引导形状多了一种（前四颗凑 4 点、接着两颗凑 1 点），用来覆盖 C155 的两档；这是增加引导，没有缩小任何随机范围，也没有跳过任何卡。
覆盖表里所有以 `v111 ` 开头的条目（新乘区、新状态、各张新卡的分支、C141 的四个倒计时值）与原来三张表一样，任何一项为 0 即判失败。

实测（`evidence/v111/balance/verify_p111.json` / `.log`，300000 例）：不一致 0，最大相对误差 1.3e-15；122 张计分卡全部“出现且触发”，
最少的是 C11（触发 47 次、两张同时触发 8 次）与 C86（49 / 10）；首领减益里改变得分次数最少的是 B21（148 次）；计分效果里最少的是 `NoRepeatHand`（148 次）；
`v111` 条目里最少的是 C155 ×4（80 次）。28 张不计分的卡（配置的 `nonSubmitControllerIds` 加 C41）不要求触发。

### 机器人的新行为

| 机制 | 做法 |
| --- | --- |
| 成长卡 | 无上限、按新单位投影，见“成长卡怎么估值”。报价上的追赶值随卡继承 |
| 乘法卡唯一 | 已持有的去重卡（`cfg.shop.uniqueControllerIds`）不估值、不购买、不领取；货架本身也不会再出它 |
| 养成卡免栏位 | 栏位占用一律用 `ControllerRules.OrdinaryUsed(列表, cfg)`；“放不放得下”按“买入后的卡列”判断（新卡在最右），所以第一张养成卡在栏位已满时也能直接买，卖掉免栏位的那张不算腾出位置 |
| 骰面改造 | 货架、赠礼与自选共用 `PlanUpgrade`：按面的改造一次给一颗骰的两个面。镀金（U06）用算式估值而不抽样，其余实测；每店自选至多 2 笔（U06、U08、U03、U04），见“骰面改造与服务” |
| 镀金加权重 | 估值与骰面投影里，新镀金的面权重 +1（上限 5） |
| 牌型与颜色升级 | 价格与上限读会话报价（基础价 + 等级，12 级封顶），估值不变 |
| 玻璃 | 投掷不再碎。实力估计里，提交过的玻璃骰每颗 15% 概率碎掉，本关余下的手牌就没有它；买“脆化”时再按视野内它还活着的时间加权（活着的增益与碎掉后少一颗骰的损失） |
| 钥匙串 / 回心转意 | 每次决策后，若有可用的解锁来源、这一手还不够过关，就逐颗试“把这颗已锁骰放回去”的同一套决策价值：免费解锁提高 8% 以上、钥匙串提高 20% 以上才用。没有投掷次数时等于“把它从提交里撤掉” |
| C137 客串明星 | 关内读真实的明星点数；在商店与关卡预览里点数未知，实力估计每模拟一关随机抽一个点数 |
| C156 绝地反击 | 实力估计按一关的手牌顺序累计得分，与本关目标比较；关内读会话的真实累计分与目标 |
| C91 纹理大师 | 提交顺序多一种构造（按点数排序后高低交错），4 颗以内仍是穷举 |
| 首领减益 | 失效名单、预算与目标照旧读会话的入关预告；`quoteMismatches` 仍应为 0。成长减半由计分模型处理 |

### 20 局冒烟（只说明机器人能跑，不是平衡结论）

`evidence/v111/balance/run_p111_smoke.json` / `.log`，种子 5000–5019，4 线程。现行第 4–24 关目标是临时值（规格 §11），数字见 `docs/specs/v111/W5A_NOTES.md`。

## p1.1.0 的改动与测量

（历史记录。其中“C140、C145 持有开关”“C90”等已随 p1.1.1 移除的卡不再适用。）


- 同名卡照常估值和获得：候选构筑追加一个新实例，与当前构筑计算同样的实力对数增益；不跳过已持有卡、不替换、不抵扣。满栏时仍只考虑卖掉最弱两张之一，按实例出售。
- 经济加成改为整套构筑“添加 / 移除前后之差”；C140、C145 持有开关算一次，赠礼件数、空栏与永久骰数等上限参与估值。每张成长卡、颜色状态各自保留；多个 C41 按实例做最多两轮局部调序搜索。
- C53 每个真实实例独立抽倍率，模仿复用目标实例的同一次抽取。冻结对拍传入每个 owner 的结果；规划期望按独立 owner 相乘，同 owner 的 k 个来源使用 E[X^k]。另有 3 个构筑枚举 891 个冻结结果，核对期望值。
- 首领商店先处理 `LOOT`，首件或折现后才买其他商品、领赠礼、刷新、研习和离店；L4/L6 余件继续按增益领取，可不足 3 件。腾卡牌栏可先卖后领，不要求卖道具拿满。
- 出售后的候选价格通过克隆的真实会话重新报价，涵盖卖掉 C98 后折扣减少及 C51 成长。当前店购买的卡在机器人估值中最多按实付价回收；实际结算仍完全由游戏会话决定，C98 的正式回收上限补丁需由协调者合并后重跑正式测量。
- 实力缓存键含按顺序排列的实例 ID，避免两张状态相同的同名卡交换后，失效名单或模仿目标不同却命中旧缓存。
- 旧版策略说明仍适用，除上述适配。C41+C53 期望、经济边际值和重复养成投影也有修正，因此 v1.0 基线对比反映规则与机器人适配的合计影响，不能称为纯重复卡因果效应。

正式 300 局由协调者排期，不与 Unity 时序敏感测试并行。现成基线仅只读：`evidence/v10/balance/run_p100_final.json`（p1.0.0、planner、5000–5299、300 局）；不重新生成或覆盖 v10 文件。

```powershell
$sim = "tools/balance_sim/bin/Release/net10.0/BalanceSim.dll"
dotnet $sim run --first 5000 --seeds 300 --threads 4 --out evidence/v11/balance/run_p110_300.json --log evidence/v11/balance/run_p110_300.log
python tools/balance_sim/v10_report_tables.py paired_v11 evidence/v10/balance/run_p100_final.json evidence/v11/balance/run_p110_300.json --out evidence/v11/balance/paired_p100_p110.md
python tools/balance_sim/v10_report_tables.py v11 evidence/v11/balance/run_p110_300.json --out evidence/v11/balance/duplicates_loot_p110.md
```

`paired_v11` 严格按 seed 配对，要求两份记录种子集合相同、非空、完整、无重复、无运行错误或计分/命令诊断失败；缺 seed 时不会悄悄取交集。输出双方通关 / 仅一方通关、胜率差的配对近似区间、到达关数差。
`v11` 输出重复获得、终局副本与 L4/L6 领取分布。原 `paired` 模式保留给 p1.0.0 prepared 对照。

## 机器人怎么玩

- 对局：每次投掷后，对“锁哪些骰、是否提交”做抽样前瞻（最多看两次投掷），目标是尽快凑够本关剩余分数。
  它只看当前可见的骰面，不读取任何随机数状态；规划用自己独立的随机流。
  前瞻里每一次估分都带着真实的提交上下文：这次提交后**留在池里的骰子**、**已投次数**、**剩余投掷**、**本关剩余提交次数**，
  以及 p1.0.0 的**首领减益、失效控制器、本关第几次提交、本关已用牌型、背包、空栏位**。
  `run` 会统计“规划器对自己选定的提交给出的分数”与真实会话结算的分数是否一致（不含错乱乘积），输出在 `planner self-check` 一行；首领关同样计入。
- 商店：对每件商品，用同一批模拟手牌估算“买了之后的关卡得分 ÷ 现在的关卡得分”，按每金币收益排序购买。
  估值同时看平均手和较差的一手（第 25 百分位），所以高方差的卡不会按好运气估价。
  下一关看起来危险时不留钱，安全时为利息留钱；超过利息上限的余钱只要有提升就会花掉。
  买了之后剩下的钱会低于留钱线的商品不做估值（购买规则本来就不会买它，省掉估算时间）。
  估值用的模拟手牌按本关的提交位置轮转（第 1 / 2 / 3 次提交），所以渐入佳境、开门红、移花接木、慢热 / 强弩之末这类“看第几次提交”的效果按整关平均计入。
- 栏位：用本局的 `controllerSlots`（开局 5）。普通栏位用满、至少还剩 3 关时，把“扩充栏位 O08”当作每金币 0.10 收益的商品。
- 栏位已满时换卡：只尝试卖掉“拿掉后损失最小”的两张。p1.0.0 起，总件数到 10 件上限时也按同样的办法换卡（此时不占栏位的卡也可以被换掉）。
  百变模仿的位置：自己持有的构筑和货架上的百变模仿仍然全位置搜索；估其它商品时只试“当前位置”和“紧贴新卡左侧”。

### p1.0.0：关卡周期

- **关卡选择**：读取会话给出的周期面板（`CycleView`）与入关预告（`EntryView`、`EffectiveCapacity`、`InitialRolls`、`InitialSubmissions`）。
  首领关用“带减益、带失效控制器、按预告的预算”估一次实力，再用“没有减益”估一次，两者都记进日志。
  机器人自己用 `ControllerRules + StageRules` 算出的预算若与会话预告不一致，会计数并在 `run` 里报告（应为 0）。
- **高压挑战**：保守实力（每手都按第 25 百分位）≥ 1.3 × 高压目标（= 1.5 × 普通目标）时才接。`run` 报告接受率、接受后的通过率、逐关接受率。
- **首领关对局**：规划器的计分模型带着减益（封印、禁顺、小打小闹、不重样、半吊子、等级归零、褪色、减半、只计点数、成长归零、附魔沉默、失效控制器）；
  预算类减益（投掷、提交、容量、目标）直接读会话里的实际数值。`MustFill`（满员）：只考虑恰好 min(容量, 存活骰子) 颗的提交。`NoItems`（徒手）：只用破咒符。
- **提交顺序**：对“桌面上真实的这一手”，4 颗以内穷举全部顺序；5 颗以上用构造法各试一个候选——按价值把骰子分配到“再计 / 封印”栏位
  （一马当先、压轴好戏、中流砥柱；出头鸟封第 1 位、隔行封印封第 1/3/5/7 位：价值最低的骰子放进被封的位置）、每颗骰子轮流当第一颗（首当其冲、大数开路、排头兵）、
  不断增加的等差三连、红蓝相间（交替排）、泾渭分明（红在左）、对称美学（成对镜像）、顺藤摸瓜（切成若干 +1 递增链）——真正提交前再用两两交换做一次爬山。
  得分相同的顺序里，再按养成偏好挑一个（潜移默化：第一颗放点数大且同点面最多的；点金手：最后一颗放还没镀金的大点；移花接木：好面在前、差面在后）。
  **前瞻里抽样出来的未来手牌**只用构造法（不穷举，第一颗只试点数最大、贡献最大、以及首当其冲时最大的红 / 蓝骰）：穷举会让带顺序卡的构筑慢一个数量级。
  只有再计 / 封印栏位效应的构筑（没有上述“图案”卡）始终是精确分配。

### p1.1.2：首领减益重做（W5a）

规则见 [V1.1.2 RULES_DELTA](../../docs/specs/v112/RULES_DELTA.md)。上一节里“禁顺、只计点数、成长归零、`MustFill`、按位置失效”等已退役，以本节为准。

- **计分**：快速计分加了出头鸟（点数最大的最左一颗）、削级（等级低 `amount` 级）、凡人（每个来源大于 1 的因子按 1 + (f − 1) / 2，次方因子整体减半一次，错乱乘积的期望与冻结结果都按来源减半）、
  釜底抽薪（逐骰加值按来源各自向下取整减半；对穿肠、有钱真好、有也不交、稳稳分数各为一条、整条减半；整手基础分卡与基础分成长卡按来源减半；基础分附魔 15 → 7）、
  乾坤颠倒（`Build.From` 把每颗骰子的面点换成 7 − x，提交与留池一致；对面点数、六面和、单点、概率仍按印刷点数）。`verify` 20 万次零差异，五个新效果都有生效样本。
- **缴械、万籁俱寂（每手随机 1 件失效）**：关内读“本关 ∪ 本手”的失效名单；容量与提交次数只看本关名单（入关时已定），投掷次数看两者。
  关外估值（预览、商店、减益实验）对每张存活的卡各估一次“它每手都失效”的实力，取平均；容量与提交次数固定为不失效时的值，投掷次数按失效后重算。
- **过路费**：实战里规划器只计钱包付得起的投掷次数（`min(剩余投掷, 金币 ÷ 2)`）。估值时每个模拟关卡从当前钱包开始，每手可投次数 = 1 + 剩余金币 ÷ 2，投掷后扣钱。
  商店：下一关是过路费首领时，至少留 2 ×（每手投掷 − 1）× 提交次数 = 12 金（照应对提示“首领前留够金币”）。
- **独木桥（第二版，`BestHandOnly`，2026-11-29）**：本关得分取单手最高分。实战里规划器的“还差”是整个目标（`needed = target`，不减本关得分），因为每一手只能单独过关。
  估值时，模拟关卡内 C156 读到的本关得分是目前最高的一手；整关实力按“n 手里最好的一手”算：平均 = 以抽样手牌为分布的 n 手最大值期望（顺序统计量），
  保守 = 分位 0.25^(1/n) 处的那一手（n 手最大值的 25 分位）。与累加规则的“平均手 × n、25 分位手 × n”对应。第一版（每手颗数递减）已退役。
- **减益实验**：每关量的是“窗口包含本周期的减益”（终局量终局池）；不再有调序变体（`labOrdered` 恒空）。全矩阵候选用 `v112_candidates.py matrix` 生成。
- **输出**：每个 JSON 输出和日志首行都带配置文件的 SHA-256（`configSha256`，遗留问题 L9）。

### p1.0.0：道具

| 道具 | 何时用 |
| --- | --- |
| I08 破咒符 | 首领关首掷前：减益让构筑的实力（按 √(平均 × 保守)，目标倍率也算进去）下降 ≥ 25% 且保守实力 < 2 × 目标；或减益是削级而构筑有牌型等级 |
| I07 增加投掷 / I02 临时骰子 | 首掷前使用，除非本关已经很安全（保守实力 ≥ 2 × 目标）。p0.9.0 是到手就用（那时只在危险时才买）；现在道具会从战利品、百宝袋、杂货郎免费到手，安全关不再浪费 |
| I06 增加提交 | 本关看起来过不去（保守实力 < 目标）时首掷前就用；否则留到“本关最后一次提交、而这一手还不够过关”时才用 |
| 背包满 | 持有百宝袋 / 杂货郎而背包已满时，首掷前按 I07、I02、I06 的顺序用掉一个腾位置 |
| I12 扩容符 | 首掷前：存活骰子多于容量、多一格能让估算实力提高 ≥ 10%、且保守实力 < 2 × 目标 |
| I10 / I01 浪潮 | 提交前：这一手用了浪潮分数 ≥ 1.25 倍，且这一手本身还不够过关 |
| I11 点金笔 | 提交前：给顺序里第一颗骰子镀金（顺序无所谓时先把点数最大的未镀金骰子换到第一位） |
| I09 灵光一闪 | 提交前，这一手本身不够过关，并且：翻倍后够过关，或是本关最后一次提交，或本关偏险（保守实力 < 1.3 × 目标）而这一手不低于平常一手的 70% |
| I13 钥匙串（p1.1.1） | 不走 `UseItem`，走 `UnlockDie`：见“p1.1.1 的改动与测量”里的“钥匙串 / 回心转意”。每用一次计入 `itemsUsed`（物尽其用也这样算） |
| I03 / I04 / I05 | 不使用 |

商店里：下一关保守实力 < 目标时按顺序买 I06、I09、I07、I02、I12、I13（应急，沿用旧逻辑并加入新道具；下一关是“徒手”首领时不买；钥匙串已有一把时不再买）。
p1.1.1：另外，金币超过计息上限、背包有空位、还没有钥匙串时，买一把货架上的钥匙串（这笔钱本来不生利息）。
首领对策每家店至多一次：下一关就是首领、减益让实力下降 ≥ 25% 且保守实力 < 1.5 × 目标时买货架上的 I08；否则见“贿赂首领”。

### p1.0.0：赠礼组（首领战利品、杂货郎、铁匠铺）

赠礼组里的每个报价与货架商品用同一套估值（成长投影后的实力对数增益 + 经济加成），价格为 0，先于付费购买处理。

- 控制器：栏位满时与购买一样，按“卖掉最不重要的两张之一”估值并先卖后领。
- 牌型精研：按 +2 级（不超过上限）估值。特制骰子：与新骰相同。骰面改造：见下表的目标面。
- 道具：按“这个道具对机器人值多少金币” × 0.04：I06 3、I09 3、I07 2.5、I11 2.5、I02 2（骰子未满时）、I12 2（永久骰多于容量时，否则 0.5）、
  I08 4（即将面对的减益让实力下降 ≥ 25% 时，否则 1）、I10 / I01 1、I13 2（已有一把时 0.5）、I03 / I04 / I05 0。
- 折现：+5 金币折成 5 × 0.04 = 0.20（下一关危险时 5 × 0.012 = 0.06，此时金币不如实力要紧）。可拿的几件加起来不如折现、或没有一件有用时拿金币。
- 杂货郎 / 铁匠铺的三选一没有折现：拿增益最高且为正的那一件。

### p1.0.0：骰面改造与服务

| 商品 | 机器人的做法 |
| --- | --- |
| U03 / U04 染色 | 最早的一颗有合法面的骰子，逐面单独试，再把最好的两个面一起试，取实测增益高的（p1.1.1：一次可改同一颗骰的两个面） |
| U06 黄金电镀 | p1.1.1 改为**算式估值**（不抽样，不受 0.06 噪声门槛限制，下限 0.01）：选“掷出黄金面的概率上升最多”的那颗骰子的两个最大点非金面（小点数构筑取最小点）。增益 = ln(1 + q × ΔP × 0.5 ÷ (1 + Ā)) + C89 来源数 × q × ΔP × ln 1.3；q = 每手提交骰数 ÷ 骰子数，ΔP 含新镀金面权重 +1，Ā = 机器人模拟手牌的平均加成合计 |
| U08 精雕 / U09 削点 | 最早的一颗有合法面的骰子：点数最低的面和最高的面各试一次，再两面一起试，取实测增益高的 |
| U10 配重 | 同一颗骰子：最值钱的面（点数 × 黄金）和这颗骰子最常见点数的面，再两面一起试 |
| U11 镜像 | 同一颗骰子：对面不同的面里点数最高的和最低的（只能选一个源面） |
| U05 脆化 | p1.1.1：不带面 ID。最早的一颗非玻璃永久骰（至少还有另一颗永久骰）。估值 = 存活比例 × “它是玻璃”的实测增益 + (1 − 存活比例) × “少了这颗骰”的实测增益；存活比例 = 视野内它被提交 n 次、每次 15% 碎裂的平均存活时间 (1 − 0.85ⁿ) ÷ (0.15 n) |
| 自选改造（p1.1.1） | 每店至多 2 笔、比货架贵 1 金。只考虑 U06、U08、U03、U04 四种，估值与目标同上；与货架商品一起按每金币收益排序。日志里标成 `U06@self` 这样 |
| U01 / U02 / U07 | 不购买 |
| O09 贿赂首领 | 减益让实力下降 ≥ 30% 且下一关就是首领且保守实力 < 1.5 × 目标；或下降 ≥ 50%（首领还隔一两关也买）。每家店至多一次，不看利息储备 |
| O10 理财顾问 | 按利滚利的算法估值：每关多 2 金币利息 × 0.04 × min(10, 剩余关数) × 0.6；钱包没到新上限时按差额折算，宽裕时按全额 |
| O11 附魔台 | 固定估值 0.14（各附魔的权重 × 效果），栏位已满时 +0.11（抽到不占栏位）；至少持有 3 件控制器才买 |
| O05 / O08 | 沿用 |

单个骰面的改造对实力的影响通常只有百分之一二，低于机器人的噪声门槛（0.06），所以它只在某张卡让这个面变得要紧时才付钱买；免费的赠礼则只要增益为正就拿。
p1.1.1 的镀金是例外：它的增益是算出来的，所以只要每金币收益够（或金币已超过计息上限），机器人就会买。20 局冒烟里平均每局 9 笔左右骰面改造，其中约三分之二是自选镀金。

### 成长卡怎么估值

p1.1.5 的三种新成长类别（牌型倍率、条件加成、C135）与 C60 的“卡牌改骰面”成长见“p1.1.5 的改动与测量 / 机器人”的表；下表是原有的 16 张。

p1.1.1（规格 §5）：成长卡的牌面值 = 配置起步值 + 追赶值 + 事件累计，三者都是整数（加成与乘法卡是百分单位，基础分卡是整数分），**没有上限**。
货架或战利品报价上的卡带着追赶值，估值时原样继承（`WithController`）；事件累计从 0 开始。
商店估值时，对构筑里的每张成长卡（已有的和候选的一视同仁）先把事件累计推到

> growth′ = 当前事件累计 + 每关事件数 × 每次事件的增量 × 视野，视野 = min(剩余关数, 6)；下一关看起来危险时取 2

再算实力（`Runner.ProjectedGrowth`）。既然没有上限，视野就是唯一的刹车：视野取 6 关意味着后期才买的成长卡不会按“养到通关”估值。
每关事件数用机器人看得到的量估（S = 最近各关平均用掉的提交次数）：

| 卡 | 类别，起步 / 每次 | 每关事件数 |
| --- | --- | --- |
| C55 积少成多 | 基础分，+12 / +3 | S |
| C56 深蓝 | 加成，+1 / +0.4 | S × 模拟手牌里“没有红面”的提交占比 |
| C57 红火 | 加成，+1 / +0.8 | S × 模拟手牌里“红组 ≥ 3”的提交占比 |
| C58 老当益壮 | 乘法，×1.25 / +0.15 | 1 |
| C59 余勇可贾 | 基础分，+12 / +6 | 最近各关平均剩余的提交次数 |
| C60 千锤百炼 | 加成，+1 / +0.5 | 最近各店平均的骰面改造**笔数**（货架、自选、赠礼、战利品；双面算一笔） |
| C61 学无止境 | 加成，+1 / +0.5 | 最近各店平均购买的牌型 / 颜色等级数 |
| C62 熟能生巧 | 基础分，+12 / +1 | 模拟手牌的平均投掷次数 × S |
| C51 人员流动 | 加成，+1 / +0.8 | min(1, 最近各店平均卖出的卡牌数)（每店只算第一次） |
| C125 抛光匠 | 乘法，×1.25 / +0.2 | 已过各关里“本关刷新了本局最高单手”的占比（先验 0.7） |
| C129 屠龙者 | 加成，+1 / +2.5 | 视野内的首领关数 ÷ 视野（终局首领不算，它之后没有关卡） |
| C132 高压锅 | 加成，+1 / +2.5 | 视野内的高压关数 × 机器人自己到目前为止的高压接受率 ÷ 视野 |
| C134 物尽其用 | 加成，+1 / +0.4 | 最近各关平均使用的道具数（钥匙串每用一次算一次） |
| C100 祭坛 | 乘法，×1.25 / 每金 +0.15 | 0（机器人不买它、不喂它） |
| C54 连庄 | 乘法，×1.25 / +0.1 | 不用线性外推：按 N = 视野 × S 次提交迭代 g ← p·(g + 10) + (1 − p)·⌊g ÷ 2⌋，p = 相邻两手主牌型相同的概率（换牌型只把已长出的部分减半） |
| C141 昙花一现 | 加成，+4，每过一关 −1 | 反向：按视野内各关加成的算术平均估值（消失之后按 0），平均低于 +1 时当作没有这张卡 |

“最近各关”的量与一个相当于三关的先验值混合，避免开局几关的偶然值。判断“下一关危不危险”仍用当前真实成长值。
首领减益“返璞归真”（成长减半）由快速计分按规则读半值，不需要估值层另外处理。
`run` 在每个首领关前另记一次“去掉这张成长卡之后的实力 ÷ 带着它的实力”（`growthShare`，BX-17 用）。

### 骰面养成卡怎么估值（p1.0.0）

持有（或正在考虑）这些卡时，先把骰子改成“视野之后大概会变成的样子”，再估实力。N = 视野 × S，D = 每次提交的骰子数，都取自机器人自己的模拟手牌。

| 卡 | 投影 |
| --- | --- |
| C120 拔苗助长 / C121 大事化小 | 精确（p1.1.1）：每关每颗永久骰还能变的最小三个面各 +1 / 最大三个面各 −1 |
| C117 点金手 | 1.2 N 个面镀金（首末两颗，每次提交两个面，已镀的会重复），各骰轮流、先镀点数大的；镀金同时权重 +1 |
| C118 表里同色 | 提交骰里某种颜色 ≥ 60% 时：颜色不同的对面成对染成该色，至多 0.5 N D 对；否则不投影 |
| C119 潜移默化 | 2 N 个面（p1.1.1：首末两颗各改两个面）变成该骰的最大点（小点数构筑取最小点），一颗一颗来 |
| C122 见五成群 | 0.6 N D 个面直接变成 5 点（p1.1.1），先改离 5 最远的，各骰轮流 |
| C123 二三其德 | 0.6 N D 个面：1 点 +1；4–6 点 −2 但不低于 3（p1.1.1） |
| C124 灌铅 | 0.8 N D 步，每步给该骰最值钱的面权重 +2（到上限为止） |
| C126 养精蓄锐 | 0.8 N × 每次提交的留池骰数 步，每步给最小的面 +2 |
| C127 移花接木 | 0.5 N 次（p1.1.1：每手两颗以上就触发），把全场最好的面复制到另一颗骰子最差的面上；复制出的新黄金面权重 +1 |
| C115 无心插柳 | p1.1.1 改为投影：每关给一个面镀金、给一个面 +1 点（规则是三个面从镀金 / 染红 / 染蓝 / 精雕里随机） |

C125 抛光匠在 p1.1.1 换了机制（乘法成长卡），不再出现在这张表里。

这是近似：真实的变化取决于每一手掷出什么。`cards` 里的 `@s6 / @s12` 行是用规划器实际打 6 / 12 关、按真实计分器给出的骰面变更一步步改骰子得到的，可以对照。

### 经济卡与生成卡怎么估值

不计分的卡按“等价金币”折成收益：1 金币 = 0.04（机器人平时的每金币购买门槛）× 还能生效的关数（封顶）× 折扣。B = 之后还有商店的首领关数，R = 剩余关数。

| 卡 | 估值 |
| --- | --- |
| C01 存钱罐 / C52 成长基金 / C43 牌型提升 | 沿用 v0.8 |
| C95 铁饭碗 | 每关 3 金币 |
| C96 利滚利 | 每关 (钱包 − 计息上限) ÷ 5，0–5；机器人处于“宽裕”状态时至少按 2.5 计。持有后它的留钱上限同步提高 |
| C97 以战养战 | 每关 3 × min(2, S × 模拟手牌里单手 ≥ 下一关目标一半的占比) |
| C98 砍价高手 | 每关 1 × 最近各店平均购买的控制器与骰面改造件数 |
| C99 聚宝盆 | 最近各店平均卖出的控制器件数 × 剩余关数 × min(剩余关数, 6) ÷ 2（整段剩余流程的合计） |
| C110 百宝袋 | 每关 1.4 金币（随机一个道具对机器人的平均价值） |
| C111 杂货郎 | 每家店 2.5 金币（三选一里最好的道具） |
| C112 滥竽充数 | 每个它还能填上的空栏位 2 金币 |
| C113 铁匠铺 | 每家店 1.5 金币 |
| C114 点化 | 每个首领 0.15（一个随机附魔的估值）× 0.6 |
| C115 无心插柳 | p1.1.1：不再用固定加成，改由骰面投影估值（见上表） |
| C154 回心转意（p1.1.1） | 每关 1 金币（相当于每关一次钥匙串）；多张或被模仿只算一份 |
| C116 招兵买马 | 每个首领 4 金币，以永久骰的剩余空位为限 |
| C133 赏金猎人 | 每个首领 5 金币 + 每个高压关 3 金币 × 接受率 |
| C140 回收大王 | 每卖一张控制器 2 金币 |
| C131 替罪羊 | ln(不带减益的实力 ÷ 带着即将面对的减益的实力) 的一半 |
| C130 逆流而上 | 估值场合不是首领关时加 ln 3 的一半（三关里一关生效，但那一关最难） |
| C138 一掷千金 | 实力照常估，再减去“每次提交 2 金币”的开销（读配置的 `goldCost`） |
| C136 雇佣兵 | 不用加成：估实力时直接多放一颗临时骰（关卡开始时它会来） |

C128 吹玻璃、C145 防碎膜已随 p1.1.1 移除。

## `run` 的输出（JSON）

顶层：`config`、`configPath`、`difficulty`（p1.1.5）、`grant`（p1.1.5）、`bot`、`firstSeed`、`seeds`、`runs`、`errors`、`wins`、`plannerSelfCheck {predicted, mispredicted}`、
`rejectedOptionalCommands`（会话拒绝的可选命令数，应为 0）、`rejectedShopCommands` 与 `shopRejections`（全部商店拒绝，含强制命令和失败局，应为 0）、`quoteMismatches`（会话预告的预算与规则不一致的次数，应为 0）、`summary`、下列各表，以及 `logs`（逐局逐关的原始记录）。

| 字段 | 内容 |
| --- | --- |
| `summary` | `winRatePct`、`deathsByStage`、`deathShareByBlockPct`、`deathsByStageKind`、`lastStagePowerOverTargetMedian`（最后一关，终局减益生效前）、`lastStagePowerOverTargetWithModifierMedian`、`clearPctByStage`、`difficulty`（p1.1.5）、`targets`（这一档的 24 个普通目标）、`stageKinds`、`riskTargetFactor` |
| `stages[]` | 逐关：`kind`、`target`、`reach`、`clear`、`subs`、`overkill`、`power` / `safePower`（入关时的估算 ÷ 实际目标）、`powerRaw` / `safePowerRaw`（不带减益 ÷ 普通目标）、金币收支、`ctrl`、`slots`、`dice`、`risk`（接高压的比例） |
| `stageKinds[]` | 普通 / 高压 / 首领：到达数、通过数、通过率 |
| `pressure` | `offered`、`accepted`、`acceptedPct`、`clearedWhenAcceptedPct`、`clearedWhenDeclinedPct`、`byStage[]` |
| `bossModifiers[]` | 每个减益：`id`、`name`、`tier`、`effects`、`faced`（遇到次数）、`lifted`（被替罪羊 / 破咒符解除）、`cleared`、`clearPct`、`powerOverTarget`（带减益的估算 ÷ 目标，中位）、`rawPowerOverTarget`、`lossPct`（减益夺走的实力占比，中位） |
| `loot[]` | 每种战利品：`offered`、`tookOffers`、`tookGold`、`tookNothing`、`picks {内容: 次数}`，另有 `decisions`、`picksTaken` / `picksAvailable`、`pickCountHistogram`（每店领取 0/1/2/3 件，0 含折现） |
| `duplicates` | `shelf` / `loot`：重复获得次数、全部卡牌获得次数、比例；`atDeath` / `atWin`：局数、终局总张数、额外副本数、含重复的局数及直方图；`cards[]` 按重复获得次数排序，含各卡来源次数、胜/负终局张数及同名最多张数 |
| `gifts` | 杂货郎 / 铁匠铺赠礼里拿走的内容与次数 |
| `itemsUsedPerRun` | 每局使用各道具的次数 |
| `cards[]` | 全部控制器（p1.1.5 为 153 张）：`shownPerRun`（货架出现）、`perRun`（购买）、`buyPctOfShown`、`lootPerRun`（战利品领取）、`grantedPerRun`（滥竽充数给的）、`avgStage`、`finalPct`、`winPct` |
| `items[]` | 兼容旧版的购买表（控制器之外的商品，以及买过的控制器） |

`logs[].stages[]` 的新字段：`kind`、`riskOffered`、`targetBase`、`powerRaw` / `safeRaw`、`powerMod` / `safeMod` / `targetMod`、`modifier`、`nullifiedBy`、
`lootKind`、`lootOffered`、`lootTaken`、`lootDecision`、`lootPicks`、`lootPicksAvailable`、`duplicateBought`、`duplicateLoot`、`gifts`、`offered`、`granted`、`items`、`itemsUsed`。`pig` 现在是“本关内金币的净变化”（含过路费、苛税、一掷千金的支出）。

### p1.1.1 新增的输出（校准与 BX 检查用）

顶层 `v111`：

| 字段 | 内容 |
| --- | --- |
| `secondsPerRun`、`reachedByStage[]` | 平均每局耗时；到达第 1..24 关的局数 |
| `blocks[]` | 每四关一段，对“进入过的关”取中位数：`powerOverTargetMedian`（平均手 × 提交次数 ÷ 目标）、`safeOverTargetMedian`、`handMeanOverTargetMedian`（一手平均 ÷ 目标）、`handP25OverTargetMedian`、`bestHandOverTargetMedian`（已过关的最高真实单手 ÷ 目标） |
| `dieUpgrades` | BX-14：每局改造笔数（货架 / 自选 / 免费）、镀金笔数与面数、花费、各改造次数、有自选改造的商店占比、末关入关时黄金面数的中位数 |
| `unlocks` | 每局免费解锁（C154）与钥匙串解锁次数、至少解锁过一次的局数、每局碎掉的玻璃骰数 |
| `firstShelfByCycle[]` | BX-10：按商店周期，初始货架的卡牌数、带附魔占比、买得起占比、带附魔里买得起的占比、平均价、进店平均金币。**包含第 1、2 周期那张不抽附魔的低价保底卡**，与规格的“随机报价带附魔概率”口径不同 |
| `growthShares[]` | BX-17：每张成长卡在首领关前“去掉它之后的实力 ÷ 带着它的实力”的中位数、最小值、样本数 |
| `cultivation[]` | BX-06：终局仍持有的养成卡，改面计数与持有关数的中位数（逐关数据在 `logs`） |
| `highestHandMedian`、`highestHandMax` | 每局最高单手（真实结算分）的中位数与最大值 |

`logs[]` 每局新增：`failStage`（0 = 通关）、`failKind`（普通 / 高压 / 首领）、`finalBuild[]`（终局的卡牌快照）、`unlocksFree`、`unlocksKey`、`highestHand`。

`logs[].stages[]` 每关新增：

| 字段 | 内容 |
| --- | --- |
| `handMean`、`handP25`、`subsBudget` | 入关时的实力估计拆成“一手平均”“第 25 百分位的一手”与估计时用的提交次数（`power` = `handMean` × `subsBudget`，`safe` = `handP25` × `subsBudget`）。首领关是带减益、按会话预告的预算估的 |
| `handMeanOverTarget`、`handP25OverTarget` | 上面两个数 ÷ 本关实际目标 `target`（接了高压是 ×1.5 的目标，首领带 `TargetPercent`） |
| `bestHand` | 本关最高的真实单手得分；`score` 是本关总分，`subsUsed` 是用了几手，`cleared` 是否过关（原有字段） |
| `build[]` | 入关时的卡牌，按卡列顺序：`instanceId`、`id`、`enchant`、`position`、`growth`（事件累计）、`catchup`（追赶值）、`value`（成长卡牌面值；加成与乘法为百分单位，基础分为整数分）、`growthKind`、`star`（C137 明星点数，入关前为 0）、`cultivated`（养成改面计数）、`slotFree`（不占普通栏位） |
| `handLevels`、`colorLevels` | 大于 0 的牌型与颜色等级；金币是原有的 `goldStart` |
| `permanentDice`、`goldFaces`、`glassDice` | 永久骰数、其中的黄金面数、玻璃骰数 |
| `growthShare` | 仅首领关：`实例:卡号 → 去掉它之后的实力 ÷ 带着它的实力`（不带减益、平均实力；每张成长卡多一次实力估计） |
| `shelf[]`、`shelfGold`、`shopCycle` | 本关之后那家店的初始货架（进店时、领战利品之前）：每张卡的 `id`、`enchant`、`price`、`affordable`、`unique`；进店金币；商店周期 |
| `upgrades[]` | 本关之后那家店的每笔骰面改造：`id`、`via`（shelf / self / free）、`faces`、`price` |
| `unlocksFree`、`unlocksKey`、`glassBroken`、`recordBroken` | 本关的免费解锁数、钥匙串解锁数、碎掉的玻璃骰数、本关是否刷新了本局最高单手 |

`calibrate.py summary` 会把 `blocks` 一类的数字从 `logs` 里重算一遍并打印（不依赖顶层 `v111`，所以多份 `run` 也能各自汇总）。
`trace` 录下的命令多了 `upgradeId` 与 `targetFaceIds` 两个字段（自选改造、双面改造用）；`tools/replay_v11.py` 与游戏内回放是否认识它们不在本包范围内，没有验证。

重复获得按 Buy 接受前的实际持有判断（若先卖掉唯一同名卡再买，不算重复）；额外副本 = 各定义 max(持有张数 − 1, 0) 的总和，C41 自身算自己的定义。
`logs[].finalCopies` 取死亡 / 通关时仍存活的实际实例，涵盖关内摧毁；旧 `cards.finalPct` / `winPct` 为末关入场快照，保留历史口径，勿混用。
模拟异常局仍保留在 `logs` 中供诊断；正常结束的局（死亡或通关）参与常规平衡汇总。`errors` 或计分/预告/命令诊断非 0 时 run 返回非零。
trace 还将导出的命令头部送回真实会话重放一次，报告接受数与战利品首选 / 后续领取数；这是离线重放，未代替打包游戏截图检查。

## 已知局限（解读数据时必须考虑）

1. 机器人不会经营“养成型”控制器。v0.6 的 C07、C15、C26、C36、C37、C38、C43 它只按当下收益估值；p1.0.0 的骰面养成卡按上面的投影估值，
   但它在对局里只做一件事来配合：得分相同时挑一个更利于养成的提交顺序。它不会为了养成多提交、换打法或专门留骰。成型后的强度在 `scen` 里单独测量。
2. 机器人不使用：光滑 / 粗糙 / 随机变形骰面，遥控骰子、大数多来、小数多来，以及道具槽、折扣、免费刷新、增加道具、删除骰子等服务。
   达标后它立刻结束本关，不会为了成长或养成而多提交。
3. 机器人胜率不是玩家胜率。它适合比较两套数值的相对差异和曲线形状，不能直接当作“玩家有百分之多少能通关”。
4. p0.9.0 起的盲区：
   - **C100 祭坛永远不买**（若因故持有，会把它排到最右，不摧毁任何卡）。它的强度只在 `cards` 里按假定成长值列出。
   - 成长卡只在商店估值时被“预支”成长；对局里的手牌策略不会为了成长去改打法
     （不会为深蓝刻意交全蓝、为红火凑红组、为熟能生巧多投、为连庄维持同一主牌型、为余勇可贾省提交）。
   - 依赖它不会做的操作的卡被低估或永远不触发：C91 纹理大师（不买光滑 / 粗糙面）、C103 精兵简政（不删骰子）、
     C92 纯色主义与 C93 始终如一（不会刻意把一颗骰子做成同色 / 同点）、C90 玻璃心（很少买玻璃骰）、C60 千锤百炼（买骰面改造少）。
   - 前瞻最多看两次投掷：有“再给一次”、投掷附魔或“再来三次”而剩余投掷 ≥ 3 时，对“孤注一掷 / 越挫越勇”只是近似。
   - 栏位已满时只试两张“最不重要”的卡作为被换下的对象。
   - 实力估计里“只在某一次提交生效”的卡（C68、C102、C153、C127、C150 的后几手）计入平均实力，但基本不进入“较差一手”的估计。
5. p1.0.0 新增的盲区：
   - **首领减益只影响当关的打法，不影响长期构筑**。机器人不会因为“本周期的首领封红”而提前避开红色构筑；它只在下一关就是首领且看起来过不去时，
     才按带减益的实力给商品估值，其余时候用贿赂首领 / 破咒符 / 替罪羊这三样对策。
   - **会话类减益里的长期代价没有进入打法**：削级（每次提交主牌型永久 −1 级）、苛税（每颗提交骰 1 金币）、停滞、白干、过路费。
     机器人不会为了少降级 / 少交税而少提交或换牌型，只有削级会触发破咒符。
   - **提交顺序是近似搜索**：5 颗以上不是穷举，构造法 + 爬山可能漏掉多张顺序卡叠加时的最优排法；前瞻阶段（决定锁哪些骰）用的是不带爬山的估值，对顺序卡略偏保守。
   - **高压挑战只看实力余量**，不看金币需求、高压锅 / 赏金猎人的收益，也不为屠龙者、高压锅刻意保留构筑。
   - **道具**：I09 不会留给最强的一手，只按上面的条件用；机器人不为囤积居奇刻意留道具；
     不买道具槽，所以百宝袋 / 杂货郎的道具常因背包满而拿不到（它会用掉一个腾位置）。
   - **金币类卡**：一掷千金、富甲一方、有钱真好按“估值那一刻的钱包”计入，机器人不会为它们调整花钱节奏。
   - **吹玻璃 / 玻璃流**：只有“下一颗变玻璃”的即时收益和一个固定折扣，没有模拟骰子逐关碎掉的过程。
   - **滥竽充数、点化、无心插柳、附魔台**的随机结果只有固定估值；机器人不会因为栏位空着就多买滥竽充数。
   - 单面的骰面改造（U08–U11）低于噪声门槛，很少被购买；多次购买才成型的骰面路线它走不出来。
   - `cards` 的 `@s6 / @s12` 行不模拟金币、成长值、玻璃碎裂与随机的关末效果；每关固定打满 3 手（真实对局里机器人平均只用 2 手左右，养成更慢）。
6. `ConfigValidationRelaxed.cs` 取代了游戏里钉死数值的 `Validate()`，只在模拟器里生效；p1.0.0 起它也提供 `Modifier`、`Loot`、`ModifierEffects`，
   并检查周期结构、首领池、战利品种类与目标的整除性。p1.1.1 起还检查：普通目标为偶数、高压目标恰为普通的 3/2、去重名单与追赶步长等新字段存在。
   p1.1.5：牌型表 14 行、最后一行是散点；目标只在 `difficulties` 里，按 `ValidateDifficulties` 的规则检查（见“关卡目标候选与校准”），并照抄 `Difficulty` / `StageNormalTarget` / `StageRiskTarget` 三个访问器。
7. p1.1.1 新增的盲区。**会让实力被低估的**：
   - 成长卡只按 6 关视野估值、打法不配合（不为深蓝交全蓝、不为连庄保牌型、不为抛光匠冲高分、达标就结束本关），真实玩家养得更快更久。
   - 骰面培养只用了四种自选改造，其中只有镀金是按算式稳定购买的；染色、精雕仍受噪声门槛限制，配重、镜像、削点不进自选。它不会围绕某个牌型把整套骰面改成型。
   - 牌型与颜色升级只在实测增益过噪声门槛时买，不会有计划地把一个牌型升到 12 级。
   - 规划器的前瞻不知道“已锁的骰子可以解锁”；钥匙串只在金币富余或下一关危险时才买，解锁只在事后比较时用，冒烟里很少发生。
   - C137 在商店里按随机点数估值，不会因为“这一关的明星是几点”而换打法之外的构筑；C156 在估值时每关只按手牌顺序累计，不会故意压低前几手。
   - 不买祭坛；不使用 U01 / U02 / U07、I03 / I04 / I05；养成卡免栏位只影响“放不放得下”，机器人不会为了它调整卡列顺序。
   - 高压挑战仍只看实力余量；首领减益仍只影响当关打法。
   **会让实力被高估的**：
   - 成长与骰面投影用的是平均速率，没有方差；C54 的投影用“相邻两手同牌型”的独立概率，实际换牌型往往成串出现。
   - 镀金的算式假设黄金面的收益与其它加成相加、且每颗骰被提交的概率相同；没有扣除“权重变大后别的面更少出现”的影响（对顺子、杂牌这类需要多种点数的构筑偏乐观）。
   - 玻璃骰碎掉之后“这一局永远少一颗骰”的长期损失，只在购买脆化时按视野加权计入，入关实力估计不含（它只模拟本关之内的碎裂）。
   - 入关实力估计是“每手都按最高分打”的手牌 × 提交次数；真实对局里机器人达标即停，所以 `score ÷ target` 远低于 `power ÷ target`，这不是误差，但读数时要分清。
   **方向不定的**：
   - 实力估计每次只抽 32 手；后期构筑的单手分布很宽，单个种子的 `power` 噪声不小，校准应看中位数与分位数。
   - 裸装起手：规划器“每手打最高分”的平均手约 166–171 分（`cards` / `scen` 各一次小样本），精确动态规划的最优是 184.6（`opening_dp.py`），即机器人的起手打法约为最优的九成；
     20 局冒烟里第 1 关过关 19 局。样本都小，只能说明量级。

8. p1.1.5 新增的盲区：
   - 对局里的打法仍然只求这一手得分最高（达标即停），不会为了新成长卡多交、换牌型或刻意交全不同点数 / 顺子 / 恰好两颗；成长只在商店估值时按模拟手牌的占比预支。
   - C102 背水一战按“已过各关用到最后一次提交的占比”估成长，机器人过关即停，这个占比偏低；C153 每关 1 次是准确的。
   - C161 的“每次提交里其他会成长的卡数”与 C60 的“卡牌改骰面时点”都是声明的估计（见上面的表），不是测量；C60 的估计不管骰面改完没有，后期偏高。
   - 候选成长卡的触发占比按起步值的构筑测一次，长大以后的卡对打法的拉力更大，这一点被低估。
   - 不为囤积居奇（C135）刻意留道具；它的成长按机器人自己用道具的频率估。

## 裸起手精确动态规划（`opening_dp.py`，V1.1.1）

独立的 Python 脚本，不依赖上面的 C# 模拟器。它只覆盖“没有任何卡的起手”：5 颗标准骰（1、4 点红面），每手最多 3 投、锁定不可逆、
提交已锁定的骰子，0 级牌型，无控制器 / 道具 / 骰面改造。用精确分数求每手期望分最大的策略，再导出最终手牌分布。

    python tools/balance_sim/opening_dp.py --rules p111 --targets 160,320,500
    python tools/balance_sim/opening_dp.py --rules p110 --targets 300,600,1000 --json
    python tools/balance_sim/opening_dp.py --rules p111 --blue 1.5 --red 2 --red-group 1,2,3,4.5   # 自定义倍率

输出：最优打法每手期望分；最终手牌占比（全蓝 / 全红 / 仅红组收益 / 没有任何颜色收益 四项互斥、合计 100%，红组 3 颗以上、含顺子、没交满另计）；
“不看颜色的玩家”（按关闭颜色的规则求最优，再用真实规则计分）的期望分、占最优的百分比及平局取法造成的范围；三手独立累计 ≥ 目标的概率。
各指标的精确口径见脚本 docstring。三手达标假设每手都用同一个“期望分最大”策略，不是按目标调整的最优策略，所以“不看颜色”在低目标上可能略高于“最优”。
测试：`python -m unittest tests.test_opening_dp -v`（含 BX-03 门槛断言）。
