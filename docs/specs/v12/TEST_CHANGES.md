# V1.2 测试改动表

规矩沿用前几版：不删失败的测试，不放宽阈值；改一条既有断言必须指到规则条目，改前改后都写在这里。规则依据是 [RULES_DELTA.md](RULES_DELTA.md)。编号从 T-201 开始。旧的黄金样例、旧录制和 `evidence/` 里的文件一个字节都没有改。

## 1 跟着规则改的既有断言（C#）

规则宿主改了 13 个文件，会话宿主改了 19 个文件。

| 编号 | 测试 | 改前 | 改后 | 依据 |
| --- | --- | --- | --- | --- |
| T-201 | 版本和存档结构：`V111ScoringTests`、`V112BossModifierTests`、`V116RulesTests`、`V06SessionTests`、`V111ShopTests`、`V116SessionTests`、`V117TraitSessionTests` | p1.1.7，结构 13；“太新”是 14，“较旧”是 12 | p1.2.0，结构 14；“太新”是 15，“较旧”是 13。多了三条：p1.1.7 的结构、规则号、存档都要被拒 | 1、8 |
| T-202 | `P116Recordings`（重放旧录制的帮手） | 把 p1.1.7 的状态还原成 p1.1.6 再比 | 把 p1.2.0 的状态还原再比：去掉 `itemsUsedUp`，补回两个已删的计分字段（都是 0），`inventoryCount` 减去本关用掉的件数。新增 `StateHash117`、`PutSets117`、`Changed`（23 张）、`HoldsAChangedCard`、`Before`。`SessionTestSupport.commandCounter` 改成子类可见。用到它的四个文件跟着改调用 | 1、7、8 |
| T-203 | 脚本整局的摘要：`V116DiamondSessionTests`、`V116EndlessMainLineTests`、`V116StartingSetSessionTests` | 整局摘要等于 V1.1.6 的旧值 | 有改动卡牌参与的整局换成新摘要，见 1.1；同时新增一条：这张卡出手之前的部分，仍等于旧值 | 2、3 |
| T-204 | 旧整局录制：`V116ReleaseTraceTests`、`V117ReleaseTraceTests` | 每一步都和录制相同 | 比到“第一次持有改动卡牌”那条命令为止，见 1.2。`V117ReleaseTraceTests` 在 p1.1.7 的骰组上重放，录制清单的配置摘要改成绑定 V1.1.9 发布时的那一个 | 2、3、4 |
| T-205 | `V09SessionTests`，红火成长 | 三处成长依次是 80、160、160；得分 10099、1335 | 成长按红组颗数多涨，三处依次是 120、240、240；得分 11162、1567 | 2-e |
| T-206 | `V09SessionTests`，越挫越勇 | 整手基础分 +30 | 正中间那颗 +10 | 3.1 |
| T-207 | `V10SessionTests`，稳稳乘数在成长卡左边 | 成长 {3, 3} | 成长 {3, 6} | 3.6 |
| T-208 | `V111StageTests`、`V117DiceSessionTests`，客串明星 | 从各种骰子都有的点数里抽；候选 6、8、8 个 | 从骰面最多的点数里抽；明星 4→3，候选 6、6、8 个 | 3.4 |
| T-209 | `V115ChainEventSessionTests`，水涨船高 | 买卡、过关等成长不算：0、0、0 | 25、50、50；测试改名 | 3.7 |
| T-210 | 阶梯骰组：`V116RulesTests`、`V116StartingSetRulesTests`、`V117DieKindTests`、`V116StartingSetSessionTests`、`V117TraitSessionTests` | 相邻两点的五颗骰子；栏位 4，最多 6；提交栏 5 | 1/6、2/3、2/3、4/5、4/5；栏位 2，最多 5；提交栏 6 | 4 |
| T-211 | 加到一颗骰子上的六张：`V05RulesTests`、`V111ScoringTests`、`V115BoundaryTests`、`V112BossModifierTests`、`V116RulesTests` | 记在整手加分里 | 记在那颗骰子上。例：对穿肠每颗的计分 20、20、16；首领 B39 的样例 36、6、11。每张卡现在的数字见 T-234 | 3.1 |
| T-212 | 多一个再计：`ControllerScoreTests`、`ScoreExplanationTests`、`V111ScoringTests`、`V117ScoreTests` | 小头大用 8；792；2000、2800；245；28、62；32、100 | 17；1584（多一行再计）；3200、4000；735；31、87；45、200。一条测试改名 | 3.2 |
| T-213 | 一条龙的长顺子：`V111ScoringTests`、`V117ScoreTests` | 4620、3780、7700、6160、10800 | 9240、7560、23100、18480、43200 | 2-a |
| T-214 | 旧黄金样例：`V113GoldenTests`、`V116RulesTests`、`V117GoldenTests`、`V117ReferenceTests`、`V117GoldenFunctionTests` | 旧样例逐例等于旧值 | 用到 23 张卡的 343 例换成重算值（272 例旧库、71 例 V1.1.7），重算值由独立参考给出，放在 `GoldenRescoredV12.json`；其余逐例仍等于旧值。客串明星的 SP-03、SP-04、SP-07 作废，候选变成 6 个 | 2、3；10 的 R-14 |
| T-234 | 校准后的 9 张卡（C06、C27、C50、C70、C76、C108、C137、C146、C57）：规则、会话、表现层和 PlayMode（`V10PlayModeTests`、`V114Cp1PairPlayModeTests`）里所有用到它们的手算值 | 方案的数字：每颗点数 +12、+10；末颗 +30；首颗点数 ×6、留池 ×9；正中 ×15；客串明星每颗 +2；锦上添红 ×1.5；红火每颗 +0.4 | 校准后的数字：+6、+4；+10；点数 ×2、留池 ×3；×5；+1；×1.3；+0.2。每个值都按规则重新手算，断言的种类和条数不变 | 2、3.1、3.4 的数值表；[CALIBRATION.md](CALIBRATION.md) |
| T-235 | 校准后的栏位：`V117TraitViewTests`、`V116NewRunViewTests`、`V116RulesTests`、`V117DieKindTests`、`V116StartingSetSessionTests`、`V117TraitSessionTests`、`P116Recordings`、PlayMode `V117NewRunPlayModeTests` | V1.1.9 的栏位：精兵 3→5、阶梯 4→6、成双 4→6、黄金 3→5、八面 3→4（阶梯在方案里先改成过 3→5） | 精兵 2→4、阶梯 2→5、成双 3→5、黄金 2→5、八面 2→4。旧录制仍在旧栏位上重放（`PutSets117`）。“换了骰组的存档要被拒”一例改用成双骰组：黄金现在先被栏位检查拒掉，测不到原来那一条。“上限低于开局要被拒”一例用八面骰组，上限从 2 改成 1，因为它的开局变成 2 | 4 的骰组表；[CALIBRATION.md](CALIBRATION.md) |
| T-236 | 校准后的商店名单：`test_v12_config` 的 `LISTS` 和最短长度，`v12_golden.py` 的骰组表和函数样例 | 精兵 6 张、八面 7 张；名单最少 5 张 | 按 RULES_DELTA 第 4 节的表；名单最少 4 张。**这是唯一一条放宽的断言。**下限 4 张是 7-b 写的，游戏的配置检查也按 4 张 | 4 的骰组表、7-b |

### 1.1 整局摘要（T-203）

每一局都新增“改动卡牌出手之前”的断言，等于 V1.1.6 录下的旧值。命令编号是这一局自己的行号。

| 整局 | 旧摘要 | 新摘要 | 从哪一行起不同 | 是哪张卡 |
| --- | --- | --- | --- | --- |
| economy | `7dc553f2…` | `7fe6a025…` | 3584 | 客串明星 |
| d1-won | `c388c12f…` | `f76d1492…` | 809 | 客串明星 |
| d3-eleven | `8b91ff4d…` | `cdaa276a…` | 4633 | 稳稳分数 |
| d5-won | `b0f79260…` | `6e0aab76…` | 422 | 越挫越勇 |
| 骰组测试 d1 | `2436808a…` | `0dcb70d2…` | 306 | 对穿肠 |
| 骰组测试 d5 | `7e09e8ce…` | `011d49b9…` | 649 | 越挫越勇 |
| 骰组测试 practice | `ca5cdcf2…` | 不变 | — | — |

完整的 64 位摘要写在测试里。骰组测试的后两局原来接着前一局的命令编号录，现在前一局变长了，所以从录制时的编号起跑（`From(304, …)`、`From(639, …)`）。

### 1.2 旧录制比到哪一步（T-204）

| 录制 | 比较的步数 / 全部步数 |
| --- | --- |
| V1.1.6 的八局 | 288/322、278/435、519/519、34/34、39/39、31/31、56/56、1/33 |
| V1.1.7 的九局 | 288、278、519、36、44、38、47、35、35 |

后面的步数由两处补上：594 个计分对拍例子覆盖全部 23 张改动卡；V1.2 自己的九局录像里，有 98 次提交时卡牌栏里带着改动卡，涉及 10 张（数字多多、泾渭分明、排头兵、客串明星、对穿肠、稳稳分数、红火、收藏家、红色共鸣、板凳深度），由 `V12ReleaseTraceTests.TheRunsScoreHandsWithTheChangedCards` 逐项核对。另外 13 张没有整局录像，只有对拍例子和单项测试。录像清单见 `evidence/v12/balance/`。

### 1.3 表现层（界面文字和得分回放）

| 编号 | 测试 | 改前 | 改后 | 依据 |
| --- | --- | --- | --- | --- |
| T-218 | `PresentationTests.FX03_ZeroAndFractionAreNonIdentityScoringSources`，千年老二（C49）遇到 5 点 | 25 | 50（这颗 5 点多计一次） | 3.2 |
| T-219 | `V116NewRunViewTests.W7D_1…`、`V116CardFaceViewTests.W7C_5…`、PlayMode `V117NewRunPlayModeTests.PLAY_V117_N1_TheCostsFit…` | 开局说明写到卡牌栏位为止；手册骰组行写特性和代价 | 开局说明多一段“提交栏 5 格”，阶梯是“提交栏 6 格，多 1 格”；手册的阶梯骰组行多“提交栏多 1 格”；手册起始骰组一节多商店偏向那一句 | 4、5、6-b |
| T-220 | `V117TraitViewTests`，阶梯骰组四处 | 栏位 4，最多 6；少 1 个卡牌栏位；骰面 1+2 2+3 3+4 4+5 5+6；触发用 1 2 3 4 5，不触发用 1 2 4 5 6 | 栏位 2，最多 5；栏位 2 个，最多 5 个；骰面 1+6 2+3 2+3 4+5 4+5；触发仍是 1 2 3 4 5，不触发用 1 2 2 4 5 | 4 |
| T-221 | `V116RandomReceiptTests.W9_Base_OneStarAndDiamond`，C27 和 C50 两行 | 记在整手加分里 | 移到新测试 `V12_AnAddThatLiesOnADieIsShownOnThatDie`：六张卡的加分逐颗显示，首领减半和复制都查 | 3.1 |
| T-222 | `V26ReleaseNavigationSmokePlayModeTests`（PlayMode） | 九条命令在 p1.1.7 上重放 | 同样九条命令在 p1.2.0 上重放 | 1 |

表现层宿主的工程多编译三个测试帮手文件（`V12GoldenTests`、`V117Hand`、`V117ReferenceTests`）。

## 2 跟着规则改的既有断言（Python）

| 编号 | 测试 | 改前 | 改后 | 依据 |
| --- | --- | --- | --- | --- |
| T-226 | `V09PersistenceTests.SAVE_V09_GrowthPool…`（只在 Unity 里跑） | 板凳深度的 45 分记在整手加分里 | 记在第一颗骰子上：两颗骰子的加分是 15、0（留池每颗 3 分，见 T-234） | 3.1 |
| T-227 | `V10PersistenceTests.SAVE_V11_SameNameCopies…`（只在 Unity 里跑） | 两张积少成多各长 3：13、3 | 第二张在稳稳乘数右边，长 6：13、6 | 3.6 |
| T-228 | `V117ReleaseTraceTests.ThePlayersReplayCodeAcceptsTheTrace`（9 条，只在 Unity 里跑） | 玩家程序里的重放代码接受 V1.1.9 的录制 | 同样的断言移到 `V12ReleaseTraceTests`，用 V1.2 的录制。重放代码只接受自己这一版规则的录制 | 1 |
| T-229 | PlayMode 三处：`V115DifficultyPlayModeTests`、`V15SettlementPlayModeTests`、`V117ReleaseReplaySmokePlayModeTests` | 打开 V1.1.9 的录制 | 打开 V1.2 的录制，断言不变 | 1 |
| T-230 | PlayMode `V09PlayModeTests.PLAY_V09_HandScreenShowsGrowth…` | 板凳深度的 45 分记在整手加分里 | 记在第一颗骰子上（5 颗留池骰 × 配置里的每颗分数），整手加分里没有它 | 3.1 |
| T-231 | PlayMode `V114Cp1PairPlayModeTests`，锦上添红的首句 | 有红组时，红组按多 1 颗算。 | 红组按多 1 颗算；有 6 颗以上时，得分 ×1.3。 | 2-d |
| T-232 | PlayMode `V117TraitPlayModeTests.TraitHands117`，阶梯骰组触发的一手（三处测试共用） | 骰面 1 1 1 1 1，旧骰子上是 1 2 3 4 5 | 骰面 1 1 4 1 4，新骰子上是 1 2 3 4 5 | 4 |
| T-233 | `V117DieKindTests`，能不能当骰组特性 | 没有查红火 | 加查一张，不可以：第 4 颗红骰起，它一次长的不是整步，存档检查不接受 | 2-e |
| T-215 | `test_v118_config`、`test_v118_rules` | 绑定正在用的两份配置 | 绑定 V1.1.9 发布的两份（写死 SHA-256）。同一批检查由新的 `test_v12_config` 在正在用的配置上再跑一遍 | 1 |
| T-216 | `test_v117_golden` | 参考读正在用的配置 | 读 p1.1.7 最后发布的那份；样例文件仍要求逐字节相同 | 1 |
| T-223 | `test_v119_delivery` | 和正在用的工程比对版本标识、构建名、玩家说明、配置 | 和 V1.1.9 发布的那个提交比对（`f186e30a`），断言不变。正在用的工程由新的 `test_v12_delivery` 检查 | 1 |
| T-224 | `test_v117_delivery`、`test_replay_v117`、`test_v118_delivery` | 读正在用的配置 | 读各自发布的那份配置，断言不变 | 1 |
| T-225 | `test_v116_balance_sim` | 模拟器绑定 p1.1.7 | 绑定 p1.2.0，可接受的来源多一个版本 | 1 |
| T-217 | `test_v117_player_texts`、`test_v118_replay` | 读正在用的配置 | 读 p1.1.7 最后发布的那份。V1.2 的玩家说明和录制由 V1.2 自己的测试检查 | 1 |

## 3 新增的测试

| 文件 | 内容 |
| --- | --- |
| `Rules/V12ScoreTests` | 23 张卡逐条规则，手算值，约 150 行 |
| `Rules/V12GoldenTests` | 独立参考的 594 例逐例比对；提交栏格数 30 例；重算样例的范围 |
| `Session/V12LinkSessionTests` | 联动卡在真实对局里：成长、客串明星、用掉的道具、存档 |
| `Session/V12SetSessionTests` | 六套骰组的商店偏向（主线和无尽）、阶梯骰组的提交栏 |
| `Session/V12GoldenFunctionTests` | 独立参考的 121 条函数样例。除了商店候选池，都在真实对局里走出来 |
| `tests/test_v12_config.py` | 正在用的配置等于生成器输出；除 23 张卡、骰组和版本号外没有别的差别；新文字里的数字由参数算出 |
| `tests/test_v12_golden.py` | 独立参考自己的检查 |
| `Session/V12ReleaseTraceTests`、`tests/test_v12_replay.py` | V1.2 的九局录制：每一步的状态都能重放，录制绑定正在用的配置 |
| `Info119Tests.V12_ANumberThatLiesOnDiceLooksLikeOne` | 加在一颗骰子上的数字，图标和颜色跟计分一致 |
| `tests/test_v12_delivery.py` | V1.2 的版本标识、构建名、玩家说明和发布流程 |
| PlayMode `V12PlayModeTests` | A10：23 张改动卡的一星和钻石卡面、阶梯骰组的 6 格提交栏，在六套风格里逐张查字是否完整、有没有出界和重叠，并各拍一张图 |

## 4 对拍结果（2026-12-31，校准后的数值）

- 独立参考只看规则文本写成，没有读游戏代码。
- 提交到仓库的 594 例：0 差异。
- 另外随机生成的 36,000 手：0 差异，满足 R-15（至少 30,000 手）。大批量文件不进仓库，SHA-256 是 `f135aa5e113286e4683a93665bdc3fc191dceb09cdeb35fa4041df9a80b429cd`。
- 校准前的数值在 2026-12-30 也对过一次，同样是 0 差异。
- 规则宿主 5,813/5,813，会话宿主 931/931（含读 V1.2 整局录像的 3 项），表现层宿主 3,037/3,037。
- 参考留下的 15 条读法全部和实现一致，已写进 RULES_DELTA 第 11 节。

PlayMode 的 `V12PlayModeTests` 在 1080p 和 720p 各通过 1/1，截图看过。冻结前在 1080p 跑过一遍全套：700 项过 699。没过的一项是开局说明的旧句子（T-219），改后两种窗口都过。冻结提交上的全套结果见 `evidence/v12/`。

## 5 最后复核留下的小事（下一版再改）

都不影响算分和存档，所以没有为它们重新冻结。来源是[最后复核](../../../evidence/v12/review/final.md)第三节。

- 无尽结束页最强一手是“豹子 五个相同”时，标题换行，末字和分数重叠。V1.1.8 起就有。分辨率检查没有拍到这种情况，改的时候要补一条测试。
- “稳稳乘数”的卡面没写例外；“百变模仿”复制出来的那份也不翻倍，文字里没写。
- “水涨船高”的卡面没列出改造骰面和升级牌型。
- “见好就收”“纹理大师”“泾渭分明”“背水一战”的新联动，和“红火”涨得更快的条件，在牌桌小卡面上看不到。
- “见好就收”的数字条很挤；“开门红”在 1280×720 的默认和三彩风格里断行不好看。
- 没开放的骰组是灰底灰字，对比偏低。以前就有。
- `V12GoldenTests`、`V117GoldenTests`、`V12LinkSessionTests` 里有几处注释的条数或说法是旧的。
