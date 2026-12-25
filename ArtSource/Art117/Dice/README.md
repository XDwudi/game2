# A1 · 八面骰与数字网格

2026-12-25 · V1.1.7 · REVIEW，交协调者验收。依据 [A1 任务书](../../../docs/specs/v117/briefs/A1_D8_MODEL.md)、[D5](../../../docs/specs/v117/DEV_PLAN.md) 和 [规则 §2.1](../../../docs/specs/v117/RULES_DELTA.md)。制作基线为 `6c7ee9ab4` 上的未提交 A1 文件，实际文件摘要见文末。本次只在 Windows x64 用 Blender 5.2.3 LTS 离线制作和复查。

[并排比较](Review/pair.png) · [八面正视图](Review/faces.png) · [角度一](Review/angle_1.png) · [二](Review/angle_2.png) · [三](Review/angle_3.png) · [四](Review/angle_4.png)

![每颗约 120 像素宽，按 E01 到 E08 排列](Review/faces_120.png)

## 交接给 A2

- [dice_d8.blend](dice_d8.blend) 打开为并排样片。隐藏两个 `Review_ONLY_*` 集合，分别启用 `Export_Body` 或 `Export_Numerals` 查看可编辑网格。数字原点相同，编辑时单独显示一个。样片实例与导出对象共用网格，着色和姿态只供看样。
- [主体 FBX](../../../artifacts/cache/v117/d8/dice_body_d8_v117.fbx) 仅含 `DiceRoot → RollPivot → FaceOrientation`、其下的单材质白模 `DiceBodyD8` 和 8 个空标记。[数字 FBX](../../../artifacts/cache/v117/d8/dice_numerals_v117.fbx) 仅含 `Numeral_1` 至 `Numeral_8`。两个 FBX 都没有烘焙点数颜色。
- [面映射](face_map_d8.json) 按 E01–E08 排列。沿用六面骰映射，Unity 的 `(x,y,z)` 对应 Blender 的 `(x,−z,y)`。标记中心为 `0.502 × unityNormal`。局部 +Z 朝外，+Y 为本侧 Y 轴顶点投影到面内的单位方向 `unityUp`。对面相加为 9。上半球顺序为 1、5、7、3。
- 数字以标记为原点，沿局部 XY 排字。从 Blender +Z 看字形正读。Unity 接入时用 `LookRotation(unityNormal, unityUp)` 对齐面，留意 FBX 导入时的手性转换。按现有 `DiceTable.Mesh114.cs` 的正视姿态，Unity 面局部 −X 投向屏幕右侧。请在 A2 用 2、3 实测读向，避免重复翻转。预览按 `DiceTable.UpdateFaceVisibility` 在面法线和朝向相机的单位方向点积 ≤ 0.001 时隐藏该面数字。
- [导出预设](export_preset.json) 沿用 Art114 的米制、−Z 前向、Y 向上、保留物体变换、无动画，仅补显式 `colors_type=LINEAR`。FBX 顶点色按线性数值读写。字身 RGB 各 0.68，浅边各 1，Alpha 都为 1。重导 Blender 时也选 Linear，防止自动按 sRGB 转换。保留导入法线。

## 参数与实测

主体为内八面体外扩球面。面心距 0.5，平放高 1。内核轴截距 `√3 × (0.5 − 0.09) ≈ 0.710141`。圆角半径 0.09，每条棱 10 段，8 个大面各为一片平三角形。轴向包围盒边长 1.600282。726 个顶点，1,448 个三角形。平面内切圆半径 0.289914。

字形直接取自项目 [NotoSansSC-Bold.otf](../../../DicePrototype/Assets/Game/Fonts/NotoSansSC-Bold.otf)（[SIL OFL 1.1](../../../DicePrototype/Assets/Game/Fonts/LICENSE.txt)）。字身高 0.410，1 横向放宽 7%。浅边沿笔画和字孔等距扩展 0.008。浅边 Z 为 0.0028，坑底 0.0013，落差 0.0015。内斜面宽 0.009，法线向内倾 35°。以下偏移以字身包围盒中心为基准，向右、向上为正。余量从包含浅边的最远点量到平面内切圆。

| 字形 | X | Y | 三角形 | 余量 |
| --- | ---: | ---: | ---: | ---: |
| 1 | −0.006 | +0.003 | 68 | 0.03430 |
| 2 | +0.002 | +0.003 | 253 | 0.03372 |
| 3 | −0.007 | +0.001 | 442 | 0.07329 |
| 4 | −0.008 | +0.002 | 84 | 0.05226 |
| 5 | 0 | +0.001 | 288 | 0.04069 |
| 6 | +0.003 | +0.005 | 475 | 0.06720 |
| 7 | +0.002 | −0.010 | 103 | 0.03980 |
| 8 | 0 | +0.002 | 585 | 0.07488 |

## 复现

从仓库根目录运行 PowerShell。脚本只依赖仓库素材和 Blender 自带模块。生成时读取 Art114 的预设、面映射和六面骰母模。默认导出到 `artifacts/cache/v117/d8/`。两个脚本都支持在 `--` 后加 `--export-dir` 指向同一个缓存目录。构建加 `--no-render` 可跳过 PNG，改模型后须重出图。

```powershell
$blender = 'E:\blender\blender.exe'
$flags = @('--background','--factory-startup','--offline-mode','--disable-autoexec','-t','14','--python-exit-code','1')
function New-D8Proof {
    & E:\anaconda3\python.exe -B tools/art_gen/artgen.py verify-kit
    if ($LASTEXITCODE) { throw 'Kit check failed' }
    & $blender @flags --python tools/art_v117/build_d8.py
    if ($LASTEXITCODE) { throw 'Build failed' }
}
New-D8Proof
$log = & $blender @flags --python tools/art_v117/verify_d8.py
if ($LASTEXITCODE) { throw 'Verification failed' }
$first = ($log | Where-Object { $_ -like 'A1_JSON *' }).Substring(8) | ConvertFrom-Json
New-D8Proof
& $blender @flags --python tools/art_v117/verify_d8.py -- --expect-mesh $first.meshSha256 --record
if ($LASTEXITCODE) { throw 'Round trip or repeatability failed' }
```

验证器在标准输出的 `A1_JSON ` 后给出完整 JSON。加 `--record` 时也写入本文末尾的 JSON 区段，避免另建任务书清单以外的报告文件。

## 复查记录

2026-12-25，A1-1 至 A1-4 在任务书限定范围内均通过。两次完整构建各通过 157 项，九个网格的逐项摘要与导入后摘要一致。带首次网格摘要复测共通过 158/158 项。独立技术复核者 `roundtrip_review` 在第二次导出上复跑 157/157，独立视觉复核者 `axes_review` 复看了最终七张图，确认漏边已消失。小图两排的中心扫描线实测八颗均宽 120 像素。

- **A1-1**　重开源文件并逐个导入 FBX。独立检查尺寸、闭合与朝外绕序、材质、面序、标记基向量、对面、平面、圆角、预算、字孔与轮廓、镜像、色层和余量。逐网格比对坐标、索引、逐角颜色、材质和法线。高精度 OTF 轮廓采样到字边的最大距离为 0.000780 以内，折算到 120 像素宽小于 0.08 像素。另在内存中故意破坏标记、对面、顶点色、3 的读向和 7 的位置，五类错误均被检出。
- **A1-2**　两次从工厂设置开始，按网格名比较原始 FBX Geometry 数据，包括拓扑、坐标、法线、顶点色及各层索引。排除文件时间戳及临时对象 ID。两次摘要与回读测量见下方。
- **A1-3**　并排图直接取 [Art114 六面骰](../../Art114/Dice/dice_master.blend) 的主体，按游戏的浅坑结构重建样片骰点。两颗共用同一镜头、灯光和材质。象牙白 `#F4E8CB`，粗糙度 0.32，金属度 0。样片按六面骰母模使用红 `#D84D48` 和蓝 `#1686B0`，八面骰 1、4、7 红。两颗的圆角高光、浅色边和珐琅内沿一致。前后四角度及并排图均用 Cycles CPU 32 采样。
- **A1-4**　八面正视图由 2048 × 1120 等比缩至 594 × 325，实际骰宽约 120 像素，字身约 42 像素高。3 的右侧开口、8 的两个字孔、1 的底脚与 7 的斜笔都能分辨。侧面按各自顶点定向，正视读数看中央三角面。

**返工经过。** 初版三角化填入字孔，改用轮廓奇偶规则。第一版样片顶面反光洗淡了红蓝，浅边投影像贴纸，调整了灯位与曝光，取消面层投影。7 的端点出现亮斑，直角处改用分离法线。首轮完整校验有四项失败，源和 FBX 的棱分段都误计入了对角线，另有四个顶点的法线误差约 0.000346。按两端径向一致识别纵边，统一网格切分方向，保留 0.0002 法线误差上限。独立目检另发现角度一轮廓漏出背面红边，按游戏的可见性判定修正。

**范围。** 本包只交付模型与离线成效图。未启动 Unity，未改游戏工程。Unity 实机、六套主题表现及用户风格确认留给后续集成。

<details>
<summary>Blender 重开与 FBX 回读 JSON</summary>

<!-- A1-JSON -->
```json
{
  "tool": "5.2.3 LTS",
  "build": "e13b728c6880",
  "checks": {
    "preset": true,
    "source.hierarchy": true,
    "source.material": true,
    "source.triangles": true,
    "source.closed": true,
    "source.roundover": true,
    "source.smooth": true,
    "source.map": true,
    "source.eight_flats": true,
    "source.Face_E01": true,
    "source.plane_1": true,
    "source.Face_E02": true,
    "source.plane_2": true,
    "source.Face_E03": true,
    "source.plane_3": true,
    "source.Face_E04": true,
    "source.plane_4": true,
    "source.Face_E05": true,
    "source.plane_5": true,
    "source.Face_E06": true,
    "source.plane_6": true,
    "source.Face_E07": true,
    "source.plane_7": true,
    "source.Face_E08": true,
    "source.plane_8": true,
    "source.bank": true,
    "source.Numeral_1.triangles": true,
    "source.Numeral_1.mask": true,
    "source.Numeral_1.rim": true,
    "source.Numeral_1.fit": true,
    "source.Numeral_1.upright": true,
    "source.Numeral_1.font": true,
    "source.Numeral_2.triangles": true,
    "source.Numeral_2.mask": true,
    "source.Numeral_2.rim": true,
    "source.Numeral_2.fit": true,
    "source.Numeral_2.upright": true,
    "source.Numeral_2.font": true,
    "source.Numeral_3.triangles": true,
    "source.Numeral_3.mask": true,
    "source.Numeral_3.rim": true,
    "source.Numeral_3.fit": true,
    "source.Numeral_3.upright": true,
    "source.Numeral_3.font": true,
    "source.Numeral_4.triangles": true,
    "source.Numeral_4.mask": true,
    "source.Numeral_4.rim": true,
    "source.Numeral_4.fit": true,
    "source.Numeral_4.upright": true,
    "source.Numeral_4.font": true,
    "source.Numeral_5.triangles": true,
    "source.Numeral_5.mask": true,
    "source.Numeral_5.rim": true,
    "source.Numeral_5.fit": true,
    "source.Numeral_5.upright": true,
    "source.Numeral_5.font": true,
    "source.Numeral_6.triangles": true,
    "source.Numeral_6.mask": true,
    "source.Numeral_6.rim": true,
    "source.Numeral_6.fit": true,
    "source.Numeral_6.upright": true,
    "source.Numeral_6.font": true,
    "source.Numeral_7.triangles": true,
    "source.Numeral_7.mask": true,
    "source.Numeral_7.rim": true,
    "source.Numeral_7.fit": true,
    "source.Numeral_7.upright": true,
    "source.Numeral_7.font": true,
    "source.Numeral_8.triangles": true,
    "source.Numeral_8.mask": true,
    "source.Numeral_8.rim": true,
    "source.Numeral_8.fit": true,
    "source.Numeral_8.upright": true,
    "source.Numeral_8.font": true,
    "fbx.hierarchy": true,
    "fbx.material": true,
    "fbx.triangles": true,
    "fbx.closed": true,
    "fbx.roundover": true,
    "fbx.smooth": true,
    "fbx.map": true,
    "fbx.eight_flats": true,
    "fbx.Face_E01": true,
    "fbx.plane_1": true,
    "fbx.Face_E02": true,
    "fbx.plane_2": true,
    "fbx.Face_E03": true,
    "fbx.plane_3": true,
    "fbx.Face_E04": true,
    "fbx.plane_4": true,
    "fbx.Face_E05": true,
    "fbx.plane_5": true,
    "fbx.Face_E06": true,
    "fbx.plane_6": true,
    "fbx.Face_E07": true,
    "fbx.plane_7": true,
    "fbx.Face_E08": true,
    "fbx.plane_8": true,
    "fbx.bank": true,
    "fbx.Numeral_1.triangles": true,
    "fbx.Numeral_1.mask": true,
    "fbx.Numeral_1.rim": true,
    "fbx.Numeral_1.fit": true,
    "fbx.Numeral_1.upright": true,
    "fbx.Numeral_1.font": true,
    "fbx.Numeral_2.triangles": true,
    "fbx.Numeral_2.mask": true,
    "fbx.Numeral_2.rim": true,
    "fbx.Numeral_2.fit": true,
    "fbx.Numeral_2.upright": true,
    "fbx.Numeral_2.font": true,
    "fbx.Numeral_3.triangles": true,
    "fbx.Numeral_3.mask": true,
    "fbx.Numeral_3.rim": true,
    "fbx.Numeral_3.fit": true,
    "fbx.Numeral_3.upright": true,
    "fbx.Numeral_3.font": true,
    "fbx.Numeral_4.triangles": true,
    "fbx.Numeral_4.mask": true,
    "fbx.Numeral_4.rim": true,
    "fbx.Numeral_4.fit": true,
    "fbx.Numeral_4.upright": true,
    "fbx.Numeral_4.font": true,
    "fbx.Numeral_5.triangles": true,
    "fbx.Numeral_5.mask": true,
    "fbx.Numeral_5.rim": true,
    "fbx.Numeral_5.fit": true,
    "fbx.Numeral_5.upright": true,
    "fbx.Numeral_5.font": true,
    "fbx.Numeral_6.triangles": true,
    "fbx.Numeral_6.mask": true,
    "fbx.Numeral_6.rim": true,
    "fbx.Numeral_6.fit": true,
    "fbx.Numeral_6.upright": true,
    "fbx.Numeral_6.font": true,
    "fbx.Numeral_7.triangles": true,
    "fbx.Numeral_7.mask": true,
    "fbx.Numeral_7.rim": true,
    "fbx.Numeral_7.fit": true,
    "fbx.Numeral_7.upright": true,
    "fbx.Numeral_7.font": true,
    "fbx.Numeral_8.triangles": true,
    "fbx.Numeral_8.mask": true,
    "fbx.Numeral_8.rim": true,
    "fbx.Numeral_8.fit": true,
    "fbx.Numeral_8.upright": true,
    "fbx.Numeral_8.font": true,
    "roundtrip.DiceBodyD8": true,
    "roundtrip.Numeral_1": true,
    "roundtrip.Numeral_2": true,
    "roundtrip.Numeral_3": true,
    "roundtrip.Numeral_4": true,
    "roundtrip.Numeral_5": true,
    "roundtrip.Numeral_6": true,
    "roundtrip.Numeral_7": true,
    "roundtrip.Numeral_8": true,
    "fbx.geometries": true,
    "A1-2": true
  },
  "measurements": {
    "source": {
      "triangles": 1448,
      "vertices": 726,
      "volume": 0.8548893900502704,
      "normalError": 4.294308868271838e-05,
      "dimensions": [
        1.6002817153930664,
        1.6002817153930664,
        1.6002817153930664
      ]
    },
    "source.Numeral_1": {
      "triangles": 68,
      "clearance": 0.0343033,
      "curveError": 0.0003252,
      "areaError": 0.0004139
    },
    "source.Numeral_2": {
      "triangles": 253,
      "clearance": 0.0337152,
      "curveError": 0.0007004,
      "areaError": 0.0009679
    },
    "source.Numeral_3": {
      "triangles": 442,
      "clearance": 0.0732926,
      "curveError": 0.0007275,
      "areaError": 0.0020937
    },
    "source.Numeral_4": {
      "triangles": 84,
      "clearance": 0.0522637,
      "curveError": 0.0005595,
      "areaError": 0.0008534
    },
    "source.Numeral_5": {
      "triangles": 288,
      "clearance": 0.0406873,
      "curveError": 0.0007558,
      "areaError": 0.0019076
    },
    "source.Numeral_6": {
      "triangles": 475,
      "clearance": 0.0672024,
      "curveError": 0.0007793,
      "areaError": 0.0028809
    },
    "source.Numeral_7": {
      "triangles": 103,
      "clearance": 0.039798,
      "curveError": 0.0006122,
      "areaError": 0.0004288
    },
    "source.Numeral_8": {
      "triangles": 585,
      "clearance": 0.0748798,
      "curveError": 0.0007431,
      "areaError": 0.0030667
    },
    "fbx": {
      "triangles": 1448,
      "vertices": 726,
      "volume": 0.8548893900502704,
      "normalError": 8.880458499563653e-05,
      "dimensions": [
        1.6002817153930664,
        1.6002817153930664,
        1.6002817153930664
      ]
    },
    "fbx.Numeral_1": {
      "triangles": 68,
      "clearance": 0.0343033,
      "curveError": 0.0003252,
      "areaError": 0.0004139
    },
    "fbx.Numeral_2": {
      "triangles": 253,
      "clearance": 0.0337152,
      "curveError": 0.0007004,
      "areaError": 0.0009679
    },
    "fbx.Numeral_3": {
      "triangles": 442,
      "clearance": 0.0732926,
      "curveError": 0.0007275,
      "areaError": 0.0020937
    },
    "fbx.Numeral_4": {
      "triangles": 84,
      "clearance": 0.0522637,
      "curveError": 0.0005595,
      "areaError": 0.0008534
    },
    "fbx.Numeral_5": {
      "triangles": 288,
      "clearance": 0.0406873,
      "curveError": 0.0007558,
      "areaError": 0.0019076
    },
    "fbx.Numeral_6": {
      "triangles": 475,
      "clearance": 0.0672024,
      "curveError": 0.0007793,
      "areaError": 0.0028809
    },
    "fbx.Numeral_7": {
      "triangles": 103,
      "clearance": 0.039798,
      "curveError": 0.0006122,
      "areaError": 0.0004288
    },
    "fbx.Numeral_8": {
      "triangles": 585,
      "clearance": 0.0748798,
      "curveError": 0.0007431,
      "areaError": 0.0030667
    }
  },
  "unityValidated": false,
  "fileSha256": {
    "dice_d8.blend": "b3cf52a4724171dfdef0c30f20e70bde18396d042e125572f9b62ce6f33a4ea3",
    "dice_body_d8_v117.fbx": "58fe26c6ce1360a094330b735e3627d670bdd9856b4cd3d6327db5a40cdad20e",
    "dice_numerals_v117.fbx": "dbea52de424e1e53d6753605da5ea942a6f16aea50d2449ca311b0ffb3853e4d",
    "face_map_d8.json": "462f63bbd6708269ad2c9bb57857b05764b5a0f33852cdee1d7368920d3bee29",
    "export_preset.json": "1eeaf22b6962aa142d36d0cb61ad45532724fd304c949f78d34cb440f25c9796",
    "NotoSansSC-Bold.otf": "d1961be1161ea1be08496c920862d06ea5c23a757628f4fd69368de1d9f51bed",
    "verify_d8.py": "e292eb716b7c3dba11f9de5f31bab9fe4a06263c10ae36570c74872dd297ab8e",
    "build_d8.py": "f364801fd66022558d2ae44400a40adef19c39bfbc41c7d6127b98439e66e9d7"
  },
  "geometrySha256": {
    "DiceBodyD8": "97f82b03f2cf3122abdb67160db209600d809efc8d150285b347155a28f83e21",
    "Numeral_1": "86e114c84a39ae0d15090bae9a058acfe0d21f633218aa721b102fcda8e5883d",
    "Numeral_2": "d54f7b218b9bacc070639898a1dee8546f9d751c199ab676e4efc6abfb3317a6",
    "Numeral_3": "06fcafee1dbbd22ee6bd87943630607072200d70cb8a9bfbeb95eb3b1fd89e3a",
    "Numeral_4": "16b16bab2ca2783844cea018ff1616d34ef1ba8ff44ffd0ff48326c6a70a33c8",
    "Numeral_5": "d28ec75353d09d7b1c8c554464f43e592c4531e25b0d227fd6629a3f024ba575",
    "Numeral_6": "d5675d89e1d574e1dfce1673d58c55749792c05da56f60ce62a3c6256d5edcb7",
    "Numeral_7": "011dd4ec807cb3b553480c04ee96e6dc2df09ca9edeebdcc0823f1b9929a074f",
    "Numeral_8": "b91374459a8c9da50471161340dcbac2f3e39b99a811128210e0fb8e920107fb"
  },
  "meshSha256": "a23c40823e6519daed1bbb7df0de09b856ce710b5de2a51e68bb1dc573fe976b",
  "importedMeshSha256": "64e5d302f0d8a2185b9c9ddbe0777b090735d377a17bd2ca0782fff3b9813c49",
  "previousMeshSha256": "a23c40823e6519daed1bbb7df0de09b856ce710b5de2a51e68bb1dc573fe976b",
  "passed": true,
  "count": 158
}
```
<!-- /A1-JSON -->

</details>

