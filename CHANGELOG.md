# 更新日志 / Changelog

## 26.12.2 — 2026-12-26

### 中文

- 成就达成时，解锁者会听到原版传说的钟声和书写声。连续解锁时，音效按提示顺序播放。重新同步已有进度时不会重播。

### English

- Players now hear the game's lore bell and writing sounds when they unlock an achievement. Sounds follow the banner order and stay silent when existing progress syncs.

## 26.12.1 — 2026-12-24

### 中文

- 修复其他界面输入 L 时可能误开成就窗口的问题，移除全局按键兜底监听。

### English

- Removed the global keydown fallback that could open the achievement dialog while typing L in another interface.

## 26.12.0 — 2026-12-24

### 中文

- 初始版本收录 201 项成就，分为 11 章、67 个分支。随已启用的模组和传说设置显示对应条目。
- 按 L 打开原版风格窗口，左侧滚动浏览卡片，右侧查看详情。顶部可用多个关键词筛选。
- 每项成就配有独立的 48 × 48 透明图标。达成后在屏幕顶部和聊天栏提示，进度按玩家保存。
- 重新进入世界时复用已注册的快捷键。客户端等待连接就绪后请求进度，收到首次同步前会重试。搜索框输入 L 时保留窗口。
- 修复使用 L 打开窗口时，同一次按键的字符事件会在搜索框自动输入「l」的问题。
- 发行包附带许可范围、更新日志、图标来源记录及第三方声明。

### English

- The initial release includes 201 achievements across 11 chapters and 67 branches. Entries follow enabled mods and the world's lore setting.
- Press L to open a native dialog with a scrollable card list, detail panel and multi-term search.
- Each achievement has a distinct transparent 48 × 48 icon. Unlocks appear in a discovery banner and chat. Progress is saved per player.
- The client reuses the registered hotkey across world reloads and retries the initial progress request once connected. Typing L in the search field keeps the dialog open.
- Fixed the opening L keystroke also inserting a character into the search field.
- The package includes the license scope, changelog, icon provenance and third-party notices.
