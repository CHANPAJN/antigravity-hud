using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AntigravityHud
{
    internal sealed class TaskbarCapsuleBarForm : Form
    {
        private const int LongPressThresholdMs = 260;
        private const int DragStartPixels = 6;
        private const int SnapThresholdPx = 10;
        private const int EdgeMarginLogicalPx = 6;

        private readonly float _dpi;
        private readonly Action _onLeftTogglePopup;
        private readonly Action _onPositionChanged;
        private readonly Action<Point> _onRightShowMenu;
        private readonly Action<bool, Rectangle> _onHoverPeekChanged;
        private readonly UserConfig _config;
        private readonly System.Windows.Forms.Timer _longPressTimer;
        private readonly System.Windows.Forms.Timer _hoverPeekTimer;

        private DashboardData _data = new DashboardData();
        private ScaleMode _scaleMode = ScaleMode.Auto;
        private bool _hovered;
        private bool _peekShown;
        private int _hoverLocalX = -1;
        private bool _popupOpen;
        private string _lastRenderSig = "";
        private int _barWidth;
        private int _barHeight;

        // Long-press drag & 8-way dynamic resize/scale state machine
        private bool _leftPressActive;
        private bool _isDragging;
        private bool _isResizing;
        private int _resizeSide;  // -1 = left, +1 = right, 0 = none
        private int _resizeSideV; // -1 = top, +1 = bottom, 0 = none
        private int _hoverGripSide;
        private int _hoverGripV;
        private Rectangle _resizeStartRect;
        private int _resizeCurrentWidth;
        private int _resizeCurrentHeight;
        private Point _pressStartScreenPt;
        private Rectangle _pressStartRect;
        private Point _dragCurrentTopLeft;

        // Window-follow zero-lag integration callbacks
        private Func<Point, IntPtr> _findAgWindowAtPoint;
        private Func<IntPtr> _getTrackedAgWindow;
        private Func<bool> _isAgForegroundOrOwned;
        private Action<int, int> _onWindowFollowDelta;
        private bool _wasTopMostApplied = true;

        public TaskbarCapsuleBarForm(
            float dpiScale,
            UserConfig config,
            Action onLeftTogglePopup,
            Action onPositionChanged,
            Action<Point> onRightShowMenu,
            Action<bool, Rectangle> onHoverPeekChanged = null)
        {
            _dpi = dpiScale;
            _config = config ?? new UserConfig();
            _onLeftTogglePopup = onLeftTogglePopup;
            _onPositionChanged = onPositionChanged;
            _onRightShowMenu = onRightShowMenu;
            _onHoverPeekChanged = onHoverPeekChanged;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;

            _barHeight = ResolveConfiguredBarHeight();
            _barWidth = S(380);
            Size = new Size(_barWidth, _barHeight);
            Cursor = Cursors.Hand;

            _longPressTimer = new System.Windows.Forms.Timer { Interval = LongPressThresholdMs };
            _longPressTimer.Tick += OnLongPressTimerTick;

            _hoverPeekTimer = new System.Windows.Forms.Timer { Interval = 180 };
            _hoverPeekTimer.Tick += (s, e) =>
            {
                _hoverPeekTimer.Stop();
                if (_hovered && !_popupOpen && !_isDragging && !_isResizing && !_leftPressActive &&
                    _hoverGripSide == 0 && _hoverGripV == 0)
                {
                    _peekShown = true;
                    if (_onHoverPeekChanged != null)
                        _onHoverPeekChanged(true, GetActualScreenBounds());
                }
            };

            MouseEnter += (s, e) =>
            {
                if (!_hovered) { _hovered = true; RenderLayered(true); }
                ScheduleHoverPeekIfEligible();
            };
            MouseLeave += (s, e) =>
            {
                _hoverLocalX = -1;
                _hoverGripSide = 0;
                _hoverGripV = 0;
                HideHoverPeekImmediate();
                if (!_isDragging && !_isResizing)
                {
                    Cursor = Cursors.Hand;
                    if (_hovered) { _hovered = false; RenderLayered(true); }
                }
            };
            MouseDown += OnBarMouseDown;
            MouseMove += OnBarMouseMove;
            MouseUp += OnBarMouseUp;
            MouseCaptureChanged += OnBarCaptureChanged;
        }

        private int ResolveConfiguredBarHeight()
        {
            if (_isResizing && _resizeCurrentHeight > 0) return _resizeCurrentHeight;
            int lh = (_config != null && _config.BarCustomHeight > 0)
                ? Math.Max(22, Math.Min(60, _config.BarCustomHeight))
                : 30;
            return S(lh);
        }

        private void ScheduleHoverPeekIfEligible()
        {
            if (_onHoverPeekChanged == null) return;
            if (_hovered && !_popupOpen && !_isDragging && !_isResizing && !_leftPressActive &&
                _hoverGripSide == 0 && _hoverGripV == 0)
            {
                if (!_peekShown && !_hoverPeekTimer.Enabled)
                {
                    _hoverPeekTimer.Start();
                }
            }
            else
            {
                HideHoverPeekImmediate();
            }
        }

        private void HideHoverPeekImmediate()
        {
            if (_hoverPeekTimer != null) _hoverPeekTimer.Stop();
            if (_peekShown)
            {
                _peekShown = false;
                if (_onHoverPeekChanged != null)
                    _onHoverPeekChanged(false, Rectangle.Empty);
            }
        }

        public bool IsDragging
        {
            get { return _isDragging || _isResizing; }
        }

        private void HitResizeEdges(int localX, int localY, out int sideH, out int sideV)
        {
            int gripW = Math.Max(8, S(10));
            int gripH = Math.Max(3, S(4));
            sideH = 0;
            sideV = 0;
            if (localX >= 0 && localX <= gripW) sideH = -1;
            else if (localX >= _barWidth - gripW && localX <= _barWidth) sideH = 1;

            if (localY >= 0 && localY <= gripH) sideV = -1;
            else if (localY >= _barHeight - gripH && localY <= _barHeight) sideV = 1;
        }

        private static Cursor ResolveResizeCursor(int sideH, int sideV)
        {
            if (sideH != 0 && sideV != 0)
            {
                return (sideH == sideV) ? Cursors.SizeNWSE : Cursors.SizeNESW;
            }
            if (sideH != 0) return Cursors.SizeWE;
            if (sideV != 0) return Cursors.SizeNS;
            return Cursors.Hand;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00080000 | 0x00000080 | 0x00000008 | 0x08000000;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_MOUSEACTIVATE = 0x0021;
            const int MA_NOACTIVATE = 3;
            if (m.Msg == WM_MOUSEACTIVATE)
            {
                m.Result = new IntPtr(MA_NOACTIVATE);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_longPressTimer != null)
                {
                    _longPressTimer.Stop();
                    _longPressTimer.Dispose();
                }
                if (_hoverPeekTimer != null)
                {
                    _hoverPeekTimer.Stop();
                    _hoverPeekTimer.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        private int S(float logicalPx)
        {
            return (int)Math.Round(logicalPx * _dpi);
        }

        public void SetPopupOpenState(bool isOpen)
        {
            if (_popupOpen != isOpen)
            {
                _popupOpen = isOpen;
                if (isOpen) HideHoverPeekImmediate();
                RenderLayered(true);
            }
        }

        public void UpdateTelemetry(DashboardData data, ScaleMode scaleMode)
        {
            _data = data ?? new DashboardData();
            _scaleMode = scaleMode;
            if (!_isDragging)
            {
                RenderLayered(false);
            }
        }

        public void BindWindowIntegration(
            Func<Point, IntPtr> findAgWindowAtPoint,
            Func<IntPtr> getTrackedAgWindow,
            Func<bool> isAgForegroundOrOwned,
            Action<int, int> onWindowFollowDelta)
        {
            _findAgWindowAtPoint = findAgWindowAtPoint;
            _getTrackedAgWindow = getTrackedAgWindow;
            _isAgForegroundOrOwned = isAgForegroundOrOwned;
            _onWindowFollowDelta = onWindowFollowDelta;
        }

        public bool AttachToAntigravityWindow(IntPtr agHwnd, Rectangle capsuleRect)
        {
            NativeMethods.RECT winRc;
            if (agHwnd == IntPtr.Zero || !NativeMethods.TryGetVisibleWindowRect(agHwnd, out winRc))
                return false;

            int winMidX = (winRc.Left + winRc.Right) / 2;
            int winMidY = (winRc.Top + winRc.Bottom) / 2;
            int capMidX = capsuleRect.Left + capsuleRect.Width / 2;
            int capMidY = capsuleRect.Top + capsuleRect.Height / 2;

            bool alignRight = capMidX >= winMidX;
            bool alignBottom = capMidY >= winMidY;

            Screen scr = Screen.FromRectangle(capsuleRect);
            _config.AnchorMode = "window-follow";
            _config.MonitorDeviceName = scr.DeviceName ?? "";
            _config.HorizontalAlign = alignRight ? "right" : "left";
            _config.VerticalAlign = alignBottom ? "bottom" : "top";
            _config.WinOffsetX = alignRight
                ? Math.Max(S(4), winRc.Right - capsuleRect.Right)
                : Math.Max(S(4), capsuleRect.Left - winRc.Left);
            _config.WinOffsetY = alignBottom
                ? Math.Max(S(4), winRc.Bottom - capsuleRect.Bottom)
                : Math.Max(S(4), capsuleRect.Top - winRc.Top);
            _config.CustomX = alignRight ? capsuleRect.Right : capsuleRect.Left;
            _config.CustomY = capsuleRect.Top;
            return true;
        }

        public void ResetToTaskbarDefault()
        {
            _config.AnchorMode = "taskbar-auto";
            _config.HorizontalAlign = "right";
            _config.VerticalAlign = "bottom";
            _config.MonitorDeviceName = "";
            if (_onPositionChanged != null) _onPositionChanged();
            RenderLayered(true);
            EnsureDockedAndZOrder();
        }

        public void HandleDisplaySettingsChanged()
        {
            if (_isDragging) return;
            RenderLayered(true);
            EnsureDockedAndZOrder();
        }

        private int _pendingResizeH;
        private int _pendingResizeV;

        private void OnBarMouseDown(object sender, MouseEventArgs e)
        {
            HideHoverPeekImmediate();
            if (e.Button == MouseButtons.Left)
            {
                int gripH, gripV;
                HitResizeEdges(e.X, e.Y, out gripH, out gripV);
                _leftPressActive = true;
                _isDragging = false;
                _isResizing = false;
                _pendingResizeH = gripH;
                _pendingResizeV = gripV;
                _pressStartScreenPt = Cursor.Position;
                _pressStartRect = GetActualScreenBounds();
                _dragCurrentTopLeft = new Point(_pressStartRect.X, _pressStartRect.Y);

                if (gripH != 0 || gripV != 0)
                {
                    _longPressTimer.Stop();
                    _resizeStartRect = _pressStartRect;
                    _resizeCurrentWidth = _resizeStartRect.Width;
                    _resizeCurrentHeight = _resizeStartRect.Height;
                    Cursor = ResolveResizeCursor(gripH, gripV);
                    return;
                }

                if (!_config.PositionLocked)
                {
                    _longPressTimer.Stop();
                    _longPressTimer.Start();
                }
            }
            else if (e.Button == MouseButtons.Right && _onRightShowMenu != null)
            {
                CancelPendingPress();
                _onRightShowMenu(Cursor.Position);
            }
        }

        private void OnLongPressTimerTick(object sender, EventArgs e)
        {
            _longPressTimer.Stop();
            if (_leftPressActive && !_isDragging && !_config.PositionLocked)
            {
                BeginDrag();
            }
        }

        private void BeginDrag()
        {
            _isDragging = true;
            _dragCurrentTopLeft = new Point(_pressStartRect.X, _pressStartRect.Y);
            Capture = true;
            Cursor = Cursors.SizeAll;

            // Hide popup while repositioning so nothing overlaps awkwardly
            if (_popupOpen && _onLeftTogglePopup != null)
            {
                _onLeftTogglePopup();
            }

            RenderLayered(true);
        }

        private void OnBarMouseMove(object sender, MouseEventArgs e)
        {
            if (!_leftPressActive)
            {
                int gSide, gSideV;
                HitResizeEdges(e.X, e.Y, out gSide, out gSideV);
                Cursor = ResolveResizeCursor(gSide, gSideV);
                bool gripChanged = (gSide != _hoverGripSide) || (gSideV != _hoverGripV);
                bool glintMoved = _hovered && (_config == null || _config.LiquidGlass) && Math.Abs(e.X - _hoverLocalX) >= 8;
                _hoverGripSide = gSide;
                _hoverGripV = gSideV;
                ScheduleHoverPeekIfEligible();

                if (gripChanged || glintMoved)
                {
                    _hoverLocalX = e.X;
                    RenderLayered(true);
                }
                return;
            }

            Point curPt = Cursor.Position;
            int dx = curPt.X - _pressStartScreenPt.X;
            int dy = curPt.Y - _pressStartScreenPt.Y;

            if (!_isResizing && (_pendingResizeH != 0 || _pendingResizeV != 0))
            {
                if (Math.Abs(dx) >= 4 || Math.Abs(dy) >= 4)
                {
                    _isResizing = true;
                    _resizeSide = _pendingResizeH;
                    _resizeSideV = _pendingResizeV;
                    Capture = true;
                }
                else
                {
                    return;
                }
            }

            if (_isResizing)
            {
                int nextW = _resizeCurrentWidth;
                int nextH = _resizeCurrentHeight;
                Screen rScr = Screen.FromRectangle(_resizeStartRect);
                int maxScreenW = Math.Max(S(120), rScr.Bounds.Width - S(8));

                if (_resizeSide != 0)
                {
                    int rawW = _resizeSide > 0
                        ? (curPt.X - _resizeStartRect.Left)
                        : (_resizeStartRect.Right - curPt.X);
                    nextW = Math.Max(S(56), Math.Min(maxScreenW, rawW));
                }
                if (_resizeSideV != 0)
                {
                    int rawH = _resizeSideV > 0
                        ? (curPt.Y - _resizeStartRect.Top)
                        : (_resizeStartRect.Bottom - curPt.Y);
                    nextH = Math.Max(S(22), Math.Min(S(58), rawH));
                }

                if (Math.Abs(nextW - _resizeCurrentWidth) >= 2 || Math.Abs(nextH - _resizeCurrentHeight) >= 1)
                {
                    _resizeCurrentWidth = nextW;
                    _resizeCurrentHeight = nextH;
                    RenderLayered(true);
                }
                return;
            }

            if (!_isDragging)
            {
                if (!_config.PositionLocked && (Math.Abs(dx) >= DragStartPixels || Math.Abs(dy) >= DragStartPixels))
                {
                    _longPressTimer.Stop();
                    BeginDrag();
                }
                else
                {
                    return;
                }
            }

            int rawX = _pressStartRect.X + dx;
            int rawY = _pressStartRect.Y + dy;
            Point snapped = ApplySnapAndClamp(rawX, rawY, _barWidth, _barHeight, curPt, (ModifierKeys & Keys.Alt) == 0);
            _dragCurrentTopLeft = snapped;

            NativeMethods.SetWindowPos(
                Handle, NativeMethods.HWND_TOPMOST,
                snapped.X, snapped.Y, _barWidth, _barHeight,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        private void OnBarMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !_leftPressActive) return;

            _longPressTimer.Stop();
            _leftPressActive = false;
            _pendingResizeH = 0;
            _pendingResizeV = 0;

            if (_isResizing)
            {
                FinishResize(true);
            }
            else if (_isDragging)
            {
                FinishDrag(true);
            }
            else
            {
                if (_onLeftTogglePopup != null)
                {
                    _onLeftTogglePopup();
                }
            }
        }

        private void OnBarCaptureChanged(object sender, EventArgs e)
        {
            if ((_isDragging || _isResizing) && !Capture)
            {
                _longPressTimer.Stop();
                _leftPressActive = false;
                if (_isResizing) FinishResize(true);
                else FinishDrag(true);
            }
        }

        private void CancelPendingPress()
        {
            _longPressTimer.Stop();
            _leftPressActive = false;
            _pendingResizeH = 0;
            _pendingResizeV = 0;
            if (_isResizing)
            {
                FinishResize(false);
            }
            else if (_isDragging)
            {
                FinishDrag(false);
            }
        }

        private void FinishResize(bool commit)
        {
            int resizeAxesH = _resizeSide;
            int resizeAxesV = _resizeSideV;
            int targetW = _resizeCurrentWidth;
            int targetH = _resizeCurrentHeight;
            Rectangle startRc = _resizeStartRect;

            _isResizing = false;
            _resizeSide = 0;
            _resizeSideV = 0;
            if (Capture) Capture = false;
            Cursor = Cursors.Hand;

            if (commit)
            {
                // Compute the exact final rectangle directly from the user's drag state (never trust stale pre-render rect)
                int finalW = resizeAxesH != 0 ? Math.Max(S(56), targetW) : startRc.Width;
                int finalH = resizeAxesV != 0 ? Math.Max(S(22), Math.Min(S(58), targetH)) : startRc.Height;
                int finalX = resizeAxesH > 0
                    ? startRc.Left
                    : (resizeAxesH < 0 ? (startRc.Right - finalW) : startRc.Left);
                int finalY = resizeAxesV > 0
                    ? startRc.Top
                    : (resizeAxesV < 0 ? (startRc.Bottom - finalH) : startRc.Top);

                Screen scr = Screen.FromRectangle(startRc);
                finalX = Math.Max(scr.Bounds.Left + S(2), Math.Min(finalX, scr.Bounds.Right - finalW - S(2)));
                finalY = Math.Max(scr.Bounds.Top + S(2), Math.Min(finalY, scr.Bounds.Bottom - finalH - S(2)));
                var finalRc = new Rectangle(finalX, finalY, finalW, finalH);

                if (resizeAxesH != 0)
                {
                    _config.BarStyle = "custom";
                    _config.BarCustomWidth = Math.Max(56, (int)Math.Round(finalW / _dpi));
                }
                if (resizeAxesV != 0)
                {
                    int lh = Math.Max(22, Math.Min(60, (int)Math.Round(finalH / _dpi)));
                    _config.BarCustomHeight = (Math.Abs(lh - 30) <= 1) ? 0 : lh;
                }

                // Only keep window-follow if the capsule is STILL genuinely inside the tracked Antigravity window
                // AND fits comfortably inside its width; otherwise detach cleanly to custom desktop coordinates!
                bool keepWinFollow = false;
                if (_config.IsWindowFollow && _getTrackedAgWindow != null)
                {
                    IntPtr agHwnd = _getTrackedAgWindow();
                    NativeMethods.RECT agRc;
                    if (agHwnd != IntPtr.Zero && !NativeMethods.IsIconic(agHwnd) &&
                        NativeMethods.TryGetVisibleWindowRect(agHwnd, out agRc))
                    {
                        Point mid = new Point(finalRc.Left + finalRc.Width / 2, finalRc.Top + finalRc.Height / 2);
                        int agW = agRc.Right - agRc.Left;
                        bool centerInside = mid.X >= agRc.Left && mid.X <= agRc.Right &&
                                            mid.Y >= agRc.Top && mid.Y <= agRc.Bottom;
                        bool fitsInside = finalRc.Width <= agW - S(12) &&
                                          finalRc.Left >= agRc.Left - S(8) &&
                                          finalRc.Right <= agRc.Right + S(8);
                        if (centerInside && fitsInside)
                        {
                            keepWinFollow = AttachToAntigravityWindow(agHwnd, finalRc);
                        }
                    }
                }

                if (!keepWinFollow)
                {
                    // Pin the opposite stationary edge so there is 0px jump on mouse release!
                    bool pinRightEdge = resizeAxesH < 0
                        ? true
                        : (resizeAxesH > 0 ? false : ((finalRc.Left + finalRc.Width / 2) >= (scr.Bounds.Left + scr.Bounds.Width / 2)));
                    _config.AnchorMode = "custom";
                    _config.MonitorDeviceName = scr.DeviceName ?? "";
                    _config.HorizontalAlign = pinRightEdge ? "right" : "left";
                    _config.CustomX = pinRightEdge ? finalRc.Right : finalRc.Left;
                    _config.CustomY = finalRc.Top;
                }

                if (_onPositionChanged != null)
                {
                    _onPositionChanged();
                }
            }

            RenderLayered(true);
            EnsureDockedAndZOrder();
        }

        private void FinishDrag(bool commitPosition)
        {
            _isDragging = false;
            if (Capture) Capture = false;
            Cursor = Cursors.Hand;

            if (commitPosition)
            {
                Rectangle cur = GetActualScreenBounds();
                Point centerPt = new Point(cur.Left + cur.Width / 2, cur.Top + cur.Height / 2);

                bool onTaskbar = false;
                IntPtr hTray = NativeMethods.FindWindow("Shell_TrayWnd", null);
                if (hTray != IntPtr.Zero)
                {
                    NativeMethods.RECT rcTray;
                    if (NativeMethods.GetWindowRect(hTray, out rcTray))
                    {
                        onTaskbar = centerPt.X >= rcTray.Left && centerPt.X <= rcTray.Right &&
                                    centerPt.Y >= rcTray.Top && centerPt.Y <= rcTray.Bottom;
                    }
                }

                bool attachedToAg = false;
                if (!onTaskbar && (ModifierKeys & Keys.Alt) == 0 && _findAgWindowAtPoint != null)
                {
                    IntPtr hitAg = _findAgWindowAtPoint(centerPt);
                    if (hitAg != IntPtr.Zero)
                    {
                        attachedToAg = AttachToAntigravityWindow(hitAg, cur);
                    }
                }

                if (!attachedToAg)
                {
                    Screen scr = Screen.FromRectangle(cur);
                    int scrCenterX = scr.Bounds.Left + scr.Bounds.Width / 2;
                    bool alignRight = centerPt.X >= scrCenterX;

                    _config.AnchorMode = "custom";
                    _config.MonitorDeviceName = scr.DeviceName ?? "";
                    _config.HorizontalAlign = alignRight ? "right" : "left";
                    // Anchor to right edge when placed on the right half so dynamic width changes never drift off-screen
                    _config.CustomX = alignRight ? cur.Right : cur.Left;
                    _config.CustomY = cur.Top;
                }

                if (_onPositionChanged != null)
                {
                    _onPositionChanged();
                }
            }

            RenderLayered(true);
            EnsureDockedAndZOrder();
        }

        private Point ApplySnapAndClamp(int rawX, int rawY, int barW, int barH, Point cursorScreenPt, bool enableSnap)
        {
            Screen scr = Screen.FromPoint(cursorScreenPt);
            Rectangle sb = scr.Bounds;
            Rectangle wa = scr.WorkingArea;
            int margin = S(EdgeMarginLogicalPx);
            int snap = S(SnapThresholdPx);

            int x = rawX;
            int y = rawY;

            if (enableSnap)
            {
                // Snap inside Antigravity window titlebar / edges when hovering over an Antigravity window
                if (_findAgWindowAtPoint != null)
                {
                    IntPtr hitAg = _findAgWindowAtPoint(cursorScreenPt);
                    NativeMethods.RECT rcAg;
                    if (hitAg != IntPtr.Zero && NativeMethods.TryGetVisibleWindowRect(hitAg, out rcAg))
                    {
                        int agPad = S(12);
                        int agTopSlotY = rcAg.Top + S(6);
                        if (Math.Abs(y - agTopSlotY) <= snap) y = agTopSlotY;
                        if (Math.Abs(x - (rcAg.Left + agPad)) <= snap) x = rcAg.Left + agPad;
                        else if (Math.Abs((x + barW) - (rcAg.Right - agPad)) <= snap) x = rcAg.Right - agPad - barW;
                    }
                }

                // Snap to working area edges
                if (Math.Abs(x - (wa.Left + margin)) <= snap) x = wa.Left + margin;
                else if (Math.Abs((x + barW) - (wa.Right - margin)) <= snap) x = wa.Right - margin - barW;

                if (Math.Abs(y - (wa.Top + margin)) <= snap) y = wa.Top + margin;
                else if (Math.Abs((y + barH) - (wa.Bottom - margin)) <= snap) y = wa.Bottom - margin - barH;

                // Snap vertically onto primary taskbar center line when dragging near taskbar
                IntPtr hTray = NativeMethods.FindWindow("Shell_TrayWnd", null);
                if (hTray != IntPtr.Zero)
                {
                    NativeMethods.RECT rcTray;
                    if (NativeMethods.GetWindowRect(hTray, out rcTray) && (rcTray.Bottom - rcTray.Top) >= 24)
                    {
                        if (cursorScreenPt.X >= rcTray.Left && cursorScreenPt.X <= rcTray.Right)
                        {
                            int trayCenterY = rcTray.Top + ((rcTray.Bottom - rcTray.Top) - barH) / 2;
                            if (Math.Abs(y - trayCenterY) <= snap + S(4))
                            {
                                y = trayCenterY;
                            }
                        }
                    }
                }
            }

            // Hard clamp inside active screen bounds so the capsule can never get lost off-screen
            int minX = sb.Left + S(2);
            int maxX = Math.Max(minX, sb.Right - barW - S(2));
            int minY = sb.Top + S(2);
            int maxY = Math.Max(minY, sb.Bottom - barH - S(2));

            x = Math.Max(minX, Math.Min(x, maxX));
            y = Math.Max(minY, Math.Min(y, maxY));
            return new Point(x, y);
        }

        private long ResolveBudget(HudSnapshot hud)
        {
            if (_scaleMode == ScaleMode.K256) return 256000L;
            if (_scaleMode == ScaleMode.M1) return 983040L;
            long used = (hud != null && hud.Latest != null) ? hud.Latest.TotalUsed : 0L;
            return used > 512000L ? 983040L : 512000L;
        }

        private int ResolveHostWindowMaxWidth()
        {
            if (!_isResizing && _config != null && _config.IsWindowFollow && _getTrackedAgWindow != null)
            {
                IntPtr agHwnd = _getTrackedAgWindow();
                NativeMethods.RECT winRc;
                if (agHwnd != IntPtr.Zero && NativeMethods.TryGetVisibleWindowRect(agHwnd, out winRc))
                {
                    int winW = winRc.Right - winRc.Left;
                    if (winW > S(100))
                    {
                        return Math.Max(S(72), winW - S(20));
                    }
                }
            }
            return int.MaxValue;
        }

        public Bitmap BuildBarBitmap(out int computedW)
        {
            _barHeight = ResolveConfiguredBarHeight();
            float hScale = Math.Max(0.72f, Math.Min(1.95f, _barHeight / (float)Math.Max(16, S(30))));

            HudSnapshot hud = _data != null ? _data.ActiveHud : null;
            TurnItem lat = hud != null ? hud.Latest : null;
            long budget = ResolveBudget(hud);
            long used = lat != null ? lat.TotalUsed : 0L;
            double rawPct = budget > 0 ? Math.Min(100.0, Math.Max(0.0, used * 100.0 / budget)) : 0.0;
            int pctRound = (rawPct > 0 && rawPct < 1.0) ? 1 : (int)Math.Round(rawPct);

            string sPct = pctRound + "%";
            string sUsed = used > 0 ? I18n.FmtCompact(used) : "0";
            string sBudgetPair = sUsed + "/" + I18n.FmtCompact(budget);
            string sModel = (lat != null && !string.IsNullOrEmpty(lat.ShortTag))
                ? lat.ShortTag
                : I18n.T("待命", "Idle");
            string sConvTitle = (hud != null && !string.IsNullOrEmpty(hud.Title))
                ? hud.Title
                : I18n.T("当前会话", "Active Chat");
            int totalSteps = hud != null ? hud.TotalSteps : 0;
            long remain = Math.Max(0L, budget - used);
            string sBudgetFull = I18n.TF("{0}/{1} · 余{2}", "{0}/{1} · {2} left", sUsed, I18n.FmtCompact(budget), I18n.FmtCompact(remain));
            string sLastIo = lat != null
                ? I18n.TF("入+{0}/出{1}", "In+{0}/Out{1}", I18n.FmtCompact(lat.InTok), I18n.FmtCompact(lat.OutTok))
                : I18n.T("入0/出0", "In0/Out0");

            long bTokSum = hud != null ? (hud.SysTokens + hud.ToolsTokens) : 0L;
            long rpTokSum = hud != null ? hud.RespTokens : 0L;
            long rsTokSum = hud != null ? hud.ResultsTokens : 0L;
            long uTokSum = hud != null ? hud.UserTokens : 0L;
            long catTotal = Math.Max(1L, bTokSum + rpTokSum + rsTokSum + uTokSum);
            int pTools = used > 0 ? (int)Math.Round(rsTokSum * 100.0 / catTotal) : 0;
            int pReply = used > 0 ? (int)Math.Round(rpTokSum * 100.0 / catTotal) : 0;
            string sWeights = I18n.TF("工具{0}%·回复{1}%", "Tools {0}%·Rep {1}%", pTools, pReply);

            long days7Tok = (_data != null && _data.Days7 != null) ? _data.Days7.TotalTokens : 0L;
            long days30Tok = (_data != null && _data.Days30 != null) ? _data.Days30.TotalTokens : 0L;
            string sSteps7d = I18n.TF("第{0}步 · 7日 {1}", "Step {0} · 7d {1}", totalSteps, I18n.FmtBigTokens(days7Tok));
            double memGb = (_data != null && _data.MemGuard != null) ? (_data.MemGuard.AgTotalMB / 1024.0) : 0.0;
            string s30dMem = memGb > 0.05
                ? I18n.TF("30日 {0} · 内存 {1:F2}G", "30d {0} · RAM {1:F2}G", I18n.FmtBigTokens(days30Tok), memGb)
                : I18n.TF("30日 {0}", "30d {0}", I18n.FmtBigTokens(days30Tok));

            long todayTok = (_data != null && _data.Today != null) ? _data.Today.TotalTokens : 0L;
            string sToday = todayTok > 0
                ? I18n.TF("今日 {0}", "Today {0}", I18n.FmtBigTokens(todayTok))
                : I18n.T("今日 0", "Today 0");

            double cPct = lat != null ? lat.CacheHitPct : 0.0;
            string sCache = (hud != null && hud.TotalTurns <= 1 && cPct < 0.5)
                ? I18n.T("首轮", "1st")
                : (Math.Round(cPct) + "%");
            bool activeHere = hud != null && hud.IsRunning && hud.ActiveElapsedSec > 0;
            string style = (_config != null && !string.IsNullOrEmpty(_config.BarStyle)) ? _config.BarStyle : "compact";

            bool hasTps = lat != null && lat.Tps.HasValue;
            string baseTpsCompact = hasTps ? (Math.Round(lat.Tps.Value) + "t/s") : "";
            string baseTpsSpaced = hasTps ? (Math.Round(lat.Tps.Value) + " t/s") : "";

            string sTpsCompact, sTpsSpaced;
            if (activeHere)
            {
                if (hasTps)
                {
                    // Keep compact speed width 100% stable (`27t/s`) so narrow capsules never drop tiers while running;
                    // ring center pulse dot already indicates active execution. Show elapsed seconds in labeled/full tiers.
                    sTpsCompact = baseTpsCompact;
                    sTpsSpaced = baseTpsSpaced + " · " + hud.ActiveElapsedSec + "s";
                }
                else
                {
                    sTpsCompact = hud.ActivePhaseLabel + " " + hud.ActiveElapsedSec + "s";
                    sTpsSpaced = hud.ActivePhaseLabel + " · " + hud.ActiveElapsedSec + "s";
                }
            }
            else if (hasTps)
            {
                sTpsCompact = baseTpsCompact;
                sTpsSpaced = baseTpsSpaced;
            }
            else if (lat != null && lat.DurationSec.HasValue)
            {
                sTpsCompact = Math.Round(lat.DurationSec.Value) + "s";
                sTpsSpaced = sTpsCompact;
            }
            else
            {
                sTpsCompact = "--t/s";
                sTpsSpaced = "-- t/s";
            }

            string iqLbl = hud != null ? hud.IqLabel : I18n.T("思考", "Think");
            string iqPill = hud != null ? hud.IqPill : "--";
            string iqLv = hud != null ? hud.IqLevel : "idle";
            bool running = (hud != null && hud.IsRunning) || (_data != null && _data.ActiveWorkingCount > 0);
            int totalTurns = hud != null ? hud.TotalTurns : 0;
            string fontFamily = I18n.UiFontFamily;

            float fBoldPx = Math.Max(9.5f, S(12.2f) * hScale);
            float fRegPx = Math.Max(9.5f, S(12.0f) * hScale);
            float fMonoPx = Math.Max(9.0f, S(11.5f) * hScale);

            using (var fBold = new Font(fontFamily, fBoldPx, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fReg = new Font(fontFamily, fRegPx, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var fMono = new Font(fontFamily, fMonoPx, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                // Measure all 10 progressive auto-completion tiers:
                // Tier 0: [Ring 96%]
                // Tier 1: [Ring 96% | 17t/s]  <-- Speed t/s prioritized right after context %!
                // Tier 2: [Ring 96% | 17t/s | * 100%]
                // Tier 3: [Ring 96% | 17t/s | * 100% | IQ]  ("minimal")
                // Tier 4: [Ring 96% 486k | 17t/s | * 100% | IQ]  ("compact")
                // Tier 5: [Ring 96% 486k | 17 t/s | * Cache 100% | Think IQ]  ("labeled")
                // Tier 6..9: Full model + cap + today + 7d/steps + weights/IO + 30d/RAM
                const int MaxTier = 9;
                int[] tierWidths = new int[MaxTier + 1];
                int[] tierSeps = new int[MaxTier + 1];
                int naturalTitleW = 0;
                using (var tmpBmp = new Bitmap(16, 16, PixelFormat.Format32bppArgb))
                using (Graphics gm = Graphics.FromImage(tmpBmp))
                {
                    gm.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    naturalTitleW = (int)Math.Ceiling(gm.MeasureString("· " + sConvTitle, fReg, 1200, StringFormat.GenericTypographic).Width) + S(6);
                    for (int t = 0; t <= MaxTier; t++)
                    {
                        string tpsForTier = t >= 5 ? sTpsSpaced : sTpsCompact;
                        int sc;
                        tierWidths[t] = DrawCapsuleContents(
                            gm, 0, _barHeight, hScale, false, t, 0, 0, 0, out sc,
                            hud, budget, rawPct, sPct, sUsed, sBudgetPair, sBudgetFull, sLastIo, sWeights,
                            sModel, sConvTitle, sSteps7d, s30dMem, sToday,
                            cPct, totalTurns, sCache,
                            tpsForTier, iqLbl, iqPill, iqLv, running, _isDragging,
                            fBold, fReg, fMono);
                        tierSeps[t] = sc;
                    }
                }

                int hostCapW = ResolveHostWindowMaxWidth();
                int customPx = (_config != null && _config.BarCustomWidth > 0) ? S(_config.BarCustomWidth) : 0;

                int chosenTier;
                int flexGaugeW = 0;
                int flexTitleW = 0;
                int perSepBonusPx = 0;

                if (_isResizing || customPx > 0)
                {
                    int reqW = _isResizing ? _resizeCurrentWidth : customPx;
                    if (!_isResizing && reqW > hostCapW) reqW = hostCapW;
                    computedW = Math.Max(tierWidths[0], reqW);

                    chosenTier = 0;
                    for (int t = MaxTier; t >= 0; t--)
                    {
                        if (tierWidths[t] <= computedW)
                        {
                            chosenTier = t;
                            break;
                        }
                    }

                    int remPx = Math.Max(0, computedW - tierWidths[chosenTier]);
                    int inlineGap = Hs(8f, hScale);
                    int minTitleW = Hs(72f, hScale);
                    int maxTitleW = Math.Max(minTitleW, Math.Min(Hs(380f, hScale), naturalTitleW));

                    // 1) Auto-complete conversation title cleanly (up to its actual text width, never empty black space!)
                    if (chosenTier >= 6 && remPx >= minTitleW + inlineGap + Hs(60f, hScale))
                    {
                        flexTitleW = Math.Min(maxTitleW, remPx - inlineGap - Hs(60f, hScale));
                        remPx = Math.Max(0, remPx - (flexTitleW + inlineGap));
                    }

                    // 2) Cap divider breathing bonus strictly to <= 5px so text NEVER scatters with ugly black chasms!
                    int sepCount = tierSeps[chosenTier];
                    if (sepCount > 0 && remPx > 0)
                    {
                        int maxComfortableBonus = Hs(5f, hScale);
                        if (remPx <= sepCount * maxComfortableBonus || chosenTier == 0)
                        {
                            perSepBonusPx = remPx / sepCount;
                            remPx -= perSepBonusPx * sepCount;
                        }
                        else
                        {
                            perSepBonusPx = Hs(3f, hScale);
                            remPx -= perSepBonusPx * sepCount;
                        }
                    }

                    // 3) Auto-complete remaining width into the 4-color Liquid Gauge ONLY once core numeric readouts (Tier >= 4) fit!
                    if (chosenTier >= 4 && remPx >= inlineGap + Hs(18f, hScale))
                    {
                        flexGaugeW = remPx - inlineGap;
                    }
                    else if (sepCount > 0 && remPx > 0)
                    {
                        perSepBonusPx += remPx / sepCount;
                    }
                }
                else
                {
                    if (string.Equals(style, "short", StringComparison.OrdinalIgnoreCase)) chosenTier = 1;
                    else if (string.Equals(style, "minimal", StringComparison.OrdinalIgnoreCase)) chosenTier = 3;
                    else if (string.Equals(style, "labeled", StringComparison.OrdinalIgnoreCase)) chosenTier = 5;
                    else if (string.Equals(style, "full", StringComparison.OrdinalIgnoreCase)) chosenTier = 6;
                    else chosenTier = 4; // "compact" default

                    computedW = tierWidths[chosenTier];
                    if (computedW > hostCapW)
                    {
                        computedW = Math.Max(tierWidths[0], hostCapW);
                        for (int t = chosenTier; t >= 0; t--)
                        {
                            if (tierWidths[t] <= computedW) { chosenTier = t; break; }
                        }
                        int remHost = Math.Max(0, computedW - tierWidths[chosenTier]);
                        int gapInline = Hs(8f, hScale);
                        if (chosenTier >= 4 && remHost >= gapInline + Hs(24f, hScale)) flexGaugeW = remHost - gapInline;
                        else if (tierSeps[chosenTier] > 0) perSepBonusPx = remHost / tierSeps[chosenTier];
                    }
                }

                var bmp = new Bitmap(computedW, _barHeight, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);

                    var rcPill = new Rectangle(1, 1, computedW - 2, _barHeight - 2);
                    ThemePalette pal = ThemeManager.ForBar();
                    bool useLiquid = _config == null || _config.LiquidGlass;
                    int activeGripSide = _isResizing ? _resizeSide : _hoverGripSide;

                    if (useLiquid)
                    {
                        LiquidGlassRenderer.DrawCapsuleLiquidGlass(
                            g, rcPill, pal, _isDragging, _isResizing, activeGripSide,
                            _popupOpen, _hovered, running, _hoverLocalX);
                    }
                    else
                    {
                        Color bgCol;
                        Color bdCol;
                        float bdWidth;

                        if (_isDragging || _isResizing)
                        {
                            bgCol = pal.PillBgDrag;
                            bdCol = pal.PillBorderDrag;
                            bdWidth = 1.8f;
                        }
                        else if (_popupOpen)
                        {
                            bgCol = pal.PillBgOpen;
                            bdCol = pal.PillBorderActive;
                            bdWidth = 1.45f;
                        }
                        else if (_hovered)
                        {
                            bgCol = pal.PillBgHover;
                            bdCol = pal.PillBorderActive;
                            bdWidth = 1.45f;
                        }
                        else
                        {
                            bgCol = pal.PillBg;
                            bdCol = running ? pal.PillBorderRun : pal.PillBorderIdle;
                            bdWidth = 1.1f;
                        }

                        using (GraphicsPath gp = MakeRoundRect(rcPill, (_barHeight - 2) / 2))
                        {
                            using (var brBg = new SolidBrush(bgCol))
                            {
                                g.FillPath(brBg, gp);
                            }
                            using (var penBd = new Pen(bdCol, bdWidth))
                            {
                                g.DrawPath(penBd, gp);
                            }
                        }
                    }

                    g.PixelOffsetMode = PixelOffsetMode.Default;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                    string finalTps = chosenTier >= 5 ? sTpsSpaced : sTpsCompact;
                    int dummySeps;
                    DrawCapsuleContents(
                        g, computedW, _barHeight, hScale, true, chosenTier,
                        perSepBonusPx, flexGaugeW, flexTitleW, out dummySeps,
                        hud, budget, rawPct, sPct, sUsed, sBudgetPair, sBudgetFull, sLastIo, sWeights,
                        sModel, sConvTitle, sSteps7d, s30dMem, sToday,
                        cPct, totalTurns, sCache,
                        finalTps, iqLbl, iqPill, iqLv, running, _isDragging,
                        fBold, fReg, fMono);
                }
                return bmp;
            }
        }

        private int Hs(float baseLogicalPx, float hScale)
        {
            return Math.Max(1, (int)Math.Round(S(baseLogicalPx) * hScale));
        }

        private int DrawCapsuleContents(
            Graphics g, int totalW, int totalH, float hScale, bool draw, int tier,
            int perSepBonusPx, int flexGaugeW, int flexTitleW, out int sepCountOut,
            HudSnapshot hud, long budget, double rawPct, string sPct, string sUsed,
            string sBudgetPair, string sBudgetFull, string sLastIo, string sWeights,
            string sModel, string sConvTitle, string sSteps7d, string s30dMem, string sToday,
            double cPct, int totalTurns, string sCache,
            string sTps, string iqLbl, string iqPill, string iqLv, bool running, bool dragging,
            Font fBold, Font fReg, Font fMono)
        {
            sepCountOut = 0;
            ThemePalette pal = ThemeManager.ForBar();
            Color colMain = pal.TextMain;
            Color colSub = pal.TextSub;
            Color colDiv = pal.Divider;
            Color colOk = pal.Ok;
            Color colWarn = pal.Warn;
            Color colDanger = pal.Danger;

            bool isLabeled = tier >= 5;
            bool isFull = tier >= 6;
            int padEndPx = Hs(isLabeled ? 11f : 9.5f, hScale);
            int baseSepHalfPx = Hs(isLabeled ? 5.5f : 4.2f, hScale);
            int leftBonus = perSepBonusPx / 2;
            int rightBonus = perSepBonusPx - leftBonus;
            int sepH = Hs(12f, hScale);
            int chipPadPx = Hs(isLabeled ? 9f : 8f, hScale);
            int cy = totalH / 2;

            int x = padEndPx;
            if (draw && tier == 0 && flexGaugeW <= 0 && totalW > 0)
            {
                int dummy;
                int nat0 = DrawCapsuleContents(
                    g, 0, totalH, hScale, false, 0, 0, 0, 0, out dummy,
                    hud, budget, rawPct, sPct, sUsed, sBudgetPair, sBudgetFull, sLastIo, sWeights,
                    sModel, sConvTitle, sSteps7d, s30dMem, sToday,
                    cPct, totalTurns, sCache, sTps, iqLbl, iqPill, iqLv, running, dragging, fBold, fReg, fMono);
                x = Math.Max(padEndPx, (totalW - nat0) / 2 + padEndPx);
            }

            if (dragging)
            {
                if (draw)
                {
                    int dotSz = Math.Max(2, Hs(2.1f, hScale));
                    int gx = x;
                    int gy0 = cy - Hs(4.2f, hScale);
                    int stepG = Hs(3.5f, hScale);
                    using (var brGrip = new SolidBrush(pal.Accent))
                    {
                        for (int r = 0; r < 3; r++)
                            for (int c = 0; c < 2; c++)
                                g.FillEllipse(brGrip, gx + c * stepG, gy0 + r * stepG, dotSz, dotSz);
                    }
                }
                x += Hs(10f, hScale);
            }

            // 1. Progress Ring
            int ringD = Hs(14f, hScale);
            float ringStroke = Math.Max(1.6f, S(2.1f) * hScale);
            if (draw)
            {
                var rcRing = new Rectangle(x, cy - ringD / 2, ringD, ringD);
                using (var penTrack = new Pen(pal.TrackBg, ringStroke))
                {
                    g.DrawEllipse(penTrack, rcRing);
                }
                Color ringCol = rawPct >= 88 ? colDanger : (rawPct >= 72 ? colWarn : colOk);
                if (rawPct > 0.5)
                {
                    using (var penArc = new Pen(ringCol, ringStroke) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawArc(penArc, rcRing, -90f, (float)(360.0 * rawPct / 100.0));
                    }
                }
                if (running)
                {
                    using (var brCore = new SolidBrush(colOk))
                    {
                        int cd = Math.Max(3, Hs(4f, hScale));
                        g.FillEllipse(brCore, x + (ringD - cd) / 2f, cy - cd / 2f, cd, cd);
                    }
                }
            }
            x += ringD + Hs(4.5f, hScale);

            // In Tier >= 5: Model short tag (+ auto-completed conversation title up to its natural text width!)
            if (isFull)
            {
                x += MeasureOrDrawStr(g, sModel, fBold, pal.Accent, x, cy, draw);
                if (flexTitleW > 0)
                {
                    int titleGap = Hs(8f, hScale);
                    x += titleGap / 2;
                    if (draw)
                    {
                        DrawClippedStr(g, "· " + sConvTitle, fReg, colSub, new Rectangle(x, 0, flexTitleW, totalH));
                    }
                    x += flexTitleW + (titleGap - titleGap / 2);
                }
                sepCountOut++;
                x = DrawElasticSep(g, x, cy, sepH, colDiv, baseSepHalfPx + leftBonus, baseSepHalfPx + rightBonus, draw);
                x += MeasureOrDrawStr(g, I18n.T("上下文 ", "Ctx "), fReg, colSub, x, cy, draw);
            }

            // Context % (+ Used/Cap + Remaining in Tier >= 8 + continuous auto-expanding Liquid Progress Bar!)
            x += MeasureOrDrawStr(g, sPct, fBold, colMain, x, cy, draw);
            if (tier >= 8)
            {
                x += Hs(3f, hScale);
                x += MeasureOrDrawStr(g, "(" + sBudgetFull + ")", fReg, colSub, x, cy, draw);
            }
            else if (isFull)
            {
                x += Hs(3f, hScale);
                x += MeasureOrDrawStr(g, "(" + sBudgetPair + ")", fReg, colSub, x, cy, draw);
            }
            else if (tier >= 2)
            {
                x += Hs(2.5f, hScale);
                x += MeasureOrDrawStr(g, sUsed, fReg, colSub, x, cy, draw);
            }

            if (flexGaugeW > 0)
            {
                int gGap = Hs(8f, hScale);
                x += gGap;
                if (draw)
                {
                    long bTok = hud != null ? (hud.SysTokens + hud.ToolsTokens) : 0L;
                    long rpTok = hud != null ? hud.RespTokens : 0L;
                    long rsTok = hud != null ? hud.ResultsTokens : 0L;
                    long uTok = hud != null ? hud.UserTokens : 0L;
                    int gh = Math.Max(5, Hs(7f, hScale));
                    LiquidGlassRenderer.DrawContinuousLiquidGauge(
                        g, new Rectangle(x, cy - gh / 2, flexGaugeW, gh),
                        bTok, rpTok, rsTok, uTok, budget, pal, _dpi * hScale * 0.85f);
                }
                x += flexGaugeW;
            }

            // Tier >= 8: Auto-complete Context Composition Breakdown (Tools % · Replies %) right next to the gauge!
            if (tier >= 8)
            {
                x += Hs(6f, hScale);
                x += MeasureOrDrawStr(g, sWeights, fReg, colSub, x, cy, draw);
            }

            if (tier <= 0)
            {
                return x + padEndPx;
            }

            sepCountOut++;
            x = DrawElasticSep(g, x, cy, sepH, colDiv, baseSepHalfPx + leftBonus, baseSepHalfPx + rightBonus, draw);

            // 2. Speed t/s (Always visible from Tier >= 1; Tier 2 adds Used `k` right before the divider!)
            Color tpsCol = hudIsRunningColor(running, sTps) ? pal.OkText : colMain;
            if ((tier == 1 || tier == 2) && draw && totalW > 0)
            {
                int tpsW = MeasureOrDrawStr(g, sTps, fBold, tpsCol, 0, cy, false);
                x = Math.Max(x, totalW - padEndPx - tpsW);
            }
            x += MeasureOrDrawStr(g, sTps, fBold, tpsCol, x, cy, draw);

            if (tier <= 2)
            {
                return x + padEndPx;
            }

            sepCountOut++;
            x = DrawElasticSep(g, x, cy, sepH, colDiv, baseSepHalfPx + leftBonus, baseSepHalfPx + rightBonus, draw);

            // 3. Cache Hit % (Tier >= 3)
            int dotD = Math.Max(4, Hs(6f, hScale));
            int cacheTextW = MeasureOrDrawStr(g, sCache, fBold, colMain, 0, cy, false);
            int dotAdvance = dotD + Hs(isLabeled ? 4f : 3f, hScale);
            if (tier == 3 && draw && totalW > 0)
            {
                x = Math.Max(x, totalW - padEndPx - (dotAdvance + cacheTextW));
            }
            if (draw)
            {
                Color cDot = totalTurns <= 1 ? pal.TextMuted
                    : (cPct >= 75 ? colOk : (cPct >= 35 ? colWarn : colDanger));
                using (var br = new SolidBrush(cDot))
                {
                    g.FillEllipse(br, x, cy - dotD / 2f, dotD, dotD);
                }
            }
            x += dotAdvance;
            if (isLabeled)
            {
                x += MeasureOrDrawStr(g, I18n.T("缓存 ", "Cache "), fReg, colSub, x, cy, draw);
            }
            x += MeasureOrDrawStr(g, sCache, fBold, colMain, x, cy, draw);
            if (tier >= 8)
            {
                x += Hs(4f, hScale);
                x += MeasureOrDrawStr(g, "(" + sLastIo + ")", fReg, colSub, x, cy, draw);
            }

            if (tier <= 3)
            {
                return x + padEndPx;
            }

            sepCountOut++;
            x = DrawElasticSep(g, x, cy, sepH, colDiv, baseSepHalfPx + leftBonus, baseSepHalfPx + rightBonus, draw);

            // 4. Thinking IQ Chip (Tier >= 3)
            if (isLabeled)
            {
                x += MeasureOrDrawStr(g, iqLbl + " ", fReg, colSub, x, cy, draw);
            }
            Color iqBg = pal.IqIdleBg;
            Color iqFg = pal.IqIdleFg;
            if (iqLv == "ok") { iqBg = pal.IqOkBg; iqFg = pal.IqOkFg; }
            else if (iqLv == "warn") { iqBg = pal.WarnSoft; iqFg = pal.WarnText; }
            else if (iqLv == "danger") { iqBg = pal.DangerSoft; iqFg = pal.DangerText; }

            int chipH = Math.Max(13, Hs(17.5f, hScale));
            if (!isFull && draw && totalW > 0)
            {
                int chipW = MeasureScaledChipW(g, iqPill, fMono, chipPadPx);
                x = Math.Max(x, totalW - padEndPx - chipW);
            }
            x += MeasureOrDrawScaledChip(g, iqPill, fMono, iqBg, iqFg, x, cy, chipH, chipH / 2, chipPadPx, draw);

            // 5. Extended Global Ledger & System Memory Telemetry (Tier 6..9)
            if (isFull)
            {
                if (tier >= 7)
                {
                    sepCountOut++;
                    x = DrawElasticSep(g, x, cy, sepH, colDiv, baseSepHalfPx + leftBonus, baseSepHalfPx + rightBonus, draw);
                    x += MeasureOrDrawStr(g, sSteps7d, fReg, colSub, x, cy, draw);
                }

                if (tier >= 9)
                {
                    sepCountOut++;
                    x = DrawElasticSep(g, x, cy, sepH, colDiv, baseSepHalfPx + leftBonus, baseSepHalfPx + rightBonus, draw);
                    x += MeasureOrDrawStr(g, s30dMem, fReg, colSub, x, cy, draw);
                }

                sepCountOut++;
                x = DrawElasticSep(g, x, cy, sepH, colDiv, baseSepHalfPx + leftBonus, baseSepHalfPx + rightBonus, draw);
                if (draw && totalW > 0)
                {
                    int todayW = MeasureOrDrawStr(g, sToday, fBold, colMain, 0, cy, false);
                    x = Math.Max(x, totalW - padEndPx - todayW);
                }
                x += MeasureOrDrawStr(g, sToday, fBold, colMain, x, cy, draw);
            }

            x += padEndPx;
            return x;
        }

        private static bool hudIsRunningColor(bool running, string sTps)
        {
            return running && !string.IsNullOrEmpty(sTps) && sTps.IndexOf("t/s", StringComparison.Ordinal) < 0;
        }

        private int MeasureOrDrawStr(Graphics g, string txt, Font font, Color col, int x, int cy, bool draw)
        {
            SizeF sz = g.MeasureString(txt, font, 1000, StringFormat.GenericTypographic);
            int w = (int)Math.Ceiling(sz.Width) + S(1.5f);
            if (draw)
            {
                using (var br = new SolidBrush(col))
                using (var sf = new StringFormat(StringFormat.GenericTypographic)
                {
                    Alignment = StringAlignment.Near,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap
                })
                {
                    g.DrawString(txt, font, br, new PointF(x, cy), sf);
                }
            }
            return w;
        }

        private int MeasureOrDrawChip(Graphics g, string txt, Font font, Color bg, Color fg, int x, int cy, int radius, int padX, bool draw)
        {
            SizeF sz = g.MeasureString(txt, font, 1000, StringFormat.GenericTypographic);
            int w = (int)Math.Ceiling(sz.Width) + S(padX);
            int h = S(17);
            if (draw)
            {
                var rc = new Rectangle(x, cy - h / 2, w, h);
                using (GraphicsPath gp = MakeRoundRect(rc, radius))
                using (var brBg = new SolidBrush(bg))
                {
                    g.FillPath(brBg, gp);
                }
                using (var brFg = new SolidBrush(fg))
                using (var sf = new StringFormat(StringFormat.GenericTypographic)
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap
                })
                {
                    g.DrawString(txt, font, brFg, new PointF(rc.Left + rc.Width / 2f, cy), sf);
                }
            }
            return w;
        }

        private static void DrawClippedStr(Graphics g, string txt, Font font, Color col, Rectangle rc)
        {
            if (string.IsNullOrEmpty(txt) || rc.Width <= 4) return;
            using (var br = new SolidBrush(col))
            using (var sf = new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                g.DrawString(txt, font, br, new RectangleF(rc.X, rc.Y, rc.Width, rc.Height), sf);
            }
        }

        private static int MeasureScaledChipW(Graphics g, string txt, Font font, int padPx)
        {
            SizeF sz = g.MeasureString(txt, font, 1000, StringFormat.GenericTypographic);
            return (int)Math.Ceiling(sz.Width) + padPx;
        }

        private static int MeasureOrDrawScaledChip(Graphics g, string txt, Font font, Color bg, Color fg, int x, int cy, int chipH, int radius, int padPx, bool draw)
        {
            int w = MeasureScaledChipW(g, txt, font, padPx);
            if (draw)
            {
                var rc = new Rectangle(x, cy - chipH / 2, w, chipH);
                using (GraphicsPath gp = MakeRoundRect(rc, radius))
                using (var brBg = new SolidBrush(bg))
                {
                    g.FillPath(brBg, gp);
                }
                using (var brFg = new SolidBrush(fg))
                using (var sf = new StringFormat(StringFormat.GenericTypographic)
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap
                })
                {
                    g.DrawString(txt, font, brFg, new PointF(rc.Left + rc.Width / 2f, cy), sf);
                }
            }
            return w;
        }

        private static int DrawElasticSep(Graphics g, int x, int cy, int h, Color col, int padLeftPx, int padRightPx, bool draw)
        {
            int sepX = x + padLeftPx;
            if (draw)
            {
                using (var pen = new Pen(col, 1f))
                {
                    g.DrawLine(pen, sepX, cy - h / 2, sepX, cy + h / 2);
                }
            }
            return sepX + padRightPx;
        }

        private int StepSep(Graphics g, int x, int cy, int h, Color col, int padRight, bool draw)
        {
            if (draw)
            {
                using (var pen = new Pen(col, 1f))
                {
                    g.DrawLine(pen, x, cy - h / 2, x, cy + h / 2);
                }
            }
            return x + S(padRight);
        }

        private static GraphicsPath MakeRoundRect(Rectangle rc, int radius)
        {
            int d = Math.Min(Math.Max(2, radius * 2), Math.Min(rc.Width, rc.Height));
            var gp = new GraphicsPath();
            gp.AddArc(rc.X, rc.Y, d, d, 180, 90);
            gp.AddArc(rc.Right - d, rc.Y, d, d, 270, 90);
            gp.AddArc(rc.Right - d, rc.Bottom - d, d, d, 0, 90);
            gp.AddArc(rc.X, rc.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        public void RenderLayered(bool force)
        {
            if (!IsHandleCreated || IsDisposed) return;

            HudSnapshot h = _data != null ? _data.ActiveHud : null;
            TurnItem l = h != null ? h.Latest : null;
            int curHostMaxW = ResolveHostWindowMaxWidth();
            string sig = string.Format("{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}|{10}|{11}|{12}|{13}",
                l != null ? l.TotalUsed : 0,
                l != null ? l.CacheHitPct : 0,
                l != null && l.Tps.HasValue ? l.Tps.Value : -1,
                h != null ? h.TotalTurns : 0,
                h != null ? h.IqPill : "",
                (h != null && h.IsRunning) || (_data != null && _data.ActiveWorkingCount > 0),
                h != null && h.IsRunning ? h.ActiveElapsedSec : 0,
                _scaleMode,
                (_config != null ? _config.BarStyle : "compact") + ":" + (_config != null ? _config.BarCustomWidth : 0) + "x" + (_config != null ? _config.BarCustomHeight : 0) + ":" + curHostMaxW,
                ThemeManager.IsBarDark ? "D" : "L",
                I18n.IsZh ? "ZH" : "EN",
                (_hovered ? "H" : "") + (_popupOpen ? "P" : "") + (_isDragging ? "D" : "") + (_isResizing ? ("R" + _resizeCurrentWidth + "x" + _resizeCurrentHeight) : "") + ("g" + _hoverGripSide + "_" + _hoverGripV),
                (_config == null || _config.LiquidGlass) ? "G1" : "G0",
                _data != null && _data.Today != null ? _data.Today.TotalTokens : 0);

            if (!force && sig == _lastRenderSig) return;
            _lastRenderSig = sig;

            int newW;
            using (Bitmap bmp = BuildBarBitmap(out newW))
            {
                _barWidth = newW;
                Point targetPt;
                if (_isResizing)
                {
                    int rx = _resizeSide > 0
                        ? _resizeStartRect.Left
                        : (_resizeSide < 0 ? (_resizeStartRect.Right - newW) : _resizeStartRect.Left);
                    int ry = _resizeSideV > 0
                        ? _resizeStartRect.Top
                        : (_resizeSideV < 0 ? (_resizeStartRect.Bottom - _barHeight) : _resizeStartRect.Top);
                    Screen rScr = Screen.FromRectangle(_resizeStartRect);
                    rx = Math.Max(rScr.Bounds.Left + S(2), Math.Min(rx, rScr.Bounds.Right - newW - S(2)));
                    ry = Math.Max(rScr.Bounds.Top + S(2), Math.Min(ry, rScr.Bounds.Bottom - _barHeight - S(2)));
                    targetPt = new Point(rx, ry);
                }
                else if (_isDragging)
                {
                    targetPt = _dragCurrentTopLeft;
                }
                else
                {
                    targetPt = ComputeAnchorPoint(newW, _barHeight);
                }

                IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
                IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
                IntPtr hBmp = IntPtr.Zero;
                IntPtr oldBmp = IntPtr.Zero;
                try
                {
                    hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                    oldBmp = NativeMethods.SelectObject(memDc, hBmp);

                    var dstPt = new NativeMethods.POINT { X = targetPt.X, Y = targetPt.Y };
                    var sz = new NativeMethods.SIZE { Width = newW, Height = _barHeight };
                    var srcPt = new NativeMethods.POINT { X = 0, Y = 0 };
                    var blend = new NativeMethods.BLENDFUNCTION
                    {
                        BlendOp = NativeMethods.AC_SRC_OVER,
                        BlendFlags = 0,
                        SourceConstantAlpha = 255,
                        AlphaFormat = NativeMethods.AC_SRC_ALPHA
                    };

                    NativeMethods.UpdateLayeredWindow(
                        Handle, screenDc, ref dstPt, ref sz,
                        memDc, ref srcPt, 0, ref blend, NativeMethods.ULW_ALPHA);
                }
                finally
                {
                    if (oldBmp != IntPtr.Zero) NativeMethods.SelectObject(memDc, oldBmp);
                    if (hBmp != IntPtr.Zero) NativeMethods.DeleteObject(hBmp);
                    if (memDc != IntPtr.Zero) NativeMethods.DeleteDC(memDc);
                    if (screenDc != IntPtr.Zero) NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }

        public Point ComputeAnchorPoint(int barW, int barH)
        {
            if (_config.IsWindowFollow)
            {
                Point followPt;
                IntPtr followHwnd;
                if (TryResolveWindowFollowPoint(barW, barH, out followPt, out followHwnd))
                {
                    return followPt;
                }
                Point fallbackCustom;
                if (TryResolveCustomAnchorPoint(barW, barH, out fallbackCustom))
                {
                    return fallbackCustom;
                }
            }
            if (string.Equals(_config.AnchorMode, "custom", StringComparison.OrdinalIgnoreCase))
            {
                Point customPt;
                if (TryResolveCustomAnchorPoint(barW, barH, out customPt))
                {
                    return customPt;
                }
            }
            return ComputeTaskbarAnchorPoint(barW, barH);
        }

        private bool TryResolveWindowFollowPoint(int barW, int barH, out Point resolved, out IntPtr targetHwnd)
        {
            resolved = Point.Empty;
            targetHwnd = _getTrackedAgWindow != null ? _getTrackedAgWindow() : IntPtr.Zero;
            if (targetHwnd == IntPtr.Zero || !NativeMethods.IsWindow(targetHwnd) ||
                !NativeMethods.IsWindowVisible(targetHwnd) || NativeMethods.IsIconic(targetHwnd))
            {
                return false;
            }

            NativeMethods.RECT winRc;
            if (!NativeMethods.TryGetVisibleWindowRect(targetHwnd, out winRc))
            {
                return false;
            }

            int x = string.Equals(_config.HorizontalAlign, "left", StringComparison.OrdinalIgnoreCase)
                ? (winRc.Left + _config.WinOffsetX)
                : (winRc.Right - _config.WinOffsetX - barW);
            int y = string.Equals(_config.VerticalAlign, "top", StringComparison.OrdinalIgnoreCase)
                ? (winRc.Top + _config.WinOffsetY)
                : (winRc.Bottom - _config.WinOffsetY - barH);

            int pad = S(4);
            int minX = winRc.Left + pad;
            int maxX = Math.Max(minX, winRc.Right - barW - pad);
            int minY = winRc.Top + pad;
            int maxY = Math.Max(minY, winRc.Bottom - barH - pad);

            resolved = new Point(
                Math.Max(minX, Math.Min(x, maxX)),
                Math.Max(minY, Math.Min(y, maxY)));
            return true;
        }

        public void FollowWindowImmediate()
        {
            if (!IsHandleCreated || IsDisposed || _isDragging || _isResizing || !_config.IsWindowFollow) return;

            // Dynamically rescale width on the fly if the Antigravity host window was narrowed or widened!
            RenderLayered(false);

            Point target;
            IntPtr targetHwnd;
            if (!TryResolveWindowFollowPoint(_barWidth, _barHeight, out target, out targetHwnd))
            {
                if (Visible) Hide();
                return;
            }

            if (!Visible)
            {
                Show();
                RenderLayered(true);
            }

            Rectangle cur = GetActualScreenBounds();
            int dx = target.X - cur.X;
            int dy = target.Y - cur.Y;
            if (dx == 0 && dy == 0) return;

            bool keepTopMost = _isAgForegroundOrOwned == null || _isAgForegroundOrOwned();
            if (keepTopMost)
            {
                NativeMethods.SetWindowPos(
                    Handle, NativeMethods.HWND_TOPMOST,
                    target.X, target.Y, _barWidth, _barHeight,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                _wasTopMostApplied = true;
            }
            else
            {
                NativeMethods.SetWindowPos(
                    Handle, IntPtr.Zero,
                    target.X, target.Y, _barWidth, _barHeight,
                    NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            }

            if (_onWindowFollowDelta != null)
            {
                _onWindowFollowDelta(dx, dy);
            }
        }

        private bool TryResolveCustomAnchorPoint(int barW, int barH, out Point resolved)
        {
            resolved = Point.Empty;
            int x = string.Equals(_config.HorizontalAlign, "left", StringComparison.OrdinalIgnoreCase)
                ? _config.CustomX
                : (_config.CustomX - barW);
            int y = _config.CustomY;

            // Locate matching monitor if still connected, otherwise check if point falls on any active monitor
            Screen targetScr = null;
            if (!string.IsNullOrEmpty(_config.MonitorDeviceName))
            {
                foreach (Screen s in Screen.AllScreens)
                {
                    if (string.Equals(s.DeviceName, _config.MonitorDeviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        targetScr = s;
                        break;
                    }
                }
            }

            if (targetScr == null)
            {
                var probeRect = new Rectangle(x, y, Math.Max(40, barW), Math.Max(20, barH));
                foreach (Screen s in Screen.AllScreens)
                {
                    if (s.Bounds.IntersectsWith(probeRect))
                    {
                        targetScr = s;
                        break;
                    }
                }
            }

            if (targetScr == null)
            {
                return false;
            }

            Rectangle sb = targetScr.Bounds;
            int minX = sb.Left + S(2);
            int maxX = Math.Max(minX, sb.Right - barW - S(2));
            int minY = sb.Top + S(2);
            int maxY = Math.Max(minY, sb.Bottom - barH - S(2));

            resolved = new Point(
                Math.Max(minX, Math.Min(x, maxX)),
                Math.Max(minY, Math.Min(y, maxY)));
            return true;
        }

        // Cached taskbar layout preferences (refreshed every 15s, zero overhead)
        private DateTime _lastTaskbarPrefUtc = DateTime.MinValue;
        private bool _cachedIsWin11;
        private bool _cachedIsCenteredTaskbar;
        private bool _cachedWidgetsVisible;

        private void RefreshTaskbarPrefsIfNeeded()
        {
            DateTime nowUtc = DateTime.UtcNow;
            if (_lastTaskbarPrefUtc != DateTime.MinValue && (nowUtc - _lastTaskbarPrefUtc).TotalSeconds < 15.0)
                return;
            _lastTaskbarPrefUtc = nowUtc;

            int build = 0;
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false))
                {
                    object bv = k != null ? k.GetValue("CurrentBuildNumber") : null;
                    if (bv != null) int.TryParse(bv.ToString(), out build);
                }
            }
            catch { }

            _cachedIsWin11 = build >= 22000;
            bool centered = _cachedIsWin11;
            bool widgetsOn = false;

            try
            {
                using (RegistryKey adv = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", false))
                {
                    if (adv != null)
                    {
                        object al = adv.GetValue("TaskbarAl");
                        if (al != null) centered = Convert.ToInt32(al) != 0;

                        object da = adv.GetValue("TaskbarDa");
                        if (da != null) widgetsOn = Convert.ToInt32(da) != 0;
                    }
                }
            }
            catch { }

            if (widgetsOn)
            {
                try
                {
                    using (RegistryKey pol = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Dsh", false))
                    {
                        object allow = pol != null ? pol.GetValue("AllowNewsAndInterests") : null;
                        if (allow != null && Convert.ToInt32(allow) == 0) widgetsOn = false;
                    }
                }
                catch { }
            }

            _cachedIsCenteredTaskbar = _cachedIsWin11 && centered;
            _cachedWidgetsVisible = _cachedIsWin11 && widgetsOn;
        }

        public Point ComputeTaskbarAnchorPoint(int barW, int barH)
        {
            RefreshTaskbarPrefsIfNeeded();

            Rectangle scr = Screen.PrimaryScreen.Bounds;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int margin = S(10);

            IntPtr hTray = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (hTray != IntPtr.Zero)
            {
                NativeMethods.RECT rcTray;
                if (NativeMethods.GetWindowRect(hTray, out rcTray))
                {
                    int trayW = rcTray.Right - rcTray.Left;
                    int trayH = rcTray.Bottom - rcTray.Top;
                    bool isBottomHorizontal = trayW > trayH && trayH >= 24 && rcTray.Top >= scr.Top + scr.Height / 2;

                    if (isBottomHorizontal)
                    {
                        int yOnTray = rcTray.Top + (trayH - barH) / 2;

                        int notifyLeft = rcTray.Right - S(160);
                        IntPtr hNotify = NativeMethods.FindWindowEx(hTray, IntPtr.Zero, "TrayNotifyWnd", null);
                        NativeMethods.RECT rcNotify;
                        if (hNotify != IntPtr.Zero && NativeMethods.GetWindowRect(hNotify, out rcNotify) && rcNotify.Left > rcTray.Left)
                        {
                            notifyLeft = rcNotify.Left;
                        }

                        if (_cachedIsCenteredTaskbar)
                        {
                            // Windows 11 centered taskbar: estimate centered icon cluster span
                            int centerEstW = Math.Min((int)Math.Round(trayW * 0.44), S(540));
                            int trayMid = rcTray.Left + trayW / 2;
                            int centerLeft = trayMid - centerEstW / 2;
                            int centerRight = trayMid + centerEstW / 2;

                            int leftStart = rcTray.Left + (_cachedWidgetsVisible ? S(162) : margin);
                            int leftEnd = centerLeft - S(10);
                            int leftGap = leftEnd - leftStart;

                            int rightStart = centerRight + S(10);
                            int rightEnd = notifyLeft - S(8);
                            int rightGap = rightEnd - rightStart;

                            // Prefer left free slot first (avoids crowded tray notifications); fall back to right if wider
                            if (leftGap >= barW)
                            {
                                return new Point(leftStart, yOnTray);
                            }
                            if (rightGap >= barW)
                            {
                                return new Point(rightEnd - barW, yOnTray);
                            }

                            // Compact/small screen protection: neither taskbar side fits cleanly without covering icons,
                            // so float neatly just above the bottom-left edge of the taskbar.
                            return new Point(wa.Left + margin, Math.Max(wa.Top + S(6), wa.Bottom - barH - S(8)));
                        }
                        else
                        {
                            // Windows 10 or Win11 left-aligned taskbar: left side holds Start + pinned/running icons,
                            // so check free space between ReBarWindow32 and TrayNotifyWnd on the right.
                            int minLeft = rcTray.Left + S(12);
                            IntPtr hRebar = NativeMethods.FindWindowEx(hTray, IntPtr.Zero, "ReBarWindow32", null);
                            NativeMethods.RECT rcRebar;
                            if (hRebar != IntPtr.Zero && NativeMethods.GetWindowRect(hRebar, out rcRebar) && rcRebar.Right > minLeft)
                            {
                                minLeft = rcRebar.Right + S(10);
                            }

                            int rightEnd = notifyLeft - S(8);
                            int rightGap = rightEnd - minLeft;
                            if (rightGap >= barW)
                            {
                                return new Point(rightEnd - barW, yOnTray);
                            }

                            // Compact/small screen protection: float neatly above bottom-right edge without overlapping icons
                            return new Point(Math.Max(wa.Left + margin, wa.Right - barW - margin), Math.Max(wa.Top + S(6), wa.Bottom - barH - S(8)));
                        }
                    }
                }
            }

            // Fallback when taskbar is auto-hidden or docked vertically/top: safe bottom-left above working area
            return new Point(wa.Left + margin, Math.Max(wa.Top + S(6), wa.Bottom - barH - S(8)));
        }

        public Rectangle GetActualScreenBounds()
        {
            if (IsHandleCreated && !IsDisposed)
            {
                NativeMethods.RECT rc;
                if (NativeMethods.GetWindowRect(Handle, out rc))
                {
                    return new Rectangle(rc.Left, rc.Top, rc.Right - rc.Left, rc.Bottom - rc.Top);
                }
            }
            return Bounds;
        }

        public void EnsureDockedAndZOrder()
        {
            if (!IsHandleCreated || IsDisposed || _isDragging || _isResizing) return;

            if (_config.IsWindowFollow)
            {
                Point followTarget;
                IntPtr followHwnd;
                if (!TryResolveWindowFollowPoint(_barWidth, _barHeight, out followTarget, out followHwnd))
                {
                    if (Visible) Hide();
                    return;
                }

                if (IsExclusiveFullscreenActive(followHwnd))
                {
                    if (Visible) Hide();
                    return;
                }

                bool newlyShown = false;
                if (!Visible)
                {
                    Show();
                    RenderLayered(true);
                    newlyShown = true;
                }

                Rectangle curRc = GetActualScreenBounds();
                int dx = followTarget.X - curRc.X;
                int dy = followTarget.Y - curRc.Y;
                bool moved = (dx != 0 || dy != 0 || curRc.Width != _barWidth);

                bool wantTopMost = _isAgForegroundOrOwned == null || _isAgForegroundOrOwned();
                if (wantTopMost)
                {
                    if (moved || !_wasTopMostApplied || newlyShown)
                    {
                        NativeMethods.SetWindowPos(
                            Handle, NativeMethods.HWND_TOPMOST,
                            followTarget.X, followTarget.Y, _barWidth, _barHeight,
                            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                        _wasTopMostApplied = true;
                    }
                }
                else
                {
                    // Place directly above the tracked Antigravity window in non-topmost Z-order so foreground apps (e.g. Chrome) cover us naturally
                    IntPtr aboveAg = NativeMethods.GetWindow(followHwnd, NativeMethods.GW_HWNDPREV);
                    bool alreadySynced = !_wasTopMostApplied && aboveAg == Handle;
                    if (moved || !alreadySynced || newlyShown)
                    {
                        if (_wasTopMostApplied)
                        {
                            NativeMethods.SetWindowPos(
                                Handle, NativeMethods.HWND_NOTOPMOST,
                                followTarget.X, followTarget.Y, _barWidth, _barHeight,
                                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                            _wasTopMostApplied = false;
                            aboveAg = NativeMethods.GetWindow(followHwnd, NativeMethods.GW_HWNDPREV);
                        }

                        while (aboveAg != IntPtr.Zero && aboveAg == Handle)
                        {
                            aboveAg = NativeMethods.GetWindow(aboveAg, NativeMethods.GW_HWNDPREV);
                        }

                        if (aboveAg != IntPtr.Zero)
                        {
                            NativeMethods.SetWindowPos(
                                Handle, aboveAg,
                                followTarget.X, followTarget.Y, _barWidth, _barHeight,
                                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                        }
                        else if (moved)
                        {
                            NativeMethods.SetWindowPos(
                                Handle, IntPtr.Zero,
                                followTarget.X, followTarget.Y, _barWidth, _barHeight,
                                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                        }
                    }
                }

                if ((dx != 0 || dy != 0) && _onWindowFollowDelta != null)
                {
                    _onWindowFollowDelta(dx, dy);
                }
                return;
            }

            if (IsExclusiveFullscreenActive(IntPtr.Zero))
            {
                if (Visible) Hide();
                return;
            }

            if (!Visible)
            {
                Show();
                RenderLayered(true);
            }

            Point target = ComputeAnchorPoint(_barWidth, _barHeight);
            Rectangle cur = GetActualScreenBounds();
            bool posChanged = (cur.X != target.X || cur.Y != target.Y || cur.Width != _barWidth);

            // Check if Shell_TrayWnd jumped ahead of us in Z-order
            bool trayAboveUs = false;
            IntPtr hTray = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (hTray != IntPtr.Zero)
            {
                IntPtr prev = NativeMethods.GetWindow(Handle, NativeMethods.GW_HWNDPREV);
                int guard = 0;
                while (prev != IntPtr.Zero && guard++ < 24)
                {
                    if (prev == hTray) { trayAboveUs = true; break; }
                    prev = NativeMethods.GetWindow(prev, NativeMethods.GW_HWNDPREV);
                }
            }

            if (posChanged || trayAboveUs || !_wasTopMostApplied)
            {
                NativeMethods.SetWindowPos(
                    Handle, NativeMethods.HWND_TOPMOST,
                    target.X, target.Y, _barWidth, _barHeight,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                _wasTopMostApplied = true;
            }
        }

        private bool IsExclusiveFullscreenActive(IntPtr allowHwnd)
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle || (allowHwnd != IntPtr.Zero && fg == allowHwnd)) return false;

            var sb = new StringBuilder(128);
            NativeMethods.GetClassName(fg, sb, sb.Capacity);
            string cls = sb.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd")
                return false;

            NativeMethods.RECT rc;
            if (!NativeMethods.GetWindowRect(fg, out rc)) return false;

            // Check only the monitor currently hosting this capsule
            Rectangle barRc = GetActualScreenBounds();
            Rectangle scr = Screen.FromRectangle(barRc.Width > 0 ? barRc : Screen.PrimaryScreen.Bounds).Bounds;
            return rc.Left <= scr.Left && rc.Top <= scr.Top &&
                   rc.Right >= scr.Right && rc.Bottom >= scr.Bottom;
        }
    }
}
