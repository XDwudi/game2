# W2T 做法记录：钻石卡文字

状态：**REVIEW**（2026-12-18，Opus 子代理；等协调者处理第 7 节第 1 条的黄金样例散列）。依据 [任务书](briefs/W2T_DIAMOND_TEXT.md)；开工提交 `cb6049aaa`，分支 `codex/v1.1.6`；数据、生成器、目录、测试与 CP1 表在提交 `47ab506f9`。给 CP1 看的表是 [DIAMOND_TEXT.md](DIAMOND_TEXT.md)（生成文件）。

## 1 产物

| 路径 | 内容 |
| --- | --- |
| `tools/v116_diamond_text.py` | 153 张卡的钻石文字（`faceValue`、`faceText`、`effect`、`tips`、`more`），句式例外 `PATTERN_EXCEPTIONS`、超长首句的替代写法 `LONG_EFFECT`、目录能承载的检查 `check()`、生成 DIAMOND_TEXT.md（`python tools/v116_diamond_text.py [--check]`） |
| `tools/v116_config.py` | 只改了生成目录的那段（和文件头的一行说明）：每张卡的行后面加 `diamond` 对象，先过 `check()`；`menuOnly` 不加 |
| `DicePrototype/Assets/Resources/Data/CardText114.json` | 由 `python tools/v116_config.py --activate` 写入。一星的字段与 `menuOnly` 和改动前逐项相同（脚本核对过，去掉 `diamond` 后与 HEAD 的目录完全相同） |
| `tests/test_v116_diamond_text.py` | 9 项：结构与生成器、`check()` 的拒绝、长度、术语规则、A/B/U 句式、A/B/U 数字、改写过的细则里的数、X 类、CP1 表是最新的 |
| `docs/specs/v116/DIAMOND_TEXT.md` | CP1 的 153 行表（按 U、A、B、X 排） |

`P0Config.json` 逐字节不变（SHA-256 `ab0cd976…` 改动前后相同，`git diff` 为空）。没有改既有测试，所以 TEST_CHANGES §4 没有加 W2T 一节。

## 2 数字怎么核对（W2T-2）

数字不从本包的数据或 DIAMOND_TABLE 取，测试从生效的 `P0Config.json` 重新算：

- 每张 A/B/U 卡由配置得到一组“一星值 → 钻石值”：`diamondParameters` 里每个在一星也有的数值参数（`…100` 除以 100）；非唯一成长卡的 `growthStart`、`growthEvent`、`cardChangeEvent` 乘 `growthReadingMultiplier100`（规则细则 2.3-b）；唯一成长卡的起始按 1 + 1.5 ×（g − 1）、每次的量 ×1.5（2.3-d）；按步累乘卡的 `stepNumerator / stepDenominator`；错乱乘积表的最低、最高格；利滚利的利息上限 = 本金 ÷ `interestDivisor`，再加基础上限 5。
- 一星细则里由参数算出的例子（数字多多 5 种点数、控制欲 7 张与 10 张、回旋镖 8 次与 20 次、宁缺毋滥各档等 15 张卡）在测试里写成公式，代入一星参数与钻石参数各算一次。
- 定位：紧跟在 +、−、×、“再计”后面的数是“该写钻石值的位置”，一星写的数必须换成配置算出的钻石值；其他位置的数（点数、颗数、上限、次数）必须与一星相同。没有符号却该换的 7 处（存钱罐、铁饭碗的“获得 N 金币”，66大顺“放大这 N 分”，大数致胜、小数出奇“低于 N 个百分点”，利滚利“增加 N 金币”“升到 N”）在测试里逐个列出。带“约”的例子按写出的位数四舍五入比较，不带“约”的必须精确。
- 句式例外的字段另查：其中带符号的数都必须是钻石值或一星卡上本来就有的常数，不能出现只属于一星的值。错乱乘积的九格份数、大数致胜与小数出奇的“钻石算 4 张”（100 ÷ 25 个概率点）、回旋镖的“钻石 4 次”（表里如一的 `oppositePipMultiplier`）单独由配置算出核对。
- 测试本身用 24 个变体验过（每个变体改坏一处：留下一星的数、改错一个数、常数被换掉、去掉“约”、例子用一星的值、X 类留下一星的数、范围写回一星、超长等），24 个全被抓到，原文全过。变体脚本是一次性的，没有入库。

## 3 X 类逐张的依据（40 张）

“测试”一列：`数` = 测试由参数（或配置的全局上限）填出模板，断言钻石文字里有、一星的数已经不在；`范围` = 卡没有可换的数，测试断言钻石文字写了 §7 扩大后的范围。依据都是规则细则 §7（[钻石参数表](DIAMOND_PARAMS.md) X 类那一行的“规则补充”），另注 7-d 的跨卡规则。

| 卡 | 钻石写法 | 依据 | 测试 |
| --- | --- | --- | --- |
| C05 再来三次 | 投掷 +12；每手仍 1 次；补“一星模仿只给 3 次” | `rollGrant` 12；2.5-a | 数 |
| C07 骰子复制 | 首次提交 2 颗以上且前两颗点数不同，其余都复制第 1 颗 | §7 规则补充 | 范围 |
| C12 不要奇数 | 一星句子后补“这些骰子每颗计分+20”；括号里的例子移到细则第一条 | 新参数 `oddPerDieAdd` 20；7-d | 数 |
| C15 红色扩散 | 左边或右边是红骰的蓝骰；首尾也算；例子换成“蓝红蓝蓝 → 第 1、3 颗”（同时定下、不连锁） | §7 规则补充 | 范围 |
| C21 增加提交 | 提交栏 +4；提交骰每颗计分 +5；上限 8 格 | A7；`capacityDelta` 4、新参数 `perDieAdd` 5；7-d | 数 |
| C22 大量提交 | 提交栏 +8；每颗 +10；上限 8 格 | A7；`capacityDelta` 8、`perDieAdd` 10 | 数 |
| C25 红运当头 | 一星句子后补“红组多算1颗”；细则补“与锦上添红相加”“多张也只多算 1 颗” | 新参数 `redGroupBonus` 1；7-d 红组加数 | 数 |
| C26 红色主义 | 只交 1 颗或 2 颗 | 新参数 `maxRequiredDice` 2 | 数 |
| C29 简单顺子 | 顺子只需 2 个连续点数；有顺子时加成 +3；“已是最短的 2 个” | `lengthReductionPerSource` 3（5 − 3 = 2，下限 2）、新参数 `additiveBonus100` 300 | 数 |
| C36 不断成长 | 所有提交骰朝上的面 +3 | `delta` 3、`allSubmittedDice`；7-d | 数 |
| C37 缩小射线 | 所有提交骰朝上的面 −3 | `delta` −3、`allSubmittedDice` | 数 |
| C38 蓝色扩散 | 所有提交骰朝上的面染蓝（删去“只交 1 颗就只染这颗”） | `allSubmittedDice` | 范围 |
| C43 牌型提升 | 升 4 级；补“一星模仿只升 1 级” | `levelAddPerSource` 4；2.5-a | 数 |
| C45 飘忽不定 | 每颗 ×9；“一星模仿复制时两张一起 ×27” | `matchingDieContributionMultiplier` 9（P6）；2.5-a | 数 |
| C73 场外红人 | 一星句子后补“每颗加成+1” | 新参数 `additivePerPoolRed100` 100 | 数 |
| C93 始终如一 | 每颗 ×9 | `dieContributionMultiplier` 9（P6） | 数 |
| C94 表里如一 | 加对面点数的 4 倍；“给回旋镖每颗算 4 次” | 新参数 `oppositePipMultiplier` 4；7-d、A17 | 数 |
| C98 砍价高手 | 价格 −4，最低 1 | `priceDelta` −4 | 数 |
| C110 百宝袋 | 送 4 个；“按空位逐个送，放满为止” | `itemsPerStage` 4 | 数 |
| C111 杂货郎 | 4 个全拿；“各不相同，放得下几个领几个” | `giftChoices`、`giftPicks` 4 | 数 |
| C112 滥竽充数 | 至多 4 张；“每张都要有空栏位” | 新参数 `cardsPerStage` 4 | 数 |
| C113 铁匠铺 | 附赠 4 项，全部可领 | `giftChoices`、`giftPicks` 4 | 数 |
| C114 点化 | 随机 4 件；“不足 4 张时有几张给几张” | `enchantsPerBoss` 4 | 数 |
| C115 无心插柳 | 连做 4 遍；“每遍 3 个面互不相同，各遍之间可能重复” | A9；新参数 `passes` 4 | 数 |
| C116 招兵买马 | 送 4 颗（永久骰上限 8 不变） | `dicePerBoss` 4 | 数 |
| C117 点金手 | 所有提交骰朝上的面镀金 | `allSubmittedDice` | 范围 |
| C118 表里同色 | 六个面都染成朝上面的颜色 | 新参数 `allFaces` | 范围 |
| C119 潜移默化 | 首尾两颗的其余五面 | `facesPerDie` 5 | 数 |
| C120 拔苗助长 | 连做 4 遍；“每遍按当时的点数重新挑面” | 新参数 `passes` 4 | 数 |
| C121 大事化小 | 同上 | 新参数 `passes` 4 | 数 |
| C122 见五成群 | 朝上的面和对面都变 5 点 | 新参数 `alsoOppositeFace` | 范围 |
| C123 二三其德 | 朝上面和对面都按“1→2，4、5→3，6→4”改；“两面各按自己原来的点数改” | 新参数 `alsoOppositeFace` | 范围 |
| C124 灌铅 | 权重升到 5；已是 5 的每颗计分 +10；“+10 看提交前的权重” | 新参数 `weightToCap`、`perDieAddAtCap` 10；`maxFaceWeight` 5 | 数 |
| C126 养精蓄锐 | 留池骰朝上面永久变 6 点；每颗基础分 +10 | 新参数 `pipToMax`、`baseAddPerPoolDie` 10；`maxPipValue` 6 | 数 |
| C127 移花接木 | 复制给其余每一颗 | 新参数 `allOtherDice` | 范围 |
| C131 替罪羊 | 可用 4 次，用满后自毁；“已用次数记在这张卡上”“只用最左边一张” | 新参数 `uses` 4；A10 | 数 |
| C136 雇佣兵 | 送 4 颗；“本关最多 4 颗临时骰” | `dicePerStage` 4、新参数 `temporaryDiceCap` 4 | 数 |
| C140 回收大王 | 一星句子后补“每张再+3金币”；细则写明本店取得的卡与它自己没有 | A21；新参数 `goldPerSale` 3；2.6-e | 数 |
| C146 锦上添红 | 多 2 颗；“多张不相加，按加得最多的一张算” | 新参数 `redGroupBonus` 2；7-d | 数 |
| C154 回心转意 | 每手两次；“持有多张不相加，每手最多 2 次” | `freeUnlocksPerHand` 2；7-d | 数 |

X 类的大字照一星：一星写“规则”“改骰”“道具”等字样的，钻石也写这些字；一星大字是数的，换成钻石的数。

## 4 句式例外、长度、menuOnly

- 句式例外 12 张，每张的理由在 [DIAMOND_TEXT.md](DIAMOND_TEXT.md) “句式例外”一节（数据在 `PATTERN_EXCEPTIONS`）：C34、C35、C41、C51、C53、C71、C86、C87、C89、C151、C157、C158。
- 大字、小字：钻石全部不超过 16 字。照一星句式会超的两处：C151 大字“加成 +2.25 得分 ×1.65”17 字 → 用“加成 +2.25 ×1.65”（空城计卡面的写法）；C157 小字“永久骰每比5颗少1颗 +1.5 倍”17 字 → 去掉“倍”前的空格。X 类 C123 的小字写成“两面：1→2，4、5→3，6→4”（16 字）。
- 首句比一星长 8 字以上：C21（+10）、C22（+11）、C29（+9），替代写法在 `LONG_EFFECT` 与 DIAMOND_TEXT.md。
- 首句超过 28 字（V1.1.5 写法规范的上限）9 张，都是 A/B 类照句式换数字多出 1–3 字：C11、C28、C34、C35、C80、C106、C135、C156、C157。没有改写，CP1 决定。
- `menuOnly` 不加钻石文字：它是 C48 的卡面，只用在主菜单的装饰卡上（`GameApp.Art071Screens.cs` 用 `contentId = "C48"`、`menuCover = true` 画，没有卡牌实例，永远是一星），目录里这一条只给字表与断行样本当输入（`tools/v114_card_copy.py` 的 `sample_texts`）。

## 5 文字检查（W2T-4）

- 术语：`python tools/v11_glossary_check.py --report-only` 违规 1 处，就是 HEAD 上已有的 `GameApp.V05.cs:271`（dev-engine-label）；目录 411 条。这个工具只扫目录里一星的 `effect`、`tips`、`more`，不读 `diamond`，所以新测试把同一套规则与允许项用在 729 条钻石字符串上：0 处违规、0 处允许项。
- 断行：`python tools/v21_linebreak_words.py` → “Verified 249 words against 1297 card, tooltip, detail and face-panel entries”；`tests.test_v21_linebreak_words` 3 项全过。注意断行词表的语料与字表的输入（`v114_card_copy.sample_texts`）只读一星的字段，钻石文字目前不在里面，W8 重生成时要把 `diamond` 加进去。
- 新字：钻石文字共 442 个不同的字符，不在 `Fonts/Themes/bold_chars.txt` 里的只有“钻”“石”（大数致胜、小数出奇、回旋镖的细则写了“钻石”）。这两个字在配置的“钻石升级”里，`tools/v21_title_chars.py` 算出的粗体字集已经包含它们，W8 重生成字表即可。初稿里红色扩散用的“挨”是全新字（连算出的字集里也没有），已改成“与红骰相邻”。标题字表与卡面无关（一星卡面本来就有大量不在标题字表里的字），不列。

## 6 与钻石卡总览不一致的地方

见 DIAMOND_TEXT.md 同名一节。数字只有 C86 三三得九不同（总览把 2.3² = 5.29、2.3³ = 12.167 写成 5.3、12.2，取配置）；连庄、老当益壮、祭坛、抛光匠总览只写了换算规则，本表写出具体的钻石值（规则细则 2.3-d）；控制欲总览括号里的开发说明不进卡面；点化总览写“可附魔的卡”，本表照一星写“无附魔的卡”。A7、A9、A21 改过的数（增加提交 +4、大量提交 +8、无心插柳连做 4 遍、回收大王的限定）总览第三稿已经照改，与配置一致。

## 7 报告协调者的问题（都没有改）

1. **任务书内部矛盾：黄金样例的检查。** W2T-5 要求 `python tools/v116_golden.py check` 一致、`tests.test_v116_golden` 全过；但黄金样例的文件头记着 `tools/v116_config.py` 的 SHA-256（`input_digests`），本包按任务书改了这个文件，散列必然变。在内存里重算的结果与入库文件只差这一行：`GoldenScoresV116.json` 第 3 行 `tools/v116_config.py` 的散列 `6427fe73…` → `2e4da91e…`，`evidence/v116/rules/golden-provenance.json` 同一个散列与 `golden_sha256`；配置散列（`ab0cd976…`）、3,175 份样例与全部向量都不变。这两个文件不在本包的可写路径里，所以**没有重写**；`tests.test_v116_golden` 的 `test_check_files_match_the_generator` 因此失败，`v116_golden.py check` 报 “GoldenScoresV116.json differs from the generator”。修法是 `python tools/v116_golden.py write`（以前改生成器的提交 `01285af1d` 也是这样同时重写这两个文件）。协调者 2026-12-18 告知生成器、配置与黄金样例文件此后归协调者，所以留给协调者在写无尽曲线时一并重写。
2. **一星文字在有钻石同名卡时不再准确**（一星字段本包不能改）：大数致胜、小数出奇“与……按张数抵消”（钻石算 4 张）；回旋镖“每张表里如一给每颗提交骰多算 1 次”（钻石表里如一是 4 次）；锦上添红“多张也只加 1 颗”、回心转意“持有多张仍是每手共 1 次”、雇佣兵“本关最多 3 颗临时骰”（同时持有钻石时分别是 2 颗、2 次、4 颗）。建议 CP1 一并看一星的这几句。
3. **两边都没写的规则**：祭坛卖掉钻石卡时“被卖卡基础价”按 3 倍算（2.6-b）；控制欲、聚宝盆、草根逆袭、留白里钻石卡算 1 张（2.2-d）。增加提交、大量提交的钻石会在每次提交时算触发，但仍不能带基础分与加成附魔（7-d），卡面没写。
4. **给 W7c**：游戏现在把目录里一星的 `faceValue`、`faceText` 用配置 `controllers` 的同名字段覆盖（`GameApp.Cards114.cs` 的 `CardText114`）；配置里没有钻石卡面，钻石卡面只在目录的 `diamond` 对象里，界面要直接读它。唯一成长卡的钻石起始值是 ×1.375（三位小数），每次的量 +0.225 等，界面的数值格式要能原样显示；成长卡的 ▲ 当前值要按钻石读数算。
5. **给 W8**：字表与断行语料要加上钻石文字（见第 5 节）。

## 8 验收

| 编号 | 结果 | 命令与记录 |
| --- | --- | --- |
| W2T-1 | 通过 | `python tools/v116_config.py --check` → configuration and catalog match the generator；`P0Config.json` SHA-256 改动前后都是 `ab0cd976…`，`git diff` 为空；新测试核对 153 张都有 `diamond`、五个字段齐全 |
| W2T-2 | 通过 | 新测试的数字核对（A/B/U 113 张逐字段，X 40 张按第 3 节） |
| W2T-3 | 通过 | 新测试的句式核对，白名单 12 张，各有理由 |
| W2T-4 | 通过 | 长度（新测试）；术语 1 处（HEAD 已有），钻石字符串 0 处；断行 249 词；新字“钻”“石” |
| W2T-5 | **部分失败** | `tests.test_v116_diamond_text` 9 项、`tests.test_v116_config` 2 项、`tests.test_v115_config` 7 项、`tests.test_v21_linebreak_words` 3 项全过；`tests.test_v116_golden` 13 项中 1 项失败、`python tools/v116_golden.py check` 报不一致，原因只是第 7 节第 1 条的生成器散列（`verify` 部分照常通过：3,175 份样例、一星零变化 0 处意外、R10 钻石低于三张 0 对）。`tests.test_v21_title_chars` 仍是已知的 5 项失败（字表等 W8），本包没有改变它的输入 |
| W2T-6 | 通过 | 工作区内容与 `47ab506f9` 相同时运行：规则宿主 5,454 全过、会话宿主 770 全过、表现宿主 2,977 全过（`dotnet run --project … -c Release -- <输出.json>`，2026-12-17 17:56–17:59 UTC）；Unity EditMode 全量（`V072BatchTests.RunEditMode`，报告 `evidence/v115/unity/nunit-20261217-182934.xml`，未入库）9,333 项，通过 9,331，失败 2，都是已知的 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization` 两个参数（`awaiting_external_process_termination`、`recovery_passed`）。运行前后 `git checkout --` 了 `DiceChineseFallback.asset` 与 `nunit-managed-report.json`。没有跑 PlayMode 与模拟器 |
| W2T-7 | 完成 | [DIAMOND_TEXT.md](DIAMOND_TEXT.md)，`python tools/v116_diamond_text.py --check` 一致 |

## 9 CP1 时最该看的十张（X 类）

1. C07 骰子复制：从“恰好交 2 颗、改第 2 颗”变成“交 2 颗以上、其余都复制第 1 颗”，条件“前两颗点数不同”容易读漏。
2. C15 红色扩散：条件从“两边都是红骰”反过来变成“任一边是红骰”，首尾也算；同时定下、不连锁只靠例子说明。
3. C124 灌铅：机制换了（权重 +2 → 直接升到 5），另加“已是 5 的每颗 +10”，而且看的是提交前的权重，时机最绕。
4. C126 养精蓄锐：留池骰直接变 6 点，另加每颗留池骰基础分 +10；句子重排过。
5. C29 简单顺子：顺子只要 2 个连续点数，几乎任何相邻两点都成顺子，再加 +3；首句比一星长 9 字（限 8 字）。
6. C12 不要奇数：新加的 +20 只给被它 +1 的骰子；括号里的例子挪到了细则。
7. C22 大量提交：卡面写“提交栏 +8”而上限也是 8 格，不看细则会以为白给；另加每颗 +10，首句超长。
8. C123 二三其德：朝上面和对面都改、各按自己的点数；小字压成“两面：…”才放得下 16 字。
9. C131 替罪羊：从“用一次就自毁”变成可用 4 次、次数记在卡上、仍只用最左边一张。
10. C140 回收大王：每张 +3 金币，但本店取得的卡和它自己没有，例外只写在细则里。
