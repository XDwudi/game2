# W9C 记录：PlayMode 全量诊断失败逐项处理

任务书：[briefs/W9C_PLAYMODE_TRIAGE.md](briefs/W9C_PLAYMODE_TRIAGE.md)。执行：Claude（子代理），2026-12-07，分支 `codex/v1.1.5`，起点 `129e0022`（含协调者的修复 `2c269f5d`）。输入：`artifacts/cache/v115/play_full_1080_diag.log` 与同一次运行的 NUnit 报告 `evidence/v115/unity/nunit-20261207-105751.xml`（458 通过、104 失败）。

## 1 结论

| 类别 | 失败数 | 处理 |
| --- | --- | --- |
| A 演示场景的权威例子（钉值） | 56 | `Art07Fixtures` 改为 p1.1.5 的值，Burst 场景五条 42 → 56 级；读这些数的测试同步（T-026）。之后又暴露两处：连击边缘的档 3 场景（T-041）、C47 情境的固定流状态（T-035） |
| 协调者已修（`2c269f5d`） | 9 | 复跑全部通过；其中 `PLAY_IndependentTutorial…` 过了开头后又碰到一个钉住 p1.1.4 的练习手得分（T-042） |
| B 其余钉值 / 内容变化 | 30 | 逐个改为由规则、配置、`CARD_TEXT.md` 或 W4 独立参考推出的期望（T-027–T-040） |
| C 美术待办 | 9 | 未改；原因核实为 C159–C161 没有插画 / 图标（及随之的内容数 184 钉值），见 §4 |
| 合计 | 104 | |

日志里的 104 个失败**没有一个是 `Game/UI/**`、`Game/Runtime/**` 的真缺陷**（`Runtime/Verification/Art07Fixtures.cs` 是测试与截图巡游用的演示场景，`Art073CaptureTour.cs` 只改了注释）。按任务书在 1280×720 复跑改过的用例时发现**一个真缺陷**（不在 1080p 日志里）：新局面板难度卡的小字在 1280×720 低于 13 px（SC-05、RES02），已修（`GameApp.Difficulty115.cs`，F-002，§2.4）。断言数量没有减少（几处增加，见 T-026、T-027、T-039）。

提交：`1e386697`（A：T-026、T-041）、`80b30193`（B：T-027–T-040、T-042）、本记录所在的提交（F-002、T-036 修订）。

## 2 逐项

“登记”指 [TEST_CHANGES.md](TEST_CHANGES.md) 的编号。

### 2.1 A：演示场景（56 个）

失败消息：`G147 fixture differs from the authoritative example`（49 个）、`Burst08 fixture differs…`（`PLAY_ART07_FINAL_ComboKeeps…`、`…HighestTenCards…`）、`Burst09 fixture differs…`（`PLAY_ART073_*` 两个）、`Burst08 final presentation is not the top tier…`（`PLAY_V11_W11b_FormulaChipRowFitsWithTheLongestNamesAt150`）、`The halved-hand … unexpected score`（`PLAY_ART07_FINAL_SkipKeepsZero…`）、“NormalHighest: G147 …”（`PLAY_V11_AX01_…`），共 56。原因：钉值——场景自检与测试读 p1.1.4 的 79380 / 510300 / 120。

| 场景 | p1.1.4 | p1.1.5（手算，算式写在 `Art07Fixtures.Submit` 注释） |
| --- | --- | --- |
| G147 | 79380，×2205 | 36 × (五条 4 级 28 + 全蓝 4 级 5) × (1 + 2.5 + 3) × (3 × 3) = **69498**，×3861/2，档 4，连锁 4 |
| Burst08 / Burst09（五条 42 → **56** 级） | 510300，×14175 | 36 × (12 + 56 × 4 + 5) × 6.5 × 9 = **507546**，×28197/2，档 5；Burst09 ≥ 5 万的 10 倍 |
| 减半手（五颗蓝 2，各级 0，千年老二 / 存钱罐 / 牌型提升 / 蓝色扩散） | 120 | (10 + 2 × 3) × (五条 12 + 全蓝 0 级 1) × 1 × 1/2 = **104**，×13/2，档 0 |

实现与手算一致（未查出实现差异）。

随后暴露、在 B 轮修好的两处：

- `PLAY_ART071_COMBO_RealTiersUseAuthoredEdgeRingArcsAndGoldWithoutCoveringInk`：档 3 的场景只放一张稳稳乘数，p1.1.5 下 33 × 3 = 99 是档 2。改放两张：33 × 5 = 165（档 3）。钉值，T-041。
- `PLAY_V114_CARD04_RealPlayShelfOwnedAndL1CardTooltipsAgree`：见 2.2 的 C47 情境，T-035。

### 2.2 B（30 个）与协调者已修的一个后续

| 用例 | 原因 | 改法 | 登记 |
| --- | --- | --- | --- |
| `PLAY_ART07_ResultReloadIgnoresNonSubmitPlaceholdersAndPreservesExactStatistics` | 钉值：单颗骰牌型倍率 ×1、颜色在加成里；修好后又见结果页种子行没写难度 | 单颗骰是散点，颜色进牌型倍率（蓝 ×2、红 ×2.5），加成 0；最高倍率 = 牌型倍率；种子行“种子 N · 一档” | T-027 |
| `PLAY_ART07_ScoreStructureChosenItemAndZeroReasonRemainIndependent` | 钉值 60 | 12 × (10.5 + 1) × 1/2 = 69 | T-028 |
| `PLAY_V10_BossStageDisablesCardsShowsItsModifierAndPaysLootInTheShop` | 钉值 10584 / 4914 / 4536 | 10206 / 4738 / 3402（全红 +1.5 进牌型倍率） | T-029 |
| `PLAY_V10_ShopButtonAndStageSelectShowTheThreeStagesOfTheCycle` | 钉值：目标 320 / 480 / 500 | 读本局难度的 `StageNormalTarget` / `StageRiskTarget`（一档 240 / 360 / 400） | T-030 |
| `PLAY_V112_U11_ColourRowsOfTheShopAreWhole` | 文字：有意改为“牌型倍率” | 行与悬停按“牌型倍率”，值由配置算出；“牌型倍率”四字不断开 | T-031 |
| `PLAY_V114_FOURTEEN_ApprovedFirstSentencesOnActualShelfHover` ×6 | 文字：C36、C37、C40、C84、C85 的首句 | 按 `CARD_TEXT.md` 现行首句 | T-032 |
| `PLAY_V114_PICK_BackgroundShelfWordsStayWholeThroughBothPickers` ×6 | 货架：卡池 153 张后种子 5000 第一家店是 C21、C27、C101、C34 | 期望取自 W4 独立参考 `shelf(cfg, 5000, 1)`（去掉三张新卡同一程序得 p1.1.4 的 C21、C29，核对过程序） | T-033 |
| `PLAY_V114_PICK_SwissPickerPaperKeepsCompleteBackgroundWords` | 货架：OFFER_00007 变成“顺子”，“三条带一对”到了 OFFER_00008 | 测试对调这两行的内容与价格，探针仍是第一行的“三条带一对” | T-034 |
| `PLAY_V114_CARD05_ActualShelfAndDetailUseOneDesignAndOneQuote`（及 A 里的 `CARD04`） | 货架：固定流状态 12 / 16 不再出 C47 | 真实生成器，从流状态 1 往上取第一个出无附魔 C47 的（上限 4096） | T-035 |
| `PLAY_V114_RES01_RES02_RES03_RES04_RES05_RES06_WindowInspection` | 货架：检查表按编号找 all_red，这家店已没有 | 两件升级改为取这家店自己的升级（现在是顺子、三条带一对），I08、O04、O08 不变。先试过检查全部六件：720p 下 I07 的两行说明按设计放不全（原表正因此不含它），所以仍不含 I07。720p 下另见 §2.4 | T-036 |
| `PLAY_V15_SE01_SE07_LootForegroundLayoutAndInk` ×6 | 战利品：现在含控制欲 C47，它的面值按设计分两个角标，测试只读第一个 | 所有在场角标按顺序连起来等于 `faceValue` | T-037 |
| `PLAY_V15_SE14_NormalMenuContinuesLiveOrdinaryAndBossReceipts(100)`、`PLAY_V15_SE15_OrdinaryReceiptBlocksSecondPointerAtSamePosition` | 轨迹：`tests/fixtures/v114/trace_p114_5000.json` 是 p1.1.4 的 | 改读 W6 的 `evidence/v115/balance/trace_p115_D1_5000.json`，另断言轨迹难度 = 本局难度 | T-038 |
| `PLAY_V16_PauseAndStyleLegendRespectTextBoundsAndSession` | 文字：暂停菜单多了“难度 一档” | 期望加第三行；另断言三行不截断、不超框 | T-039 |
| `PLAY_V24_TX06_HandUpgradePreservesPriceLevelsAndActualMultiplier` | 钉值：一对 ×3.5 → ×4.25、+0.75 | 由配置算出 ×4.5 → ×5.5、+1 | T-040 |
| `PLAY_IndependentTutorialCompletesRealPurchaseAndPreservesFormalRun`（协调者已修的一个，过了开头后） | 钉值：练习手一对 ×2、得分 50 | 一对 ×2.5，得分 floor(25 × 2.5) = 62（仍达标） | T-042 |

协调者已修的其余 8 个（`PLAY_ShopPurchaseFooter…`、`PLAY_V05_Qualified…`、`PLAY_V11_TEXT_Practice…`、`PLAY_V24_SC16_SE04_*` 五个）在复跑里直接通过（`PLAY_V24_SC16_SE04_` 片段另匹配到 Swiss 与 `Default_LootDieNamesAtOppositePrintedPoses`，共 7 个，全部通过）。

### 2.3 判断依据的补充

- “同一货架、同一战利品”类：原因都是卡池从 150 张到 153 张后，同一流状态抽出的东西变了（商店抽法照旧，RULES_DELTA §1 范围外）。T-033 的新期望不是抄运行输出，而是 W4 独立参考算出的（`tools/v115_golden.py` 的 `shelf()`；`check_shelf_procedure` 已核对它去掉三张新卡后复现 p1.1.4 的八组向量）；运行结果与之相同。
- T-037 的“两个角标”是现有设计（`GameApp.BadgeLines114` 在“ 得分 ”处分行，`PLAY_V114_CARD05` 也断言 C47 是 `State` + `State1`），不是缺陷。

### 2.4 1280×720 复跑发现的真缺陷（F-002）

`PLAY_V114_RES01_…`（01-new-run 页）与 `PLAY_V24_SC16_SE04_*`（六个风格）在 1280×720 失败：新局面板难度卡的状态（17 单位）、说明（17）、终关目标（18）在 0.667 的画布缩放下字身只有 11.33 / 12 px，笔画高度 11 / 12 px，低于 SC-05 与 RES02 的 13 px。这是 V1.1.5 新界面的缺陷（1080p 日志里看不到，因为 1080p 下是 17 / 18 px）。

修正：这三处改用 `UiKit.ReadableSize114(原尺寸, 14)`（项目里小字的既有做法）——1920×1080 下尺寸不变（CP1 截图的样子不变），窗口缩小时字身不小于 14 px（1280×720 下 21 单位）。按 `DiceChinese` 字形宽度估算，最长的终关目标“终关目标 460,000,000”在 21 单位约 205 / 212 单位宽，状态“通关四档后解锁”约 147 / 150；`PLAY_V115_D05_TheDifficultyRowFitsTheDialogAndEveryTextStaysInItsCard` 在 720p 通过（不溢出、笔画在框内），截图 `artifacts/cache/v115/screens/newrun-1280x720-default.png` 目视检查过。正文只用默认字体（各风格的字体只用于标题），所以六个风格的宽度相同。CP1 材料里的 [1280×720 截图](cp1/newrun-1280x720.png) 是改之前的，小字比现在小。

## 3 过滤运行

命令（每次运行前后 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`）：

```text
powershell -File tools/unity_windowed_tests.ps1 -GameView <尺寸> -Filter "<用例名，逗号分隔>" -Log artifacts/cache/v115/w9c/<日志>
```

| 运行 | 尺寸 | 源 | 用例 | 结果 | 日志 / NUnit 报告 |
| --- | --- | --- | --- | --- | --- |
| A1 | 1920×1080 | `129e0022` + A 的改动 | A 的 56 个 | 54 / 56（档 3 场景、CARD04） | `runA1.log`，`nunit-20261207-111520.xml` |
| B1 | 1920×1080 | 加 B 的改动与 T-041 | B 的 30 个 + 档 3 场景 + CARD04 + 协调者已修的 4 个 + `PLAY_V24_SC16_SE04_` 片段 7 个 = 43 | 41 / 43（ResultReload 的种子行、练习手） | `runB1.log`，`nunit-20261207-113447.xml` |
| C1 | 1920×1080 | 加 T-027 种子行、T-042 | 这两个 | 2 / 2 | `runC1.log`，`nunit-20261207-113927.xml` |
| D | 1280×720 | `80b30193` | A 的 56 个 + B1 的 43 个（去重 97） | 90 / 97：`RES01`（难度卡小字、I07 说明）与 `PLAY_V24_SC16_SE04_*` 六个（难度卡小字），见 §2.4 与 T-036 | `runD720.log`，`nunit-20261207-120107.xml` |
| E720 | 1280×720 | 加 F-002 与 T-036 修订 | `RES01`、`PLAY_V24_SC16_SE04_`（7）、`PLAY_V115_D0`（D02 ×2、D05、D06 ×2） | 13 / 13 | `runE720.log`，`nunit-20261207-121014.xml` |
| E1080 | 1920×1080 | 同上 | 同上 | 13 / 13 | `runE1080.log`，`nunit-20261207-121854.xml` |

合起来：A、B 两组改过的 97 个用例在 1080p 全部通过（A1 + B1 + C1，后两轮补的是前一轮暴露的点）；在 720p，D 的 90 个通过、7 个经 F-002 与 T-036 修订后在 E720 通过。D 之后只改了难度卡的字号与 RES01 的检查表，受影响的就是 E 轮的 13 个，所以 A、B 的其余用例没有在 F-002 之后再跑一遍；协调者的全量运行会覆盖。

日志都在 `artifacts/cache/v115/w9c/`（未入库），NUnit 报告在 `evidence/v115/unity/`（未入库）。

## 4 C：美术待办（未改）

| 用例 | 失败点 | 核实的原因 |
| --- | --- | --- |
| `PLAY_ART071_FullArtEveryContentAndPrefabUsesPrintAssets` | 配置的 187 个编号对 `contentIcons` 的 184 张插画 | 少 `illustration_c159`–`c161`（仓库里没有这三个文件） |
| `PLAY_ART071_FullArtGalleryRendersAll71ThroughProductionViews` | 含 C159–C161 的那一页图块 15 / 30 | 这三个编号各少 5 个 `Icon_` 图块（无图时不建图块） |
| `PLAY_Bootstrap_RealReferences71IconsFontAndSingleInputSystem` | `ids.Length` 期望 184 实为 187（第 139 行） | 内容数钉值；改成 187 后下一步 `contentIcons` 仍是 184、逐编号对照缺 C159–C161。两处随美术推广一起改 |
| `PLAY_V13_CompactIconsResolveThemeThenDefaultThenIllustration` | 默认图标 184 / 187 | 少三张默认图标 |
| `PLAY_V13_CT01_CT02_CardGalleryInBothThemesAtStandardSize`、`PLAY_W20X_00_StrayRealMouseLeavesTheCardGalleryContrastTestUnaffected` | CT-02 对比度：`Icon_C161/Id`“水”、`Icon_C159/Id`“步”1.6–1.9:1 | 任务书把这两个列在 B；实际是缺图标：图库按短句长度取每种稀有度的前 8 张，C161（罕见）、C159（稀有）进了前 8，没有图标时画的是“缺图”占位（`GameApp.Card11.cs` 第 207 行：灰色首字），占位字压在稀有度环上对比度不够。补上图标后占位消失 |
| `PLAY_W22I_01_EveryStyleShowsItsOwnArtWherePicturesAppear` | 内容数期望 184 实为 187（第 101 行） | 钉值；之后逐风格检查每个编号的插画，缺 C159–C161 |
| `PLAY_W22I_04_ThemeArtLoadTimeAndTextureMemory` | swiss 载入 197 / 200 | 少三张插画 |
| `PLAY_W22I_05_SwitchingStylesReleasesThePreviousStylesArt` | 第 329 行空引用 | `ContentArt("illustration_C159")` 为空后取 `.texture` |

## 5 没处理或拿不准的

1. **练习手不再“正好打到练习目标”**（T-042）。p1.1.1–p1.1.4 的练习手得分 50 正好等于练习第一关目标 50（`GameApp.Modals.cs` 第 602 行的 `practiceCurve[0]="50"`）；p1.1.5 一对 ×2.5 后得 62。测试按规则改为 62 并保留“达标”断言，练习目标没有动（是设计取值，不在本任务范围）。是否把练习目标调到 62 由协调者 / 用户决定。
2. **CT01_CT02、W20X_00 归入美术待办**，与任务书的分类不同（理由见 §4）。若希望在美术到位前也通过，只能改“缺图”占位的配色，那是为占位而改产品界面，我没有做。
3. T-032 的五句取自 `CARD_TEXT.md`，该表仍是 CP1 前的草稿；CP1 改字后这五句要随之改。
4. T-034 对调了夹具里两行商品；如果更希望测试直接跟随新货架（第一行是两字的“顺子”），可改为读 OFFER_00007 的实际内容名，但五字名靠近纸边的覆盖情形就不再被测到。
5. T-038 的轨迹文件在 `evidence/` 下（与 D06 共用）。若 W6 以后重生成这份轨迹，SE14 / SE15 会跟着变；前三关只用到 Buy、ChooseChallenge 与手牌命令，若新轨迹在前三关用了道具或骰面改造，`NormalReceiptPath15` 需要补发这些命令的字段。
6. F-002 改了 CP1 待签的难度选择界面在小窗口里的字号（1080p 不变）。CP1 材料里的 720p 截图是改之前的；要不要换图、以及 14 px 的取值是否合用户的眼，交协调者。
7. 没有更新 `docs/STATE.md`：任务书只要求本记录，STATE 由协调者汇总。
