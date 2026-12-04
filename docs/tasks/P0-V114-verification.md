# V1.1.4 冻结版本独立复核入口

供未参与开发的只读复核会话使用。下列编号对应批准方案 §14 的全部 49 项。首次整理时，冻结构建门禁、Windows 成品六主题回放索引、独立报告尚未产出。开发记录用于定位实现、原始失败与修复；冻结提交确定后，以该提交的实际结果逐项填入独立报告。体验项由用户判定。[验收原文](../specs/v114/UPDATE_PLAN.md) · [冻结与交付契约](../specs/v114/DELIVERY.md)

## 先确认手里的版本

商店纸面曾在打开时吞掉容量行和价格栏旁的“道具”。产品 `876534eb` 的专项把真实轻摆货架、减少动态、两个选择器、开关与还原逐项绑定，覆盖六主题十一档。复核冻结原图时请对照普通商店、指定升级和自选改造三页。在默认 1080p 应能读完整的容量行，瑞士 900p 的纸边分类词在原先出错的轻摆角度也应完整。两纸中被挡住半个字的词应整体收起，关窗后恢复。1080p 与 720p 全套中的专项、完整矩阵及解压成品均有各自的实际来源。[触发姿态与逐字实图](../../artifacts/cache/v114/production/freeze-4261bb11-issues/picker-four-edges/readback/tilted-edges-verification.md) · [首次独立报告](../../evidence/v114/review/09e88c70.md)

1. 协调者交付确切冻结提交、构建门禁 `evidence/v114/unity/build-gate.json` 与 Windows/macOS 两个平台的原生构建证据。比对门禁的 `sourceCommit`、构建身份、配置 SHA-256、Unity 版本、EditMode/PlayMode 测试发现清单、三份 NUnit XML 与同名绑定文件。每份绑定的 `started` 和 `finished` 均保留输入文件、程序集 MVID 与 DLL SHA-256。截图、回放和包须能追到各自的测试窗口或构建 GUID。[门禁实现](../../tools/v114_delivery.py) · [包验证](../../tools/package_v114.py)
2. 双档截图使用 1920×1080 与 1280×720。六种风格为默认、瑞士现代主义、唐三彩陶坊、爆彩连环漫画、黑金装饰艺术、彩绘玻璃。打开六主题审阅页，核对页首的当前候选 SHA；每组都能打开原始 PNG、场景清单和 NUnit。默认改前取签字时的原版，两档当前栏均须是冻结提交的新实拍。其余五套的改前参考提交为 `a2eaa6cb`。每套每档 87 幅，六套共 1,044 组配对。收齐后可在独立缓存重建：`python tools/v114_theme_review.py --before a2eaa6cb --after <冻结SHA> --out <本地复核目录>/index.html --strict`。[六主题审阅页](../../artifacts/cache/v114/theme-rollout/review/index.html) · [采集合同](../../tools/v114_theme_albums.py) · [审阅页生成器](../../tools/v114_theme_review.py)
3. 分辨率证据在冻结门禁的 `matrix` 引用。每套 11 档、每档 15 页，保留 GameView、实测 JSON、原 PNG、逐窗 NUnit 与采集日志。单项用例仅在默认主题运行时，另列六主题参数化用例或逐主题实图。没有相应数据的风格、窗口和状态请直接写出。最终分别给出规格符合性及制作质量结论，并列明缺陷、复核者与实施者。[巡检合并与复算](../../tools/v114_resolution.py) · [冻结证据校验](../../tools/v114_release_evidence.py)

## 骰子与封面

| §14 ID | 冻结检查、范围与证据 |
| --- | --- |
| V114-D01、V114-D02、V114-D03 | 双窗查 `PLAY_V114_DICE01_`、`DICE02_`、`DICE03_`。六主题实例 `PLAY_V114_THEMEGEOM_` 分别覆盖落桌、旋转、新局、实际改造、单骰及复数锁定、接触阴影。对照骰池、提交栏、封面、新局、查看与改造实图。逐骰读最低顶点、桌面高度、投影遮挡与提交栏 ≥6 单位间距，另看接触阴影是否贴底。[基础几何](../../DicePrototype/Assets/Game/Tests/PlayMode/V114DicePlayModeTests.cs) · [实际窗口与多骰遮挡](../../DicePrototype/Assets/Game/Tests/PlayMode/V114DiceGeometryWindowTests.cs) · [六主题实例](../../DicePrototype/Assets/Game/Tests/PlayMode/V114ThemeRolloutPlayModeTests.cs) |
| V114-D04、V114-D05、V114-D06 | `PLAY_V114_DICE04_` 至 `DICE06_`，以及六主题 `PLAY_V114_THEMES_D04_/D05_/D06_`。核对黄金覆盖面内 ≥80% 及相邻半个倒角、两色骰点在五种面材上的对比各 ≥3∶1、世界与界面玻璃中心背景贡献各 ≥25%。并排审视普通与镀金、红与蓝。唐三彩黄金面和隐藏骰层有过真实反例，须看修正源的结果。[材质测试](../../DicePrototype/Assets/Game/Tests/PlayMode/V114DiceMaterialPlayModeTests.cs) · [推广与失败记录](P0-V114-themes.md) |
| V114-D07、V114-D08 | `DICE07_`、`PLAY_V114_A7_` 与六主题 `THEMES_D07_` 核十次换回的实际像素；`DICE08_` 与 `THEMEGEOM_D08_` 核减动态、高光静止、截图相位固定。对比同一姿态、同一面状态与截屏条件。[换主题缓存](../../DicePrototype/Assets/Game/Tests/PlayMode/V114ThemeFaceCachePlayModeTests.cs) · [材质及相位](../../DicePrototype/Assets/Game/Tests/PlayMode/V114DiceMaterialPlayModeTests.cs) |
| V114-D09 | 用户已在 CP1 决定采用默认样例。推广后用户还须看六套风格的八种实际状态。图鉴原图、D09 的显示／隐藏／恢复三帧、逐格像素与 NUnit 供识别度判断；六主题程序项为 `PLAY_V114_THEMES_D09_EightVisibleLegendStates`。[签署原文](../specs/v114/CP1_DECISION.md) · [六主题实图](../../artifacts/cache/v114/theme-rollout/review/index.html) |
| V114-D10 | §6 要求量一次对局十骰场景。现有夹具显式使用默认主题；在同机、同 1080p 窗口核 `PLAY_V114_PERF10_TenDiceSample`。读两次采样的机器、显卡、API、焦点、渲染条件与 `frames.csv`，比较稳态 360 帧的前后差，允许退化 ≤0.5 ms。P95 一并报告。已有 CP1 前后 CPU/GPU 环境及实测可追溯，冻结差异另查。[性能夹具](../../DicePrototype/Assets/Game/Tests/PlayMode/V114DiceBenchmarkPlayModeTests.cs) · [原帧对比](../../tools/art_v114/compare_dice_frames.py) · [历史基线复核](../../artifacts/cache/v114/dice/visual-review/d10-final-20261202-034520-301/REVIEW.md) |
| V114-M01、V114-M02 | `PLAY_V114_MENU01_`、六主题 `THEMEGEOM_M01_` 核三骰在盘底四边形内、卡和骰互不相交。M02 查 `PLAY_V23_MenuTrayAcrossThemes` 中的 `MenuText17` 及 `PLAY_V114_M02_NativeMenuInkAcrossSaveStates`。双窗无存档／有存档逐字核字标、两张正面牌和菜单按钮的遮挡与 ≥4.5∶1 对比；标称色比和物理字形着墨分别看。[封面安放](../../DicePrototype/Assets/Game/Tests/PlayMode/V114MenuDicePlayModeTests.cs) · [六主题旧用例](../../DicePrototype/Assets/Game/Tests/PlayMode/V17MenuTrayPlayModeTests.cs) · [物理墨色用例](../../DicePrototype/Assets/Game/Tests/PlayMode/V114MenuInkPlayModeTests.cs) |
| V114-M03 | 默认托盘构图已在 CP1 签署。复核推广实图时看每套主题的盘底、两张正面牌、牌背与三骰的相对顺序；如出现与签署样例的新增偏差，分别列主题和窗口。[CP1 记录](../specs/v114/CP1_DECISION.md) · [托盘推广记录](P0-V114-themes.md) |

## 卡牌、商店与操作

| §14 ID | 冻结检查、范围与证据 |
| --- | --- |
| V114-C01 | `PLAY_V114_CARD01_`、`PLAY_V13_CT01_CT02_` 与六主题 W4 图库。查桌面、货架、紧凑、图块，三种稀有度、两种附魔状态及单／双值角标；逐项看卡框、角标底板、图、名、短句的边界和交叠。图库按 12 张样例展现，150 张的数值检查见 C02。[原卡模板](../../DicePrototype/Assets/Game/Tests/PlayMode/V13CardTemplatePlayModeTests.cs) · [四变体用例](../../DicePrototype/Assets/Game/Tests/PlayMode/V114CardPlayModeTests.cs) |
| V114-C02、V114-C03 | `PLAY_V114_CARD02_All150FacesUseConfiguredValuesAndText` 比较正式配置 `faceText/faceValue`、≤16 个 Unicode 码点与三种打印卡面。C03 用 `All16CountersAgreeOnTableShopHoverAndResult` 查 16 张持有实例在对局、商店构筑图块、浮窗、终局的当前值。另查 C56 红骰对照／蓝骰实际提交后的 +1 与 +1.4，以及 C141 衰减。六主题外观从对应画面读，测试所用主题从该轮输入判断。[全量配置检查](../../tests/test_v114_full_copy.py) · [成长用例](../../DicePrototype/Assets/Game/Tests/PlayMode/V114GrowthJourneyPlayModeTests.cs) · [开发 720p 原始 NUnit](../../evidence/v114/unity/nunit-20261202-111302.xml) |
| V114-C04、V114-C05 | `PLAY_V114_CARD04_` 在实际对局／货架／持有图块／战利品卡比较同 ID 内容与实例当前值，查细则 ≤3 条和空行。`PLAY_V114_CARD05_` 对照详情左卡与货架并核一次价格。六主题双档 W4 内按同一卡 ID、附魔有无打开浮窗与详情。C45 变色、百变模仿长名、个别道具“只在详情”可追到对应小项。[四入口与报价](../../DicePrototype/Assets/Game/Tests/PlayMode/V114CardContextPlayModeTests.cs) · [道具例外](../../DicePrototype/Assets/Game/Tests/PlayMode/V24ContentTextPlayModeTests.cs) |
| V114-C06、V114-C10 | 默认卡牌的可读性和拖放反馈已由用户在 CP1 签署。六主题复核保留同位 12 张卡、抓起／移动让位／落下三帧；交给用户判断的体验保留原决定及其阶段。[CP1 页面](../../artifacts/cache/v114/review/index.html) · [推广页](../../artifacts/cache/v114/theme-rollout/review/index.html) |
| V114-C07、V114-C08、V114-C09 | `PLAY_V114_DRAG01/02/03/04_` 核对折线 30 帧抓点偏差 ≤2 设计单位且卡面完整，2／7／10 张多落点、排外／Esc／右键取消及实际命令顺序，容量与百变目标的真实会话报价和无变化时隐藏提示。DRAG04 在六主题的相反边角检查纸面留在屏内、两行逐字有墨且每行 ≥13 物理像素。六主题两档拖动三帧提供实际操作画面。[拖动与报价用例](../../DicePrototype/Assets/Game/Tests/PlayMode/V114ActionsAndDragPlayModeTests.cs) · [旧版反例与专项复算](../../artifacts/cache/v114/production/rework-4b9253d0-issues/drag-geometry/README.md) |
| V114-P01、V114-P02、V114-P03 | `PLAY_V114_PICK01/02/03_`。指定升级先选后买并核金币、次数；自选十项一屏有不可买原因与真实前后骰；两个弹窗各最多一个强调按钮，名称、范围、价格与说明都在框内。六主题两窗看 `study`、`custom-upgrades`，尤其查最低窗口处的完整墨迹。[选择、报价和文字断言](../../DicePrototype/Assets/Game/Tests/PlayMode/V114ShopPlayModeTests.cs) |
| V114-P04、V114-P05 | P04 用 `PLAY_V114_PICK04_`、`PLAY_V111_TwoFaceUpgradeCostsOnePriceAndAnIllegalFaceBlocksThePair`、`PLAY_V15_SE10_FaceAndWholeDieClaimsCancelAndPersistForBothSources`，另核 R05 的满池真实替换。依货架、自选、战利品、换骰四入口核三步、单／双面和取消。P05 的默认弹窗设计由用户在 CP1 签署；六主题双窗另审实际选面三步。[双面交易](../../DicePrototype/Assets/Game/Tests/PlayMode/V111InteractionsPlayModeTests.cs) · [战利品两来源](../../DicePrototype/Assets/Game/Tests/PlayMode/V15LootCoveragePlayModeTests.cs) · [弹窗断言迁移](../specs/v114/TEST_CHANGES_PICK.md) |
| V114-A01、V114-A02、V114-A03、V114-A04 | `PLAY_V11_AX02_OnePrimaryActionButtonInEveryState`、`PLAY_V114_ACT02_`、`PLAY_V114_ACT03_ACT04_` 与原 SC-06 命中清单。六态比较三个按钮中心、强调色最多一处、掷骰处十连击、会话条件与快捷键。720p 三处按钮与“取消选择”都 ≥40 物理像素、标签单行；六主题同位实图核状态与层次。[AX-02](../../DicePrototype/Assets/Game/Tests/PlayMode/V11PlayScreenAxPlayModeTests.cs) · [操作测试](../../DicePrototype/Assets/Game/Tests/PlayMode/V114ActionsAndDragPlayModeTests.cs) · [SC-06](../../DicePrototype/Assets/Game/Tests/PlayMode/V16AccessibilityMetricsPlayModeTests.cs) |

### 首次独立复核后的专项验收

| 范围 | 复核方法 |
| --- | --- |
| A04、§10.2 黑金操作键 | 在提交与免费撤回两种状态逐帧对比“回”的原图、隐藏图和还原图。围合笔画应有两个可分辨的内部空区。同步检查实际标题字库仅对 U+56DE 启用已有的实体粗体回退。 |
| P03、S04 商店遮挡 | 用种子 5000 的首店和含“2233”的货架分别打开指定升级、自选改造。固定同一姿态比较有纸、移开纸面、正常显示三种画面，查前两槽的卡名和短句、完整标题及关窗恢复。另在 Windows 解压成品检查真实首店的两个弹窗。 |
| 附录 A §3、S04 | C05、C07、C36、C37、C40、C73、C84、C85、C97、C110、C111、C116、C138、C146 逐张经货架指针悬停打开。在六主题 720p 和 1080p 上逐字对照签署首句，每一行实墨高度至少 13 个物理像素，文字与纸面四边都在可见区内。复核者查看 168 个可定位的实际画面。 |

旧候选的失败结论和原始示例见[独立只读复核原文](../../evidence/v114/review/09e88c70.md)。

## 文案与分辨率

| §14 ID | 冻结检查、范围与证据 |
| --- | --- |
| V114-T01 | 在冻结检出处运行 `python tools/v11_glossary_check.py --json`。核 `violationCount`、`staleAllowlist`、匹配片段、规则、精确例外的位置及理由与各输入 SHA。扫描源为 P0Config 的登记字段、CardText114 的效果／细则／详情追加，以及玩家可见 C# 范围。六套共用的词表、内部用语及开发标签来自规则 JSON；具体主题画面仍要在实图查文意和断行。[扫描器与范围](../../tools/v11_glossary_check.py) · [规则](../../tools/v11_text/glossary_rules.json) · [精确例外](../../tools/v11_text/glossary_allowlist.json) |
| V114-T02 | 运行 `python tools/v114_text_audit.py --base cd0dd745 --head <冻结SHA> --output <本地复核目录>/t02 --strict`。读生成的 `assessment.json`、`review.md` 和退出码，要求未决 0。它从两个提交的 Git blob 读取字符串和序列化输入，先复算 CP1 比对，再按推广来源逐方法、按频次和原／新文及理由核对；配置及 150 张浮窗数据与签署稿重建值比较。另抽查 C05、C85、C120、C121、C123 的条件、动态值及旧描述入口。[细则与界面表](../specs/v114/TEXT_CHANGES.md) · [复核器](../../tools/v114_text_audit.py) · [CP1 对照](../../tools/v114_text_review.json) · [推广源逐项理由](../../tools/v114_text_release_review.json) |
| V114-T03 | 用户已签三份表。卡面表在附录 A，细则表与界面文案表同在 TEXT_CHANGES；C123 的正式改字及 C85 条件以签署补正和对应实际规则为依据。[150 张卡面附录](../specs/v114/CARD_FACE_TEXT.md) · [细则与界面表](../specs/v114/TEXT_CHANGES.md) · [用户决定](../specs/v114/CP1_DECISION.md) |
| V114-S01、V114-S02 | S01 在设置和原 150% 偏好启动场景查“文字缩放”控件消失、`art07.textScale` 已清除；检索冻结工程中 `UiKit.FontScale`、`Large11`，核生产去处。S02 从旧用例逐行对照标准字号保留的场景、输入、存档及布局断言，抽查登记的移除理由。各档新字高由 S04 实测。[启动与偏好测试](../../DicePrototype/Assets/Game/Tests/PlayMode/Art07LoadingUiPlayModeTests.cs) · [迁移总表](../specs/v114/TEST_CHANGES.md) · [W10 逐项表](../specs/v114/TEST_CHANGES_SCALE.md) |
| V114-S03、V114-S04、V114-S05 | `PLAY_V114_RES01_RES02_RES03_RES04_RES05_RES06_WindowInspection` 一次采一档。按每套 11 档、15 页核设计面完整居中、遮罩铺满、无黑边／拉伸，所有可见文字的实际字高 ≥13 px，骰子相对尺寸跨档 ≤1%，骰子、边角按钮、卡牌点击命中。字形检查须查看被覆盖、被裁切的标签和对应原图。[实机巡检](../../DicePrototype/Assets/Game/Tests/PlayMode/V114ResolutionPlayModeTests.cs) · [物理字形归属回归](../../DicePrototype/Assets/Game/Tests/PlayMode/V114GlyphAttributionPlayModeTests.cs) |
| V114-S06、V114-S07 | S06 六套每档从同帧贴图、缩放、mip 与素材身份核对，缩小 >2 倍无 mip 的条目应清零，放大 >1.25 倍逐项追到处置依据。S07 的 ≤2 px 轮廓过渡带适用默认风格的 720p、768p、900p、1440p，分别取面板、按钮、卡框的剖面；同时看前景／关闭／恢复控制图。冻结按 `freeze` 策略复算，额外风格和尺寸保留观测。[冻结矩阵工具](../../tools/v114_resolution.py) · [原料与放大核验](../../tools/art_v114/background_sampling.py) · [前景控制图](../../DicePrototype/Assets/Game/Tests/PlayMode/V114ForegroundEdgePlayModeTests.cs) |
| V114-S08 | CP1 已签默认方案并允许局部调字号；历史巡检仍有 954 条字高、30 条墨线观测，`cp1Followup` 要绑定原报告及冻结六套新报告。CP2 由用户在 720p、1080p、1440p 试玩检查清晰度。4K 与超宽注明编辑器离屏条件。[历史观测与定义](../specs/v114/RESOLUTION_NOTES.md) · [签字和回访字段](../specs/v114/DELIVERY.md) |

## 回归、黄金与上一版遗留

| §14 ID | 冻结检查、范围与证据 |
| --- | --- |
| V114-R01 | 比对冻结发现名单、EditMode 全量、1080p 和 720p 全量与各自原始绑定。零失败、零跳过，三宿主逐例结果和完整 Python 输出均须来自同一冻结版。读 `hosts.json` 所指报告和 PDB 来源核验。CP1 的宿主或开发专项保留历史身份。[宿主运行与校验](../../tools/v114_release_evidence.py) · [完整门禁命令](../specs/v114/DELIVERY.md) |
| V114-R02 | 在冻结检出处运行 `python tools/v114_config.py --diff-rules`，要求退出 0、标准输出为空。基线由 `v113_config.build()` 重建并核对上版 P0Config SHA-256 `3f7b0721ada18dba6c63cb9293f090f27f5d94dba073cbfacfc37fe17bd70bf7`。仅允许指定分类的展示字段及版本变化，存档结构保持 10。黄金是一个文件中的 2,311 个 cases，另有 8 项 shelf、13 项 unlock。上版文件 SHA-256 为 `a80a51bb2086cf6c2c41cb98187285d7e1a12be66eca597b785bc9b706bc2a7f`。编写本表时 V113 与 V114 文件均 11,038,282 字节，只有配置版本头一字节不同；冻结时重核全部字段。EditMode 的 `GoldenV113_EveryExpectedFieldMatchesTheIndependentReference` 实读 GoldenScoresV114.json。[逐字段差分](../../tools/v114_config.py) · [黄金文件校验](../../tools/v114_release_evidence.py) · [独立黄金比较器](../../DicePrototype/Assets/Game/Tests/EditMode/Rules/V113GoldenTests.cs) |
| V114-R03 | 对 `git diff cd0dd745 <冻结SHA> -- DicePrototype/Assets/Game/Core` 逐行说明。编写本表时 Core/Session 零差异。运行时为 GameConfig 的两个 DTO 字段、ConfigJsonContract 的反射契约注释、ConfigValidation 的配置版本／同一存档结构、非空及 ≤16 个码点校验；原 shortText 的 ≤28 码点计数提为同一函数。另有离线 `Validation~/RulesNUnitProgram.cs` 接收证据路径并创建输出目录，需与运行时内容分列。任何额外差异须在最终报告解释。[DTO](../../DicePrototype/Assets/Game/Core/Rules/GameConfig.cs) · [校验](../../DicePrototype/Assets/Game/Core/Rules/ConfigValidation.cs) · [离线规则宿主](../../DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitProgram.cs) |
| V114-R04 | Windows ZIP 在新目录逐件解压验证，六套各跑完整轨迹。核 index 的 ZIP SHA、源提交、构建 GUID、轨迹 SHA、每套 Player 日志错误 0、截图顺序与实际终局。正式生成入口为 `BalanceSim trace --full --seed 5000`。Windows 开发包实跑种子 5000，共 238 步，终局为第 12 关 RunFailed。第二轮有 31 张画面，包括从商店打开并关闭指定升级、自选改造。发行证据来自打包后生成的 `evidence/v114/replays/final/index.json`。[成品回放器](../../tools/replay_v114.py) · [轨迹生成入口](../../tools/balance_sim/Program.cs) |
| V114-R05 | 按下表核完 §12.4 五项，分别写明检查来源与冻结实际结果。 |
| V114-R06 | CP2 为预发行之后的用户试玩。由用户记录实际候选、平台、窗口与体验意见；当尚无反馈时记待试玩。macOS Universal 构建另有原生构建证据，macOS 真机启动记未验证；移动端不在本次范围。[交付与 CP2 顺序](../specs/v114/DELIVERY.md) |

### R05 的五个入口

| §12.4 项 | 独立复核要查的证据 |
| --- | --- |
| 1 · N1 特制骰子说明 | `PLAY_V114_N1_L5RankTextAtStageReceiptAndRewardMatchesGeneratedDice` 串起选关、结算、领取及实际生成的候选骰，核同点的名次、并列、数量不足、满员替换与鎏金例外。文本基线／候选误用还有 Python 反例。[真实窗口用例](../../DicePrototype/Assets/Game/Tests/PlayMode/V114LootTextPlayModeTests.cs) · [生成器回归](../../tests/test_v114_n1.py) |
| 2 · N2 表现宿主 | `PresentationValidation.csproj` 直接引用实际存在的 `V113GoldenTests.cs`，冻结 `hosts.json` 的 presentation 项应有逐例真实输出。黄金目标 V114 与保留旧名的 C# 类型分别核对。[宿主项目](../../DicePrototype/Assets/Game/Runtime/Presentation/Validation~/PresentationValidation.csproj) |
| 3 · N6 临时测试场景 | W0 记录扫描 4,597 个序列化文件，325 个 GUID 无引用；325 对 .unity 与 .meta 留存在本地归档。查冻结检出处 Assets 根下无这批旧文件，构建输入和场景清单无旧 GUID；需要复算时从归档 .meta 取 GUID 检索序列化资产和场景。[删除前调查](P0-V114.md) · [原件归档](../../artifacts/cache/v114/init-test-scenes/) |
| 4 · 悬停计时 | V1.1.3 失败观测 0.29980 秒，低于原 0.2999 秒。冻结双窗查 `PLAY_W20X_00_StrayRealMouseLeavesTheGameplayItemHoverTestUnaffected` 调用的真实指针悬停；测试用 `Time.unscaledTimeAsDouble` 记录起止，展示下限仍为 .3−.0001 秒，上限仍含实际绘制帧。[原失败](../specs/v113/TEST_CHANGES.md) · [真实干扰输入](../../DicePrototype/Assets/Game/Tests/PlayMode/W20XPointerIsolationPlayModeTests.cs) · [双精度与原阈值](../../DicePrototype/Assets/Game/Tests/PlayMode/Art07InformationPlayModeTests.cs) |
| 5 · N3 满骰替换与缴械 | 从 `PLAY_V114_R05_FullPoolReplacementCommitsFromTheFacePickPanel` 看实际确认、更换前后实例与永久骰数，从 `PLAY_V114_R05_DisarmedCapacityCardChangesTheVisibleSlots` 看缴械后画布上的真实格数。两条都应在冻结双窗 NUnit 中有独立结果。[窗口实现](../../DicePrototype/Assets/Game/Tests/PlayMode/V114ActionsAndDragPlayModeTests.cs) |

## 独立记录

最终报告按 `evidence/v114/review/final.md` 留存。逐项引用当前源版本、测试或样图、主题与尺寸，记录未覆盖之处，并分别写规格符合性、制作质量的结论。CP1 用户原决定、独立冻结结论、CP2 用户试玩分别保留自己的日期、身份和证据。[正式审阅字段](../specs/v114/DELIVERY.md) · [当前开发记录](P0-V114.md)
