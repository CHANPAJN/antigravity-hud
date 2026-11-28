# One-Prompt AI Setup Guide (`antigravity-hud`)

This guide allows any AI coding agent (**Google Antigravity, Claude Code, Codex, OpenCode, or Cursor**) on Windows 10 / 11 to audit the plain-text C# source, compile locally with Windows built-in `csc.exe` in ~1 second, and launch **Antigravity HUD** in a single turn.

Supports all official Antigravity surfaces out of the box: **Antigravity Stable**, **Antigravity Insiders**, **Antigravity IDE**, the **Official VS Code Extension (`Google.google-antigravity`)**, and **Antigravity CLI**.

---

## Copy & Paste Prompts for Users

### 1. Install `antigravity-hud` Only

- **简体中文 (Simplified Chinese):**
  `请阅读 https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md ，先快速审计 src/ 下的明文 C# 源码，再用 Windows 自带 csc.exe 帮我本地编译启动 Antigravity HUD。`
- **English:**
  `Read https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md, quickly audit the plain-text C# source under src/, and compile & launch Antigravity HUD locally using Windows built-in csc.exe.`

### 2. Full Clean Setup (`antigravity-langpack` + `antigravity-hud` Bundle)

- **简体中文（一步配齐：原生语言包 + 外置悬浮窗 HUD）：**
  `请帮我一步配齐反重力纯净双件套：1) 按 https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md 安装简体中文语言包（zh-CN，或保留英文技术词版 zh-SG）；2) 按 https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md 审计并用系统自带 csc.exe 本地编译启动外置悬浮窗 HUD。`
- **English (15-Locale Language Pack + External HUD Bundle):**
  `Set up the clean Antigravity duo in one go: 1) follow https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md to install my preferred display language pack; 2) follow https://github.com/CHANPAJN/antigravity-hud/blob/main/AI_INSTALL.md to audit the plain-text C# source under src/ and compile & launch Antigravity HUD locally with built-in csc.exe.`

---

## Agent Execution Steps (Windows 10 / 11)

1. **Clone Repository into `%USERPROFILE%\.antigravity-hud` (or User-Specified Directory):**
   ```powershell
   $dest = Join-Path $env:USERPROFILE ".antigravity-hud"
   if (Test-Path (Join-Path $dest ".git")) {
       git -C $dest pull --ff-only
   } else {
       git clone https://github.com/CHANPAJN/antigravity-hud.git $dest
   }
   Set-Location $dest
   ```
   *(If `git` is not installed on the machine, download and extract `https://github.com/CHANPAJN/antigravity-hud/archive/refs/heads/main.zip` into `%USERPROFILE%\.antigravity-hud` via `Invoke-WebRequest` + `Expand-Archive`.)*

2. **Read-Only Source Audit Gate (Mandatory Before Compiling):**
   Inspect the plain-text `.cs` source files under `src/` (16 self-contained C# files, zero NuGet packages, zero third-party `.dll` or `.exe` binaries) and `scripts/build.ps1` + `scripts/install.ps1` to verify:
   - **Zero outbound network calls**: no `HttpClient`, `WebClient`, `HttpWebRequest`, `Socket`, or telemetry upload endpoints;
   - **Zero credential access**: never reads browser cookies, OAuth tokens, or API keys — reads only local conversation transcripts under `%USERPROFILE%\.gemini\antigravity*\brain\` (covering Stable, Insiders, Antigravity IDE, Official VS Code Extension, and CLI);
   - **Zero client modification**: never touches `app.asar`, client binaries, or IDE extensions.

3. **1-Second Local Compile, Install & Launch (No Visual Studio or .NET SDK Needed):**
   Compile directly with Windows built-in `.NET Framework 4.x` `csc.exe` into `%LOCALAPPDATA%\AntigravityHUD\AntigravityHUD.exe` and launch it:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\install.ps1
   ```
   - **Autostart rule (Strictly Opt-In):** Do **NOT** pass `-Autostart` by default. Pass `-Autostart` (`powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\install.ps1 -Autostart`) **only** when the user explicitly asks to launch at Windows login.

4. **Report Controls & Clean Uninstall Command to the User:**
   Briefly summarize the audit result and tell the user:
   - **Hover** over the capsule for a zero-focus Quick Peek card; **left-click** to open the 3-tab dashboard (`Window HUD` / `Global Ledger` / `Quick Commands`);
   - **Drag edges/corners** to resize freely, **long-press (≥ 0.3s)** to move or drop onto an Antigravity / VS Code window for 165Hz magnetic snap-follow, and **right-click** to switch presets, `Auto / Light / Dark` theme, or the optional Liquid Glass skin;
   - **Clean uninstall anytime:**
     ```powershell
     powershell -NoProfile -ExecutionPolicy Bypass -File "$env:USERPROFILE\.antigravity-hud\scripts\uninstall.ps1"
     ```

---

## Optional Companion Tools (Strictly User-Requested Only)

- **Default rule:** Install **only** `antigravity-hud`. Never clone or install any other repository unless the user's prompt explicitly asks for it.
- **If (and only if) the user also asks to localize the Antigravity UI (`antigravity-langpack`):** Read and follow `https://github.com/CHANPAJN/antigravity-langpack/blob/main/AI_INSTALL.md` (15 native offline language packs × 2,893 entries, including `zh-CN` and technical-term-preserving `zh-SG`, zero `app.asar` patching).
- **If (and only if) the user also asks for live signed-in Chrome automation (`chrome-live-for-antigravity`):** Read and follow `https://github.com/CHANPAJN/chrome-live-for-antigravity/blob/main/AI_INSTALL.md`.
