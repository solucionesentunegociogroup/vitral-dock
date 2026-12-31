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
                        double k = 178.0 / Math.Max(cw, ch); int a = (int)(cw * k), c = (int)(ch * k); g.DrawImage(b, new Rectangle(128 - a / 2, 128 - c / 2, a, c), x0, y0, cw, ch, GraphicsUnit.Pixel);
                    }
                    // Brillo de vidrio: la mitad de arriba recoge la luz y el filo la devuelve.
                    GraphicsState antes = g.Save(); g.SetClip(f, CombineMode.Intersect); using (GraphicsPath o = new GraphicsPath()) { o.AddEllipse(-70, -150, 396, 270); using (LinearGradientBrush s = new LinearGradientBrush(new Point(0, -2), new Point(0, 122), Color.FromArgb(74, 255, 255, 255), Color.FromArgb(10, 255, 255, 255))) g.FillPath(s, o); } g.Restore(antes);
                    using (LinearGradientBrush s = new LinearGradientBrush(new Point(0, 0), new Point(0, 257), Color.White, Color.White)) { ColorBlend c = new ColorBlend(4); c.Colors = new[] { Color.FromArgb(215, 255, 255, 255), Color.FromArgb(60, 255, 255, 255), Color.FromArgb(22, 255, 255, 255), Color.FromArgb(120, 255, 255, 255) }; c.Positions = new[] { 0f, .3f, .75f, 1f }; s.InterpolationColors = c; using (Pen p = new Pen(s, 5)) g.DrawPath(p, f); }
                }
            }
            return r;
        }
    }
}