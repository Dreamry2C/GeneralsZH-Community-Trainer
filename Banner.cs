using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ZhCommunityTrainer
{
    internal static class TrainerBanner
    {
        private static readonly Color Gold = Color.FromArgb(255, 189, 84);
        private static readonly Color Paper = Color.FromArgb(255, 231, 180);

        // Render once at 2x. The dashboard can refresh without rebuilding the contour paths.
        public static Bitmap Render(int width, int height)
        {
            Bitmap backdrop = new Bitmap(width * 2, height * 2, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(backdrop))
            using (GraphicsPath frame = UiDraw.CreateRoundRect(new Rectangle(0,0,width,height), 12))
            {
                g.ScaleTransform(2, 2);
                g.SetClip(frame);
                g.ScaleTransform(width / 998f, height / 112f);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                DrawField(g);
                GraphicsState state = g.Save();
                g.TranslateTransform(-122,0);
                DrawInsignia(g);
                g.Restore(state);

                // Let the gold lines disappear gradually beneath the four instruments.
                using (LinearGradientBrush shade = new LinearGradientBrush(new Rectangle(330,0,671,112),
                    Color.Transparent, Color.Black, 0f))
                {
                    shade.InterpolationColors = new ColorBlend
                    {
                        Positions = new[] { 0f, .18f, .37f, .60f, 1f },
                        Colors = new[] { Color.FromArgb(0, 20, 22, 25), Color.FromArgb(16, 20, 22, 25),
                            Color.FromArgb(192, 20, 22, 25), Color.FromArgb(239, 20, 22, 25), Color.FromArgb(252, 20, 22, 25) }
                    };
                    g.FillRectangle(shade,331,0,668,112);
                }
                DrawMark(g);
            }
            return backdrop;
        }

        private static void DrawField(Graphics g)
        {
            using (var field = new LinearGradientBrush(new Rectangle(-1, 0, 1000, 112),
                Color.FromArgb(23, 26, 29), Color.FromArgb(37, 30, 23), 0f))
            {
                field.InterpolationColors = new ColorBlend
                {
                    Positions = new[] { 0f, .29f, .56f, .77f, 1f },
                    Colors = new[] { Color.FromArgb(23, 26, 29), Color.FromArgb(26, 28, 30),
                        Color.FromArgb(61, 48, 33), Color.FromArgb(117, 73, 27), Color.FromArgb(31, 30, 30) }
                };
                g.FillRectangle(field, -1, -1, 1000, 114);
            }
            using (var grid = new Pen(Color.FromArgb(18, Paper), .7f))
            using (var cross = new Pen(Color.FromArgb(85, Paper), 1))
            {
                for (int y = 8; y <= 112; y += 32) g.DrawLine(grid, 0, y, 998, y);
                for (int x = 8; x < 998; x += 32)
                {
                    g.DrawLine(grid, x, 0, x, 112);
                    if (x % 96 != 8) continue;
                    for (int y = 8; y <= 112; y += 96)
                    {
                        g.DrawLine(cross, x - 3, y, x + 3, y);
                        g.DrawLine(cross, x, y - 3, x, y + 3);
                    }
                }
            }
            DrawContours(g, 21, 2, 20, 11);
            DrawContours(g, 431, 103, 54, 24);
            using (var fade = new LinearGradientBrush(new Rectangle(-1, 0, 450, 112),
                Color.FromArgb(0, 19, 22, 25), Color.FromArgb(168, 19, 22, 25), 0f))
            {
                fade.SetBlendTriangularShape(.47f);
                g.FillRectangle(fade, 0, 0, 448, 112);
            }
        }

        private static void DrawContours(Graphics g, int cx, int cy, int opacity, int count)
        {
            // Each isoline follows the same relief, with increasingly broad turns.
            var points = new PointF[112];
            using (var pen = new Pen(Color.FromArgb(opacity, Gold)))
            {
                for (int i = 0; i < count; i++)
                {
                    double r = 5 + i * 6;
                    for (int j = 0; j < points.Length; j++)
                    {
                        double t = j * 2 * Math.PI / points.Length;
                        double d = r * (1 + .15 * Math.Sin(4 * t + cx + r * .008)
                            + .08 * Math.Cos(7 * t + 3) + .033 * Math.Sin(12 * t + r * .025));
                        double y = d * Math.Sin(t);
                        points[j] = new PointF((float)(cx + 1.45 * d * Math.Cos(t) - .53 * y),
                            (float)(cy + .77 * y));
                    }
                    pen.Width = i % 5 == 1 ? 1.2f : .62f;
                    g.DrawPolygon(pen, points);
                }
            }
        }

        private static PointF[] Shape(params float[] xy)
        {
            var points = new PointF[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new PointF(xy[2 * i], xy[2 * i + 1]);
            return points;
        }

        private static void DrawInsignia(Graphics g)
        {
            using (var ink = new SolidBrush(Color.FromArgb(175, 18, 21, 24)))
            using (var veil = new SolidBrush(Color.FromArgb(61, 239, 156, 45)))
            using (var line = new Pen(Color.FromArgb(126, Gold), 1))
            using (var gold = new LinearGradientBrush(new PointF(681, -8), new PointF(734, 137),
                Color.FromArgb(255, 200, 98), Color.FromArgb(170, 89, 11)))
            {
                g.FillPolygon(veil, Shape(385, 112, 597, 0, 829, 0, 617, 112));
                g.FillPolygon(ink, Shape(457, 112, 655, 0, 721, 0, 531, 112));
                g.FillPolygon(ink, Shape(461, 0, 536, 0, 716, 112, 630, 112));
                g.FillPolygon(veil, Shape(626, 0, 939, 0, 790, 112, 476, 112));
                g.FillPolygon(ink, Shape(647, 112, 825, 0, 1020, 0, 855, 112));
                g.FillPolygon(ink, Shape(813, 112, 974, 0, 1000, 0, 1000, 112));
                g.FillPolygon(veil, Shape(997, 12, 997, 42, 893, 112, 850, 112));
                for (int i = 0; i < 16; i++) g.DrawLine(line, 557 + 5 * i, 112, 733 + 5 * i, 0);
                g.DrawLine(line, 363, 112, 575, 0);
                g.DrawLine(line, 790, 112, 957, 0);
                g.DrawLine(line, 490, 0, 670, 112);
                g.FillPolygon(gold, Shape(687, -2, 759, -2, 584, 114, 512, 114));
                g.FillPolygon(gold, Shape(777, -2, 797, -2, 622, 114, 602, 114));
                g.FillPolygon(gold, Shape(815, -2, 822, -2, 647, 114, 640, 114));
                g.FillPolygon(veil, Shape(529, 0, 666, 0, 850, 112, 718, 112));
                g.FillPolygon(ink, Shape(575, 0, 615, 0, 797, 112, 757, 112));
                g.DrawLine(line, 565, 0, 747, 112);
                g.DrawLine(line, 624, 0, 806, 112);
            }
        }

        private static void DrawMark(Graphics g)
        {
            // Keep the product mark independent of the game title in the window caption.
            using (var ring = new Pen(Color.FromArgb(88, Gold), 1.2f))
            using (var ticks = new Pen(Color.FromArgb(120, Gold), 1.5f))
            {
                for (int i = 0; i < 4; i++)
                {
                    g.DrawArc(ring, 34, 15, 82, 82, 14 + 90 * i, 62);
                }
                g.DrawLine(ticks, 75, 11, 75, 18);
                g.DrawLine(ticks, 75, 94, 75, 101);
            }
            TrainerGlyph.Draw(g, "brand", Gold, 28, 9, 94);
            using (var family = new FontFamily("Arial"))
            {
                DrawWord(g, family, "COMMUNITY", new RectangleF(144, 27, 158, 12), 5f, Gold);
                DrawWord(g, family, "TRAINER", new RectangleF(143, 48, 218, 37), 4.4f, Color.FromArgb(249, 248, 242));
            }
            using (var bar = new SolidBrush(Gold))
            {
                for (int i = 0; i < 3; i++)
                {
                    int x = 323 + 13 * i;
                    g.FillPolygon(bar, Shape(x, 39, x + 7, 27, x + 14, 27, x + 7, 39));
                }
            }
        }

        private static void DrawWord(Graphics g, FontFamily family, string text, RectangleF bounds, float spacing, Color color)
        {
            using (var word = new GraphicsPath())
            using (var format = StringFormat.GenericTypographic)
            using (var brush = new SolidBrush(color))
            {
                float cursor = 0;
                foreach (char letter in text)
                {
                    using (var glyph = new GraphicsPath())
                    {
                        glyph.AddString(letter.ToString(), family, (int)FontStyle.Bold, bounds.Height * 1.4f, Point.Empty, format);
                        RectangleF ink = glyph.GetBounds();
                        using (var offset = new Matrix(1, 0, 0, 1, cursor - ink.X, 0))
                            glyph.Transform(offset);
                        word.AddPath(glyph, false);
                        cursor += ink.Width + spacing;
                    }
                }
                RectangleF source = word.GetBounds();
                float sx = bounds.Width / source.Width;
                float sy = bounds.Height / source.Height;
                using (var fit = new Matrix(sx, 0, 0, sy, bounds.X - source.X * sx, bounds.Y - source.Y * sy))
                    word.Transform(fit);
                g.FillPath(brush, word);
            }
        }
    }
}
