using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DockPropio
{
    // Simbolos propios, macizos y de trazo redondo, dibujados en una rejilla de 24. Los que no estan aqui salen de la letra de simbolos de Windows, un poco engordados para que todos pesen lo mismo.
    static class Signos
    {
        public const string Salida = "\uF8F0", Tema = "\uF8F1", Ventanas = "\uF8F2", Portal = "\uF8F3";
        public static void Pintar(Graphics g, string s, Font f, RectangleF r)
        {
            GraphicsState era = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (s.Length == 1 && Propio(s[0])) { g.TranslateTransform(r.X, r.Y); g.ScaleTransform(r.Width / 24, r.Height / 24); Dibujar(g, s[0]); }
            else using (GraphicsPath p = new GraphicsPath()) using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic)) using (Pen q = new Pen(Color.White, r.Height * .022f))
            { sf.Alignment = sf.LineAlignment = StringAlignment.Center; q.LineJoin = LineJoin.Round; p.AddString(s, f.FontFamily, (int)f.Style, r.Height, new RectangleF(r.X - r.Height, r.Y - r.Height, r.Width + 2 * r.Height, 3 * r.Height), sf); g.FillPath(Brushes.White, p); g.DrawPath(q, p); }
            g.Restore(era);
        }
        static bool Propio(char c) { return "\uE701\uE702\uE992\uE993\uE994\uE995\uE74F\uE9E9\uE721\uE706\uEC8A\uE768\uE769\uE892\uE893\uEBC6\uE708\uF8F0\uF8F1\uF8F2\uF8F3".IndexOf(c) >= 0 || c >= '\uE850' && c <= '\uE863'; }
        static Pen Trazo(float a) { Pen p = new Pen(Color.White, a); p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; return p; }
        static GraphicsPath Caja(float x, float y, float w, float h, float r) { GraphicsPath p = new GraphicsPath(); float d = Math.Min(r * 2, Math.Min(w, h)); p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); p.CloseFigure(); return p; }
        static void Arco(Graphics g, Pen p, float x, float y, float r, float desde, float cuanto) { g.DrawArc(p, x - r, y - r, 2 * r, 2 * r, desde, cuanto); }
        static void Punto(Graphics g, float x, float y, float r) { g.FillEllipse(Brushes.White, x - r, y - r, 2 * r, 2 * r); }
        static void Lleno(Graphics g, float borde, params PointF[] q) { using (Pen p = Trazo(borde)) { g.FillPolygon(Brushes.White, q); g.DrawPolygon(p, q); } }
        static PointF P(double x, double y) { return new PointF((float)x, (float)y); }
        // Quita lo que haya debajo, para separar dos piezas que se tocan.
        static void Borrar(Graphics g, Action<Pen, Brush> f) { CompositingMode m = g.CompositingMode; g.CompositingMode = CompositingMode.SourceCopy; using (Pen p = Trazo(1.5f)) using (SolidBrush b = new SolidBrush(Color.Transparent)) { p.Color = Color.Transparent; f(p, b); } g.CompositingMode = m; }
        static void Dibujar(Graphics g, char c)
        {
            if (c == '\uE701')
            {
                // Tres franjas que se abren desde el mismo punto.
                using (Pen p = Trazo(2.9f)) { p.StartCap = p.EndCap = LineCap.Flat; Arco(g, p, 12, 19.6f, 14.2f, 225, 90); Arco(g, p, 12, 19.6f, 9.3f, 225, 90); } g.FillPie(Brushes.White, 12 - 6, 19.6f - 6, 12, 12, 225, 90);
            }
            else if (c == '\uE702') using (Pen p = Trazo(1.9f)) g.DrawLines(p, new[] { P(6.8, 7.4), P(17, 16.4), P(12, 21), P(12, 3), P(17, 7.6), P(6.8, 16.6) });
            else if (c >= '\uE992' && c <= '\uE995' || c == '\uE74F')
            {
                float x = c == '\uE992' || c == '\uE74F' ? 4.5f : 0; Lleno(g, 1.6f, P(2.6 + x, 9.4), P(5.8 + x, 9.4), P(10.4 + x, 5.4), P(10.4 + x, 18.6), P(5.8 + x, 14.6), P(2.6 + x, 14.6));
                if (c == '\uE74F') { Borrar(g, delegate(Pen p, Brush b) { p.Width = 4.4f; g.DrawLine(p, 4, 3.6f, 20.4f, 20); }); using (Pen p = Trazo(1.9f)) g.DrawLine(p, 4, 3.6f, 20.4f, 20); }
                else using (Pen p = Trazo(1.9f)) for (int i = 0; i < c - '\uE992'; i++) Arco(g, p, 9.8f, 12, 4.6f + 3.7f * i, -40 - 2 * i, 80 + 4 * i);
            }
            else if (c == '\uE9E9')
            {
                using (Pen p = Trazo(1.8f)) using (GraphicsPath a = Caja(2.9f, 3.9f, 18.2f, 6.6f, 3.3f)) g.DrawPath(p, a); Punto(g, 17.8f, 7.2f, 3.3f);
                using (GraphicsPath a = Caja(2, 12.7f, 20, 8.4f, 4.2f)) g.FillPath(Brushes.White, a); Borrar(g, delegate(Pen p, Brush b) { g.FillEllipse(b, 3.6f, 14.3f, 5.2f, 5.2f); });
            }
            else if (c == '\uE721') using (Pen p = Trazo(2.6f)) { g.DrawEllipse(p, 3.4f, 3.4f, 13, 13); g.DrawLine(p, 15, 15, 20.4f, 20.4f); }
            else if (c == '\uE706' || c == '\uEC8A')
            {
                bool gordo = c == '\uE706'; Punto(g, 12, 12, gordo ? 4.6f : 4f);
                using (Pen p = Trazo(1.9f)) for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4, x = Math.Cos(a), y = Math.Sin(a); if (gordo) g.DrawLine(p, P(12 + x * 7.8, 12 + y * 7.8), P(12 + x * 10.2, 12 + y * 10.2)); else Punto(g, (float)(12 + x * 7.6), (float)(12 + y * 7.6), .95f); }
            }
            else if (c == '\uE768') Lleno(g, 2.6f, P(6.8, 4.6), P(20, 12), P(6.8, 19.4));
            else if (c == '\uE769') { using (GraphicsPath a = Caja(5.4f, 3.8f, 5, 16.4f, 1.6f)) g.FillPath(Brushes.White, a); using (GraphicsPath a = Caja(13.6f, 3.8f, 5, 16.4f, 1.6f)) g.FillPath(Brushes.White, a); }
            else if (c == '\uE893') { Lleno(g, 1.8f, P(2, 6.6), P(11, 12), P(2, 17.4)); Lleno(g, 1.8f, P(12.6, 6.6), P(21.6, 12), P(12.6, 17.4)); }
            else if (c == '\uE892') { Lleno(g, 1.8f, P(22, 6.6), P(13, 12), P(22, 17.4)); Lleno(g, 1.8f, P(11.4, 6.6), P(2.4, 12), P(11.4, 17.4)); }
            else if (c == '\uE708') { Punto(g, 11.4f, 12.6f, 9.2f); Borrar(g, delegate(Pen p, Brush b) { g.FillEllipse(b, 8.6f, -1.4f, 16, 16); }); }
            else if (c == '\uEBC6')
            {
                using (Pen p = Trazo(2)) { using (GraphicsPath a = Caja(2.4f, 4, 14.4f, 11, 2.8f)) g.DrawPath(p, a); using (GraphicsPath a = Caja(7.2f, 9, 14.4f, 11, 2.8f)) { Borrar(g, delegate(Pen q, Brush b) { q.Width = 4.6f; g.FillPath(b, a); g.DrawPath(q, a); }); g.DrawPath(p, a); } }
            }
            else if (c == '\uF8F2') { for (int i = 0; i < 3; i++) using (GraphicsPath a = Caja(1.6f, 5 + i * 5.2f, 3.8f, 3.6f, 1.1f)) g.FillPath(Brushes.White, a); using (Pen p = Trazo(2)) using (GraphicsPath a = Caja(8.6f, 5.4f, 13.6f, 13.2f, 2.8f)) g.DrawPath(p, a); }
            else if (c == '\uF8F1') { using (Pen p = Trazo(2.2f)) g.DrawEllipse(p, 3.6f, 3.6f, 16.8f, 16.8f); g.FillPie(Brushes.White, 3.6f, 3.6f, 16.8f, 16.8f, 90, 180); g.FillPie(Brushes.White, 7.6f, 7.6f, 8.8f, 8.8f, 270, 180); Borrar(g, delegate(Pen p, Brush b) { g.FillPie(b, 7.6f, 7.6f, 8.8f, 8.8f, 90, 180); }); }
            else if (c == '\uF8F3') { using (Pen p = Trazo(2.1f)) { Arco(g, p, 12, 12, 9.4f, -62, 304); Arco(g, p, 12, 12, 5.2f, 118, 304); } Punto(g, 12, 12, 1.9f); } // Dos aros abiertos, uno hacia cada lado: lo que entra y lo que sale.
            else if (c == '\uF8F0') { using (Pen p = Trazo(1.7f)) { Arco(g, p, 12, 11.5f, 9.4f, 128, 284); Arco(g, p, 12, 11.5f, 6.1f, 135, 270); Arco(g, p, 12, 11.5f, 2.8f, 150, 240); } Lleno(g, 1.5f, P(12, 14), P(17, 20.4), P(7, 20.4)); }
            else
            {
                int n = c - '\uE850'; bool carga = n >= 10; n %= 10; using (Pen p = Trazo(1.5f)) using (GraphicsPath a = Caja(1.4f, 6.6f, 18.8f, 10.8f, 3.2f)) g.DrawPath(p, a); g.FillPie(Brushes.White, 19.6f, 10, 4, 4, 270, 180);
                using (GraphicsPath a = Caja(3.3f, 8.5f, Math.Max(2.2f, 15 * (n + 1) / 10f), 7, 1.7f)) g.FillPath(Brushes.White, a);
                if (carga) { PointF[] r = { P(12.4, 4.2), P(6.6, 12.9), P(10.6, 12.9), P(9.4, 19.8), P(15.2, 11.1), P(11.2, 11.1) }; Borrar(g, delegate(Pen p, Brush b) { p.Width = 2.6f; g.FillPolygon(b, r); g.DrawPolygon(p, r); }); g.FillPolygon(Brushes.White, r); }
            }
        }
    }
}
