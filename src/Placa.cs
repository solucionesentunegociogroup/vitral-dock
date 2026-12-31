using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DockPropio
{
    // Da a todos los iconos la misma forma: un cuadrado de esquinas suaves. Los que no la llenan se posan sobre una placa.
    static class Placa
    {
        public static bool Activa = true;
        // ---------- Dibujos propios ----------
        static GraphicsPath Blando(float x, float y, float l, float r) { GraphicsPath p = new GraphicsPath(); p.AddArc(x, y, r, r, 180, 90); p.AddArc(x + l - r, y, r, r, 270, 90); p.AddArc(x + l - r, y + l - r, r, r, 0, 90); p.AddArc(x, y + l - r, r, r, 90, 90); p.CloseFigure(); return p; }
        static LinearGradientBrush Baja(float y0, float y1, Color a, Color b) { return new LinearGradientBrush(new PointF(0, y0 - 1), new PointF(0, y1 + 1), a, b); }
        static Bitmap Lienzo_(Action<Graphics> f) { Bitmap r = new Bitmap(256, 256, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(r)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; f(g); } return r; }
        // El borde devuelve la luz, mas arriba que abajo.
        static void Filo(Graphics g, GraphicsPath f)
        {
            using (LinearGradientBrush s = Baja(0, 256, Color.White, Color.White)) { ColorBlend c = new ColorBlend(4); c.Colors = new[] { Color.FromArgb(200, 255, 255, 255), Color.FromArgb(48, 255, 255, 255), Color.FromArgb(16, 255, 255, 255), Color.FromArgb(96, 255, 255, 255) }; c.Positions = new[] { 0f, .22f, .78f, 1f }; s.InterpolationColors = c; using (Pen p = new Pen(s, 4)) g.DrawPath(p, f); }
        }
        // Inicio: un vitral de seis cristales, uno grande y cinco que lo rodean, del turquesa al coral en diagonal.
        static readonly Color[] Cristales = { Color.FromArgb(38, 208, 196), Color.FromArgb(44, 148, 250), Color.FromArgb(118, 98, 246), Color.FromArgb(222, 86, 182), Color.FromArgb(255, 138, 84) };
        public static Bitmap Inicio()
        {
            return Lienzo_(delegate(Graphics g)
            {
                using (GraphicsPath f = Forma()) { using (LinearGradientBrush s = Baja(0, 256, Color.FromArgb(255, 255, 255), Color.FromArgb(222, 228, 240))) g.FillPath(s, f); Filo(g, f); }
                const float paso = 59, x0 = 45; foreach (int i in new[] { 0, 2, 5, 6, 7, 8 })
                {
                    float x = x0 + i % 3 * paso, y = x0 + i / 3 * paso, l = i == 0 ? 107 : 48; Color c = Cristales[i == 0 ? 1 : i == 2 ? 0 : i == 5 ? 2 : i == 6 ? 0 : i == 7 ? 3 : 4];
                    float r = i == 0 ? 48 : 30; using (GraphicsPath s = Blando(x, y + 4, l, r)) using (SolidBrush q = new SolidBrush(Color.FromArgb(46, c))) g.FillPath(q, s);
                    using (GraphicsPath p = Blando(x, y, l, r)) { using (LinearGradientBrush q = Baja(y, y + l, Color.FromArgb(Math.Min(255, c.R + 44), Math.Min(255, c.G + 44), Math.Min(255, c.B + 30)), c)) g.FillPath(q, p); using (LinearGradientBrush q = Baja(y, y + l, Color.FromArgb(170, 255, 255, 255), Color.FromArgb(10, 255, 255, 255))) using (Pen b = new Pen(q, 3)) g.DrawPath(b, p); }
                }
            });
        }
        // Buscar: una lente de cristal que recoge la luz, sobre un azul que se aclara hacia arriba.
        public static Bitmap Lupa()
        {
            return Lienzo_(delegate(Graphics g)
            {
                using (GraphicsPath f = Forma()) { using (LinearGradientBrush s = Baja(0, 256, Color.FromArgb(98, 190, 255), Color.FromArgb(22, 84, 226))) g.FillPath(s, f); Filo(g, f); }
                using (Pen s = new Pen(Color.FromArgb(40, 0, 20, 90), 30)) { s.StartCap = s.EndCap = LineCap.Round; g.DrawLine(s, 160, 167, 194, 201); g.DrawEllipse(s, 56, 63, 108, 108); }
                using (GraphicsPath c = new GraphicsPath()) { c.AddEllipse(56, 56, 108, 108); using (PathGradientBrush q = new PathGradientBrush(c)) { q.CenterPoint = new PointF(124, 128); q.CenterColor = Color.FromArgb(20, 255, 255, 255); q.SurroundColors = new[] { Color.FromArgb(120, 255, 255, 255) }; g.FillPath(q, c); } }
                using (LinearGradientBrush q = Baja(40, 210, Color.White, Color.FromArgb(218, 234, 255))) using (Pen p = new Pen(q, 22)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawEllipse(p, 56, 56, 108, 108); p.Width = 27; g.DrawLine(p, 160, 160, 194, 194); }
                using (Pen p = new Pen(Color.FromArgb(215, 255, 255, 255), 9)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, 78, 78, 64, 64, 188, 66); }
            });
        }
        // Papelera: un cesto de vidrio suelto, sin placa. Llena, los papeles se ven a traves.
        public static Bitmap Cesto(bool llena)
        {
            return Lienzo_(delegate(Graphics g)
            {
                using (GraphicsPath cuerpo = new GraphicsPath()) using (GraphicsPath boca = new GraphicsPath())
                {
                    boca.AddEllipse(30, 24, 196, 44); cuerpo.AddLine(30, 46, 54, 216); cuerpo.AddBezier(54, 216, 58, 250, 198, 250, 202, 216); cuerpo.AddLine(202, 216, 226, 46); cuerpo.AddBezier(226, 46, 222, 76, 34, 76, 30, 46); cuerpo.CloseFigure();
                    using (LinearGradientBrush q = Baja(24, 70, Color.FromArgb(225, 150, 164, 188), Color.FromArgb(225, 196, 207, 226))) g.FillPath(q, boca);
                    if (llena) foreach (float[] p in new[] { new float[] { 82, 58, -14, 255, 204, 92, 1 }, new float[] { 176, 56, 22, 96, 204, 176, 1 }, new float[] { 128, 44, 6, 255, 138, 120, 1.05f }, new float[] { 98, 118, 34, 122, 168, 255, 1.1f }, new float[] { 160, 124, -20, 200, 150, 250, 1.1f }, new float[] { 128, 178, 12, 255, 188, 110, 1.05f } }) Papel(g, p);
                    using (LinearGradientBrush q = new LinearGradientBrush(new Point(28, 0), new Point(228, 0), Color.White, Color.White)) { int a = llena ? 150 : 215; ColorBlend c = new ColorBlend(5); c.Colors = new[] { Color.FromArgb(a, 176, 190, 214), Color.FromArgb(a, 244, 248, 255), Color.FromArgb(a - 40, 222, 231, 246), Color.FromArgb(a, 240, 245, 254), Color.FromArgb(a, 160, 176, 204) }; c.Positions = new[] { 0f, .18f, .5f, .8f, 1f }; q.InterpolationColors = c; g.FillPath(q, cuerpo); }
                    GraphicsState era = g.Save(); g.SetClip(cuerpo); using (Pen p = new Pen(Color.FromArgb(llena ? 70 : 105, 116, 134, 170), 5)) { p.StartCap = p.EndCap = LineCap.Round; for (int i = 0; i < 6; i++) { float t = (i - 2.5f) / 2.5f; g.DrawLine(p, 128 + t * 74, 92 + 6 * (1 - Math.Abs(t)), 128 + t * 56, 212 + 8 * (1 - Math.Abs(t))); } } g.Restore(era);
                    using (LinearGradientBrush q = Baja(40, 246, Color.FromArgb(230, 255, 255, 255), Color.FromArgb(150, 132, 150, 186))) using (Pen p = new Pen(q, 4)) { p.LineJoin = LineJoin.Round; g.DrawPath(p, cuerpo); }
                    using (LinearGradientBrush q = Baja(20, 72, Color.FromArgb(255, 226, 234, 247), Color.White)) using (Pen p = new Pen(q, 10)) g.DrawPath(p, boca);
                    if (llena) { Region r = new Region(new Rectangle(0, 0, 256, 47)); era = g.Save(); g.Clip = r; foreach (float[] p in new[] { new float[] { 82, 48, -14, 255, 204, 92, .9f }, new float[] { 174, 46, 22, 96, 204, 176, .9f }, new float[] { 128, 34, 6, 255, 138, 120, .95f } }) Papel(g, p); g.Restore(era); r.Dispose(); }
                }
            });
        }
        static void Papel(Graphics g, float[] p)
        {
            GraphicsState s = g.Save(); g.TranslateTransform(p[0], p[1]); g.RotateTransform(p[2]); g.ScaleTransform(p[6], p[6]); Color c = Color.FromArgb((int)p[3], (int)p[4], (int)p[5]);
            using (GraphicsPath f = new GraphicsPath()) { f.AddPolygon(new[] { new Point(-30, -28), new Point(-4, -34), new Point(26, -28), new Point(34, 2), new Point(22, 30), new Point(-24, 32), new Point(-34, 4) }); using (LinearGradientBrush q = new LinearGradientBrush(new Point(-36, -36), new Point(36, 36), Color.FromArgb(Math.Min(255, c.R + 24), Math.Min(255, c.G + 24), Math.Min(255, c.B + 24)), Color.FromArgb((int)(c.R * .84), (int)(c.G * .84), (int)(c.B * .84)))) { g.FillPath(q, f); using (Pen b = new Pen(q, 7)) { b.LineJoin = LineJoin.Round; g.DrawPath(b, f); } } using (Pen q = new Pen(Color.FromArgb(130, 255, 255, 255), 4)) { q.StartCap = q.EndCap = LineCap.Round; g.DrawLine(q, -22, -14, 2, 4); g.DrawLine(q, 2, 4, 22, -12); g.DrawLine(q, 2, 4, -6, 22); } }
            g.Restore(s);
        }
        static GraphicsPath Forma()
        {
            PointF[] p = new PointF[96];
            for (int i = 0; i < 96; i++)
            {
                double a = i * Math.PI / 48, c = Math.Cos(a), s = Math.Sin(a);
                p[i] = new PointF((float)(128 + 122 * Math.Sign(c) * Math.Pow(Math.Abs(c), .4)), (float)(128 + 122 * Math.Sign(s) * Math.Pow(Math.Abs(s), .4)));
            }
            GraphicsPath g = new GraphicsPath(); g.AddPolygon(p); return g;
        }
        // Placa translucida de las carpetas: los iconos de dentro se dibujan encima.
        public static Bitmap Carpeta()
        {
            Bitmap r = new Bitmap(256, 256, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(r)) using (GraphicsPath f = Forma())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; using (LinearGradientBrush s = new LinearGradientBrush(new Point(0, 0), new Point(0, 256), Color.FromArgb(120, 232, 238, 250), Color.FromArgb(78, 170, 182, 206))) g.FillPath(s, f);
                using (LinearGradientBrush s = new LinearGradientBrush(new Point(0, 0), new Point(0, 256), Color.FromArgb(190, 255, 255, 255), Color.FromArgb(60, 255, 255, 255))) using (Pen p = new Pen(s, 4)) g.DrawPath(p, f);
            }
            return r;
        }
        // Icono propio: un simbolo blanco sobre color.
        public static Bitmap Simbolo(string s, Color a, Color b)
        {
            Bitmap r = new Bitmap(256, 256, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(r)) using (GraphicsPath f = Forma()) using (LinearGradientBrush l = new LinearGradientBrush(new Point(0, 0), new Point(0, 256), a, b)) using (Font t = new Font("Segoe Fluent Icons", 132, GraphicsUnit.Pixel)) using (StringFormat q = new StringFormat(StringFormat.GenericTypographic))
            { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.FillPath(l, f); q.Alignment = q.LineAlignment = StringAlignment.Center; g.DrawString(s, t, Brushes.White, new RectangleF(0, 0, 256, 256), q); } return r;
        }
        // Color que manda en un icono, sin contar los grises. Devuelve null si no tiene ninguno.
        public static float[] Tono(Bitmap b)
        {
            int w = b.Width, h = b.Height; byte[] d = new byte[w * h * 4]; BitmapData bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); Marshal.Copy(bd.Scan0, d, 0, d.Length); b.UnlockBits(bd);
            double[] s = new double[12], r = new double[12], g = new double[12], a = new double[12];
            for (int i = 0; i < d.Length; i += 16)
            {
                if (d[i + 3] < 200) continue; double B = d[i] / 255.0, G = d[i + 1] / 255.0, R = d[i + 2] / 255.0, mx = Math.Max(R, Math.Max(G, B)), mn = Math.Min(R, Math.Min(G, B)), c = mx - mn; if (c < .18) continue;
                double t = mx == R ? (G - B) / c + 6 : mx == G ? (B - R) / c + 2 : (R - G) / c + 4; int k = (int)(t * 2) % 12; double p = c * c; s[k] += p; r[k] += R * p; g[k] += G * p; a[k] += B * p;
            }
            int m = 0; for (int k = 1; k < 12; k++) if (s[k] > s[m]) m = k; if (s[m] < w * h / 16.0 * .012) return null; return new float[] { (float)(r[m] / s[m]), (float)(g[m] / s[m]), (float)(a[m] / s[m]) };
        }
        static Color Mezcla(float[] t, double k, int tope) { return Color.FromArgb((int)(tope * (1 - k + k * t[0])), (int)(tope * (1 - k + k * t[1])), (int)(tope * (1 - k + k * t[2]))); }
        // Recibe un icono de 256 px y devuelve otro nuevo; no libera el original.
        public static Bitmap Hacer(Bitmap b)
        {
            Bitmap r = new Bitmap(256, 256, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(r))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (!Activa) { g.DrawImage(b, new Rectangle(0, 0, 256, 256)); return r; }
                int w = b.Width, h = b.Height, x0 = w, y0 = h, x1 = -1, y1 = -1; byte[] d = new byte[w * h * 4];
                BitmapData bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); Marshal.Copy(bd.Scan0, d, 0, d.Length); b.UnlockBits(bd);
                double luz = 0; int n = 0;
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 4; if (d[i + 3] < 200) continue; n++; luz += (.0722 * d[i] + .7152 * d[i + 1] + .2126 * d[i + 2]) / 255;
                    if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                }
                if (n == 0) { g.DrawImage(b, new Rectangle(0, 0, 256, 256)); return r; }
                int cw = x1 - x0 + 1, ch = y1 - y0 + 1; luz /= n;
                bool llena = n > .84 * cw * ch && Math.Min(cw, ch) > .92 * Math.Max(cw, ch) && cw > w * .6;
                using (GraphicsPath f = Forma())
                {
                    if (llena)
                    {
                        // El borde del propio icono rellena las esquinas que le falten.
                        int m = ((y0 + ch / 2) * w + x0 + cw / 40 + 1) * 4;
                        using (SolidBrush s = new SolidBrush(Color.FromArgb(d[m + 2], d[m + 1], d[m]))) g.FillPath(s, f);
                        using (Bitmap t = new Bitmap(256, 256, PixelFormat.Format32bppPArgb))
                        {
                            using (Graphics gt = Graphics.FromImage(t)) { gt.InterpolationMode = InterpolationMode.HighQualityBicubic; gt.PixelOffsetMode = PixelOffsetMode.HighQuality; gt.DrawImage(b, new Rectangle(4, 4, 248, 248), x0, y0, cw, ch, GraphicsUnit.Pixel); }
                            using (TextureBrush s = new TextureBrush(t)) g.FillPath(s, f);
                        }
                    }
                    else
                    {
                        bool oscura = luz > .8; float[] suyo = oscura ? null : Tono(b); // La placa toma un poco del color del icono.
                        using (LinearGradientBrush s = new LinearGradientBrush(new Point(0, 0), new Point(0, 256), oscura ? Color.FromArgb(74, 78, 88) : suyo != null ? Mezcla(suyo, .05, 255) : Color.White, oscura ? Color.FromArgb(34, 36, 43) : suyo != null ? Mezcla(suyo, .30, 246) : Color.FromArgb(214, 219, 228))) g.FillPath(s, f);
                        double k = 186.0 / Math.Max(cw, ch); int a = (int)(cw * k), c = (int)(ch * k); g.DrawImage(b, new Rectangle(128 - a / 2, 128 - c / 2, a, c), x0, y0, cw, ch, GraphicsUnit.Pixel);
                    }
                    // Brillo de vidrio: la mitad de arriba recoge la luz y el filo la devuelve.
                    GraphicsState antes = g.Save(); g.SetClip(f, CombineMode.Intersect); using (GraphicsPath o = new GraphicsPath()) { o.AddEllipse(-70, -150, 396, 270); using (LinearGradientBrush s = new LinearGradientBrush(new Point(0, -2), new Point(0, 122), Color.FromArgb(34, 255, 255, 255), Color.FromArgb(0, 255, 255, 255))) g.FillPath(s, o); } g.Restore(antes);
                    Filo(g, f);
                }
            }
            return r;
        }
    }
}