using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ZhCommunityTrainer
{
    // The icons share a 24-unit grid so every stroke scales with the window.
    internal static class TrainerGlyph
    {
        private static PointF[] Points(params float[] values)
        {
            PointF[] result = new PointF[values.Length / 2];
            for (int i = 0; i < result.Length; i++) result[i] = new PointF(values[2 * i], values[2 * i + 1]);
            return result;
        }

        private static void Star(Graphics g, Brush brush, float x, float y, float size)
        {
            PointF[] points = new PointF[10];
            for (int i = 0; i < points.Length; i++)
            {
                double angle = i * Math.PI / 5;
                float r = i % 2 == 0 ? size : size * .49f;
                points[i] = new PointF(x + r * (float)Math.Sin(angle), y - r * (float)Math.Cos(angle));
            }
            g.FillPolygon(brush, points);
        }

        public static void Draw(Graphics g, string name, Color color, int x, int y, int size)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(size / 24f, size / 24f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(color, 1.7f))
            using (SolidBrush b = new SolidBrush(color))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                switch (name)
                {
                    case "brand":
                        Star(g,b,12,12,7.4f);
                        for (int i = 0; i < 2; i++)
                        {
                            g.FillPolygon(b,Points(0,7,8,7,7,8.8f,1.7f,8.8f));
                            g.FillPolygon(b,Points(2.1f,10,4.4f,10,6.3f,11.8f,3.6f,11.8f));
                            g.FillPolygon(b,Points(4.5f,13,7.4f,13,7,14.6f,6,14.6f));
                            g.TranslateTransform(24,0); g.ScaleTransform(-1,1);
                        }
                        break;
                    case "info": case "help":
                        g.DrawEllipse(p,2,2,20,20);
                        if (name == "help")
                        {
                            g.DrawBezier(p,9,9,9,5,16,5,15,9.4f);
                            g.DrawBezier(p,15,9.4f,14.6f,11.6f,12,11,12,13.5f);
                            g.FillEllipse(b,10.8f,15.5f,2.4f,2.4f);
                        }
                        else { g.FillEllipse(b,10.8f,6.2f,2.4f,2.4f); g.DrawLine(p,12,11,12,17); }
                        break;
                    case "moon":
                        g.DrawBezier(p,21,13,19,24,3,24,3,12);
                        g.DrawBezier(p,3,12,3,7,6,3.5f,11,3);
                        g.DrawBezier(p,11,3,9,9,15,15,21,13);break;
                    case "sun":
                        g.DrawEllipse(p,8,8,8,8);
                        for (int i=0; i<8; i++)
                        {
                            double angle = i * Math.PI / 4;
                            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
                            g.DrawLine(p,12+dx*7,12+dy*7,12+dx*10,12+dy*10);
                        }
                        break;
                    case "monitor":
                        using (GraphicsPath path = UiDraw.CreateRoundRect(new Rectangle(2,3,20,14),2)) g.DrawPath(p,path);
                        g.DrawLine(p,12,17,12,21);g.DrawLine(p,8,21,16,21);break;
                    case "tick": g.DrawLines(p,Points(4,12,9.5f,17.5f,20,6.5f));break;
                    case "min": g.DrawLine(p,5,12,19,12); break;
                    case "close": g.DrawLine(p,5,5,19,19); g.DrawLine(p,5,19,19,5); break;
                    case "target":
                        for (int i = 0; i < 4; i++)
                        {
                            g.DrawLines(p, Points(3,8,3,3,8,3));
                            g.TranslateTransform(24,0); g.RotateTransform(90);
                        }
                        g.DrawEllipse(p,7.5f,7.5f,9,9); g.FillEllipse(b,10.7f,10.7f,2.6f,2.6f);
                        break;
                    case "tracking":
                        g.DrawLines(p,Points(5,6,6,20,18,20,19,6)); g.DrawLine(p,3,6,21,6);
                        g.DrawLines(p,Points(9,6,9,3,15,3,15,6));
                        g.DrawLine(p,10,10,10,16);g.DrawLine(p,14,10,14,16);break;
                    case "F1": case "F2":
                        p.Width=1.55f;
                        g.DrawLines(p,Points(3.5f,12,3.5f,5.5f,12,2,20.5f,5.5f,20.5f,12));
                        g.DrawBezier(p,20.5f,12,20.5f,17,16,20,12,22);
                        g.DrawBezier(p,12,22,8,20,3.5f,17,3.5f,12);
                        g.DrawLine(p,8.7f,11.5f,15.3f,11.5f);
                        if(name=="F1") g.DrawLine(p,12,8.2f,12,14.8f); break;
                    case "health":
                        g.DrawBezier(p,12,7,5,-1,-2,8,4,14);
                        g.DrawLines(p,Points(4,14,12,21,20,14));
                        g.DrawBezier(p,20,14,26,8,19,-1,12,7);
                        g.DrawLine(p,9,12,15,12);g.DrawLine(p,12,9,12,15);break;
                    case "ammo":
                        for (int i = 0; i < 2; i++)
                        {
                            g.DrawPolygon(p,Points(3,21,3,9,4.5f,5,6.5f,2,8.5f,5,10,9,10,21));
                            g.DrawLine(p,3,9,10,9);g.DrawLine(p,3,17,10,17);
                            g.TranslateTransform(11,0);
                        }
                        break;
                    case "up": g.DrawLines(p,Points(5,12,12,5,19,12));g.DrawLines(p,Points(5,19,12,12,19,19));break;
                    case "rank":
                        g.DrawPolygon(p,Points(5,3,19,3,19,16,12,21,5,16));
                        Star(g,b,12,10.5f,5.3f);break;
                    case "star": Star(g,b,12,12,11);break;
                    case "F5":
                        Star(g,b,12,6,5);
                        g.FillPolygon(b,Points(2,8,12,13,22,8,22,11.5f,12,16.5f,2,11.5f));
                        g.FillPolygon(b,Points(2,13.5f,12,18.5f,22,13.5f,22,17,12,22,2,17));break;
                    case "cash":
                        using (GraphicsPath path = UiDraw.CreateRoundRect(new Rectangle(2,5,20,14),2)) g.DrawPath(p,path);
                        g.DrawEllipse(p,9,9,6,6);
                        g.DrawArc(p,-2,1,8,8,0,90);g.DrawArc(p,18,1,8,8,90,90);
                        g.DrawArc(p,-2,15,8,8,270,90);g.DrawArc(p,18,15,8,8,180,90);break;
                    case "power":
                        g.DrawPolygon(p,Points(14,2,3.5f,14,11,14,10,22,20.5f,9.5f,13,9.5f));break;
                    case "points":
                        g.DrawPolygon(p,Points(12,2,21,7,21,17,12,22,3,17,3,7));
                        g.DrawLine(p,8.5f,12,15.5f,12);g.DrawLine(p,12,8.5f,12,15.5f);break;
                    case "switches":
                        for (int i=0;i<3;i++)
                        {
                            int cx=i==0?8:i==1?16:10, cy=6+i*6;
                            g.DrawLine(p,3,cy,cx-2,cy);g.DrawLine(p,cx+2,cy,21,cy);g.DrawEllipse(p,cx-2,cy-2,4,4);
                        }
                        break;
                    case "build":
                        g.DrawLines(p,Points(6,21,6,7,9,2,12,7,12,21,6,16,12,12,6,7));
                        g.DrawLine(p,3,21,14,21);
                        g.DrawPolygon(p,Points(3,7,3,4,18,4,21,7));
                        g.DrawLine(p,18,7,18,13);g.DrawArc(p,16,13,4,4,-90,270);break;
                    case "produce":
                        g.DrawArc(p,4,3,18,18,-111,253);g.DrawLine(p,3,7,8,7);
                        g.DrawLine(p,1,12,6,12);g.DrawLine(p,3,17,6,17);g.DrawLines(p,Points(13,7,13,12,16,14));break;
                    case "fog":
                        g.DrawBezier(p,4,14,0,12,1,6,6,6);g.DrawBezier(p,6,6,8,0,16,2,17,7);
                        g.DrawBezier(p,17,7,22,7,24,12,20,14);
                        g.DrawLine(p,7,13,17,13);g.DrawLine(p,3,17,21,17);g.DrawLine(p,6,21,18,21);break;
                    case "stealth":
                        g.DrawBezier(p,2,12,7,3,17,3,22,12);g.DrawBezier(p,2,12,7,21,17,21,22,12);
                        g.DrawEllipse(p,9,9,6,6);break;
                    case "keyboard":
                        using (GraphicsPath path = UiDraw.CreateRoundRect(new Rectangle(2,5,20,14),2)) g.DrawPath(p,path);
                        for(int i=6;i<=18;i+=4){g.FillEllipse(b,i-1,8,2,2);g.FillEllipse(b,i-1,11,2,2);}
                        g.DrawLine(p,8,15.5f,16,15.5f);break;
                    case "sound":
                        g.DrawPolygon(p,Points(3,8,6,8,11,4,11,20,6,16,3,16));
                        g.DrawArc(p,6,6,12,12,-43,86);g.DrawArc(p,2,2,20,20,-43,86);break;
                    case "reset": g.DrawArc(p,3,3,18,18,192,311);g.DrawLines(p,Points(3,4,3,11,10,11));break;
                    case "chevron": g.DrawLines(p,Points(9,5,16,12,9,19)); break;
                    case "check": g.DrawEllipse(p,2,2,20,20);g.DrawLines(p,Points(7,12,10.5f,15.5f,17,8.8f));break;
                }
            }
            g.Restore(state);
        }
    }
}
