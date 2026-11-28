using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace AntigravityHud
{
    /// <summary>
    /// Lightweight, zero-focus-steal Hover Peek overview card.
    /// Pops up gently when hovering over the capsule bar to show an instant miniature summary,
    /// while clicking the capsule opens the full 3-tab DashboardPopupForm.
    /// </summary>
    internal sealed class HoverPeekForm : Form
    {
        private readonly float _dpi;
        private readonly Func<UserConfig> _getConfig;

        private DashboardData _data = new DashboardData();
        private ScaleMode _scaleMode = ScaleMode.Auto;
        private bool _dwmRoundedApplied;
        private Bitmap _rawSharpBackdrop;
        private Bitmap _glassBackdropBmp;
        private bool _glassBackdropDark;
        private string _previewHostScene = "white-host";

        private bool IsLiquidGlass
        {
            get
            {
                UserConfig c = _getConfig != null ? _getConfig() : null;
                return c == null || c.LiquidGlass;
            }
        }

        public HoverPeekForm(float dpiScale, Func<UserConfig> getConfig)
        {
            _dpi = dpiScale;
            _getConfig = getConfig;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = ThemeManager.ForApp().WinBg;

            Width = S(320);
            Height = S(146);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT (click-through, zero focus steal)
                cp.ExStyle |= 0x00000080 | 0x00000008 | 0x08000000 | 0x00000020;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyWindowCorners();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_rawSharpBackdrop != null) { _rawSharpBackdrop.Dispose(); _rawSharpBackdrop = null; }
                if (_glassBackdropBmp != null) { _glassBackdropBmp.Dispose(); _glassBackdropBmp = null; }
            }
            base.Dispose(disposing);
        }

        private int S(float logicalPx)
        {
            return (int)Math.Round(logicalPx * _dpi);
        }

        public void RefreshThemeChrome()
        {
            ThemePalette pal = ThemeManager.ForApp();
            BackColor = pal.WinBg;
            if (IsLiquidGlass && _rawSharpBackdrop != null && (_glassBackdropBmp == null || _glassBackdropDark != pal.IsDark))
            {
                RebuildGlassBackdrop();
            }
            if (IsHandleCreated)
            {
                ApplyWindowCorners();
            }
            if (Visible) Invalidate();
        }

        private void ApplyWindowCorners()
        {
            ThemePalette pal = ThemeManager.ForApp();
            try
            {
                ThemeManager.ApplyDwmTheme(Handle, pal.IsDark);
                int cornerPref = 2; // DWMWCP_ROUND
                int hr = NativeMethods.DwmSetWindowAttribute(Handle, 33, ref cornerPref, sizeof(int));
                if (hr == 0)
                {
                    _dwmRoundedApplied = true;
                    Region = null;
                    Color bd = IsLiquidGlass
                        ? (pal.IsDark ? Color.FromArgb(76, 82, 96) : Color.FromArgb(196, 206, 222))
                        : pal.WinBorder;
                    int borderColorRef = (bd.B << 16) | (bd.G << 8) | bd.R;
                    NativeMethods.DwmSetWindowAttribute(Handle, 34, ref borderColorRef, sizeof(int));
                    return;
                }
            }
            catch { }

            _dwmRoundedApplied = false;
            IntPtr hrgn = NativeMethods.CreateRoundRectRgn(0, 0, Width + 1, Height + 1, S(20), S(20));
            if (hrgn != IntPtr.Zero)
            {
                Region = Region.FromHrgn(hrgn);
                NativeMethods.DeleteObject(hrgn);
            }
        }

        private void RebuildGlassBackdrop()
        {
            bool dark = ThemeManager.ForApp().IsDark;
            Bitmap nextBmp = LiquidGlassRenderer.BuildWindowGlassBackdrop(
                _rawSharpBackdrop, Width, Height, dark, _dpi, _dwmRoundedApplied ? S(8) : S(10));
            if (nextBmp != null)
            {
                if (_glassBackdropBmp != null) _glassBackdropBmp.Dispose();
                _glassBackdropBmp = nextBmp;
                _glassBackdropDark = dark;
            }
        }

        public void UpdateTelemetry(DashboardData data, ScaleMode scaleMode)
        {
            _data = data ?? new DashboardData();
            _scaleMode = scaleMode;
            if (Visible) Invalidate();
        }

        public void ShowNearCapsule(Rectangle barRect, DashboardData data, ScaleMode scaleMode)
        {
            _data = data ?? new DashboardData();
            _scaleMode = scaleMode;
            RefreshThemeChrome();

            Rectangle wa = Screen.FromRectangle(barRect).WorkingArea;
            int gap = S(7);

            int rawX = barRect.Left + (barRect.Width - Width) / 2;
            int x = Math.Max(wa.Left + gap, Math.Min(rawX, wa.Right - Width - gap));

            int spaceAbove = barRect.Top - wa.Top;
            int spaceBelow = wa.Bottom - barRect.Bottom;
            int rawY = (spaceAbove >= Height + gap || spaceAbove >= spaceBelow)
                ? (barRect.Top - gap - Height)
                : (barRect.Bottom + gap);
            int y = Math.Max(wa.Top + gap, Math.Min(rawY, wa.Bottom - Height - gap));

            if (!Visible)
            {
                Bitmap captured = LiquidGlassRenderer.CaptureFullScreenRegion(new Rectangle(x, y, Width, Height));
                if (captured != null)
                {
                    if (_rawSharpBackdrop != null) _rawSharpBackdrop.Dispose();
                    _rawSharpBackdrop = captured;
                }
                if (IsLiquidGlass)
                {
                    RebuildGlassBackdrop();
                }
            }

            NativeMethods.SetWindowPos(
                Handle, NativeMethods.HWND_TOPMOST,
                x, y, Width, Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            if (!Visible) Show();
            Invalidate();
        }

        public void SetPreviewHostScene(string scene)
        {
            _previewHostScene = string.IsNullOrEmpty(scene) ? "white-host" : scene;
        }

        public void RenderOffscreenToPng(string outPngPath)
        {
            if (!IsHandleCreated) CreateControl();
            if (IsLiquidGlass)
            {
                if (_rawSharpBackdrop != null) _rawSharpBackdrop.Dispose();
                _rawSharpBackdrop = LiquidGlassRenderer.BuildSyntheticPreviewFullBackdrop(Width, Height, _previewHostScene, _dpi);
                RebuildGlassBackdrop();
            }
            using (var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                RenderAll(g);
                bmp.Save(outPngPath, ImageFormat.Png);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            RenderAll(e.Graphics);
        }

        private long ResolveBudget(HudSnapshot hud)
        {
            if (_scaleMode == ScaleMode.K256) return 256000L;
            if (_scaleMode == ScaleMode.M1) return 983040L;
            long used = (hud != null && hud.Latest != null) ? hud.Latest.TotalUsed : 0L;
            return used > 512000L ? 983040L : 512000L;
        }

        private void RenderAll(Graphics g)
        {
            ThemePalette pal = ThemeManager.ForApp();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            bool useGlass = IsLiquidGlass;
            if (useGlass)
            {
                if (_glassBackdropBmp == null || _glassBackdropDark != pal.IsDark ||
                    _glassBackdropBmp.Width != Width || _glassBackdropBmp.Height != Height)
                {
                    RebuildGlassBackdrop();
                }
                if (_glassBackdropBmp != null) g.DrawImageUnscaled(_glassBackdropBmp, 0, 0);
                else g.Clear(pal.WinBg);
            }
            else
            {
                g.Clear(pal.WinBg);
            }

            int pad = S(10);
            int cw = Width - pad * 2;
            int y = S(9);
            string ff = I18n.UiFontFamily;

            HudSnapshot hud = _data != null ? _data.ActiveHud : null;
            TurnItem lat = hud != null ? hud.Latest : null;
            long budget = ResolveBudget(hud);
            long used = lat != null ? lat.TotalUsed : 0L;
            double rawPct = budget > 0 ? Math.Min(100.0, Math.Max(0.0, used * 100.0 / budget)) : 0.0;
            int pctRound = (rawPct > 0 && rawPct < 1.0) ? 1 : (int)Math.Round(rawPct);

            using (var fHero = new Font(ff, Math.Max(15f, S(18.0f)), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fTitle = new Font(ff, Math.Max(11.5f, S(12.5f)), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fBody = new Font(ff, Math.Max(10.5f, S(11.5f)), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var fMeta = new Font(ff, Math.Max(10f, S(10.8f)), FontStyle.Regular, GraphicsUnit.Pixel))
            {
                // 1. Header: Active status dot + Conversation title + Step badge
                bool isRun = hud != null && hud.IsRunning;
                Color dotCol = isRun ? pal.Ok : pal.Accent;
                using (var brDot = new SolidBrush(dotCol))
                {
                    int d = S(6);
                    g.FillEllipse(brDot, pad + S(2), y + S(6), d, d);
                }

                string stepTxt = hud != null
                    ? I18n.TF("第{0}步", "Step {0}", hud.TotalSteps)
                    : I18n.T("待命", "Idle");
                int stepW = MeasureW(g, stepTxt, fMeta) + S(10);
                var rcStep = new Rectangle(Width - pad - stepW, y, stepW, S(18));
                DrawPill(g, rcStep, S(9), pal.SubtleFill, pal.TextSub, stepTxt, fMeta, pal, useGlass);

                string convTitle = hud != null && !string.IsNullOrEmpty(hud.Title)
                    ? hud.Title
                    : I18n.T("等待活跃反重力对话...", "Waiting for active session...");
                DrawTxt(g, convTitle, fTitle, pal.TextMain,
                    new Rectangle(pad + S(13), y - S(1), rcStep.Left - (pad + S(13)) - S(6), S(20)), StringAlignment.Near);
                y += S(23);

                // 2. Main Glass Summary Card
                int cardH = S(86);
                var rcCard = new Rectangle(pad, y, cw, cardH);
                if (useGlass)
                {
                    LiquidGlassRenderer.DrawGlassRoundSurface(
                        g, rcCard, S(11), pal.CardBg, pal.CardBorder, pal, true, false, new Point(Width / 2, y));
                }
                else
                {
                    using (GraphicsPath gp = MakeRound(rcCard, S(10)))
                    using (var br = new SolidBrush(pal.CardBg))
                    using (var pen = new Pen(pal.CardBorder, 1f))
                    {
                        g.FillPath(br, gp);
                        g.DrawPath(pen, gp);
                    }
                }

                int ix = rcCard.Left + S(11);
                int iw = rcCard.Width - S(22);
                int cy = rcCard.Top + S(8);

                // Big % + Model & Used/Cap | Cache & Speed on right
                Color pctCol = rawPct >= 88 ? pal.DangerText : (rawPct >= 70 ? pal.WarnText : pal.TextMain);
                string sPct = pctRound + "%";
                int pctW = MeasureW(g, sPct, fHero) + S(4);
                DrawTxt(g, sPct, fHero, pctCol, new Rectangle(ix, cy - S(2), pctW, S(22)), StringAlignment.Near);

                double cachePct = lat != null ? lat.CacheHitPct : 0.0;
                string spdTxt = (isRun && hud.ActiveElapsedSec > 0)
                    ? (hud.ActivePhaseLabel + " " + hud.ActiveElapsedSec + "s")
                    : (lat != null && lat.Tps.HasValue ? (Math.Round(lat.Tps.Value) + " t/s") : "-- t/s");
                string rightStat = I18n.TF("{0} · 缓 {1:F0}%", "{0} · C {1:F0}%", spdTxt, cachePct);
                int rightStatW = MeasureW(g, rightStat, fBody) + S(4);
                DrawTxt(g, rightStat, fBody, cachePct >= 75 ? pal.OkText : pal.TextSub,
                    new Rectangle(ix + iw - rightStatW, cy + S(1), rightStatW, S(19)), StringAlignment.Far);

                string modTag = lat != null && !string.IsNullOrEmpty(lat.ShortTag) ? lat.ShortTag : I18n.T("新会话", "New");
                string subCap = string.Format("{0} · {1}/{2}", modTag, I18n.FmtCompact(used), I18n.FmtCompact(budget));
                int subCapAvailW = Math.Max(S(40), iw - pctW - rightStatW - S(10));
                DrawTxt(g, subCap, fBody, pal.TextSub, new Rectangle(ix + pctW + S(4), cy + S(1), subCapAvailW, S(19)), StringAlignment.Near);

                cy += S(25);

                // Continuous 4-segment context bar
                long baseTok = hud != null ? (hud.SysTokens + hud.ToolsTokens) : 0L;
                long respTok = hud != null ? hud.RespTokens : 0L;
                long resTok = hud != null ? hud.ResultsTokens : 0L;
                long userTok = hud != null ? hud.UserTokens : 0L;
                LiquidGlassRenderer.DrawContinuousLiquidGauge(
                    g, new Rectangle(ix, cy, iw, S(9)),
                    baseTok, respTok, resTok, userTok, budget, pal, _dpi);

                cy += S(15);

                // Top 2 context composition weights + Thinking pill
                long sumBreak = Math.Max(1L, baseTok + respTok + resTok + userTok);
                int resPct = used > 0 ? (int)Math.Round(resTok * 100.0 / sumBreak) : 0;
                int respPct = used > 0 ? (int)Math.Round(respTok * 100.0 / sumBreak) : 0;
                string breakSummary = I18n.TF("工具输出 {0}% · 思考回复 {1}%", "Tools {0}% · Replies {1}%", resPct, respPct);
                DrawTxt(g, breakSummary, fMeta, pal.TextSub, new Rectangle(ix, cy, iw - S(72), S(18)), StringAlignment.Near);

                string iqSummary = I18n.TF("思考 {0}", "Think {0}", hud != null ? hud.IqPill : "--");
                DrawTxt(g, iqSummary, fMeta, pal.Accent, new Rectangle(ix + iw - S(82), cy, S(82), S(18)), StringAlignment.Far);

                y = rcCard.Bottom + S(6);

                // 3. Footer micro-line: Today's usage | Click hint
                long todayTotal = (_data != null && _data.Today != null) ? _data.Today.TotalTokens : 0L;
                string leftFoot = I18n.TF("今日累计 {0}", "Today {0}", I18n.FmtBigTokens(todayTotal));
                DrawTxt(g, leftFoot, fMeta, pal.TextSub, new Rectangle(pad + S(2), y, cw / 2 + S(20), S(16)), StringAlignment.Near);

                string clickHint = I18n.T("单击胶囊展开全部 ↗", "Click bar for full HUD ↗");
                DrawTxt(g, clickHint, fMeta, pal.TextMuted, new Rectangle(pad + cw / 2 - S(10), y, cw / 2 + S(8), S(16)), StringAlignment.Far);
            }

            if (useGlass)
            {
                LiquidGlassRenderer.DrawWindowSpecularRim(g, Width, Height, _dwmRoundedApplied ? S(8) : S(10), pal.IsDark);
            }
            else if (!_dwmRoundedApplied)
            {
                using (var pen = new Pen(pal.WinBorder, 1.1f))
                using (GraphicsPath gp = MakeRound(new Rectangle(0, 0, Width - 1, Height - 1), S(10)))
                {
                    g.DrawPath(pen, gp);
                }
            }
        }

        private void DrawPill(Graphics g, Rectangle rc, int rad, Color bg, Color fg, string txt, Font f, ThemePalette pal, bool glass)
        {
            if (glass)
            {
                LiquidGlassRenderer.DrawGlassRoundSurface(g, rc, rad, bg, pal.CardBorder, pal, false, false, new Point(-1, -1));
            }
            else
            {
                using (GraphicsPath gp = MakeRound(rc, rad))
                using (var br = new SolidBrush(bg))
                {
                    g.FillPath(br, gp);
                }
            }
            DrawTxt(g, txt, f, fg, rc, StringAlignment.Center);
        }

        private static int MeasureW(Graphics g, string txt, Font font)
        {
            if (string.IsNullOrEmpty(txt)) return 0;
            return (int)Math.Ceiling(g.MeasureString(txt, font, 1000, StringFormat.GenericTypographic).Width) + 2;
        }

        private static void DrawTxt(Graphics g, string txt, Font font, Color col, Rectangle rc, StringAlignment align)
        {
            if (string.IsNullOrEmpty(txt) || rc.Width <= 2 || rc.Height <= 2) return;
            using (var br = new SolidBrush(col))
            using (var sf = new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = align,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                g.DrawString(txt, font, br, new RectangleF(rc.X, rc.Y, rc.Width, rc.Height), sf);
            }
        }

        private static GraphicsPath MakeRound(Rectangle rc, int radius)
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
    }
}
