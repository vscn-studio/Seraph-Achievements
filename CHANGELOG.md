# 更新日志 / Changelog

## 26.12.8 — 2026-12-26

**中文**

- 移除成就窗口标题文字，避免重复显示模组名称。
- 生存统计改为游戏设置中快捷键列表同款的单列配置控件，使用原生悬浮高亮并支持滚动查看全部统计。
- 调整两个窗口的并排间距，避免统计窗口与成就窗口重叠。
- 移除成就窗口顶部的完成数量文本，保留简洁的搜索区域。
- 修正统计条目在裁剪区域中的坐标，避免内容整体向下偏移并确保滚动列表正确显示。
- 移除成就搜索框上方为旧标题预留的空白，并同步上移列表区域。
- 增加两个窗口的实际间距，放大统计文字，并仅在统计内容超出可视区域时显示滚动条。
- 修复放置、开采、交互和骑乘等事件因代码解析失败而不累计的问题，生存时长现在显示到秒。
- 恢复右侧“成就记录”窗口标题，并为统计列表增加左右内边距，避免文字贴住边框。
- 修复生存时间使用错误时间单位导致长期不累计的问题，`/gm 1` 生存模式现在会正常记录。

**English**

- Removed the achievement window title text to avoid repeating the mod name.
- Changed survival statistics to the native single-column configuration list used by the key controls, including its hover highlight and scrolling.
- Adjusted the side-by-side window spacing to prevent the statistics and achievement windows from overlapping.
- Removed the completion count from the top of the achievement window to keep the search area uncluttered.
- Corrected the statistics row coordinates inside the clip area so the list no longer shifts downward and scrolling displays the proper rows.
- Removed the space above the achievement search field that was reserved for the old title and moved the list up with it.
- Increased the physical gap between the windows, enlarged statistics text and only show the scrollbar when the statistics exceed the visible area.
- Fixed placement, mining, interaction and riding events being skipped when their codes could not be resolved. Survival time now displays seconds.
- Restored the “Achievements” window title and added horizontal padding to the statistics list so text no longer touches the frame.
- Fixed survival time using the wrong time unit. Survival mode selected with `/gm 1` now records time correctly.

## 26.12.7 — 2026-12-26

**中文**

- 聊天成就提示改用原生 VTML 字体与宽度排版，彩色前缀和可点击成就名沿用科技树通知的排版方式，并调整分隔空隙以避免自定义字体下文字相撞。
- 补齐简体中文与英文语言键，成就窗口、搜索提示、通知和生存统计界面均可随游戏语言切换。成就名称与说明仍以中文呈现。

**English**

- Achievement chat notices now use native VTML font and width layout, following the technology tree's colored labels and clickable links. Spacing prevents text collisions with custom fonts.
- Completed Simplified Chinese and English language keys for journal controls, search hints, notifications and survival statistics. Achievement titles and descriptions remain in Chinese.

## 26.12.6 — 2026-12-26

**中文**

- 修复打开成就窗口时搜索框自动获得焦点的问题。
- 将统计与成就记录拆为左右并列的原版风格窗口。统计窗口记录跨世界生存时长、经历天数、步行、游泳、骑乘路程、离出生点最远距离、最高与最深位置，以及放置和开采方块、交互、击败生物、死亡、骑乘和传说发现次数。创造模式不计入。
- 统一成就详情图标与控件的坐标，修复详情面板错位。聊天提示使用统一字体排版，避免自定义字体下文字重叠，同时保留成就名称链接。
- 成就目录扩展至 13 章、80 个分支、240 项，覆盖原版内容和第一轮测试整合包玩法。每项成就都有独立图标。
- 调整部分成就条件，避免要求随身携带多件工具或在稀少地点大量采集。优化弹出频率，并丰富整合包挑战。
- 成就名称和趣味文本兼顾诗词意象、传统典故、剧情氛围、问句与口语调侃。

**English**

- Fixed the search field receiving focus as soon as the achievement window opens.
- Split statistics and achievement records into side-by-side windows using the game's native style. Statistics include cross-world survival time, days experienced, walking, swimming and riding distance, furthest distance from spawn, highest and deepest points, blocks placed and mined, interactions, creatures defeated, deaths, rides and lore discoveries. Creative mode is excluded.
- Aligned achievement detail illustrations and controls. Chat notifications use consistent font layout to prevent overlap with custom fonts while keeping clickable achievement links.
- Expanded the catalog to 13 chapters, 80 branches and 240 achievements covering the base game and first test pack. Every achievement has a unique illustration.
- Adjusted requirements to avoid demanding multiple carried tools or large amounts of rare terrain resources. Reduced bursts of early unlocks and expanded pack-specific challenges.
- Achievement titles and flavor text balance Chinese poetic imagery, traditional references, lore, questions and conversational humor.

## 26.12.5 — 2026-12-26

**中文**

- 修复聊天栏中成就提示的富文本显示。同批达成的成就合并为一条消息，点击任意成就名即可在成就记录中查看对应条目。
- 右下角 HUD 从 464 × 112 缩小到 360 × 80，图标恢复为 48 × 48，文字改用常规字重。保留原版新手教程背景和 5 秒停留时间。
- 成就聊天提示改由客户端显示。多人游戏请同步更新客户端和服务端，避免提示重复或缺失。

**English**

- Fixed rich text formatting in achievement chat notifications. Achievements unlocked together share one message. Click any title to open its journal entry.
- Reduced the lower-right HUD from 464 × 112 to 360 × 80, restored 48 × 48 icons and switched to regular-weight text. The vanilla tutorial background and five-second display time remain unchanged.
- The client now displays achievement chat messages. In multiplayer, update both the server and clients to avoid missing or duplicate notifications.

## 26.12.4 — 2026-12-26

**中文**

- 右下角成就提示沿用原版新手教程的 HUD 背景，移除装饰竖条和图标底板。
- 放大并加粗提示文字，按整像素对齐，添加轻微阴影，改善浅色场景和非整数界面缩放下的可读性。
- 每条提示完整停留 5 秒，再用 0.5 秒淡出。排队的提示从实际显示时开始计时。

**English**

- Achievement notifications in the lower right use the vanilla tutorial HUD background without the accent stripe or icon backdrop.
- Larger, bold text aligns to whole pixels and has a subtle shadow for better readability against bright scenery and at fractional GUI scales.
- Each notification stays fully visible for five seconds, then fades over half a second. Queued notifications start their timers when they appear.

## 26.12.3 — 2026-12-26

**中文**

- 为「第一轮测试」整合包补齐 13 个模组的挑战，新增 8 个分支、24 项成就和对应图标。现有 11 章、75 个分支、225 项成就，覆盖 152 个可选模组。旧成就 ID 保持不变。
- 铁路挑战涵盖铺轨、蒸汽动力、客货运输、信号、调度、乘车和驾驶。新增同伴搬运、蓝图、科技树、集成模组管理器与汉字搜索等触发条件。
- 成就达成改用右下角图文卡片和新手教程成功音效。移除成就的传说横幅、钟声和书写声，保留游戏本身的传说发现。
- 最多同时显示 3 张卡片，超出时排队。每张在第 3 秒结束时淡出完毕，点击可直接查看对应成就。聊天提示按内容分色。
- 服务端单独同步新解锁的成就。请同步更新客户端和服务端。

**English**

- Added 24 achievements with individual icons across eight branches for 13 more mods in the first test pack. The catalog now covers 152 optional mods with 225 entries in 11 chapters and 75 branches. Existing achievement IDs are unchanged.
- Railway challenges cover tracks, steam power, rolling stock, signals, dispatch, passenger travel and driving. New triggers include carrying another player, viewing blueprints, opening the tech tree or integrated mod manager, and finding achievements using Chinese characters.
- Unlocks now use illustrated cards in the lower right and the tutorial success sound. The lore banner, bell and writing sound remain exclusive to the game's own discoveries.
- Up to three cards appear together and the rest wait in order. Cards fade out within three seconds. Click a card to jump to its entry. Chat highlights the title and condition separately.
- The server sends fresh unlocks separately from progress. Update both clients and server.

## 26.12.2 — 2026-12-26

**中文**

- 成就达成时，解锁者会听到原版传说的钟声和书写声。连续解锁时，音效按提示顺序播放。重新同步已有进度时不会重播。

**English**

- Players now hear the game's lore bell and writing sounds when they unlock an achievement. Sounds follow the banner order and stay silent when existing progress syncs.

## 26.12.1 — 2026-12-24

**中文**

- 修复其他界面输入 L 时可能误开成就窗口的问题，移除全局按键兜底监听。

**English**

- Removed the global keydown fallback that could open the achievement dialog while typing L in another interface.

## 26.12.0 — 2026-12-24

**中文**

- 初始版本收录 201 项成就，分为 11 章、67 个分支。随已启用的模组和传说设置显示对应条目。
- 按 L 打开原版风格窗口，左侧滚动浏览卡片，右侧查看详情。顶部可用多个关键词筛选。
- 每项成就配有独立的 48 × 48 透明图标。达成后在屏幕顶部和聊天栏提示，进度按玩家保存。
- 重新进入世界时复用已注册的快捷键。客户端等待连接就绪后请求进度，收到首次同步前会重试。搜索框输入 L 时保留窗口。
- 修复使用 L 打开窗口时，同一次按键的字符事件会在搜索框自动输入「l」的问题。
- 发行包附带许可范围、更新日志、图标来源记录及第三方声明。

**English**

- The initial release includes 201 achievements across 11 chapters and 67 branches. Entries follow enabled mods and the world's lore setting.
- Press L to open a native dialog with a scrollable card list, detail panel and multi-term search.
- Each achievement has a distinct transparent 48 × 48 icon. Unlocks appear in a discovery banner and chat. Progress is saved per player.
- The client reuses the registered hotkey across world reloads and retries the initial progress request once connected. Typing L in the search field keeps the dialog open.
- Fixed the opening L keystroke also inserting a character into the search field.
- The package includes the license scope, changelog, icon provenance and third-party notices.
