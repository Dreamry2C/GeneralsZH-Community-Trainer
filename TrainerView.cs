using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ZhCommunityTrainer
{
    // Fixed design coordinates are shared with MainForm's proportional window resizing.
    internal sealed partial class MainForm
    {
        private EdgePanel _options, _dashboard;
        private Bitmap _bannerArt;
        private ActionControl _aobButton, _restoreButton, _themeButton;
        private readonly List<ActionControl> _singleActions = new List<ActionControl>();
        private readonly ToolTip _tips = new ToolTip { InitialDelay = 450, ReshowDelay = 120, AutoPopDelay = 10000 };
        private readonly List<Font> _viewFonts = new List<Font>();
        private Font _heading, _strong, _body, _caption, _mono, _number;
        private string _aobSummary;
        private AobCompatLevel _aobLevel;
        private int _lastTracked = -1;

        private static string LabelFor(string zh, string en)
        {
#if LANG_EN
            return en;
#else
            return zh;
#endif
        }

        private Font NewFont(float size, bool bold = false, string family = UiText.UiFontName)
        {
            Font font = new Font(family, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            _viewFonts.Add(font);
            return font;
        }

        private static void Print(Graphics g, string text, Font font, Color color, int x, int y, int width, int height,
                                  StringAlignment align = StringAlignment.Near)
        {
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.Alignment = align;
                format.LineAlignment = StringAlignment.Center;
                format.FormatFlags = StringFormatFlags.NoWrap;
                format.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(text, font, brush, new RectangleF(x,y,width,height), format);
            }
        }

        private static void Rule(Graphics g, Color color, int x1, int y1, int x2, int y2)
        {
            using (Pen pen = new Pen(color)) g.DrawLine(pen, x1, y1, x2, y2);
        }

        private EdgePanel Strip(int y, int height, Action<Graphics, ThemePalette, Rectangle> paint, int inset = 1)
        {
            int width = ClientSize.Width - 2 * inset;
            EdgePanel bar = new EdgePanel { Bounds = new Rectangle(inset,y,width,height) };
            bar.Paint += delegate(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                GraphicsState state = g.Save();
                g.ScaleTransform(bar.Width / (float)width, bar.Height / (float)height);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                paint(g, _pal, new Rectangle(0,0,width,height));
                g.Restore(state);
            };
            Controls.Add(bar);
            return bar;
        }

        private ActionControl Button(Control parent, Rectangle bounds, string label,
            Action<Graphics, ThemePalette, Rectangle, bool, bool> paint, Action click, string tip = null)
        {
            ActionControl button = new ActionControl
            {
                Bounds = bounds, AccessibleName = label, AccessibleRole = AccessibleRole.PushButton,
                PaintHandler = paint, TabStop = true
            };
            button.Click += delegate { click(); };
            if (!string.IsNullOrEmpty(tip)) _tips.SetToolTip(button, tip);
            parent.Controls.Add(button);
            return button;
        }

        private void BuildUi()
        {
            _heading = NewFont(16, true);
            _strong = NewFont(14, true);
            _body = NewFont(13);
            _caption = NewFont(12);
            _mono = NewFont(13, false, "Consolas");
            _number = NewFont(18, true, "Bahnschrift");
            BuildTitle();
            _bannerArt = TrainerBanner.Render(970,116);
            _dashboard = Strip(61,116,PaintDashboard,15);
            _dashboard.AccessibleName = LabelFor("局内资源","Match resources");
            _dashboard.TabStop = false;
            _dashboard.MouseDown += BeginWindowDrag;
            _statusCard = Strip(189,62,PaintStatus,15);
            BuildUnits();
            BuildResources();
            BuildToggles();
            BuildFooter();
            UpdateActionAvailability();
        }

        private void UpdateActionAvailability()
        {
            bool interactive = _attached && _backend.IsInInteractiveMatch();
            bool liveUnit = interactive && (_backend.CanUseResources ? _inMatch : true);
            bool liveGen = interactive && _inMatch;
            _cardUnit.Enabled = liveUnit && _backend.CanUseUnits;
            _cardGen.Enabled = liveGen && _backend.CanUseResources;
            _cardGlobal.Enabled = _attached && _backend.HasAnyGlobalSwitch;
            _segScope.Enabled = _attached && _backend.CanUseScope;
            _rowFastBuild.Enabled = _attached && _backend.CanFastBuild;
            _rowInfAmmo.Enabled = _attached && _backend.CanAmmoPatch;
            _rowFastProd.Enabled = _attached && _backend.CanProductionPatch;
            _rowRevealMap.Enabled = _attached && _backend.CanRevealMap;
            _rowRevealStealth.Enabled = _attached && _backend.CanRevealStealth;
            _restoreButton.Enabled = _attached && _backend.HasAnyFeature;
            foreach (ActionControl action in _singleActions)
                action.Enabled = (action.Parent == _cardUnit ? _cardUnit.Enabled : _cardGen.Enabled) && _chkSubHotkeys.Checked;
        }

        private void BuildTitle()
        {
            _titleBar = Strip(1,48,delegate(Graphics g, ThemePalette p, Rectangle r)
            {
                TrainerGlyph.Draw(g, "brand", p.AccentAmber, 18,4,40);
                string title = LabelFor("绝命时刻","Zero Hour");
                Print(g,title,_heading,p.Text,68,0,110,48);
                int divider = 82 + (int)Math.Ceiling(g.MeasureString(title, _heading).Width);
                Rule(g,p.BorderStrong,divider,15,divider,33);
                Print(g,LabelFor("社区版修改器","Community Trainer"),_body,p.TextMuted,divider+15,0,235,48);
                Rule(g,p.BorderStrong,899,15,899,33);
            });
            _titleBar.MouseDown += BeginWindowDrag;
            BuildThemePicker();
            TitleButton(849, "help", UiText.HelpTitle, ShowHelpDialog);
            TitleButton(911, "min", LabelFor("最小化","Minimize"), delegate { WindowState = FormWindowState.Minimized; });
            TitleButton(952, "close", LabelFor("关闭","Close"), Close);
        }

        private readonly ToolStripDropDown _themeMenu = new ToolStripDropDown();
        private static readonly string[] ThemeIcons = { "moon", "sun", "monitor" };

        private void BuildThemePicker()
        {
            _themeButton = Button(_titleBar, new Rectangle(808,7,35,34), LabelFor("切换主题","Change theme"),
                delegate(Graphics g, ThemePalette p, Rectangle r, bool hover, bool pressed)
                {
                    bool open = _themeMenu.Visible;
                    if (hover || open) UiDraw.FillRoundRect(g,p.SurfaceHover,r,6);
                    TrainerGlyph.Draw(g,ThemeIcons[(int)_themeMode],open ? p.AccentAmber : hover ? p.Text : p.TextMuted,
                                      8,pressed ? 9 : 8,18);
                },ToggleThemeMenu);
            _themeButton.AccessibleRole = AccessibleRole.ButtonDropDown;
            _themeButton.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space && e.KeyCode != Keys.Down) return;
                e.SuppressKeyPress = true;
                ToggleThemeMenu();
            };
            _themeMenu.AutoSize = false;
            _themeMenu.LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow;
            _themeMenu.Renderer = new ThemeRenderer(this);
            _themeMenu.ShowItemToolTips = false;
            _themeMenu.AccessibleName = LabelFor("界面主题","Theme");
            _themeMenu.Closed += delegate { _themeButton.Invalidate(); };
            for (int i = 0; i < UiText.ThemeItems.Length; i++)
            {
                ThemeMode mode = (ThemeMode)i;
                ToolStripMenuItem item = new ToolStripMenuItem(UiText.ThemeItems[i])
                {
                    AutoSize = false, DisplayStyle = ToolStripItemDisplayStyle.Text,
                    Padding = Padding.Empty, Margin = Padding.Empty, Tag = mode
                };
                item.Click += delegate { ApplyTheme(mode); };
                _themeMenu.Items.Add(item);
            }
        }

        private void ToggleThemeMenu()
        {
            if (_themeMenu.Visible)
            {
                _themeMenu.Close();
                return;
            }
            float scale = Math.Max(1f, _uiScale);
            int pad = (int)Math.Round(6 * scale);
            int top = (int)Math.Round(31 * scale);
            int width = (int)Math.Round(164 * scale);
            int height = (int)Math.Round(36 * scale);
            _themeMenu.Padding = new Padding(pad,top,pad,pad);
            _themeMenu.Size = new Size(width,top+height*_themeMenu.Items.Count+pad);
            foreach (ToolStripItem item in _themeMenu.Items)
                item.Size = new Size(width-2*pad,height);
            using (GraphicsPath path = UiDraw.CreateRoundRect(_themeMenu.ClientRectangle,(int)(10*scale)))
                _themeMenu.Region = new Region(path);
            _themeMenu.Show(_themeButton,new Point(_themeButton.Width,_themeButton.Height+pad),
                            ToolStripDropDownDirection.BelowLeft);
            _themeButton.Invalidate();
        }

        // Retain the native menu's keyboard navigation, outside-click dismissal and monitor positioning.
        private sealed class ThemeRenderer : ToolStripRenderer
        {
            private readonly MainForm _owner;
            public ThemeRenderer(MainForm owner) { _owner = owner; }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                Graphics g = e.Graphics;
                ThemePalette p = _owner._pal;
                Rectangle r = e.ToolStrip.ClientRectangle;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(p.Surface);
                float s = r.Width / 164f;
                UiDraw.DrawRoundRect(g,p.BorderStrong,r,(int)(10*s),1f);
                GraphicsState saved = g.Save();
                g.ScaleTransform(s,s);
                Print(g,LabelFor("界面主题","Theme"),_owner._caption,p.TextMuted,17,2,134,29);
                g.Restore(saved);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                Graphics g = e.Graphics;
                GraphicsState saved = g.Save();
                g.ScaleTransform(e.Item.Width / 152f,e.Item.Height / 36f);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                ThemePalette p = _owner._pal;
                ThemeMode mode = (ThemeMode)e.Item.Tag;
                bool active = mode == _owner._themeMode;
                Color ink = active ? p.AmberText : p.Text;
                if (active || e.Item.Selected)
                    UiDraw.FillRoundRect(g,active ? p.AmberBg : p.SurfaceHover,new Rectangle(0,1,152,34),6);
                TrainerGlyph.Draw(g,ThemeIcons[(int)mode],ink,11,10,16);
                Print(g,e.Item.Text,_owner._body,ink,36,0,91,36);
                if (active) TrainerGlyph.Draw(g,"tick",ink,125,10,16);
                g.Restore(saved);
            }
        }

        private void TitleButton(int x, string glyph, string label, Action click)
        {
            Button(_titleBar, new Rectangle(x,7,35,34), label,
                delegate(Graphics g, ThemePalette p, Rectangle r, bool hover, bool pressed)
                {
                    if (hover) UiDraw.FillRoundRect(g, glyph == "close" ? p.RedBgHover : p.SurfaceHover, r, 6);
                    Color c = !hover ? p.TextMuted : glyph == "close" ? p.RedText : p.Text;
                    TrainerGlyph.Draw(g, glyph, c, 8, pressed ? 9 : 8, 18);
                },click,label);
        }

        private void PaintStatus(Graphics g, ThemePalette p, Rectangle r)
        {
            UiDraw.FillRoundRect(g,p.Surface,r,11);
            UiDraw.DrawRoundRect(g,p.Border,r,11,1);
            bool original = !_attached && _attachFail == GameTrainerBackend.AttachFailureReason.OriginalExeDetected;
            bool failed = !_attached && _attachFail == GameTrainerBackend.AttachFailureReason.IncompatibleZhExe;
            bool partial = _attached && _aobLevel == AobCompatLevel.Partial;
            Color color = original || failed ? p.RedText : !_attached || partial ? p.AmberText : p.GreenText;
            Color hintColor = original || failed ? p.RedText : partial ? p.AmberText : p.Text;
            string state, hint;
            string exe = original ? (string.IsNullOrEmpty(_detectedExeName) ? "Generals.exe" : _detectedExeName) : "generalszh.exe";
            if (original)
            {
                state = LabelFor("原版不受支持", "Original unsupported");
                hint = UiText.HintOrigExe;
            }
            else if (failed)
            {
                bool mismatch = _backend.LastScan != null && _backend.LastScan.ResolvedCount == 0;
                state = mismatch ? LabelFor("版本不兼容", "Incompatible build") : LabelFor("未能附加", "Attach failed");
                hint = mismatch ? LabelFor("特征码全部未通过，当前版本不受支持，点击右下角 AOB 查看详情。",
                                            "No signatures matched. This build is unsupported. Click AOB below for details.") :
                    LabelFor("未能附加到社区版，点击右下角 AOB 查看检查结果。", "Unable to attach. Click AOB below to check the results.");
            }
            else if (!_attached)
            {
                state = LabelFor("等待游戏启动", "Waiting for game");
                hint = UiText.HintWaiting;
            }
            else if (partial)
            {
                SignatureSet scan = _backend.LastScan;
                bool aobPartial = scan != null && !scan.IsReady;
                state = aobPartial ? LabelFor("部分兼容", "Partial match") : LabelFor("部分功能受限", "Limited mode");
                hint = aobPartial
                    ? string.Format(LabelFor("已匹配 {0}/{1} 项特征码，未兼容功能已置灰；点击右下角 AOB 查看详情。",
                                             "{0}/{1} signatures matched. Unsupported features disabled; click AOB for details."),
                                             scan.ResolvedCount, (int)SignatureId.Count)
                    : LabelFor("部分功能初始化受限并已置灰，点击右下角 AOB 查看详情。",
                               "Some features failed to initialize and were disabled. Click AOB for details.");
            }
            else
            {
                state = _inMatch ? LabelFor("局内就绪", "In match") : LabelFor("游戏主菜单", "Main menu");
                hint = _inMatch ? UiText.HintAttachedMatch : UiText.HintAttachedMenu;
            }
            using (SolidBrush glow = new SolidBrush(Color.FromArgb(34,color))) g.FillEllipse(glow,20,23,18,18);
            using (SolidBrush dot = new SolidBrush(color)) g.FillEllipse(dot,25,28,8,8);
            Print(g,state,_strong,color,48,9,157,23);
            Print(g,exe,_mono,p.TextMuted,48,33,157,21);
            Rule(g,p.BorderStrong,211,14,211,48);
            string glyph = _attached && _inMatch && !partial ? "check" : "info";
            TrainerGlyph.Draw(g,glyph,color,232,(r.Height-19)/2,19);
            Print(g,hint,_body,hintColor,261,0,692,r.Height);
        }

        private void PaintDashboard(Graphics g, ThemePalette p, Rectangle r)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(_bannerArt, r);
            UiDraw.DrawRoundRect(g,Color.FromArgb(64,184,174,145),r,12,1);
            bool live = _attached && _inMatch;
            bool locked = live && _backend.LockEnergy;
            long net = (long)_liveProd - _liveCons;
            Gauge(g,562,10,"cash",Color.FromArgb(103,215,165),UiText.PillMoneyLabel,live?_liveMoney.ToString("N0"):null);
            Gauge(g,765,10,"power",Color.FromArgb(255,190,82),
                locked ? LabelFor("电力已锁定","Power locked") : LabelFor("净电力","Net power"),
                !live?null:locked?"+9999":net.ToString("+0;-0;0"),!locked && live && net<0);
            Gauge(g,562,62,"rank",Color.FromArgb(255,190,82),UiText.PillRankLabel,live?"":null);
            Gauge(g,765,62,"points",Color.FromArgb(123,188,255),LabelFor("将军点数","General points"),live?_livePts.ToString():null);
        }

        private void Gauge(Graphics g, int x, int y, string glyph, Color accent, string label, string value, bool warning=false)
        {
            Rectangle tile = new Rectangle(x,y,193,44);
            using (GraphicsPath path = UiDraw.CreateRoundRect(tile,9))
            using (LinearGradientBrush background = new LinearGradientBrush(tile,
                Color.FromArgb(222,41,44,48),Color.FromArgb(228,30,33,37),18f))
                g.FillPath(background,path);
            UiDraw.DrawRoundRect(g,Color.FromArgb(42,212,218,224),tile,9,1);
            if (warning) accent = Color.FromArgb(255,131,124);
            UiDraw.FillRoundRect(g,Color.FromArgb(26,accent),new Rectangle(x+9,y+7,30,30),8);
            TrainerGlyph.Draw(g,glyph,accent,x+14,y+12,20);
            Print(g,label,_caption,Color.FromArgb(182,188,198),x+50,y+2,136,18);
            if (value == null)
                Print(g,"—",_strong,Color.FromArgb(143,151,162),x+50,y+19,133,22);
            else if (glyph=="rank")
            {
                for (int i=0;i<5;i++)
                    TrainerGlyph.Draw(g,"star",i<_liveRank ? accent : Color.FromArgb(79,85,94),x+49+i*20,y+21,17);
            }
            else
                Print(g,value,value.Length>11?_strong:_number,warning?accent:Color.FromArgb(246,247,249),x+50,y+18,136,24);
        }

        private SurfaceBox Card(Rectangle bounds, string glyph, string heading)
        {
            SurfaceBox card = new SurfaceBox { Bounds=bounds, CornerRadius=11, AccessibleName=heading };
            card.PaintOverlay = delegate(Graphics g, ThemePalette p, Rectangle r)
            {
                TrainerGlyph.Draw(g,glyph,p.AccentAmber,16,15,20);
                Print(g,heading,_heading,p.Text,45,9,r.Width-65,31);
            };
            Controls.Add(card);
            return card;
        }

        private void Key(Graphics g, ThemePalette p, int right, int top, string key, Color tint, int width)
        {
            Rectangle r = new Rectangle(right-width,top,width,21);
            UiDraw.FillRoundRect(g,p.KeyBg,r,5);
            UiDraw.DrawRoundRect(g,tint == p.TextMuted ? p.KeyBorder : Color.FromArgb(98,tint),r,5,1);
            Print(g,key,_mono,tint == p.TextMuted ? p.Text : tint,r.X,r.Y,width,21,StringAlignment.Center);
        }

        private void Hero(SurfaceBox card, Rectangle rect, string key, string label, string details, Action click)
        {
            Button(card,rect,key+" "+label,delegate(Graphics g, ThemePalette p, Rectangle r, bool hover, bool pressed)
            {
                bool general=key=="F5", boost=key=="F1";
                Color tint = general ? p.GoldText : boost ? p.BlueText : p.RedText;
                Color border = general ? p.AmberBorder : boost ? p.BlueBorder : p.RedBorder;
                Color bg = general ? p.AmberBg : boost ? p.BlueBg : p.RedBg;
                using (GraphicsPath clip=UiDraw.CreateRoundRect(r,8))
                using (LinearGradientBrush gradient=new LinearGradientBrush(r,bg,p.Surface,15f))
                {
                    g.FillPath(gradient,clip);
                    if (general)
                    {
                        GraphicsState saved=g.Save();
                        g.SetClip(clip,CombineMode.Intersect);
                        for (int i=0;i<14;i++)
                        {
                            using (Pen hatch=new Pen(Color.FromArgb(2+i*2,tint),3))
                                g.DrawLine(hatch, r.Right-150+i*12,r.Height,r.Right-116+i*12,0);
                        }
                        g.Restore(saved);
                    }
                    if (hover) UiDraw.FillRoundRect(g,Color.FromArgb(pressed ? 37 : 17,tint),r,8);
                }
                UiDraw.DrawRoundRect(g,hover?tint:border,r,8,1);
                int iconSize = general ? 36 : 31;
                TrainerGlyph.Draw(g,key,tint,14,(r.Height-iconSize)/2,iconSize);
                int tx=general?63:55;
                Print(g,label,_heading,tint,tx,r.Height/2-22,r.Width-tx-47,25);
                Print(g,details,_caption,p.TextMuted,tx,r.Height/2+3,r.Width-tx-(general?49:5),20);
                Key(g,p,r.Width-12,general?(r.Height-21)/2:11,key,tint,29);
            },click,details);
        }

        private ActionControl Single(Control card, Rectangle rect, string key, string icon, string title, Action click)
        {
            bool power = key=="'";
            ActionControl action = Button(card,rect,key+" "+title,delegate(Graphics g, ThemePalette p, Rectangle r, bool hover, bool pressed)
            {
                UiDraw.FillRoundRect(g,pressed?p.KeyBg:hover?p.SurfaceHover:p.Surface2,r,7);
                UiDraw.DrawRoundRect(g,hover?p.BorderStrong:p.Border,r,7,1);
                TrainerGlyph.Draw(g,icon,p.TextMuted,12,(r.Height-18)/2,18);
                int edge=r.Width-(power?56:12);
                Print(g,title,_body,p.Text,39,0,edge-66,r.Height);
                Key(g,p,edge,(r.Height-21)/2,key,p.TextMuted,23);
                if (power) UiDraw.DrawSwitch(g,p,new Rectangle(r.Width-44,(r.Height-18)/2,32,18),_backend.LockEnergy);
            },click);
            _singleActions.Add(action);
            return action;
        }

        private void BuildUnits()
        {
            _cardUnit=Card(new Rectangle(15,264,541,188),"target",UiText.CardUnitTitle);
            _btnClearTracked=Button(_cardUnit,new Rectangle(212,9,313,31),LabelFor("清空追踪","Clear tracking"),
                delegate(Graphics g, ThemePalette p, Rectangle r, bool hover, bool pressed)
                {
                    string left=_inMatch ? string.Format(LabelFor("已选 {0} 个单位","Selected {0}"),_liveSel) : UiText.CardUnitSub;
                    Print(g,left,_caption,p.TextMuted,0,0,178,31,StringAlignment.Far);
                    Rule(g,p.BorderStrong,190,9,190,22);
                    int total=_backend.InvincibleCount+_backend.AmmoTrackedCount;
                    Color ink=hover?p.Text:p.TextMuted;
                    Print(g,string.Format(UiText.BtnClearTrackedFmt,total),_caption,ink,195,0,95,31,StringAlignment.Far);
                    TrainerGlyph.Draw(g,"tracking",ink,297,8,15);
                },delegate
                {
                    if (!_backend.IsAttached) { SetMessage(UiText.MsgNeedAttach,true);_sound.PlayWarn();return; }
                    _backend.ClearTrackedObjects();
                    SetMessage(UiText.MsgClearedTracked,false);
                    _sound.PlayDisable();
                    _btnClearTracked.Invalidate();
                },LabelFor("清空追踪列表","Clear tracked units"));
            Hero(_cardUnit,new Rectangle(16,49,249,70),"F1",UiText.F1Title,UiText.F1Sub,TriggerF1);
            Hero(_cardUnit,new Rectangle(276,49,249,70),"F2",UiText.F2Title,UiText.F2Sub,TriggerF2);
            Single(_cardUnit,new Rectangle(16,130,163,41),"[","health",UiText.ChipGodMode,
                delegate { TriggerSingleUnit(true,false,false,"[",UiText.ChipGodMode); });
            Single(_cardUnit,new Rectangle(189,130,163,41),"\\","ammo",UiText.ChipInfAmmo,
                delegate { TriggerSingleUnit(false,true,false,"\\",UiText.ChipInfAmmo); });
            Single(_cardUnit,new Rectangle(362,130,163,41),"P","up",UiText.ChipFastRank,
                delegate { TriggerSingleUnit(false,false,true,"P",UiText.ChipFastRankDesc); });
        }

        private void BuildResources()
        {
            _cardGen=Card(new Rectangle(15,466,541,226),"rank",UiText.CardGenTitle);
            Hero(_cardGen,new Rectangle(16,48,509,62),"F5",UiText.F5Title,string.Join("  ·  ",UiText.GenComboTags),TriggerF5);
            Single(_cardGen,new Rectangle(16,120,249,40),";","cash",UiText.BtnAddMoneyTitle,TriggerAddMoney);
            Single(_cardGen,new Rectangle(276,120,249,40),",","star",UiText.BtnFiveStarTitle,TriggerFiveStar);
            _btnInfPowerRow=Single(_cardGen,new Rectangle(16,169,249,40),"'","power",UiText.BtnInfPowerTitle,ToggleLockEnergy);
            Single(_cardGen,new Rectangle(276,169,249,40),".","points",UiText.BtnGenPtsTitle,TriggerGeneralPoints);
        }

        private void BuildToggles()
        {
            _cardGlobal=Card(new Rectangle(570,264,415,428),"switches",UiText.CardGlobalTitle);
            _cardGlobal.PaintOverlay += delegate(Graphics g, ThemePalette p, Rectangle r)
            {
                int count=(_backend.FastBuildEnabled?1:0)+(_backend.AmmoPatchEnabled?1:0)+
                    (_backend.ProductionPatchEnabled?1:0)+(_backend.RevealMapEnabled?1:0)+(_backend.RevealStealthEnabled?1:0);
                Print(g,LabelFor("已开启  ","Active  ")+count+" / 5",_caption,count>0?p.GoldText:p.TextMuted,270,10,128,29,StringAlignment.Far);
                Rectangle box=new Rectangle(16,48,383,47);
                UiDraw.FillRoundRect(g,p.WinBg,box,8);
                UiDraw.DrawRoundRect(g,p.Border,box,8,1);
                Print(g,UiText.ScopeLabel,_body,p.Text,30,48,70,47);
                Key(g,p,161,61,"Shift+M",p.TextMuted,67);
                if (!_segScope.Enabled) UiDraw.DimDisabled(g,p.WinBg,new Rectangle(22,53,196,36));
            };
            _segScope=new SegmentedControl
            {
                Bounds=new Rectangle(249,56,141,31),Items=UiText.ScopeItems,SelectedIndex=0,Font=_body,
                AccessibleName=UiText.ScopeLabel
            };
            _segScope.SelectedIndexChanged+=delegate
            {
                bool self=_segScope.SelectedIndex==0;
                _backend.SelfOnlyScope=self;
                SetMessage(self?UiText.ScopeSelfMsg:UiText.ScopeAllMsg,false);
                _sound.PlayEnable();
            };
            _cardGlobal.Controls.Add(_segScope);
            _tips.SetToolTip(_segScope,LabelFor("只影响建筑秒建、弹药不减、快速出兵与研发。全局包含电脑玩家。","Only affects build, ammo and production. All includes AI."));
            _rowFastBuild=ToggleRow(0,"build","F3",UiText.RowF3Title,UiText.RowF3Sub,
                delegate {return _backend.FastBuildEnabled;},ToggleFastBuild);
            _rowInfAmmo=ToggleRow(1,"ammo","F4",UiText.RowF4Title,UiText.RowF4Sub,
                delegate {return _backend.AmmoPatchEnabled;},ToggleAmmoPatch);
            _rowFastProd=ToggleRow(2,"produce","Shift+F",UiText.RowProdTitle,UiText.RowProdSub,
                delegate {return _backend.ProductionPatchEnabled;},ToggleProductionPatch);
            _tips.SetToolTip(_rowFastProd,LabelFor("Shift+F 开启，Shift+S 恢复正常速度","Shift+F enables, Shift+S restores normal speed"));
            _rowRevealMap=ToggleRow(3,"fog","F6",UiText.RowF6Title,UiText.RowF6Sub,
                delegate {return _backend.RevealMapEnabled;},ToggleRevealMap);
            _rowRevealStealth=ToggleRow(4,"stealth","F7",UiText.RowF7Title,UiText.RowF7Sub,
                delegate {return _backend.RevealStealthEnabled;},ToggleRevealStealth);
        }

        private ActionControl ToggleRow(int index, string icon, string key, string title, string details, Func<bool> read, Action click)
        {
            return Button(_cardGlobal,new Rectangle(16,100+index*63,383,63),title,
                delegate(Graphics g, ThemePalette p, Rectangle r, bool hover, bool pressed)
                {
                    bool on=read(), production=icon=="produce";
                    if (hover) UiDraw.FillRoundRect(g,pressed?p.SegBg:p.SurfaceHover,new Rectangle(0,2,r.Width,59),7);
                    if (index<4) Rule(g,p.Border,5,62,r.Width-5,62);
                    TrainerGlyph.Draw(g,icon,on?p.AccentAmber:p.TextMuted,6,20,22);
                    Print(g,title,_strong,p.Text,42,10,211,23);
                    Print(g,details,_caption,p.TextMuted,42,33,production?206:247,20);
                    Key(g,p,326,21,production && on?"Shift+S":key,p.TextMuted,production?67:29);
                    UiDraw.DrawSwitch(g,p,new Rectangle(339,21,37,21),on);
                },click);
        }

        private void BuildFooter()
        {
            _options=Strip(707,56,delegate(Graphics g, ThemePalette p, Rectangle r)
            {
                Rule(g,p.Border,0,0,r.Width,0);
                Rule(g,p.BorderStrong,180,20,180,36);
                TrainerGlyph.Draw(g,"info",p.TextDim,393,20,16);
                Print(g,UiText.OfflineNotice,_caption,p.TextMuted,417,0,411,56);
            });
            _chkSubHotkeys=new CustomCheck
            {
                Bounds=new Rectangle(16,10,151,36),Name="keyboard",Text=LabelFor("单键热键","Single keys"),
                Font=_body,Checked=true
            };
            _chkSubHotkeys.CheckedChanged+=delegate
            {
                bool on=_chkSubHotkeys.Checked;
                SetMessage(on?UiText.ChkSubHotkeysOn:UiText.ChkSubHotkeysOff,false);
                UpdateActionAvailability();
                if (on) _sound.PlayEnable(); else _sound.PlayDisable();
            };
            _tips.SetToolTip(_chkSubHotkeys,UiText.ChkSubHotkeys);
            _options.Controls.Add(_chkSubHotkeys);
            _chkSoundFeedback=new CustomCheck
            {
                Bounds=new Rectangle(190,10,152,36),Name="sound",Text=UiText.ChkSound,Font=_body,Checked=true
            };
            _chkSoundFeedback.CheckedChanged+=delegate
            {
                _sound.Enabled=_chkSoundFeedback.Checked;
                SetMessage(_sound.Enabled?UiText.ChkSoundOn:UiText.ChkSoundOff,false);
                if (_sound.Enabled) _sound.PlayEnable();
            };
            _options.Controls.Add(_chkSoundFeedback);
            _restoreButton=Button(_options,new Rectangle(837,10,142,36),UiText.BtnRestoreAll,
                delegate(Graphics g, ThemePalette p, Rectangle r, bool hover, bool pressed)
                {
                    UiDraw.FillRoundRect(g,hover?p.RedBgHover:p.RedBg,r,7);
                    UiDraw.DrawRoundRect(g,hover?p.RedText:p.RedBorder,r,7,1);
                    TrainerGlyph.Draw(g,"reset",p.RedText,21,10,16);
                    Print(g,UiText.BtnRestoreAll,_body,p.RedText,38,0,90,36,StringAlignment.Center);
                },delegate
                {
                    if (!_backend.IsAttached) { SetMessage(UiText.MsgRestoreNeedAttach,true);_sound.PlayWarn();return; }
                    _backend.RestoreAll(false);
                    RefreshSwitches();
                    SetMessage(UiText.MsgRestoredAll,false);
                    _sound.PlayDisable();
                },LabelFor("关闭持续效果，保留已获得的资源和军衔。","Restore active effects without removing resources or rank."));

            // The last action and the live attach state are independent; polling never clears a message.
            _bottomBar=Strip(763,34,delegate(Graphics g, ThemePalette p, Rectangle r)
            {
                Rule(g,p.Border,0,0,r.Width,0);
                Color c=_footerIsWarn?p.AmberText:p.TextMuted;
                bool initial=_footerMsg==UiText.DefaultFooterMsg;
                TrainerGlyph.Draw(g,_footerIsWarn||initial?"info":"check",_footerIsWarn||initial?c:p.GreenText,20,9,15);
                Print(g,_footerMsg,_caption,c,43,0,656,34);
            });
            _aobSummary=AobDetailsForm.Summary(_backend);
            _aobLevel=AobDetailsForm.GetLevel(_backend);
            _aobButton=Button(_bottomBar,new Rectangle(708,3,278,28),LabelFor("AOB 兼容性检查","AOB compatibility checks"),
                delegate(Graphics g, ThemePalette p, Rectangle r, bool hover, bool pressed)
                {
                    if (hover) UiDraw.FillRoundRect(g,p.SurfaceHover,r,6);
                    Color c=_aobLevel==AobCompatLevel.Incompatible?p.RedText:
                        _aobLevel==AobCompatLevel.Partial?p.AmberText:
                        _aobLevel==AobCompatLevel.Ready?p.GreenText:p.TextMuted;
                    Color ink=hover && c==p.TextMuted?p.Text:c;
                    Print(g,Application.ProductVersion,_caption,p.TextDim,0,0,89,r.Height,StringAlignment.Far);
                    Rule(g,p.BorderStrong,100,8,100,20);
                    Print(g,_aobSummary,_caption,ink,108,0,146,r.Height,StringAlignment.Far);
                    TrainerGlyph.Draw(g,"chevron",ink,258,7,14);
                },delegate
                {
                    using (AobDetailsForm dlg=new AobDetailsForm(_pal,_backend)) dlg.ShowDialog(this);
                },LabelFor(string.Format("查看 {0} 项特征码的匹配结果及关联功能", (int)SignatureId.Count),
                           string.Format("Inspect each of the {0} compatibility checks", (int)SignatureId.Count)));
        }

        public void ApplyTheme(ThemeMode mode)
        {
            _themeMode=mode;
            _pal=ThemePalette.Create(mode);
            _themeMenu.BackColor = _pal.Surface;
            foreach (ToolStripMenuItem item in _themeMenu.Items)
                item.Checked = (ThemeMode)item.Tag == mode;
            _tips.SetToolTip(_themeButton,LabelFor("界面主题 · ","Theme · ")+UiText.ThemeItems[(int)mode]);
            _themeMenu.Invalidate(true);
            BackColor=_pal.WinBg;
            _titleBar.BackColor=_options.BackColor=_pal.Titlebar;
            _dashboard.BackColor=_statusCard.BackColor=_pal.WinBg;
            _bottomBar.BackColor=_pal.WinBg;
            AssignPaletteRecursive(this,_pal);
            Invalidate(true);
        }
    }
}
