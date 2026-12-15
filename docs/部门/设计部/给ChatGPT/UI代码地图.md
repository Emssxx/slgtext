# 潜識空間 · UI 代码地图（给 ChatGPT 看）
日期：2026-12-15 ｜ 维护：设计部（UI 有大改时更新）

> 用法：先读这一页，了解游戏里有哪些界面、在屏幕哪里、长什么样。
> 想看某个界面的具体实现，再到同目录的 `UI代码合集.md` 里按脚本名搜。
> 这是只读资料：**不用写代码，也不要改代码**。你的任务是根据这些信息出美术方案或素材。

---

## 1. 最重要的一点：现在的 UI 几乎全是「代码画」的

- 所有面板、边框、图标、天数数字、气泡都是脚本在游戏运行时生成的，**不使用任何美术图片**。
- 所以「改 UI 美术」通常意味着：你画一套图 → 代码助手把「代码画的部分」换成你的图。
- 出 UI 素材时请注明：替换的是下面哪一个元素、对应哪个脚本。

## 2. 统一风格（`UiStyle.cs`，「ABA 监控终端」风格）

| 用途 | 颜色 | 色值 |
|---|---|---|
| 常态 / 在线（主色，淡绿） | Green | #B8FFC7 |
| 异常 / 警告（标签、边框） | Red | #E8322B |
| 红色文字 | RedText | #FF6B61 |
| 注意 | Yellow | #FFE36B |
| 中性 | Gray | #8E9490 |
| 标签上的深色字 | Ink | #0B0C0E |
| 面板底色 | Panel | #0A0B0D，不透明度 90% |
| 正文 / 次要文字 | TextMain / TextSub | #E6E8E3 / #C2C9C4 |

- **识别框**：深色半透明底 + 1.5 像素细边框，直角。
- **标签**：贴在框左上角的实心色块，里面是等宽英文小写字，例如 `event_log : day_12`、`comm_link : 名字`。字号 13，高 20。
- **字体**：英文用 Courier Prime（等宽），中文 / 日文回退到 Noto Sans SC / JP。
- **系统行**：以 `>> ` 开头。
- **资源状态色**：充足 = 淡蓝；平时 = 淡绿；不足 = 淡黄，并不规则闪烁。
- **参考分辨率**：1920×1080，界面坐标以左下角为原点。

## 3. 通用动画（多个界面共用）

| 动画 | 在哪 | 效果 |
|---|---|---|
| 浮窗展开 | `UiPopup.cs` | 细线从起点（按钮或目标）伸到浮窗左上角 → 拐成水平变成上沿 → 浮窗往下展开 |
| 四角框展开 / 收回 | `HudToasts.cs`、`HoverInfo.cs`、`BlueprintInbox.cs` | 四个发光的角从中心展开到四角，背景板跟着角走；消失时倒放 |
| HP 故障效果 | `HoverInfo.cs` | 生命越低：绿 → 黄 → 红，抖动越大，黄黑电流闪烁越频繁 |
| 死亡标记 | `HoverInfo.cs` | 四条线从四角往中心延伸 → 每行文字从左到右划掉 → 淡出 |
| 事件横幅 | `ScreenEffectManager.cs` | 红色细边 + 红标签 `anomaly : space_warp` + 大字；先画一条横线，再上下展开 |
| 显像管开关机 | `TerminalConsole.cs` | 一条亮线展开 / 收拢，带扫描线和偶发闪烁 |

## 4. 屏幕布局：哪个位置是谁

| 位置 | 界面 | 脚本 | 内容 |
|---|---|---|---|
| 上方正中 | 天数 | `HudLayout.cs` + `SegmentDisplay.cs` | 电子表段码字「数字 + DAY」，右斜，带发光和残影 |
| 右上角 | 天气浮窗 | `WeatherPanel.cs` | 左列：雨 / 雪 / 风 / 冰雹符号；右边：气温段码数字（正常绿、寒冷蓝、炎热红） |
| 右上角（天气浮窗下面） | 任务汇报 | `HudToasts.cs` | `build : done`、`objective : done`，四角框动画 |
| 左侧 | 资源栏 | `ResourceHud.cs` + `ArcGauge.cs` | 电力 / 净化水 / 木材 / 石头 / 矿石：24 格圆形刻度环 + 中间发光符号，不写字 |
| 右下角 | 底部任务栏 | `HudDock.cs` | 按钮 crew / logs / events / goals / build，点了弹出浮窗，多个浮窗并排不遮挡 |
| 任务栏的浮窗 | 目标、事件、日志、幸存者 | `NpcTaskPanel.cs`、`EventLogManager.cs`、`LogManager.cs`、`NpcListPanel.cs` | 目标完成时打勾 + 划线 |
| 左下角 | 位置浮窗 | `HoverInfo.cs` + `CellInfo.cs` | 标签 `location` + 鼠标所在格子的地形和资源 |
| 左下角（位置浮窗上面） | NPC 找你有事 | `BlueprintInbox.cs` | 头像（四角框）+ 闪烁的黄色感叹号 + 一句话 |
| 左下角 | NPC 对话窗口 | `NpcChatWindow.cs` | 上方：头像、姓名、状态条、词条；中间：聊天气泡（NPC 灰框在左，玩家绿框在右）；下方：`> ` 输入框；可拖动 |
| 跟着 NPC | 悬停锁定框 | `HoverInfo.cs` | 四个角框住 NPC，信息写在左上角外面 |
| 跟着 NPC | 头顶气泡 | `NpcSpeechBubble.cs` | 世界空间气泡，背景和小尾巴由代码生成 |
| 点场景物体 | 信息浮窗 | `WorldClickRouter.cs` | 点 NPC → 对话窗口；点敌人、建筑、资源 → 信息浮窗 |
| 全屏 | 终端机 | `TerminalPanelUI.cs` + `TerminalConsole.cs` | 老电脑命令台：等宽绿字、扫描线、BIOS 开机滚动、数字键菜单 |
| 面板 | 仓库 | `StoragePanelUI.cs` | 物品列表（I 键开关） |
| 全屏 | 屏幕效果 | `ScreenEffectManager.cs` | 闪色、震动、事件横幅 |
| 主菜单场景 | 主菜单 | `MainMenuController.cs` | 标题、开始、AI 选择、语言、地图种子 + 小地图预览（目前是代码生成的临时界面，可以整体换美术） |

## 5. 代码画的图标（可以换成手绘素材的候选）

- 资源符号：闪电、水滴、树、石头、晶体（`ResourceHud.cs`）
- 天气符号：雨滴 1 / 2 / 3 滴、雪花、测风袋（三档角度）、冰雹 = 空心六边形 + 雪花（`WeatherPanel.cs`）
- 段码数字和字母（`SegmentDisplay.cs`）
- 四角框的角、浮窗边框（`UiStyle.cs`、`UiPopup.cs`）
- 头顶气泡背景和尾巴（`NpcSpeechBubble.cs`）
- 主菜单整体（`MainMenuController.cs`）

UI 素材建议规格：透明 PNG；图标给出 1920×1080 下的显示尺寸（像素）；如果要随状态变色，**画成白色**，由代码上色。

## 6. 没有收进合集的

- 旧界面：`BuildButton.cs`、`BuildModeToggle.cs`（已被底部任务栏取代）。
- 调试界面：`AIModelDebugUI.cs`、`DebugSanityPanel.cs`。
- 建造模式的界面写在 `BlueprintDesigner.cs` 里（2570 行，和建造逻辑混在一起），需要时单独找设计部要。
- `LocalizationManager.cs`：中日翻译表，和画面无关。
