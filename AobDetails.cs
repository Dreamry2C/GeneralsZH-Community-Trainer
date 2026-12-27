using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text;
using System.Windows.Forms;

namespace ZhCommunityTrainer
{
    internal enum AobCompatLevel { Waiting, Ready, Partial, Incompatible }

    internal sealed class AobDetailsForm : Form
    {
        private const int Total = (int)SignatureId.Count;
        private const int DialogWidth = 680, RowHeight = 31, ListTop = 170, BottomSpace = 66;
        private readonly ThemePalette _pal;
        private readonly GameTrainerBackend _backend;
        private readonly Font _title = new Font(UiText.UiFontName, 16, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _body = new Font(UiText.UiFontName, 13, GraphicsUnit.Pixel);
        private readonly Font _small = new Font(UiText.UiFontName, 12, GraphicsUnit.Pixel);
        private readonly Font _mono = new Font("Consolas", 13, GraphicsUnit.Pixel);
        private readonly Timer _timer = new Timer();
        private readonly EdgePanel _rows = new EdgePanel();
        private readonly SignatureResult[] _results = new SignatureResult[Total];
        private string _summary;
        private string _hint;
        private Color _tone;
        private string _copyMessage;
        private readonly float _scale;
        private readonly int _height;

#if LANG_EN
        private const string Caption = "AOB compatibility checks";
        private const string Copy = "Copy details", Done = "Done";
        private const string CopyOk = "Details copied.", CopyFailed = "Clipboard busy. Please try again.";
        private const string Feature = "Feature", Id = "Signature", Status = "Result";
        private const string Waiting = "AOB waiting", Unsupported = "AOB unsupported", Unreadable = "AOB unavailable";
        private const string NotReady = " · {0} failed", NotAttached = " not attached", Limited = " partial", Ready = " ready";
        private const string Shortcuts = "Ctrl+C   Copy      ·      Esc   Close";
        private static readonly string[] ResultNames = { "Not scanned", "Missing", "Multiple hits", "Bad layout", "Passed" };
        private static readonly string[] Features = {
            "Player list and resources", "Selected units", "Global game data", "Game mode and match state",
            "F3   Construction", "F4   Ammunition", "Shift+F   Production and research",
            "F6   Shroud grid", "F6   World visibility", "F6   Terrain visibility",
            "F6   3D shroud rendering", "F6   Object visibility", "F6   Minimap shroud",
            "F7   Stealth visibility", "F7   Minimap stealth", "Unit ownership and scope"
        };
#else
        private const string Caption = "AOB 兼容性检查";
        private const string Copy = "复制检查结果", Done = "知道了";
        private const string CopyOk = "已复制检查结果", CopyFailed = "剪贴板忙，请重试";
        private const string Feature = "关联功能", Id = "特征码名称", Status = "检查结果";
        private const string Waiting = "AOB 等待附加", Unsupported = "AOB 不支持原版", Unreadable = "AOB 未能检查";
        private const string NotReady = " · {0} 项异常", NotAttached = " 未附加", Limited = " 部分受限", Ready = " 就绪";
        private const string Shortcuts = "Ctrl+C   复制      ·      Esc   关闭";
        private static readonly string[] ResultNames = { "未扫描", "未匹配", "多处匹配", "结构不符", "通过" };
        private static readonly string[] Features = {
            "玩家列表与资源", "选中单位", "全局游戏数据", "游戏模式与对局判定",
            "F3   建筑秒建", "F4   弹药不减", "Shift+F   快速出兵与研发",
            "F6   迷雾网格", "F6   世界坐标视野", "F6   地形视野",
            "F6   三维迷雾渲染", "F6   物体可见性", "F6   小地图迷雾",
            "F7   隐形单位显示", "F7   小地图隐形单位", "单位归属与生效对象"
        };
#endif

        public static AobCompatLevel GetLevel(GameTrainerBackend backend)
        {
            SignatureSet scan = backend.LastScan;
            if (scan == null)
            {
                if (backend.AttachFailure == GameTrainerBackend.AttachFailureReason.OriginalExeDetected ||
                    backend.AttachFailure == GameTrainerBackend.AttachFailureReason.IncompatibleZhExe)
                    return AobCompatLevel.Incompatible;
                return AobCompatLevel.Waiting;
            }
            if (!backend.IsAttached || scan.ResolvedCount == 0) return AobCompatLevel.Incompatible;
            if (!scan.IsReady || !backend.AllFeaturesReady) return AobCompatLevel.Partial;
            return AobCompatLevel.Ready;
        }

        public static string Summary(GameTrainerBackend backend)
        {
            SignatureSet scan = backend.LastScan;
            if (scan == null)
            {
                if (backend.AttachFailure == GameTrainerBackend.AttachFailureReason.OriginalExeDetected) return Unsupported;
                if (backend.AttachFailure == GameTrainerBackend.AttachFailureReason.IncompatibleZhExe) return Unreadable;
                return Waiting;
            }

            string result = !scan.IsReady ? string.Format(NotReady, Total - scan.ResolvedCount) : !backend.IsAttached ? NotAttached :
                !backend.AllFeaturesReady ? Limited : Ready;
            return "AOB " + scan.ResolvedCount + "/" + Total + result;
        }

        public static bool HasIssue(GameTrainerBackend backend)
        {
            AobCompatLevel level = GetLevel(backend);
            return level == AobCompatLevel.Partial || level == AobCompatLevel.Incompatible;
        }

        private string GetHint()
        {
#if LANG_EN
            if (_summary == Waiting) return "Start the community edition of generalszh.exe to run all checks automatically.";
            if (_summary == Unsupported) return "The original game is unsupported. Start TheSuperHackers community edition.";
            if (_summary == Unreadable) return "The game could not be read. No signature results are available.";
            if (_backend.LastScan.ResolvedCount == 0) return "No signatures matched. This build is unsupported and could not be attached.";
            if (!_backend.LastScan.IsReady) return "Partial compatibility: highlighted features are disabled; others remain active.";
            if (!_backend.IsAttached) return "All signatures matched, but the trainer could not attach to the game.";
            if (!_backend.AllFeaturesReady) return "All signatures matched, but some feature checks failed and were disabled.";
            return "The trainer is attached to generalszh.exe. All required signatures passed.";
#else
            if (_summary == Waiting) return "启动 TheSuperHackers 社区版 generalszh.exe 后，将自动检查全部点位。";
            if (_summary == Unsupported) return "检测到原版，未执行检查。请启动 TheSuperHackers 开源社区版 generalszh.exe。";
            if (_summary == Unreadable) return "无法读取游戏，未完成扫描。此时无法判断特征码是否失效。";
            if (_backend.LastScan.ResolvedCount == 0) return "全部点位均未匹配，当前版本不受支持，未能附加到游戏。";
            if (!_backend.LastScan.IsReady) return "部分兼容：标红点位对应的功能已自动禁用，其余已匹配功能仍可使用。";
            if (!_backend.IsAttached) return "所有点位均已匹配，但未能附加到游戏。";
            if (!_backend.AllFeaturesReady) return "所有点位均已匹配，但部分功能校验未通过并已禁用。";
            return "已附加到 generalszh.exe，所有点位均已通过检查。";
#endif
        }

        public AobDetailsForm(ThemePalette pal, GameTrainerBackend backend)
        {
            _pal = pal;
            _backend = backend;
            Text = Caption;
            BackColor = pal.WinBg;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            KeyPreview = true;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            using (Graphics g = CreateGraphics())
                _scale = Math.Min(g.DpiX / 96f, (work.Width - 20f) / DialogWidth);
            _height = Math.Min(ListTop + Total * RowHeight + BottomSpace, (int)((work.Height - 24) / _scale));
            ClientSize = new Size(Px(DialogWidth), Px(_height));

            Panel scroll = new Panel();
            scroll.Bounds = Scaled(18, ListTop, DialogWidth - 36, _height - ListTop - BottomSpace);
            scroll.AutoScroll = true;
            scroll.BackColor = pal.Surface;
            Controls.Add(scroll);
            int scrollWidth = _height < ListTop + Total * RowHeight + BottomSpace ? SystemInformation.VerticalScrollBarWidth : 0;
            _rows.Size = new Size(scroll.ClientSize.Width - scrollWidth, Px(Total * RowHeight));
            _rows.BackColor = pal.Surface;
            _rows.Paint += DrawRows;
            scroll.Controls.Add(_rows);

            AddButton(DialogWidth - 44, 8, 32, null, false).Click += delegate { Close(); };
            AddButton(DialogWidth - 224, _height - 40, 112, Copy, false).Click += delegate { CopyReport(); };
            AddButton(DialogWidth - 102, _height - 40, 84, Done, true).Click += delegate { Close(); };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter) Close();
                else if (e.Control && e.KeyCode == Keys.C) CopyReport();
            };
            MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left || e.Y > Px(48)) return;
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, NativeMethods.HTCAPTION, 0);
            };

            RefreshReport();
            _timer.Interval = 350;
            _timer.Tick += delegate { RefreshReport(); };
            _timer.Start();
        }

        private int Px(int value) { return (int)Math.Round(value * _scale); }

        private Rectangle Scaled(int x, int y, int w, int h)
        {
            return new Rectangle(Px(x), Px(y), Px(w), Px(h));
        }

        private void RefreshReport()
        {
            string summary = Summary(_backend);
            AobCompatLevel level = GetLevel(_backend);
            bool changed = _summary != summary;
            _summary = summary;
            SignatureSet scan = _backend.LastScan;
            for (int i = 0; i < Total; i++)
            {
                SignatureResult next = scan == null ? SignatureResult.Pending : scan.Results[i];
                if (next != _results[i]) changed = true;
                _results[i] = next;
            }
            if (!changed) return;
            _hint = GetHint();
            _tone = level == AobCompatLevel.Incompatible ? _pal.RedText : level == AobCompatLevel.Ready ? _pal.GreenText : _pal.AmberText;
            _copyMessage = null;
            _rows.Invalidate();
            Invalidate();
        }

        private void CopyReport()
        {
            RefreshReport();
            StringBuilder report = new StringBuilder();
            report.AppendLine(UiText.MainWindowTitle + " · " + Application.ProductVersion);
            report.AppendLine(_summary);
            report.AppendLine(_hint);
            for (int i = 0; i < Total; i++)
            {
                report.AppendFormat("{0:00}   {1}   {2}   {3}", i + 1, Features[i], (SignatureId)i, ResultNames[(int)_results[i]]);
                report.AppendLine();
            }
            try
            {
                Clipboard.SetText(report.ToString());
                _copyMessage = CopyOk;
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                _copyMessage = CopyFailed;
            }
            Invalidate();
        }

        private static void Label(Graphics g, string text, Font font, Color color, int x, int y, int w, int h, bool centered)
        {
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat(StringFormatFlags.NoWrap))
            {
                format.LineAlignment = StringAlignment.Center;
                format.Alignment = centered ? StringAlignment.Center : StringAlignment.Near;
                format.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(text, font, brush, new RectangleF(x, y, w, h), format);
            }
        }

        private ActionControl AddButton(int x, int y, int w, string text, bool primary)
        {
            ActionControl button = new ActionControl();
            button.Palette = _pal;
            button.DesignWidth = w;
            button.DesignHeight = text == null ? 32 : 30;
            button.Bounds = Scaled(x, y, w, button.DesignHeight);
            button.BackColor = _pal.Titlebar;
            button.PaintHandler = delegate(Graphics g, ThemePalette p, Rectangle r, bool hover, bool pressed)
            {
                if (text == null)
                {
                    if (hover) UiDraw.FillRoundRect(g, p.RedBg, r, 6);
                    using (Pen pen = new Pen(hover ? p.RedText : p.TextMuted, 1.6f))
                    {
                        g.DrawLine(pen, 10, 10, 22, 22);
                        g.DrawLine(pen, 22, 10, 10, 22);
                    }
                    return;
                }
                UiDraw.FillRoundRect(g, primary ? p.AccentAmber : hover ? p.SurfaceHover : p.Surface, r, 6);
                UiDraw.DrawRoundRect(g, primary ? p.AccentAmber : p.BorderStrong, r, 6, 1f);
                Color ink = p.IsDark ? Color.FromArgb(36, 27, 14) : Color.White;
                Label(g, text, _body, primary ? ink : p.Text, 0, 0, w, 30, true);
            };
            Controls.Add(button);
            return button;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.ScaleTransform(_scale, _scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (SolidBrush bar = new SolidBrush(_pal.Titlebar))
            {
                g.FillRectangle(bar, 0, 0, DialogWidth, 48);
                g.FillRectangle(bar, 0, _height - 50, DialogWidth, 50);
            }
            using (Pen pen = new Pen(_pal.BorderStrong))
            {
                g.DrawRectangle(pen, 0, 0, DialogWidth - 1, _height - 1);
                g.DrawLine(pen, 0, 48, DialogWidth, 48);
                g.DrawLine(pen, 0, _height - 50, DialogWidth, _height - 50);
            }
            using (Pen pen = new Pen(_pal.AccentAmber, 1.7f))
            {
                g.DrawEllipse(pen, 19, 15, 14, 14);
                g.DrawLine(pen, 31, 27, 37, 33);
                g.DrawLine(pen, 23, 22, 29, 22);
            }
            Label(g, Caption, _title, _pal.Text, 46, 0, 380, 48, false);
            Rectangle summary = new Rectangle(18, 62, DialogWidth - 36, 64);
            UiDraw.FillRoundRect(g, _pal.Surface, summary, 9);
            UiDraw.DrawRoundRect(g, _pal.Border, summary, 9, 1);
            using (SolidBrush mark = new SolidBrush(_tone)) g.FillEllipse(mark, 34, 78, 8, 8);
            Label(g, _summary, _title, _tone, 49, 67, 565, 27, false);
            Label(g, _hint, _body, _pal.TextMuted, 31, 92, DialogWidth - 62, 25, false);
            UiDraw.FillRoundRect(g, _pal.Surface2, new Rectangle(18, ListTop - 32, DialogWidth - 36, 45), 8);
            Label(g, "#", _mono, _pal.TextMuted, 31, ListTop - 32, 33, 32, false);
            Label(g, Feature, _small, _pal.TextMuted, 70, ListTop - 32, 235, 32, false);
            Label(g, Id, _small, _pal.TextMuted, 312, ListTop - 32, 190, 32, false);
            Label(g, Status, _small, _pal.TextMuted, 538, ListTop - 32, 94, 32, true);
            Label(g, _copyMessage ?? Shortcuts, _small, _copyMessage == CopyFailed ? _pal.RedText : _pal.TextMuted,
                18, _height - 50, 397, 50, false);
        }

        private void DrawRows(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(_scale, _scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (Pen pen = new Pen(_pal.Border))
            using (SolidBrush warn = new SolidBrush(_pal.RedBg))
            {
                for (int i = 0; i < Total; i++)
                {
                    SignatureResult state = _results[i];
                    bool pending = state == SignatureResult.Pending;
                    bool failed = !pending && state != SignatureResult.Resolved;
                    int y = i * RowHeight;
                    if (failed) g.FillRectangle(warn, 0, y, DialogWidth, RowHeight);
                    if (i != 0) g.DrawLine(pen, 13, y, DialogWidth - 51, y);
                    Label(g, (i + 1).ToString("00"), _mono, _pal.TextMuted, 13, y, 34, RowHeight, false);
                    Label(g, Features[i], _body, failed ? _pal.RedText : _pal.Text, 52, y, 235, RowHeight, false);
                    Label(g, ((SignatureId)i).ToString(), _mono, _pal.TextMuted, 294, y, 220, RowHeight, false);
                    Color ink = pending ? _pal.TextMuted : failed ? _pal.RedText : _pal.GreenText;
                    Color surface = pending ? _pal.Surface2 : failed ? _pal.Surface : _pal.GreenBg;
                    UiDraw.FillRoundRect(g, surface, new Rectangle(520, y + 5, 94, 21), 6);
                    Label(g, ResultNames[(int)state], _small, ink, 520, y, 94, RowHeight, true);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                _title.Dispose();
                _body.Dispose();
                _small.Dispose();
                _mono.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
