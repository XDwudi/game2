# V1.1.6 M1B 说明：自动合成、重复卡提醒的数据、会话一侧的钻石效果

任务书：[briefs/M1B_MERGE_SESSION.md](briefs/M1B_MERGE_SESSION.md)。规则依据：[RULES_DELTA.md](RULES_DELTA.md) §3、2.6-d、§8、12-c。改动过的既有断言列在 [TEST_CHANGES.md](TEST_CHANGES.md) §4 的 M1B-1 一节。§1–§6 是 **M1B-1**；**M1B-2**（21 张卡在会话一侧的钻石效果、钻石回收大王的 3 金币、两处显示修正）在 §7–§13，它改动的既有断言列在 TEST_CHANGES §4 的 M1B-2 一节。

## 1 M1B-1 的提交

| 提交 | 内容 |
| --- | --- |
| `7a20ed2ef` | 合成的纯规则函数、会话里统一的“给卡”入口与自动合成、存档不变量、合成当店的回收价上限、重复卡提醒的数据；样例 `mergeResult` 12 条与 `sellPrice` 的 SP-16、SP-17（含 `mergedPartPrices`）接入对拍；规则与会话的新测试 |
| `27ed8bb91` | 两个补充用例（百变模仿在合成后的重新绑定、上限在合成时定下）；一处文档注释的位置 |
| 之后一个提交 | 本文与 TEST_CHANGES §4（只有文档） |

## 2 做法

- **纯规则（`ControllerRules`）**：`MergeCopies`（卡牌列里某张卡活着的一星副本，唯一卡恒为空）、`WouldMerge`、`Merge`（由三张卡按卡牌列顺序算出结果，不改动它们）、`ApplyMerge`（把结果写到留下的那张卡上）。结果是 `MergeResult`：留下谁、移除谁、留下的附魔及各自来自哪张卡、折现的附魔与金币、已成长值与追赶值各取自谁、卖价加成与基金之和、养成计数的最大值、其余状态来自谁。昙花一现把已过关数记在 `growth` 里，取最小；其余卡取最大；相同时取最靠左的。
- **统一入口（`GameSession.GrantController`）**：货架购买、领取首领奖励里的卡、滥竽充数三处都经它把卡放到卡牌列最右；在商店里顺带登记“本店取得”与实付价；正式对局随后调用合成检查，调试对局不检查（3-i）；最后调用 `SyncDiamondLoot`。会话代码里只剩这一处 `controllers.Add`。
- **合成（`GameSession.MergeCopies`）**：同名一星非唯一卡满 3 张时在同一条命令里合成：留下的卡原位、实例编号不变、星级 2；另外两张移出卡牌列；折现金币入账；不抽随机数。回执的效果记录依次是：
  - `ControllersMerged`：`sourceId` 是卡的编号，`detail` 是“留下:移除:移除”，`oldValue` 是留下那张在卡牌列里的位置（从 0 起），`newValue` 是合成后的卡牌数。
  - `MergeEnchantmentKept`（留在钻石卡上的每个附魔一条）：`sourceId` 是附魔，`detail` 是它来自的卡。
  - `MergeEnchantmentCashed`（每个被舍去的重复附魔一条）：`sourceId` 是附魔，`detail` 是它原来所在的卡，`newValue` 是折现的金币。
  - `MergeStateTaken` 六条，`sourceId` 依次是 `growth`、`growthCatchup`、`saleBonus`、`fund`、`cultivation`、`other`：`detail` 是取用的那张卡（三项合并的写留下的卡），`newValue` 是钻石卡上的值（`other` 为 0）。
- **3-f**：`ValidatePurchase` 里，会立刻合成的卡不查栏位与 10 张上限；金币、附魔合法性、唯一卡等其余检查不变。`PurchaseError` 走同一个函数，所以界面问到的结果一致。
- **存档不变量**：正式对局里同名的活着的一星非唯一卡不到 3 张（`SameNameCopiesRejected`）。“主线里一星卡至多 1 个附魔、钻石卡至多 3 个”是 M1A 加的，没有动。
- **合成当店的上限**：`ShopState.mergedSaleCaps` 记每张本店合成、仍持有的钻石卡的上限，值是合成前一刻三张各自回收价之和（各自含“本店取得不按全价”“不高于实付价”）。钻石卡沿用留下那张的 `acquiredControllerIds` 与 `paidControllerPrices` 记录，另外两张的记录删除。卖出时记录一并删除；离店后商店状态整体丢弃，上限随之消失。回收价统一由 `ControllerRules.ShopSalePrice` 算（一般价 → 实付价封顶 → 合成上限封顶），会话的 `SalePrice` 只负责查三项记录。存档校验：列表不为空引用、条目不重复、每条指向一张持有的非唯一钻石卡、数值不为负。新字段进状态散列（散列按字段反射计算）。
- **购买回执的校验**：`ValidatePaidPrices` 原来核对“剩余金币 = 原有 − 价格 + 折现奖励”，现在把合成折现的金币（`MergeEnchantmentCashed`）一并算进去。
- **重复卡提醒（§8）**：`DuplicateCardViews()`、`DuplicateCardViewsIn(view)`、`DuplicateCardViewOf(offerId)` 给出 `DuplicateCardView`：`ownedOneStar`、`ownsDiamond`、`wouldMerge`、`mergePreview`。每次都从当前状态现算，所以买、卖、领奖之后自然跟着变。`mergePreview`：留下的实例与位置、移除的两个实例（另一张持有的、货架或奖励上的这一张）、留下的附魔、折现明细与金币、取用的已成长值与追赶值及其来源、钻石读数（成长卡与昙花一现才有，`hasReading`）、合成后的卡牌数。预览与实际合成用同一个 `ControllerRules.Merge`。
- 钻石读数由新的 `ControllerRules.TryGrowthReading` 给出：非唯一成长卡是 `GrowthReading`（2.3-b），昙花一现是钻石参数下的“起始 − 已过关数 × 每关衰减”（2.3-c）。

## 3 黄金样例对拍

- `functions.mergeResult` 12 条（MG-01 至 MG-12）全部字段、`sellPrice` 的 SP-16 与 SP-17（含新比对的 `mergedPartPrices`）：**0 处不一致**，第一次运行即如此，没有需要裁定的歧义。`sellPrice` 其余 19 条在加上 `mergedPartPrices`（为空）之后仍然一致。
- `mergeResult` 的 `readings`（钻石读数、三张合计，各有不减半与减半两个数）也在比对之内：游戏一侧用 `TryGrowthReading` 分别读合成后的钻石卡与三张一星卡。
- M1B-1 结束时仍未对拍的：`sellPrice` 的 `extraGold`（2.6-e），`grantCount`、`mercenaryDice`、`giftOffer`、`freeUnlocksPerHand`（这五项 M1B-2 已接入，见 §9），`endlessTargets`（M3）。
- 会话测试另把 SP-16、SP-17 两个场景经真实的购买、合成、卖出走了一遍，数值与向量相同。
- 独立性：没有打开 `tools/v116_golden.py`。有一次在仓库里按关键字（`mergeResult` 等）检索 `*.cs` 与 `*.py` 时，结果里带出了这个文件的 20 来行：一行函数分派表、一行输入字段名、一行编号前缀、一行标签清单，其余是 `mergeResult` 各向量的中文描述（与样例文件里的 `description` 相同）；没有计算逻辑。这发生在合成实现写完之后、第一次对拍之前；之后的检索都排除了 `tools/`。

## 4 规则细则没有逐字写到、由我取了读法的地方（请协调者过目）

| 编号 | 问题 | 采用的读法 | 影响 |
| --- | --- | --- | --- |
| M-01 | 2.6-d 的“合成前三张各自回收价之和”是合成那一刻定下，还是卖出时按当时的持有重新算 | 合成那一刻定下（“合成前”修饰的是回收价）；存一个数 | 只有合成之后、同一家店里回收大王的有无发生变化时两种读法才不同：先合成再买回收大王，上限仍是不带全价的和；带着回收大王合成后卖掉回收大王，上限仍是带全价的和（钻石自己的半价更低，实际取半价）。两种读法下买进再卖出都不赚。样例只有一个时点，两种读法都与它一致。由 `V116_TheCapIsWhatThePartsWereWorthWhenTheyMerged` 钉住，要改读法改这一个用例与 `MergeCopies` 里取上限的一行 |
| M-02 | 留下的那张卡本身是本店买的：钻石卡既有它的实付价记录（3-k），又有合成上限（2.6-d） | 两个上限都生效，取小的 | 三张都在同一家店里买（砍价后各 2 金币）：三张分开卖共 3，钻石卡只能卖 2（留下那张的实付价）。条文是“不高于”，没有保证等于三张之和 |
| M-03 | 第三张是飘忽不定时，获得它要抽的当前颜色还抽不抽 | 照“获得卡牌”的现行规则抽（效果随机流 1 次），然后合成取最靠左那张的颜色 | 3-g “合成不消耗随机数”指合成本身；获得卡的抽取是先发生的另一件事。别的卡买第三张时整条命令不抽随机数 |
| M-04 | 调试对局里 `wouldMerge` | 恒为假（调试对局不合成），`ownedOneStar` 照实数（可以大于 2） | 8-c 的“是否立刻合成” |
| M-05 | 已领完的奖励组里没被选的卡、已售出的货架卡 | `DuplicateCardViews` 列出所有未售出的卡（含已关闭奖励组里的，界面本来就不让选）；已售出的不列，但 `DuplicateCardViewOf` 仍可查到它的持有数 | 只影响界面取数的范围 |
| M-06 | `mergePreview` 的“钻石读数”对哪些卡给 | 非唯一成长卡与昙花一现；单位与这张卡的成长读数相同（百分之一或整数基础分） | 其余卡 `hasReading` 为假 |

## 5 运行结果（本机，2026-12-13）

| 验收项 | 命令 | 结果 |
| --- | --- | --- |
| M1B1-1 配置与生成器 | `python tools/v116_config.py --check` | 一致 |
| M1B1-1 规则宿主 | `RulesNUnitValidation.csproj`（提交 `27ed8bb91`） | 5,279 / 5,279（基线 5,262，+17） |
| M1B1-1 会话宿主 | `SessionValidation.csproj`（同上） | 709 / 709（基线 682，+27） |
| M1B1-1 表现宿主 | `PresentationValidation.csproj`（同上） | 2,914 / 2,914 |
| M1B1-1 Python | `python -m unittest tests.test_v116_golden tests.test_v116_config` | 15 项全过。本段没有改任何 Python 文件；全套没有跑（约 47 分钟，任务书要求不跑），已知的 5 处 `tests/test_v21_title_chars.py` 失败与本段无关 |
| M1B1-2 会话用例 | `Session/V116MergeSessionTests` | 27 项全过；逐项对应见 TEST_CHANGES §4 |
| M1B1-3 样例对拍 | 规则宿主里的 `GOLD113-FN-MG-01…12`、`GOLD113-FN-SP-16`、`-SP-17` | 0 处不一致 |
| M1B1-4 Unity EditMode | `Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode` | 提交 `27ed8bb91`：9,034 项，9,032 通过，2 失败；报告 `evidence/v115/unity/nunit-20261213-110923.xml`（未入库）。两处失败都是 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization`（比对未入库的构建身份文件，M1A_NOTES §5，与本段无关）；没有新增失败。此前在 `7a20ed2ef` 上跑过一次：9,032 项，9,030 通过，同样 2 处失败（`nunit-20261213-104927.xml`）。基线 8,990，+44（规则 17、会话 27） |

另做了一轮变异检查（临时改代码、跑会话宿主、再改回，没有提交）：不记合成上限 → 7 项失败；去掉 3-f 的豁免 → 2 项；追赶值改成跟着已成长值最大的那张取 → 2 项；去掉“至多两张”的校验 → 1 项。失败的都是 `V116MergeSessionTests` 里对应的用例。

## 6 留给后面的事

- **M1B-2**（下面三条已在 M1B-2 做完，见 §7–§8）：
  - `sellPrice` 的 `extraGold`：`ControllerRules.ShopSalePrice` 只算卖价；3 金币要在 `GameSession.Sell` 里另记一笔。“不是在当前这家店里取得的卡”按 `acquiredControllerIds` 判断，本店合成的钻石卡沿用留下那张的记录（SP-17：留下的是旧卡，所以另给 3）。
  - 滥竽充数的钻石（送出多张）继续走 `GrantController`；它不送已持有的卡，所以仍不会触发合成，但入口是统一的。
  - `GameSession.Shop.cs` 的 `BargainDelta`、`GenerateShop` 里礼物组的 `giftPicks * sources` 等仍是“来源个数 × 一星参数”，M1A_NOTES §7 的清单没有变。
- **界面（W7）**：
  - 货架与奖励面板要读 `DuplicateCardViews`；合成的回执效果（`ControllersMerged` 等）还没有任何表现。
  - 界面有三处自己数栏位与张数（8-e 要求界面不自己数），在会合成的购买上会给出错的信息：`UI/GameApp.Shop14.cs` 的 `ShopAvailability14`（先于 `PurchaseError` 自己判断“卡牌已满 / 卡牌栏位已满”，栏位满或 10 张满时会把第三张标成买不了，与 3-f 不符）；同文件货架标题旁“先卖出一张再买”的提示；`UI/GameApp.V05.cs` 第 186–194 行的“买下后：卡牌栏位 x → y · 共 n 张”“已有 n 张同名卡牌；买下后共 n+1 张，每张各自生效”（没有算合成）。本包按任务书没有动界面；会话一侧接受这笔购买，`PurchaseError` 返回空。
  - 已售出的卡牌报价仍带着它当时的实例数据；合成后这个实例已不在卡牌列里（界面现在没有按它查卡牌列的地方）。
- **PlayMode**：没有跑。正式对局里买到第三张同名一星卡的 PlayMode 用例现在会合成；会话宿主与 EditMode 里没有这样的既有用例。
- **模拟器（W5）**：`tools/balance_sim` 的副本没有合成，按任务书没有动。
- 存档结构仍是 12；`ShopState.mergedSaleCaps` 是新增字段，p1.1.6 还没有发布过，没有兼容问题。

## 7 M1B-2 的提交

| 提交 | 内容 |
| --- | --- |
| `92e063916` | 先于任何规则改动：三局不含钻石的脚本对局（把 21 张卡作为一星卡持有）及其摘要，在 `4fb4c2302` 的规则代码上录得并钉住（其间协调者的 `5cf67f382` 只加了一份文档） |
| `a40e507b9` | `ControllerRules` 里会话一侧卡牌的统一读数入口；会话按星级读 C05、C52、C95、C96、C97、C98、C99、C110、C112、C114、C115、C116、C120、C121、C133、C136；样例 `grantCount`、`mercenaryDice`、`giftOffer`、`freeUnlocksPerHand` 与 `sellPrice.extraGold` 接入对拍；逐卡的会话测试 |
| `667b6ef80` | C131（已用次数进卡牌状态）、C154（每手的免费撤回次数）、C111 / C113（候选数与可领数）、C140（另给的 3 金币）及其测试 |
| `5b6bc9edc` | 两处显示修正（计分说明的红组备注、界面的骰面概率）；纯函数的规则测试；滥竽充数、杂货郎的抽取重放 |
| 之后一个提交 | 本文与 TEST_CHANGES §4（只有文档） |

## 8 M1B-2 的做法

- **一个读数入口**：`ControllerRules.SessionAmount(cfg, source)` 给出一个来源按它读的星级给的量（再来三次的次数、成长基金每关的基金、各张金币卡的金币、砍价的价格变化、百宝袋 / 滥竽充数 / 点化 / 招兵买马的个数、无心插柳 / 拔苗助长 / 大事化小的遍数、替罪羊的次数、雇佣兵的骰数），`SessionSum` 是同一张卡各来源之和。星级取自 `AbilitySource.star`，所以百变模仿照 2.5 读（一星模仿读一星，全钻石的模仿链读目标的星级），失效的卡没有来源。只有钻石才有的四个参数（`cardsPerStage`、`passes`、`uses`）对一星来源读作 1（卡面的“一张”“一遍”“一次”，W4 读法 G-07）。会话里原来“来源个数 × 一星参数”的地方都改成读这个入口；另有 `BountyGold`（赏金猎人的首领与高压两项）、`FreeUnlocksPerHand`、`TemporaryDiceCap`、`MercenaryRoom`、`GiftOffer`、`RecycleBonus`、`ScapegoatUses`、`GrantedWithin`。样例对拍与会话读的是同一批函数。
- **逐卡**：
  - C05：每个来源每手仍只触发一次，给它自己星级的次数（一星 3、钻石 12；钻石加一星 15）。
  - C52：每个发出 C52 来源的卡（含模仿）在过关时给自己的基金加上这个来源星级的量（3 或 12）；基金仍是 3 的倍数。
  - C95、C96、C97、C99、C133、C98：逐来源相加。以战养战每关 2 次不变；砍价后的最低价 1 不变。
  - C110：逐个发放，每个 1 张随机数票，道具栏满即停（不为放不下的道具抽票）。
  - C136：钻石来源 4 颗；临时骰上限在持有活着的钻石雇佣兵时是它的 `temporaryDiceCap`（4），否则仍是 3；骰子总数 10 不变。上限同样用于临时骰子道具 I02 与存档校验。调试对局照旧只看调试的骰子总数上限。
  - C112：钻石来源至多 4 张，逐张发放，每张在轮到它时重新列候选（不含已持有的，包括刚发的）、检查栏位与 10 张上限、抽 1 张票；有一张发不出就停。
  - C114：钻石来源连做 4 次，每次按当时没有附魔的其他卡重新抽（目标 1 张票、附魔 1 张票）；没有对象即停。
  - C115：钻石来源连做 4 遍；每遍 3 个互不相同的面，下一遍从全部面重新开始。
  - C116：钻石来源 4 颗，永久骰到 8 颗即停。
  - C120、C121：钻石来源连做 4 遍，每遍按当时的骰面重新挑；拔苗助长的全部来源、全部遍数先于大事化小。
  - C131：最左边的一张替罪羊出手（不分星级，模仿不算）。钻石可用 4 次，已用次数记在 `ControllerDynamicState.scapegoatUses`（1–3），第 4 次用完后移除；一星用一次即移除，回执与以前逐字相同。留下来的那一次在原有的 `ModifierNullified` 之后多一条 `ScapegoatKept`（`detail` 是这张卡，`oldValue` 是已用次数，`newValue` 是剩余次数）。`StageEntryView.scapegoatUsesLeft` 给界面：出手之后还剩几次（0 表示这一关用完自毁）。
  - C154：每手的免费撤回次数是有效来源里最大的一个（一星 1、钻石 2）。`HandState.unlockCardUsed` 的含义不变（第一次已用），新增 `unlockCardExtraUses` 记之后用掉的次数；`UnlockView` 多了 `freeUnlocksPerHand`、`freeUnlocksLeft`。
  - C111、C113：候选数取各来源 `giftChoices` 的最大值，每个候选 1 张票；可领数是各来源 `giftPicks` 之和，不超过候选数。道具栏空位仍在领取时检查。
  - C140：卖卡时，被卖的卡之外的每个钻石回收大王来源各给 3 金币，单独入账（`Sold` 记的卖价不含它，每个来源一条 `RecycleBonus`，`detail` 是“付钱的卡:被卖的卡”）；本店取得的卡不给。界面可用 `GetControllerSaleBonus` / `ControllerSaleBonusIn` 问到这笔钱。
- **存档与调试场景**：新增三个字段——卡牌状态 `scapegoatUses`、手牌状态 `unlockCardExtraUses`、调试场景 `unlockCardExtraUses`。克隆、状态散列（按字段反射）、调试场景的导出与应用、货架报价的空状态检查都已跟上。校验：`scapegoatUses` 只能在替罪羊上非零，且小于它这个星级的可用次数（调试对局也一样）；免费撤回的已用次数不超过当手的次数，“之后的次数”只在第一次已用时才可以非零；临时骰数不超过当前的上限。
- **两处显示修正**：
  - 计分说明红组一行的备注：钻石红运当头的那 1 颗记成 `C25:1`，其余（锦上添红各来源里最大的加数）仍是 `C146:n`；一星的备注不变。界面现有的备注写法会把它显示成“红运当头 +1 颗”，不用改界面。
  - `UI/GameApp.V05.cs` 的 `FaceProbability`：改为 `BuildUnitsForBias(…, NetBiasPoints(Config, ViewSources))`，与会话掷骰用同一个算法。这是本包唯一一处界面改动；只经过编译与 EditMode，没有在画面上看过。

## 9 一星行为不变的证明

- 状态散列按字段反射计算，本段按规则细则 12-c 加了状态字段，所以**同一状态的散列值必然与改动前不同**，没法直接比散列。改用下面的办法。
- `V116DiamondSessionTests.V116_ARunWithoutDiamondsLeavesTheReceiptsAndStatesItLeftBeforeTheSessionSideDiamonds`：三局正式对局（种子 11、12、13，各 9 关 8 家店），按固定脚本操作，分别持有 C131、C136、C110、C05、C154、C97、C41（模仿 C52）、C52；C95、C96、C99、C133、C98、C140、C111、C113；C112、C114、C115、C116、C120、C121，全部一星。每条命令之后把回执（金币、阶段、得分、四个随机流的每一条随机记录及其前后状态与范围、每一条效果记录、结算明细）和状态（随机流、序号、卡牌及其动态状态与回收价、道具、骰面、手牌、货架报价与价格、赠礼组、本店记录）写成文本，三份文本的 SHA-256 在提交 `92e063916`（规则代码与 `4fb4c2302` 相同）上录得并钉在测试里。之后每个提交三份摘要都没有变。文本不含本段新增的字段，所以前后可比。脚本确实触发了这些卡：测试另外断言文本里出现了每张卡的效果或随机记录（C95、C96、C98、C133 体现在结算明细、利息上限与价格里）。
- 既有的一星用例全部原样通过（没有改任何断言）：`V10_TheScapegoatDestroysItselfAndLiftsTheModifierBeforeItApplies`、`V10R_TheScapegoatNextToTheAltarActsAndAMimicOfTheScapegoatDoesNothing`、`V10_GiftControllersAddAFreeGroupToEveryShopAndAMimicAddsAPick`、`V10_TheRecyclerSellsAtTheFullListPrice`、`V10R_TheRecyclerPaysFullPriceOnlyForControllersThatWereNotAcquiredInThisShop`、`V11_ThreeOrMoreBargainersCanNoLongerBuyAndResellAtAProfitInTheSameShop`、`V11_TheRecyclerKeepsHalfPriceForCardsBoughtHereAndTheCapAppliesOnTop`、`V111_C120ThenC121EachSourceInOrderAndAFaceAtItsLimitIsSkipped`、`V111_C115DrawsAFaceThenOneOfItsLegalUpgradesThreeTimes`、`V09_StageClearGrowsC58C59PaysC95WidensInterestWithC96AndRaisesResaleWithC99`、`V09_C97PaysWhenOneSubmissionReachesHalfTheTargetAtMostTwiceAStage`、`V09_C98LowersControllerAndDieUpgradePricesPerSourceWithAFloorOfOne`、`FLOW_C12_TemporaryLimitIsSimultaneousNotHistorical`、`V112GoldenUnlockTests`（钥匙串与回心转意的 13 组向量）、`V116_AMergeLeavesEveryStreamWhereItWasAndTheRunReplaysToTheSameStates`。

## 10 M1B-2 的黄金样例对拍

- `functions.grantCount` 45 条、`mercenaryDice` 6 条、`giftOffer` 7 条、`freeUnlocksPerHand` 7 条，`sellPrice` 21 条的 `extraGold`：**0 处不一致**，第一次运行即如此；没有改样例文件，没有需要裁定的歧义。
- 样例里的 `room`（道具栏空位、永久骰余量、可附魔的卡数、价格的余量）在游戏一侧是 `ControllerRules.GrantedWithin`：雇佣兵的会话代码直接用它；百宝袋、招兵买马、点化、滥竽充数在会话里是“逐个发放、放不下即停”的循环，砍价是 `max(1, 标价 + 变化)`，与它等价，另由会话测试实跑这些场景里正式对局摆得出的那一半（钻石的 GC-34、GC-36、GC-38、GC-40、GC-42、GC-44，GO-01 至 GO-04、GO-06、GO-07，MD-01、MD-02、MD-06，FU-02 至 FU-07，SP-11、SP-13、SP-14、SP-15、SP-17 至 SP-20）；“三张一星”的那一半只有调试对局摆得出，由函数向量比对。
- 独立性：没有打开 `tools/v116_golden.py`；本段的检索都限定在 `DicePrototype/Assets/Game/**` 与 `docs/**`，没有带出它的内容。`tests.test_v116_golden` 只是运行。

## 11 M1B-2 里由我取了读法的地方（请协调者过目）

| 编号 | 问题 | 采用的读法 | 影响 |
| --- | --- | --- | --- |
| N-01 | “持有钻石雇佣兵时临时骰上限按 4 颗算”：按持有的卡还是按有效的来源 | 按持有的活着的钻石卡（`TemporaryDiceCap`）。被缴械抽中的那一手上限仍是 4 | 按来源算的话，钻石雇佣兵带来 4 颗临时骰之后某一手被缴械，存档校验会判这 4 颗骰非法。模仿读钻石时旁边必有真的钻石卡，两种读法无差别 |
| N-02 | 临时骰子道具 I02 的上限跟不跟着变 | 跟着变（同一个上限），拒绝时的提示写当时的上限 | 钻石雇佣兵因骰子总数只带来 2–3 颗时，I02 还能补到 4 颗 |
| N-03 | 钻石与一星雇佣兵同时持有 | 各来源从左到右依次加骰，各自受当时的余量限制：钻石在左时一星加不上（要 5 颗给 4 颗） | 只影响回执里每颗骰记在谁名下 |
| N-04 | 回收大王的 3 金币由谁给 | “被卖的卡之外的每个 C140 来源”，按卖出前一刻的来源算（与 G-10“卖它自己时它仍被持有”同一时点）。钻石模仿复制钻石回收大王时模仿也给 3；卖掉那张钻石回收大王本身时，它左边的钻石模仿仍给 3；一星模仿读一星，不给 | 只在同时持有钻石百变模仿与钻石回收大王时不同。若要“卖回收大王自己时连它的模仿也不给”，改 `RecycleBonusSources` 里的一个条件 |
| N-05 | 本店合成的钻石卡有没有这 3 金币 | 看留下那张卡的“本店取得”记录（3-k）：留下的是旧卡就给（与 SP-17 一致），三张都是本店买的就不给 | 买第三张再卖钻石仍不赚：SP-17 的场景里 −3 + 7 + 3 = 7，低于直接卖两张旧卡的 12 |
| N-06 | 钻石替罪羊留下时回执怎么写 | 原有的 `ModifierNullified` 不变，之后加一条 `ScapegoatKept`；第 4 次与一星的那一次回执相同 | 一星回执逐字不变；界面要显示“还剩几次”读 `ScapegoatKept.newValue` 或 `StageEntryView.scapegoatUsesLeft` |
| N-07 | 替罪羊已用次数的存档校验 | 只能在 C131 上非零，且小于这个星级的可用次数（一星恒为 0，钻石 0–3）；调试对局同样检查 | 调试工作区不能摆出“用过 1 次的一星替罪羊” |
| N-08 | 钻石与一星回心转意同时持有时，每次撤回记在谁名下 | 最左边、自己的次数还没被用完的那个来源：第一次记最左的，第二次记钻石 | 只影响回执的 `detail` 与界面上高亮哪张卡 |
| N-09 | 钻石回心转意被缴械抽中 | 没有来源，按其余来源算（FU-07）；一手之内卡牌不会变化，所以次数不会在手牌中途下降 | — |
| N-10 | 杂货郎的“受道具栏空位限制” | 赠礼组的可领数不扣道具栏空位（仍是 4），空位在每次领取时检查；空 2 格时领 2 个后第 3 个被拒 | 与现行一星做法相同；`giftOffer` 向量的 `room` 在对拍里按“放得下几个”计 |
| N-11 | 成长基金与模仿 | 模仿自己的基金按它这个来源读的星级涨：一星模仿复制钻石基金 +3，钻石模仿复制钻石基金 +12 | 2.5-a、2.5-b 的直接推论 |
| N-12 | 无心插柳某一遍没有可改的面 | 只结束这一遍，下一遍重新列候选 | 实际上各遍的结果相同（面的合法性不会因为空过一遍而变） |
| N-13 | 钻石点化与一星点化同时持有 | 钻石的 4 次可以给到那张一星点化（它是“其他卡”）；“不给自己”指这个来源自己的卡 | 与“三张点化可以互相附魔”（7-e）一致 |
| N-14 | `grantCount` 里赏金猎人只有一个数 | 对拍首领关金币一项（G-07）；高压一项由规则测试与会话测试另测 | — |

## 12 M1B-2 的运行结果（本机，2026-12-13）

| 验收项 | 命令 | 结果 |
| --- | --- | --- |
| 配置与生成器 | `python tools/v116_config.py --check` | 一致 |
| 规则宿主 | `RulesNUnitValidation.csproj`（提交 `5b6bc9edc`） | 5,346 / 5,346（基线 5,279，+67：函数向量 65、规则测试 2） |
| 会话宿主 | `SessionValidation.csproj`（同上） | 732 / 732（基线 709，+23） |
| 表现宿主 | `PresentationValidation.csproj`（同上） | 2,914 / 2,914 |
| Python | `python -m unittest tests.test_v116_golden tests.test_v116_config` | 15 项全过。本段没有改 Python 文件；全套没有跑（约 47 分钟，任务书要求不跑） |
| 样例对拍 | 规则宿主里的 `GOLD113-FN-GC-01…45`、`-MD-01…06`、`-GO-01…07`、`-FU-01…07`、`-SP-01…21` | 0 处不一致 |
| Unity EditMode | `Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode` | 提交 `5b6bc9edc` 的代码：9,124 项，9,122 通过，2 失败；报告 `evidence/v115/unity/nunit-20261213-120916.xml`（未入库）。两处失败都是 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization`（比对未入库的 p1.1.5 构建身份文件，M1A_NOTES §5，与本段无关）；没有新增失败。基线 9,034，+90（函数向量 65、规则测试 2、会话测试 23）。界面那一行改动随这次批处理编译通过 |

变异检查（临时改代码、跑会话宿主、再改回，没有提交）：回心转意的次数改成各来源相加、临时骰上限恒为 4、回收大王卖自己也给 3 金币、无心插柳各遍共用一份“已选的面”——四处一起改，6 项失败（`V116DiamondSessionTests` 的回心转意两项、回收大王、无心插柳、雇佣兵，以及既有的 `FLOW_C12_TemporaryLimitIsSimultaneousNotHistorical`）。

## 13 M1B-2 之后留给后面的事

- **界面（W7）**，都只影响显示，会话一侧已经按规则执行：
  - 卡牌详情与商店里的“卖出 +N 金币”只读 `GetControllerSalePrice`，持有钻石回收大王时实际到账多 3；要加上 `GetControllerSaleBonus`。`RecycleBonus`、`ScapegoatKept` 两种新效果没有任何表现与文字。
  - `UI/GameApp.SettlementReceipt15.cs` 第 88 行把成长基金写死成“卖价 +3”，钻石是 +12（`UI/GameApp.Modals.cs` 第 507 行是按前后差算的，没有问题）。
  - `UI/GameApp.Shop.cs` 第 95 行自己判断临时骰子道具能不能用，用的是配置的 3 颗；持有钻石雇佣兵且只有 3 颗临时骰时界面会说不能用，会话其实允许。
  - `UI/GameApp.Interact111.cs` 里几句回心转意的文字写的是“每手 1 次”“本手的免费次数已用”；钻石每手 2 次，剩余次数在 `UnlockView.freeUnlocksLeft`。
  - 关卡预览要显示钻石替罪羊“还剩几次”读 `StageEntryView.scapegoatUsesLeft`。
  - 骰面概率那一行改动没有在画面上看过。
- **PlayMode**：没有跑。
- **模拟器（W5）**：`tools/balance_sim` 的副本没有这些钻石效果，按任务书没有动。
- **无尽（M3）**：点化在无尽里“同一张卡可以被抽到多次”要等 `EnchantRandomController` 支持多附魔；本段只把次数改成按星级读，循环本身已经是“每次按当时的对象重新抽”。
- `Core/Session/Validation~/NormalRunSearch.cs`（搜索正常对局路线的工具，不是规则）里有自己估算再来三次 +3、大数致胜概率的启发式，没有按星级改。
