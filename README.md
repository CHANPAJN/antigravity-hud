<div align="center">

<img src="./docs/logo.svg" width="68" height="68" alt="Antigravity HUD Logo" />

# Antigravity HUD

**A spotless, out-of-process Windows telemetry capsule & offline token ledger for Google Antigravity.**  
Zero `app.asar` patching, zero injected IDE extensions, zero credential reads, and zero network calls — monitor live context usage, prompt cache hit rate, multi-surface token spend, and official slash commands straight from local transcripts.

<sub>Works with Antigravity Stable & Insiders · Antigravity IDE · Official VS Code Extension · Antigravity CLI · Windows 10/11 · Zero Dependencies</sub>

<p>
  <b>English</b> ·
  <a href="./README.zh-CN.md">简体中文</a>
</p>

<p>
  <img src="./docs/badge-antigravity.svg" alt="Compatible with Antigravity Stable, Insiders, IDE & CLI" />
  <img src="./docs/badge-vscode.svg" alt="Official VS Code Extension Supported" />
  <a href="https://github.com/CHANPAJN/antigravity-hud/actions/workflows/ci.yml"><img src="https://github.com/CHANPAJN/antigravity-hud/actions/workflows/ci.yml/badge.svg" alt="Windows CI" /></a>
  <a href="./LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0--only-2563EB?style=flat-square" alt="GPL-3.0-only License" /></a>
  <a href="#quick-install"><img src="https://img.shields.io/badge/Dependencies-Zero%20(Built--in%20csc.exe)-2F855A?style=flat-square" alt="Zero Dependencies" /></a>
  <a href="https://linux.do"><img src="https://img.shields.io/badge/Community-LINUX%20DO-1C1C1E?style=flat-square&logo=linux&logoColor=34D399" alt="LINUX DO Community" /></a>
</p>

<img src="./docs/demo-en.gif" width="880" alt="Antigravity HUD Live Magnetic Follow, Hover Peek & 3-Tab Dashboard Demo" />

<sub>Independent community project. Not affiliated with or endorsed by Google LLC.</sub>

</div>

## High-Resolution Overview

<p align="center">
  <img src="./docs/bento-hero-en.png" width="880" alt="Antigravity HUD Floating Capsule, Edition Support & Window HUD Inspector" />
</p>

## Why Run Out-of-Process?

Many developers want to see exact context headroom and cache efficiency **without modifying the official Google Antigravity client** — no `app.asar` tampering, no sidebar extension clutter, and no injected request hooks that break on updates or cause renderer/IME lag.

`Antigravity HUD` runs as a standalone ~`295 KB` native Windows executable completely outside the client process:

- **At-a-Glance Capsule & Zero-Focus Peek**: Sits quietly in an open spot on your taskbar — or snaps directly onto your Antigravity / VS Code window with `165Hz` zero-jank magnetic follow. Shows live context ring, generation speed (`t/s`), prompt cache hit %, and thinking depth; hover for an auto-hiding Quick Peek card without stealing keyboard focus.
- **3 Focused Dashboard Views**:
  1. **Window HUD**: 4-category context weight breakdown, turn-by-turn cache/latency history, and subagent inspection.
  2. **Global Ledger**: Offline `Today / Yesterday / 7d / 30d / All` totals, interactive 7-day bar chart, and model/conversation drilldown.
  3. **Quick Commands**: One-click **clipboard copy** for 10 official slash commands (`/btw`, `/compact`, `/goal`, `/teamwork`, `/boost`, `/plan`, `/grill-me`, `/browser`, `/schedule`, `/learn`) — never simulates keystrokes; highlights `/compact` automatically when context ≥ 75%.
- **Crisp Solid Surfaces & Free Scaling**: Ships with clean solid Light/Dark themes (synced to Windows system theme by default) and uncapped 4-edge resize scaling, plus an optional **Optical SDF Liquid Glass skin** and 4 length presets in the native right-click menu.

<p align="center">
  <img src="./docs/bento-views-en.png" width="880" alt="Offline Global Ledger, Official Slash Commands & Native Dark Mode" />
</p>

## Supported Antigravity Editions (4 GUI Targets + CLI)

Zero path configuration needed — `Antigravity HUD` incrementally watches all official surfaces out of the box:

| Edition | Local Transcript Path | Active Window Switch & 165Hz Magnetic Snap |
| --- | --- | --- |
| **Antigravity Stable** (Desktop) | `~/.gemini/antigravity/brain/` | Native support (auto-matches foreground conversation & magnetic window follow) |
| **Antigravity Insiders** (Desktop Preview) | `~/.gemini/antigravity-insiders/brain/` | Native support (distinguishes Stable and Insiders windows side by side) |
| **Antigravity IDE** (Standalone IDE) | `~/.gemini/antigravity-ide/brain/` | Native support (includes built-in skills/MCP estimation & optional temp cleanup) |
| **VS Code Official Extension** (`Google.google-antigravity`) | `~/.gemini/antigravity/brain/` | Automatically enables `VS Code` window tracking & snap when `~/.vscode*/extensions/google.google-antigravity*` is installed |
| **Antigravity CLI** (incl. `antigravity-cli-*` profiles) | `~/.gemini/antigravity-cli*/brain/` | Aggregated live into the Global Ledger and selectable from the header picker |

## Quick Install

### Option 1: One-Prompt AI Setup (Recommended: Auto-Audit + ~1s Local Build)

Copy and paste this prompt into Antigravity (or Claude Code / Codex / Cursor). Following [AI_INSTALL.md](./AI_INSTALL.md), your agent will audit the 16 plain-text C# files under `src/` first, then compile and launch locally using Windows built-in `csc.exe` (autostart off by default):

```text
Read https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md, quickly audit the plain-text C# source under src/, and compile & launch Antigravity HUD locally using Windows built-in csc.exe.
```

<details>
<summary><b>Optional: One-Step Clean Duo (15-Locale UI Language Pack + External HUD)</b></summary>

Want native UI localization alongside external telemetry in one go? Paste this combined prompt:

```text
Set up the clean Antigravity duo in one go:
1) follow https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md to install my preferred display language pack (e.g. ja, ko, zh-CN, zh-SG, ru, es, fr, de);
2) follow https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md to audit the plain-text C# source under src/ and compile & launch Antigravity HUD locally with built-in csc.exe.
```

</details>

### Option 2: Manual Clone & ~1s Local Compile

Windows 10 / 11 ships with `csc.exe` (.NET Framework 4.x) — **no Visual Studio, .NET SDK, or Node.js required**:

```powershell
git clone https://github.com/CHANPAJN/antigravity-hud.git
cd antigravity-hud

# Compile locally (~1s) and install to %LOCALAPPDATA%\AntigravityHUD (autostart off by default)
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1

# Optional: also enable launch at Windows login
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1 -Autostart
```

Or double-click `build.cmd` to produce a portable single-file `dist\AntigravityHUD.exe`.

### Option 3: Download GitHub Actions Prebuilt Binary

Prefer a prebuilt binary? Download `AntigravityHUD.exe` (with `SHA256SUMS.txt`, built on GitHub-hosted `windows-latest` runners) from [GitHub Releases](https://github.com/CHANPAJN/antigravity-hud/releases).

### Clean Uninstall

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\uninstall.ps1
```

## Controls

| Action | Behavior |
| --- | --- |
| **Hover over capsule** | Pops up a zero-focus **Quick Peek card** (title, context bar, top weights & today's total; hides on mouse leave) |
| **Left-click capsule** | Toggle the 3-tab dashboard (`Window HUD` / `Global Ledger` / `Quick Commands`) |
| **Drag capsule edges / corners** | Uncapped dynamic scaling: stretch wide for inline multi-segment gauge & 7d stats; stretch tall to scale fonts & icons |
| **Long-press (≥ 260 ms) & drag** | Move across monitors; drop onto an Antigravity / VS Code window to auto-snap & follow (hold `Alt` for pixel placement) |
| **Right-click capsule** | Switch 4 length presets (`Min / Compact / Label / Full`), theme (`Auto / Light / Dark`), optional Liquid Glass skin, window snap, lock/reset position, `EN / ZH`, autostart, exit |

## Transparency & Safety

- **100% Local & Offline**: Reads only `%USERPROFILE%\.gemini\antigravity*\brain\` via `mtime` + incremental byte-offset scanning (`< 0.2%` idle CPU). Zero outbound HTTP/TCP sockets, zero browser cookie / OAuth / API key access, zero client file modifications.
- **Zero Side Effects by Default**: Slash commands use pure clipboard copy only. Optional memory trim / temp cache cleanup (`tempmediaStorage` & `crashes`) is **off by default**, never terminates any process, and never touches conversation transcripts. Settings live only in `%LOCALAPPDATA%\AntigravityHUD\config.json`.
- **Optional External API Spend Footer (Hidden by Default)**: Append JSON lines to `%USERPROFILE%\.gemini\data\paid_api_ledger.jsonl` (e.g. `{"date":"2026-11-28","model":"gemini-omni-1.2-flash","kind":"video","cost_usd":0.42}`) to view daily/monthly external API spend locally without touching API keys.

## Companion Tools (Modular & Zero-Coupling)

Keeping UI localization, token telemetry, and browser automation as focused single-purpose tools avoids invasive client hooks — so **frequent Antigravity updates won't break your workflow**, and you only install what you use:

| Tool | What It Does | One-Prompt Guide |
| --- | --- | --- |
| **[antigravity-langpack](https://github.com/CHANPAJN/antigravity-langpack)** | Zero `app.asar` patching; 15 offline native language packs × 2,893 entries (including technical-term-preserving `zh-SG`) across Antigravity Desktop, IDE, and the official VS Code extension | [AI_INSTALL.md](https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md) |
| **[chrome-live-for-antigravity](https://github.com/CHANPAJN/chrome-live-for-antigravity)** | Zero-dependency local bridge & 0-Token live inline preview MCP plugin that reuses your signed-in Chrome / Edge instead of an unauthenticated sandbox | [AI_INSTALL.md](https://github.com/CHANPAJN/chrome-live-for-antigravity/blob/main/AI_INSTALL.md) |

## macOS Community Port Welcome

This repository focuses on native **Windows 10 / 11** (without a Mac for real-hardware verification, I avoided shipping an untested port or wrapping everything in Electron). If you're on macOS, a lightweight **native Swift Menu Bar (`NSStatusBar` + `NSPopover`) port** is warmly welcome:

- **Reusable Parsing Logic**: macOS transcripts share `~/.gemini/antigravity*/brain/` — port directly from [TelemetryEngine.cs](./src/TelemetryEngine.cs) and [Models.cs](./src/Models.cs).
- **Collaborate**: Join [Issue #1](https://github.com/CHANPAJN/antigravity-hud/issues/1) to contribute a `macos/` PR or link a companion repo to be featured at the top of this README.

## Credits, Verification & License

- The optional **Liquid Glass Skin** implements rounded-rectangle Signed Distance Field (`roundedRectSDF`) meniscus refraction and chromatic dispersion in dependency-free C# / GDI+, inspired by [shuding/liquid-glass](https://github.com/shuding/liquid-glass), [rdev/liquid-glass-react](https://github.com/rdev/liquid-glass-react), and [Kyant0/AndroidLiquidGlass](https://github.com/Kyant0/AndroidLiquidGlass).
- Local verification: `powershell -ExecutionPolicy Bypass -File .\tests\verify.ps1`
- Licensed under **GPL-3.0-only** ([LICENSE](./LICENSE)) · Community: [LINUX DO](https://linux.do)
