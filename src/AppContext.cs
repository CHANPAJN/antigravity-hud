using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AntigravityHud
{
    internal sealed class TaskbarAppContext : ApplicationContext
    {
        private readonly UserConfig _config;
        private readonly LocalTelemetryEngine _engine;
        private readonly TrayPopupForm _popup;
        private readonly HoverPeekForm _hoverPeek;
        private readonly TaskbarCapsuleBarForm _bar;
        private readonly ModernContextMenuForm _contextMenu;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly System.Windows.Forms.Timer _winTitleWatchTimer;
        private readonly System.Windows.Forms.Timer _outsideClickTimer;
        private readonly string _agRoot;
        private readonly float _dpiScale;
        private readonly NativeMethods.WinEventDelegate _winEventDelegate;
        private readonly NativeMethods.WinEventDelegate _locEventDelegate;
        private IntPtr _winEventHook = IntPtr.Zero;
        private IntPtr _locEventHook = IntPtr.Zero;
        private uint _hookedAgPid;

        private readonly HashSet<uint> _agPidCache = new HashSet<uint>();
        private DateTime _lastPidScanUtc = DateTime.MinValue;
        private IntPtr _lastActiveAgHwnd = IntPtr.Zero;
        private string _currentAgWinTitle = "";

        private string _selectedConvKey = "";
        private DashboardData _latestData = new DashboardData();
        private bool _wasMouseDown;

        public TaskbarAppContext()
        {
            float dpiScale = NativeMethods.GetSystemDpiScale();
            _dpiScale = dpiScale;
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            _agRoot = Path.Combine(userProfile, ".gemini", "antigravity");

            _config = ConfigStore.Load();
            I18n.SetLanguage(_config.Language);
            ThemeManager.SetMode(_config.ThemeMode);

            _engine = new LocalTelemetryEngine(userProfile, _config.AutoMemoryGuard);

            _contextMenu = new ModernContextMenuForm(
                dpiScale,
                _config,
                onSetBarStyle: SetBarStyle,
                onSetThemeMode: SetThemeMode,
                onToggleLockPos: () =>
                {
                    _config.PositionLocked = !_config.PositionLocked;
                    ConfigStore.Save(_config);
                    if (_popup != null && _popup.Visible) _popup.Invalidate();
                },
                onResetPos: ResetBarPosition,
                onToggleLang: ToggleLanguageAndRefresh,
                onToggleAutostart: () =>
                {
                    ConfigStore.SetAutostart(!ConfigStore.IsAutostartEnabled(), Application.ExecutablePath);
                },
                onOpenLogs: OpenBrainFolder,
                onExitApp: ExitCleanly,
                getAutostart: ConfigStore.IsAutostartEnabled,
                onToggleWindowSnap: ToggleWindowFollowMode,
                onToggleLiquidGlass: ToggleLiquidGlassMode
            );

            _popup = new TrayPopupForm(
                dpiScale,
                onManualRefresh: () => RefreshAll(true),
                onOpenLogs: OpenBrainFolder,
                onExitApp: ExitCleanly,
                onSelectConv: (key) =>
                {
                    _selectedConvKey = key ?? "";
                    RefreshAll(false);
                },
                onScaleChanged: () =>
                {
                    SaveScaleToConfig(_popup.CurrentScaleMode);
                    RefreshAll(false);
                },
                onToggleAutoGc: () =>
                {
                    bool nowOn = _engine.MemGuard.ToggleAutoGuard();
                    _config.AutoMemoryGuard = nowOn;
                    ConfigStore.Save(_config);
                    RefreshAll(false);
                },
                onCleanMemNow: () =>
                {
                    _engine.MemGuard.CleanAndTrimNow(false);
                    RefreshAll(true);
                },
                onQueryDrilldown: (mName, per) => _engine.QueryModelDrilldown(mName, per),
                onToggleLanguage: ToggleLanguageAndRefresh,
                onResetPosition: ResetBarPosition,
                getConfig: () => _config
            );
            _popup.SetScaleMode(ParseScaleMode(_config.ScaleMode));

            _popup.VisibleChanged += (s, e) =>
            {
                if (_bar != null && !_bar.IsDisposed)
                    _bar.SetPopupOpenState(_popup.Visible);

                if (_popup.Visible)
                {
                    if (_hoverPeek != null && _hoverPeek.Visible) _hoverPeek.Hide();
                    _wasMouseDown = ((NativeMethods.GetAsyncKeyState(0x01) & 0x8000) != 0) ||
                                    ((NativeMethods.GetAsyncKeyState(0x02) & 0x8000) != 0);
                    _outsideClickTimer.Start();
                }
                else
                {
                    _outsideClickTimer.Stop();
                }
            };

            _hoverPeek = new HoverPeekForm(dpiScale, () => _config);

            _outsideClickTimer = new System.Windows.Forms.Timer { Interval = 50 };
            _outsideClickTimer.Tick += OnOutsideClickWatchTick;

            _bar = new TaskbarCapsuleBarForm(
                dpiScale,
                _config,
                TogglePopupFromBar,
                OnBarPositionChanged,
                ShowModernContextMenu,
                OnCapsuleHoverPeekChanged);
            _bar.BindWindowIntegration(
                FindTopVisibleAntigravityWindowAtPoint,
                () => _lastActiveAgHwnd,
                IsAntigravityOrSelfForeground,
                OnCapsuleFollowedWindowDelta);
            _bar.Show();

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            PollActiveAntigravityWindowTitle(true);
            RefreshAll(true);
            _bar.RenderLayered(true);
            TryAutoPromoteCustomOverAntigravity();
            EnsureProcessLocationHook();
            _bar.EnsureDockedAndZOrder();

            // Event-driven Z-order, minimize/restore & instant window switch detection
            _winEventDelegate = OnWinEventForeground;
            _locEventDelegate = OnWinEventLocationChange;
            _winEventHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_MINIMIZEEND,
                IntPtr.Zero, _winEventDelegate, 0, 0,
                NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);
            EnsureProcessLocationHook();

            // Sub-200ms lightweight Win32 GetWindowText check for instant window title tracking
            _winTitleWatchTimer = new System.Windows.Forms.Timer { Interval = 180 };
            _winTitleWatchTimer.Tick += (s, e) =>
            {
                if (PollActiveAntigravityWindowTitle(false))
                {
                    RefreshAll(false);
                }
            };
            _winTitleWatchTimer.Start();

            // Real-time 1-second incremental token telemetry refresh (0 disk read when unchanged)
            _timer = new System.Windows.Forms.Timer { Interval = 1000 };
            _timer.Tick += OnTimerTick;
            _timer.Start();
        }

        private static ScaleMode ParseScaleMode(string s)
        {
            if (string.Equals(s, "256k", StringComparison.OrdinalIgnoreCase)) return ScaleMode.K256;
            if (string.Equals(s, "1m", StringComparison.OrdinalIgnoreCase)) return ScaleMode.M1;
            return ScaleMode.Auto;
        }

        private void SaveScaleToConfig(ScaleMode mode)
        {
            _config.ScaleMode = mode == ScaleMode.K256 ? "256k" : (mode == ScaleMode.M1 ? "1m" : "auto");
            ConfigStore.Save(_config);
        }

        private void ShowModernContextMenu(Point screenPt)
        {
            if (_hoverPeek != null && _hoverPeek.Visible) _hoverPeek.Hide();
            if (_popup != null && _popup.Visible) _popup.Hide();
            if (_contextMenu != null && !_contextMenu.IsDisposed)
            {
                _contextMenu.ShowNearPoint(screenPt, _bar.GetActualScreenBounds());
            }
        }

        private void OnCapsuleHoverPeekChanged(bool show, Rectangle barScreenBounds)
        {
            if (_hoverPeek == null || _hoverPeek.IsDisposed) return;
            if (!show || (_popup != null && _popup.Visible) || (_contextMenu != null && _contextMenu.Visible))
            {
                if (_hoverPeek.Visible) _hoverPeek.Hide();
                return;
            }
            _hoverPeek.ShowNearCapsule(barScreenBounds, _latestData, _popup != null ? _popup.CurrentScaleMode : ScaleMode.Auto);
        }

        private void OnBarPositionChanged()
        {
            if (_config.IsWindowFollow && _bar != null && !_bar.IsDisposed)
            {
                Rectangle rc = _bar.GetActualScreenBounds();
                IntPtr hit = FindTopVisibleAntigravityWindowAtPoint(new Point(rc.Left + rc.Width / 2, rc.Top + rc.Height / 2));
                if (hit != IntPtr.Zero) _lastActiveAgHwnd = hit;
            }
            EnsureProcessLocationHook();
            ConfigStore.Save(_config);
            if (_contextMenu != null && _contextMenu.Visible) _contextMenu.Invalidate();
            if (_popup != null && _popup.Visible) _popup.Invalidate();
        }

        private void ToggleWindowFollowMode()
        {
            if (_bar == null || _bar.IsDisposed) return;

            if (_config.IsWindowFollow)
            {
                _bar.ResetToTaskbarDefault();
                EnsureProcessLocationHook();
                return;
            }

            PollActiveAntigravityWindowTitle(true);
            IntPtr agHwnd = _lastActiveAgHwnd;
            NativeMethods.RECT winRc;
            if (agHwnd == IntPtr.Zero || NativeMethods.IsIconic(agHwnd) || !NativeMethods.TryGetVisibleWindowRect(agHwnd, out winRc))
            {
                return;
            }

            Rectangle curBar = _bar.GetActualScreenBounds();
            Point curMid = new Point(curBar.Left + curBar.Width / 2, curBar.Top + curBar.Height / 2);
            bool alreadyInside = curMid.X >= winRc.Left && curMid.X <= winRc.Right &&
                                 curMid.Y >= winRc.Top && curMid.Y <= winRc.Bottom;

            if (alreadyInside)
            {
                _bar.AttachToAntigravityWindow(agHwnd, curBar);
            }
            else
            {
                int sPadX = (int)Math.Round(236 * _dpiScale);
                int sPadY = (int)Math.Round(30 * _dpiScale);
                var targetRect = new Rectangle(
                    winRc.Left + sPadX,
                    winRc.Bottom - sPadY - curBar.Height,
                    curBar.Width,
                    curBar.Height);
                _bar.AttachToAntigravityWindow(agHwnd, targetRect);
            }

            EnsureProcessLocationHook();
            ConfigStore.Save(_config);
            _bar.RenderLayered(true);
            _bar.EnsureDockedAndZOrder();
            if (_popup != null && _popup.Visible)
            {
                _popup.ShowNearBar(_bar.GetActualScreenBounds());
            }
        }

        private void TryAutoPromoteCustomOverAntigravity()
        {
            if (!string.Equals(_config.AnchorMode, "custom", StringComparison.OrdinalIgnoreCase) || _bar == null || _bar.IsDisposed)
                return;

            Rectangle cur = _bar.GetActualScreenBounds();
            Point mid = new Point(cur.Left + cur.Width / 2, cur.Top + cur.Height / 2);

            IntPtr hTray = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (hTray != IntPtr.Zero)
            {
                NativeMethods.RECT rcTray;
                if (NativeMethods.GetWindowRect(hTray, out rcTray) &&
                    mid.X >= rcTray.Left && mid.X <= rcTray.Right &&
                    mid.Y >= rcTray.Top && mid.Y <= rcTray.Bottom)
                {
                    return;
                }
            }

            IntPtr hitAg = FindTopVisibleAntigravityWindowAtPoint(mid);
            if (hitAg == IntPtr.Zero && _lastActiveAgHwnd != IntPtr.Zero && !NativeMethods.IsIconic(_lastActiveAgHwnd))
            {
                NativeMethods.RECT rcLast;
                if (NativeMethods.TryGetVisibleWindowRect(_lastActiveAgHwnd, out rcLast) &&
                    mid.X >= rcLast.Left && mid.X <= rcLast.Right &&
                    mid.Y >= rcLast.Top && mid.Y <= rcLast.Bottom)
                {
                    hitAg = _lastActiveAgHwnd;
                }
            }
            if (hitAg != IntPtr.Zero && _bar.AttachToAntigravityWindow(hitAg, cur))
            {
                _lastActiveAgHwnd = hitAg;
                ConfigStore.Save(_config);
            }
        }

        private void OnCapsuleFollowedWindowDelta(int dx, int dy)
        {
            if (_hoverPeek != null && !_hoverPeek.IsDisposed && _hoverPeek.Visible)
            {
                _hoverPeek.Hide();
            }
            if (_popup != null && !_popup.IsDisposed && _popup.Visible && (dx != 0 || dy != 0))
            {
                Point p = _popup.Location;
                NativeMethods.SetWindowPos(
                    _popup.Handle, NativeMethods.HWND_TOPMOST,
                    p.X + dx, p.Y + dy, _popup.Width, _popup.Height,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            }
        }

        private bool IsAntigravityOrSelfForeground()
        {
            if ((_popup != null && _popup.Visible) || (_contextMenu != null && _contextMenu.Visible))
                return true;

            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            if (_bar != null && !_bar.IsDisposed && fg == _bar.Handle) return true;
            if (_popup != null && !_popup.IsDisposed && fg == _popup.Handle) return true;
            if (_contextMenu != null && !_contextMenu.IsDisposed && fg == _contextMenu.Handle) return true;
            if (_lastActiveAgHwnd != IntPtr.Zero && fg == _lastActiveAgHwnd) return true;
            return IsAntigravityMainWindow(fg);
        }

        private IntPtr FindTopVisibleAntigravityWindowAtPoint(Point screenPt)
        {
            RefreshAgPidsIfNeeded(false);
            IntPtr matched = IntPtr.Zero;

            NativeMethods.EnumWindows((h, l) =>
            {
                if (!NativeMethods.IsWindowVisible(h) || NativeMethods.IsIconic(h))
                    return true;
                if ((_bar != null && !_bar.IsDisposed && h == _bar.Handle) ||
                    (_popup != null && !_popup.IsDisposed && h == _popup.Handle) ||
                    (_contextMenu != null && !_contextMenu.IsDisposed && h == _contextMenu.Handle))
                {
                    return true;
                }

                var cls = new StringBuilder(128);
                NativeMethods.GetClassName(h, cls, cls.Capacity);
                string clsName = cls.ToString();
                if (clsName == "Progman" || clsName == "WorkerW" || clsName == "Shell_TrayWnd" || clsName == "Shell_SecondaryTrayWnd")
                    return true;

                NativeMethods.RECT rc;
                if (!NativeMethods.TryGetVisibleWindowRect(h, out rc))
                    return true;
                if (screenPt.X < rc.Left || screenPt.X > rc.Right || screenPt.Y < rc.Top || screenPt.Y > rc.Bottom)
                    return true;

                if (clsName == "Chrome_WidgetWin_1")
                {
                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(h, out pid);
                    if (_agPidCache.Contains(pid))
                    {
                        matched = h;
                        return false;
                    }
                    RefreshAgPidsIfNeeded(true);
                    if (_agPidCache.Contains(pid))
                    {
                        matched = h;
                        return false;
                    }
                }

                // Ignore transparent/overlay helper windows without titles; stop if a real opaque app window covers the point
                var tb = new StringBuilder(64);
                if (NativeMethods.GetWindowText(h, tb, tb.Capacity) > 0)
                {
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            return matched;
        }

        private void EnsureProcessLocationHook()
        {
            if (_locEventDelegate == null) return;

            uint targetPid = 0;
            if (_config.IsWindowFollow && _lastActiveAgHwnd != IntPtr.Zero && NativeMethods.IsWindow(_lastActiveAgHwnd))
            {
                NativeMethods.GetWindowThreadProcessId(_lastActiveAgHwnd, out targetPid);
            }

            if (targetPid == _hookedAgPid && (_locEventHook != IntPtr.Zero || targetPid == 0))
                return;

            if (_locEventHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_locEventHook);
                _locEventHook = IntPtr.Zero;
            }
            _hookedAgPid = 0;

            if (targetPid != 0)
            {
                _locEventHook = NativeMethods.SetWinEventHook(
                    NativeMethods.EVENT_OBJECT_DESTROY,
                    NativeMethods.EVENT_OBJECT_LOCATIONCHANGE,
                    IntPtr.Zero, _locEventDelegate, targetPid, 0,
                    NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);
                _hookedAgPid = targetPid;
            }
        }

        private void OnWinEventLocationChange(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            // Strictly filter to top-level OBJID_WINDOW (0) to keep idle CPU at 0.00%
            if (idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero) return;
            if (hwnd != _lastActiveAgHwnd) return;

            if (eventType == NativeMethods.EVENT_OBJECT_LOCATIONCHANGE)
            {
                if (_bar != null && !_bar.IsDisposed && !_bar.IsDragging)
                {
                    _bar.FollowWindowImmediate();
                }
            }
            else if (eventType == NativeMethods.EVENT_OBJECT_DESTROY ||
                     eventType == NativeMethods.EVENT_OBJECT_HIDE ||
                     eventType == NativeMethods.EVENT_OBJECT_SHOW)
            {
                if (_bar != null && !_bar.IsDisposed && !_bar.IsDragging)
                {
                    if (eventType == NativeMethods.EVENT_OBJECT_DESTROY)
                    {
                        _lastActiveAgHwnd = IntPtr.Zero;
                        PollActiveAntigravityWindowTitle(true);
                        EnsureProcessLocationHook();
                    }
                    _bar.EnsureDockedAndZOrder();
                }
            }
        }

        private void SetBarStyle(string style)
        {
            _config.BarStyle = style;
            _config.BarCustomWidth = 0;
            _config.BarCustomHeight = 0;
            ConfigStore.Save(_config);
            if (_bar != null && !_bar.IsDisposed)
            {
                _bar.RenderLayered(true);
                _bar.EnsureDockedAndZOrder();
            }
        }

        private void SetThemeMode(string themeMode)
        {
            _config.ThemeMode = themeMode;
            ConfigStore.Save(_config);
            ThemeManager.SetMode(themeMode);
            ApplyThemeAcrossWindows();
        }

        private void ToggleLiquidGlassMode()
        {
            _config.LiquidGlass = !_config.LiquidGlass;
            ConfigStore.Save(_config);
            ApplyThemeAcrossWindows();
        }

        private void ApplyThemeAcrossWindows()
        {
            if (_bar != null && !_bar.IsDisposed) _bar.RenderLayered(true);
            if (_popup != null && !_popup.IsDisposed) _popup.RefreshThemeChrome();
            if (_hoverPeek != null && !_hoverPeek.IsDisposed) _hoverPeek.RefreshThemeChrome();
            if (_contextMenu != null && !_contextMenu.IsDisposed) _contextMenu.RefreshThemeChrome();
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color)
            {
                ThemeManager.RefreshSystemTheme(true);
                if (_bar != null && !_bar.IsDisposed && _bar.IsHandleCreated)
                {
                    try { _bar.BeginInvoke(new Action(ApplyThemeAcrossWindows)); } catch { }
                }
            }
        }

        private void ResetBarPosition()
        {
            if (_bar != null && !_bar.IsDisposed)
            {
                _bar.ResetToTaskbarDefault();
            }
            EnsureProcessLocationHook();
            if (_popup != null && _popup.Visible)
            {
                _popup.ShowNearBar(_bar.GetActualScreenBounds());
                _popup.Invalidate();
            }
        }

        private void ToggleLanguageAndRefresh()
        {
            string nextLang = I18n.ToggleLanguage();
            _config.Language = nextLang;
            ConfigStore.Save(_config);
            _engine.InvalidateLanguageCache();
            RefreshAll(false);
            if (_bar != null && !_bar.IsDisposed) _bar.RenderLayered(true);
            if (_popup != null && !_popup.IsDisposed) _popup.Invalidate();
            if (_contextMenu != null && !_contextMenu.IsDisposed) _contextMenu.Invalidate();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_bar != null && !_bar.IsDisposed)
            {
                _bar.BeginInvoke(new Action(() =>
                {
                    if (!_bar.IsDisposed) _bar.HandleDisplaySettingsChanged();
                }));
            }
        }

        private void OnOutsideClickWatchTick(object sender, EventArgs e)
        {
            if (_popup == null || !_popup.Visible)
            {
                _outsideClickTimer.Stop();
                return;
            }

            if ((NativeMethods.GetAsyncKeyState(0x1B) & 0x8000) != 0)
            {
                _popup.Hide();
                return;
            }

            bool isDown = ((NativeMethods.GetAsyncKeyState(0x01) & 0x8000) != 0) ||
                          ((NativeMethods.GetAsyncKeyState(0x02) & 0x8000) != 0);

            if (isDown && !_wasMouseDown)
            {
                if (!_popup.IsMenuOpen)
                {
                    Point pt = Cursor.Position;
                    Rectangle barRc = _bar != null ? _bar.GetActualScreenBounds() : Rectangle.Empty;
                    if (!_popup.Bounds.Contains(pt) && !barRc.Contains(pt))
                    {
                        _popup.Hide();
                    }
                }
            }
            _wasMouseDown = isDown;
        }

        private void OnWinEventForeground(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (eventType != NativeMethods.EVENT_SYSTEM_FOREGROUND &&
                eventType != NativeMethods.EVENT_SYSTEM_MINIMIZESTART &&
                eventType != NativeMethods.EVENT_SYSTEM_MINIMIZEEND)
            {
                return;
            }

            if (hwnd != IntPtr.Zero && IsAntigravityMainWindow(hwnd) && !NativeMethods.IsIconic(hwnd))
            {
                _lastActiveAgHwnd = hwnd;
                EnsureProcessLocationHook();
                if (PollActiveAntigravityWindowTitle(false))
                    RefreshAll(false);
            }

            if (_bar != null && !_bar.IsDisposed && !_bar.IsDragging)
                _bar.EnsureDockedAndZOrder();
        }

        private DateTime _lastVsCodeExtCheckUtc = DateTime.MinValue;
        private long _lastVsCodeExtDirStamp = -1L;
        private bool _hasOfficialVsCodeExt;

        private bool HasOfficialVsCodeExtension(DateTime nowUtc)
        {
            if ((nowUtc - _lastVsCodeExtCheckUtc).TotalSeconds < 60.0 && _lastVsCodeExtDirStamp >= 0)
                return _hasOfficialVsCodeExt;

            _lastVsCodeExtCheckUtc = nowUtc;
            try
            {
                string userProfile = Path.GetDirectoryName(Path.GetDirectoryName(_agRoot)) ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string extStable = Path.Combine(userProfile, ".vscode", "extensions");
                string extInsiders = Path.Combine(userProfile, ".vscode-insiders", "extensions");
                long t1 = Directory.Exists(extStable) ? Directory.GetLastWriteTimeUtc(extStable).Ticks : 0L;
                long t2 = Directory.Exists(extInsiders) ? Directory.GetLastWriteTimeUtc(extInsiders).Ticks : 0L;
                long stamp = unchecked((t1 * 31L) ^ t2);
                if (stamp == _lastVsCodeExtDirStamp)
                    return _hasOfficialVsCodeExt;

                _lastVsCodeExtDirStamp = stamp;
                bool found = false;
                if (t1 > 0)
                {
                    foreach (string d in Directory.EnumerateDirectories(extStable, "google.google-antigravity*"))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found && t2 > 0)
                {
                    foreach (string d in Directory.EnumerateDirectories(extInsiders, "google.google-antigravity*"))
                    {
                        found = true;
                        break;
                    }
                }
                _hasOfficialVsCodeExt = found;
            }
            catch { }
            return _hasOfficialVsCodeExt;
        }

        private void RefreshAgPidsIfNeeded(bool force)
        {
            DateTime nowUtc = DateTime.UtcNow;
            if (!force && _agPidCache.Count > 0 && (nowUtc - _lastPidScanUtc).TotalSeconds < 12.0)
                return;

            _lastPidScanUtc = nowUtc;
            bool allowVsCode = HasOfficialVsCodeExtension(nowUtc);
            _agPidCache.Clear();
            try
            {
                foreach (Process p in Process.GetProcesses())
                {
                    using (p)
                    {
                        string nm = p.ProcessName ?? "";
                        bool isMatch = nm.IndexOf("Antigravity", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!isMatch && allowVsCode &&
                            (string.Equals(nm, "Code", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(nm, "Code - Insiders", StringComparison.OrdinalIgnoreCase)))
                        {
                            isMatch = true;
                        }
                        if (isMatch)
                        {
                            _agPidCache.Add((uint)p.Id);
                        }
                    }
                }
            }
            catch { }
        }

        private bool IsAntigravityMainWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !NativeMethods.IsWindowVisible(hWnd)) return false;
            var cls = new StringBuilder(128);
            NativeMethods.GetClassName(hWnd, cls, cls.Capacity);
            if (cls.ToString() != "Chrome_WidgetWin_1") return false;

            uint pid;
            NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
            if (_agPidCache.Contains(pid)) return true;

            RefreshAgPidsIfNeeded(true);
            return _agPidCache.Contains(pid);
        }

        private bool PollActiveAntigravityWindowTitle(bool forceDiscover)
        {
            RefreshAgPidsIfNeeded(forceDiscover);

            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg != IntPtr.Zero && IsAntigravityMainWindow(fg))
            {
                _lastActiveAgHwnd = fg;
            }
            else if (_lastActiveAgHwnd == IntPtr.Zero || !NativeMethods.IsWindow(_lastActiveAgHwnd) || !NativeMethods.IsWindowVisible(_lastActiveAgHwnd))
            {
                IntPtr found = IntPtr.Zero;
                NativeMethods.EnumWindows((h, l) =>
                {
                    if (IsAntigravityMainWindow(h))
                    {
                        var tb = new StringBuilder(256);
                        NativeMethods.GetWindowText(h, tb, tb.Capacity);
                        if (tb.Length > 0)
                        {
                            found = h;
                            return false;
                        }
                    }
                    return true;
                }, IntPtr.Zero);
                _lastActiveAgHwnd = found;
            }

            if (_lastActiveAgHwnd != IntPtr.Zero)
            {
                var sb = new StringBuilder(512);
                NativeMethods.GetWindowText(_lastActiveAgHwnd, sb, sb.Capacity);
                string newTitle = sb.ToString().Trim();
                if (!string.IsNullOrEmpty(newTitle) && newTitle != _currentAgWinTitle)
                {
                    _currentAgWinTitle = newTitle;
                    return true;
                }
            }
            return false;
        }

        private void TogglePopupFromBar()
        {
            if (_hoverPeek != null && _hoverPeek.Visible) _hoverPeek.Hide();
            if (_contextMenu != null && _contextMenu.Visible) _contextMenu.Hide();
            if (_popup.Visible)
            {
                _popup.Hide();
                return;
            }
            OpenPopupNearBar();
        }

        private void OpenPopupNearBar()
        {
            RefreshAll(false);
            _popup.ShowNearBar(_bar.GetActualScreenBounds());
            _bar.EnsureDockedAndZOrder();
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            if (_bar != null && !_bar.IsDisposed && !_bar.IsDragging)
            {
                _bar.EnsureDockedAndZOrder();
            }
            RefreshAll(false);
        }

        private void RefreshAll(bool forceFull)
        {
            DashboardData data = _engine.Query(_selectedConvKey, forceFull, _currentAgWinTitle);
            _latestData = data;
            _popup.UpdateData(data, _selectedConvKey);
            if (_hoverPeek != null && !_hoverPeek.IsDisposed && _hoverPeek.Visible)
            {
                _hoverPeek.UpdateTelemetry(data, _popup.CurrentScaleMode);
            }
            _bar.UpdateTelemetry(data, _popup.CurrentScaleMode);
        }

        private void OpenBrainFolder()
        {
            string gemDir = Path.GetDirectoryName(_agRoot) ?? _agRoot;
            string dir = null;

            if (_latestData != null && _latestData.ActiveHud != null && !string.IsNullOrEmpty(_latestData.ActiveHud.Key))
            {
                int colon = _latestData.ActiveHud.Key.IndexOf(':');
                if (colon > 0)
                {
                    string sfFolder = _latestData.ActiveHud.Key.Substring(0, colon);
                    string candidate = Path.Combine(gemDir, sfFolder, "brain");
                    if (Directory.Exists(candidate)) dir = candidate;
                }
            }

            if (string.IsNullOrEmpty(dir))
            {
                string[] fallbacks = { "antigravity", "antigravity-insiders", "antigravity-ide", "antigravity-cli" };
                for (int i = 0; i < fallbacks.Length; i++)
                {
                    string candidate = Path.Combine(gemDir, fallbacks[i], "brain");
                    if (Directory.Exists(candidate))
                    {
                        dir = candidate;
                        break;
                    }
                }
            }

            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                try { Process.Start("explorer.exe", dir); } catch { }
            }
        }

        private void ExitCleanly()
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _timer.Stop();
            _winTitleWatchTimer.Stop();
            _outsideClickTimer.Stop();
            if (_locEventHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_locEventHook);
                _locEventHook = IntPtr.Zero;
            }
            if (_winEventHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_winEventHook);
                _winEventHook = IntPtr.Zero;
            }
            if (_hoverPeek != null && !_hoverPeek.IsDisposed) _hoverPeek.Close();
            if (_contextMenu != null && !_contextMenu.IsDisposed) _contextMenu.Close();
            if (_popup != null && !_popup.IsDisposed) _popup.Close();
            if (_bar != null && !_bar.IsDisposed) _bar.Close();
            Application.Exit();
        }
    }
}
