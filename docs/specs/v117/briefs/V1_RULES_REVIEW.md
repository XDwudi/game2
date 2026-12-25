# V1 交接包：规则包独立复核

你是规则包 R1 的独立复核者。协调者是主会话里的 Claude。你没有写过这些代码，也不修改它们；你的任务是找出规则、存档和测试里真正的错误。

## 输入

- 工作区：`E:\agent_workspace\gpt\wt-v117-verify`，固定在提交 `19cf482e3`。只在这里读代码、编译、跑宿主。
- 规则依据（以它为准）：`docs/specs/v117/RULES_DELTA.md`，没写到的照 `docs/specs/v116/RULES_DELTA.md`，再往前照 `docs/specs/v115/`、`docs/design/`。
- 实施说明：`docs/specs/v117/R1_NOTES.md`、`R1_TEST_CHANGES.md`。里面的数字是实施者自己报的，不能当作证据。
- 任务书：`docs/specs/v117/briefs/R1_RULES_CORE.md`。

## 复核范围

1. **R1 的规则与会话代码**：`git diff f6cfbedd1 84d4f84f3 -- DicePrototype/Assets/Game/Core DicePrototype/Assets/Game/Runtime`，加上 `git diff d69139b10 19cf482e3`。`tools/v117_rules.py`、`tools/v117_config.py` 也在内。
2. **V1.1.5 第 7 轮修正 F19–F21**：提交 `f6cfbedd1`。它在 V1.1.5 发布时被用户决定延后，写明“没有独立复核”，这次随 V1.1.7 进正式版。问题原文在 `evidence/v115/review/round7-ad76e25c.md` 和 `docs/specs/v115/R7_DECISION.md`。要回答：三个问题是否真的修好了，有没有引入新问题（尤其是读档校验会不会拒绝玩家走得出来的正常存档，记录文件的锁在异常退出后会不会让玩家写不进记录）。
3. **测试改动** T-101 到 T-112：逐条看改动有没有规则依据，有没有借改测试掩盖失败、放宽阈值，或者让检查不再起作用。

不在范围：界面、模拟器的平衡结论、文字好不好读、S1 和 S2 的改动。

## 重点怀疑的地方

请自己构造例子去证伪，不要只读代码说“看起来对”。

- 八面骰与六面骰混在一起时，凡是按“第几面”“对面”“最大点数”取值的地方；C07 跨种类复制之后，同一手排在后面的改面（C36、C37、C15、C38、C117–C124、C127）、养成计数、本手记录、撤回与存档。
- 特性不是卡牌：数卡、数稀有度、数空位、挑卡、复制、附魔、升级、合成、卖出、货架与奖励抽签、每手失效一张卡的首领，都不能看到它；成长减半、倍率减半、加成减半、基础分减半要照常打折。
- 特性排在最左，计分明细的来源次序与分数是否一致。
- 读档校验：拿真实走出来的局面（每套骰组、无尽、合成后、C07 跨种类后、商店里有八面骰时）存了再读；再逐项改坏，看是否都被拒绝。旧结构 12 的存档读到时怎么处理，正式记录是否保留。
- 标准骰组必须与 p1.1.6 逐步相同（1-d）：看随机数的使用次数有没有多抽、少抽或换次序。
- `ItemUseError`、`ItemUseErrorIn` 与真正执行命令时的拒绝是否永远一致；查询是否真的不改状态。
- 除法、取整、溢出、空集合、骰池为空、只剩一颗骰子。

## 协调者已经定的事

不用再当问题报：

- C07 跨种类后同一手的改面：朝上面对应第一颗的朝上面，对面对应新的对面，其他面对应同号面，没有或重合就落空。
- “以红组为主”的统计口径照 R1_NOTES 第 6 节第 2 条。
- C12、I05、O08、C126 钻石的文字由协调者在合并时改。L5 的“鎏金六面全金”不改，鎏金骰规定是六面骰（2.5-e）。
- 界面里写死六面的位置、旧三参数 `ResolveSources` 的调用处，由后面的界面包处理。

## 不许做

- 不启动 Unity，不运行游戏成品，不碰玩家存档目录。
- 不改仓库里的代码、配置、测试和文档，不提交，不推送。你写的试验程序放在本工作区的 `artifacts/cache/v117/review/`（已被忽略）。
- 不进 `E:\agent_workspace\gpt\game2` 和 `E:\agent_workspace\gpt\wt-v117-rules` 改东西，别的代理在那里工作。唯一的例外是下面的报告文件。

## 交付

报告写到 `E:\agent_workspace\gpt\game2\docs\specs\v117\R1_REVIEW.md`（中文，不要提交，由协调者提交）：

1. 结论分两条写：规格符合性、制作质量。每条写通过、有缺陷或未完成。
2. 缺陷表：编号 V1-01 起、严重程度（阻断 / 应修 / 小问题）、文件与行号、怎样触发、规则依据、实际结果与应有结果、你怎样确认的（试验或推理，分清楚）。
3. F19–F21 各自的结论。
4. T-101 到 T-112 各自一句结论。
5. 你实际跑了什么、数字是多少；没有查的地方照实写。没有找到问题的方面，写清楚试过哪些例子。

最后用不超过 40 行的中文消息交回：结论、缺陷清单、没查的地方。

## 环境

Windows PowerShell 5.1，没有 `&&`。git 不在 PATH，先执行 `$env:Path = 'C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd;' + $env:Path`。Python 是 `E:\anaconda3\python.exe`，先设 `$env:PYTHONIOENCODING='utf-8'`。宿主的跑法：`dotnet run --project <csproj> -c Release -- <输出.json>`，三个 csproj 在 `DicePrototype/Assets/Game/Core/Rules/Validation~/`、`Core/Session/Validation~/`、`Runtime/Presentation/Validation~/`。超过两分钟的命令放后台跑。搜索时限定小目录，不要扫整个仓库。
