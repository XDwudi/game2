# G1 交接包：独立参考实现与对拍样例

你是独立参考的作者。协调者是主会话里的 Claude。你的价值在于**独立**：只按文档算，不看游戏代码。

## 目标

写 `tools/v117_golden.py`，照 [RULES_DELTA.md](../RULES_DELTA.md) 用 Python 独立算出八面骰与特性的计分、概率、成长、改点和报价，生成样例文件，供规则内核逐字段对拍（验收 R-2、R-3）。

## 工作目录

`E:\agent_workspace\gpt\wt-v117-golden`（分支 `codex/v1.1.7-golden`）。这里只放了文档、`tools/`、`tests/` 和数据文件，**特意没有放游戏代码、模拟器和规则包的实施说明**，所以 `git status` 会列出大量“已删除”，这是正常的，不要恢复它们。只在这个目录里读写。

## 能读什么

- 可以读：`docs/specs/**` 里的规则文档、配置 `P0Config.json`、文字目录 `CardText114.json`、`tools/v08_golden.py` 到 `tools/v116_golden.py`、它们生成的样例文件（了解格式）。
- **不许读**：`DicePrototype/Assets/Game/Core/**`、`Runtime/**`、`UI/**` 的 C#，`tools/balance_sim/**`，`docs/specs/v117/` 里的 `R1_NOTES.md`、`R1_TEST_CHANGES.md`、`R1_REVIEW.md`，以及别的工作区。本机其他目录里有这些文件，不要去打开。读了就要在报告里写明，样例作废重做。
- 规则文档没写清的地方，记成“待定”交回来，不要猜，也不要去代码里找答案。

## 要做的事

1. 复用 `v116_golden.py` 的参考实现作底，加上骰子种类和特性。旧样例在新参考下必须逐字段不变，先证明这一点。
2. 样例按 RULES_DELTA 第 9.1 节的最低覆盖生成，每一条标明它对应的规则编号。另加：
   - 特性排在最左：计分明细里来源的次序；
   - 八面骰的模板范围与报价四个门槛的边界值（39、40；22、23；重复 2、3；同色 5、6）；
   - 特制骰子的点数名次取到 7、8 与取到 6 的情形；
   - 明星点数范围在只有六面骰、混有一颗八面骰时的差别；
   - 随机 300 例：随机的骰子种类、点数、卡组、特性、首领减益，固定种子。
3. 输出 `DicePrototype/Assets/Game/Data/GoldenScoresV117.json`，格式照“对拍格式”一节。
4. `tests/test_v117_golden.py`：参考实现自己的检查（公式手算例、对称性、旧样例不变、文件能逐字节重建）。

## 对拍格式

规则内核有一个命令行入口，会逐字段比对你写的期望值。它认的格式：

- 沿用 `GoldenScoresV116.json` 的 `cases` 格式，`configVersion` 写 `p1.1.7`。
- `dice[].faces[].faceId` 写 `E01`–`E08` 就是八面骰。`faces` 留空的简写骰，`faceId` 写 `E01` 表示八面（全部面之和按 36），写 `F01` 表示六面（按 21）。
- `input.trait`：`null`，或 `{"definitionId": "C83", "growth": 450}`。成长值的单位和同名卡牌的成长值相同。
- `functions.probability`：输入 `faces`（带 `weight`）、`largeBuff`、`smallBuff`、`c34Stars`、`c35Stars`，输出每面的 `units`。

报价、改点、复制、特制骰子、明星点数、成长这几类，命令行入口不认识。写到另一个文件 `GoldenFunctionsV117.json`：每条有编号、对应的规则编号、输入、期望输出，字段名自己定，在文件头写清含义，由协调者接到会话测试里。

## 验收

| 编号 | 条件 |
| --- | --- |
| G1-1 | 旧样例逐字段不变，写出条数 |
| G1-2 | RULES_DELTA 9.1 每一条都能指到具体样例；给出对照表 |
| G1-3 | 至少 20 例手算过程写进 `docs/specs/v117/G1_NOTES.md`，覆盖每条特性、混合骰子的乾坤颠倒、跨种类复制、带偏向的概率 |
| G1-4 | 生成器连跑两次输出相同；Python 测试全部通过 |

和规则内核对拍由协调者做。对不上时由协调者按规则文档判断谁错，两边都不许照着对方改。

## 可写路径

`tools/v117_golden.py`、`tests/test_v117_golden.py`、`DicePrototype/Assets/Game/Data/GoldenScoresV117.json`、`GoldenFunctionsV117.json`（同目录）、`docs/specs/v117/G1_NOTES.md`。**不要提交，不要推送**：这个目录缺了大量文件，提交容易误删，由协调者提交。

环境：Windows PowerShell 5.1；Python 是 `E:\anaconda3\python.exe`，先设 `$env:PYTHONIOENCODING='utf-8'`。不需要 git、Unity 和 dotnet。超过两分钟的命令放后台跑。
