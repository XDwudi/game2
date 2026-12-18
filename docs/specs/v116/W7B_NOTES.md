# V1.1.6 W7b 说明：商店与战利品（重复卡提醒、购买即合成、钻石升级、一星写死的显示）

任务书：[briefs/W7B_SHOP_LOOT.md](briefs/W7B_SHOP_LOOT.md)。依据：[DEV_PLAN.md](DEV_PLAN.md) §4.1、§4.4、§4.5、§9.4、§10 的 R04、R05、U01、U02、U04、U05，[RULES_DELTA.md](RULES_DELTA.md) §2.6、§3、§4、§8，[M1B_NOTES.md](M1B_NOTES.md) §2、§4（M-04、M-05）、§13，[M1A_NOTES.md](M1A_NOTES.md) §5，[W7C_NOTES.md](W7C_NOTES.md) §7。开工提交 `110581f4f`，分支 `codex/v1.1.6`。没有改规则核心、会话、配置、生成器、卡面目录、字体与字表、`Runtime/Verification/**`。界面文字都是暂定稿，CP1 由用户定。

## 1 提交

| 提交 | 内容 |
| --- | --- |
| `e3c01c1bb` | 显示入口 `ShopLootView116`；货架与奖励卡的角标行与边框；`ShopAvailability14`、“先卖出一张再买”、`ControllerPurchaseText` 改问会话；悬停与详情的合成预览；合成与钻石升级的演出、回执与提示；钻石升级的选卡行；一星写死的五处；EditMode 10 项（表现宿主也跑） |
| `92dbced41` | PlayMode 用例；720p 货品行的三行说明（`DrawCompactCard13`）；演出说明放到构筑一行的右边 |
| 之后一个提交 | 合成边框加两条墨色细线；最长三张的合成悬停用例；本文、TEST_CHANGES §4、截图 `evidence/v116/ui/w7b/` |

## 2 做法

- **一个只做显示的入口** `Runtime/Presentation/ShopLootView116.cs`（纯逻辑，Unity 与表现宿主都编译）：重复卡提醒的档位与角标文字、“购买即合成”的各行、合成与钻石升级的回执、卖出另得的金币、成长基金每关的步长、临时骰子道具的上限、回心转意的免费撤回、替罪羊剩余次数、`RecycleBonus` 与 `ScapegoatKept` 的文字。数据全部来自会话（`DuplicateCardView`、`MergePreview`、回执效果、`GetControllerSaleBonus`、`UnlockView`、`StageEntryView`）或规则函数（`ControllerRules`）；能不能买只问 `PurchaseError`。
- **重复卡提醒**（`UI/GameApp.ShopLoot116.cs`）：货架卡（`ShopCard14`）与首领奖励里的卡牌（`DrawLootCard15`，L1、L2）读 `DuplicateCardViewsIn(ViewState)`：
  - 档位：`wouldMerge` → 合成；否则一星张数 > 0 → 已有（同时有钻石也按一星张数）；否则只有钻石 → 已有钻石；否则无。调试对局不合成（M-04），两张以上一星也只写“已有 n 张”。已售出的卡、已领完的奖励组里的卡不画提醒。
  - 角标：名字下面单独一行（Shop 尺寸的 `DrawTall114` 多一个可选行，插画随之变小，与 W7c 多附魔行同一做法），在稀有度框里；底色按档位取调色板：已有 1 张 `Teal`、合成 `Gold`、已有钻石 `Muted`；字是 16 像素下限、粗体，墨迹居中在底块的纸面上。货架上与奖励里不会同时出现唯一卡、钻石卡与角标（会话不给），角标也不在星标、金线、唯一标签、徽记的位置上。
  - 边框：沿卡的外沿压在卡自己的框带上（不出卡）。已有一星：3 单位（720p 为 2 像素）静态 `Teal` 描边；合成：两条 `Ink` 细线夹一条 5 单位的 `Gold` 带（金色卡框的风格里也分得出，比如装饰艺术），金带上四段纸色的光沿四边顺时针跑（`ReminderShimmer116`，用不缩放的时间，演出速度任何一档包括“立即”都在跑；减少动态时停在固定位置）。只有钻石：没有边框。边框和光都不接收点击，不进 `IsBusy`。
  - 买下、卖出、领取之后整页重画，同店其他卡的提醒随会话的数据立即变化（PlayMode 用例逐步核对）。
- **“购买即合成”的预览**：`wouldMerge` 的货架卡与奖励卡，悬停与详情里原来的“钻石效果预览”换成合成的几行：标题“购买即合成钻石”（奖励里“选择即合成钻石”）、“合成后：”+ 目录 `diamond.effect`、“钻石卡上的附魔：…”、“重复的附魔折成 N 金币（…）”、“成长值取三张中最高的一份，钻石读数 …”（成长卡与昙花一现，`hasReading`）、“买下后：共 n → n − 1 张，空出 k 个栏位”（没有空出时写“栏位不变”）。没有确认框，没有手动合成按钮。
- **栏位与“买得了吗”**：`ShopAvailability14` 的卡牌一支改问 `PurchaseError`：会合成的卡在栏位满、10 张满时也写“购买”；会话的“栏位或总张数已满”照原来的两种写法（持有 10 张写“卡牌已满 10 张”，否则“卡牌栏位已满”）。货架标题旁“先卖出一张再买”：有在售的卡因为放不下被拒、且没有一张现在能买时才写。`ControllerPurchaseText`：会合成的卡第一行写“买下后：共 n → n − 1 张，空出 k 个栏位（卡牌栏位 x → y / s）”，已有张数一行按会话的 `ownedOneStar` / `ownsDiamond` 写；不合成的卡照旧“卡牌栏位 x → y / s · 共 n/10 张”。战利品页的“栏位满了：…可以卖掉”提示用的就是 `ShopAvailability14`，随之按会话说。
- **合成与钻石升级的演出**：购买或领取的回执里有 `ControllersMerged`（或 `ControllerDiamondUpgraded`）时，交易演出走新的一支（`BeginMergeTransaction116`）：在演出层画三张卡的替身（留下的那张在它的格子上；另一张持有的从它原来的格子、买下的那张从货架或奖励的位置），后两张飞到留下那张的格子，到达时金色闪框，替身淡出、真正的钻石卡在原处淡入；演出中有一条说明“三张 ×× 合成钻石 ××”（钻石升级是“×× 升为钻石”，一张卡，不飞）。时长：标准 0.80 秒（升级 0.45 秒）、快速减半、减少动态 0.12 秒且不飞、“立即”不演；用的是现有交易时钟（`Art07TransactionMotion`），跳过时直接到结束画面。会话的状态在演出前已经提交，演出只画替身，所以各档速度与跳过的结束画面相同（PlayMode 逐档核对状态与画面）。回执（`LastTransactionSummary07` 与一条提示）写“三张 ×× 合成钻石 ×× · 留下的附魔：… · 折现的附魔：…（+N 金币）”，各档速度都有。
- **钻石升级（L7）的选卡**：`DrawLootPage15` 遇到 L7 改画成行：每行是这张卡（Tile）、“升级前 · 一星”与目录的一星效果、箭头、钻石版的同一张卡（Tile，W7c 的钻石层）、“升级后 · 钻石”与目录的 `diamond.effect`、“升为钻石”按钮；唯一卡在标题后写“· 唯一”。行高按最长的效果文字算，放不下的分页（按钮在折现一行的右端）；L7 的折现移到面板底部。没有一星卡时写“没有一星卡可以升级（钻石卡不能再升级），只能折现。”。候选来自会话的报价（唯一卡也在内）。
- **一星写死的显示**：逐条见 §3。
- **720p 商店“遥控骰子”没有说明**：两行货品的商店在 720p 时货品行把类别移到插画上方（`sideCategory`），说明栏只有 9 个字宽，“遥控骰子”（21 字）与“红色浪潮”（19 字）要三行，原来只试两行，放不下就隐藏。现在两行放不下时再试三行整词断行（`WrapLines21`），从名字墨迹下方开始，行距可收到 −36，能整块放进这一行时就显示（`GameApp.Card11.cs` `DrawCompactCard13`）。三行货品的商店（行高 103）原来就只在放得下时显示说明（PLAY_LAYOUT 8 第 14 行），没有改。

## 3 一星写死的显示（M1B_NOTES §13）

| 位置 | 原来 | 现在 | 用例 |
| --- | --- | --- | --- |
| `GameApp.Shop14.cs` `SaleText14`（卡牌详情“交易”、构筑卡与持有卡悬停的卖价） | 只写 `GetControllerSalePrice` | 后面加“，另得 3 金币（钻石回收大王）”（`GetControllerSaleBonus` > 0 时） | EditMode `W7B_6_TheSaleOfACardAddsADiamondRecyclersGold`；PlayMode `PLAY_W7B_6`（详情、确认框、实际到账） |
| `GameApp.V05.cs` 旧详情的“卖出 +N 金币”、`Art07ConfirmControllerSale` 的卖价与“卖出 +N 金币” | 只算卖价 | 卖价 + 另得的金币；确认框正文同样加一句 | 同上 |
| `GameApp.SettlementReceipt15.cs` 成长基金的“卖价 +3” | 写死 3 | 这张卡（或模仿）的 C52 来源按它读的星级给的量（`ControllerRules.SessionAmount`：一星 3、钻石 12） | EditMode `W7B_6_TheFundsSettlementLineIsItsOwnStep`（四个来源与回执里的增量逐个相等）；PlayMode `PLAY_W7B_6`（钻石“卖价 +12”） |
| `GameApp.Shop.cs` 临时骰子道具 I02 的可用判断 | 临时骰上限用配置的 3 | `ControllerRules.TemporaryDiceCap`（持有钻石雇佣兵时 4），文字与会话的拒绝原因相同 | EditMode `W7B_6_TheTemporaryDieItemFollowsTheDiamondMercenarysCap`（4 颗时与会话同一句拒绝；3 颗时可用且会话接受；一星仍是 3） |
| `GameApp.Interact111.cs` 钥匙串说明“先用它每手 1 次的免费撤回” | 写死 1 次 | 手里时读 `UnlockView.freeUnlocksPerHand`，不在手里时按当前来源算（`ControllerRules.FreeUnlocksPerHand`）；都没有时写“（每手 1 次，钻石 2 次）” | EditMode `W7B_6_ChangeOfHeartSaysItsFreeUnlocksLeft` |
| `GameApp.Interact111.cs` 撤回回执“本手的免费次数已用” | 写死 | 用掉后 `UnlockView.freeUnlocksLeft` > 0 时写“本手的免费撤回还剩 n 次”，否则原句 | 同上（钻石两次、一星一次逐次核对） |
| `GameApp.Display111.cs` 回心转意的状态行“本手免费撤回可用 / 已用” | 只分可用与已用 | 每手 2 次时写“本手免费撤回剩 n 次”；一星原句不变 | 同上 |
| `GameApp.V10.cs` 选关页的替罪羊（入关提示与首领卡两处） | “会在本关开始时自毁” | `StageEntryView.scapegoatUsesLeft` > 0 时写“…解除首领减益，之后还能再用 n 次”；一星原句不变 | EditMode `W7B_6_TheScapegoatsPreviewSaysTheUsesLeft`；PlayMode `PLAY_W7B_6` |
| `GameApp.V10.cs` `EffectText10`：`RecycleBonus`、`ScapegoatKept` | 没有文字（落到“状态已更新”） | “钻石回收大王：卖卡另得 3 金币”“钻石替罪羊：解除首领减益，还能再用 n 次” | EditMode 上面两条用例读真实回执 |

## 4 我取的读法（请协调者裁定）

| 编号 | 问题 | 采用的读法 | 影响 |
| --- | --- | --- | --- |
| B-01 | 角标放哪 | 名字下面单独一行（插画变小），不压在插画上。为此 `DrawTall114`（V1.1.4 的卡面排版，W7c 也改过）多了一个可选行；W7c 的钻石层、星标、唯一标签、徽记的画法没有动，没有角标的卡与以前逐像素相同 | **720p 时 Shop 尺寸本来只剩约 40 单位给插画，加了角标的卡插画很小，两行数值或两行短句的卡插画会缩没**（见截图 `reminders-shelf-1280x720`）。可选：角标压在插画上（插画也只剩很小）、720p 换更短的字、货架卡加高。CP1 看 |
| B-02 | 边框画在哪 | 卡自己的框带上（卡的外沿往里 3 / 5 单位），不画到卡外（货架卡之间只有 12 单位） | 瑞士风格的 `Teal` 很深，“已有 1 张”的描边不显眼（像素差的断言是六套风格合成档与已有档之间 ≥ 20%，过了）；各风格的最终观感 W8 |
| B-03 | 流光在减少动态下 | 停在固定位置（四段光仍在），不跑 | 任务书“流光在演出速度各档下都看得见”指演出速度；减少动态是另一项设置 |
| B-04 | “空出 k 个栏位”怎么来 | `MergePreview` 没有合成后的栏位数；用 `ControllerRules.OrdinaryUsed` 对“去掉预览里移除的两张、留下的那张换成预览的附魔并升为钻石”的卡牌列求值（只用预览的数据）。EditMode 与 PlayMode 都核对它等于买下后的实际栏位 | 若要界面一行也不数，需要会话在 `MergePreview` 里给出栏位数 |
| B-05 | 不合成的卡“卡牌栏位 x → y” | 照旧用 `OrdinaryUsed(现有卡牌 + 这张)`（会话没有这个数） | 同上 |
| B-06 | 同时持有钻石与一星时的购买文字 | 角标按一星张数；详情写“已有同名钻石卡和 n 张一星卡；买下后每张各自生效。”（会话只说有没有钻石，不说几张） | 文字 CP1 定 |
| B-07 | “先卖出一张再买”什么时候写 | 有在售的卡因放不下被拒，且没有一张现在能买 | 原来是“每张都放不下”（不管金币）；现在因为金币不够的卡也算“不能买”，所以栏位满、有一张买不起时仍会写 |
| B-08 | 合成的回执给玩家看在哪 | 演出中的说明一行；演出结束后一条提示（各档速度都有，“立即”也有）；`LastTransactionSummary07` 同一句 | 商店里原来的购买不出提示；这是唯一一种会出提示的购买 |
| B-09 | 演出中说明的位置 | 构筑一行里最后一张卡的右边（放得下时），否则留下那张卡的上方 | 卡多时会压住“我的构筑”那一行字 0.8 秒 |
| B-10 | L7 页的折现与分页 | 折现移到面板底部，候选每页 5 行（720p 4 行），翻页在折现一行右端 | — |
| B-11 | 货品行三行说明 | 两行放不下时三行整词断行，从名字墨迹下方 3 单位开始，行距依次试 −28、−32、−36 | 720p 的“遥控骰子”“红色浪潮”三行，行距较紧（约 1.9 像素）；骰子与骰面一栏的改造说明在 720p 仍放不下（这一栏没有动） |

## 5 验收

PlayMode 都用 `powershell -File tools/unity_windowed_tests.ps1 -GameView <尺寸> -Filter <片段> -Log artifacts/cache/v116/w7b/<日志>`，报告在 `evidence/v115/unity/`（未入库）。每次 Unity 运行前后都 `git checkout --` 了 `Fonts/DiceChineseFallback.asset`；规则宿主之后 `git checkout --` 了 `evidence/v05/rules/nunit-managed-report.json`。受影响用例的那一轮里也跑了 W7c 的用例，它们会重写 `evidence/v116/ui/w7c/` 的截图，跑完已 `git checkout --` 还原（W7c 的截图没有改）。

| 编号 | 方法与运行 | 结果 |
| --- | --- | --- |
| W7B-1 | PlayMode `PLAY_W7B_1_TheFourRemindersOnTheShelfAndInTheLoot`（货架五张：无、已有 1 张、合成、只有钻石、钻石 + 一星；奖励三张；看得见的检查见 §2；“立即”速度下流光在动、不占 `IsBusy`；领取后货架的同名卡立即变为合成；卖出后提醒立即消失）、`PLAY_W7B_1_TheFourRemindersInTheLoot`（奖励四种，领取别的卡后全部不再提醒）、`PLAY_W7B_1_SixStylesDrawTheReminders`（六套风格） | 1080p、720p 都通过（下面“最后一轮”）。边框带（1080p 5 像素、720p 3 像素）里颜色差超过 15% 的像素：默认风格“已有”对“合成” 96.8% / 92.4%（1080p / 720p），“无”对“已有” 48.6% / 55.9%（判据都是 ≥ 25%；两张都没有边框的对照 14.3% / 10.2%，来自卡面本身）；六套风格“已有”对“合成”1080p 为 92.6、87.8、57.6、99.8、66.6、99.8%，720p 为 94.0、99.1、60.1、100、52.6、100%（默认、瑞士、三彩、漫画、装饰艺术、玻璃；判据 ≥ 20%） |
| W7B-2 | EditMode `W7B_2_TheFourCasesOnTheShelfAndInTheLootAreTheSessionsView`、`W7B_2_AClaimAPurchaseAndASaleChangeTheOtherCardsAtOnce`；PlayMode 同 W7B-1（每张卡的档位先问 `DuplicateCardViewOf` 再核对画面） | 通过 |
| W7B-3 | EditMode `W7B_4_…`（栏位满、10 张满、两张不占栏位）与 `W7B_3_TheHeldLineIsTheSessionsCount`；PlayMode `PLAY_W7B_3_AFullRowStillTakesTheCardThatMerges`（7 栏满：合成的卡“购买”可点、另一张“卡牌栏位已满”、标题旁没有“先卖出一张再买”、详情写“买下后：共 7 → 6 张，空出 1 个栏位（卡牌栏位 7 → 6 / 7）”，买下后 6 张、另一张变为“购买”；10 张满：另一张“卡牌已满 10 张”，买下后 9 张；都放不下：标题旁写“先卖出一张再买”） | 通过 |
| W7B-4 | EditMode `W7B_4_ThePreviewIsWhatTheMergeGivesAndTheReceiptSaysIt`；PlayMode `PLAY_W7B_4_TheMergeEndsTheSameAtEverySpeed`（标准、快速、减少动态、立即、跳过；标准下冻结时钟取 0.30 秒一帧核对替身位置，0.55 秒时三张在留下那张的格子上；五种方式结束后的状态投影与画面字符串相同，回执与提示相同）、`PLAY_W7B_4_TheLongestMergeHoversStayInTheWindow`（最长的三张：C07、C34、C40；悬停 1080p 最高 674 像素、720p 463 像素，都在窗口里） | 通过 |
| W7B-5 | EditMode `W7B_5_EveryOneStarCardIsACandidateAndTheClaimIsTheReceipt`；PlayMode `PLAY_W7B_5_TheDiamondUpgradeShowsEveryCandidateBeforeAndAfter`（九个候选含唯一卡连庄，1080p 每页 5 行、720p 4 行，逐页核对行在面板内、互不重叠、前一星后钻石、文字是目录的、每段字在框里；领取连庄走“diamond_upgrade116”演出、回执“连庄 升为钻石”、构筑里成为钻石；只持有钻石时写原因、折现可用） | 通过 |
| W7B-6 | EditMode `W7B_6_…` 五项（§3）；PlayMode `PLAY_W7B_6_TheDiamondDisplaysOnScreen` | 通过 |
| 720p 遥控骰子 | PlayMode `PLAY_W7B_7_EveryItemRowKeepsItsText`（两行货品的商店，遥控骰子与红色浪潮的说明整段画出、不压名字与类别、不在价格按钮下） | 1080p、720p 都通过（改之前 720p 两张都隐藏） |
| W7B-7 | 规则宿主、会话宿主、表现宿主（提交 `92dbced41` 之后的工作区；宿主不编译 `UI/**`） | 5,454 / 5,454、770 / 770、2,993 / 2,993（表现宿主 2,983 + 本包 10） |
| W7B-7 | 无头编译与发现（`unity-discover-1.log`） | 编译通过，`V072_DISCOVERY_WRITTEN` |
| W7B-7 | Unity EditMode 全量 `-executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode`（`unity-editmode-1.log`，报告 `nunit-20261218-172112.xml`） | 9,349 项：9,347 通过，2 失败，都是已知的 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization` 两个参数；本包 10 项通过（9,339 + 10） |
| W7B-7 | PlayMode：本包与受影响的既有用例（过滤片段在 `artifacts/cache/v116/w7b/affected-filter.txt`：W7c 的卡面、商店各节、战利品、交易与升级演出、结算与回执、悬停与详情、手册、提示条、撤回、文字表、分辨率巡检、六套风格等 57 个片段），1920x1080（提交 `92dbced41`，`playmode-1080-affected-1.log`，`nunit-20261218-162715.xml`） | 262 项：256 通过，6 失败，都不是本包引起的（下面） |
| 同上 | 同一组，1280x720（`playmode-720-affected-1.log`，`nunit-20261218-170212.xml`） | 262 项：250 通过，12 失败：同样 6 项，另 6 项 `PLAY_V24_SC16_SE04_*`（下面） |
| 最后一轮 | 合成边框加墨线之后，本包 9 个 PlayMode 用例 `PLAY_W7B_`，1920x1080（`playmode-1080-w7b-final2.log`，`nunit-20261218-173333.xml`）与 1280x720（`playmode-720-w7b-final.log`，`nunit-20261218-173026.xml`）；这一处改动只画在“合成”档的卡上，而“合成”只在正式对局出现，既有用例的夹具都是调试对局或没有三张同名，所以受影响的既有用例没有再跑 | 两档都是 9 / 9；截图都是这一轮写的 |
| W7B-8 | 截图 `evidence/v116/ui/w7b/`，每张都有 1920x1080 与 1280x720 两份：`reminders-shelf`（货架：无、已有 1 张、购买即合成钻石、已有钻石、钻石 + 一星）、`reminders-loot`（奖励：选择即合成钻石、已有 1 张、已有钻石、无）、`merge-hover`（“购买即合成”的悬停）、`merge-mid`（合成演出 0.30 秒处，标准速度、时钟冻结）、`merge-end`（演出结束，回执提示完全显示）、`diamond-upgrade-picker`（钻石升级第 1 页，含唯一卡）、`shop-goods`（修好的货品行，720p 的遥控骰子与红色浪潮三行说明）；`styles/reminders-<风格>-1920x1080`（六套风格的货架，另有默认风格 720p 一张）。截图前都等画面静止并断言：没有正在淡出的弹窗残影、没有弹窗（或只有要拍的那一个且淡入已结束）、悬停的淡入已结束、没有在播的交易演出；`merge-mid` 是有意拍在演出中途（时钟冻结），`merge-end` 断言提示条透明度为 1 | 我逐张看过：角标与边框都在卡内、不压字；悬停与选卡页的字都在框里；演出中间三张替身在飞、说明在构筑一行右边，结束时留下的那张是钻石、另两张已不在 |
| 术语 | `python tools/v11_glossary_check.py --report-only` | 违规 1 处，仍是 HEAD 上就有的 `GameApp.V05.cs` 版本页那一条（行号随本包的增行从 277 移到 282）；没有新增 |

**不是本包引起的 PlayMode 失败**（断言没有改）：`PLAY_V17_DefaultLootIllustrationsInReceiptAndPicker`、`PLAY_V23_ThemedLootInReceiptAndPicker`（五套风格）断言战利品种类恰好 L1–L6，现在多了 L7（钻石升级的插画在 W8）；720p 的 `PLAY_V24_SC16_SE04_*`（六套风格）新局面板第五档“终关目标”的数字画出框（W7d）。失败信息与 W7c 记录的相同。

## 6 给 W7d、W8 的提醒

- W8：重复卡提醒的两档边框、角标与合成演出（替身飞行、金色闪框、说明条）都是代码画的固定几何，只用调色板；默认风格之外的观感（瑞士的 `Teal`、`Gold` 是红）在 W8 定。钻石升级的战利品插画仍缺（`PLAY_V17`、`PLAY_V23` 照旧失败）。
- W8：720p 带角标的货架卡插画很小（B-01）。
- W7d：调试工作区设星级之后，货架上的提醒按 `DuplicateCardView` 显示；调试对局不合成，提醒只有“已有 n 张”“已有钻石”。

## 7 没做的与风险

- 合成演出的替身用卡面的画法重画三张卡（不截图），大量卡时（构筑 10 张）只多画三张。
- 三行货品说明只在类别移到插画上方的布局里用（720p 两行商店）；三行商店（行高 103）照旧只在放得下时显示。

## 协调者复核（2026-12-18，提交到 `744b8fb8a`）

结论：**W7b 验收通过**（协调者复核）。提醒的观感、720p 货架卡的排法（B-01）与文字在 CP1 由用户定。

- **范围**：22 个文件都在任务书的可写路径里；没有动 `Core/**`、配置、卡面目录与 `Runtime/Verification/**`；W7c 的截图被受影响用例重写后已还原，工作树干净。
- **读过的**：`ShopLootView116.cs` 的提醒档位与角标（只看 `DuplicateCardView` 的字段）、合成预览（附魔、折现、成长读数取自 `mergePreview`，钻石读数走 W7c 的规则入口；栏位用规则函数 `OrdinaryUsed` 对预览给出的合成后卡牌列求值）、各条文字。
- **报告核对**：本包 9 个用例两档 9 / 9（`nunit-20261218-173026.xml`、`-173333.xml`）；受影响的 262 项 1080p 过 256（`-162715.xml`）、720p 过 250（`-170212.xml`），失败的只有已知的 `PLAY_V17`、`PLAY_V23`（L7 插画，W8）与 720p 的 `PLAY_V24_SC16_SE04_*`（新局面板，W7d）；EditMode 全量 9,349 项只有已知 2 项失败（`-172112.xml`）。协调者在 `744b8fb8a` 上重跑三个宿主：5,454 / 770 / 2,993 全过；术语检查仍只有 `GameApp.V05.cs` 那一条（行号随本包的改动后移）。
- **截图**：协调者看了 1080p 与 720p 的货架提醒、合成悬停、钻石升级选卡、合成演出中间帧。三档提醒看得清，“购买即合成钻石”的卡在栏位已满时仍可买；选卡里一星与钻石并排，唯一卡也在。
- **§4 的读法**：全部采纳。B-01（720p 带角标的货架卡插画缩得很小）暂按现做法，CP1 时请用户在“角标单独一行（现做法）”“角标压在插画角上”“货架卡加高”里选。B-04、B-05 用规则函数求合成后的栏位数，可以接受；会话以后若在 `MergePreview` 里给出这个数，界面改读它。