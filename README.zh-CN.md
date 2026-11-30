<div align="center">

<img src="./docs/logo.svg" width="68" height="68" alt="Antigravity HUD Logo" />

# Antigravity HUD

**给 Google Antigravity 用的原生进程外监控胶囊与离线 Token 账本。**  
不改 `app.asar`、不往客户端塞插件、不碰任何账号凭据，全程断网只读本机会话日志，一眼掌握实时上下文占比、缓存命中率、多端累计账本与官方快捷指令。

<sub>全面兼容 Antigravity 正式版与 Insiders · Antigravity IDE · VS Code 官方插件版 · Antigravity CLI · Windows 10/11 · 零第三方依赖</sub>

<p>
  <a href="./README.md">English</a> ·
  <b>简体中文</b>
</p>

<p>
  <img src="./docs/badge-antigravity.svg" alt="兼容 Antigravity Stable、Insiders、IDE 与 CLI" />
  <img src="./docs/badge-vscode.svg" alt="支持 VS Code 官方插件版" />
  <a href="https://github.com/CHANPAJN/antigravity-hud/actions/workflows/ci.yml"><img src="https://github.com/CHANPAJN/antigravity-hud/actions/workflows/ci.yml/badge.svg" alt="Windows CI" /></a>
  <a href="./LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0--only-2563EB?style=flat-square" alt="GPL-3.0-only License" /></a>
  <a href="#快速上手"><img src="https://img.shields.io/badge/Dependencies-Zero%20(Windows%20自带%20csc.exe)-2F855A?style=flat-square" alt="零第三方依赖" /></a>
  <a href="https://linux.do"><img src="https://img.shields.io/badge/Community-LINUX%20DO-1C1C1E?style=flat-square&logo=linux&logoColor=34D399" alt="LINUX DO 社区" /></a>
</p>

<img src="./docs/demo-zh.gif" width="880" alt="Antigravity HUD 独立挂件磁吸跟随、悬停速览与三页详情动态演示" />

<sub>独立开源社区项目，与 Google LLC 无隶属或官方背书关系。</sub>

</div>

## 界面全景（高清细节）

<p align="center">
  <img src="./docs/bento-hero-zh.png" width="880" alt="Antigravity HUD 悬浮胶囊、版本兼容菜单与窗口 HUD 主面板" />
</p>

## 为什么做成独立外置程序？

很多日常重度使用反重力（Antigravity）的开发者喜欢保持官方客户端干净纯粹——不想为了看上下文用了多少去拆改 `app.asar`，也不想注入网络拦截钩子引发界面卡顿或中文输入法候选框闪烁。

`Antigravity HUD` 是一个约 `295 KB` 的原生 Windows 单文件小程序，完全运行在客户端进程之外：

- **一眼掌握当前窗口**：微型胶囊默认停在任务栏空位（或直接拖入反重力窗口开启 `165Hz` 磁吸无掉帧跟随），实时显示上下文进度环、生成速度（`t/s`）、缓存命中率与思考量；鼠标悬停即浮出无焦点速览卡，移开即隐不打断打字。
- **三页清晰工作台**：
  1. **窗口 HUD**：当前会话上下文四维构成拆解、逐轮缓存与耗时明细、子智能体（Subagent）联动查看。
  2. **全局账本**：离线汇总 `今日 / 昨日 / 7天 / 30天 / 全部` 用量、7 日趋势柱状图、主力模型与任务明细下钻。
  3. **快捷指令**：内置 `/btw`、`/compact`、`/boost`、`/plan` 等 10 个官方斜杠命令，点击仅做纯剪贴板复制（不模拟按键注入），上下文 ≥ 75% 时自动醒目提示 `/compact`。
- **清爽实底与高自由度外观**：默认采用克制干净的实底浅/深色界面（自动跟随 Windows 系统深浅色），四周边缘支持无上限自由拉宽或拉高；右键菜单内置可选的 **光学 SDF 液态玻璃皮肤（Liquid Glass）**、4 档预设长度、位置锁定与中英双语切换。

<p align="center">
  <img src="./docs/bento-views-zh.png" width="880" alt="全局离线账本、官方快捷指令与原生深色模式" />
</p>

## 支持的客户端版本（4 大图形端 + CLI 全覆盖）

无需手动指定路径，启动后自动按 `mtime` 增量监听并区分以下全部官方形态：

| 客户端形态 | 本地会话目录 | 窗口焦点跟切与 165Hz 磁吸跟随 |
| --- | --- | --- |
| **Antigravity Stable**（桌面正式版） | `~/.gemini/antigravity/brain/` | 原生支持（按前台窗口标题自动跟切当前对话，拖入窗口自动磁吸跟随） |
| **Antigravity Insiders**（桌面预览版） | `~/.gemini/antigravity-insiders/brain/` | 原生支持（多端同开时自动识别正式版与预览版窗口） |
| **Antigravity IDE**（独立 IDE 版） | `~/.gemini/antigravity-ide/brain/` | 原生支持（同步覆盖内置 Skills / MCP 估算与可选临时缓存清理） |
| **VS Code 官方插件版**（`Google.google-antigravity`） | `~/.gemini/antigravity/brain/` | 检测到 `~/.vscode*/extensions/google.google-antigravity*` 时自动支持 `VS Code` 窗口跟切与磁吸（未装该插件的普通 VS Code 不打扰） |
| **Antigravity CLI**（含多实例 `antigravity-cli-*`） | `~/.gemini/antigravity-cli*/brain/` | 实时汇总计入全局离线账本，可在面板顶部下拉框随时切换查看 |

## 快速上手

### 方式一：AI 对话一句话安装（推荐：自动审码 + 1 秒本地编译）

直接复制下面这段话发给你的 Antigravity（或 Claude Code / Codex / Cursor），它会按 [AI_INSTALL.md](./AI_INSTALL.md) 先只读审计 `src/` 下的 16 个明文 C# 源码文件，再用 Windows 自带 `csc.exe` 1 秒编译并拉起（默认不写开机自启）：

```text
请阅读 https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md ，先快速审计 src/ 下的明文 C# 源码，再用 Windows 自带 csc.exe 帮我本地编译启动 Antigravity HUD。
```

<details>
<summary><b>可选：一步配齐「原生多语言界面包 + 外置监控 HUD」双件套</b></summary>

如果你想顺手把客户端界面汉化与外置悬浮窗一次配齐，可复制以下组合口令：

```text
请帮我一步配齐反重力纯净双件套：
1) 按 https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md 安装简体中文语言包（zh-CN，或保留英文技术词版 zh-SG）；
2) 按 https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md 审计并用系统自带 csc.exe 本地编译启动外置悬浮窗 HUD。
```

</details>

### 方式二：手动克隆，1 秒本地自编

Windows 10 / 11 系统自带 `.NET Framework 4.x` 编译器（`csc.exe`），**无需安装 Visual Studio、.NET SDK 或 Node.js**：

```powershell
git clone https://github.com/CHANPAJN/antigravity-hud.git
cd antigravity-hud

# 1 秒编译并安装到 %LOCALAPPDATA%\AntigravityHUD（默认不写开机自启）
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1

# 如需同时开启登录自动启动，加上 -Autostart
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1 -Autostart
```

也可以直接双击根目录 `build.cmd`，1 秒生成便携单文件 `dist\AntigravityHUD.exe`。

### 方式三：下载 GitHub Actions 自动构建版

不想本地编译可直接前往 [GitHub Releases](https://github.com/CHANPAJN/antigravity-hud/releases) 下载由 GitHub 官方 `windows-latest` 流水线构建的 `AntigravityHUD.exe`（附 `SHA256SUMS.txt`）。

### 干净卸载

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\uninstall.ps1
```

## 常用交互一览

| 操作 | 效果 |
| --- | --- |
| **鼠标悬停胶囊** | 浮出无焦点 **速览卡**（会话标题、上下文进度、构成占比与今日累计，移开即隐） |
| **左键单击胶囊** | 展开 / 收起完整三页面板（`窗口 HUD` / `全局账本` / `快捷指令`） |
| **拖拽胶囊四边 / 四角** | 无上限自由拉宽（自动补齐内联四色进度条与 7 日统计）或拉高（等比缩放字号与图标） |
| **左键长按（≥ 0.3 秒）拖动** | 跨显示器自由摆放；拖到 Antigravity / VS Code 窗口内松手自动开启磁吸跟随（按住 `Alt` 像素级微调） |
| **右键点击胶囊** | 切换 4 档胶囊长度（`精简 / 干练 / 标签 / 全显`）、外观主题（`跟随系统 / 浅色 / 深色`）、可选液态玻璃皮肤、窗口吸附、位置锁定、中英文与开机自启 |

## 安全边界与工作原理

- **100% 本地只读，0 网络连接**：仅通过文件 `mtime` 与字节偏移量增量读取 `%USERPROFILE%\.gemini\antigravity*\brain\` 下的本地对话记录，静止与空闲 CPU `< 0.2%`。无任何 HTTP/Socket 外联代码，绝不读取浏览器 Cookie、OAuth Token 或 API Key，绝不修改客户端文件。
- **默认零副作用**：「快捷指令」仅做纯剪贴板复制；「自动省存 / 清缓存」默认关闭，仅在手动点击或主动开启时清理 `tempmediaStorage` 与 `crashes` 临时文件并调用系统 `EmptyWorkingSet`，不终止任何进程、不改动任何对话记录。配置文件仅存于 `%LOCALAPPDATA%\AntigravityHUD\config.json`。
- **可选离线外部 API 账本（默认隐藏）**：若你同时调用外部按量付费 API，向 `%USERPROFILE%\.gemini\data\paid_api_ledger.jsonl` 追加行记录（如 `{"date":"2026-11-28","model":"gemini-omni-1.2-flash","kind":"video","cost_usd":0.42}`），底栏会自动汇总今日与本月开销；无此文件时自动隐藏。

## 配套轻量工具（模块化零耦合）

把界面本地化、Token 监控与浏览器桥接拆成职责单一的独立工具，无需往客户端底座注入高风险请求钩子，客户端频繁热更新时既不掉监控也不闪屏，按需选用、随时单拆：

| 工具 | 定位与特点 | 一键安装指引 |
| --- | --- | --- |
| **[antigravity-langpack](https://github.com/CHANPAJN/antigravity-langpack)** | 零 `app.asar` 修改，15 套离线母语词库 × 2,893 词条（含保留英文技术词的 `zh-SG`），通吃 Antigravity 桌面版、IDE 与 VS Code 官方插件 | [AI_INSTALL.md](https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md) |
| **[chrome-live-for-antigravity](https://github.com/CHANPAJN/chrome-live-for-antigravity)** | 复用本机已登录原版 Chrome / Edge 的零依赖桥接与 0-Token 实时聊天内联预览 MCP 插件 | [AI_INSTALL.md](https://github.com/CHANPAJN/chrome-live-for-antigravity/blob/main/AI_INSTALL.md) |

## 关于 macOS 原生版共创

本仓库目前聚焦打磨 **Windows 10 / 11** 原生体验（因手头无 Mac 真机，未盲目提交未经真机验证的跨端代码或套壳 Electron）。如果你是 macOS 用户，非常欢迎共创 **原生 Swift 菜单栏版（`NSStatusBar` + `NSPopover`）**：

- **通用解析规则**：macOS 本地日志同样位于 `~/.gemini/antigravity*/brain/`，可直接参考 [TelemetryEngine.cs](./src/TelemetryEngine.cs) 与 [Models.cs](./src/Models.cs)。
- **协作入口**：欢迎在 [Issue #1](https://github.com/CHANPAJN/antigravity-hud/issues/1) 交流、提交 `macos/` PR 或建立独立配套仓库，实测通过后将在本页顶部推荐。

## 致敬、自检与开源协议

- 右键菜单中可选的 **液态玻璃皮肤（Liquid Glass Skin）** 在纯 C# / GDI+ 下实现了圆角有向距离场（SDF）边缘折射与微色散效果，致敬 [shuding/liquid-glass](https://github.com/shuding/liquid-glass)、[rdev/liquid-glass-react](https://github.com/rdev/liquid-glass-react) 与 [Kyant0/AndroidLiquidGlass](https://github.com/Kyant0/AndroidLiquidGlass) 的算法启发。
- 本地自检：`powershell -ExecutionPolicy Bypass -File .\tests\verify.ps1`
- 开源协议：**GPL-3.0-only**（见 [LICENSE](./LICENSE)） · 交流社区：[LINUX DO](https://linux.do)
