# 炽天使：成就

[English](README_en.md) · [更新日志](CHANGELOG.md) · [素材与授权](ASSET-CREDITS.md)

HansJack 为《复古物语》制作的成就模组。模组 ID 为 `vssamod`，当前版本为 `26.12.6`。

## 安装与使用

将 `vssamod-26.12.6.zip` 直接放入游戏数据目录的 `Mods` 文件夹。多人游戏的客户端和服务端都要安装相同版本。模组声明的最低游戏版本为 1.22.7，开发环境使用 1.22.8。

进入世界后按 **L** 打开成就记录。滚动左侧列表，选中卡片即可在右侧查看条件、进度、趣味文本和来源。顶部搜索框支持成就名、条件、趣味文本、章节、分支、成就 ID、模组 ID 和名称。用空格分隔多个关键词可同时匹配，例如 `原版 燧石`。

成就目录共 13 章、80 个分支、240 项，包含原版内容及对应测试整合包 152 个模组的挑战。每项成就都有独立图标，名称混用短句、问句、口语和典故。可选模组无需全部安装。客户端和服务端启用的模组以及世界传说设置决定可见条目。「此卷已毕」只统计当前启用的其余成就。

窗口左侧会显示玩家在所有世界中的生存统计，包括生存时长、放置与挖掘方块、交互、击败生物、骑乘、死亡、徒步和游泳。统计按玩家保存于服务端模组配置，创造模式不计入。

铁路挑战按轨道、动力、车厢、信号和工具分组。写着「获得」的条件只核对随身物品，交易或拾取也算。辅助模组的场景挑战以卡片上的具体条件为准。升级时请同时更换两端的旧包，已解锁的成就按原 ID 保留。

达成时，右下角弹出带图标、名称和条件的卡片，并播放原版新手教程的成功音效。最多同时显示 3 张，其余按顺序排队。每张完整停留 5 秒，再用 0.5 秒淡出。同一批弹出的卡片只响一次。鼠标锁定时按住 **Alt**，左键点击卡片即可打开成就记录，清除搜索并定位到该成就。

同批达成的成就会合并成一条聊天消息。点击其中任意成就名，即可定位到对应卡片并查看条件。服务端按玩家将进度保存到世界中的 `vssamod:journal`。重新同步已有进度时不会重复发送聊天提示、弹窗或播放音效。

## 构建与检查

使用 PowerShell 7、支持 .NET 10 的 SDK 和游戏安装目录。在仓库根目录执行，可按本机情况更改路径。

```powershell
$env:VS_GAME = 'D:\MVL\Release\1.22.8'
dotnet build SeraphAchievements.slnx -c Release
dotnet run --project tests/Rules.Tests -c Release
dotnet run --project tests/Gui.Tests -c Release
./build.ps1
```

只需打包时，可直接执行 `./build.ps1 -VsGamePath $env:VS_GAME`。产物位于 `artifacts/vssamod-26.12.6.zip`。打包使用现有 PNG，无需生成图稿。脚本只写入本地构建目录，不自动安装。

| 目录 | 内容 |
| --- | --- |
| `src/` | 客户端、服务端、同步协议和[成就目录](src/achievements.txt) |
| `assets/vssamod/` | 游戏加载的语言文件和图标 |
| `icons/`、`scripts/` | [图稿、素材来源和生成方法](icons/README.md)，以及整合包覆盖检查 |
| `tests/` | 规则测试、原版列表测试和测试服务器注册表导出工具 |

使用 `python -X utf8 scripts/coverage.py <整合包ZIP所在目录>` 比对整合包和成就目录，结果写入 `artifacts/achievements.csv`。脚本忽略本模组自身。需要核查物品和实体代码时，可在独立测试服务器加载 `tests/RegistryProbe/bin/Release/net10.0/RegistryProbe.dll`，再把生成的 `check` 目录作为第二个参数传入。

## 许可

[MIT 许可证](LICENSE)仅适用于 HansJack 自有的代码和文档。图标、图稿、游戏和第三方素材及其衍生内容不在此范围。再分发前请查阅[素材声明](ASSET-CREDITS.md)和[来源索引](THIRD-PARTY-NOTICES/SOURCES.txt)。
