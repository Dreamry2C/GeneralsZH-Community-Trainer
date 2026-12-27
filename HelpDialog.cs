using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace ZhCommunityTrainer
{
    internal sealed class HelpDialogForm : Form
    {
        private readonly ThemePalette _pal;
        private readonly string[,] _info = UiText.GetHelpInfoRows();
        private readonly string[,] _primary = UiText.GetHelpMainRows();
        private readonly string[,] _secondary = UiText.GetHelpSubRows();
        private readonly string[,] _sounds = UiText.GetHelpSoundCards();
        private readonly ContextMenuStrip _copyMenu = new ContextMenuStrip();
        private readonly ToolTip _tips = new ToolTip { InitialDelay = 300, ReshowDelay = 120, AutoPopDelay = 10000 };
        private SoundFeedback _preview;
        private Font _body, _bold, _header, _title, _key, _small, _link;
        private float _scale;

        public HelpDialogForm(ThemePalette pal)
        {
            _pal = pal;
            Text = UiText.HelpTitle;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = pal.WinBg;
            KeyPreview = true;
            DoubleBuffered = true;
            ClientSize = new Size(720, 760);
        }

        protected override void OnLoad(EventArgs e)
        {
            Rectangle work = Screen.FromControl(Owner ?? this).WorkingArea;
            using (Graphics g = CreateGraphics())
                _scale = Math.Min(g.DpiX / 96f, (work.Width - 20) / 720f);

            _body = MakeFont(13, FontStyle.Regular);
            _bold = MakeFont(13, FontStyle.Bold);
            _header = MakeFont(14, FontStyle.Bold);
            _title = MakeFont(16, FontStyle.Bold);
            _small = MakeFont(12, FontStyle.Regular);
            _link = MakeFont(13, FontStyle.Underline);
            _key = new Font("Consolas", 13f * _scale, FontStyle.Bold, GraphicsUnit.Pixel);

            // Keep the title and action buttons visible when content exceeds the work area.
            int height = Math.Min(D(780), work.Height - D(24));
            ClientSize = new Size(D(720), height);
            Rectangle parent = Owner == null ? work : Owner.Bounds;
            int left = parent.Left + (parent.Width - Width) / 2;
            int top = parent.Top + (parent.Height - Height) / 2;
            Location = new Point(Math.Max(work.Left, Math.Min(work.Right - Width, left)),
                                 Math.Max(work.Top, Math.Min(work.Bottom - Height, top)));
            BuildBars();
            BuildContent();
            base.OnLoad(e);
        }

        private int D(int n) { return (int)Math.Round(n * _scale); }

        private Font MakeFont(int pixels, FontStyle style)
        {
            return new Font(UiText.UiFontName, pixels * _scale, style, GraphicsUnit.Pixel);
        }

        private static void Draw(Graphics g, string text, Font font, Color color, Rectangle bounds,
                                 TextFormatFlags align = TextFormatFlags.Left)
        {
            TextRenderer.DrawText(g, text, font, bounds, color, align | TextFormatFlags.NoPrefix |
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        private void OpenUrl(string url)
        {
            try { Process.Start(url); }
            catch (System.ComponentModel.Win32Exception)
            {
                MessageBox.Show(this, UiText.HelpLinkFailed, UiText.HelpTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BuildBars()
        {
            EdgePanel title = new EdgePanel();
            title.Bounds = new Rectangle(1, 1, ClientSize.Width - 2, D(48));
            title.BackColor = _pal.Titlebar;
            title.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, NativeMethods.HTCAPTION, 0);
            };
            title.Paint += delegate(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen p = new Pen(_pal.AmberText, 1.6f * _scale))
                    g.DrawEllipse(p, D(18), D(15), D(18), D(18));
                Draw(g, "?", _bold, _pal.AmberText, new Rectangle(D(18), 0, D(18), title.Height), TextFormatFlags.HorizontalCenter);
                Draw(g, Text, _title, _pal.Text, new Rectangle(D(47), 0, D(590), title.Height));
                using (Pen p = new Pen(_pal.Border)) g.DrawLine(p, 0, title.Height - 1, title.Width, title.Height - 1);
            };
            Controls.Add(title);

            ActionControl close = new ActionControl();
            close.Palette = _pal;
            close.AccessibleName = UiText.HelpBtnOk;
            close.Bounds = new Rectangle(title.Width - D(44), D(8), D(32), D(32));
            close.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool down)
            {
                if (hover) UiDraw.FillRoundRect(g, pal.RedBg, r, D(6));
                using (Pen p = new Pen(hover ? pal.RedText : pal.TextMuted, 1.6f * _scale))
                {
                    g.DrawLine(p, D(10), D(10), D(22), D(22));
                    g.DrawLine(p, D(22), D(10), D(10), D(22));
                }
            };
            close.Click += delegate { Close(); };
            title.Controls.Add(close);

            EdgePanel footer = new EdgePanel();
            footer.Bounds = new Rectangle(1, ClientSize.Height - D(50) - 1, ClientSize.Width - 2, D(50));
            footer.BackColor = _pal.Titlebar;
            int textW = TextRenderer.MeasureText(UiText.HelpAuthorBtn, _body, Size.Empty, TextFormatFlags.NoPadding).Width;
            int btnW = textW + D(36);
            ActionControl authorBtn = new ActionControl();
            authorBtn.Palette = _pal;
            authorBtn.AccessibleName = UiText.HelpAuthorBtn + " " + UiText.HelpInfoProjectUrl;
            authorBtn.Bounds = new Rectangle(D(18), D(10), btnW, D(30));
            _tips.SetToolTip(authorBtn, UiText.HelpInfoProjectUrl);
            authorBtn.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool down)
            {
                Color fill = hover ? pal.BlueBg : pal.Surface2;
                Color border = hover ? pal.BlueBorder : pal.BorderStrong;
                Color ink = hover ? pal.BlueText : pal.Text;
                Color iconInk = hover ? pal.BlueText : pal.TextMuted;
                UiDraw.FillRoundRect(g, fill, r, D(6));
                UiDraw.DrawRoundRect(g, border, r, D(6), 1);
                Draw(g, UiText.HelpAuthorBtn, _body, ink, new Rectangle(D(10), 0, textW + D(2), r.Height));
                int ix = r.Width - D(20);
                using (Pen p = new Pen(iconInk, 1.4f * _scale))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(ix + D(4), D(10)),
                        new PointF(ix, D(10)),
                        new PointF(ix, D(20)),
                        new PointF(ix + D(10), D(20)),
                        new PointF(ix + D(10), D(16))
                    });
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(ix + D(6), D(10)),
                        new PointF(ix + D(10), D(10)),
                        new PointF(ix + D(10), D(14))
                    });
                    g.DrawLine(p, ix + D(5), D(15), ix + D(10), D(10));
                }
            };
            authorBtn.Click += delegate { OpenUrl(UiText.HelpInfoProjectUrl); };
            int refX = authorBtn.Right + D(10);
            footer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen p = new Pen(_pal.Border)) e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
                Draw(e.Graphics, UiText.HelpRefLabel, _body, _pal.TextMuted, new Rectangle(refX, 0, footer.Width - refX - D(236), footer.Height));
            };
            Controls.Add(footer);
            footer.Controls.Add(authorBtn);
            ActionControl copy = FooterButton(footer, UiText.HelpCopyAll, 224, 112, false);
            copy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(GuideText());
                    copy.Text = UiText.HelpCopied;
                }
                catch (System.Runtime.InteropServices.ExternalException) { copy.Text = UiText.HelpCopyFailed; }
                copy.Invalidate();
            };
            copy.MouseLeave += delegate { copy.Text = UiText.HelpCopyAll; };
            FooterButton(footer, UiText.HelpBtnOk, 102, 84, true).Click += delegate { Close(); };
        }

        private ActionControl FooterButton(Control parent, string label, int right, int width, bool primary)
        {
            ActionControl button = new ActionControl();
            button.Palette = _pal;
            button.Text = label;
            button.Bounds = new Rectangle(parent.Width - D(right), D(10), D(width), D(30));
            button.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool down)
            {
                Color fill = primary ? (hover ? Color.FromArgb(255, 198, 103) : Color.FromArgb(255, 185, 71))
                                     : (hover ? pal.SurfaceHover : pal.Surface2);
                UiDraw.FillRoundRect(g, fill, r, D(6));
                if (!primary) UiDraw.DrawRoundRect(g, pal.BorderStrong, r, D(6), 1);
                Draw(g, button.Text, _bold, primary ? Color.FromArgb(42, 32, 15) : pal.Text, r, TextFormatFlags.HorizontalCenter);
            };
            parent.Controls.Add(button);
            return button;
        }

        private void BuildContent()
        {
            const int contentHeight = 678;
            Panel scroll = new Panel();
            scroll.Bounds = new Rectangle(1, D(48) + 1, ClientSize.Width - 2, ClientSize.Height - D(48) - D(50) - 2);
            scroll.AutoScroll = true;
            scroll.BackColor = _pal.WinBg;
            scroll.AutoScrollMinSize = new Size(0, D(contentHeight));
            Controls.Add(scroll);

            int w = scroll.Width - D(36);
            if (scroll.Height < D(contentHeight)) w -= SystemInformation.VerticalScrollBarWidth;
            scroll.SuspendLayout();
            AddHeading(scroll, w, 0, UiText.HelpInfoTitle, UiText.HelpInfoHint);
            AddInfo(Card(scroll, w, 34, 120));
            AddHeading(scroll, w, 156, UiText.HelpSecMain, UiText.HelpMainHint);
            Card(scroll, w, 190, 243).PaintOverlay = DrawMain;
            AddHeading(scroll, w, 435, UiText.HelpSecSub, UiText.HelpSubHint);
            Card(scroll, w, 469, 112).PaintOverlay = DrawSecondary;
            AddHeading(scroll, w, 583, UiText.HelpSecSound, UiText.HelpSoundHint);
            AddSoundPreviews(scroll, w, 617);
            scroll.ResumeLayout(true);
        }

        private void AddHeading(Control parent, int width, int y, string text, string hint)
        {
            EdgePanel heading = new EdgePanel();
            heading.Bounds = new Rectangle(D(18), D(y), width, D(34));
            heading.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(_pal.AmberText))
                    e.Graphics.FillRectangle(b, 0, D(11), D(3), D(14));
                Draw(e.Graphics, text, _header, _pal.Text, new Rectangle(D(11), 0, D(275), heading.Height));
                Draw(e.Graphics, hint, _small, _pal.TextMuted, heading.ClientRectangle, TextFormatFlags.Right);
            };
            parent.Controls.Add(heading);
        }

        private SurfaceBox Card(Control parent, int width, int y, int height)
        {
            SurfaceBox card = new SurfaceBox();
            card.Palette = _pal;
            card.CornerRadius = D(9);
            card.Bounds = new Rectangle(D(18), D(y), width, D(height));
            parent.Controls.Add(card);
            return card;
        }

        private void AddInfo(SurfaceBox card)
        {
            ToolStripItem copy = _copyMenu.Items.Add(UiText.MenuCopy, null, delegate
            {
                TextBox field = _copyMenu.SourceControl as TextBox;
                if (field != null) field.Copy();
            });
            _copyMenu.Items.Add(UiText.MenuSelectAll, null, delegate
            {
                TextBox field = _copyMenu.SourceControl as TextBox;
                if (field != null) field.SelectAll();
            });
            _copyMenu.Opening += delegate
            {
                TextBox field = _copyMenu.SourceControl as TextBox;
                copy.Enabled = field != null && field.SelectionLength > 0;
            };

            card.PaintOverlay = delegate(Graphics g, ThemePalette pal, Rectangle r)
            {
                for (int i = 0; i < _info.GetLength(0); i++)
                    if (!string.IsNullOrEmpty(_info[i, 0]))
                        Draw(g, _info[i, 0], _bold, pal.TextMuted, new Rectangle(D(14), D(5 + i * 22), D(76), D(22)));
            };
            for (int i = 0; i < _info.GetLength(0); i++)
            {
                string textVal = _info[i, 1];
                bool url = textVal.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                TextBox field = new TextBox();
                field.AccessibleName = string.IsNullOrEmpty(_info[i, 0]) && i > 0 ? _info[i - 1, 0] : _info[i, 0];
                field.ReadOnly = true;
                field.BorderStyle = BorderStyle.None;
                field.Font = url ? _link : _body;
                field.BackColor = _pal.Surface;
                field.ForeColor = url ? _pal.BlueText : i == 3 ? _pal.AmberText : _pal.Text;
                field.Text = textVal;
                field.SelectionStart = 0;
                field.TabStop = false;
                field.ContextMenuStrip = _copyMenu;
                field.Location = new Point(D(92), D(16 + i * 22) - field.PreferredHeight / 2);
                field.Width = card.Width - D(106);
                if (url)
                {
                    field.Width = Math.Min(field.Width, TextRenderer.MeasureText(field.Text, field.Font).Width);
                    field.Cursor = Cursors.Hand;
                    string targetUrl = textVal;
                    field.MouseUp += delegate(object sender, MouseEventArgs e)
                    {
                        if (e.Button != MouseButtons.Left || field.SelectionLength != 0 || !field.ClientRectangle.Contains(e.Location)) return;
                        OpenUrl(targetUrl);
                    };
                }
                card.Controls.Add(field);
            }
        }

        private void KeyCap(Graphics g, string key, int x, int y)
        {
            int width = Math.Max(D(30), TextRenderer.MeasureText(g, key, _key, Size.Empty, TextFormatFlags.NoPadding).Width + D(12));
            Rectangle r = new Rectangle(x, y - D(10), width, D(20));
            UiDraw.FillRoundRect(g, _pal.KeyBg, r, D(4));
            UiDraw.DrawRoundRect(g, _pal.KeyBorder, r, D(4), 1);
            Draw(g, key, _key, _pal.Text, r, TextFormatFlags.HorizontalCenter);
        }

        private void DrawMain(Graphics g, ThemePalette pal, Rectangle r)
        {
            using (Pen p = new Pen(pal.Border))
            {
                for (int i = 0; i < _primary.GetLength(0); i++)
                {
                    int y = D(27 * i);
                    if (i > 0) g.DrawLine(p, D(12), y, r.Right - D(12), y);
                    KeyCap(g, _primary[i, 0], D(14), y + D(14));
                    Draw(g, _primary[i, 1], _bold, pal.Text, new Rectangle(D(120), y, D(139), D(27)));
                    Draw(g, _primary[i, 2], _body, pal.TextMuted, new Rectangle(D(259), y, r.Width - D(269), D(27)));
                }
            }
        }

        private void DrawSecondary(Graphics g, ThemePalette pal, Rectangle r)
        {
            int col = r.Width / 2;
            using (Pen p = new Pen(pal.Border))
            {
                g.DrawLine(p, col, D(7), col, D(84));
                for (int i = 0; i < _secondary.GetLength(0); i++)
                {
                    int x = (i % 2) * col;
                    int y = D(28 * (i / 2));
                    int w = i == _secondary.GetLength(0) - 1 ? r.Width : col;
                    if (y > 0 && x == 0) g.DrawLine(p, D(12), y, r.Width - D(12), y);
                    KeyCap(g, _secondary[i, 0], x + D(14), y + D(14));
                    Draw(g, _secondary[i, 1], _body, pal.Text, new Rectangle(x + D(56), y, w - D(134), D(28)));
                    Draw(g, _secondary[i, 2], _small, pal.TextMuted, new Rectangle(x, y, w - D(14), D(28)), TextFormatFlags.Right);
                }
            }
        }

        private void AddSoundPreviews(Control parent, int w, int y)
        {
            int gap = D(8), width = (w - 2 * gap) / 3;
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                ActionControl sound = new ActionControl();
                sound.Palette = _pal;
                sound.AccessibleName = _sounds[i, 0];
                sound.Bounds = new Rectangle(D(18) + i * (width + gap), D(y), width, D(52));
                sound.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool down)
                {
                    Color c = index == 0 ? pal.GreenText : index == 1 ? pal.BlueText : pal.AmberText;
                    UiDraw.FillRoundRect(g, hover ? pal.SurfaceHover : pal.Surface, r, D(8));
                    UiDraw.DrawRoundRect(g, hover ? c : pal.BorderStrong, r, D(8), 1);
                    using (SolidBrush b = new SolidBrush(c))
                        g.FillPolygon(b, new Point[] { new Point(D(13), D(11)), new Point(D(13), D(21)), new Point(D(21), D(16)) });
                    Draw(g, _sounds[index, 0], _bold, c, new Rectangle(D(29), D(5), r.Width - D(40), D(21)));
                    Draw(g, _sounds[index, 1], _small, pal.TextMuted, new Rectangle(D(13), D(26), r.Width - D(22), D(20)));
                };
                sound.Click += delegate
                {
                    if (_preview == null) _preview = new SoundFeedback();
                    if (index == 0) _preview.PlayEnable();
                    else if (index == 1) _preview.PlayDisable();
                    else _preview.PlayWarn();
                };
                parent.Controls.Add(sound);
            }
        }

        private string GuideText()
        {
            StringBuilder text = new StringBuilder(UiText.HelpTitle);
            string[] headings = { UiText.HelpInfoTitle + "  " + UiText.HelpInfoHint,
                UiText.HelpSecMain + "  " + UiText.HelpMainHint, UiText.HelpSecSub + "  " + UiText.HelpSubHint, UiText.HelpSecSound };
            string[][,] sections = { _info, _primary, _secondary, _sounds };
            for (int i = 0; i < sections.Length; i++)
            {
                text.AppendLine().AppendLine().AppendLine(headings[i]);
                string[,] rows = sections[i];
                for (int row = 0; row < rows.GetLength(0); row++)
                {
                    for (int col = 0; col < rows.GetLength(1); col++)
                    {
                        if (col != 0) text.Append('\t');
                        text.Append(rows[row, col]);
                    }
                    text.AppendLine();
                }
            }
            return text.AppendLine().Append(UiText.HelpAuthorBtn).Append("  ").Append(UiText.HelpInfoProjectUrl).Append("  ").Append(UiText.HelpRefLabel).ToString();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape || keyData == Keys.Enter) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(_pal.BorderStrong))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_preview != null) _preview.Dispose();
                _tips.Dispose();
                _copyMenu.Dispose();
                foreach (Font f in new Font[] { _body, _bold, _title, _header, _small, _key, _link })
                    if (f != null) f.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
