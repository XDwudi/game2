# W9R 任务书：V1.1.5 冻结版本独立只读复核（第 7 轮）

你是 V1.1.5 冻结版本的**独立复核者**。你没有参与本版开发，也不是第 1–6 轮的复核者。

- 本版实施方：
  - Claude 协调会话（规则、配置、界面、测试、冻结）；
  - Codex 的 W8A、W8B（美术）与 W9A、W9B、W9D（规则用例、交付脚本、边界与连携用例）会话；
  - W4、W5、W5B、W9C 子代理，第 4、5、6 轮后的对抗检查子代理，以及第 5 轮后的登记核对子代理。
- 第 1 轮复核者：Codex 会话 `01a254b3-c7f3-7231-a3b7-1f38ca97a9bb`，冻结 `d8f2debd`，结论 REWORK，报告 `evidence/v115/review/round1-d8f2debd.md`。
- 第 2 轮复核者：Codex 会话 `01a25683-f837-7f11-92b2-f52b2decae08`，冻结 `a145dca2`，规格符合性通过、制作质量有缺陷（F06），报告 `evidence/v115/review/round2-a145dca2.md`。
- 第 3 轮复核者：Codex 会话 `01a25ea5-dae5-7511-9e82-03630131ac71`，冻结 `7cbb7a85`，规格符合性与制作质量都有缺陷（F07、F08），报告 `evidence/v115/review/round3-7cbb7a85.md`。
- 第 4 轮复核者：Codex 会话 `01a26283-b6d9-7823-aad2-762c5bceb838`，冻结 `b8b8d2e2`，规格符合性与制作质量都有缺陷（F09、F10），报告 `evidence/v115/review/round4-b8b8d2e2.md`。
- 第 5 轮复核者：Codex 会话 `01a2643e-9076-74a1-ad91-d90c0f510edd`，冻结 `e5e91620`，规格符合性与制作质量都有缺陷（F11–F14），报告 `evidence/v115/review/round5-e5e91620.md`。
- 第 6 轮复核者：Codex 会话 `01a265d0-b820-7a43-8310-21f5c11a8893`，冻结 `6baca956`，规格符合性与制作质量都有缺陷（F15–F18），报告 `evidence/v115/review/round6-6baca956.md`。
- 第 4、5、6 轮之后，协调者各派了没看过实现思路的 Claude 子代理，对当轮修正做只读对抗检查，它们报的问题也已处理（见 TEST_CHANGES 的 F-007 至 F-012 与各轮记录）。这些子代理属于实施方，它们的检查不能代替你的复核。
- 你做完整的复核，不只看前几轮的发现；前几轮通过的条目同样要在新冻结上重新核对。
- 按 `AGENTS.md`，复核者只读。你分别给出**规格符合性**与**制作质量**两个结论，并核查实际运行的证据。
- 结论只有四种：通过、有缺陷、未完成、有理由的不适用。空返回、工具失败、零项检查都不能算通过。

## 1 冻结版本与输入

| 项 | 位置 |
| --- | --- |
| 冻结提交 | `codex/v1.1.5` 的 `ad76e25c7f65a6156e31ab942a97bfde000feb8d`。之后只有文档提交，`DicePrototype/`、`tools/`、`tests/` 不变；请用 `git diff --stat ad76e25c HEAD -- DicePrototype tools tests` 核对。此前作废的八个冻结点 `0969f915`、`e32d2a7f`、`d8f2debd`、`a145dca2`、`7cbb7a85`、`b8b8d2e2`、`e5e91620`、`6baca956` 及其原因见 TEST_CHANGES 的运行记录与 DELIVERY，可一并检查处理是否得当。成品画面右下角的 “Development Build” 字样来自构建配置（`m_Development: 1`），V1.1.4 发行包相同 |
| 第 1 轮之后的改动 | `git log --oneline d8f2debd..a145dca2` 与 `git diff --stat d8f2debd a145dca2`：补测试（`8792dbbc`，`GameApp.Loot15.cs` 只改注释）、F01 决定与方案勘误（`45044168`）、黄金文件重绑方案散列（`a145dca2`） |
| 第 2 轮之后的改动 | `git log --oneline a145dca2..7cbb7a85` 与 `git diff a145dca2 7cbb7a85 -- DicePrototype`：F06 的修正 F-004（`GameApp.Loot15.cs`、`GameApp.Shop14.cs`）、U01 用例加断言、`PLAY_V15_SE01_SE07` 按 T-046 改严 |
| 第 3 轮之后的改动 | `git log --oneline 7cbb7a85..b8b8d2e2` 与 `git diff 7cbb7a85 b8b8d2e2 -- DicePrototype`：F07 的修正 F-005（`Runtime/FormalRecordStore.cs`，`V115DifficultyRecordTests.cs` 新增两个测试方法，共 19 例）；F08 的修正 F-006（`SessionModels.cs`、`GameSession.cs`、`GameSession.Shop.cs`、`GameSession.Validation.cs`，新文件 `Tests/EditMode/Session/V115ShopPriceSessionTests.cs` 5 例，U01 用例加实付断言）。EditMode 因此 8,239 → 8,263，PlayMode 仍是 565 |
| 第 4 轮之后的改动 | `git log --oneline b8b8d2e2..e5e91620` 与 `git diff b8b8d2e2 e5e91620 -- DicePrototype`：F09 的修正 F-007（`Runtime/FormalRecordStore.cs`；`UI/GameApp.Records111.cs` 的解锁提示改读这一次记录打开的档）；F10 的修正 F-008（`Core/Session/GameSession.Validation.cs` 的 `ValidatePaidPrices`）；DRAG02 右键一步的输入路由 T-047（`Tests/PlayMode/V114ActionsAndDragPlayModeTests.cs`，断言不变）；新增用例在 `V115DifficultyRecordTests.cs`（6 个方法，共 17 例）与 `V115ShopPriceSessionTests.cs`（3 例）。EditMode 因此 8,263 → 8,283，PlayMode 仍是 565 |
| 第 5 轮之后的改动 | `git log --oneline e5e91620..6baca956` 与 `git diff e5e91620 6baca956 -- DicePrototype`：F11–F13 的修正 F-009（`Runtime/FormalRecordStore.cs`：读文件分不存在、完好、损坏、打不开四种，打不开的文件不被替换；写出的文件不超过读入上限，放不下就不写；每次正式记录核对主文件；分数按规范十进制文本读写比较，不再每次解析；嵌套深度不设 32 层上限；读入时打不开的文件之后再读，`UI/GameApp.Records111.cs` 加一行 `Recheck`）；新增用例在 `V115DifficultyRecordTests.cs`（7 个方法，共 16 例，其中 4 个方法是冻结前对抗检查之后加的）。F14 补登 T-048（只改文档；协调者另逐段核对了本版所有改过的旧测试，结果见第 5 轮记录）。EditMode 因此 8,283 → 8,299，PlayMode 仍是 565 |
| 第 6 轮之后的改动 | `git log --oneline 6baca956..ad76e25c` 与 `git diff 6baca956 ad76e25c -- DicePrototype`：F15 的修正 F-010（`Runtime/FormalRecordStore.cs`：写入从读到替换全程持有记录旁的锁文件 `<记录>.lock`，同一进程另有进程内的锁；读入、`Recheck` 与每次记录前看一眼文件也持锁读；锁文件建后不删；等锁上限 2 秒，超时按写入失败处理，之后不再等待直到再拿到锁；锁文件打不开时不用锁照常写并报 `LastLockIssue`，游戏记日志）；F17 的修正 F-011（`UI/UiKit.cs` 的 `Hairline115`：1 个设计单位与 1 个屏幕像素中较大的一个，用于小点数格的边框与七处细线）；F18 的修正 F-012（`UI/GameApp.Art07PostEffects.cs` 结果页把印章图层设为透明；`UI/Art07SettlementReveal.cs` 的 `Abandon` 与 `UI/GameApp.Art07Settlement.cs`：页面已离开时揭示停止、不再打开那一页的按钮；回放 `Runtime/Verification/Art073CaptureTour.Release11.cs` 每条命令前等揭示结束；对抗检查另报的旧问题：达标后经主菜单继续时小勾消失，`UI/GameApp.Play11.cs` 改为印章被隐藏时也画存档恢复用的小勾）；F16 只改登记（T-002）。新增用例在 `V115DifficultyRecordTests.cs`（5 个方法，共 6 例）与新文件 `Tests/PlayMode/V115ReviewRound6PlayModeTests.cs`（5 例）。EditMode 因此 8,299 → 8,305，PlayMode 565 → 570 |
| F01 的用户决定 | `docs/specs/v115/F01_DECISION.md`：旧的进行中存档照 V1.1 G6 静默删除，方案 §1.3、§5.4、D04 与 RULES_DELTA §8.3 已勘误 |
| 方案与验收条件 | `docs/specs/v115/UPDATE_PLAN.md`，§11 的 V115-* 各条，标“复核者”的由你判定 |
| 规则细则与读法 | `docs/specs/v115/RULES_DELTA.md`、`W4_OPEN_READINGS.md` |
| 用户的 CP1 决定 | `docs/specs/v115/CP1_DECISION.md`、`CP1_REVIEW.md`、`CP1_INDEX.json`（签署文件的散列） |
| 校准 | `docs/specs/v115/W6_CALIBRATION.md`、`evidence/v115/balance/` |
| 测试改动登记 | `docs/specs/v115/TEST_CHANGES.md`、`TEST_CHANGES_RULES.md`，含冻结的运行记录 |
| 美术 | `docs/specs/v115/W8B_REPORT.md`；`ArtSource/Art11/<风格>/illustrations/C159–C161/`；`tools/art_v11/install_manifests/v115-install.json`；开发记录 `docs/tasks/P0-V115.md` 中的协调者复核与裁切说明 |
| 冻结与交付的做法 | `docs/specs/v115/DELIVERY.md` |
| 门禁 | `evidence/v115/unity/build-gate.json`（绑定 NUnit、发现名单、PDB 核对、宿主与分辨率矩阵） |
| 宿主 | `evidence/v115/hosts/<本次目录>/hosts.json` |
| 分辨率矩阵 | `evidence/v115/review/matrices.json`，指向六份 `report.json` 与原图 |
| 构建与包 | `evidence/v115/unity/build-*.json`、`evidence/v115/packages/*.json`、`Releases/` 下的两个 ZIP |
| 成品回放 | `evidence/v115/replays/final/index.json` |

协调者会在交付时把以上实际路径与散列整理成一份 `artifacts/cache/v115/review/inputs.json`，你以它为准。

## 2 要做的

1. **逐条判定 §11 中由复核者负责的 V115-*。** R01–R06、D01–D07、U01–U03、T01、A01、S01、B01–B11、Z01–Z03，共 33 条。T02、A02、X01 归用户。
   - 每条写方法、看了哪些原件或运行结果、结论。
   - “复核者报告、用户判断”的 B07、B08、B10：核对报告与数据一致即可。用户已在 CP1 签署 B06 贴线（见 CP1_DECISION）。
2. **自己打开原图**，不要只看汇总：
   - 新局面板（矩阵 `01-new-run`）：六套风格，至少看 1280×720、1920×1080 与一个超宽或 4K 尺寸。核对五个选项不重叠、文字在框内、按整词断行、未解锁的置灰、同屏只有一个强调色按钮。
   - 三张新卡：六套风格的插画与紧凑图标，在商店、详情和紧凑槽里，取矩阵或回放的实图。
   - 牌型表里的散点行、颜色写成“牌型倍率”（U01）；计分明细（U02）。
   - 回放：一档六套风格、三档默认各一局；选难度的一步，以及通关后解锁下一档。
3. **复算**：
   - 用只读命令自己跑一遍：`python tools/v115_config.py --check`、`--diff-rules`（对照 RULES_DELTA 与方案 §4、§5），`python tools/v115_golden.py check`。
   - 抽查黄金样例的手算；配置里五档 24 关的目标与 1.5 倍高压。
   - 核对门禁里的 NUnit 数量与发现名单逐名一致（EditMode 8,305，两档 PlayMode 各 570）。
4. **测试改动**：抽查 `TEST_CHANGES.md` 的登记，例如 T-002、T-026、T-036、T-043、T-045、T-046、T-048。第 5 轮 F14 发现三条改写没有登记，第 6 轮 F16 发现 T-002 的钉值数写错；请用 `git diff ba9c7ba8 ad76e25c -- DicePrototype/Assets/Game/Tests tests` 自己找改过的旧测试，逐段对照登记（包括登记里写的数量与列举是否与改动一致），不只看抽样。确认没有删测试、降阈值或缩范围来让测试通过；与本版无关的断言没有减少（Z02）。
5. **规则层源码**：`Core/Rules`、`Core/Session` 里没有方案否决的分支，包括小顺或大顺、再计加分、线性回旋镖、把顺子长度改成 4 的开关（R06）。
6. **第 6 轮发现 F15–F18 的复查**，每条写复查方法与结论：
   - F15（D03）：看 F-010 的改动与登记（含对抗检查的两轮结果）。第 6 轮的复现材料在 `artifacts/cache/v115/review/r6-records-race-relock.py`、`r6-records-race-relock/` 与 `r6-records-race-followup/`，请对冻结源码和两个成品包里的 `FormalRecordStore` 重新复现（同一进程两个对象、两个进程），并自己造：两个进程反复同时写（短分数与很长的分数）、读入与写入交错、杀掉持锁的进程、留下陈旧或只读的锁文件、锁文件位置是文件夹、只读的存档文件夹。期望：已写入的值在重开后从不降低；写不进时有 `LastWriteIssue`、记为待写，不静默；不会卡住或抛给游戏；读入不产生文件。F-010 记了 macOS 上两个进程之间不互斥的剩余风险（macOS 播放器的 Mono 只在进程内执行独占打开），请判断它应记为缺口还是缺陷。
   - F16（Z02）：看 T-002 是否列全旧测试的七个钉值及其余断言的去向。
   - F17：打开冻结运行存下的 `review-captures/1280x720/f17-loot.png`、`f17-study.png`、`u01-loot-default.png` 与分辨率巡检 `1280x720/11-study.png`，以及 1366×768、1600×900 等其他档；小点数格四边与 F-011 列的细线（结算单标题线、新局规则线、手册分隔线、计分明细行线、关卡卡片战利品线、结果页印章内框、按钮高光线）都画出，1920×1080 的画面与上一冻结相同。
   - F18：打开回放的 `29-RunWon-boss.png`、`30-final-RunWon.png`（七局）与 `review-captures/<宽x高>/f18-run-won-default.png`、`f18-continue-during-receipt-default.png`；结果页没有上一页的按钮与达标小勾，`tour.json` 里也没有。从结果页重播上一手时印章照常出现（`PLAY_V115_F18_TheResultOfAWonRunShowsNoBadgeOfTheLastStage`）。
7. **第 5 轮发现 F11–F14 的复查**（第 6 轮已关闭原复现，在新冻结上再核一遍），每条写复查方法与结论：
   - F11–F13（D03）：看 F-009 的改动与登记（含对抗检查的结果）。第 5 轮的复现材料在 `artifacts/cache/v115/review/r5-records-repro.py` 与 `r5-records-run/`，请对冻结源码和两个成品包里的 `FormalRecordStore` 重新复现三种情形：主文件在读入与写入期间一直被占着（只读、共享写与删除）；恰好 1 MiB、末尾无换行的完好记录写回；读入后主文件被截断。再自己造：备份被占着而主文件损坏、读入后主文件被删或换成较低的完好记录、上限附近分数变长、两个实例同用一个路径、嵌套很深的合法文件、很长的分数。F-009 登记里列了维持原样的剩余风险（都需要外部程序同时干预），请判断是否可以接受。
   - F11–F13 期望：打不开的主文件不被替换，也不在主文件不完好、备份打不开时写入，待能读时取较高值写入；写出的文件下次读得回；读入后被损坏、删除或降低的主文件，在下一次正式记录（即使没升高）时写回当前记录，损坏或缺失的文件不成为备份；练习与调试不写；文件已存着当前记录时不写；任何深度的合法嵌套读得出；放不下 1 MiB 的记录不写；读入时打不开的文件，能读之后菜单与新局面板取到真实记录（不写文件）；每次记录不解析长分数。打不开期间这一局的新记录暂存在内存、能读时才写入，这与写入失败的既有做法相同；你认为不妥可以写成发现。
   - F14（Z02）：看 T-048。
8. **第 4 轮发现 F09、F10 的复查**（第 5、6 轮已关闭原复现，在新冻结上再核一遍），每条写复查方法与结论：
   - F09（D03）：看 F-007 的改动与登记（含对抗检查补的三处）。第 4 轮的复现材料在 `artifacts/cache/v115/review/w9r-round4-records-repro.py` 与 `w9r-round4-records-repro/`，请对冻结源码和成品包里的 `FormalRecordStore` 重新复现；再自己造损坏（任何位置坏一个字节、非 JSON 空白、不是 UTF-8 的字节、两个 BOM、字段重复、值的类型不对、超大文件）与合法写法（JSON 的四种空白、一个 BOM、成员顺序、嵌套、转义键与其他成员里的转义字符串、非 ASCII 文字）。
   - F09 期望：损坏时只开放一档；有完好备份时读备份；下一次正式记录（即使没升高）把坏文件换成完好的记录，备份逐字节不变；练习与调试不写；写入不会让任何一个值降低；合法写法读得出，写回只改对象自己的两个值。
   - 两个受管字段只接受规范写法：分数是只含数字的 JSON 字符串（不含转义），难度是 0–5 的一位整数。这是 F-005 起的既定设计（“最高分含转义”登记为损坏用例），这样写的文件按损坏处理、回退到备份或一档并在下一次正式记录时修复。如果你认为这与 D03 冲突，写成发现并说明理由。
   - F10：看 F-008 的改动与登记（含对抗检查补的几处）。第 4 轮的复现材料在 `artifacts/cache/v115/review/w9r-round4-shop-repro.*`，请对冻结源码和成品包里的会话程序集重新复现：已买商品的实付改成与购买回执不符的值、连同回执一起改、把购买效果挪到别的命令，都应被拒；正常买卖、读档、从买过东西的普通对局复制调试工作区都应可用。打开冻结运行存下的 `artifacts/cache/v115/review-captures/<宽x高>/f06-shelf-bought-<风格>.png`，核对已购行的数字等于付出的金币。
9. **第 3 轮发现 F07、F08 的复查**（第 4 轮已关闭原复现，在新冻结上再核一遍）：F07 第 3 轮的复现材料在 `artifacts/cache/v115/review/w9r-round3-f07-*`；F08 看买下的货架商品（牌型与颜色升级、会涨价的服务、买 O02 后的道具）按实付显示，未买的仍按当前报价。
10. **第 2 轮发现 F06 的复查**（第 3 轮已关闭等级与倍率文字，在新冻结上再核一遍）：领取或买下牌型、颜色升级之后，卡片与货架行不应再从新等级读出下一次升级。
   - 看 F-004 的改动与 T-046 的登记；
   - 打开 `review-captures/<宽x高>/f06-loot-claimed-<风格>.png`、`f06-shelf-bought-<风格>.png` 与 `u01-loot-claimed-scatter.png`；
   - 判断这种写法（写当前值，不写“从 → 到”）对玩家是否清楚、是否与游戏里其他“当前 …”的写法一致。
11. **第 1 轮发现的复查**（第 2–6 轮已关闭，在新冻结上再核一遍），每条写复查方法与结论：
   - F01（D04）：按勘误后的 D04 判定。核对 F01_DECISION 引用的 V1.1 原文（`docs/specs/v11/DEV_PLAN.md` 第 0 节第 5 条、G6、§4.5），勘误只改了文字，冻结的守护用例 `PLAY_V11_OLDSAVE_IncompatibleSaveIsRemovedWithoutReminderAndMenuShowsNoSave` 通过，正式记录保留。黄金文件的差异只能是两个方案散列与派生散列。
   - F02（A01）：`PLAY_V115_A01_NewCardArtInThePlayRowTheShopShelfAndTheDetailOfEveryStyle`。冻结运行时它把六套风格的实图存到 `artifacts/cache/v115/review-captures/<宽x高>/`，请打开这些原图。
   - F03（R03、R05）：`Tests/EditMode/Rules/V115BoundaryTests.cs`（16 张卡的边界）与 `Tests/EditMode/Session/V115ChainEventSessionTests.cs`（C60、C161、C135 的真实命令与去重、存档往返），看断言与宿主结果。
   - F04（U03）：`PLAY_V115_U03_RealGrowthOfEachNewCounterReadsTheSameInAllFourViews`，19 张新成长卡用真实命令成长后四处一致。
   - F05（U01）：`PLAY_V115_U01_ScatterOnTheShelfAndScatterAndColoursInTheHandLoot`，货架与战利品里的散点和颜色升级；实图同在 `review-captures/`。
   - 这些用例的登记见 TEST_CHANGES 的“新增的测试”与第 1 轮记录。

## 3 规矩

- **只读。**
  - 不改代码、配置、测试、证据、美术、文档、提交或审批记录。
  - 不运行 Unity、Blender、模拟器、构建或打包。
  - 可以运行不写仓库的检查命令：上面列出的，以及 `install_art.py --check`、`--batch … --check`、`v21_linebreak_words.py`、`v11_glossary_check.py`；复现 F07、F09–F15 时可以照前几轮的做法用独立运行时载入 DLL，只读不写仓库。
  - 临时文件只写 `artifacts/cache/v115/review/`。
- **唯一的交付文件**是 `evidence/v115/review/final.md`（前六轮的报告已另存，不要改它们），格式照 `evidence/v114/review/final.md`：
  - 开头写两个结论与一句理由；
  - 表头写日期、冻结版本、复核者身份（你的会话 id）、实施方、独立性声明、版本绑定（配置散列、门禁散列）；
  - 然后是原图复验与发现（编号、复现方法、影响、原件链接），V115-* 逐条表，最后是剩余缺口。
- 发现缺陷时写清复现方法，不要自己修。macOS 真机启动、Gatekeeper、Metal 画面本版照旧没有条件验证，记为缺口，不当作通过。
- 不虚构任何运行、截图或结论。拿不准的写“未完成”并说明缺什么。

## 4 最后一条消息里报告

1. 两个结论。
2. 每个发现的一句话摘要。
3. `final.md` 的 SHA-256。
