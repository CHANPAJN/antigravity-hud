# Antigravity HUD

**A tiny Windows taskbar capsule for Google Antigravity — see live context usage, prompt cache hit rate, token ledger, and official slash commands without ever touching the client.**

English | [简体中文](README.zh-CN.md)

[![Platform: Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D4?style=flat-square)](https://github.com/CHANPAJN/antigravity-hud)
[![License: GPL-3.0-only](https://img.shields.io/badge/License-GPL--3.0--only-2563EB?style=flat-square)](LICENSE)
[![Zero Dependencies](https://img.shields.io/badge/Dependencies-0%20(Built--in%20csc.exe)-10B981?style=flat-square)](#how-to-use)

---

## What It Does

The **only reason** this tool exists as an external overlay is to keep your official Google Antigravity client **100% intact and spotless** — no `app.asar` patching, no extra IDE extensions cluttering the sidebar, no OAuth/API key reads, and zero network requests.

It runs as a standalone ~287 KB native Windows app that sits in an open spot on your taskbar (or snaps cleanly onto your Antigravity window) and reads only local transcript files across **Antigravity Main, Insiders, and CLI**:

- **At-a-glance capsule**: live context usage ring, real-time generation speed (`t/s`), prompt cache hit %, and reasoning depth — hover for a zero-focus **Quick Peek overview card**, or click to open the full dashboard.
- **Click to open 3 clean tabs**:
  1. **Window HUD**: context breakdown, turn-by-turn cache/speed history, and subagent inspection.
  2. **Global Ledger**: offline `Today / Yesterday / 7d / 30d / All` totals, interactive 7-day chart, and model/task drilldown.
  3. **Quick Commands**: one-click **clipboard copy** for official slash commands (`/btw`, `/compact`, `/goal`, `/teamwork`, `/boost`, `/plan`, `/grill-me`, `/browser`, `/schedule`, `/learn`) — never injects keystrokes; auto-highlights `/compact` when context ≥ 75%.
- **Fits anywhere & scales freely**: long-press (≥ 260 ms) to drag across monitors (drop onto an Antigravity window for 165Hz zero-jank magnetic follow), drag any edge/corner for uncapped dynamic scaling (auto-completing an inline 4-color liquid gauge and up to 10 telemetry tiers), paired with a built-in **Optical SDF Liquid Glass skin**; right-click for a native Win11 rounded menu (4 length presets, `Auto / Light / Dark` theme, Liquid Glass toggle, lock/reset position, `EN / 中文`, and opt-in autostart).

<p align="center">
  <img src="docs/preview-bar.png" alt="Floating Taskbar Capsule (Default Light)" width="290" />
  &nbsp;&nbsp;
  <img src="docs/preview-peek.png" alt="Zero-Focus Hover Quick Peek Card" width="320" />
</p>

<p align="center">
  <img src="docs/preview-hud.png" alt="Window HUD View (Default Light)" width="28%" />
  &nbsp;
  <img src="docs/preview-ledger.png" alt="Global Ledger View (Default Light)" width="28%" />
  &nbsp;
  <img src="docs/preview-commands.png" alt="Official Slash Commands Tab (Default Light)" width="28%" />
  &nbsp;
  <img src="docs/preview-menu.png" alt="Modern Right-Click Flyout Menu" width="13%" />
</p>

<p align="center">
  <img src="docs/preview-dark-box.png" alt="Optional Native Dark Mode Showcase" width="68%" /><br/>
  <sub>Default light mode shown above · Native Windows Dark Mode also built in (follows system theme by default, or switch <code>Auto / Light / Dark</code> anytime in the right-click menu).</sub>
</p>

---

## How to Use

### Option 1: One-Prompt AI Setup (Recommended: Auto-Audit + ~1s Local Build)

Copy and paste the prompt below into Antigravity (or Claude Code / Codex / Cursor). Following [AI_INSTALL.md](AI_INSTALL.md), your agent will audit the plain-text C# source under `src/` first, then compile and launch locally using Windows built-in `csc.exe` (autostart off by default):

```text
Read https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md, quickly audit the plain-text C# source under src/, and compile & launch Antigravity HUD locally using Windows built-in csc.exe.
```

Optional — set up **Native UI Localization + External Floating HUD** together in one go:

```text
Set up the clean Antigravity duo in one go: 1) follow https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md to install my preferred display language pack (e.g. ja, ko, zh-CN, zh-SG, es, fr, de); 2) follow https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md to audit the plain-text C# source under src/ and compile & launch Antigravity HUD locally with built-in csc.exe.
```

### Option 2: Manual Clone & ~1s Local Compile

Windows 10 / 11 already ships with `csc.exe` (.NET Framework 4.x) — **no Visual Studio, .NET SDK, or Node.js required**. Clone the 16 plain C# files under `src/` and run `install.ps1` (or double-click `build.cmd`):

```powershell
git clone https://github.com/CHANPAJN/antigravity-hud.git
cd antigravity-hud

# Compile locally (~1s) and install to %LOCALAPPDATA%\AntigravityHUD (autostart off by default)
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1

# Optional: also enable launch at Windows login
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1 -Autostart
```

Or double-click `build.cmd` to build a standalone portable `dist\AntigravityHUD.exe`.

### Option 3: Download GitHub Actions Prebuilt Binary

Prefer not to compile locally? Download `AntigravityHUD.exe` (plus `SHA256SUMS.txt`, built on GitHub-hosted `windows-latest` runners) from [GitHub Releases](https://github.com/CHANPAJN/antigravity-hud/releases).

### Clean Uninstall

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\uninstall.ps1
```

---

## Controls

| Action | Behavior |
| --- | --- |
| **Hover over capsule** | Gently pops up a zero-focus **Quick Peek overview card** (title, context bar, top weights & today's total; vanishes on mouse leave) |
| **Left-click capsule** | Toggle the full 3-tab HUD / Ledger / Commands dashboard |
| **Drag capsule edges / corners** | Uncapped dynamic scaling: stretching wide grows an inline multi-segment progress bar, chat title & 7d stats flush to both rims; stretching tall scales fonts & icons proportionally |
| **Long-press (≥ 260 ms) & drag** | Move anywhere across monitors (drop onto an Antigravity window to auto-snap & follow; hold `Alt` for pixel-level placement) |
| **Right-click capsule** | Switch 4 length presets (`Min / Compact / Label / Full`), theme (`Auto / Light / Dark`), Liquid Glass toggle, window snap, lock/reset position, `EN / ZH`, autostart, exit |
| **Click `EN` / `ZH` in header** | Switch English / Simplified Chinese live |

---

## Transparency & Safety

- **100% Local & Offline**: Reads only `%USERPROFILE%\.gemini\antigravity*\brain\` via `mtime` + incremental byte-offset scanning (< 0.2% idle CPU). Zero outbound HTTP/TCP connections, zero browser cookie / OAuth / API key access, zero client patching.
- **Zero Side Effects by Default**: Slash commands use pure clipboard copy only (no keystroke simulation). Optional memory trim / temp cache cleanup (`tempmediaStorage` & `crashes`) is **off by default**, never kills any process, and never touches transcripts. Config is stored only in `%LOCALAPPDATA%\AntigravityHUD\config.json`.
- **Optional External API Cost Footer (Hidden by Default)**: Append JSON lines to `%USERPROFILE%\.gemini\data\paid_api_ledger.jsonl` (e.g. `{"date":"2026-11-27","model":"gemini-omni-1.2-flash","kind":"video","cost_usd":0.42}`) to view daily/monthly external API spend with zero key access.

---

## Companion Tools (Modular & Zero-Coupling)

Why keep UI localization, token telemetry, and browser automation as separate micro-tools instead of one monolithic bundle? Splitting each concern avoids risky client-side request hooks — so **frequent Antigravity updates won't break your telemetry or cause renderer/IME input flicker**, and you only install what you actually use:

| Tool | What It Does | One-Prompt Guide |
| --- | --- | --- |
| **[antigravity-langpack](https://github.com/CHANPAJN/antigravity-langpack)** | Zero `app.asar` patching; 15 offline native language packs × 2,893 entries (including technical-term-preserving `zh-SG`) across Antigravity Desktop, IDE, and the official VS Code extension | [AI_INSTALL.md](https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md) |
| **[chrome-live-for-antigravity](https://github.com/CHANPAJN/chrome-live-for-antigravity)** | Zero-dependency local bridge & 0-Token live inline preview MCP plugin that reuses your signed-in Chrome instead of a blank unauthenticated sandbox | [AI_INSTALL.md](https://github.com/CHANPAJN/chrome-live-for-antigravity/blob/main/AI_INSTALL.md) |

---

## macOS & Community Port (Contributors Welcome)

This repository currently focuses on **Windows 10 / 11**. Because I don't own a Mac for real-device testing, I avoided shipping an untested port or wrapping everything in Electron.

If you're on macOS and share the same goal — keeping the official Google Antigravity client spotless — a **native Swift Menu Bar (`NSStatusBar` + `NSPopover`) port** is warmly welcome:

- **Reusable Core Logic**: Local transcript paths (`~/.gemini/antigravity*/brain/`) and parsing/ledger rules can be ported directly from [TelemetryEngine.cs](src/TelemetryEngine.cs) and [Models.cs](src/Models.cs).
- **Shared Ground Rules**: Zero client patching, zero injected extensions, strictly local/offline, zero credential access, and lightweight native UI.
- **How to Collaborate**: Join [Issue #1](https://github.com/CHANPAJN/antigravity-hud/issues/1) — open a PR under `macos/` or build a standalone macOS companion repo; once verified, it will be featured right at the top of this README.

---

## Design Tribute & Acknowledgements

The built-in **Liquid Glass Skin** recreates curved meniscus refraction, subtle crown-glass dispersion, live cursor Fresnel glint, and de-cluttered large-radius card geometry in pure dependency-free C# / GDI+, paying tribute to the following open-source projects and authors:

- **[shuding/liquid-glass](https://github.com/shuding/liquid-glass)** (Shu Ding) & **[rdev/liquid-glass-react](https://github.com/rdev/liquid-glass-react)**: Inspiration for the rounded-rectangle Signed Distance Field (`roundedRectSDF`) meniscus normal displacement formula.
- **[Kyant0/AndroidLiquidGlass](https://github.com/Kyant0/AndroidLiquidGlass)** (Kyant): Reference for surface-normal chromatic dispersion and adaptive luminance contrast clamping.

---

## Verification

```powershell
powershell -ExecutionPolicy Bypass -File .\tests\verify.ps1
```

## License & Community

- Licensed under **GPL-3.0-only**. See [LICENSE](LICENSE).
- Community discussion & feedback: [LINUX DO](https://linux.do).
