# V1.1.8 从定稿到发布

步骤、命令和“怎样算过”都沿用 [V1.1.7 的交付说明](../v117/DELIVERY.md) 第 1 到第 11 步，本文只写名字的换法和不一样的地方。提交散列、测试数量、包的校验值以当时生成的证据为准，不预先写在这里。

## 身份

| 对象 | 值 |
| --- | --- |
| 发布、美术、Finder | `p1.1.8`、`art1.1.8`、`1.1.8` |
| 配置、存档 | `p1.1.7`、13，和 V1.1.7 相同。规则没有改，V1.1.7 的存档可以接着玩 |
| 黄金样例 | `GoldenScoresV117.json`、`GoldenFunctionsV117.json`，没有重写 |
| 目录 | `evidence/v118/unity/`、`Builds/v118/`、`Releases/p1.1.8/` |
| 分支与标签 | `codex/v1.1.8`、`p1.1.8-rc.1`（预发行） |

## 工具

V1.1.8 不改规则、存档结构和包的内容，要做的检查和上一版一样。`tools/release_again.py` 把上一版的工具另起一份运行，只换名字，所以检查不会变松，上一版的工具也照旧能用。

| V1.1.7 的命令 | 这一版用 |
| --- | --- |
| `v117_config.py` | `v118_config.py`（文字来自 `v118_text.py`） |
| `v117_player_texts.py` | `v118_player_texts.py` |
| `v117_record_traces.py` | `v118_record_traces.py`，写到 `evidence/v118/balance/` |
| `v117_delivery.py` | `v118_delivery.py` |
| `package_v117.py` | `package_v118.py` |
| `replay_v117.py` | `replay_v118.py` |
| `publish_v117_release.py` | `publish_v118_release.py` |
| `v117_golden.py` | 不变，仍用 `v117_golden.py check` |

其余路径里的 `v117` 换成 `v118`。九条回放记录的文件名仍以 `p117_` 开头，因为它们记的是 p1.1.7 的规则。

## 不一样的地方

1. **第 0 步不做。** 栏位数和规则没有改。
2. **第 1 步的顺序**：`v118_config.py --activate` → `v21_linebreak_words.py` → `v11_glossary_check.py` → `v21_title_chars.py`。最后一条报字符表过期时，用 `--write` 重写，再烘焙字体（`DiceCraft.Editor.V21TitleFontSetup.BuildAll`）。然后写玩家说明的栏位数、录回放记录。
3. **规则没有变，要用记录证明。** 新录的九条记录和 `evidence/v117/balance/` 里同名的九条逐步相同，只有配置散列不同。`replay_v118.py` 另外比较两版配置，只允许文字不同。
4. **授权一栏。** 这一版没有先给样张再批准，用户的要求里就写了“提出优化方案，然后实施”。`approvals.json` 的 `cp1.status` 填 `requested`，引用 `docs/STATE.md` 里“V1.1.8 授权”那一行。它只说明用户要求做这一版，不代表用户试玩过或认可了效果。
5. **第 10 步的两行散列注释** 写成 `<!-- V118 independent review SHA-256: … -->` 和 `<!-- V118 approvals SHA-256: … -->`。
