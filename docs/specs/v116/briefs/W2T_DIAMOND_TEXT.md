# W2T 交接包：153 张钻石卡的卡面文字进入游戏数据

你是实施者。协调者是主会话里的 Claude。请完整读完本文件再动手；事实以仓库文件为准，发现矛盾先停下列出。

## 为什么有这一包

任务契约（`docs/tasks/P0-V116.md` 分工表）把“卡面文字数据”列在 W2 名下，方案 §9.5 要求 CP1 给用户看“153 张钻石文字表”。现在钻石文字只在 [DIAMOND_TABLE.md](../DIAMOND_TABLE.md) 的“钻石”一列里，是一份写给人看的草稿；游戏读的卡面文字目录 `DicePrototype/Assets/Resources/Data/CardText114.json` 里一条钻石文字都没有。卡面与说明的界面包（W7c）要读这份数据，所以先补上。

本包只做数据与文字，不改界面，不改规则。

## 目标

`CardText114.json` 的 153 张卡每张多一组钻石文字，由配置生成器 `tools/v116_config.py` 生成。文字是 CP1 前的草稿，用户在 CP1 定稿。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 最上面的 V1.1.6 一节。
2. [RULES_DELTA.md](../RULES_DELTA.md) §2（星级与读数）、§6（两处一星改动）、§7（逐卡钻石效果，**以它为准**）、§13.1 里改过钻石数值的 A7、A9、A21。
3. [DIAMOND_PARAMS.md](../DIAMOND_PARAMS.md) 与 `tools/v116_diamond.py`（钻石参数）；配置里每张卡的 `diamondParameters`（`DicePrototype/Assets/Game/Data/P0Config.json`），规则核心按 `ControllerDefinition.ParametersFor(2)` 读。
4. [DIAMOND_TABLE.md](../DIAMOND_TABLE.md)：钻石一列是起点，不是定稿。它的“一星”一列取自 p1.1.5 配置的 `description`，和卡面目录 `CardText114.json` 现在的写法（V1.1.4、V1.1.5 改过）不完全一样。
5. 一星文字的写法：`CardText114.json` 每张卡的 `faceValue`（卡面大字）、`faceText`（卡面小字）、`effect`（一句话说明）、`tips`（细则）、`more`（更多）；写法规范在 `docs/specs/v115/CARD_TEXT.md` 与 `docs/specs/v114/TEXT_CHANGES.md`。
6. 生成器怎么产出目录：`tools/v116_config.py`（`build()` 里处理 `catalog` 的部分、`ONE_STAR_TEXT`）、`tools/v115_config.py`、`tools/v113_config.py` 的 `render`。
7. 文字检查：`tools/v11_glossary_check.py`（术语）、`tests/test_v21_title_chars.py`（标题与粗体字表）、断行词表与断行检查（在 `tools/v11_text/` 与 `DicePrototype/Assets/Game/UI/LineBreak21.cs` 一带，自己找到现行的检查入口）。

## 要做的

1. **数据**：新建 `tools/v116_diamond_text.py`，按卡号给出钻石的 `faceValue`、`faceText`、`effect`、`tips`、`more`。生成器把它写进目录，每张卡加一个 `diamond` 对象，字段与一星相同。一星的字段一个字都不改。
2. **写法规则**（方案 §12 风险表：“钻石文字只改数字、句式与一星相同；X 类逐张看图”）：
   - 以**现在目录里的一星写法**为底，只换数字。A、B、U 类除数字外与一星逐字相同。
   - X 类按 RULES_DELTA §7 逐张写：扩大范围的改范围的说法；“三张效果之外加一条”的，在一星句子后面补那一条，句式与目录现有的写法一致。
   - 数字取规则核心实际读到的钻石值（配置的 `diamondParameters` 叠到一星参数上），不取 DIAMOND_TABLE 里的数。两者不一致时以配置和 RULES_DELTA 为准，在说明里列出。
   - 成长卡：卡面上一星写的是起始值或每次的量，钻石照同一位置写钻石的值（RULES_DELTA 2.3）。
   - 唯一卡也要有钻石文字（它们可以由“钻石升级”升星）。不写“唯一”二字，那是界面的标签。
   - 长度：`faceValue`、`faceText` 现在最长都是 16 个字。钻石的不超过 16；超过的列出来，给出一个不超过的写法。`effect` 与一星的长度差不超过 8 个字，超过的列出。
   - `tips` 与 `more`：一星细则里带数字的照样换成钻石的数；钻石才有的规则（例如替罪羊可用 4 次、回心转意每手 2 次）补一条。没有变化的照抄。
   - 回旋镖（C158）、留白（C151）的一星写法本版已经改过（生成器的 `ONE_STAR_TEXT`），钻石以新的一星为底。
   - `menuOnly` 那一条要不要钻石文字，查清它在哪里显示后自己定，在说明里写明理由。
3. **生成与启用**：`python tools/v116_config.py --activate` 写游戏文件，`--check` 一致。`P0Config.json` 必须逐字节不变（只有目录变）。
4. **检查**（新建 `tests/test_v116_diamond_text.py`）：
   - 153 张卡都有 `diamond`，五个字段齐全，非空的字段不为空串；`diamond` 与一星不完全相同。
   - **数字核对**：A、B、U 类和能机械推出的 X 类，从配置参数算出钻石该写的数，断言它们出现在对应字段里，并且一星的数不再出现在该写钻石数的地方。算不出来的 X 类在说明里逐张写明核对依据（RULES_DELTA §7 的哪一条）。
   - **句式核对**：把数字换成占位符后，A、B、U 类的钻石文字与一星逐字段相同；不同的卡列成白名单，每张一句理由。
   - 长度上限（上面第 2 条）。
5. **文字检查**：术语检查不增加条目（现有的一条 `GameApp.V05.cs` 是 HEAD 上就有的）；断行检查通过；新文字里不在标题、粗体字表里的字列出来（字表与静态字图由 W8 重生成，本包不动字体文件）。
6. **给 CP1 的表**：新建 `docs/specs/v116/DIAMOND_TEXT.md`，153 行按类排：卡号、卡名、类、一星（大字 / 小字 / 一句话）、钻石（大字 / 小字 / 一句话）、细则的变化。开头写清这是草稿、数字的来源、和 DIAMOND_TABLE 不一致的地方。

## 范围（可写路径）

- 新建：`tools/v116_diamond_text.py`、`tests/test_v116_diamond_text.py`、`docs/specs/v116/DIAMOND_TEXT.md`、`docs/specs/v116/W2T_NOTES.md`（你的说明）。
- 修改：`tools/v116_config.py`（只动生成目录的部分）、`DicePrototype/Assets/Resources/Data/CardText114.json`（只经 `--activate` 写）。
- 既有测试只在必须时改（例如断言目录结构的测试），每一处写进 `docs/specs/v116/TEST_CHANGES.md` §4 新增的 W2T 一节，写明旧、新与理由。

## 不在范围内

- `DicePrototype/Assets/Game/Core/**`、`UI/**`、`Runtime/**`、全部 C# 测试；`P0Config.json` 的内容。
- `RULES_DELTA.md`、`DEV_PLAN.md`、`DIAMOND_PARAMS.md`、`DIAMOND_TABLE.md`、`tools/v116_diamond.py`、`tools/v116_golden.py`：发现它们有错，写进说明报告协调者，不要改。
- 字体文件、字表、断行词表（W8）。
- `artifacts/cache/v116/w6/` 下的任何东西（协调者的模拟队列在跑，不要动、不要停）；不跑模拟器；**不跑 Unity PlayMode**。

## 验收

| 编号 | 条件 | 方法 |
| --- | --- | --- |
| W2T-1 | 153 张卡都有钻石文字；目录由生成器产出，`--check` 一致；`P0Config.json` 逐字节不变 | `python tools/v116_config.py --check`；对 `P0Config.json` 的 git diff 为空 |
| W2T-2 | 数字与规则核心读到的钻石值一致 | 新测试的数字核对；X 类逐张依据写在 W2T_NOTES |
| W2T-3 | 句式只在白名单里的卡上与一星不同，白名单每张有理由 | 新测试的句式核对 |
| W2T-4 | 长度上限；术语检查不增加条目；断行检查通过；新字清单 | 新测试；`python tools/v11_glossary_check.py --report-only`；断行检查的实际命令 |
| W2T-5 | Python：新测试、`tests.test_v116_config`、`tests.test_v115_config`、`tests.test_v116_golden` 全过；`python tools/v116_golden.py check` 一致 | 运行记录 |
| W2T-6 | 游戏不受影响：三个验证宿主全过；Unity EditMode 全量只有已知的 2 项失败（`PlayerVerificationBindingTests`） | `dotnet run --project <csproj> -c Release -- <输出.json>`（三个工程见下）；`Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode -logFile <日志>` |
| W2T-7 | CP1 的文字表 | `docs/specs/v116/DIAMOND_TEXT.md` |

## 环境

- 同 `docs/specs/v116/briefs/M1A_RULES_CORE.md` 的“环境”一节。另外：
  - Python 测试要把 git 所在目录加进 PATH：`$env:PATH = 'C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd;' + $env:PATH`。
  - 验证宿主：`DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitValidation.csproj`、`Core/Session/Validation~/SessionValidation.csproj`、`Runtime/Presentation/Validation~/PresentationValidation.csproj`。
  - 每次 Unity 运行前后 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`。Unity 批处理只跑 EditMode，不开窗口，不跑 PlayMode。
  - 同一时间只有你在用这个 Unity 工程。
  - Python 全套很慢（约 47 分钟），本包不要求跑全套。
- 做完一块就提交（只加自己的路径），不推送、不切分支。

## 最后的报告（中文）

1. 提交清单。
2. 验收表逐条的实际结果（命令、通过数；没跑的写“未运行”及原因）。
3. DIAMOND_TABLE 与配置或 RULES_DELTA 不一致的地方，你取了哪一边。
4. 超长的文字、句式白名单、新字清单。
5. 你觉得 CP1 时用户最该看的十张卡（X 类里改动最大、最难读的），每张一句为什么。
