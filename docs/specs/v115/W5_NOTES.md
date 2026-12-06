# V1.1.5 W5 平衡模拟器跟随 p1.1.5：说明

交接包：[briefs/W5_SIMULATOR.md](briefs/W5_SIMULATOR.md)。规则依据（按优先顺序）：游戏代码（`DicePrototype/Assets/Game/Core/Rules/ScoreCalculator.cs`、`ScoreExplanation.cs`、
`ControllerRules.cs`、`Core/Session/*.cs`），其次 [RULES_DELTA.md](RULES_DELTA.md) 与 [UPDATE_PLAN.md](UPDATE_PLAN.md) §4、§8.2。起点参考了试算副本
`artifacts/cache/v115/sim115r4/src/`（只读，没有改动它）。工具说明在 `tools/balance_sim/README.md` 的“p1.1.5 的改动与测量”一节。

## 1 输入版本

- 分支 `codex/v1.1.5`，开工时 HEAD `842997d1`。模拟器编译的是工作区里的 Core；开工时工作区里有协调者尚未提交的两处改动（`ScoreCalculator.cs`：成长计划按卡序排列、C161 的条目也在内，
  只改条目顺序，不影响得分；`P0Config.json`：C43 `scatterCanUpgrade` 改为 true，游戏代码不读），W5 期间协调者把它们原样提交为 `107577fb`。所以全部证据编译的 Core 与配置
  就是 `107577fb` 的内容（之后到本包最后一次提交为止，Core 与配置没有再变）。配置 SHA-256 `4b3c5cd6ba1f8969315d4f9a969c85e59a0d336fe6c473ad2c86511525e21fc4`。
- .NET SDK 10.0.403；构建输出 `artifacts/cache/v115/w5/bin`（`dotnet build tools/balance_sim/BalanceSim.csproj -c Release -o artifacts/cache/v115/w5/bin`）。

## 2 改了什么

| 文件 | 改动 |
| --- | --- |
| `Fast.cs` | `Build.Score` 按 p1.1.5 计分：14 行牌型（散点下标 13）、颜色与散点是 H 的项、C18 两色、C29 叠加与 L / Lreq、C159 / C160 / C161、新再计来源（C03 C20 C80 C92 C106 C109 偶数 C137 C147 封顶）、C68 第一次提交、C84 / C85 恰好、C11 / C86 pairKinds、C86 幂、C103 三档、C06 基础分、C36 / C37 / C20 去掉旧条件、C24 / C34 / C35 逐骰加分、成长类别 4 / 5 / 6（C135 按来源）。所有数直接读配置，`Params` 构造时核对成长名单与 `ControllerRules` 一致、散点是最后一行。附带输出 `lastRetrigEvents / lastRun / lastReqLen / lastStraight / lastFlags`。规划器：锁骰候选多“最长连续段”，C147 / C03 / C109 偶数的再计放进位置分配，C20 / C65 的最后位置不再限满栏，删掉旧 C11 的候选 |
| `Program.cs` | `--difficulty D1..D5`（缺省 D1，未知档位与未知 `--grant` id 报错退出），`Fresh()`、分析模式与 `run` 的目标按档位读；`run` JSON 顶层与 `summary` 记 `difficulty`、顶层记 `grant`；`trace` 的 NewRun 带 `difficultyId` 并核对重放的档位。`verify`：p1.1.5 卡的强制插入、C29 叠加、三种新形状、E / L / Lreq 交叉核对、70 条 `v115` 覆盖计数（为 0 即失败），C34 / C35 当计分卡，旧的颜色加成条目改读 `colorHandMult100` |
| `Runner.cs` | 新成长类别的成长估值（见 README 的表）、候选成长卡用候选构筑自测占比、散点计入统计与研习、NewRun 带难度、目标按档位读、`RunLog.difficulty / finalLevels`、`CardSnap.growthKind` 新值 |
| `ConfigValidationRelaxed.cs` | 照抄 `Difficulty / StageNormalTarget / StageRiskTarget`；14 行牌型、散点最后；目标按 `ValidateDifficulties` 的规则检查（不钉数值，候选目标照样接受） |
| `make_targets.py` | 一次改一档（`--difficulty` 必填，`--source` 可串联），整份结果按 `ValidateDifficulties` 复查 |
| `calibrate.py` | 打出每份 `run` 的档位；`predict / solve` 针对 `--base` 的档位（`--difficulty` 须一致），首领目标取 TargetPercent 要求的倍数，`--write` 写只换这一档的候选 |
| `README.md` | 新增“p1.1.5 的改动与测量”一节，改写运行命令与“关卡目标候选与校准”，补盲区第 8 条 |

`make_candidate.py` 没有改：它从冻结的 p0.6.0 基线造 v0.8 候选（旧的 `stages[].normalTarget` 格式），p1.1.5 的模拟器本来就读不了那种配置；README 早已注明它是 v0.8 的旧脚本。
`cards` 模式的 `MidGrowth`（中期成长的假定值）没有给新成长类别补条目，`cards` 对它们只列成长 0 的一行。人格脚本（`--persona`）的表没有改。

## 3 试算副本里没有搬的东西

试算副本的规则都挂在参数开关上（`Core/Rules/R2.cs`、`CAND`、`r*.params.txt`）。本包只搬了 r4f 的最终行为，直接写在配置之上；下列内容一概没有搬：

- 开关本身：`R2`、`CAND`、params 文件、`-Ovr`，以及副本自带的 Core 拷贝。
- 用户否决或未采纳的规则：短顺 / 长顺（`straight.short*`、`straight.long*`）、全局再计加分（`retrigger.bonusBase`）、线性回旋镖（`C158.linearPer100`）、`C83.minRun`、`C26.firstDieEachStage`、`removecard`、
  `bot.pairLookahead`（以及它的 `PairLookahead / HeldLookahead`）、`C29.lengthBonus`、C40 作牌型倍率成长卡、r2 的颜色进加成区、C147 / C139 / C152 作幂乘卡、C160 作成长卡（`growthPerRetrigger`）、`C29.additiveOnStraight100`、卡牌稀有度 / 价格覆盖。
- 只为试算输出而写的东西：`ChainLog`（连携统计）、`combos` 模式、`DiagShop`、`R3Check / R4*Check`、副本新增的人格表。
- 副本与游戏代码不同的地方一律以游戏代码为准。核对 r4f.params.txt 与配置后，计分上唯一的不同是 C74：游戏是 +4 并且 ×1.5（同一个条件），副本 r4f 是 ×2、不加。
  其余写法也改成游戏的写法（所需长度照 `HandEvaluator.RequiredStraightLength`，C147 的次数照 min(`maxRetriggers`, 留池 × `retriggersPerPoolDie`)，C34 / C35 的触发照 `perDieAdd > 0` 且有目标点数），数值与副本相同。

保留的 r4f 机器人行为只有一条：锁骰候选里的“最长连续段”（r4f 下它对所有构筑都提供，因为 C29 叠加是规则本身）。

## 4 验证（证据在 `artifacts/cache/v115/w5/`）

| 项 | 结果 | 文件 |
| --- | --- | --- |
| `verify --n 300000` | 不一致 0，最大相对误差 4.67e-15；C53 期望 891 个冻结结果 0 不一致；覆盖缺口 0（“coverage: OK”） | `verify_p115.json` / `.log` |
| 计分卡覆盖 | 129 张计分卡（含 C34 / C35）全部出现且触发、两张同时触发；触发最少 C155（235 次，两张同时 31 次）；新卡 C159 触发 1,529、C160 12,683、C161 12,658 | 同上 |
| 首领减益 / 计分效果 | 全部生效；改变得分最少的减益 B21（195 次），效果 NoRepeatHand（195 次） | 同上 |
| `v115` 覆盖计数 | 70 条全部大于 0；最少的是 MultiplierHalf 与 C159（28）、C18 一色被取消（33）、BaseAddHalf 与 C160（77），其余都在 200 以上 | 同上 |
| 机器人自检（预测分 = 会话实得分） | 五档冒烟合计 3,476 次提交预测，0 不一致；送卡 4 局 70 次，0 不一致 | `run_p115_D*_smoke.log` |
| 会话拒绝的命令 / 预告不一致 / 运行错误 | 全部为 0 | 同上，`smoke_diagnostics.txt` |
| `trace --full --difficulty D2 --seed 5000` | 328 步全部被重放接受，重放的会话开在 D2，计分 0 不一致 | `trace_p115_D2_5000.json` / `.log` |
| `run --grant C159,C29`（D3，4 局） | 4 局都在第 1 关持有 C159 与 C29；自检 0 不一致 | `run_p115_D3_grant_C159_C29.json` / `.log` |
| `calibrate.py`、`make_targets.py` | `summary`、`summary --md`、`predict`、`solve` 在上面的冒烟输出上跑通；`predict --write` 与 `make_targets.py --source` 串联在更小的样本上写出候选（只有指定档的目标变了，其余逐字相同），`solve --write` 求出的 D3 越过了 D4 时按规则报错；奇数、步长越界也报错；模拟器能读入写出的候选，并拒绝违反 `ValidateDifficulties` 的配置（测试候选已删除） | `calibrate_summary_smoke.txt` |
| `scen --hands 200`、`cards --hands 100` | 各跑一次小样本，无报错（没有留文件） | — |

`evidence_exitcodes.txt` 记录了每个命令的退出码（全部为 0）。

## 5 测量：每档 20 局冒烟（只说明机器人能跑，不是校准）

种子 5000–5019，4 线程，通用机器人，目标是配置里现行的五档初步值（方案 §5.2）。

| 档 | 通关 | 死亡分布（关：局数） | 每局秒数 |
| --- | --- | --- | --- |
| D1 | 12 / 20 | 5:1 12:1 17:1 18:1 19:2 20:2 | 74.9 |
| D2 | 9 / 20 | 12:2 16:1 17:1 18:3 21:2 23:1 24:1 | 80.7 |
| D3 | 8 / 20 | 7:1 9:1 12:1 13:1 15:2 16:1 19:1 20:1 21:1 23:2 | 111.7 |
| D4 | 3 / 20 | 13:1 14:1 15:2 17:1 19:2 20:2 21:1 22:1 23:4 24:2 | 78.1 |
| D5 | 0 / 20 | 3:1 6:3 7:1 9:1 10:1 11:1 12:2 14:2 16:3 17:1 20:2 21:1 24:1 | 47.3 |

20 局的抽样误差约 ±11 个百分点，这些数只说明各档能跑、顺序合理（D1 ≥ … ≥ D5），不能拿来与方案 §5.2 的 120 局试算比较。
五档合计 100 局里买到 / 领到三张新卡的次数很少（货架出现 / 获得：C160 61 / 9、C161 76 / 3、C159 35 / 0；没有 C29 等前置卡时机器人估 C159 不值）；100 局里有 20 局以散点升过级结束，散点升级（研习 + 货架）共买 111 次。

送卡开局（`--grant C159,C29`，D3，4 局）：1 局通关。机器人会把送的卡当普通持有卡对待，局中可能卖掉（4 局里有 2 局在终局时已不持有它们）。W6 做送卡测试时要知道这一点。

## 6 游戏代码与 RULES_DELTA 的对照

快速计分是照游戏代码写的，`verify` 30 万例 0 差异只说明两者一致。我另外逐条对照了 RULES_DELTA §2–§7 与游戏代码的写法，**没有发现两者不一致的地方**。几处需要读代码才能确定、但与正文不矛盾的细节：

1. C34 / C35 的触发是 `perDieAdd > 0` 且有目标点数的提交骰；它们仍在 `nonSubmitControllerIds`（W4 G-03：不能带计分附魔），所以 `verify` 的覆盖表把这两张从“不计分卡”里拿了出来。
2. C109 只交 1 颗时那颗就是“正中间”，再计 2 次；偶数颗时中间两颗各 1 次。`minDice` 1。
3. C80 的再计成员按 `SumPairMembers`：对 a = 1、2、3，每个点数最靠左的 m 颗（m = 两个点数颗数的较小者）。
4. C160 的 E 不含被封印的骰子（含 SealAlternate 封的第 1、3、5…颗），也不含 C94 的对面点数；C160 每次都触发，E = 0 时加 0（W4 G-05）。
5. C18 触发时颜色项与 `colorId` 无关（`colorId` 为空），NoRed / NoBlue 只清掉各自那一项。
6. 成长计划的顺序：`107577fb` 把 C161 的条目按卡序排进计划（W4 G-06 已定）；不影响得分，`verify` 不比较成长计划。
7. 机器人的成长估计按 RULES_DELTA §6.2、§6.5 的成长规则写；它们只影响商店估值，不进入计分，所以 `verify` 与自检都不检查它们（见 README 的盲区第 8 条）。
