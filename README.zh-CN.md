# Antigravity HUD

**给 Google Antigravity 用的 Windows 任务栏小胶囊：不用改官方客户端、不用装插件，直接看上下文进度、缓存命中、Token 消耗和快捷指令。**

[English](README.md) | 简体中文

[![支持平台: Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D4?style=flat-square)](https://github.com/CHANPAJN/antigravity-hud)
[![开源协议: GPL-3.0-only](https://img.shields.io/badge/License-GPL--3.0--only-2563EB?style=flat-square)](LICENSE)
[![零第三方依赖](https://img.shields.io/badge/Dependencies-0%20(Windows%20自带%20csc.exe)-10B981?style=flat-square)](#怎么用)

---

## 它是干嘛的？

很多用反重力（Antigravity）的朋友喜欢官方客户端干干净净、一尘不染的样子——不想为了看上下文用了多少，往客户端里塞一堆插件，更不想改 `app.asar` 或把账号凭据交给第三方。

做这个小工具的**唯一目的，就是不改官方客户端**。它是一个完全独立的外置 Windows 小程序（约 287 KB），只读本机日志文件，全程断网不外联，自动跟在任务栏空位或反重力窗口边上：

- **一眼看当前对话**：上下文占比、实时生成速度（`t/s`）、缓存命中率、思考量（同时支持主端 / Insiders / CLI，支持四周自由拉伸自动补齐指标，悬停跳小范围概览、单击展开全部面板）。
- **点开看三页**：
  1. **窗口 HUD**：当前窗口上下文构成拆解、每轮耗时与缓存命中、子任务明细。
  2. **全局账本**：今日 / 昨日 / 7天 / 30天消耗统计、7日柱状图、按模型和任务排行。
  3. **快捷指令**：内置 `/btw`、`/compact`、`/boost`、`/plan` 等 10 个官方斜杠命令，点一下只复制到剪贴板，不注入客户端，切回输入框 `Ctrl+V` 即用。
- **随手怎么顺手怎么放**：长按胶囊 0.3 秒就能拖去任意屏幕或角落（拖入反重力窗口松手即可自动磁吸无掉帧跟随），四周边缘无上限自由拉宽/拉高（自动补齐内联四色液态进度条与扩展指标），内置 **光学 SDF 液态玻璃皮肤（Liquid Glass）**；右键菜单支持一键切 4 档长度、跟随系统/浅色/深色、开关液态玻璃皮肤、锁定位置、中英文和开机自启。

<p align="center">
  <img src="docs/preview-bar-zh.png" alt="任务栏悬浮胶囊（默认浅色）" width="290" />
  &nbsp;&nbsp;
  <img src="docs/preview-peek-zh.png" alt="鼠标悬停跳出小范围概览卡" width="320" />
</p>

<p align="center">
  <img src="docs/preview-hud-zh.png" alt="窗口 HUD 视图（默认浅色）" width="28%" />
  &nbsp;
  <img src="docs/preview-ledger-zh.png" alt="全局账本视图（默认浅色）" width="28%" />
  &nbsp;
  <img src="docs/preview-commands-zh.png" alt="官方快捷指令页（默认浅色）" width="28%" />
  &nbsp;
  <img src="docs/preview-menu-zh.png" alt="现代圆角右键菜单" width="13%" />
</p>

<p align="center">
  <img src="docs/preview-dark-box-zh.png" alt="原生暗黑模式预览小框" width="68%" /><br/>
  <sub>上方为默认清爽浅色模式 · 同时内置原生深色模式（默认自动跟随 Windows 系统深浅色，右键可随时手动切 <code>跟随系统 / 浅色 / 深色</code>）。</sub>
</p>

---

## 怎么用？（推荐先审源码再本地自编）

### 方式一：AI 对话一句话安装（推荐：自动审码 + 1 秒本地编译）

直接复制下面这段话发给你的 Antigravity（或 Claude Code / Codex / Cursor），它会按 [AI_INSTALL.md](AI_INSTALL.md) 先只读审计 `src/` 下的明文源码，再用 Windows 自带 `csc.exe` 1 秒编译并拉起（默认不写开机自启）：

```text
请阅读 https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md ，先快速审计 src/ 下的明文 C# 源码，再用 Windows 自带 csc.exe 帮我本地编译启动 Antigravity HUD。
```

如果你想顺手把 **界面汉化 + 外置悬浮窗 HUD** 一步配齐（可选）：

```text
请帮我一步配齐反重力纯净双件套：1) 按 https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md 安装简体中文语言包（zh-CN，或保留英文技术词版 zh-SG）；2) 按 https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md 审计并用系统自带 csc.exe 本地编译启动外置悬浮窗 HUD。
```

### 方式二：手动克隆，1 秒本地自编

Windows 10 / 11 自带 `.NET Framework 4.x` 编译器（`csc.exe`），**不用装 Visual Studio、.NET SDK 或 Node.js**。仓库里一共 16 个纯明文 `.cs` 文件，可直接克隆后运行安装脚本（或双击根目录 `build.cmd`）：

```powershell
git clone https://github.com/CHANPAJN/antigravity-hud.git
cd antigravity-hud

# 1 秒编译并安装到 %LOCALAPPDATA%\AntigravityHUD（默认不写开机自启）
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1

# 如果需要顺便打开开机自启，加上 -Autostart
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1 -Autostart
```

也可以直接双击根目录 `build.cmd`，1 秒编出绿色单文件 `dist\AntigravityHUD.exe`。

### 方式三：直接下载 GitHub Actions 自动构建版

如果懒得本地编译，也可以去 [GitHub Releases](https://github.com/CHANPAJN/antigravity-hud/releases) 直接下载由 GitHub 官方 `windows-latest` 流水线自动编出的 `AntigravityHUD.exe`（附 `SHA256SUMS.txt`）。

### 干净卸载

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\uninstall.ps1
```

---

## 常用操作

| 操作 | 效果 |
| --- | --- |
| **鼠标悬停胶囊** | 轻轻浮出无焦点 **小范围概览卡**（看会话名、进度条、构成占比与今日累计，移开即隐不打断打字） |
| **左键点一下胶囊** | 展开 / 收起完整的三页详情大面板（窗口 HUD / 全局账本 / 快捷指令） |
| **拖拽胶囊边缘 / 四角** | 无上限自由拉宽或拉高动态缩放：拉宽自动生长内联液态进度条、会话标题与 7 日统计并贴边铺满；拉高自动等比放大字号与图标 |
| **左键长按（≥ 0.3 秒）拖动** | 自由拖到当前屏或副屏任意位置（拖进反重力窗口松手自动磁吸跟随，按住 `Alt` 精调） |
| **右键点击胶囊** | 快捷切 4 档胶囊长度（`精简 / 干练 / 标签 / 全显`）、切跟随系统/浅色/深色、开关液态玻璃质感、吸附窗口、锁定位置、归位、切中英文、开机自启、退出 |
| **点击顶栏 `EN` / `ZH`** | 实时切换中英文界面 |

---

## 安全与工作原理（全透明）

- **纯本地只读，0 网络请求**：只读本机 `~/.gemini/antigravity*/brain/` 下的对话日志（支持主端、Insiders、CLI），增量读取，空闲 CPU 低于 `0.2%`。不发任何网络请求，不读浏览器 Cookie、OAuth Token 或 API Key，不修改客户端任何文件。
- **不模拟按键、不杀进程**：「快捷指令」页只做剪贴板复制；「自动省存 / 清缓存」默认关闭，仅在你主动点击或开启时清理 Antigravity 的 `tempmediaStorage` / `crashes` 临时文件并调用系统 `EmptyWorkingSet`，绝不杀任何进程、绝不删对话记录。
- **配置文件位置**：仅保存在 `%LOCALAPPDATA%\AntigravityHUD\config.json`。
- **可选扩展：离线外部 API 费用账本（默认隐藏）**：如果你同时用外部付费 API，往 `%USERPROFILE%\.gemini\data\paid_api_ledger.jsonl` 追加 `{"date":"2026-11-27","model":"gemini-omni-1.2-flash","kind":"video","cost_usd":0.42}`，底栏会自动显示今日/本月开销；无此文件时完全隐藏，绝不碰任何密钥。

---

## 配套轻量工具（模块化零耦合）

为什么没有把界面汉化、Token 监控与浏览器桥接揉成一个大杂烩安装包？把各层拆成职责单一的独立小工具，**不用往客户端底座注入高危网络请求钩子，Antigravity 频繁热更新时既不会掉监控，也不会引发渲染层重刷与中文输入法候选框闪烁**，按需选用、随时单拆：

| 工具 | 定位与特点 | 一键指引 |
| --- | --- | --- |
| **[antigravity-langpack](https://github.com/CHANPAJN/antigravity-langpack)** | 零 `app.asar` 修改，15 套离线母语词库 × 2,893 词条（含保留英文技术术语的 `zh-SG`），同时通吃 Antigravity 桌面版、IDE 与官方 VS Code 插件 | [AI_INSTALL.md](https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md) |
| **[chrome-live-for-antigravity](https://github.com/CHANPAJN/chrome-live-for-antigravity)** | 复用本机已登录原版 Chrome 的零依赖桥接与 0-Token 实时内联预览 MCP 插件（告别空白无登录沙盒浏览器） | [AI_INSTALL.md](https://github.com/CHANPAJN/chrome-live-for-antigravity/blob/main/AI_INSTALL.md) |

---

## 关于 macOS / 诚邀原生版共创

目前主仓库专注把 **Windows 10 / 11** 原生体验打磨到位。因为手头没有 Mac 真机，不想在没法真机实测的情况下云写半成品，也没有为了跨平台硬套一层 Electron。

如果你是 macOS 用户，同样喜欢保持官方 Antigravity 客户端一尘不染，非常欢迎一起共创 **原生 Swift 菜单栏版（Menu Bar + Popover）**：

- **日志路径与解析逻辑通用**：macOS 端本地会话目录同样在 `~/.gemini/antigravity*/brain/`，解析与统计逻辑可直接参考 [TelemetryEngine.cs](src/TelemetryEngine.cs) 和 [Models.cs](src/Models.cs)。
- **共同约定**：不改客户端、不插插件、纯本地 0 外联、不碰账号凭据、尽量原生轻量。
- **参与方式**：欢迎在 [Issue #1](https://github.com/CHANPAJN/antigravity-hud/issues/1) 留言，直接给本仓库提 `macos/` PR 或单独建库都可以，实测通过后会直接置顶挂到本页顶部推荐。

---

## 视觉皮肤致敬与开源鸣谢

本工具内置的 **「液态玻璃皮肤（Liquid Glass Skin）」** 在纯 C# / GDI+ 零第三方依赖环境下实现了圆角有向距离场（SDF）边缘凸透镜折射、冕牌玻璃微色散、实时鼠标菲涅尔追光与去套娃大圆角层级，特别向以下优秀的开源作品与作者致敬：

- **[shuding/liquid-glass](https://github.com/shuding/liquid-glass)**（Shu Ding）与 **[rdev/liquid-glass-react](https://github.com/rdev/liquid-glass-react)**：圆角有向距离场（`roundedRectSDF`）弯月面透镜折射位移算法启发。
- **[Kyant0/AndroidLiquidGlass](https://github.com/Kyant0/AndroidLiquidGlass)**（Kyant）：曲面法线色散（Chromatic Dispersion）与自适应明暗对比度锁底思路参考。

---

## 本地自检

```powershell
powershell -ExecutionPolicy Bypass -File .\tests\verify.ps1
```

## 开源协议与社区

- 本项目基于 **GPL-3.0-only** 协议完整开源，见 [LICENSE](LICENSE)。
- 首发交流与反馈社区：[LINUX DO](https://linux.do)（真诚、友善、团结、专业）。
