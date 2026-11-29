# W4b 备注：C# 与 p1.1.2 独立样例的对拍

工作包 W4b（[交接包](briefs/W4B_GOLDEN_GLUE.md)）。依据 [规则增量](RULES_DELTA.md)、[W4 读法](W4_OPEN_READINGS.md)、p1.1.1 的 [W4b 备注](../v111/W4B_NOTES.md)。分支 `codex/v1.1.2`：开工时 HEAD 为 `edae2769`，其间协调者与另一实施者提交了 `7e9971f9`、`1fafe5b1`、`ef20586b`，本包的提交从 `ef20586b` 之上开始。测试改动登记在 [TEST_CHANGES.md](TEST_CHANGES.md) 的 W4b 一节。

本包没有改 `Core/**`、`UI/**`、模拟器、配置、规格正文，也没有改任何期望值。`tools/v112_golden.py` 只改了 `SOURCE_VECTORS` 一行（第 5 节）。

`V111GoldenTests.cs` 改名为 `V112GoldenTests.cs`，类名随之（`V112Json`、`V112GoldenCase`、`V112Golden`、`V112GoldenTests`），`.meta` 用 `git mv` 带过去（GUID 不变）。选改名是因为它读的已是 p1.1.2 的文件、断言的是 p1.1.2 的版本与条数，留着 V111 的名字会让读者以为它还在对 p1.1.1 样例。用例名前缀相应从 `GOLD111-` 变为 `GOLD112-`。

## 1. 对拍结果

| 部分 | 条数 | 一致 | 不一致 |
| --- | --- | --- | --- |
| 计分 `cases` | 2,215（新增 90 + 带入的 p1.1.1 输入 2,125）。现行：2,219（新增 94 + 带入 2,125），见第 10 节 | 2,215（现行 2,219） | 0 |
| 纯函数 `functions` | 53（`windowCandidates` 20、`handDisableCandidates` 9、`submissionDiceLimit` 12、`rollToll` 12）。现行：62（`windowCandidates` 21、`handDisableCandidates` 9、`stageScoreAfter` 20、`rollToll` 12），见第 9 节 | 53（现行 62） | 0 |
| 钥匙串 `unlock`（L6） | 13 条、27 条命令 | 13（27 条命令逐条一致） | 0 |

三部分都是测试写完后第一次在宿主上运行就全部一致（规则宿主 4,087/4,087、会话宿主 633/633），之前没有试跑、没有按结果调整比较代码。因此没有要归因的条目：C# 违反规格 0 条、两种读法 0 条、样例违反规格 0 条；没有改 `Core/`。

一条都没失败，所以另做了反向检查（第 6 节）：在临时目录里的代码副本上一次改错一处 `Core`，看对拍能否发现。

## 2. 计分对拍

字段映射、比较方式和五种空值归一化与 p1.1.1 完全相同（[v111 备注](../v111/W4B_NOTES.md) 第 2 节），新文件的输入与期望字段集也与 p1.1.1 相同（`tests/test_v112_golden.py` 的 `test_every_case_keeps_the_v111_field_set`，C# 的 `GoldenV112_EveryCaseCarriesTheFullExpectedFieldSet`）。33 个顶层字段、计划的 19 个字段、90 条新增样例的 `handChecks` 全部比较。`triggeredMultiplierIds` 比的是计分器的同名字段（技能编号，p1.1.1 的裁定），2,215 条一致。

新文件比 p1.1.1 多出来的读入内容：

| 样例字段 | C# 里 | 用途 |
| --- | --- | --- |
| `derivedFrom.file`、`id`、`v111Source`、`origin.file`、`origin.id` | `V112GoldenCase.carriedFile`、`v111Id`、`v111Source`、`originFile`、`originId` | 旧测试按来源取样例、保留最初的用例名；文件检查 |
| `derivedFrom.notes`、`rewrites`、`description` | `notes`（不比） | 说明性内容：正式局为什么不会产生这份快照。计分照常比 |
| `tags` | `tags` | 新增样例的覆盖标签，`GoldenV112_EveryNewScoringEffectHasEffectNoneStackAndMimicCasesAndTheGameAgrees` 用 |

按旧来源分组的测试读的切片：

| 测试 | 取法 | 条数 |
| --- | --- | --- |
| `RulesTests` 的 `GOLD-`、`ScoreExplanationTests` 的 `TRACE-`、`PresentationTests` 的 `ART07_RECEIPT_` | p1.1.1 编号以 `L08-` 开头（来源 `GoldenScores.p0.8.0.json`） | 160 |
| `V09GoldenTests` | `L09-`（`GoldenScoresV09.p0.9.0.json`） | 257 |
| `V10GoldenTests` | `L10-`（`GoldenScoresV10.p1.0.0.json`） | 416（p1.1.1 有 445，29 条用了退役减益被剔除） |
| `V11GoldenTests` | `L11-`（`GoldenScoresV11.p1.1.0.json`）与矩阵（`v111Source = matrix`） | 455、573 |
| `Trace_EveryOtherP112GoldenInputAlsoRebuildsStepByStep` | 其余全部 | 2,055 |

覆盖类断言只有一处需要改判定：`GoldenV10_…` 要求“每个减益都在 p1.0.0 输入里出现”，B40 乾坤颠倒是 p1.1.2 新增，p1.0.0 输入不可能有，改为在整份文件里找（与 C155、C156 的做法相同），并断言它确实不在 L10 输入里。其余 30 个减益沿用旧编号，在 L10 输入里都出现。

## 3. 纯函数对拍

| 函数 | C# | 直接比较 | 由会话的用法推出再比较 | 不比 |
| --- | --- | --- | --- | --- |
| `windowCandidates` | `ControllerRules.WindowCandidates(cfg, cycle, usedModifierIds)` | `candidates`（编号与顺序） | `ticketCount` = 候选数（`GameSession.DrawModifier` 抽一张 `NextIndex(候选数)` 的票；空候选不抽） | `relaxDistance`、`allRemaining` |
| `handDisableCandidates` | `ControllerRules.HandDisableCandidates(实例, stageDisabledIds)`；实例只给 `instanceId` 与 `alive` | `candidates` | `ticketCount`、`handDisabledIds`：减益生效（`active`）且有候选时抽一张 `NextIndex(候选数)` 的票、取 `candidates[ticket]`，否则不抽、名单为空（`GameSession.StartHand`，`amount` = 1） | — |
| ~~`submissionDiceLimit`~~（2026-11-29 删除，第 9 节） | ~~`ControllerRules.SubmissionDiceLimit(capacity, lastSubmittedDiceCount, active)`~~ | ~~`limit`~~ | ~~`accepted` = `requestedDice ≤ limit`~~ | — |
| `stageScoreAfter`（2026-11-29 起） | `ControllerRules.StageScoreAfter(before, hand, active)` | `score`（十进制整数串，按原文比较） | — | — |
| `rollToll` | `ControllerRules.RollToll(rollsUsed, active, amount)` | `toll` | `rejected` = `wallet < toll`（交接包第 3 条；即 `GameSession.Roll` 的 `Check(gold >= toll)`）；`walletAfter` = 拒绝时不变，否则扣去 `toll` | — |

### 3.1 形状不同但不算对不上

1. **`relaxDistance`、`allRemaining` 没有 C# 对应量。** `WindowCandidates` 只返回候选列表，不报放宽到了哪一步。两者决定的候选列表逐条比较了（20 条全一致，含 d = 1、2、3 与“用所有还没有的常规减益”）。测试把这两个字段列为“只要求存在、不比”，样例出现第三种未知字段会报差异。
2. **推出的字段复刻了会话里的几行用法。** 纯函数只给候选、上限和费用；“抽中哪张”“是否接受”“扣钱后钱包”在测试里按上表引用的会话代码推出。这几列证明的是“C# 函数的结果 + 会话写明的用法 = 独立方的结果”，并不执行会话本身；会话里的实际抽票、拒绝与扣钱由 `V112SessionTests` 覆盖。若会话的用法以后改了而测试没改，这几列不会发现。

## 4. 钥匙串对拍（L6）

`Tests/EditMode/Session/V112GoldenUnlockTests.cs` 在调试工作区的会话里逐条重放 `unlock` 的命令。

| 样例 | 会话里的搭法 |
| --- | --- |
| `state.unlockCardSourceId` 非空 | 装一张 C154；样例里的实例名（如 `ctl_01`）映射到会话的实例编号 |
| `state.noItems` | 第 3 关（第一个首领关）在 B02 徒手下开始（与 `V111ShopTests.Boss` 同一路线），并检查 `CurrentModifierId` 为 B02 |
| `state.keychains` | 按库存顺序加 I13，设剩余次数；`I13_1` 等名字映射到会话的道具实例 |
| `state.rolled = true` | 手牌进入 Selecting：每颗骰朝上 F01，已锁列表按给出的顺序；`freeUnlockUsed` 写入 `hand.unlockCardUsed` |
| `state.rolled = false` | 停在 HandReady，不锁骰 |
| `newHand` | 一次提交（目标够不着，进入下一手），再按命令给的锁定列表摆好；免费撤回额度由会话自己重置，不由测试写入 |
| `newStage` | 让这次提交过关，经结算、商店进入下一关，再摆好 |

每条命令比较：接受或拒绝；拒绝类别；来源（回执里唯一的 `DieUnlocked` 的来源与实例，I13 时再取唯一的 `ItemUsed` 的前后次数，C154 时必须没有 `ItemUsed`）；撤回后的锁定顺序；每把钥匙串的剩余次数（按库存顺序）；用掉的钥匙串是否离开库存；本手免费额度是否已用。另外要求：接受的命令与命令前的报价（`UnlockQuote`）来源一致；拒绝的命令不改状态（状态哈希不变）。开局时还核对摆出来的状态就是样例的 `state`。

拒绝类别读该骰的 `UnlockQuote(dieId).error`：`not_rolled` ↔ `UnlockNeedsResults`、`not_locked` ↔ `UnlockTargetInvalid`、`no_items` ↔ `ItemsForbidden`、`no_source` ↔ `UnlockNoSource`。

### 4.1 形状不同但不算对不上

- **`not_rolled` 时命令本身给的是阶段文字。** 还没掷骰时手牌在 HandReady，`UnlockDie` 先过阶段检查，拒绝文字是“当前阶段不能执行此操作。”；同一时刻的报价给 `UnlockNeedsResults`。接受与否一致（拒绝、不耗额度、不耗次数）。测试按报价判类别，并断言命令的文字在 Selecting 时与报价相同、在 HandReady 时是阶段文字。界面读报价，所以玩家看到的是 `UnlockNeedsResults`。
- **样例模型没有的会话细节没有比**：C134 在每次道具使用时成长、`DieUnlocked` 与 `ItemUsed` 的先后、读档往返。这些由 `V111ShopTests` 的钥匙串测试覆盖。
- **摆手牌用的是调试编辑，不是真的掷骰锁骰**（与 `V111ShopTests.Hand` 相同）。真实的掷、锁、撤回流程由 `V111ShopTests` 覆盖。

## 5. 旧样例移出游戏数据目录

| 项 | 结果 |
| --- | --- |
| 移动 | `git mv DicePrototype/Assets/Game/Data/GoldenScoresV111.json tools/balance_sim/baseline/GoldenScoresV111.p1.1.1.json`，内容不变（SHA-256 `128277d076d5ec9e…`，移动前后相同）；`.meta` 删除（基线目录不是 Unity 目录，其它基线文件都没有 `.meta`） |
| 生成器 | `tools/v112_golden.py` 第 32 行 `SOURCE_VECTORS = ROOT / "tools" / "balance_sim" / "baseline" / "GoldenScoresV111.p1.1.1.json"`，只改这一行 |
| `write` | 通过：2,215 条，带入 2,125、剔除 32/2,157 |
| `check` | 通过（“golden and provenance match the generator exactly”）。本包之前它是失败的，见下 |
| `python -m unittest tests.test_v112_golden -v` | 23/23 通过（本包之前 22/23） |
| `GoldenScoresV112.json.meta` | 新加（随机 GUID `453df383…`，格式照 `P0Config.json.meta`）。W4 交付时没有，Unity 打开工程会自己生成一个未跟踪的文件 |

**期望值逐条不变的证明**：`evidence/v112/rules/w4b_golden_move_compare.py`（`python -I evidence/v112/rules/w4b_golden_move_compare.py e6189add - <git>`）把移动前（`e6189add`）与移动后的样例文件和来源记录逐字段比较，只允许记录输入路径的字段变化。输出：

```
cases 2215; expected blocks identical 2215; functions 53 and unlock 13 identical: True
path-recording fields that changed:
  header casesBySource key: 1
  cases[].source: 2125
  cases[].derivedFrom.file: 2125
  provenance carried_inputs.file: 1
  provenance cases_by_source key: 1
  provenance excluded_inputs[].file: 1
  provenance golden_sha256 (follows the file): 1
  provenance input_sha256 key: 1
input hashes that changed for another reason:
  header inputSha256[docs/specs/v112/RULES_DELTA.md]: 2be6d022da80b06d... -> f73499aa21d67cbb...
  provenance input_sha256[docs/specs/v112/RULES_DELTA.md]: 2be6d022da80b06d... -> f73499aa21d67cbb...
  provenance input_sha256[tools/v112_golden.py]: 94b6265721ffa4c2... -> 5233986dacdfde79...
other differences: none
```

脚本另用一次故意改坏的副本试过（改一条期望分数、改一条钥匙串结果），它报出这两处并以非零退出，没有提交。

两处不是路径的哈希变化：`tools/v112_golden.py` 是本包改的那一行；`RULES_DELTA.md` 是协调者在 `7e9971f9` 按 W4-13 改了 §7.2 一句（“`details` 可以为空串”），晚于 W4 的 `write`。所以本包之前 `check` 与 `test_check_files_match_the_generator` 就因这一个哈希失败；重新 `write` 后一致。生成器的计分不读规格文件，这一处只影响记录的哈希。

`tests/test_v112_golden.py` 改了两处：带入样例的来源标签是生成器写入的文件名（`SOURCE_VECTORS.name`），文件改名后从 `GoldenScoresV111.json` 变为 `GoldenScoresV111.p1.1.1.json`，测试改为读 `golden.SOURCE_VECTORS.name`，不再写死旧名字。断言的数都没改。

仍写着旧位置的地方（都不在本包范围内）：

| 位置 | 情况 |
| --- | --- |
| `tools/v111_golden.py:29–30`（`CONFIG`、`GOLDEN`）与 `tests/test_v111_golden.py` | 本包之前就跑不起来：生成器读现行配置（p1.1.2），`setUpClass` 在旧输入里遇到已删除的 B04 报错（0 条测试运行、1 个错误），`check` 在配置版本处停下。移走旧文件后失败方式不变（先在配置处失败）。若要恢复，照 V1.1.1 对更早生成器的做法把 `CONFIG` 指到 `tools/balance_sim/baseline/P0Config.p1.1.1.json`、`GOLDEN` 指到新位置；`evidence/v111/rules/golden-provenance.json` 里的路径随之过期 |
| `tools/v111_delivery.py:18` | p1.1.1 的打包工具，按当时的目录写成 |

`Editor/PrototypeBuild.cs:107` 的发布门禁原来对 `Assets/Game/Data/GoldenScoresV111.json` 取哈希；协调者在本包进行中的 `659d8e21`（W9 准备）已改为 `GoldenScoresV112.json`，`tools/v112_delivery.py` 同样指向新文件。本包重生成样例（`99c93cf6`）在那之前，之后没有再改样例文件。

## 6. 反向检查

在临时目录里复制了 `Core/Rules`、`Core/Session`、两组测试、配置与样例，在副本上一次只改错一处，跑对应宿主，看哪些测试失败。工作检出里的 `Core/` 没有动过（协调者的模拟器与另一个实施者都读它）。

| 改错的地方（副本） | 宿主结果 | 失败的对拍 |
| --- | --- | --- |
| M1 `RollToll` 第 1 次投掷也收费 | 规则 4,087 里 4 条失败 | `GOLD112-FN-RT-01`、`RT-04`、`RT-12` 与纯函数比较自检 |
| M2 `SubmissionDiceLimit` 上一次 1 颗时给 0（函数与样例已于 2026-11-29 删除；替代的反向检查见第 9 节） | 2 条 | `GOLD112-FN-SL-04`、`SL-09` |
| M3 `WindowCandidates` 窗口判定 `≥` 写成 `>` | 6 条 | `GOLD112-FN-WC-02`、`WC-03`、`WC-04`、`WC-05`、`WC-06`、`WC-18` |
| M4 `HandDisableCandidates` 不看是否存活 | 2 条 | `GOLD112-FN-HD-04`（另有 W3 的 `V112BossModifierTests` 一条） |
| M5 釜底抽薪的整手加值向上取整 | 5 条 | `GOLD112-Y045`、`Y053`、`GOLD112-V111-L10-P279`、`GOLD10-P279`、`Trace_EveryOtherP112…` |
| M6 乾坤颠倒漏掉留池骰 | 4 条 | `GOLD112-Y055`、`Y056`、`Trace_EveryOtherP112…`（另有 `V112BossModifierTests` 一条） |
| M7 钥匙串先于免费撤回 | 会话 633 里 8 条失败 | `UK-04`、`UK-07` 与钥匙串比较自检（另有 `V111ShopTests` 5 条） |
| M8 用完的钥匙串不离开库存 | 45 条 | `UK-01`、`UK-02`、`UK-05`（另有 42 条其它会话测试） |

八处都被新的对拍发现。副本每次跑完都还原；没有提交。不改错时副本上的两个宿主分别是 4,087/4,087 与 633/633，与工作检出相同。

## 7. 宿主与测试的数字

| | 本包之前 | 本包之后 |
| --- | --- | --- |
| 规则宿主 `RulesNUnitValidation` | 4,002 条，3,896 通过，106 失败（在临时目录里用 `ef20586b` 的测试与样例重跑确认，与 W3 的记录相同） | 4,087 条，4,087 通过，0 失败 |
| 会话宿主 `SessionValidation` | 618 条，618 通过（W3 的记录，本包没有单独重跑基线） | 633 条，633 通过（新增 15 条，其余 618 条全部通过） |
| 表现宿主 `PresentationValidation` | 2,419 条，2,366 通过，53 失败（全是 `DISPLAY111-`：旧期望或退役减益；开工时测得） | 2,477 条，2,477 通过 |
| `tests.test_v112_golden` | 23 条，22 通过，1 失败（`test_check_files_match_the_generator`，第 5 节；开工时测得） | 23 条，23 通过 |
| `tests.test_v111_golden` | `setUpClass` 出错，0 条运行 | 相同（第 5 节） |
| `UnityTestsCompilation.csproj` 编译检查 | — | 5 个错误，都是早已存在的 `Art07ResourceDiagnosticPlayModeTests` 引用的 `…ForTests` 成员；本包的文件没有错误 |

## 8. 运行验证过的与没有验证的

运行验证过（.NET 10 宿主与命令行，Windows）：第 7 节各条；第 5 节的 `write`、`check`、比较脚本；第 6 节的反向检查。

没有验证：

- **没有启动 Unity。** 新测试只在 .NET 宿主上跑过（`JsonUtility` 是 `System.Text.Json` 的替身）。Unity EditMode 下的运行、两个手写 `.meta` 的导入、`V112GoldenUnlockTests` 里 `#if UNITY_5_3_OR_NEWER` 一支的读文件路径（编译检查不定义这个符号，与 `SessionTestSupport` 的写法相同）都没有验证。
- 没有运行平衡模拟器。

推断（没有另行验证）：钥匙串搭法里“交一颗骰进入下一手不会过关”依赖第 1、2 关目标（160、320）远高于一颗 1 点骰的得分；当前 13 条都满足（真的过关会让夹具报错，而不是悄悄通过）。

## 9. 独木桥第二版（2026-11-29）

B34 独木桥由 `ShrinkingSubmissions`（每次提交颗数少于上一次）改为 `BestHandOnly`（每次有效提交后本关得分取 `max(本关得分, 这一手的得分)`），依据 RULES_DELTA §3.3、§3.5 末段、§4.6（第二版）、§5、§7.2、§9；用户决定“Redesign it again”。配置 `P0Config.json` 已由协调者重生成（B34 `effects = ["BestHandOnly"]`）。`Core/` 由协调者改（`ControllerRules.StageScoreAfter` 新增、`SubmissionDiceLimit` 删除），本次没有改 `Core/`。

| 项 | 改动 |
| --- | --- |
| 生成器 `tools/v112_golden.py` | 删 `submissionDiceLimit`（函数、`SL-` 样例、字段说明、覆盖标签、§4.6 旧例的算术核对）；加 `stageScoreAfter`（`stage_score_after`、`stage_chain`，只按 §4.6 写），前缀 `SS-`，input `{before, hand, active}`，expected `{score}`，三个分数都是规范的十进制整数串；效果白名单 `SESSION_EFFECTS` / `NEW_EFFECTS` 与 B34 的规格表项改为 `BestHandOnly`；§4.6 例改为 400、900、600 → 400、900、900（照常累加 1,900；第二手 1,000 → 达标）；Y090 的说明改写（输入与期望不变） |
| `stageScoreAfter` 样例 | 20 条 `SS-01`–`SS-20`，标签覆盖 §9 独木桥一行（第一手、更高、相等、更低、不生效时累加、超过 64 位）与 §4.6 例、零分、破咒符解除；全部手写期望 |
| 计分样例 | 2,215 条的输入与期望逐条不变（比较脚本：只有 Y090 的 `description` 变了）；B34 的 2 条（Y090、V111-L10-P400）照常计分，`BestHandOnly` 不进计分器 |
| C# 对拍 `V112GoldenTests.cs` | `FunctionKinds`、比较 / 不比 / 输入字段表、`stageScoreAfter` 调 `ControllerRules.StageScoreAfter`、前缀 `SS-`、下限 20、函数样例总数下限 53 → 62；字段形状测试另要求三个分数是规范十进制串、至少一条超过 64 位 |
| `RulesTests.GoldenJson_AllOriginalNullTokensAreAccountedFor` | 删 `submissionDiceLimit` 的 null 许可（`requestedDice`/`accepted`）；`stageScoreAfter` 没有 null |

运行结果（2026-11-29，Windows，.NET 10）：`python tools/v112_golden.py write` 与 `check` 通过（2,215 条；函数 21 / 9 / 20 / 12）；`python -m unittest tests.test_v112_golden -v` 24/24；规则宿主 `RulesNUnitValidation` 4,096/4,096（含 `GOLD112-FN-SS-01`…`SS-20`，没有 `SL-`）。会话宿主与表现宿主这次没有运行（协调者同时在改 `Core/Session`、会话测试与 `UI/`）。结果绑定的文件：`GoldenScoresV112.json` SHA-256 `616aa0a9…`，记录的 `RULES_DELTA.md` `0ba989ea…`、`P0Config.json` `bd9f17a6…`（第一次 `write` 之后协调者又改了 RULES_DELTA §7.1、§8 的措辞，§4.6 没变；重跑 `write` 只换了这一个哈希，期望值不变）。规格或配置再改时要重跑 `write`，否则 `check` 与 `test_check_files_match_the_generator` 会因哈希失败。

反向检查（临时目录里的副本，一次改错一处 `StageScoreAfter`，工作检出里的 `Core/` 没有动）：

| 改错 | 规则宿主 4,096 里失败 |
| --- | --- |
| 按字符比较（`string.CompareOrdinal`） | 3：`SS-05`（400 与 1000）、`SS-09`（9 与 10）、`SS-16`（10^20 − 1 与 10^20） |
| 用 `long` 取较大者 | 5：`SS-14`–`SS-18`（2^63 起的大数） |
| 不看标志、总是相加 | 9：`SS-02`、`03`、`05`、`06`、`09`、`14`–`17` |
| 不看标志、总是取较大者 | 4：`SS-04`、`SS-13`、`SS-19`、`SS-20` |

没有验证：Unity EditMode；会话里“提交后本关得分按 `StageScoreAfter` 更新”、绝地反击冻结的提交前本关得分、结算回执与最高过关倍数读的值（属于会话，不在纯函数样例里，见 `W4_OPEN_READINGS.md` 末表）。

## 10. 万籁俱寂第二版（2026-11-29）

B37 万籁俱寂由 `EnchantSilence` + `DisableRandomPerHand`（`amount` 1）改为 `EnchantSilence` + `SealHighest`（`amount` 0），依据 RULES_DELTA §3.3 B37 行、§3.5 末段“万籁俱寂第二版”、§4.1（标题加 B37）、§4.4（只剩 B25）、§8、§9 新的“万籁俱寂”一行；用户 2026-11-29 选“附魔失效 + 出头鸟”。配置 `P0Config.json` 已由协调者重生成。规则按 §4.1 与 B06 沉默（v10 RULES_SPEC 的 `EnchantSilence`：基础分、加成附魔不触发，提交、投掷附魔不给次数，不占栏位不受影响；v111 A21），生成器的计分器本来就支持这两个效果，没有改计分代码。本次没有读或运行 `Core/`、`UI/`、`Runtime/`、`Tests/` 的代码来定期望值；反向检查（下文）在期望值写定之后才读 `ScoreCalculator.cs` 找改错的位置。

| 项 | 改动 |
| --- | --- |
| 生成器规格表 | `SPEC_MODIFIERS["B37"]` = 第 8 周期、档 4、`["EnchantSilence", "SealHighest"]`、不核对 `amount`（§3.3 没写数量，与 B05、B39 相同）。旧配置（`DisableRandomPerHand`、`amount` 1）现在在配置检查处报错 |
| 读法 | W4-01（万籁俱寂的旧名单正式局不会出现，第二版不再失效卡牌）、W4-07（`amount` 的读法去掉 B37）、W4-08（只剩缴械；万籁俱寂新样例名单为空）。`W4_OPEN_READINGS.md` 同步，另把末表“缴械 / 万籁俱寂：读档不重抽”改为只写缴械 |
| 退役 | `Y084`“万籁俱寂 附魔静默且本手抽中第 3 张”（B37 带每手名单，108）与标签“万籁俱寂:静默与本手失效”。编号不复用：生成器在原位置跳过 84，`Y085`–`Y090` 的编号与内容不变 |
| 新增 | `Y091`–`Y095`，见下表。§9 标签改为“万籁俱寂:静默与封印同时 / 并列取最左 / 黄金面 / 再计 / 不占栏位照常”，覆盖检查逐条要求 |
| 缴械 | `Y071`–`Y083` 与 `HD-01`–`HD-09` 不变，§9 缴械一行的 11 个标签都仍由 B25 样例覆盖 |
| 带入的旧输入 | 6 份 B37 输入（`V111-Q258`、`V111-L10-P295`、`P296`、`P297`、`P422`、`P445`）的输入不变，期望按第二版重算（多了封印；分数依次 282 → 252、517 → 462、34 → 24、282 → 252、183 → 129、188 → 0），说明由“只抽 1 件”改为“p1.1.2 正式局没有失效名单”。与 HEAD 的样例文件逐字段比较：共有的 2,214 条里其余 2,208 条完全相同，`functions`、`unlock` 完全相同；文件头只变了条数、三条读法与 `RULES_DELTA.md`、`P0Config.json` 的哈希 |

新增样例（全部手算，`handChecks` 与参考实现一致；去掉任一效果，五条的分数都变）：

| 编号 | 输入 | 期望 | 去掉封印 / 去掉静默 |
| --- | --- | --- | --- |
| `Y091` | 3 蓝、3 蓝、5 蓝、4 红、2 蓝；稳稳乘数（加成附魔）、稳稳分数（基础分附魔） | 封第 3 颗的 5；(12 + 30) × 2 × 3 = 252；`enchantBaseAdd` 0、`enchantAdditiveCount` 0 | 282 / 513 |
| `Y092` | 2 蓝、6 红、3 蓝、6 蓝；蓝色价值、稳稳乘数（加成附魔） | 两颗 6 封左边的红 6；贡献 11、0、12、15；38 × 2 × 3 = 228（封右边的会是 174） | 264 / 342 |
| `Y093` | 6 蓝（黄金面）、4 蓝、4 蓝；稳稳乘数（加成附魔） | 封 6、贡献 0，黄金 +0.5 照给（`dieIndex` 0）；8 × 2 × 3.75 = 60 | 105 / 84 |
| `Y094` | 6 蓝、6 蓝、1 蓝、3 蓝；一马当先（基础分附魔）、小小回声 | 封左边的 6，再计次数 [1, 0, 1, 0] 照记；(0 + 6 + 1 × 2 + 3) × 2 × 1.25 = 27.5 → 27 | 57 / 65 |
| `Y095` | 同 `Y091` 的骰；留白、稳稳乘数（不占栏位）、稳稳分数（基础分附魔），普通栏位 5 | 不占栏位照常：占 2 格、空 3 格，留白 +3.75；(12 + 30) × 2 × 6.75 = 567（不占栏位也被静默会是 462） | 634 / 769 |

运行结果（2026-11-29，Windows，.NET 10）：`python tools/v112_golden.py write` 与 `check` 通过（2,219 条 = 新增 94 + 带入 2,125，剔除 32/2,157；函数 21 / 9 / 20 / 12；钥匙串 13；手算 94；§9 / §4 条目 56）；`python -m unittest tests.test_v112_golden -v` 25/25（新增 `test_b37_second_version_silences_enchantments_and_seals_the_highest_die`）；规则宿主 `RulesNUnitValidation` 4,100/4,100（4,096 − 1 + 5）。会话宿主与表现宿主这次没有运行（协调者同时在改会话测试与 `UI/`；表现宿主的 `DISPLAY111-<id>` 读全部计分样例，会随之少 `Y084`、多 `Y091`–`Y095`）。结果绑定：`GoldenScoresV112.json` SHA-256 `93b76398…`，记录的 `RULES_DELTA.md` `09231f06…`、`P0Config.json` `879f1cac…`、生成器 `64876325…`。规格或配置再改时要重跑 `write`。

C# 对拍的改动：`V112GoldenTests` 的新增样例下限 90 → 94（手算样例下限随之）、`GoldenV112_FileIsTheP112SetWith2215UniqueCases` 改名为 `…With2219UniqueCases`；`ScoreExplanationTests.Trace_EveryOtherP112GoldenInputAlsoRebuildsStepByStep` 下限 2,055 → 2,059。`RulesTests` 不用改（null 计数按文件现算，`Y093` 的手算 `additiveEntries` 里颜色与黄金两条的 null 已在许可之内，宿主通过）。

反向检查（临时目录里 `Core/Rules` 与规则测试的副本；副本不改错时 4,100/4,100；工作检出的 `Core/` 没有动，`git diff -- DicePrototype/Assets/Game/Core` 为空）：

| 改错（`ScoreCalculator.cs` 副本） | 规则宿主 4,100 里失败 |
| --- | --- |
| B37 下不看 `SealHighest`（`fx("SealHighest") && s.modifierId != "B37"`） | 17：`GOLD112-Y091`–`Y095`；带入的 `GOLD112-V111-Q258`、`L10-P295`、`P296`、`P297`、`P422`、`P445`；`GOLD10-P295`、`P296`、`P297`、`P422`、`P445`；`Trace_EveryOtherP112…` |
| B37 下不看 `EnchantSilence`（`silence = fx("EnchantSilence") && s.modifierId != "B37"`） | 11：`GOLD112-Y091`–`Y095`；`GOLD112-V111-Q258`、`L10-P295`、`P445`；`GOLD10-P295`、`P445`；`Trace_EveryOtherP112…`（解释的冻结基础分 / 加成与计分器不一致） |

Python 一侧同样有手算核对：`test_hand_checks_fail_when_the_rules_are_wrong` 把配置里 B37 改成只有 `EnchantSilence` 或只有 `SealHighest` 时，`build_new_cases` 在 `Y091` 报“hand-computed score='252'”。

没有验证：Unity EditMode；会话宿主与表现宿主；会话里万籁俱寂的提交预览封印标记（§8）。
