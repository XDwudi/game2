# V1.1.6 W7c 说明：卡面与说明（钻石、唯一、多附魔）

任务书：[briefs/W7C_CARD_FACE.md](briefs/W7C_CARD_FACE.md)。依据：[DEV_PLAN.md](DEV_PLAN.md) §4、§9.4、§10 的 U01、U03，[RULES_DELTA.md](RULES_DELTA.md) §2、§7、§11，[W2T_NOTES.md](W2T_NOTES.md) §7，[M1A_NOTES.md](M1A_NOTES.md) §5，[M1B_NOTES.md](M1B_NOTES.md) §2，[W7A_NOTES.md](W7A_NOTES.md) §3、§6。开工提交 `1088f9d25`，分支 `codex/v1.1.6`。没有改规则核心、会话、配置、生成器、卡面目录 `CardText114.json`、字体与字表。界面文字都是暂定稿，CP1 由用户定。

## 1 提交

| 提交 | 内容 |
| --- | --- |
| `c9d7f802c` | 显示入口 `CardFaceView116`、卡面（钻石层、“唯一”标签、多附魔徽记、钻石文字）、悬停与详情、手册新页、读 `enchantmentId` 的各处；EditMode 6 项 |
| `77b1e1955` | PlayMode 用例；第一次窗口运行后改的排布：星标画在内容之后且整块在卡内，四角整块在卡内；Tile 不画标签（§4 的 C-02） |
| `70105e50f` | 受影响用例跑出来之后改的：“唯一”标签移进稀有度框（Shop/Table 在插画右下角，Compact 骑在图块顶边右端），字印在标签自己的小块上；720p 的 Table 卡上，徽记行从序号圆右边开始；`PLAY_V114_CARD04` 的悬停行表（TEST_CHANGES W7C-02）；截图前等提示条与弹窗动画；153 张钻石卡面的用例 |
| `d451b6362` | 悬停里 3 个以上附魔的徽记放到标题下一行（720p 时标题“钻石”被折开）；本文、TEST_CHANGES §4 与截图 |

## 2 做法

- **一个只做显示的入口** `Runtime/Presentation/CardFaceView116.cs`（纯逻辑，Unity 与表现宿主都编译）：
  - 星级读 `ControllerInstance.star`；附魔列表读 `Enchantments()`；唯一读 `ControllerRules.IsUniqueController`。
  - “再有 1 张自动合成钻石”：持有的一星非唯一卡，`ControllerRules.MergeCopies` 给出的同名一星张数比 `diamondRules.mergeCopies` 少 1 时才写；货架卡、钻石、唯一卡、单张、调试局里三张以上都不写。
  - 钻石读数：成长卡问 `ControllerRules.GrowthReading`（星级 2 的来源），唯一成长倍率卡问 `ControllerRules.GrowthMultiplier`，昙花一现问 `ControllerRules.TryGrowthReading`。界面不乘倍数。三位小数（×1.375、+0.225）在千分位上精确时照写，其余仍按 `PlayerNumberFormat` 两位小数。
  - “已成长”：这张卡的钻石读数减去同一张卡什么都没长、没有起步补偿时的钻石读数（两个数都问规则）。
  - 手册新页的四段文字。
- **卡面**（`UI/GameApp.Card116.cs`、`Card11.cs` 的 `DrawCard13`、`Cards114.cs` 的三种画法）：凡经 `DrawCard13` 画的卡（对局卡牌列、商店货架、我的构筑、战利品、结果页构筑、详情里的卡、调试工作区的对局）都按实例的星级画。
  - **钻石层**（只有钻石）：沿卡面边框的中线画一条金线，两侧各一条墨色细线；三个角各一个小金色菱形；左上角是星标（较大的金色菱形，墨色边，纸色芯），画在内容之后，整块在卡内。颜色取主题调色板的 `gold`、`ink`、`paper`；没有贴图。失效的卡一起变暗。
  - **卡面文字**：钻石的大字、小字、悬停与详情读目录 `diamond` 的原文（`CardCopy116`）；一星仍是现有做法（目录的一星字段由配置覆盖）。成长卡等会变的值照现有做法盖住大字，但读钻石读数。
  - **“唯一”标签**：墨色小块、金色细边，字印在小块上（小块的子物体），取底色上最易读的颜色，字号是 16 像素下限（`ReadableSize114(19.5, 16)`）。都在稀有度框里面：Shop/Table 在插画右下角、靠纸面右边（纸面够宽时在插画旁边，不够宽时压住插画的右下角，数值行从它下面开始）；Compact 骑在图块顶边、靠图块右端（一半在图块上方；整块放进插画时在 720p 盖住插画三分之一以上；宝石在图块底边，星标在卡的左上角）；Tile 不画（§4 的 C-02）。第一稿把 Shop/Table 的标签放在宝石右边、骑在框顶边上，受影响用例里两类检查不过（Compact 的字直接印在插画上；战利品里没选中而变淡的卡，字在稀有度框里面的纸外），改成现在的位置，字也改成印在标签自己的小块上。
  - **多附魔徽记**（按获得顺序）：1 个时位置不变；2 个以上时，Shop/Table 在名字下面单独一行居中（每个至多 24 单位，插画随之变小）；Compact 在卡的右边一列（名字、数值、短句的宽度让出这一列）；Tile 在右边一列，取“贴着图框右边的空白、到名字为止”和“压在图块右边、到数值条为止”里徽记较大的一种。
- **悬停**（`ShowCardHover114`）：标题后加“ · 钻石”；徽记按获得顺序一排（1–2 个在标题右边，3 个以上在标题下面单独一行，免得标题折行）；钻石读数与“已成长”；一星卡在细则之后加“钻石效果预览 · 三张同名自动合成”（唯一卡只写“钻石效果预览”）和目录 `diamond.effect`；唯一卡写唯一一行；持有的一对写“再有 1 张自动合成钻石”；每个附魔一行。
- **详情**（`CardDetails114`）：钻石的效果一节标题是“效果 · 钻石”，效果与细则读 `diamond`；唯一卡多一节“唯一卡”；一星卡多一节钻石效果预览；持有的一对在“当前”里写“再有 1 张自动合成钻石”；“附魔”一节每个附魔一行，计分附魔在不计分的卡上照旧加一句。
- **成长的效果记录**（`ControllerGrown` 等的“成长 X → Y”、昙花一现的“已过 n 关”）：钻石卡按钻石读数写。
- **手册**：第四个标签页“星级与合成”（`HandbookStars116`），四段：星级与自动合成、唯一卡、起始骰组（六组，读配置的 `displayName` 与 `shortText`）、无尽模式（与通关画面的三行同一份 `EndlessView116.OfferRules`）。四个标签页平分原来的一行。

## 3 读 `enchantmentId` 的位置（逐处）

| 位置 | 原来 | 处理 |
| --- | --- | --- |
| `Card11.cs` `CardEnchant13`、`Enchanted13` | 只画 `face.enchantment` | 改：读 `FaceEnchantments116`（有实例时是 `Enchantments()`；画廊与测试的无实例卡面仍用 `enchantment`） |
| `Cards114.cs` `DrawTall114`、`DrawCompact114`、`DrawTile114` | 一个徽记 | 改：1 个照旧，2 个以上排一行或一列（§2） |
| `Cards114.cs` 悬停（徽记、“附魔”一行） | 第一个 | 改：全部徽记、每个一行 |
| `Cards114.cs` 详情“附魔”一节与“计分附魔不会触发” | 第一个 | 改：全部，每个一行；计分附魔用 `HasEnchantment` |
| `Cards114.cs` `InstanceFace114`（`enchantment = item.enchantmentId`） | — | 查过不改：卡面带着实例，徽记读实例的列表 |
| `Play11.cs` 287 对局卡面 | — | 查过不改：同上 |
| `Play11.cs` 291 对局卡的备用悬停文字 | 第一个 | 改：全部（同一行，不改行数） |
| `Shop14.cs` 301 货架卡面、304 备用悬停 | — | 查过不改：货架卡至多 1 个附魔（会话校验“卡牌商品的星级或附魔无效”）；卡面读实例 |
| `Shop14.cs` 614 我的构筑卡面 | — | 查过不改：读实例 |
| `Shop14.cs` 684 构筑卡的备用悬停 | 第一个 | 改：全部 |
| `Loot15.cs` 230 战利品卡面 | — | 查过不改：读实例（钻石升级的候选画持有的那张，列表跟着实例走） |
| `Art07Results.cs` 178 结果页构筑 | — | 查过不改：读实例 |
| `Art07Effects.cs` 576 买下后的回执“已装备 …（…）” | 第一个 | 改：全部 |
| `Art071Enchants.cs` 88 取得不占栏位附魔的演出 | `== "slotless"` | 改：`HasEnchantment("slotless")` |
| `Art071Enchants.cs` 54 基础分附魔的弧线起点 | 卡的右上角固定区域 | 查过不改：演出的位置，不是徽记；2 个以上附魔时徽记不在右上角，弧线起点仍在那里（留给 W8 看） |
| `Controllers.cs` 366 卡牌顺序面板 | 第一个 | 改：星级与全部附魔 |
| `Display111.cs` 157 养成卡说明 | `== slotless` | 改：`HasEnchantment` |
| `V05.cs` `ShowController`（没有目录文字时的旧详情） | 第一个 | 改：全部徽记与每个一行 |
| `V05.cs` 卖出确认“附魔一起失去” | 第一个 | 改：全部 |
| `V05.cs` 193 购买说明里的附魔加价 | — | 查过不改：货架卡至多 1 个附魔 |
| `Shop.cs` 185、190 没有目录文字时的旧商品详情 | — | 查过不改：货架卡至多 1 个附魔；这条路在 153 张卡上走不到 |
| `Art07.cs` 110、115、125 `DrawController07` | — | 查过不改：没有调用者（`DrawControllers07` 是 v0.73 留作对照的旧排法） |
| `Debug.cs` 268 调试工作区的卡牌列表 | 第一个 | 改：星级与全部附魔（同一行） |
| `Debug.cs` 275–276 调试工作区的附魔编辑 | 只改第一个 | **不改，留给 W7d**：调试工作区设星级与多附魔的编辑归 W7d；现在给有多个附魔的卡改第一个附魔，可能和后面的重复 |
| `Runtime/Verification/**` | — | 不在本包（W9） |

另外改的（按星级读，不是附魔）：`Display111.cs` `CardValue111`（钻石问 `CardFaceView116.GrowthReading`；收藏家、绝地反击读 `ParametersFor(star)`）、`GrowthShown111`（效果记录里的钻石读数）、`Controllers.cs` 与 `Art07.cs` 的卡面状态（按来源的星级，一星模仿复制钻石时读一星，规则细则 2.5）、`Art07Shop.cs` 货架卡状态（按卡的星级）、`Modals.cs` 昙花一现的效果记录、`Debug.cs` 285 调试面板“现为”。

## 4 我取的读法（请协调者裁定）

| 编号 | 问题 | 采用的读法 | 影响 |
| --- | --- | --- | --- |
| C-01 | 规格只写了一星唯一卡的唯一一行 | 钻石的唯一卡写“唯一 · 不能重复持有”（不再提合成与升级） | 文字 CP1 定 |
| C-02 | **Tile（我的构筑、结果页构筑，约 100 单位见方）的“唯一”标签** | **不画**。720p 下 16 像素的字是 24 单位，单字“唯”的标签约 25 单位；Tile 的插画在 720p 只有 24–39 单位见方（有数值条时 24），放在插画里必定压住插画中心，放在别处会压序号、宝石或名字。换小字号会让 V1.1.4 的分辨率检查（字的墨迹至少 13 像素）不过 | 悬停与详情照样写唯一；任务书 W7C-1 要求“唯一卡有唯一标签”在 Tile 这一处没有做到。可选：Tile 改别的标记（W8）、加大 Tile、或接受压住插画 |
| C-03 | **计分明细里的倍数只到两位小数** | 卡面、悬停、详情写钻石唯一成长倍率卡的读数到三位（×1.375，W2T_NOTES 7.4 的要求），计分明细与得分条上的“卡牌”倍数照现有写法两位（≈1.38）。U03 的 PlayMode 抽样选了两位小数的读数（连庄 ×1.6），三位的情形 EditMode 核对规则数值与卡面文字 | 只影响 4 张唯一成长倍率卡、读数落在千分位时；要不要让计分明细也写三位，建议 W7d（大数写法）一并定 |
| C-04 | 钻石的“已成长”“含起步补偿”写多少 | 写钻石读数的差（例如深蓝成长 0.4，钻石写“已成长 +1.6”） | — |
| C-05 | 囤积居奇、见好就收的固定部分，收藏家、绝地反击的数 | 读这张卡星级的参数（`ParametersFor`），与一星文字的现有算法相同 | 只是显示 |
| C-06 | 钻石效果预览写多少 | 只写目录 `diamond.effect` 一句；细则在钻石卡自己的悬停与详情里 | — |
| C-07 | “再有 1 张自动合成钻石”放在详情哪里 | 加在“当前”一节末尾；悬停里单独一行（粗体） | — |
| C-08 | 两个以上附魔的排法（§2） | Shop/Table 名字下单独一行（插画变小）；Compact、Tile 右边一列 | CP1 看效果；5 个附魔时 Tile 的徽记约 10 单位（720p 约 7 像素） |
| C-09 | 星标的样子 | 左上角一个较大的金色菱形（“角上…一个钻石形标记”）；Tile 的边框窄，星标只有边框那么大，免得压序号 | 默认风格下星标与另三个角的菱形差别不大，CP1 看是否要更醒目 |

## 5 钻石文字在卡面上的情况

`PLAY_W7C_1_All153DiamondFacesPrintTheCatalogsDiamondWords` 把 153 张卡的钻石版在 Table、Shop、Compact 三种尺寸各画一次（结果见 §6）：短句与目录 `diamond.faceText` 一致、整句画出、在框里；没有会变数值的卡，数值块与 `diamond.faceValue` 一致。Compact 里放不下的短句照现有规则不画（这是一星就有的做法）。

## 6 验收

PlayMode 都用 `powershell -File tools/unity_windowed_tests.ps1 -GameView <尺寸> -Filter <片段> -Log artifacts/cache/v116/w7c/<日志>`，报告在 `evidence/v115/unity/`（未入库）。每次 Unity 运行前后都 `git checkout --` 了 `Fonts/DiceChineseFallback.asset`；规则宿主之后 `git checkout --` 了 `evidence/v05/rules/nunit-managed-report.json`。受影响用例与 EditMode 全量跑在提交 `70105e50f` 上；之后只改了悬停里 3 个以上附魔的徽记位置，本包 8 个用例与悬停有关的 `PLAY_V114_CARD03`、`CARD04` 在最终代码上两档重跑（见表）。

| 编号 | 方法与运行 | 结果 |
| --- | --- | --- |
| W7C-1 | PlayMode `PLAY_W7C_1_EverySize…`（四种尺寸 × 七种卡：钻石层与星标只在钻石上、标签只在唯一卡上〔Tile 除外，C-02〕、每个记号在卡内且不压任何字、数值块、序号、宝石、价格按钮；钻石短句是目录的；框带像素差）、`PLAY_W7C_1_SixStyles…`（六套风格的 Shop、Table）、`PLAY_W7C_1_ThePlayRowAndTheShop…`（对局卡牌列、商店货架、我的构筑）、`PLAY_W7C_1_All153…`（153 张钻石 × 三种尺寸的文字） | 1080p 与 720p 都通过（最终代码：`nunit-20261218-144059.xml`、`-144239.xml`；受影响用例那一轮 `-135148.xml`、`-141846.xml`）。框带（卡边 10 像素宽的一圈，720p 7 像素）里一星与钻石颜色差超过 15% 的像素：默认风格四种尺寸 1080p 35–37%、720p 45–51%；六套风格 1080p 21–41%、720p 26–56%（判据 ≥ 10%；两张钻石之间的对照 0–1.5%） |
| W7C-2 | EditMode `W7C_2_EveryEnchantmentInTheOrderGained`；PlayMode 上面的四种尺寸（1、3、5 个附魔）与 `PLAY_W7C_2_FiveEnchantmentsAreAllSeenInOrder`（对局里 5 个附魔，徽记顺序、互不遮挡、不压字；悬停 5 行、详情 5 行）；§3 的清单 | 通过；清单完成 |
| W7C-3 | EditMode `W7C_3_TheHoverAndDetailWordsOfTheFourCases`；PlayMode `PLAY_W7C_3_HoverAndDetails…`（一对一星深蓝、一星唯一连庄、三个附魔的钻石少数派：悬停各行、详情各节、详情里的卡） | 通过 |
| W7C-4 | EditMode `W7C_4_U03_EachGrowthCardsDiamondPrintsTheRulesDiamondReading`（35 张 × 3 种状态 × 是否减半，210 组）、`W7C_4_TheGrownPartOfADiamond…`；PlayMode `PLAY_W7C_4_ThreeGrowthDiamonds…`（深蓝、积少成多、连庄：卡面、悬停、详情、逐步明细四处与规则读数相同） | 通过；三位小数在计分明细里的写法见 C-03 |
| W7C-5 | EditMode `W7C_5_TheHandbookPageHasItsFourSections`；PlayMode `PLAY_W7C_5_TheHandbookHasTheStarsPage`（第四个标签页、四段文字、每段滚到看得见的位置后在纸内） | 通过 |
| W7C-6 | 规则宿主、会话宿主、表现宿主（提交 `77b1e1955` 的工作区；之后改的只有 `UI/**` 与 PlayMode 测试，宿主不编译它们） | 5,454 / 5,454、770 / 770、2,983 / 2,983（表现宿主 2,977 + 本包 6） |
| W7C-6 | 无头编译与发现（`unity-discover-1.log`） | 编译通过，`V072_DISCOVERY_WRITTEN` |
| W7C-6 | Unity EditMode 全量 `-executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode`（提交 `70105e50f`，`unity-editmode-1.log`，报告 `nunit-20261218-143800.xml`） | 9,339 项：9,337 通过，2 失败，都是已知的 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization` 两个参数；本包 6 项通过（9,333 + 6） |
| W7C-6 | PlayMode：本包 8 个与受影响的既有用例（过滤片段在 `artifacts/cache/v116/w7c/affected-filter.txt`：卡面、模板画廊、卡面上下文与悬停、详情、手册各页、商店货架与我的构筑、战利品、结算、分辨率巡检、六套风格的界面巡检等），1920x1080 | 178 项：171 通过，7 失败，都不是本包引起的（下面） |
| 同上 | 同一组，1280x720 | 178 项：165 通过，13 失败：同样 7 项，另 6 项 `PLAY_V24_SC16_SE04_*`（下面） |
| 同上 | 最终代码（悬停徽记行改动之后）：`PLAY_W7C_`、`PLAY_V114_CARD03`、`PLAY_V114_CARD04`，1920x1080 与 1280x720（`nunit-20261218-144059.xml`、`-144239.xml`） | 两档都是 11 / 11 |
| W7C-7 | 截图步骤改了之后重跑本包 8 个用例 `PLAY_W7C_`，1920x1080 与 1280x720（`playmode-1920x1080-w7c-settled.log`、`playmode-1280x720-w7c-settled.log`；报告 `nunit-20261218-145510.xml`、`-145633.xml`） | 两档都是 8 / 8；22 张截图全部重新生成，我逐张看过 |
| W7C-7 | `evidence/v116/ui/w7c/`，每张都有 1920x1080 与 1280x720 两份：`card-faces-shop-*`、`card-faces-table-*`（一星、钻石成长卡、唯一卡、钻石唯一卡、3 与 5 个附魔）、`diamond-growth-play-*`（对局里的钻石成长卡与钻石唯一卡）、`five-enchantments-*`、`hover-diamond-preview-*`、`details-diamond-three-enchantments-*`、`handbook-stars-*` 与 `handbook-stars-end-*`、`play-row-*`、`shop-*`；`six-themes-diamond-1920x1080.png`（六套风格并排；720p 也写了一份）。共 22 张，都是截图步骤改了之后（12-18 09:55、09:56）重新生成的 | 我逐张看过：画面都已静止，没有正在淡出的弹窗残影；记号都在卡内，没有压字；悬停与详情完整。协调者复核发现第一版的 `diamond-growth-play-*` 拍在详情弹窗淡出的途中（画面中间叠着半透明的弹窗，有连庄卡和它的文字）。现在截图前先等画面静止（`Settle116`，最多 4 秒）：弹窗关闭后淡出的那层 `ModalFadeTail07` 已消失；画面上没有弹窗，或只有照片要拍的那一个，且它的淡入已结束；悬停的淡入已结束。等完再断言这几条，拍到半途就判失败，不会再悄悄通过。两张卡面总表与六套风格总览在截屏前也做同样的检查。期望值没有改 |
| 术语 | `python tools/v11_glossary_check.py --report-only` | 违规 1 处，仍是 HEAD 上就有的 `GameApp.V05.cs` 版本页那一条（行号随本包的增行从 271 移到 277）；没有新增 |

**不是本包引起的 PlayMode 失败**（断言没有改）：

- `PLAY_V114_N1_L5RankTextAtStageReceiptAndRewardMatchesGeneratedDice`：第一条断言 `configVersion == "p1.1.5"`（M1A_NOTES §6 已列）。
- `PLAY_V17_DefaultLootIllustrationsInReceiptAndPicker`、`PLAY_V23_ThemedLootInReceiptAndPicker`（五套风格）：第一条断言配置的战利品种类是 L1–L6，现在多了 L7（M1A 加的“钻石升级”，插画在 W8）。
- 720p 的 `PLAY_V24_SC16_SE04_*`（六套风格）：新局面板难度五档卡片的“终关目标”最后一个字的墨迹超出它的文字框（`GameApp.Difficulty115.cs` 第 94 行；W6 把第五档终关目标提高之后数字变长）。本包没有动新局面板与这个文件；这是 W7d（新局面板、大数写法）的范围。1080p 通过。

## 7 给 W7b、W7d 的提醒

- W7b：货架卡、奖励卡上已有“唯一”标签与钻石层（经 `DrawCard13`）；重复卡提醒的角标要避开 Shop 卡插画右下角的“唯一”标签、左上角的星标与边框中线上的金线（钻石不会出现在货架上，但战利品的钻石升级候选是持有的卡）。新角标同样要在稀有度框里面：战利品里没选中而变淡的卡（透明度 0.35），既有的字形检查会把框外的字判为“在纸外”。悬停里一星卡已经多了“钻石效果预览”两行，W7b 的“购买即合成”预览加在悬停里时注意总高度（720p 一星唯一卡的悬停最高）。
- W7b：`ControllerPurchaseText` 的“已有 n 张同名卡牌；买下后共 n+1 张，每张各自生效”没有改（任务书归 W7b）。
- W7d：调试工作区设星级时，附魔编辑也要能改列表（§3 `Debug.cs` 275–276）。计分明细与得分条的三位小数见 C-03。
- W8：钻石层只用了调色板的 `gold`；swiss 的 `gold` 是红色，与稀有卡的红框接近；另外五套风格的最终观感在 W8 定。

## 8 协调者复核（2026-12-18，提交到 `b61bb72b3`）

结论：**W7c 验收通过**（协调者复核）。钻石标记的观感、文字与附魔排法在 CP1 由用户定。

- **范围**：25 个文件都在任务书的可写路径里；没有动 `Core/**`、配置、生成器、卡面目录、字体与 `Runtime/Verification/**`。
- **读过的**：`CardFaceView116.cs` 的全部（星级、附魔、唯一、合成提示、钻石读数都向规则要：`GrowthReading`、`GrowthMultiplier`、`TryGrowthReading`、`MergeCopies`、`ParametersFor`；三位小数只在恰好是千分位时写）；手册新页；改动的既有断言 W7C-02（一星唯一卡的悬停按规格多三行，其余检查不变），合理。
- **报告核对**：受影响的既有用例最后一轮 1080p `nunit-20261218-135148.xml` 178 项过 171、720p `-141846.xml` 过 165，失败名单与子代理说的相同，失败信息逐条看过，都与本包无关：
  - `PLAY_V114_N1`：钉着 p1.1.5 的版本。L5 的定义在 p1.1.6 与 p1.1.5（`ad76e25c7`）逐字段相同，协调者把这条改成 p1.1.6（TEST_CHANGES 的 P-03），1080p、720p 都过（`nunit-20261218-144845.xml`、`-144954.xml`）。
  - `PLAY_V17`、`PLAY_V23`（五套风格）：断言战利品种类恰好 L1–L6，现在多了 L7（钻石升级还没有插画）。留给 W8 补图，期望不改。
  - `PLAY_V24_SC16_SE04_*`（六套风格，只在 720p）：新局面板第五档“终关目标”的数字画出了框（W6 之后五档第 24 关是 18 亿）。新局面板与大数写法归 W7d。
- 本包 8 个用例在最后的代码上两档 8 / 8（`nunit-20261218-145510.xml`、`-145633.xml`）；EditMode 全量 9,339 项只有已知 2 项失败（`-143800.xml`）。协调者在 `50eab4365` 上重跑三个宿主：5,454 / 770 / 2,983 全过。
- **截图**：协调者看了卡面总表、六套风格并排、钻石悬停预览、三附魔详情、手册新页、对局卡牌列。第一次交的 `diamond-growth-play` 两档截在详情弹窗淡出的半途，画面中间压着半透明的弹窗；子代理改了截图前的等待并加了断言（`b61bb72b3`），重拍后干净。
- **§4 的读法**：C-01、C-04 至 C-09 采纳。C-02（最小的 Tile 不画“唯一”标签，悬停与详情照写）暂时接受，CP1 时与 C-09 一起看；C-03（计分明细的倍数只到两位小数）交给 W7d 与大数写法一起定。
- **留给 CP1**：钻石的标记现在是四角的金色小菱形与细金边，几张并排时看得出，单张看不够醒目（C-09）；瑞士风格的“金色”是红色，钻石框与稀有卡的红框接近（W8）。