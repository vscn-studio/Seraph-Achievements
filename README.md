# 炽天使：成就

[English](README_en.md) · [更新日志](CHANGELOG.md) · [素材说明](ASSET-CREDITS.md) · [版权声明](LICENSE)

按 **L** 并排查看生存统计和成就记录。从捡起第一块燧石，到开着机车出发，目录共收录 13 章、240 项成就。游戏会根据已启用的模组和世界传说设置显示适用的条目。只玩原版也可以使用。

[按章节浏览成就清单](docs/achievements.md) · [按模组 ID 查看表格（CSV）](docs/achievements.csv)

## 安装

适用于《复古物语》1.22.3 起的版本。将 `vssamod-26.12.0.zip` 放入游戏数据目录的 `Mods` 文件夹，无需解压。更换版本时请先移出同一模组的旧包。多人游戏的服务端和每位玩家都需要安装相同版本。

## 查看记录

- **左侧的生存统计**列出生存时长、行程、采集、建造和战斗等数据。向下滚动可以查看分类明细。
- **右侧的成就记录**可按名称、条件、章节和模组搜索。多个关键词用空格分隔，支持中英文混搜。输入 `sharp 燧石` 可找到「金石初鸣」。选择一项可查看进度、条件和来源。
- **新成就**会在右下角和聊天栏中提示。点击弹窗或聊天中的成就名即可定位到详情。鼠标被游戏锁定时，按住 **Alt** 再点击。

图标由客户端使用当前世界的物品和方块生成。步行、阅读等挑战用相关物品表示。可以用多种材料达成的成就只展示一个示例，具体要求以文字为准。「此卷已毕」只要求完成当前可见的其余成就。

## 存档

成就进度按玩家保存在各世界的 `vssamod:journal` 中。生存统计按玩家保存在服务端的 `ModConfig/vssamod-lifetime-stats.json`，同一数据目录下的世界共用累计值。备份或迁移时请同时保留世界存档和统计文件。

## 从源码构建

在仓库根目录使用 PowerShell 7 和 .NET 10 SDK。将 `VS_GAME` 设为包含 `VintagestoryAPI.dll` 的游戏安装目录。发布包使用最低支持版本 1.22.3 构建。

```powershell
$env:VS_GAME = 'D:\MVL\Release\1.22.3'
./build.ps1
dotnet run --project tests/Rules.Tests -c Release
dotnet run --project tests/Gui.Tests -c Release -- artifacts/vssamod-26.12.0.zip
```

构建包位于 `artifacts/`。脚本不会自动安装。

© 2026 HansJack。非官方玩家模组，项目原创内容保留所有权利。
