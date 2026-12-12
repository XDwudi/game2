# V1.1.5 测试改动登记

规则：不删测试、不降阈值、不缩范围。钉住 p1.1.4 规则、数值或文字的断言逐条改写或退役，在此登记原断言、新断言与依据（[RULES_DELTA](RULES_DELTA.md) 小节）。新期望值都按新规则手算核对过（算式写在测试注释里）；与实现不一致时先查实现，不改期望值。

## 登记表

| 编号 | 测试（文件） | 原断言 | 新断言 | 依据 |
| --- | --- | --- | --- | --- |
| T-001 | 读关卡目标的用例：`V111ScoringTests`（配置反例）、`V112BossModifierTests`（`target` 反例）、`ItemAndSaveTests`、`V10SessionTests`、`V111ShopTests`、`V111StageTests`、`V112GoldenUnlockTests`、`V112SessionTests`、`V113SessionTests` 的夹具与断言 | `cfg.stages[i].normalTarget` / `riskTarget`；字面量 160、320、480、500、800 等 | `cfg.StageNormalTarget(难度, i)` / `StageRiskTarget`；字面量改为 D1 的值或由配置算出 | §8.2 目标只在 `difficulties` 里 |
| T-002 | `V08BalanceTests.V08_StageCurveStartsAt160EndsAt7MillionAndEveryStageIsHigherThanTheLast` | 单条曲线的七个钉值：第 1、2、3、6、11、15、24 关的普通目标为 160、320、500、5,500、54,000、300,000、32,000,000；步长 1.10–2.80、高压 1.5 倍、普通奖励 5、高压奖励 +5、高压关共 8 个（原登记写“四个钉值”，复核第 6 轮 F16 指出实为七个，补列；七个钉值都随旧曲线退役，其余各项在新测试里对五档逐一保留） | 改为 `V115_DifficultyCurvesFollowTheShapeRules`：五档 × 24 关的步长、偶数、1.5 倍、同关随档位不降，一至四档前六关不高于 p1.1.4、一至三档逐档更松、五档第 2–6 关高于四档。数值留给 W6，不钉值 | §8、方案 §5.1、V115-B03、V115-D07 |
| T-003 | `V08BalanceTests.V08_SalePriceIsHalfTheListPriceRoundedDownAndNeverBelowOne` | 检查对数 125 × 6 + 25 × 4 | 128 × 6 + 25 × 4（三张新卡都可附计分附魔） | §5 |
| T-004 | 以“五颗红 4”或单颗蓝骰为参照手的会话与规则用例（`V08`、`V06`、`V09`、`V10`、`V111Shop`、`V111Stage`、`V112`、`V113` 共约 40 处） | 1620、810、4050 等 | 颜色进牌型倍率：五颗红 4 = 20 × (12 + 1.5) × 4.5 = 1215；单颗蓝骰 = 点数 × (散点 1 + 全蓝 1)；减益、道具、成长卡按同一参照手重算。<br>补注（第 5 轮后逐段核对登记时补写，期望值未改）：同一批用例里还有几手不是这两种参照手，也按 p1.1.5 重算：<br>· `V09SessionTests.V09_SubmitGrowthUsesTheOldValueThenGrowsAndC54HalvesOnADifferentHand` 的第三手（蓝色两对）844 → 1335，两对 ×3 → ×4。<br>· `V111StageTests.V111_C54AnotherHandHalvesWhatItHasGrown_175Then160Then152` 的第 2、3 手（蓝色一对）32 → 44、30 → 42，一对 ×2 → ×2.5。<br>· `V112SessionTests` 的 B29 与 `V10SessionTests` 的 I10 用五颗蓝 4：600 → 520、300 → 260，全蓝进牌型倍率。<br>· `V08BalanceTests.V08_C47AddsSixTenthsPerHeldController` 持卡 4 张以上时含 C34 新的每骰 +5（§4.4） | §2.1、§2.2；两对、一对的倍率见 §2.3，C34 见 §4.4 |
| T-005 | `V06SessionTests.V06_InitialZeroWalletAndSchema4SeparateColorLevels`、`V111ShopTests.V111_ANewRunIsTheCurrentSchemaAndOlderSavesAreRefused` | 存档结构 10、13 个牌型等级、p1.1.4、拒绝结构 9 / 11 | 结构 11、14 个牌型等级（含散点）、p1.1.5；拒绝结构 10 / 12、p1.1.4 存档；新增拒绝未知难度与缺少难度 | §8.3、§9 |
| T-006 | `V09SessionTests.V09_PoolCardsScoreFromTheDiceLeftBehind` | 卡牌倍率 3/2，得分 1181 | 空城计另乘 1.5：9/4，得分 2953 | §4.2 |
| T-007 | `V09SessionTests.V09_C97ComparesAgainstExactlyHalfTheTarget` | 目标 160，一半 80；低于一半与恰好一半两手 | D1 第 1 关 120，一半 60；低于一半：一颗蓝 5 = 10；恰好一半：三颗 4（红蓝蓝）= 12 × 5 = 60。断言目标为 120 | §8、§2.3 |
| T-008 | `V09SessionTests.V09_C68AndC102OnlyActOnTheLastSubmissionOfTheStage` | 谢幕只在最后一次提交触发 | 改为 `V115_C68ActsOnTheFirstAndTheLastSubmissionAndC102OnlyOnTheLast`：第一次与最后一次都再计，中间一次不触发；背水一战 +9 只在最后一次 | §4.5 C68、§4.3 C102 |
| T-009 | `V111StageTests` 的绝地反击三个用例 | 目标 160 / 320 / 480 / 5500 / 8800，加成 +5 | D1 目标 120 / 240 / 360 / 4000 / 6400，加成 +7（成长起始值） | §4.3 C156、§8 |
| T-010 | `V111StageTests` 的客串明星三个用例、`V111ShopTests.V111_TheHoarderCountsAKeyRingAsOneItemWhateverItsUses` | 客串明星每颗 +1、不再计；囤积居奇每个道具 +15 | 客串明星每颗 +2 且这颗再计 1 次；囤积居奇每个道具 +25 | §4.4 |
| T-011 | `V111ShopTests.V111_TheUniqueListIsTheTwentyFourMultiplierCards` | 24 张唯一卡 | 改名 `V115_TheUniqueListIsTheTwentyFiveMultiplierCards`，加 C159 | §4.2、O-01 |
| T-012 | `V113SessionTests.V113_C158CountsEveryRetriggerOfAnUnsealedDieAndC94PerDie` | 1.1^4 = 14641/10000 | 1.12^4 = 614656/390625 | §4.2 C158 |
| T-013 | `V05SessionTests.V05_ProbabilityControllersUseSameFinalVectorAsActualRoll` | 大数致胜 +15 点的六面概率 | +25 点：1–3 点各 1/12，4–6 点各 1/4；余下 1 个单位按面编号给 F01 | §4.4 C34 |
| T-014 | `V05SessionTests.V05_ShopInterleavesIdAndEnchantmentWithFrozenReferenceVectors`、`V111ShopTests.V111_CycleThreeShelfMatchesTheIndependentReferenceVectors` | p1.1.4 的 8 组货架向量（150 张卡） | W4 独立参考 `tools/v115_golden.py` 按 153 张卡重算的 SH-01…SH-08（与 C# 输出一致，但期望值只取自独立参考） | §5、W4 G-02 |
| T-015 | 黄金用例框架 `V113GoldenTests`、`V09/V10/V11GoldenTests`、`RulesTests.GoldenJson_AllOriginalNullTokensAreAccountedFor`、`ScoreExplanationTests` 的黄金重放 | 读 `GoldenScoresV114.json`（schema v113-golden-1、p1.1.4）；覆盖检查按 p1.1.4 的触发规则 | 读 `GoldenScoresV115.json`（v115-golden-1、p1.1.5）；装载时把 p1.1.4 的来源、标签与 derivedFrom 解开，原有的谱系检查照旧作用在 2,311 份继承输入上；`casesBySource` 按 p1.1.5 标签核对；比较新增 6 个拆解字段与纯函数 `requiredStraightLength`。覆盖检查加三组写明理由的例外：每次都触发的 C06、C109（旧的不触发样例现在触发，按此断言）；旧不触发样例现在会触发的 C20、C29、C36、C37、C66、C67、C68、C103（不触发样例取自 p1.1.5 新样例 `<卡>:miss`）；p1.1.5 起才计分的 C34、C35（不算历史计分卡）。C159–C161 的覆盖取自 p1.1.5 新样例；V1.0 段计分卡数 39 → 42。<br>补注（第 5 轮后逐段核对登记时补写，断言未改）：`V113GoldenTests.GoldenV113_EveryChangedCardHasEffectNoneMimicAndMortalCasesAndTheGameAgrees` 里 C103 的 “none” 也取自 p1.1.5 新样例 `C103:none`（C103 现在对五颗以内的永久骰都触发，p1.1.3 的 none 输入会得分；新样例超过五颗骰）；`V10GoldenTests` 里新卡 C160、C161 每次提交都触发，不要求不触发样例，与 C06、C109 同理（是新卡，没有旧检查被放宽） | W4 G-01、G-07、G-08；§3、§4、§5 |
| T-016 | `PresentationTests` 的 FX06、FX03、`EffectiveRedIdentityAndItemOverrideDoNotFabricateContribution` | 79380 与总倍率 2205（颜色是加成行的一项）；单颗蓝 2 配千年老二 = 1；首当其冲在已是红色的骰子上不计入连锁 | 69498、3861/2，加成行不再有颜色事件；= 2、有 5 时 = 25；首当其冲总会再计第一颗，连锁数为 1，但只有真的改了颜色时才有“视为红色”事件 | §2.1、§4.5 C03 |
| T-017 | `tests/test_v114_full_copy.py::test_active_files_and_each_card_match_the_signed_contract` | `tools/v114_config.py` 的输出等于仓库里的 P0Config.json 与 CardText114.json | 输出的 SHA-256 等于 p1.1.4 发布时的两份文件（git `db5b615b`：配置 `a8808ca5…`、卡面目录 `c84961c7…`）；逐卡的卡面检查照旧。仓库里的两份文件改由新增的 `tests/test_v115_config.py` 绑定到 `tools/v115_config.py` | §9（配置版本 p1.1.5） |
| T-018 | `tests/test_v21_title_chars.py::test_actual_card_copy_roles_and_unlock_primary_button` | 卡面目录 150 张 | 153 张（加 C159–C161）；字形覆盖的断言不变，要等 CP1 定名后重生成字表（见待办） | §5 |
| T-019 | `V114GrowthJourneyPlayModeTests.PLAY_V114_CARD03_All16CountersAgreeOnTableShopHoverAndResult` | 16 张成长卡，清单等于 `HasGrowthCounter` 的卡；三种写法（加成、得分、基础分） | 改名 `PLAY_V115_U03_All35CountersAgreeOnTableShopHoverAndResult`：35 张（加 A 组 5 张、C 组 13 张与囤积居奇），清单仍须等于 `HasGrowthCounter`；新增写法：牌型倍率 +N、囤积居奇“基础分 +（每个道具基础分 + 成长值）”、见好就收“每剩1次投掷 +1，另 +N”；对局卡、商店图块、浮窗、整局结果四处的检查不变 | 方案 V115-U03、§6.1 |
| T-020 | `V114LootTextPlayModeTests.PLAY_V114_N1_L5RankTextAtStageReceiptAndRewardMatchesGeneratedDice` | 配置版本 p1.1.4 | p1.1.5；L5 的文字在 p1.1.5 没有变，其余断言不变 | §9 |
| T-021 | `V26ReleaseNavigationSmokePlayModeTests.PLAY_V26_ReleaseNavigationSmokeToFirstCommittedMultiplier` | 轨迹前缀与回报的规则版本 p1.1.4 | p1.1.5；同样九条命令，NewRun 不写难度即一档；期望的手牌与得分仍由同一前缀在新会话上重放得出 | §9 |
| T-023 | `tests/test_v114_delivery.py::test_tools_share_one_version_and_immutable_rc_target` | v114 工具与仓库里当前的 `PrototypeBuild.cs` 同为 p1.1.4（`Builds/v114/`、`v114-build-gate-1` 等） | 改读 p1.1.4 发布时的 `PrototypeBuild.cs`（`git show db5b615b:…`）；要求的七个标识不变。当前文件已改成 p1.1.5，由 `tests/test_v115_delivery.py` 检查 | §9、方案 §10 |
| T-024 | `V21WrapTests.FW11_AllShortTextsFitAcrossThemesAndReportEveryBreak` | 内容数 184 | 187（加 C159–C161）；其余断言（每条短句在各风格里放得下、记录每处断行）不变 | §5 |
| T-025 | `ItemAndSaveTests.TwentyFourStageFlowSupportsEightRiskBranchesAndNoFinalShop` | 固定构筑 5 张卡（四平八稳、得寸进尺、金玉满堂、状元插金花、双刃剑） | 颜色进了牌型倍率后这套构筑每手约 2,100 万，两手不到一档第 23 关的高压目标（6,000–6,300 万）。构筑买满正式对局可买的 7 个普通栏位（`controllerSlotPurchases` 2），加稳稳乘数与天地大同，同样带 +1.5 计分附魔：加成从 1 + 8.5 到 1 + 16.5，每手约 3,900 万；终关 B39 下约 3,000 万一手。“每关真打通过、八个高压分支、首领按周期、终关不进商店”的断言一条不改 | §2.1、§8 |
| T-022 | `V114CardPlayModeTests.PLAY_V114_CARD02_All150FacesUseConfiguredValuesAndText` | 150 张卡 | 改名 `PLAY_V115_CARD02_All153FacesUseConfiguredValuesAndText`，153 张（含三张新卡）；逐卡的角标、短句、三种尺寸检查不变 | §5 |
| T-026 | 演示场景 `Runtime/Verification/Art07Fixtures.cs`（`Submit`、`Verify` 的自检）与读这些数的 `Art07FixturePlayModeTests`（G147Uses…、RealCommittedReceipt…）、`Art07FinalResultPlayModeTests`（RealRenderer…、SkipKeepsZero…、两个 Combo/HighestTenCards）、`Art073PlayModeTests`（HighScoreBurst…、HighScoreFast…）；约 50 个 PlayMode 用例经它们取场景 | G147 得分 79380、总倍率 2205/1；Burst08 / Burst09（五条 42 级）510300、14175/1，结果文字“510,300”；“减半手” 120 | G147：36 × (五条 4 级 28 + 全蓝 4 级 5) × 6.5 × 9 = **69498**、总倍率 **3861/2**（档 4、连锁 4 不变）。Burst 场景的五条等级 42 → **56**（p1.1.5 下 42 级只有 389,610，Burst09 不到 5 万目标的 10 倍）：36 × (12 + 56 × 4 + 5) × 6.5 × 9 = **507546**、**28197/2**（档 5，仍 ≥ 目标 10 倍），文字“507,546”。“减半手”（五颗蓝 2、各级 0、千年老二）：(10 + 2 × 3) × (五条 12 + 全蓝 1) × 1 × 1/2 = **104**。`RealCommittedReceipt…` 另加分母 = 2 的断言；算式写在 `Art07Fixtures.Submit` 注释里 | §2.1、§2.2；与 `PresentationTests` FX06（T-016）同一手 |
| T-027 | `Art07EdgeScreensPlayModeTests.PLAY_ART07_ResultReloadIgnoresNonSubmitPlaceholdersAndPreservesExactStatistics` | 单颗骰：牌型倍率 ×1、`colorAdd100` = 该颜色 0 级加成、加成合计 = 它；最高倍率 = 1 + 加成；结果页种子行“种子 N” | 单颗骰是散点：`primaryHandId` = scatter，`scatterMult100` = 配置散点基础值，`colorHandMult100` = 该颜色 0 级值，`totalHandMult100` = 两者之和（蓝 ×2、红 ×2.5），`colorAdd100` 与加成合计为 0；最高倍率 = 牌型倍率 × (1 + 加成)；种子行“种子 N · 一档”（本局难度名，取自配置） | §2.1–§2.3、§10（方案 §5.5） |
| T-028 | `Art07InformationPlayModeTests.PLAY_ART07_ScoreStructureChosenItemAndZeroReasonRemainIndependent` | 三颗蓝 2、一对 8 级：(6 + 6) × 8 × 1.25 × 1/2 = 60 | 一对 8 级 2.5 + 8 × 1 = ×10.5（仍高于三条 0 级 ×5），全蓝 0 级 +1 进牌型倍率：12 × 11.5 × 1/2 = **69**（预览与提交两处） | §2.1–§2.3 |
| T-029 | `V10PlayModeTests.PLAY_V10_BossStageDisablesCardsShowsItsModifierAndPaysLootInTheShop` | 五颗红 4 + 稳稳分数 / 稳稳乘数 / 就要奇数，失效一张：10584 / 4914 / 4536 | 全红 0 级 +1.5 进牌型倍率（×13.5），加成只剩稳稳乘数：就要奇数失效 56 × 13.5 × 4.5 × 3 = **10206**；稳稳分数失效 26 × 13.5 × 4.5 × 3 = 4738.5 → **4738**；稳稳乘数失效 56 × 13.5 × 4.5 = **3402** | §2.1、§2.2（T-004 同一参照手） |
| T-030 | `V10PlayModeTests.PLAY_V10_ShopButtonAndStageSelectShowTheThreeStagesOfTheCycle` | 第 2 关“目标 320”“目标 480”、第 3 关 500、进关后目标 480 | 本局难度（默认一档）的 `StageNormalTarget(难度, 1)`、`StageRiskTarget(难度, 1)`、`StageNormalTarget(难度, 2)`，按界面同一格式（`PlayerNumberFormat.Exact`）；一档为 240 / 360 / 400 | §8.2 |
| T-031 | `V112BossPlayModeTests.PLAY_V112_U11_ColourRowsOfTheShopAreWhole` | 颜色行“x 级 · 加成 +y”，“加成”不断开；悬停“Lv.0 → Lv.1 · 加成 +0.25 → +0.75” | “x 级 · 牌型倍率 +y”（y 由配置算出），“牌型倍率”四个字任意处都不断开；悬停“Lv.0 → Lv.1 · 牌型倍率 +1 → +2”（由配置全蓝的值算出）。各风格、整行可见、在价格左边等检查不变 | §2.2、§10（有意改为“牌型倍率”） |
| T-032 | `V114Cp1PairPlayModeTests.PLAY_V114_FOURTEEN_ApprovedFirstSentencesOnActualShelfHover`（六个风格） | C36、C37、C40、C84、C85 的 p1.1.4 首句（如“交至少2颗且未放满，前三颗朝上面永久+1点”） | 这五张按 `CARD_TEXT.md` 现行首句（如“提交至少2颗时，前三颗朝上的面永久+1点。”；CP1 前为草稿）；另九张不变；悬停的字形、行高、安全区检查不变 | §4.1、§4.3、§4.6；`CARD_TEXT.md` |
| T-033 | `V114ShopPlayModeTests.PLAY_V114_PICK_BackgroundShelfWordsStayWholeThroughBothPickers`（六个风格） | 种子 5000 第一家店的前两张卡 C21、C29 | C21、**C27**：W4 独立参考 `tools/v115_golden.py` 的 `shelf(cfg, 5000, 1)` 按 153 张卡给出 C21, C27, C101, C34（同一程序去掉三张新卡给出 p1.1.4 的 C21, C29, C40, C114）；其余断言不变 | §5（卡池 153 张，商店抽法照旧） |
| T-034 | `V114ShopPlayModeTests.PLAY_V114_PICK_SwissPickerPaperKeepsCompleteBackgroundWords` | 第一行商品（OFFER_00007）的名字是“三条带一对” | 三张新卡改变了这家店的升级抽取：OFFER_00007 变成“顺子”，“三条带一对”在 OFFER_00008。测试先把这两行的内容（与价格）对调，让选择器仍在原位置遇到同一个五字名，断言“三条带一对”与全部遮挡检查不变 | §5 |
| T-035 | `V114CardContextPlayModeTests` 的 `GeneratedCardContext114`（`PLAY_V114_CARD04_…`、`PLAY_V114_CARD05_…`） | 商店流状态 12（刷新）、16（L1 战利品）各出一张无附魔的控制欲 C47 | 用真实生成器，从流状态 1 往上找第一个出无附魔 C47 的状态（上限 4096，找不到即失败）；C47 无附魔、未售、刷新有价 / 战利品免费的断言不变。不再依赖卡池大小 | §5 |
| T-036 | `V114GlyphAttributionPlayModeTests.CheckCommercialInk114`（`PLAY_V114_RES01_…_WindowInspection` 的 10-shop 页） | 按内容编号检查五件商品的说明完整：两件升级 full_house、all_red 与 I08、O04、O08（`Single` 找不到 all_red 即抛错） | 三张新卡改变了升级的抽取（all_red 没了，来了 straight）：两件升级改为取这家店自己的升级（件数 = `shop.upgradeOffers`，不符记为问题），I08、O04、O08 不变。另一件道具 I07 的两行说明在 720p 的行里按设计放不全，原表就不含它，仍不含（试过检查全部六件，720p 下 I07 不完整） | §5 |
| T-037 | `V15LootCoveragePlayModeTests.MeasureLootView24`（`PLAY_V15_SE01_SE07_LootForegroundLayoutAndInk`，六个风格） | 卡牌的 `State` 角标等于整条 `faceValue` | 三张新卡改变了战利品的抽取，现在含控制欲 C47，它的“加成 +0.6 得分 ×1.05”按设计分成两个角标（`State`、`State1`，`GameApp.BadgeLines114`）。改为：所有在场角标按顺序连起来等于整条 `faceValue` | §5 |
| T-038 | `V15SettlementPlayModeTests.NormalReceiptPath15`（`PLAY_V15_SE14_NormalMenu…`、`PLAY_V15_SE15_OrdinaryReceipt…`） | 读 `tests/fixtures/v114/trace_p114_5000.json`，配置版本须等于当前 | 读 W6 的 p1.1.5 一档种子 5000 轨迹 `evidence/v115/balance/trace_p115_D1_5000.json`（D06 B 部分同一文件），配置版本断言不变，另断言轨迹难度等于本局难度；前三关只有本路径会发的命令（Buy、ChooseChallenge、手牌命令） | §9 |
| T-039 | `V16GuideAndModalPlayModeTests.PLAY_V16_PauseAndStyleLegendRespectTextBoundsAndSession` | 暂停菜单“进度已保存\n种子 16080” | 加第三行“难度 一档”（本局难度名，取自配置）；另加：这三行在各风格里不截断、首选高度不超过框 | 方案 §5.5、V115-D06 |
| T-040 | `V24ContentTextPlayModeTests.PLAY_V24_TX06_HandUpgradePreservesPriceLevelsAndActualMultiplier` | 一对 Lv.2 → Lv.3“×3.5 → ×4.25”，“每升 1 级，牌型倍率 +0.75” | 由配置算出：×4.5 → ×5.5，“每升 1 级，牌型倍率 +1”；价格与等级断言不变 | §2.3 |
| T-041 | `Art071ComboEdgesPlayModeTests.PLAY_ART071_COMBO_RealTiersUseAuthoredEdgeRingArcsAndGoldWithoutCoveringInk` | 档 3 的场景：G147 桌面只放一张稳稳乘数 C46 | 全蓝 +5 进了牌型倍率（×33），一张 C46 只有 33 × 3 = 99（档 2）；改放两张 C46：33 × (1 + 2 + 2) = 165（档 3，128–1023）。各档的环、弧、星与不遮挡断言不变 | §2.1、§2.2 |
| T-043 | `tests/test_v115_delivery.py` `test_approvals_bind_authority_review_both_verdicts_and_files` | CP1 索引是 V1.1.4 的前后对照截图对（`pairs`、`expected`、`paired`，每对 `before`、`sample` 为真） | V1.1.5 的 CP1 审阅包是审阅页、文字表与新卡、新局截图，没有前后对照：索引列出全部签署文件的 SHA-256，审阅页本身必须在内（`tools/v115_release_evidence.approvals` 同步改）。原有断言全部保留（权威、状态、复核者、只读、两个结论、源提交、决定文件、改动图片都会被拒）；新增两条：签署文件列表缺审阅页、为空时拒绝。夹具的图片字节改成与审阅页不同（原来两者相同，会在以散列为键的表里互相覆盖）。`tests/test_v115_delivery_packages.py` 发布夹具里的 CP1 索引同样改为签署文件列表（含审阅页）：协调者改 `approvals` 时漏跑了这个模块，冻结后的 Python 全套因此 6 例失败（都报“CP1 packet is incomplete”，见下文运行记录），改后两个模块 40/40 | §10、CP1_DECISION |
| T-044 | `tests/test_v21_linebreak_words.py` `test_all_legacy_entries_and_all_sample_fields_are_in_the_corpus` | 语料必须含六类配置文字与样本卡字段 | 另外必须含五档难度说明（新局面板用同一词表断行），并断言正好五档。原断言不变 | §5.5、CP1_DECISION 3 |
| T-045 | 内容数钉值：EditMode `W22iArtImportTests.Content`；PlayMode `GameplayPlayModeTests.PLAY_Bootstrap_RealReferences71IconsFontAndSingleInputSystem`（配置 id 数与 `contentIcons` 长度）、`W22iArtInstallPlayModeTests.PLAY_W22I_01`；Python `test_art_v11_install`（每套清单的 id 数、五套目录里的卡图数）、`test_art_v11_crops`（六套裁切表条数、默认插画数）；`V13CardTemplatePlayModeTests` 一处注释 | 184（p1.1.3、p1.1.4 的内容数） | 187：三张新卡 C159–C161 进配置（`activeContentCount` 187）并在六套风格都有插画与图标（W8B）。只改数量，其余断言（集合等于配置 id、逐字节等于原图、每张都画出）不变 | §4.5、§9.3、V115-A01 |
| T-046 | PlayMode `V15LootCoveragePlayModeTests` 的 `PLAY_V15_SE01_SE07_LootForegroundLayoutAndInk`（六套风格）里牌型升级卡的文字 | 每张牌型升级战利品卡都含“直接升级：Lv.”，颜色含“加成 +”、牌型含“倍率 ×”。这条钉住了 F06 的缺陷：用例领取后的那张卡也要求“直接升级” | 已领取的卡以“已升级：当前 Lv.N”开头（N 是会话里的当前等级），含“倍率 ×”或“牌型倍率 +”，不含“→”；没领取的仍要“直接升级：Lv.”。颜色的“加成 +”改为 p1.1.5 的“牌型倍率 +”（T-031 起颜色写牌型倍率；这个抽样里没有颜色，所以旧写法一直没被碰到）。断言更严，没有放宽 | V115-U01，复核第 2 轮 F06（F-004） |
| T-042 | `GameplayPlayModeTests.PLAY_IndependentTutorialCompletesRealPurchaseAndPreservesFormalRun` | 练习手：牌型倍率 200（一对 ×2）、得分 50“正好是练习目标” | 一对 0 级 ×2.5：`totalHandMult100` = 配置一对基础值 250，得分 floor(25 × 2.5) = **62**（高于练习目标 50，仍达标；达标、结算、购买与正式存档不变的断言不变）。练习目标本身没有改（不在本任务范围），见 W9C_NOTES | §2.3、§8.3 |
| T-047 | PlayMode `PLAY_V114_DRAG02_RearrangementAtTwoSevenAndTenCardsAndThreeCancellationRoutes` 的右键取消一步 | 加一只虚拟鼠标，用 `QueueStateEvent` 按下、松开右键。Game 视图不在前台时事件进不了游戏，冻结 `b8b8d2e2` 的 1080p 第 1、2 轮都因此失败 | 同一组事件，期间像 Esc 一步的 `RoutedKeyboard` 一样，把 `editorInputBehaviorInPlayMode` 设为 `AllDeviceInputAlwaysGoesToGameView`、`backgroundBehavior` 设为 `IgnoreFocus`，并把虚拟鼠标设为当前鼠标；结束后恢复原设置与原鼠标。断言不变：拖动结束、顺序不变、操作序号不变 | 冻结 `b8b8d2e2` 的运行记录。只去掉对窗口焦点的依赖，不放宽判定 |
| T-048 | 与 T-001 同类、当时漏了登记的读关卡目标处（补登）。断言：`Art07InteractionPlayModeTests.PLAY_ART07_ChallengeSelectionIsUiOnlyAndStartCommitsOnlyNecessaryCommands`（开局后的当前目标）、`V11TextP0PlayModeTests.PLAY_V11_TEXT_ShopNextTargetMatchesStageIntelWithBossModifier` 与 `V14ShopPlayModeTests.PLAY_V14_SH12_TopBarTargetIncludesTheBossModifier`（商店顶栏里第 3 关首领目标的基准）、`V06SessionTests.V06_InitialZeroWalletAndSchema4SeparateColorLevels`（新局第 1 关的目标）。夹具：`V18ChapterRolloutPlayModeTests.PLAY_V18_CT01_CT02_CT03_ChapterRollout` 与 `V18ChapterTablesPlayModeTests` 的 `Stage18`、`V10PlayModeTests` 的 `ShopAfterStage10`（`PLAY_V10_ShopButtonAndStageSelectShowTheThreeStagesOfTheCycle`、`PLAY_V10_BossStageDisablesCardsShowsItsModifierAndPaysLootInTheShop` 用）与 `CheckRewardHint11`（`PLAY_V11_RewardHintsMatchTheActiveStageAndItsCardIncome` 用），都是摆出的关卡场景的目标 | `stages[i].normalTarget` / `riskTarget`；`V06` 是字面量 `"160"`（注释“第 1 关目标仍是 160”） | 断言改读 `StageNormalTarget(本局难度, i)` / `StageRiskTarget(本局难度, i)`；`V06` 改为 `cfg.StageNormalTarget("D1", 0)`（一档第 1 关，现为 120）；`V18` 两个夹具写明一档 `"D1"`，`V10` 两个夹具读场景局自己的难度。场景与比较都不变：开局的目标等于普通或高压目标；首领倍率乘在基准上，顶栏写乘后的数，且与基准不同；新局的金币、存档结构与颜色等级断言不变；章节表、推广、商店与奖励提示的画面断言不变。都与 T-001 同类而漏了登记，`V06` 来自会话测试改写（`c142d5e9`），其余来自 W7（`c130190a`）：前三个由复核第 5 轮 F14 指出，`V18` 两个是协调者随后逐段核对时找到的，`V06` 与 `V10` 三处是协调者另派的只读子代理逐段对照登记时找到的 | §8.2 目标只在 `difficulties` 里（同 T-001） |

## 新增的测试

| 测试 | 内容 | 对应验收 |
| --- | --- | --- |
| `tests/test_v115_config.py`（7 项） | 仓库里的配置与卡面目录等于生成器输出；`TEXT_CHANGES.md` 是最新的；153 张卡的卡面与目录一致、54 行签署表逐字落到配置、表外的卡文字与 p1.1.4 相同；文字检查拒绝超长或缺项的行；相对 p1.1.4 的非文字差异正好是生成器声明的卡、牌型、颜色、商店唯一卡、内容数、关卡目标搬家与难度；五档曲线等于声明值；难度检查对缺档、倒序、缺关、奇数、0、步长 1.03 / 2.83、首领关不是 20 的倍数、两档对调各报对应的错 | V115-R01、V115-D07、V115-T01 |
| `Tests/PlayMode/V115DifficultyPlayModeTests.cs` 加 `PLAY_V115_D06_…`（A 部分） | 关卡预览“目标分数 · 二档”、暂停菜单“难度 二档”、整局结果（调试局）带档名且不解锁、主菜单记录行“最高通关 一档”，每处断言字形画出、没被截断、在窗口内。B 部分 `PLAY_V115_D06_AFormalFirstTierWinOpensTheSecondTierAndSaysSo`：模拟器在定稿曲线下种子 5000 一档的完整通关轨迹（`evidence/v115/balance/trace_p115_D1_5000.json`）经游戏自己的命令通道逐步送入，决胜一手由按钮提交；结果页写“· 一档 · 已解锁 二档”，记录变为通关一档、二档可选、三档仍锁 | V115-D06、V115-D02 |
| `Tests/PlayMode/V115ScorePlayModeTests.cs`（2 项） | U01：牌型表只有一行散点且可升级（Lv.0 / 12、×1、说明里没有“不能升级”），颜色页写“牌型倍率 +N（下一级 …）”，商店指定升级里散点是一格、颜色格写“牌型倍率”。U02：五颗红骰 1–5 配首当其冲、步步高升、回音壁，计分明细的牌型一步写“（含 全红 +1.5）”、回音壁与步步高升各一行、加成行下没有颜色，明细重建的总分等于得分 | V115-U01、V115-U02 |
| `tests/test_art_v11_install.py` `test_batch_accepts_a_signed_draft_only_as_listed` | CP1 签署的默认风格插画是卡进配置前做的样张，记录里的路径指向生成时的概念目录、没有内容 id：批量安装只对 `SIGNED_DRAFTS` 里的三张、在签署的 r03 接受它，且复制来的 job.json 必须是记录里 `jobSha256` 那份；不在表里、版本不同、job 被改、记录带内容 id、记录指向别的目录各自被拒，拒绝时什么都不写 | V115-A01 |
| `tests/test_artgen.py` `test_a_removed_reference_file_may_be_read_from_its_archived_copy`（`26e245f0`，第 5 轮后逐段核对登记时补列） | 风格包里一张范围参考图被移走后，`verify-kit` 报缺失；在 `archivedCopies` 里登记一份字节相同的存档副本后不再报，钉住的参考集散列照旧成立；副本字节不同时报参考集变了；原图放回后以原图为准、副本不再读 | 生图工具（W8B 用） |
| `Tests/EditMode/Rules/V115ConfigTests.cs`（3 项，规则宿主 4,577 → 4,580） | C# 配置校验的同一组反例（另加非规范写法 “0120”、说明超过 28 字、名称为空、多一关）；每一档每一关的高压目标 = 1.5 倍；空难度读一档、未知难度报错；步长下限 1.10 是闭区间（恰好 ×1.10 通过、少 20 被拒） | V115-D01、V115-D07 |
| `Tests/EditMode/Rules/V115BoundaryTests.cs`（18 项） | 补齐 F03 所列 16 张卡的边界，逐项核对手算得分与拆解，包括有效点色、再计对象、顺子门槛、成长读取及触发条件 | V115-R03 |
| `Tests/EditMode/Session/V115ChainEventSessionTests.cs`（10 项） | 通过会话命令检查 C60 提交改面、封顶、结算与两种商店改造，C161 按成长实例计数与排除项，以及 C135 单次道具与钥匙串扣次，同时验证去重和存档往返 | V115-R05 |
| `Tests/PlayMode/V115ReviewCapturePlayModeTests.cs` `PLAY_V115_A01_NewCardArtInThePlayRowTheShopShelfAndTheDetailOfEveryStyle`（复核第 1 轮 F02） | 六套风格各检查三处，并保存截图（`artifacts/cache/v115/review-captures/<窗口>/`）：<br>· 对局卡列：少卡时画插画；满十张时画紧凑卡图标。<br>· 商店货架。<br>· 卡牌详情。<br>每处断言画的是本风格自己的 C159–C161 图（非默认风格不借默认图），图在卡框或面板内；详情写出卡名 | V115-A01、A02 |
| `Tests/PlayMode/V115ReviewCapturePlayModeTests.cs` `PLAY_V115_U01_ScatterOnTheShelfAndScatterAndColoursInTheHandLoot`（F05） | 六套风格下：<br>· 货架上散点一行读“Lv.0 → Lv.1 · ×1 → ×3”，全红一行读“1 级 · 牌型倍率 +3”，字在行内、价格左侧。<br>· 牌型精研战利品（L3）里散点读“直接升级：Lv.0 → Lv.2 倍率 ×1 → ×5”，全蓝读“…牌型倍率 +1 → +3”。<br>领取散点后等级 +2。保存截图<br>复核第 2 轮 F06 后扩充（只加断言，原有断言不变）：<br>· 买下货架的散点与全红后，两行留在货架上，读“当前 Lv.1 · ×3”“当前 1 级 · 牌型倍率 +3”，六套风格字在行内（截图 `f06-shelf-bought-<风格>`）。<br>· 领取散点后，已领取的卡读“已升级：当前 Lv.2 倍率 ×5”，不再出现从 Lv.2 起的“→”，六套风格字在卡内（截图 `f06-loot-claimed-<风格>`）<br>复核第 3 轮 F08 后再扩充（只加断言）：<br>· 每笔购买扣的金币等于买前的报价，买下的商品记下这笔价（`paidPrice`），会话按它报价。<br>· 六套风格里两行的价格按钮仍有金币数与“已购买”，金币数等于实付（散点、全红各 2），不是下一级的 3 | V115-U01 |
| `Tests/EditMode/Presentation/V115DifficultyRecordTests.cs` 加 `V115_D03_AFileThatIsNotOneSoundObjectFallsBackToTheBackupOrToTierOne`（18 例）与 `V115_D03_AnySoundObjectReadsAndAWriteChangesOnlyItsOwnTwoMembers`（复核第 3 轮 F07，表现宿主 2,856 → 2,875） | 18 种损坏：复核者的原样（第二个逗号改成句点）、缺逗号、分号、连续逗号、尾逗号、缺冒号、多一个右括号、括号后有杂字、键名缺引号、未闭合的数组、错拼的 true、前导零、非法转义、两个难度字段、两个最高分字段、最高分写成数、最高分含转义、第二个难度字段的键名用转义写法。每种都读不出记录；没有备份时一档可选、二到五档锁住、`LastLoadIssue` 有值、不抛异常；有完好备份时读备份；下一次正式通关覆盖坏文件，备份不被换成坏文件。<br>完好文件换任何 JSON 写法（BOM、换行、空格、成员顺序、嵌套对象与数组、转义字符串）都读得出；同名字段出现在嵌套对象或字符串里不算；键名用转义写法时按解码后的文字认；写回时只改对象自己的两个值，别的内容原样保留 | V115-D03 |
| `Tests/EditMode/Session/V115ShopPriceSessionTests.cs`（复核第 3 轮 F08，5 项，会话宿主 653 → 658） | 散点、全红、O08、O10 四种“自己一买就涨价”的商品：买前没有实付；买后扣的金币等于报价，记下实付，会话按实付报价；同一商品再上架的报价确实更高；读档后实付不变。存档校验：没卖出的商品不能有实付、实付不能为负，都报“商品买价无效。” | V115-U01 |
| `Tests/PlayMode/V115GrowthEventsPlayModeTests.cs` `PLAY_V115_U03_RealGrowthOfEachNewCounterReadsTheSameInAllFourViews`（F04） | p1.1.5 新加或改成成长卡的 19 张，每张都由游戏自己的命令真实成长一次：满足条件的提交；囤积居奇是用一次道具；水涨船高是同一手里 2233 成长。<br>断言成长效果只有一条、增量等于配置，之后在对局卡、商店构筑、浮窗、整局结果四处读到同一个当前值 | V115-U03 |
| `Tests/EditMode/Presentation/V115DifficultyRecordTests.cs` 加 `V115_D03_ABrokenByteOrForeignWhitespaceIsDamageAndNeverReplacesTheBackup`（12 例）、`V115_D03_TheNextFormalNoteRepairsADamagedFileEvenWhenNothingRises`、`V115_D03_AFileDamagedAfterTheLoadDoesNotBecomeTheBackup`、`V115_D03_ASoundFileInAnyEncodingDetailReadsWithoutAComplaint`、`V115_D03_AFileThatCouldNotBeReadIsNeverWrittenLower`、`V115_D03_ARepairKeepsTheBackupsOtherMembersAndAHugeFileIsDamage`（复核第 4 轮 F09 与冻结前的对抗检查，表现宿主 2,875 → 2,892） | 12 种按字节写入的损坏：复核者的两种（对象后的换行换成换页符，字符串成员里一个字节换成 FF），另有垂直制表、不换行空格、行分隔符、NUL、对象前的换页符与全角空格、两个 BOM、字符串里的过长编码、截断的多字节序列、编码的代理字符。每种都读不出记录，二到五档锁住；有完好备份时读备份；照复核者的顺序正式通关四档、单手 501 之后，备份逐字节不变，主文件读出四档、501。<br>主文件损坏、读了备份之后，下一次正式记录即使什么都没升高（通关更低一档，或对局还在进行）也把主文件写成备份的值，备份不变；练习、调试局与调试工作区不写。主文件缺失、读了备份时同样补写。读入后才被改坏的主文件，写入时也不会轮换成备份。合法写法（JSON 的四种空白、一个 BOM、字符串里的中文与转义）照常读出，不报问题，不写文件。<br>对抗检查补的两项：读入时打不开（被别的程序占着）的完好主文件 4 档 / 500 回退到备份 3 档 / 40，下一次正式记录写入时取文件与内存的较高值，主文件与备份都还是 4 档 / 500，这一局的二档通关不算“新解锁”；修复损坏的主文件时从完好备份的原文出发，备份里本版不认识的成员保留；超过 1 MiB 的文件按损坏处理 | V115-D03 |
| `Tests/EditMode/Session/V115ShopPriceSessionTests.cs` 加 `F10_ARestoredBoughtOfferShowsOnlyWhatItsReceiptCharged`、`F10_ACardBoughtFromTheShelfKeepsOnePriceInBothRecords`、`F10_OnlyADebugWorkspaceHoldsABoughtOfferWithoutItsReceipt`（复核第 4 轮 F10，会话宿主 658 → 661） | 买下散点后，实付改成 0、少 1、多 1 或 2,147,483,647 的存档都被拒（“商品买价与购买回执不符。”）；仍在售的商品带着购买回执、同一商品有两条购买回执，也被拒。货架卡牌的两处买价（商品实付与本店买价记录）必须相同且等于回执，两处一起改也被拒。调试工作区不带原局的回执，已买商品保留实付；普通对局里已买商品没有回执则被拒。<br>对抗检查补的几项：调试工作区从普通对局复制（复制后到第一条命令前 `isDebug` 仍是 false，游戏的调试面板就是这样复制的），买过东西也能复制和重新读入；把实付和回执里的价格一起改成 0 或 2,147,483,647、把购买效果挪到别的命令的回执，都被拒 | V115-U01 |
| `Tests/EditMode/Presentation/V115DifficultyRecordTests.cs` 加 `V115_D03_AFileHeldOpenThroughTheWriteIsNeverReplaced`、`V115_D03_AWriteNeverMakesAFileTheNextLoadRejects`（2 例）、`V115_D03_AFileSpoiledAfterTheLoadIsWrittenAgainAtTheNextFormalNote`（4 例），以及冻结前对抗检查后加的 `V115_D03_DeeplyNestedLegalJsonReadsAndIsNeverWrittenLower`（6 例）、`V115_D03_ARecordTooLargeToWriteLeavesTheFileAsItIs`、`V115_D03_AFileHeldAtTheLoadIsReadAgainOnceItCanBe`、`V115_D03_ALongScoreCostsNoParseOnEveryNote`（复核第 5 轮 F11–F13，表现宿主 2,892 → 2,908） | F11：照复核者的做法，用只读、共享写与删除的句柄占住 4 档 / 100 的主文件，读入回退到 3 档 / 40 的备份；占用期间正式通关二档、再通关四档，主文件与备份逐字节不变，`PendingWrite` 与 `LastWriteIssue` 有值；放开后下一次正式记录写入，取文件与内存的较高值 4 档 / 100，重开五档可选。主文件损坏、备份被占住时，两边都不写；放开后从备份修复。<br>F12：恰好 1 MiB、末尾无换行的完好记录（四档 / 100），正式通关五档、单手 501 后文件不超过 1 MiB，重开读出五档 / 501；比上限少 1 字节、分数多一位（1000）同样。超限时只写两个值，被替换的原文件成为备份，仍读得出。<br>F13：读入后把主文件截成 “{”、改坏一个字节、删除、或换成较低的完好记录（一档 / 5）；练习、调试局与调试工作区不写；之后通关更低的二档（什么都没升高），主文件写回四档 / 100，重开五档可选；损坏或缺失的文件不成为备份；文件已存着记录时，下一次记录不再写。<br>对抗检查后加的四项：数组或对象嵌套 32、1,000、100,000 层的合法文件照常读出（五档 / 999），正式记录不改写它，备份不变；最深一层少一个右括号则是损坏，读备份。分数长到只写两个值也超过 1 MiB 时（一百万位以上，正常游戏达不到），不写文件，报写入失败，主文件与备份逐字节不变，不留临时文件。读入时主文件被独占，读不到，五档锁住；放开前 `Recheck` 仍读不到，放开后 `Recheck` 读出五档 / 900，不写任何文件；主文件损坏而备份被独占时，放开后 `Recheck` 读备份，下一次正式记录修复主文件。30 万位分数的完好文件读入并记 20 次正式记录在 10 秒内完成（防 Mono 上每次记录都解析长数；.NET 解析长数很快，旧写法在 .NET 宿主上也会通过，这一例只在 Unity 的 Mono 上区分新旧） | V115-D03 |
| `Tests/EditMode/Presentation/V115DifficultyRecordTests.cs` 加 `V115_D03_AWriteWaitsWhileAnotherCopyIsWritingAndKeepsWhatItWrote`、`V115_D03_AWriteThatCannotTakeTheLockIsReportedAndDoneAtTheNextNote`、`V115_D03_ALoadWaitsWhileAnotherCopyIsWriting`、`V115_D03_TwoStoresWritingAtTheSameMomentNeverLoseAValue`，以及冻结前对抗检查后加的 `V115_D03_ALockFileThatCannotBeWrittenNeverStopsTheRecord`（2 例）（复核第 6 轮 F15，表现宿主 2,908 → 2,914） | 测试自己扮演另一份游戏，占住记录的锁文件：<br>· 三档 / 100 的记录上正式通关四档、单手 501，这一次记录要等着；等待期间主文件逐字节不变，测试把它写成五档；放开后记录写入，取文件与内存的较高值五档 / 501，不报错，这一局不算打开了新档位；写完锁已放开。<br>· 锁一直不放（超过等待上限）：记录在有限时间内返回，报写入失败、记为待写，文件不动；紧接着的下一次记录不再等待（1 秒内返回），仍记为待写；放开后下一次正式记录写入五档 / 600。<br>· 锁文件是只读的：照常写入，且只读的锁文件仍能挡住同时的另一个写入者；锁文件位置是一个文件夹（打不开）：不用锁照常写入，不报写入失败，但报 `LastLockIssue`。<br>· 主文件不在（另一份正写到一半）、备份是二档 / 40 时，读入要等着；测试写入五档 / 900 再放开，读入读到五档 / 900 而不是备份；锁一直不放时读入在有限时间内按文件现状读出。<br>· 两个读同一份记录的对象在两个线程里同时写，一个把分数升到 20 万位，一个通关四档，重复 40 轮，每轮重开都同时有两个值，都不报错 | V115-D03 |
| `Tests/PlayMode/V115ReviewRound6PlayModeTests.cs` `PLAY_V115_F17_EverySmallPipTileDrawsItsFourEdges`（复核第 6 轮 F17） | 牌型精研战利品（散点、全蓝、一对）与指定升级对话框（只看对话框里的，下面被盖住的页面不算）里，每一个无贴图的小点数格：从实际渲染的画面上读像素，四条边各至少有一整行或一整列像素是边框色（行内八成以上）。新局对话框、战利品与指定升级上有颜色的细线（新局的规则线、按钮的高光线等，见 F-011；透明的不算）在屏幕上至少 1 像素粗；结算单的标题线与结果页印章的内框在下一行的 F18 用例里查。两档窗口都跑 | V115-U01（制作质量） |
| `Tests/PlayMode/V115ReviewRound6PlayModeTests.cs` `PLAY_V115_F18_TheResultOfAWonRunShowsNoBadgeOfTheLastStage`、`PLAY_V115_F18_AContinueDuringTheBossReceiptLeavesNothingOfItOnTheResult`、`PLAY_V115_F18_AContinueDuringAStageReceiptLeavesNothingOfItInTheShop`、`PLAY_V115_F18_AStageQualifiedBeforeTheMainMenuKeepsItsCheck`（F18） | 调试局一次提交过关（“画出”指元素在、且计入上层画布组之后的透明度大于 0；结果页与商店里不该有的包括存档恢复时画的“已达标”小勾）：<br>· 照玩家的走法（最后一关），计分演出与首领结算单的揭示都照常播完，结算单上本关的小勾画出（前提），结算单标题下的细线至少 1 像素粗，按结算单的按钮进整局结果：第一帧起小勾就不画出；结果页入场结束后，小勾、大印章、结算单的继续与跳过按钮、飞金币都不画出，“全关完成”印章的内框至少 1 像素粗；保存 `f18-run-won-default`。再从结果页重播上一手：重播中本关的印章照常画出；重播结束回到结果页，又什么都不留。<br>· 照回放的走法，首领结算单还在揭示时直接发 Continue，揭示的时间在结果页上走完后，同样什么都不留；保存 `f18-continue-during-receipt-default`。<br>· 普通关的结算单揭示中发 Continue 进商店，商店里同样不留结算单的按钮与飞金币。<br>· 第 1 关还剩提交时达标，印章播完后小勾画出；暂停 → 主菜单 → 继续，回到这一关仍画出一个小勾（不是两个） | V115-D06、V115-Z03（制作质量） |

## 实现修正（测试发现的缺陷）

| 编号 | 发现于 | 缺陷 | 修正 |
| --- | --- | --- | --- |
| F-001 | `V05SessionTests.V05_C29ShortensTheStraightThatTheNotPlayableQuoteReads` | 商店“现在打不出”的报价直接读简单顺子的参数（现在是下限 2），而不是叠加后的所需长度 | `GameSession.Shop` 改用 `HandEvaluator.RequiredStraightLength`；测试原断言 (4, 4) 不变 |
| F-003 | 冻结 `e32d2a7f` 的门禁通过后、构建前，协调者读构建入口时发现 | `Editor/PrototypeBuild.cs` 的发行内容检查仍要求 p1.1.4 的 150 张卡、13 个牌型。p1.1.5 是 153 张、14 个（加了散点），按此构建会直接报 “Incomplete p1.1.5 content”。W9B 改版本号时漏了这两个数，冻结前也没有先出开发构建 | 改为 153 与 14，并注明出处。冻结点再前移一次，全部测试、巡检与宿主重跑；重跑前用一个不提交的临时编辑器脚本，以同样的构建配置出 Windows 与 macOS 开发构建，确认构建能完成 |
| F-004 | 独立复核第 2 轮 F06（冻结 `a145dca2` 的 `u01-loot-claimed-scatter` 截图） | 领取牌型或颜色升级后，卡片（与浮窗）仍从当前等级再算一次“直接升级”，散点 Lv.0 → Lv.2 领取后读成“Lv.2 → Lv.4 ×5 → ×9”。货架上买下的升级行同理（行留在货架上，读出下一级）。V1.1.4 起就是这样，散点成为可升级牌型后复核者注意到 | `GameApp.Loot15.cs` 已领取的升级写“已升级：当前 Lv.N”加当前倍率或牌型倍率；`GameApp.Shop14.cs` 已买的行写“当前 Lv.N · ×M”或“当前 N 级 · 牌型倍率 +X”，浮窗同。领取前的那一刻的等级没有存进会话，所以写当前值而不是“从 → 到”。U01 用例加断言（见上表） |
| F-005 | 独立复核第 3 轮 F07（冻结 `7cbb7a85`；复核者用独立 Mono 载入冻结与成品里的 `FormalRecordStore` 复现） | 正式记录的读法只看首尾是不是大括号，再用两条正则各取一个值。把完好记录 `{"schema":1,"historicalHighestHandScore":"100","highestDifficultyCleared":4}` 的第二个逗号改成句点，仍读成通关四档、五档可选，没有报损坏。违反 RULES_DELTA §8.3 与 V115-D03“文件损坏时回到一档”。原有 D03 用例只改了难度值本身，没有改到结构 | `Runtime/FormalRecordStore.cs`：整份文本必须正好是一个合乎 JSON 语法的对象（逐字检查字符串、转义、数、true/false/null、数组与嵌套对象，嵌套最深 32 层），两个值只从这个对象自己的成员里取，键名按解码转义后的文字比较；同一字段出现两次（包括一次用转义写法）、最高分不是规范十进制字符串都算损坏。写回时按读到的位置替换这两个值，不再用正则，嵌套对象或字符串里的同名字段不受影响。去掉了 `Regex`。有完好备份时仍读备份（V1.1.1 起的做法）。新增用例见上表 |
| F-006 | 独立复核第 3 轮 F08（冻结 `7cbb7a85` 的 `u01-shelf-default` 与 `f06-shelf-bought-default` 对照） | 买下的商品留在货架上，价格按钮按当时的状态重新报价。散点、全红各花 2 金币，买后升到 1 级，按钮读“3 已购买”（下一级的价）。同一缺陷也在“自己一买就涨价”的服务（O01、O05、O06、O08–O11）、买 O02 后的道具与骰子，以及商品详情的价格行里，V1.0 起就有 | `ShopOffer` 加 `paidPrice`（存档结构仍是 11：p1.1.5 还没有发布过存档，旧版本存档本来就清除；缺这个字段的存档读作 0）。购买时记下实付；`GameSession.GetOfferPrice` / `GetOfferNetPrice` 对已卖出的商品返回实付，货架的价格按钮与商品详情都经它取价，所以一处修正全部生效，外观不变。存档校验加一条：只有卖出的货架商品可以有实付，且不为负（“商品买价无效。”）。新增用例见上表 |
| F-002 | W9C 的 1280×720 过滤运行：`PLAY_V114_RES01_…_WindowInspection`（01-new-run 页）、`PLAY_V24_SC16_SE04_*`（六个风格） | 新局面板难度卡的小字（状态 17、说明 17、终关目标 18 单位）在 1280×720 只有 11.3 / 12 px 的字身、11 / 12 px 的笔画高度，低于 SC-05 与 RES02 的 13 px | `GameApp.Difficulty115.cs`：这三处改用 `UiKit.ReadableSize114(原尺寸, 14)`——1920×1080 下尺寸不变，窗口缩小时字身不小于 14 px（1280×720 为 21 单位；最长的状态“通关四档后解锁”与终关目标“460,000,000”仍在框内，D05 用例检查）。测试断言不变 |
| F-007 | 独立复核第 4 轮 F09（冻结 `b8b8d2e2`；复核者用独立 Mono 载入冻结与成品里的 `FormalRecordStore` 复现） | F-005 之后还有两处。<br>1. 读文件时用 `string.Trim` 去掉对象前后的空白，它连换页符、垂直制表和 Unicode 空格也去掉；UTF-8 解码又把坏字节换成 U+FFFD。对象后多一个换页符，或字符串成员里一个字节换成 FF，这样的文件都读成通关四档，有完好备份也不用；正式通关后坏文件还被轮换成备份。<br>2. 损坏的主文件回退到备份后，如果下一次正式通关没有升高记录，就不写文件，坏文件一直留着，每次启动都报损坏 | 文件按严格 UTF-8 解码，坏字节就是损坏；只去掉开头一个 BOM 和 JSON 的四种空白（空格、制表、换行、回车）。主文件损坏，或缺失而读了备份时，记为文件没有保存当前记录（`PendingWrite`），下一次正式记录即使没升高也写入；练习与调试照旧不写。写入时按同样的严格读法重新判断现有主文件，只有完好的才轮换成备份。<br>冻结前协调者另派一个没看过实现思路的子代理做对抗检查，补了三处：写入时取文件与内存的较高值，记录永不降低（读入时打不开的完好文件不会被备份里的较低值盖掉）；主文件不完好时从完好备份的原文出发写，备份的其他成员保留；超过 1 MiB 的文件按损坏处理，不读进内存。新增 `ClearedByLastNote`（这一次记录本身打开的档），结果页的“解锁下一档”改读它，写入时从文件取到的较高值不算这一局解锁。<br>`RECORD111_ADamagedFileFallsBackToASoundBackupAndDoesNotReplaceIt` 没有改，照样通过：较低的一手仍返回“没升高”，记录值不变，只是现在顺带把坏文件换成备份的值 |
| F-008 | 独立复核第 4 轮 F10（同上；复核者用真实购买命令买下后改存档载荷） | 恢复存档时只检查已买商品的实付不为负。2 金币买的散点改成 0、3 或 2,147,483,647 都能读回并显示 | 每次购买都在命令回执里留下一条“Purchased”效果（商品 id、价格），一局的回执全程保留。存档校验加 `ValidatePaidPrices`：已买商品恰有一条购买回执，实付等于它；仍在售的商品没有购买回执；货架卡牌的本店买价记录等于实付。只有调试工作区（`debugWorkspace`，不带原局的回执）可以有没有回执的已买商品。购买回执本身也要对得上：一条购买效果只能在买这件商品的 Buy 命令的回执里，每条命令一条，价格不超过命令开始时的金币，开始时的金币减价格、加战利品金币，等于回执与购买效果记下的剩余金币。不合时报“商品买价与购买回执不符。”（调试工作区的豁免最初写成看 `isDebug`，对抗检查发现普通对局刚复制成调试工作区时 `isDebug` 还是 false，已改） |
| F-009 | 独立复核第 5 轮 F11–F13（冻结 `e5e91620`；复核者用独立 Mono 载入冻结与两个成品包里的 `FormalRecordStore` 复现） | F-007 之后还有三处。<br>1. F11：写入时把“文件在、但打不开”当成没有可用的主文件。别的程序以只读、共享写与删除的方式一直占着 4 档 / 100 的主文件时，读入回退到 3 档 / 40 的备份，下一次正式记录照样用备份的值替换了主文件，重开五档重新锁住、最高分降低。F-007 的对抗用例只覆盖了“写入前已放开”。<br>2. F12：恰好 1 MiB、末尾无换行的完好记录，写回时补了换行，文件变成 1,048,577 字节，下次读入超限、回退到备份，刚写的五档 / 501 丢失。<br>3. F13：读入后才损坏的主文件，下一次正式记录如果什么都没升高、也没有待写，就不写，重开时回退到较低的备份 | `Runtime/FormalRecordStore.cs`：读文件统一经 `Inspect`，分四种：不存在、完好、损坏（超过 1 MiB、不是 UTF-8、不是一个完好对象）、打不开（被占用、无权限等）。打不开不算损坏，内容未知：读入时照旧读备份；写入时主文件打不开，或主文件不完好而备份打不开，就不写，记为待写（`PendingWrite`）并报 `LastWriteIssue`，像写入失败一样在之后的正式记录里重试，到能读时取文件与内存的较高值写入。写出的文件必须读得回：带着原有成员会超过 1 MiB 时，只写两个值，被替换的原文件照常成为备份。每次正式记录在不需要写的时候也看一眼主文件（`FileHoldsRecord`）：损坏、被删、或两个值与内存不同，就当场写回；打不开时留到下一次；文件已存着当前记录时不写。练习与调试照旧不写。文件一直打不开时，这一局的新记录要等能读时才写入，游戏先关闭则这一次不保存，与写入失败相同。<br>冻结前协调者另派一个没看过实现思路的子代理做对抗检查（在临时目录用 .NET 与 Unity 的 Mono 两种运行时试攻），它报两个缺陷、几项风险，处理如下：<br>· 合法 JSON 嵌套 32 层以上被当成损坏（扫描器限 32 层），下一次正式记录用备份的较低值改写了它：扫描改用显式栈，嵌套深度只受 1 MiB 文件大小限制。<br>· 分数长到一百万位以上时，只写两个值也超过 1 MiB，写出的文件下次读不回：这种记录不写，报写入失败（正常游戏达不到）。<br>· 每次正式记录都把文件里的分数解析成大数，Mono 上 10 万位的分数每条命令要 15 秒：分数改为按规范十进制文本读、比较和写，`HistoricalHighestHandScore` 只在被读取时才解析一次；新增 `HistoricalHighestHandScoreText`。<br>· 读入时文件被别的程序占着，菜单与新局面板要等下一次正式命令才读到真实记录：新增 `ReadBlocked` 与 `Recheck`，游戏每次取记录时，若上次读不到就再看一眼，能读了就取较高值，不写文件（`GameApp.Records111.cs` 一行）。<br>· 另两处小改：字节序标记写成 `'﻿'` 转义；写入时路径不合法的异常（Mono 上 `Path.GetDirectoryName` 抛出）按写入失败处理，不再抛给游戏。<br>维持原样、记为剩余风险的：备份被别的程序占着、只读或是目录时 `File.Replace` 失败，按写入失败处理并在之后的正式记录重试，期间外部程序降低主文件、或游戏在锁放开前关闭，这一次不写回；别的程序在检查与替换之间高频改写主文件，可能把一个坏文件轮换成备份；同时开两个游戏共用一个记录文件，写入可能因共享冲突失败（没测到记录降低）。这些都需要外部程序同时干预；当前进程内的读写顺序不会降低记录。新增用例见上表 |
| F-010 | 独立复核第 6 轮 F15（冻结 `6baca956`；复核者在 Windows 的 Mono 上让两个记录对象同时写，冻结测试程序集与两个成品包的 DLL 各复现 1–3 / 350 次） | 两个记录对象（同时开的两份游戏，或一个进程里的两个对象）同时写同一份记录时，各自读文件、合并、再替换。较晚的一次替换用的是它先前读到的内容，把另一份刚写入的四档换回三档，两边都报成功，重开五档重新锁住。F-009 把“两个游戏共用一个记录文件”记为剩余风险时，以为只会报写入失败，这一判断不对 | `Runtime/FormalRecordStore.cs`：写入从读文件到替换完成，全程持有记录旁的锁文件（`<记录>.lock`，以不共享的方式打开，同时只有一个记录对象能打开它）；同一进程里的记录对象另有一把进程内的锁，与锁文件一起保证同时只有一个写入者，所以每次写入合并的都是另一份最后写下的内容。锁被别人占着时等待（上限 2 秒，写入本身是毫秒级）；超过上限按写入失败处理（报 `LastWriteIssue`、记为待写，下一次正式记录重试），之后的写入只试一次、不再等待，直到再拿到锁，免得占着锁卡住的另一份让每条命令都停 2 秒。读入（`Load`、`Recheck`）与每次记录前看一眼文件（`FileHoldsRecord`）也在持有锁时读：读入等对方写完，看一眼时锁被占着就留到下一次（对方正在写）；它们只打开已有的锁文件、从不创建（读入不产生文件的旧用例照旧通过）。锁文件第一次写入时创建，之后一直留在记录旁边。锁文件只读时照样当锁用；打不开（是个文件夹、没有权限）时不用锁照常写，与加锁之前相同，并报 `LastLockIssue`，游戏记进日志。<br>冻结前协调者另派一个没看过实现思路的子代理做对抗检查（在临时目录用 .NET 与 Unity 的 Mono 编译源文件副本，两个进程、多个进程与多线程反复同时写，并杀进程、留陈旧锁文件、只读锁文件），它报一个缺陷、几项风险，处理如下：<br>· 第一版写完就删除锁文件：另一份恰在删除时打开它，得到的是“拒绝访问”而不是“被占用”，不等待就报写入失败（两进程每几百次记录 1–2 次）。没有静默降低，但这次通关要等下一条命令才写入，其间退出游戏则重开后锁住。改为锁文件不删除。<br>· 读入先确认没有写入者、再读文件，中间若被系统挂起（插桩加 15 毫秒停顿后可复现），仍可能读到较旧的备份（只影响显示，文件不降低）：改为持锁读。<br>· 看一眼文件时不取锁，恰好读着主文件会让另一份的替换因共享冲突失败（报告并重试）：改为持锁看。<br>· 占着锁卡住的另一份让每条命令停 2 秒：改为超时一次后不再等待。<br>· 只读或是文件夹的锁文件让以后的写入全部失败：如上处理。<br>它的复测：修正前的 `6baca956`，两进程 150 轮静默丢失通关 6 次、Mono 多线程 350 轮丢失 346 次；第一版修正在两进程、多进程、多线程、杀进程的各组里都没有静默降低，见到的写入失败都有报告。<br>按上面改完后同一子代理复测第二轮（.NET 与 Mono）：锁协议本身两进程各 2 万次，碰撞 3,617 / 2,346 次全部按“被占用”等待；两进程百万位分数加读入进程 300 / 200 轮、短分数 200 / 150 轮、四进程 600 与 1,200 次记录、多线程 350 轮、随机杀进程 40 轮，静默降低与写入失败都是 0，读入进程看到的值没有下降；记录的 EditMode 用例在两种运行时都全过。只读锁文件可用；锁被别的进程一直占着时，读入等 2 秒一次，第一次需要写的记录等 2 秒并报告，之后每次记录 0 毫秒、记为待写，放开后下一次 7 毫秒写入。它另指出两处，处理如下：锁文件打不开时不用锁写入原先不留痕迹，现报 `LastLockIssue` 并记日志；第一次写入（创建锁文件）之前，读入与看一眼都不取锁（例如刚从 V1.1.4 升级、已有记录文件时），插桩停顿后 969 次读入有 56 次读到较旧的值、12 次写入失败（都有报告），不插桩的 15 万次读入没有出现，只影响显示，记为剩余风险。<br>剩余风险：macOS 播放器的 Mono 只在一个进程之内执行文件的独占打开（对抗检查读 `libmonobdwgc-2.0.dylib` 得知，没有用操作系统的文件锁），所以 macOS 上同时开两份游戏仍可能互相覆盖；同一进程内由进程内的锁保证。macOS 从访达再开同一个应用只会切回已开的那份，要用终端 `open -n` 或复制一份应用才能同时开两份；macOS 本来就没有条件实机验证，记为缺口。新增用例见上表 |
| F-011 | 独立复核第 6 轮 F17（冻结的 `u01-loot-default.png`（1280×720）与分辨率巡检 `1280x720/11-study.png`） | 牌型的小例子（边长不到 36 单位的无贴图点数格）边框宽 1 个设计单位，1280×720 下只有 2/3 像素，底边或右边常常一个像素都没画上，散点、一对、顺子的小格缺笔。V1.1.4 的 720p 指定升级里已有 | `UI/UiKit.cs` 加 `Hairline115`：1 个设计单位与 1 个屏幕像素中较大的一个（720p 为 1.5 单位），1920×1080 及更大的窗口仍是 1 单位。`UI/GameApp.Art07Shop.cs` 的 `Art07PipTile` 无贴图小格的边框用它。<br>冻结前的对抗检查用设计坐标逐一推算，又找到七处同样 1 单位、在 720p 常常不画的线，一并改用 `Hairline115`：通关结果页“全关完成”印章的内框（`GameApp.Art07Results.cs`）；结算单标题下与明细每行下的细线、新局对话框的规则线（都经 `ReceiptRule071`，`GameApp.Art071Screens.cs`）；手册的分隔线两处（`GameApp.V05.cs`）；计分明细每行的底线（`GameApp.Art07ScoreDrawer.cs`）；关卡卡片战利品前的细线（`GameApp.V10.cs`）；按钮的高光线（`UiKit.cs`）。<br>剩余：窗口大小改变时主界面整体重画，但已经打开的手册或指定升级对话框保持打开时的线宽，关掉再开才更新（与字号等其他按窗口计算的尺寸相同）；最小的点数格（13 单位以下）在 720p 角上的点几乎贴边，修正前也在 1 像素之内。新增用例见上表 |
| F-012 | 独立复核第 6 轮 F18（冻结的 Windows 成品回放，七局的 `29-RunWon-boss.png` 与 `30-final-RunWon.png`） | 1. 通关后的整局结果页顶上留着最后一关的“达标”小勾：小勾只在商店与关卡预览里隐藏，结果页没有本关得分框，它停在原处。普通玩家通关同样会看到（耗尽骰子结束的一局也会）。<br>2. 回放在首领结算单还在揭示时就发出最后的 Continue；揭示的时间在结果页上走完时，把结算单的“查看整局结果”按钮重新打开，留在结果页右下角。玩家的按钮要等揭示结束才可按，所以只有回放会这样 | 1. `UI/GameApp.Art07PostEffects.cs`：整局结果页（`RunWon`、`RunFailed`，且不在重播演出）把印章所在的图层设为透明；每次重画与每帧都判断，所以结果页第一帧起就没有小勾。印章本身的状态不变，从结果页重播上一手时照常显示。（第一版直接隐藏印章，对抗检查指出隐藏后要等下一次达标才会再显示，从结果页重播上一手就没有印章了，改为只把图层设为透明。）<br>2. `UI/Art07SettlementReveal.cs` 加 `Abandon`，`UI/GameApp.Art07Settlement.cs`：结算单所在的页面已经不在（揭示中发出的 Continue 让对局往下走了）时，揭示就此停止，不再去动那一页的按钮；回到那一页时照旧画成揭示完的样子。页面检查放在速度选项的同步之前（对抗检查指出，速度选项恰在同一帧改变时会先把揭示完成在新页面上）。<br>3. 回放（`Runtime/Verification/Art073CaptureTour.Release11.cs`）像玩家一样，每发一条命令前先等结算单或战利品的揭示结束（上限 10 秒，超时报错）。<br>4. 对抗检查另报一处 V1.1.5 之前就有的：达标后暂停 → 主菜单 → 继续，这一关的小勾不再出现（离开到主菜单会隐藏印章，只有新的达标才会再显示它，而存档恢复时画的“已达标”小勾只在本关没有印章时才画）。`Runtime/Presentation/Art07QualifiedStamp.cs` 加 `Shown`，`UI/GameApp.Play11.cs` 在本关印章被隐藏时也画那个小勾。<br>第二轮复测（代码阅读）：结果页从第一帧起透明、从结果页重播上一手时印章照常显示、回主菜单再继续或开新局时图层恢复，没有找到该显示时透明的路径。新增用例见上表 |

## 待办（依赖其他工作包）

- ~~8 组货架向量~~：已按 W4 独立参考替换（T-014）。~~规则宿主钉住 p1.1.4 数值的用例与四组黄金用例~~：已改写（T-015 与 `TEST_CHANGES_RULES.md`）。
- ~~`ItemAndSaveTests.TwentyFourStageFlow…`~~：已按 T-025 调整构筑，会话宿主 643/643；配置换成定稿曲线后重跑一次。
- Unity EditMode 全套（2026-12-06 诊断运行，未冻结）：8,207 通过、4 失败。`ItemAndSaveTests.TwentyFourStageFlow…` 见上一条；`V21WrapTests.FW11…` 已按 T-024 改；`PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization` 两例报“载入的配置散列与构建身份不同”：`Resources/BuildIdentity.json` 仍是 p1.1.4 的身份，冻结时 `tools/v115_delivery.py identity` 会按 p1.1.5 配置重写，不改测试。
- Python 全套（2026-12-06，按模块并行跑、git 在 PATH 上）：除下面两组外全部通过，这两组都不是改断言能解决的，是要补的产物：
  - `tests/test_art_v11_install.py`（11 项）：另外五套风格还没有 C159–C161 的插画与图标（“ids missing ['C159', 'C160', 'C161']”）。CP1 签署后推广美术时补齐，不改测试。
  - ~~`tests/test_v21_title_chars.py`（2 项）与 `tests/test_v21_linebreak_words.py`（1 项，“四对子”已不在任何文字里）~~：CP1 后已重新生成。
    - 标题字表 685 字、粗体字表 1,095 字，重烘粗体与四套标题图集。
    - 断行词表删去失效的四对子、当作、相等，加 18 个词：卡面里被断开的“成对”“明星”“别的”，与难度说明的用词。
    - 难度说明也进了词表的语料（T-044）。
    - 测试断言没有改动。
- Unity PlayMode 全量（2026-12-07，W9C 与 F-002 之后，未冻结；协调者窗口运行）：
  - 1920×1080：552 通过、10 失败（`artifacts/cache/v115/play_full_1080_r2.log`，NUnit `evidence/v115/unity/nunit-20261207-133109.xml`）。
  - 1280×720：553 通过、9 失败（`artifacts/cache/v115/play_full_720_r2.log`）。
  - 两轮共有的 9 个失败都是美术待办，原因已逐个核对（W9C_NOTES §4），不改测试，CP1 后推广美术时补齐：
    - 缺 C159–C161 的插画或图标：`PLAY_ART071_FullArtEveryContent…`、`PLAY_ART071_FullArtGallery…`、`PLAY_V13_CompactIcons…`、`PLAY_W22I_04`。
    - 内容数仍是 184：`PLAY_Bootstrap_RealReferences71Icons…`、`PLAY_W22I_01`。
    - 第 329 行取不到 C159 插画后空引用：`PLAY_W22I_05`。
    - 卡牌图库的“缺图”占位字压在稀有度环上，对比度不够：`PLAY_V13_CT01_CT02…`、`PLAY_W20X_00`。
  - 1080p 多出的 1 个是 `PLAY_ART07_ToastPausePreservesVisibleTime…`：
    - 提示条只在可见时累计显示时间，2.2 秒后移除。长提示在可见时要先做 GPU 读回与截图，全量负载下这两步用了约 4 秒，随后找不到“详情”按钮（`Expected exactly one active Button named ToastDetails07 / But was: 0`）。
    - 同一构建单独运行通过（1/1，`artifacts/cache/v115/toast_1080_alone.log`）；720p 全量也通过。p1.1.4 两轮全量都通过。
    - 判断为计时余量问题，不是 p1.1.5 的改动引起的。现在不改测试；冻结运行再失败时，改为在截图前确认按钮仍在，或让截图期间不计提示条的显示时间，并登记。
- 冻结提交 `0969f915` 的运行记录（失败的轮次保留，不删）：
  - EditMode 全量 8,211 / 8,211（`nunit-20261207-172905.xml`）。
  - PlayMode 1920×1080 第 1 轮：561 通过、1 失败（`nunit-20261207-185249.xml`，日志 `artifacts/cache/v115/freeze_play_1080.log`）。
    - 失败的是 `PLAY_V114_THEMEGEOM_M01_TrayAndCards("glass")`，超时 180 秒，实际用了 912 秒；其余五个风格各 2.3 秒，上一轮全量里玻璃也是 2.3 秒。
    - 同一时刻日志里 Unity 授权客户端弹出 “Are you online?: Connect to the internet and confirm your license…”。开局时它已记 “Access token is unavailable; failed to update”。编辑器主线程被这个提示挡住约 15 分钟，提示消失后用例才继续。
    - 其余 561 例的耗时与上一轮全量相同，提示条用例这一轮通过。
    - 判断为环境（授权在线确认）问题，不是产品缺陷，不改测试。1080p 全量重跑一轮，以完整通过的那一轮进门禁。
  - PlayMode 1280×720：562 / 562（`nunit-20261207-195857.xml`），提示条与托盘用例都通过。
  - PlayMode 1920×1080 第 2 轮：562 / 562（`nunit-20261207-210702.xml`，日志 `freeze_play_1080_r2.log`），没有出现授权提示。进门禁的是这一轮。
  - 分辨率巡检，六套风格 × 11 档：六份都是 PASS。巡检用的 run-id 是 `freeze-0969f915-v115-<风格>`。
  - 宿主：规则 4,580、会话 643、表现 2,856 全过。Python 全套 783 例里有 3 个失败、3 个出错，都在 `test_v115_delivery_packages`，原因是上一条 T-043 里漏改的夹具，记录在 `evidence/v115/hosts/freeze-0969f915/`。
  - 改了夹具以后冻结点移到新的提交（只动了 `tests/` 与文档）。重新写构建身份，在新提交上重跑分辨率巡检与宿主。
  - EditMode 与两档 PlayMode 的 NUnit 报告绑定的是 `DicePrototype/` 的逐文件散列与程序集，与提交号无关。`DicePrototype/` 没有变，所以这三份报告沿用。
- 冻结提交 `e32d2a7f` 的运行记录：
  - 分辨率巡检六套都是 PASS。
    - 默认与玻璃各有一次运行在还原 `DiceChineseFallback.asset` 时报 “PermissionError: Access is denied”（文件被短暂占用），巡检在第 4、第 6 档中止。
    - 这两套换新 run-id（`-r2`）整套重跑后 PASS；中止的那两个目录保留。
  - 宿主：规则 4,580、会话 643、表现 2,856、Python 783，全部通过（`evidence/v115/hosts/freeze-e32d2a7f/`）。
  - PDB 核对：5 个程序集、368 个源文件、0 不符。门禁通过，绑定 10,221 个文件。
  - 之后读构建入口时发现 F-003，这个冻结点作废，留作记录。
- 冻结提交 `d8f2debd`（最终），一条脚本按顺序跑完，日志在 `artifacts/cache/v115/freeze3/`：
  - 身份与测试发现：EditMode 8,211 例，PlayMode 562 例。
  - EditMode 8,211 / 8,211（`nunit-20261208-022340.xml`）。
  - PlayMode 1920×1080 562 / 562（`nunit-20261208-033201.xml`）；1280×720 562 / 562（`nunit-20261208-043656.xml`）。两轮都一次通过，没有授权提示。
  - 分辨率巡检：六套风格各 11 档，第一次就全部 PASS（`freeze-d8f2debd-v115-<风格>-r1`）。
  - 宿主：规则 4,580、会话 643、表现 2,856、Python 783。
  - PDB 核对：5 个程序集、368 个源文件、0 不符。
  - 门禁通过，绑定 10,357 个文件（`evidence/v115/unity/build-gate.json`）。
  - 构建：Windows x64 构建 `cea02c52…`，macOS Universal 构建 `69f73bcc…`，都成功。
  - 打包：Windows ZIP 465,882,741 字节，313 个文件；macOS ZIP 506,299,612 字节，315 个文件。
  - 成品回放（解压 Windows 包）：
    - 一档轨迹在六套风格各一局，都是 RunWon，通关记录 0 → 1；
    - 三档轨迹在默认风格一局，RunWon，记录 2 → 3。
    - 每局 31 张图，日志错误 0（`evidence/v115/replays/final/index.json`）。
- **独立复核第 1 轮**（Codex 只读会话，报告存为 `evidence/v115/review/round1-d8f2debd.md`）：规格符合性“有缺陷”，制作质量“未完成”。33 项中 28 项通过，1 项有缺陷，4 项未完成。
  - F01（D04）：旧存档清除时没有提示。这是与 V1.1 用户决定 G6（“自动删除，不再提醒”）的冲突。2026-12-08 用户答复“Keep silent”：维持静默，代码与测试不改，方案文字勘误（[F01_DECISION](F01_DECISION.md)）。
  - F02–F05：都补了测试，见“新增的测试”最后五行。
    - 规则宿主 4,598、会话宿主 653。
    - 三个新 PlayMode 用例在 1080p、720p 都通过。
  - `d8f2debd` 的冻结因此作废，补完后重新冻结。它的两个 ZIP、包收据与回放移到各自的 `superseded-d8f2debd/` 目录（`Releases/p1.1.5/`、`evidence/v115/packages/`、`evidence/v115/replays/`），第 1 轮报告里指向 `replays/final` 的链接因此要到 `replays/superseded-d8f2debd/final` 找。
- 冻结提交 `a145dca2`（第 2 轮复核用），日志在 `artifacts/cache/v115/freeze4/`：
  - 第一次在 `45044168` 上启动时身份检查失败：黄金文件记着两份方案文件的散列，F01 勘误后与生成器不符。按设计重生成（只有散列变化，2,582 个用例不变），提交为 `a145dca2` 后重跑。
  - 身份与测试发现：EditMode 8,239 例，PlayMode 565 例（第 1 轮后加了 28 + 3）。
  - EditMode 8,239 / 8,239（`nunit-20261208-104645.xml`）。
  - PlayMode 1920×1080 565 / 565（`nunit-20261208-115632.xml`）；1280×720 565 / 565（`nunit-20261208-130231.xml`）。两轮都一次通过。
  - 分辨率巡检：六套风格各 11 档，第一次就全部 PASS（`freeze-a145dca2-v115-<风格>-r1`）。
  - 宿主：规则 4,598、会话 653、表现 2,856、Python 783。
  - PDB 核对 0 不符。门禁通过，绑定 10,509 个文件。
  - 构建：Windows x64 `fa8c37e4…`，macOS Universal `2c69dfc9…`，都成功。
  - 打包：Windows ZIP 465,873,833 字节，313 个文件；macOS ZIP 506,299,450 字节，315 个文件。
  - 成品回放（解压 Windows 包，313 个文件逐一核对）：一档六套风格都是 RunWon，通关记录 0 → 1；三档默认风格 RunWon，记录 2 → 3。共 217 张图，玩家日志没有异常行（`evidence/v115/replays/final/index.json`）。
- **独立复核第 2 轮**（新的 Codex 只读会话 `01a25683-f837-7f11-92b2-f52b2decae08`，报告存为 `evidence/v115/review/round2-a145dca2.md`，SHA-256 `3e64aba4…47d4`）：规格符合性“通过”，制作质量“有缺陷”。第 1 轮的 F01–F05 全部关闭。
  - F06：领取散点战利品后，已领取的卡读成下一次假设升级（Lv.2 → Lv.4）。修正为 F-004，U01 用例加断言。
  - `a145dca2` 的冻结因此作废，修完后重新冻结并复核第 3 轮。它的两个 ZIP、包收据与回放移到各自的 `superseded-a145dca2/` 目录，第 2 轮报告里指向 `replays/final` 的链接要到 `replays/superseded-a145dca2/final` 找。
- 冻结提交 `7cbb7a85`（第 3 轮复核用），日志在 `artifacts/cache/v115/freeze5/`：
  - 身份与测试发现：EditMode 8,239 例，PlayMode 565 例（F-004 只加断言、改 T-046，用例数不变）。
  - EditMode 8,239 / 8,239（`nunit-20261210-004652.xml`）。
  - PlayMode 1920×1080 565 / 565（`nunit-20261210-015700.xml`）；1280×720 565 / 565（`nunit-20261210-030304.xml`）。两轮都一次通过。
  - 分辨率巡检：六套风格各 11 档，第一次就全部 PASS（`freeze-7cbb7a85-v115-<风格>-r1`）。
  - 宿主：规则 4,598、会话 653、表现 2,856、Python 783（`evidence/v115/hosts/freeze-7cbb7a85/`）。
  - PDB 核对：5 个程序集、372 个源文件、0 不符。门禁通过，绑定 10,653 个文件。
  - 构建：Windows x64 `5dbedb81…`，macOS Universal `cb0ba19e…`，都成功。
  - 打包：Windows ZIP 465,873,843 字节，313 个文件，SHA-256 `7f4bb103…ec1f`；macOS ZIP 506,299,559 字节，315 个文件，SHA-256 `bd1679e5…1711`。
  - 成品回放（解压 Windows 包，313 个文件逐一核对）：一档六套风格都是 RunWon，360 / 360 步，通关记录 0 → 1；三档默认风格 RunWon，306 / 306 步，记录 2 → 3。共 217 张图，玩家日志错误 0（`evidence/v115/replays/final/index.json`，SHA-256 `c24f94dd…98d8`）。
- **独立复核第 3 轮**（新的 Codex 只读会话 `01a25ea5-dae5-7511-9e82-03630131ac71`，报告存为 `evidence/v115/review/round3-7cbb7a85.md`，SHA-256 `8d653a7e…0e88`）：规格符合性“有缺陷”，制作质量“有缺陷”。33 项中 32 项通过；F01–F05 关闭，F06 的等级与倍率文字关闭。
  - F07（D03）：损坏的正式记录仍读成有效记录。修正为 F-005。
  - F08：已买的升级行显示下一级的价格。修正为 F-006。
  - 修正后（未冻结）：会话宿主 658/658、表现宿主 2,874/2,874、EditMode 全量 8,262/8,262（`nunit-20261210-070139.xml`）。
  - 定向 PlayMode（读价格或难度记录的 21 个测试文件，105 个方法、121 个用例）：720p 121/121。1080p 120/121，唯一失败的 `PLAY_ART07_ExtraCapture_S13UpgradeTargetsCancelAndRandomRange` 是源文件不变检查：运行中我把 `FormalRecordStore.cs` 临时换成下面那处改动，它读到的哈希正是改后的文件。不是产品缺陷，失败报告保留。
  - 等待期间补了 F-005 的一处：键名按解码转义后的文字比较，转义写法的同名字段也算同一字段（加 1 个损坏用例和一组读写断言）。之后表现宿主 2,875/2,875；EditMode 全量 8,263/8,263（`nunit-20261210-155440.xml`）；定向 PlayMode 1080p 重跑 121/121（`nunit-20261210-161405.xml`）。
  - `7cbb7a85` 的冻结因此作废，修完后重新冻结并复核第 4 轮。它的两个 ZIP、包收据与回放移到各自的 `superseded-7cbb7a85/` 目录，第 3 轮报告里指向 `replays/final` 的链接要到 `replays/superseded-7cbb7a85/final` 找。
- 冻结提交 `b8b8d2e2`（第 4 轮复核用），日志在 `artifacts/cache/v115/freeze6/`（失败的轮次保留，不删）：
  - 身份与测试发现：EditMode 8,263 例（F-005 加 19 例、F-006 加 5 例），PlayMode 565 例（只加断言）。
  - EditMode 8,263 / 8,263（`nunit-20261210-162329.xml`）。
  - PlayMode 1920×1080 第 1 轮：564 通过、1 失败（`nunit-20261210-173355.xml`，日志 `play_1920x1080_1.log`）。
    - 失败的是 `PLAY_V114_DRAG02_RearrangementAtTwoSevenAndTenCardsAndThreeCancellationRoutes`：三种取消方式里右键那一种报 “right / Expected: False / But was: True”，用时 2.7 秒。
    - 右键这一步用 `InputSystem.AddDevice` 加一只虚拟鼠标，再 `QueueStateEvent` 按下右键；`GameApp` 读 `Mouse.current.rightButton.wasPressedThisFrame`。Esc 那一步走 `RoutedKeyboard`，它把 `editorInputBehaviorInPlayMode` 设成 `AllDeviceInputAlwaysGoesToGameView`、`backgroundBehavior` 设成 `IgnoreFocus`；右键一步没有这样设，Game 视图不在前台时事件不会送进游戏。
  - PlayMode 1920×1080 第 2 轮：563 通过、2 失败（`nunit-20261210-184518.xml`，日志 `play_1920x1080_2.log`）。
    - DRAG02 同上。
    - `PLAY_ART07_ResourceDiagnostic_IsolatedRealRouteInventoryAndTwentySecondIdle` 超时 180 秒：它要一段 Game 视图在前台、没有键鼠输入的稳定观察期，诊断报告记 “diagnostic_failed”，没有等到。
    - 机器的空闲探测显示最后一次键鼠输入在当地 12:37 前后。资源诊断在 12:35 前后失败，那时机器上还有操作；DRAG02 在 12:59 失败时已无输入，Unity 窗口仍不在前台。
  - PlayMode 1280×720：565 / 565（`nunit-20261210-195209.xml`），新开的 Unity 窗口在前台，DRAG02 通过。
  - 同一代码在冻结前的定向 1080p 运行里 DRAG02 通过（7.3 秒，`nunit-20261210-161405.xml`）。判断为窗口焦点问题，不是产品缺陷。测试不改，也不放宽判定；照 [P0-V10](../../tasks/P0-V10.md) 第三次冻结的做法，等机器没有输入时重跑 1080p 全量。
  - PlayMode 1920×1080 第 3 轮：565 / 565（`nunit-20261210-231819.xml`，日志 `play_1920x1080_3.log`）。进门禁的是这一轮。
  - 分辨率巡检：六套风格各 11 档，第一次就全部 PASS（`freeze-b8b8d2e2-v115-<风格>-r1`）。
  - 宿主：规则 4,598、会话 658、表现 2,875、Python 783（`evidence/v115/hosts/freeze-b8b8d2e2/`）。
  - PDB 核对：5 个程序集、373 个源文件、0 不符。门禁通过，绑定 10,801 个文件。
  - 构建：Windows x64 `a021583d…`，macOS Universal `d78a74db…`，都成功。
  - 打包：Windows ZIP 465,875,711 字节，313 个文件，SHA-256 `33d1b7d9…bd8d`；macOS ZIP 506,301,450 字节，315 个文件，SHA-256 `676553e5…a418`。
  - 成品回放：解压 Windows 包，313 个文件逐一核对。一档六套风格都是 RunWon，360 / 360 步，通关记录 0 → 1；三档默认风格 RunWon，306 / 306 步，记录 2 → 3。共 217 张图，玩家日志错误 0（`evidence/v115/replays/final/index.json`，SHA-256 `290bf457…29fa`）。
  - 待办（不在本冻结内）：DRAG02 的右键一步应像 Esc 一步那样把输入固定送到 Game 视图，免得焦点再让它失败。这是测试改动，要登记并重新冻结，留到第 4 轮复核之后再定。（第 4 轮之后已按 T-047 改。）
- **独立复核第 4 轮**（新的 Codex 只读会话 `01a26283-b6d9-7823-aad2-762c5bceb838`，报告存为 `evidence/v115/review/round4-b8b8d2e2.md`，SHA-256 `fc7f5111…a5e`）：规格符合性“有缺陷”，制作质量“有缺陷”。33 项中 32 项通过，D03 有缺陷；F01–F06 关闭，F07 的原复现关闭、残留归入 F09，F08 的正常买卖关闭、存档校验归入 F10。
  - F09（D03）：修正为 F-007。F10：修正为 F-008。DRAG02 按 T-047 加固。
  - 修正后、冻结前，协调者另派一个没看过实现思路的子代理做只读对抗检查（不改仓库，在临时目录编译源文件副本试攻）。它报一个缺陷、两个风险：调试工作区的豁免看错了标志；读入时打不开的完好记录文件会被备份里的较低值盖掉；把回执连同实付一起改、或把购买效果挪到别的命令，仍能通过。三处都已修，见 F-007、F-008 的补充。另报的几处小问题：备份里的其他成员在修复时丢失、超大文件整读进内存，已修；转义写的分数字符串与 `2.0` 这样的难度写法按损坏处理，维持原设计（两个受管字段只接受规范写法，F-005 已登记“最高分含转义”为损坏）；写不进的文件每条命令重试一次，维持原行为。
  - 新测试先在旧代码上跑过：在冻结源码上，F10 的 3 个新用例全部失败，F09 的 15 个新用例失败 13 个（NUL 一例旧代码本来就拒绝，合法写法一例两边都通过）。对抗检查的三处修正逐一退回后，对应的 4 个新用例失败，恢复后通过。
  - 修正后（未冻结）：会话宿主 661/661、表现宿主 2,892/2,892；EditMode 全量 8,283/8,283（`nunit-20261211-022438.xml`）。PlayMode 720p 全量 565/565（`nunit-20261211-021205.xml`，在对抗检查的三处修正之前，含 F-007、F-008 的第一版与 T-047）；最终代码上读价格或难度记录的 121 个 PlayMode 用例（含 DRAG02）1080p 121/121（`nunit-20261211-024413.xml`）。
  - `b8b8d2e2` 的冻结因此作废，修完后重新冻结并复核第 5 轮。它的两个 ZIP、包收据与回放移到各自的 `superseded-b8b8d2e2/` 目录，第 4 轮报告里指向 `replays/final` 的链接要到 `replays/superseded-b8b8d2e2/final` 找。
- 冻结提交 `e5e91620`（第 5 轮复核用），日志在 `artifacts/cache/v115/freeze7/`：
  - 身份与测试发现：EditMode 8,283 例（F-007 加 17 例、F-008 加 3 例），PlayMode 565 例（T-047 只改输入路由）。
  - EditMode 8,283 / 8,283（`nunit-20261211-025334.xml`）。
  - PlayMode 1920×1080 第 1 轮：565 / 565（`nunit-20261211-040334.xml`），DRAG02 通过。
  - PlayMode 1280×720 第 1 轮：565 / 565（`nunit-20261211-051005.xml`）。
  - 分辨率巡检：六套风格各 11 档，第一次就全部 PASS（`freeze-e5e91620-v115-<风格>-r1`）。
  - 宿主：规则 4,598、会话 661、表现 2,892、Python 783（`evidence/v115/hosts/freeze-e5e91620/`）。
  - PDB 核对：5 个程序集、373 个源文件、0 不符。门禁通过，绑定 10,941 个文件。
  - 构建：Windows x64 `61739fa2…`，macOS Universal `0da91f17…`，都成功。
  - 打包：Windows ZIP 465,877,474 字节，313 个文件，SHA-256 `4bb7ec3b…eac9`；macOS ZIP 506,302,974 字节，315 个文件，SHA-256 `0a03ba8b…c0b4`。
  - 成品回放：解压 Windows 包，313 个文件逐一核对。一档六套风格都是 RunWon，360 / 360 步，通关记录 0 → 1；三档默认风格 RunWon，306 / 306 步，记录 2 → 3。共 217 张图，玩家日志错误 0（`evidence/v115/replays/final/index.json`，SHA-256 `bd00416d…aa32`）。
- **独立复核第 5 轮**（新的 Codex 只读会话 `01a2643e-9076-74a1-ad91-d90c0f510edd`，报告存为 `evidence/v115/review/round5-e5e91620.md`，SHA-256 `64cac616…027b`）：规格符合性“有缺陷”，制作质量“有缺陷”。33 项中 31 项通过，D03 与 Z02 有缺陷；F01–F08、F10 关闭，F09 的原复现通过。
  - F11–F13（D03）：修正为 F-009。F14（Z02）：补登 T-048。
  - 新测试先在旧代码上跑过：在冻结源码 `e5e91620` 的 `FormalRecordStore.cs` 上，F11–F13 的 7 个新用例全部失败，其余 2,892 个通过。
  - 修正后、冻结前，协调者另派一个没看过实现思路的子代理做只读对抗检查（.NET 与 Unity 的 Mono 两种运行时），它报两个缺陷、几项风险，处理见 F-009。为此加的 4 个方法（9 例）不能在旧代码上编译（用到新的属性），改用逐项退回：把嵌套限回 32 层、去掉超限不写、让 `Recheck` 不做事，各自对应的用例失败（6、1、1 例），恢复后通过；把每次记录改回解析长数，在 .NET 宿主上仍通过（.NET 解析长数很快），这一例只在 Mono 上区分。
  - 对抗检查还指出一个取证陷阱：把旧文件换回时用的复制保留了原修改时间，`dotnet run` 的增量构建因此没有重编，宿主跑的仍是刚才的旧代码。协调者的三次宿主结果都核过：新代码一次在换文件之前，旧代码一次重写了文件（新时间），之后都用 `--no-incremental` 重建；冻结前三个宿主项目也先完整重建。
  - 登记核对：F14 之后，协调者先用脚本把本版改过的旧测试逐段对到所在方法、再查登记，找到 `V18` 两处；又另派一个只读子代理逐段对照两份登记（61 个文件），找到 `V06` 与 `V10` 三处，一并补进 T-048；它指出写得不够具体的几处（两对、一对的新倍率，五颗蓝 4，C34，C103 的 none 样例，C160、C161 不要求不触发样例，C11 数字键改写已不会生效）在 T-004、T-015 与 R-074 补注；`tests/test_artgen.py` 的一个新测试补列在“新增的测试”。核对表在 `artifacts/cache/v115/r5fix/audit/coverage.md`。
  - 修正后（未冻结）：表现宿主 2,908/2,908；EditMode 全量 8,299/8,299（`nunit-20261211-094417.xml`）；读价格、难度记录或新局面板的 121 个 PlayMode 用例 1080p 121/121（`nunit-20261211-100403.xml`）。
  - `e5e91620` 的冻结因此作废，修完后重新冻结并复核第 6 轮。它的两个 ZIP、包收据与回放移到各自的 `superseded-e5e91620/` 目录，第 5 轮报告里指向 `replays/final` 的链接要到 `replays/superseded-e5e91620/final` 找。
- 冻结提交 `6baca956`（第 6 轮复核用），日志在 `artifacts/cache/v115/freeze8/`：
  - 身份与测试发现：EditMode 8,299 例（F-009 加 16 例），PlayMode 565 例（T-048 只改期望值的写法，不增减用例）。
  - EditMode 8,299 / 8,299（`nunit-20261211-101251.xml`）。
  - PlayMode 1920×1080 第 1 轮：565 / 565（`nunit-20261211-112306.xml`）。
  - PlayMode 1280×720 第 1 轮：565 / 565（`nunit-20261211-122922.xml`）。
  - 分辨率巡检：六套风格各 11 档，第一次就全部 PASS（`freeze-6baca956-v115-<风格>-r1`）。
  - 宿主：跑之前三个 .NET 宿主项目用 `dotnet build --no-incremental` 完整重建（日志 `rebuild_*.log`）。规则 4,598、会话 661、表现 2,908、Python 783（`evidence/v115/hosts/freeze-6baca956/`）。
  - PDB 核对：5 个程序集、373 个源文件、0 不符。门禁通过，绑定 11,079 个文件。
  - 构建：Windows x64 `5bc1fa44…`，macOS Universal `ec638acf…`，都成功。
  - 打包：Windows ZIP 465,878,638 字节，313 个文件，SHA-256 `7c0651d5…26b8`；macOS ZIP 506,304,267 字节，315 个文件，SHA-256 `c2257137…6689`。
  - 成品回放：解压 Windows 包，313 个文件逐一核对。一档六套风格都是 RunWon，360 / 360 步，通关记录 0 → 1；三档默认风格 RunWon，306 / 306 步，记录 2 → 3。共 217 张图，玩家日志错误 0（`evidence/v115/replays/final/index.json`，SHA-256 `d962818e…da7d`）。
- **独立复核第 6 轮**（新的 Codex 只读会话 `01a265d0-b820-7a43-8310-21f5c11a8893`，报告存为 `evidence/v115/review/round6-6baca956.md`，SHA-256 `5df52d7d…c287`）：规格符合性“有缺陷”，制作质量“有缺陷”。33 项中 31 项通过，D03 与 Z02 有缺陷；F01–F14 关闭。
  - F15（D03）：修正为 F-010。F16（Z02）：T-002 补列七个钉值。F17：修正为 F-011。F18：修正为 F-012。
  - 新测试先在旧代码上跑过：在冻结源码 `6baca956` 的 `FormalRecordStore.cs` 上，F15 的前四个方法（第一版写法）全部失败（两个对象同时写的那一例旧代码报了临时文件冲突），其余 2,908 个通过；后加的锁文件两例用到新属性 `LastLockIssue`，不能在旧代码上编译，它们守护的是新机制本身。把 `UI/` 下改过的十个文件换回 `6baca956` 后，1280×720 下 F17、F18 的四个 PlayMode 用例全部失败（细线与小格的边不足一像素；结算单的按钮留在商店或结果页；结果页第一帧有小勾，`nunit-20261211-195005.xml`）；把 `Play11` 与 `Art07QualifiedStamp` 换回后，主菜单那一例失败（继续后小勾不见，`nunit-20261211-194813.xml`）。
  - 修正后、冻结前，协调者另派一个没看过实现思路的子代理做了两轮对抗检查（.NET 与 Unity 的 Mono，多进程、多线程、杀进程、陈旧与只读锁文件，以及 UI 改动的代码阅读），第一轮报一个缺陷、几项风险，第二轮在 Windows 上没有发现静默降低或写入失败，处理与剩余风险见 F-010 至 F-012。
  - 修正后（未冻结）：表现宿主 2,914/2,914；EditMode 全量 8,305/8,305（`nunit-20261211-193059.xml`）；PlayMode 1280×720 全量 569/569（`nunit-20261211-192100.xml`，主菜单那一例与最后几处小改之前）；之后读印章、结算单与结果页的 46 个 PlayMode 用例两档都通过（`nunit-20261211-193606.xml`、`nunit-20261211-194046.xml`，各有新用例的测试写法问题，修正后新增的五例两档都通过：`nunit-20261211-194525.xml`、`nunit-20261211-194654.xml`）。
  - `6baca956` 的冻结因此作废，修完后重新冻结并复核第 7 轮。它的两个 ZIP、包收据与回放移到各自的 `superseded-6baca956/` 目录，第 6 轮报告里指向 `replays/final` 的链接要到 `replays/superseded-6baca956/final` 找。
- 冻结提交 `ad76e25c`（第 7 轮复核用），日志在 `artifacts/cache/v115/freeze9/`：
  - 身份与测试发现：EditMode 8,305 例（F-010 加 6 例），PlayMode 570 例（新文件 `V115ReviewRound6PlayModeTests.cs` 5 例）。
  - EditMode 8,305 / 8,305（`nunit-20261211-195944.xml`）。
  - PlayMode 1920×1080 第 1 轮：570 / 570（`nunit-20261211-211039.xml`）。
  - PlayMode 1280×720 第 1 轮：570 / 570（`nunit-20261211-221738.xml`）。
  - 分辨率巡检：六套风格各 11 档，第一次就全部 PASS（`freeze-ad76e25c-v115-<风格>-r1`）。
  - 宿主：跑之前三个 .NET 宿主项目用 `dotnet build --no-incremental` 完整重建。规则 4,598、会话 661、表现 2,914、Python 783（`evidence/v115/hosts/freeze-ad76e25c/`）。
  - PDB 核对：5 个程序集、374 个源文件、0 不符。门禁通过，绑定 11,247 个文件。
  - 构建：Windows x64 `03aed95c…`，macOS Universal `f9a8a7fe…`，都成功。
  - 打包：Windows ZIP 465,880,726 字节，313 个文件，SHA-256 `ee7beb04…296b`；macOS ZIP 506,306,471 字节，315 个文件，SHA-256 `2f1fe53e…636c`。
  - 成品回放：解压 Windows 包，313 个文件逐一核对。一档六套风格都是 RunWon，360 / 360 步，通关记录 0 → 1；三档默认风格 RunWon，306 / 306 步，记录 2 → 3。共 217 张图，玩家日志错误 0（`evidence/v115/replays/final/index.json`，SHA-256 `ea496429…8b3a`）。七局的 `29-RunWon-boss.png`、`30-final-RunWon.png` 都没有上一关的达标小勾与结算单按钮，`tour.json` 里也没有“查看整局结果”。
- **独立复核第 7 轮**（新的 Codex 只读会话 `01a267ef-3d82-7670-b202-dcd8192f073a`，报告存为 `evidence/v115/review/round7-ad76e25c.md`，与发布用的 `final.md` 同一份，SHA-256 `f8f08f0c…71a1`）：规格符合性“有缺陷”，制作质量“有缺陷”。33 项中 31 项通过，D03 与 Z02 有缺陷；前六轮的发现中 F10、F15 的复查有缺陷（归入 F20、F19），F17 未完成（手册两页的分隔线没有冻结像素原件），其余关闭。
  - 发现：F19（D03，记录锁：锁文件打不开时不加锁照常写；macOS 的 Mono 下两个进程之间没有互斥）、F20（一笔购买连同自己的回执一起改仍能读入）、F21（Z02，T-015 用单张样例代替“两张都不触发”时覆盖缩小，没有写明）。
  - 协调者写了修正（锁改为锁住锁文件的第一个字节、锁不能用时不写；普通对局的回执金币前后相接；两张同名卡的不触发检查；F17 用例加手册两页的逐像素检查），新测试在旧代码上按预期失败，修正后 EditMode 8,308 / 8,308、相关 PlayMode 两档通过、三个宿主全过；另派子代理做了对抗检查（数千轮多进程写入没有丢失；它指出 F20 的修正挡不住从改动处起一致改写之后所有回执与钱包，以及两个 PlayMode 夹具要跟着改）。
  - **用户决定（2026-12-12，[R7_DECISION](R7_DECISION.md)）**：以冻结 `ad76e25c` 发布 `p1.1.5-rc.1`，第 7 轮的发现作为已知问题，不改代码、不再复核。修正没有进入本版，保留在本地分支 `codex/v1.1.5-r7-fixes`（`e5d3210a`）；对应的登记（T-049、T-050、F-013、F-014）草稿在 `artifacts/cache/v115/r7fix/register-draft.md`，采用修正时再登记。本表的 T-001 至 T-048、F-001 至 F-012 与发布的代码一致。
  - `ad76e25c` 的两个 ZIP、包收据与回放曾在第 7 轮后移到 `superseded-ad76e25c/`，决定发布后移回原位（散列不变：Windows `ee7beb04…`、macOS `2f1fe53e…`、回放索引 `ea496429…`）。
