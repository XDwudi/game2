# V1.1.7 规则包 R1：测试改动表

规矩沿用前几版：不删失败的测试，不放宽阈值；改一条既有断言必须指到规则条目，改前改后都写在这里。规则依据是 [RULES_DELTA.md](RULES_DELTA.md)。编号从 T-101 开始。

## 1 动规则之前：V1.1.5 复核修正带来的夹具改动

基线（2026-12-24，提交 `f6cfbedd1`，没有任何规则改动）：规则宿主 5,455/5,455；会话宿主 717/775，失败 58；表现宿主 3,022/3,025，失败 3。

61 条失败是同一个原因：`ValidateGoldChain`（正式对局里，每条命令回执的金币要和前后回执、钱包接得上）是 V1.1.5 时写的，只跑过当时的夹具。V1.1.6 新加的夹具把调试工作区改回正式对局时直接写 `x.gold = 200`，最后一条回执没有跟着改，于是读档被拒。61 条都停在夹具自己造状态的那一步，没有一条是游戏命令走出来的。无尽、合成、钻石升级的金币都在命令回执里（`MergeEnchantmentCashed`、`LootGold`、`RecycleBonus`），和这条检查没有冲突。

| 编号 | 夹具 | 改前 | 改后 | 依据 |
| --- | --- | --- | --- | --- |
| T-101 | `SessionTestSupport` | — | 新增 `LastReceiptLeavesTheGold` 与 `EditNormal`：夹具改了金币时，最后一条回执的 `goldAfter` 一起改成钱包里的数 | V1.1.5 复核第 7 轮 F20（同 T-049 的做法） |
| T-101 | `V116DiamondSessionTests`、`V116MergeSessionTests`、`V116EndlessMainLineTests`、`V116EndlessSessionTests`、`V116StartingSetSessionTests` 的 `Normal`、`NormalShop`、`Then`，和一处直接 `Edit(Shop(), …)` | 只写 `x.gold` | 走上面两个入口 | 同上 |
| T-101 | `V116EndlessSessionTests` 的 E04、E05 两条、`…E05_AMergeInEndless…` | 先领战利品，再把金币写成 500 / 999 | 先给金币再领战利品，领取的回执自己就对得上；断言没有改 | 同上 |
| T-101 | 表现宿主 `V116ShopLootViewTests.Edit` | 只写 `x.gold` | 金币变了就改最后一条回执 | 同上 |

没有改任何断言的期望值。改后：会话宿主 775/775，表现宿主 3,025/3,025。

PlayMode 夹具不在本包可写范围，也没有运行：`V116ShopLootPlayModeTests` 的 `W7bEdit116` 用同样的写法给正式对局 50 或 200 金币，预计会遇到同一条拒绝，集成时要照 T-101 补。

## 2 跟着规则改的既有断言

先跑再改：会话层改完、旧测试没动时，规则宿主败 11 条、会话宿主败 19 条、表现宿主败 24 条，全部落在下表里，没有别的失败。黄金样例文件、`E07ControlReplayV116.json`、`evidence/v116/balance/w9_*.json`、旧录制摘要一个字节都没有改。

| 编号 | 测试 | 改前 | 改后 | 依据 |
| --- | --- | --- | --- | --- |
| T-102 | `V09GoldenTests`、`V10GoldenTests`、`V11GoldenTests`、`V113GoldenTests` 的文件头检查 | 样例文件头的配置版本 = 配置里的版本 | 样例文件头仍须是 `p1.1.6`（新写死，不再跟着配置走），配置须是 `p1.1.7`（`V113Golden.RulesVersion`） | 1-a；9 的 R-3（样例不重写，逐例相同） |
| T-103 | `V111ScoringTests`、`V112BossModifierTests`、`V116RulesTests`、`V06SessionTests`、`V111ShopTests`、`V116SessionTests` | 配置 `p1.1.6`、存档结构 12 | `p1.1.7`、13；“不认识的版本”里加上 `p1.1.6` 的配置和存档、结构 12 | 1-a、1-b |
| T-104 | `V116RulesTests`：骰组清单、骰数、颜色等级、送卡、栏位、投掷次数、骰子总数、越界报错的骰组名 | 六套，骰数 5,5,5,5,4,6，合计 30；阶梯送 C83、人海送 C70，红蓝两套颜色等级 +2，精兵多投一次；报错用 `crowd` | 七套，骰数 5,5,3,5,5,5,5，合计 33；都不送卡、不加等级、不多投；报错用 `gold` | 4、4-a 到 4-d |
| T-104 | `V116StartingSetRulesTests`：清单、阶梯第 3 颗、颜色等级 | 旧清单；第 3 颗 3,3,4,4,5,5；红组等级按 `red` 读 | 新清单；第 3 颗 3,3,3,4,4,4；颜色等级的读法改在测试里现配的骰组上验 | 4、4-b、4-d |
| T-104 | `V116StartingSetSessionTests` S01（每套开局的样子） | 六套旧表 | 七套新表，另外核对特性、黄金面、八面编号 | 4 |
| T-104 | 同一文件里“骰组能带什么”的各条（送卡入账、颜色等级、多投一次、栏位上限、C157 等） | 跑在 `blue`、`crowd` 和旧的 `ladder`、`elite` 上 | 断言不变，跑在同一份旧骰组上：`P116Recordings.PutSet` 把 p1.1.6 的骰组写进测试配置。这些字段还在配置里，只是正式的七套不用 | 4-d（正式不用）；机制没有删 |
| T-104 | 同一文件的未知骰组、C157、买栏位 | — | `blue`、`crowd` 加进未知骰组；C157 加 `elite`（3 颗，4 点/1 点）和 `oct` 两例；加 `elite` 从 4 买到 6 | 4-e、4-i、4 |
| T-104 | `V116NewRunViewTests` 的骰面、投掷次数、送卡 | 每颗 6 面、编号 F0x、都不是黄金；精兵投 4 次；人海最多 6 栏；阶梯、人海写“开局卡” | `oct` 8 面、编号 E0x；`gold` 的 6 点面是黄金；每套投 3 次、都没有开局卡；“开局卡：…”和多投一次改在测试配置上验 | 4、4-c、4-d |
| T-105 | `V111StageTests` 两处明星点数越界 | 7 被拒 | 9 被拒 | 7-c（明星点数 1–8） |
| T-106 | `V116EndlessMainLineTests`、`V116StartingSetSessionTests` 的状态全文、`V116E07ControlReplayTests` | 直接比全文 | 比之前把三处还原成当时的写法：版本号、结构号、为空的 `trait` 不写。`trait` 不为空时不略去，会比出不同。所有旧摘要原样通过 | 1-a、1-b、3（新增字段）；9 的 R-1 |
| T-107 | `V116ReleaseTraceTests` | 只在 Unity 里跑，要求记录的版本等于当前版本 | 三份标准骰组记录在 .NET 宿主里逐步重放（322、435、519 步），每步比状态哈希、阶段和关；五份别的骰组记录跑在 `PutSet` 写回的旧骰组上，同样逐步比 | 1-d；9 的 R-1 |
| T-108 | `V115DifficultyRecordTests`、`V116SetRecordTests`、`V116EndlessRecordTests`、`V116CardFaceViewTests`、`V116NewRunViewTests` | 六套；`blue`、`crowd` 当作已知骰组 | 七套；测“已知骰组”的地方 `blue` 换成 `pairs`、`crowd` 换成 `oct`，记录文件全文按新顺序；六套换成七套 | 4、4-f、4-g |

T-107 要注意：以前调用的 `Art073CaptureTour.VerifyCoreTrace116` 现在没有 EditMode 测试调用。它只认当前版本的记录，等 p1.1.7 的发布记录录好后再接回去。

## 3 新增的测试

| 文件 | 内容 |
| --- | --- |
| `Session/P116Recordings.cs` | 不是测试，是上面 T-104、T-106、T-107 共用的还原办法 |
| `Presentation/V117TraitViewTests.cs` | 特性的名字和读数、七套骰组的格子、失效的偏好读成标准、回执里特性单独成来源（六套各一例触发、五套一例不触发） |
| `Presentation/V116SetRecordTests.cs` 里加一条 | p1.1.6 记录里的 `blue`、`crowd` 不读、原文保留 |
| `Rules/V117Hand.cs` | 不是测试：一行写一手（`E7r` 是八面骰 7 点面朝上、红），只搭提交快照，不算分 |
| `Rules/V117ScoreTests.cs` | 第 2.4 节的表逐行（每行至少两例，含 7、8）；两种骰子混着交 41 例；特性触发、不触发、与同类卡和 C41、C47、C151、C152、C161 并存、成长减半与倍率减半；一条测试数每类的例数，不够就失败；C119 一星与钻石、C118、C126、C127 的改面计划；C161 数不到特性 |
| `Rules/V117DieKindTests.cs` | 种类、对面、点数上限；概率向量（标准、纹理、不等权重、I04、I05、C34、C35、两种偏向同时）；两种骰子与七套骰组的配置，以及配置检查的拒绝；预算与图鉴读特性 |
| `Rules/V117ReferenceTests.cs` | 给独立参考的对拍入口：读 `cases` 与 `functions.probability`，写出全部计分字段；用 `GoldenScoresV116.json` 的全部样例核对写出的字段一个不少 |
| `Session/V117DiceSessionTests.cs` | 精雕、C36、C37、C115、C120、C121、C126、C127、C123、C119 在两种骰子上；C07 两个方向（钻石、临时骰、养成计数、本手记录）；C07 之后同一手的其他改面；I03、I04；明星点数；商店与 C116 的骰子逐次抽签；报价；L5；临时骰 |
| `Session/V117TraitSessionTests.cs` | 六个特性第一手就计分；C81、C83 跨关成长；成长减半时的读数；带进无尽；货架、刷新、L1、L2、C112 不出同名卡（按抽签范围核对）；B25 抽不到；工作台没有特性；读档校验正反例；七套骰组存档往返 |
| `Session/V117ItemUseTests.cs` | “这件道具现在能不能用”的查询：13 件道具各有能用和不能用的例子，原因与命令拒绝时的文字相同；17 种局面 × 13 件，查询说能用时命令必须成功，说不能用时命令必须用同一句话拒绝（I03 给合法目标；I13 用撤回命令核对，只比能不能用，不比文字：还没掷骰时查询说“掷骰后才能撤回已锁定的骰子。”，命令说“当前阶段不能执行此操作。”，独立复核 V1-03）；I03 骰池不足 2 颗时先说这一条，给错目标时的旧句子不变；查询前后状态序列化后逐字相同、没有写存档 |

`V113GoldenTests.cs` 的 `V113Golden.Snapshot` 能多读两样东西：输入里可选的 `trait`，和面编号 `E01` 的合成骰。原有样例和断言没有动。

## 4 Python 侧（`tests/`）

配置换成 p1.1.7 后，先不改测试跑了受影响的 19 份：7 份失败，其余通过。5 份改在下表；另 2 份（`test_v21_title_chars`、`test_v21_linebreak_words`）要改的是字体用字表和断行词表，不在本包可写范围，见 [R1_NOTES.md](R1_NOTES.md) 的“集成时要做的事”。

| 编号 | 测试 | 改前 | 改后 | 依据 |
| --- | --- | --- | --- | --- |
| T-109 | `test_v116_config` | 正在用的配置与文字 = p1.1.6 生成器的输出 | 两包改法相同，合并时取 S1 的版本，见 [TEST_CHANGES.md](TEST_CHANGES.md) S1.1 | 1-a；与 V1.1.6 当时对 `test_v115_config` 的做法相同 |
| T-109 | `test_v116_diamond_text` | 读正在用的配置与文字 | 读 p1.1.6 生成器的输出，断言没有改。同一套检查在 `test_v117_rules` 里对正在用的 p1.1.7 文件再跑一遍，只替换三处期望（C118、C119 的说法，C126 的长句） | 5；2.2-d |
| T-110 | `test_v116_delivery` 的内容检查 | S1 改成在发行提交 `fc8c471b0` 的文件上跑，审核条件不变；存档结构号写错的反例从正在用的配置改出来 | S1 的做法保留。另加一条：正在用的文件已是 p1.1.7，发布检查必须拒绝。反例改从发行配置改出来，这样只差结构号一处 | 1-a、1-b；与 V1.1.6 当时对 `test_v115_delivery` 的做法相同 |
| T-110 | `test_replay_v116` 的配置差异与记录两条 | 与工作树的配置比 | 两包改法相同，合并时取 S1 的版本（发行提交 `fc8c471b0`） | 1-a |
| T-111 | `test_v116_balance_sim` | 配置 `p1.1.6`；`Opposite` 在模拟器的替身文件里；目标候选脚本认两个版本 | 配置 `p1.1.7`；`Opposite` 在两边共用的 `DieKinds.cs`；脚本认三个版本。新增四条：预算与来源都带特性、不手拼六面编号、`verify` 覆盖八面骰与六个特性、`run` 输出 8-b 与 8-c | 2.1、3、8 |
| T-112 | `test_v117_config` `test_only_text_differs_from_the_shipped_p116_configuration`（S1 写的） | 与 p1.1.6 没有任何非文字差异，版本 `p1.1.6`、结构 12；钻石文字目录一字不差 | 换成两条。`test_every_difference_from_the_shipped_p116_configuration_that_is_not_text`：非文字差异逐项写死，只有版本 `p1.1.7`、结构 13、`dieKinds` 两种骰子、C34 的 `targetPips`、`startingSets`；骰组新旧两份清单逐面写死。`test_only_the_named_cards_changed_in_the_catalog`：文字目录只许写死的 16 张卡有改动，只有 C07、C80、C127 多了说明行 | 1-a、2.1、2.3-e、2.5、4、5、6 |
| T-112 | 同一文件 `test_the_five_new_names_and_nothing_else_changed` | 名字或文字有变的条目 = 五个改名加 B27、B33 | = 上面 7 条加规则包改字的 22 条，两份清单都写死 | 5 |
| T-113 | 合并 S2 与五条待定答复（协调者，2026-12-25）：`test_v117_config`、`test_v117_rules`；`test_v116_diamond_text` 取 R1 的版本 | R1 与 S2 各自的变动清单；B40 与 p1.1.6 相同；O08“最多 7 个”；C126 钻石在长句名单里 | 变动清单取两边的并集，仍逐项写死；B40 核对新句子；O08 改新句，另核对七套骰组都正好能加 2 个栏位；C126 改短后离开长句名单；S2 对 C110、C111、C114、C116 的期望移到 `DiamondText117Tests` | RULES_DELTA 5、2.2-c；S2_FIXES F2–F4 |

新增 `test_v117_rules.py`：七套骰组的名字和短句按规则文档写死；卡牌、骰子、道具、首领的句子写的数与规则数字一致；没有不分种类的句子还写着“6 点”“六个面”；改过的句子不超长；底稿不对时生成器报错；钻石文字的全部检查对正在用的文件再跑一遍。
