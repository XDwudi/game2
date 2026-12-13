# V1.1.6 W5A 说明：模拟器跟随 p1.1.6（钻石卡、自动合成、钻石升级）

任务书：[briefs/W5A_SIMULATOR.md](briefs/W5A_SIMULATOR.md)。规则依据（按优先顺序）：游戏代码（`DicePrototype/Assets/Game/Core/Rules/ScoreCalculator.cs`、`ScoreExplanation.cs`、
`ControllerRules.cs`、`Core/Session/*.cs`），其次 [RULES_DELTA.md](RULES_DELTA.md)、[DIAMOND_PARAMS.md](DIAMOND_PARAMS.md)、[M1A_NOTES.md](M1A_NOTES.md)、[M1B_NOTES.md](M1B_NOTES.md)。
工具说明在 `tools/balance_sim/README.md` 的“p1.1.6 的改动与测量”一节。实施者读了规则核心的 C#；没有打开 `tools/v116_golden.py`。

> **状态：进行中的记录。** §1–§4 是已经做完并提交的内容；§5 的验收表里标“未运行”的项还没有结果，做完后会改写这一节。

## 1 输入版本

- 分支 `codex/v1.1.6`，开工时 HEAD `b3e213c44`（M1B-2 已验收）。本包期间 `DicePrototype/**`、配置、规格都没有变动；模拟器编译的 Core 与配置就是 `b3e213c44` 的内容。
  配置 `P0Config.json` SHA-256 `d1fd4fc54e09f5303fa58c0d39a8bbdc1b943a0cc7d4281db562417fa4459377`（p1.1.6）。
- .NET SDK 10；构建输出与全部原始结果在 `artifacts/cache/v116/w5a/`（不入库）。

## 2 提交

| 提交 | 内容 |
| --- | --- |
| `2a721d9fa` | 只让模拟器重新通过编译：`ConfigValidationRelaxed.cs` 补上规则核心现在从 `ConfigValidation.cs` 取的两样东西（`GameConfig.DiamondLootKindId`、`PrepareJsonForUnity` 里包骰组数组）。**这个提交就是 W5A-2 的“改动前的模拟器”**（开工时的模拟器在 p1.1.6 的 Core 上编译不过，没法直接当对照） |
| `3f60d4cd` | 快速计分按星级读参数；`verify` 抽钻石卡、多附魔、C53 位置，150 条 `v116` 覆盖计数 |
| `24f58383` | 机器人估值合成与钻石升级；对局记录、`summary` 的 `v116`、`run --dump-states`、`run --no-diamond-pick`、`diamond` 命令；`make_targets.py` 接受 p1.1.6；`tests/test_v116_balance_sim.py` |
| 之后 | README 的 p1.1.6 一节、本文、测量结果 |

## 3 做法

### 3.1 快速计分

`Fast.cs` 原来是“每个能力有几个来源 × 一星参数”。现在：

- `Params` 可以按星级构造；`Params.D` 是同一张表按钻石参数（`ControllerDefinition.ParametersFor(2)`）读出的一份。`Build.cnt2[a]` 是能力 a 的来源里读钻石的个数（来源的星级来自 `ControllerRules.ResolveSources`，
  所以百变模仿的 2.5-a / b / c 由规则核心决定，模拟器不自己判断）。
- `Score` 里每一个按来源算的量都改成“一星来源数 × 一星值 + 钻石来源数 × 钻石值”（`Build.S`；倍率用 `Split` 分两段连乘）。触发条件 `on[a]`（一星来源）与 `on2[a]`（钻石来源）分开：
  只有 C07、C15、C26（钻石放宽条件）和 C21、C22（钻石才计分）两者不同。基础分附魔与加成附魔的计数也按星级分开（`eb / em` 与 `eb2 / em2`），因为它们跟着“这个来源触发了没有”。
- 成长读数在 `Build.From` 里逐来源换算：先按 GrowthHalf 折已成长值，再对钻石乘 `growthReadingMultiplier100`（400）；成长倍率卡的钻石用 `growthExcessMultiplier100`（150）算 1 + 1.5 ×（一星 − 1）。
  C135 每个来源存“每道具基础分 + 成长读数”（两部分都按星级），C141 每个来源按自己星级的起始与衰减。
- C53：每个持有者一组来源的星级（`c53OwnerStars`），期望 = 9 个位置的平均（每个位置是各来源按自己的表查出的因子之积），冻结结果按位置算、没有位置时按 `units2`。
- C158：先数重复计分次数，计倍率时取 min(次数, 上限)；C94 钻石每颗未封印骰算 4 次。
- 两道防线，防止配置以后改了而快速计分不知道：`Params` 构造时比较一星表与钻石表里所有“触发门槛”类的数（不同就报错）；配置里出现不认识的钻石参数键就报错（名单 `KnownDiamondKeys`，
  `tests/test_v116_balance_sim.py` 静态核对它与配置一致）。

一星对局的得分与改动前逐位相同：每一处改写在没有钻石来源时都是同样的运算次序（整数求和，或同样次数的连乘），W5A-2 的逐局对照会检验这一点。

### 3.2 `verify`

见 README。要点：五分之一的卡是钻石（含模仿），三分之一带附魔的卡再带 1–2 个附魔，一半样本强插 p1.1.6 有专门规则的卡（`V116Cards`），C53 抽位置；比较项多了重复计分次数；
150 条 `v116` 覆盖计数，任何 0 即失败。

### 3.3 机器人

- `WithController`（所有“如果买下 / 领下这张卡”的估值都走它）在放进新卡之后调用 `Runner.MergeIn`：用规则核心的 `ControllerRules.MergeCopies / Merge / ApplyMerge` 做与会话相同的合成
  （留最左、两张移除、成长与追赶各取最大、附魔去重、重复附魔折现入账）。所以第三张的估值就是合成后构筑的估值，两个空出来的栏位、数卡牌张数的卡少读两张也都在里面。
- 会合成的第三张不查栏位与张数（与会话的 3-f 一致）；会话真的接受这笔购买，冒烟里 0 条被拒命令。
- 钻石升级：每个候选 = 把这张卡的星级改成 2 的构筑，估值方式与其他免费奖励相同（预支成长后的实力对数增量 + 经济启发式增量），再与折现比较。
- 经济启发式（`EconomyValue`）原来是“来源个数 × 单张估值”，现在个数换成“一星张数当量”（钻石来源按会话读的数量比折算，见 README 的表），封顶处用会话自己的函数
  （`GiftOffer`、`FreeUnlocksPerHand`、`ScapegoatUses`、`SessionSum`、`TemporaryDiceCap`）。
- 其余决策没有改。

### 3.4 输出与命令

见 README：`logs[].merges / diamondLoot / diamondsFinal / lootPlan`、`CardSnap.diamond / enchants`、顶层 `v116`、`run --dump-states`、`run --no-diamond-pick`、`diamond --states`（含 `--pairs`）。

## 4 与试算副本（`artifacts/cache/v116/sim116w0`）的差别

| 项 | 试算副本 | 本包 |
| --- | --- | --- |
| 规则来源 | 副本自带一份改过的 Core（`W0.cs`、`GameSession.W0*.cs`），规则挂在参数开关上 | 编译仓库里的真实 Core，没有任何规则开关；模拟器里不实现规则，只调用规则核心 |
| 非唯一钻石的计分 | 4 个一星来源（附魔只在第一个上） | 一个来源读钻石参数；触发、附魔、惩罚都按一个来源算 |
| 钻石才有的计分效果（C07 C12 C15 C21 C22 C25 C26 C29 C73 C94 C124 C126 C146） | 没有实现 | 照规则核心实现并由 `verify` 逐条覆盖 |
| C36 / C37、C111 / C113、C131、C52、C140、C154 的钻石 | 与一星相同或 4 个来源 | 由会话按正式规则执行；机器人的启发式按会话的数量读 |
| C53 | 钻石持有者用钻石表，模仿共用抽到的倍率 | 抽位置，各来源按自己星级查表 |
| C158 上限、C151 数值 | 开关 / 覆盖文件 | 配置里的正式值 |
| 凑牌权重、L7 的抽取方式开关 | 有 | 没有（规则里没有凑牌权重；L7 的排期在会话里） |
| 合成估值 | 调副本会话的 `W0MergeState` | `Runner.MergeIn` 调规则核心的纯函数（与会话同一份） |
| `diamond` 的 `three` | 同左 | 同左，另给 `asOne`、`countReaders`；`--c158stats`、`--blank` 没有搬 |
| 起始骰组、无尽 | 有（W0C） | 没有做（任务书：不在本包） |
| `run --seedfile`、`w0check` | 有 | 没有搬（`w0check` 的手算例由规则核心的黄金样例与 `verify` 取代） |

## 5 验收（进行中）

| 编号 | 结果 |
| --- | --- |
| W5A-1 | `verify --n 400000`（提交 `3f60d4cd` 的代码）：不一致 0，最大相对误差 7.61e-15，C53 期望 7 个构筑 1,071 个冻结结果 0 不一致，覆盖缺口 0（“coverage: OK”）。之后没有再改 `Fast.cs` |
| W5A-2 | 未运行（排在队列里） |
| W5A-3 | 8 局预跑（D3，种子 5000–5007）：0 错误、4 通关、271 次预测 0 误判、0 条被拒命令、0 处预告不一致、合成 2 次、钻石升级 9 次。16 局的正式冒烟未完成 |
| W5A-4 | 未运行（排在队列里） |
| W5A-5 | `python -m unittest tests.test_v116_balance_sim`：7 项全过。其余未运行 |

## 6 已知局限

- 机器人不为将来的合成提前买第二张；第二张只按“多一张一星”估值。真人会有意凑牌，所以模拟里的合成频率偏低。
- 机器人对经济卡钻石的估值是线性的（钻石铁饭碗 = 4 张铁饭碗，每金币 0.04），早期的钻石升级因此偏向经济卡；试算副本同样如此。
- 改骰面的钻石卡（扩大目标、直接设到上限）在机器人的骰面养成估计里仍按一星算，钻石升级几乎不会选它们。
- `diamond` 的 `three` 没有按“卡牌张数固定”的口径扣掉多出来的两张（见 README）。
- 起始骰组与无尽没有做；`--grant` 送三张同名卡会被会话的存档校验拒绝（正式对局同名一星至多两张）。
