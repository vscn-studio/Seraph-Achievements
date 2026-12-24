# 成就图标

所有发行图标均为 48 × 48 透明 PNG。窗口和卡片的背景由原版界面提供，图标自身没有背景板、边框或状态角标。

绘制流程参照 `Seraph Technology Tree` 的模型与贴图构图方式。从原版游戏和整合包读取模型及贴图，逐项设置视角、材质、姿势、摆放和遮挡。蛋等物件还会按原始贴图配色重绘轮廓。

- `compositions.txt` 记录各成就的物件组合和绘制顺序。
- `achievement-sources.json` 记录原始模型、贴图、视角和摆放尺寸。
- `svg` 保存每枚图标的独立像素图稿。
- `../scripts/illustrations.py` 生成 PNG、SVG 和来源记录。
- `../scripts/preview.py` 生成总览及附名称的放大预览。预览的衬底仅用于查看，不会写入图标。

在仓库根目录执行以下命令。第一条检查现有图稿，第二条生成预览。修改构图后，执行 `python -X utf8 scripts/illustrations.py` 覆盖 PNG、SVG 和来源记录，再重新检查。

```powershell
python -X utf8 scripts/illustrations.py --check
python -X utf8 scripts/preview.py
```

可通过 `VS_GAME` 和 `VS_PACK` 指定游戏与模组目录。素材生成需要 Pillow。检查会验证每枚图标的透明留白、图层边界、独立图案，以及 PNG、SVG 和来源记录与脚本的一致性。

预览脚本使用 Windows 的微软雅黑和 Consolas。更换素材时，同步核对[素材声明](../ASSET-CREDITS.md)和[来源索引](../THIRD-PARTY-NOTICES/SOURCES.txt)。图稿和图标不在本项目 MIT 授权范围内。
