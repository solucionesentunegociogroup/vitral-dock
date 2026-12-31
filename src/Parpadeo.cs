using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // Mira el brillo del panel de Ajustes en todos los cuadros, por cuadritos. Algo que se apaga y vuelve sin motivo es un parpadeo.
    // Funciona sola, sin dock: un panel sobre un fondo propio. No toca el raton ni los ajustes de nadie.
    static class Parpadeo
    {
        const int Paso = 12;
        sealed class Lamina : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8 | 0x80 | 0x8000000; return p; } }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; using (LinearGradientBrush b = new LinearGradientBrush(ClientRectangle, Color.FromArgb(20, 40, 150), Color.FromArgb(240, 60, 130), 35f)) g.FillRectangle(b, ClientRectangle);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(250, 180, 60))) g.FillEllipse(b, Width - 380, 60, 300, 300); using (SolidBrush b = new SolidBrush(Color.FromArgb(40, 200, 190))) g.FillEllipse(b, 90, Height - 330, 340, 260); using (Pen p = new Pen(Color.White, 5)) for (int i = 0; i < 9; i++) g.DrawLine(p, i * 150, 0, i * 150 - 220, Height);
            }
        }
        static float[] Mirar(Hoja h, Rectangle r, out int cw) { byte[] b = h.G.Trozo(r); cw = r.Width / Paso; int ch = r.Height / Paso; float[] c = new float[cw * ch]; for (int y = 0; y < ch * Paso; y += 2) for (int x = 0; x < cw * Paso; x += 2) { int i = (y * r.Width + x) * 4; c[y / Paso * cw + x / Paso] += b[i] * .114f + b[i + 1] * .587f + b[i + 2] * .299f; } float n = Paso / 2 * (Paso / 2); for (int i = 0; i < c.Length; i++) c[i] /= n; return c; }
        static double Media(float[] v) { double s = 0; foreach (float f in v) s += f; return s / v.Length; }
        public static void Foto(Hoja h, string ruta) { string t = ruta + ".tmp"; h.Cuadro(t); Rectangle r = h.PanelDe; r.Offset(-h.ZonaDe.X, -h.ZonaDe.Y); r.Inflate(24, 24); r.Intersect(new Rectangle(0, 0, h.ZonaDe.Width, h.ZonaDe.Height)); using (Bitmap a = new Bitmap(t)) using (Bitmap b = a.Clone(r, a.PixelFormat)) b.Save(ruta); File.Delete(t); }

        public static void Probar(string dir)
        {
            Win.SetProcessDpiAwarenessContext((IntPtr)(-4)); Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); string casa = Path.Combine(dir, "casa"); Directory.CreateDirectory(casa); File.WriteAllText(Path.Combine(casa, "ajustes.ini"), "estilo=Cristal\r\nwidgets=2\r\n");
            Ajustes aj = new Ajustes(casa); double e = Win.GetDpiForSystem() / 96.0; Rectangle m = Screen.PrimaryScreen.Bounds; Lamina f = new Lamina(); f.FormBorderStyle = FormBorderStyle.None; f.ShowInTaskbar = false; f.StartPosition = FormStartPosition.Manual; f.Bounds = new Rectangle(m.X + (int)(m.Width - 1000 * e) / 2, m.Y + (int)(m.Height - 740 * e) / 2, (int)(1000 * e), (int)(740 * e)); f.Show(); Application.DoEvents();
            Hoja h = null; bool noche = false, otro = true; Action despierta = delegate { h.Despertar(); }; List<Interruptor> l = new List<Interruptor>(); l.Add(new Interruptor("noche", "luznoche", "Luz nocturna", "Colores más cálidos en toda la pantalla", false, delegate { return noche; }, delegate { noche = !noche; })); l.Add(new Interruptor("noche", "despierto", "Mantener despierto", "La pantalla no se apaga mientras el dock siga abierto", false, delegate { return otro; }, delegate { otro = !otro; }));
            Preferencias p = new Preferencias(e, aj, l, delegate(string n) { aj.Estilo = n; despierta(); }, delegate(int v) { aj.Icono = v; }, delegate(int v) { aj.Opaco = v; despierta(); }, delegate(int v) { aj.Aumento = v; }, delegate(int v) { aj.Calor = v; }); p.Tema = delegate(string t) { aj.Tema = t; }; Preparar(p, despierta);
            h = new Hoja(null, e, true, true, delegate { return Pedir(aj); }, delegate { }); Stopwatch reloj = Stopwatch.StartNew(); Random azar = new Random(7); Point fuera = new Point(-9999, -9999);
            Action<int, Action<double>> andar = delegate(int ms, Action<double> cada) { double fin = reloj.Elapsed.TotalMilliseconds + ms, ini = fin - ms; double t; while ((t = reloj.Elapsed.TotalMilliseconds) < fin) { Application.DoEvents(); if (cada != null) cada((t - ini) / ms); if (h.Activa) h.Cuadro(null); else Thread.Sleep(1); } };
            h.Abrir(p, m.X + m.Width / 2, m.Y + (int)(m.Height - 560 * e) / 2, m, true, false); andar(1500, null);
            // Una fase: hace algo y apunta el brillo de cada cuadro.
            Func<string, int, Action, Action<double>, string> fase = delegate(string n, int ms, Action antes, Action<double> cada)
            {
                Rectangle r = h.PanelDe; r.Offset(-h.ZonaDe.X, -h.ZonaDe.Y); r.Inflate(-8, -8); int cw = 0; List<float[]> v = new List<float[]>(); Action<Hoja, double, double, double> viejo = h.AlMedir; h.Cuadro(null); v.Add(Mirar(h, r, out cw)); h.AlMedir = delegate { int c; v.Add(Mirar(h, r, out c)); }; antes(); andar(ms, cada); h.AlMedir = viejo;
                int N = v[0].Length, van = 0; double peor = 0, saltoT = 0, vaT = 0, a0 = Media(v[0]), ant = a0; int peorI = 0, golpe = 0; for (int i = 1; i < v.Count; i++) { double a = Media(v[i]); saltoT = Math.Max(saltoT, Math.Abs(a - ant)); vaT += Math.Abs(a - ant); ant = a; int g = 0; for (int k = 0; k < N; k++) if (Math.Abs(v[i][k] - v[i - 1][k]) > 14) g++; golpe = Math.Max(golpe, g); } vaT -= Math.Abs(ant - a0);
                for (int k = 0; k < N; k++) { double t = 0; for (int i = 1; i < v.Count; i++) t += Math.Abs(v[i][k] - v[i - 1][k]); t -= Math.Abs(v[v.Count - 1][k] - v[0][k]); if (t > 10) van++; if (t > peor) { peor = t; peorI = k; } }
                string s = n + ": cuadros " + v.Count + ", sitios que van y vienen " + van + " de " + N + ", el peor " + peor.ToString("0") + " en " + peorI % cw * Paso + "," + peorI / cw * Paso + "; panel entero: mayor salto " + saltoT.ToString("0.0") + ", vaivén " + vaT.ToString("0.0") + "; sitios que cambian de golpe " + golpe; log.AppendLine(s); return s;
            };
            Action<string> pulsa = delegate(string id) { h.Mover(h.Sitio(id)); h.Pulsar(); h.Levantar(MouseButtons.Left); };
            Point q = h.Sitio("cerrar"); h.Mover(q); andar(400, null); fase("Mover el ratón sobre un botón", 2500, delegate { }, delegate(double t) { h.Mover(new Point(q.X + azar.Next(-4, 5), q.Y + azar.Next(-4, 5))); if (azar.Next(3) == 0) h.Cuadro(null); });
            h.Mover(fuera); p.Ir("noche"); andar(700, null); Point s0 = h.Sitio("calor"); Func<double, Point> por = delegate(double t) { return new Point(s0.X + (int)(Math.Sin(t * 6.28) * 120 * e), s0.Y); };
            h.Mover(s0); andar(400, null); fase("Coger un control sin moverlo", 700, delegate { h.Pulsar(); }, null); fase("Arrastrar un control", 1500, delegate { }, delegate(double t) { h.Mover(por(t)); }); h.Levantar(MouseButtons.Left); h.Mover(fuera); andar(400, null);
            fase("Encender un interruptor", 900, delegate { pulsa("luznoche"); }, null); h.Mover(fuera); andar(300, null);
            fase("Cambiar de sección", 900, delegate { p.Ir("aspecto"); }, null); p.Ir("vidrio-Cristal"); andar(600, null); Foto(h, Path.Combine(dir, "vidrio.png"));
            fase("Elegir otro vidrio", 1200, delegate { pulsa("vidrio-Ahumado"); }, null); h.Mover(fuera); andar(300, null); Foto(h, Path.Combine(dir, "ahumado.png")); fase("Volver a Cristal", 1200, delegate { pulsa("vidrio-Cristal"); }, null); h.Mover(fuera); andar(300, null);
            Extra(h, p, aj, dir, log, andar, pulsa, fuera, fase); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString(), Encoding.UTF8); h.Cerrar(); andar(500, null); f.Close();
        }
        // ---------- Lo que solo existe desde que hay mandos del vidrio ----------
        static Estilo Pedir(Ajustes aj) { return Estilo.De(aj); }
        static void Preparar(Preferencias p, Action d) { p.Vidrio = d; }
        static void Extra(Hoja h, Preferencias p, Ajustes aj, string dir, StringBuilder log, Action<int, Action<double>> andar, Action<string> pulsa, Point fuera, Func<string, int, Action, Action<double>, string> fase)
        {
            Func<string, string, double> dista = delegate(string a, string b) { double t = 0; int n = 0; using (Bitmap o = new Bitmap(Path.Combine(dir, a + ".png"))) using (Bitmap q = new Bitmap(Path.Combine(dir, b + ".png"))) for (int y = 0; y < Math.Min(o.Height, q.Height); y++) for (int x = 0; x < Math.Min(o.Width, q.Width); x += 3) { Color u = o.GetPixel(x, y), w = q.GetPixel(x, y); int s = Math.Abs(u.R - w.R) + Math.Abs(u.G - w.G) + Math.Abs(u.B - w.B); if (s > 36) n++; t++; } return n * 100 / t; };
            string[] ids = { "opaco", "desenfoque", "refraccion", "grosor", "brillo", "arcoiris", "fuerza" }; Func<string, int> vale = delegate(string id) { return id == "opaco" ? aj.Opaco : id == "desenfoque" ? aj.Desenfoque : id == "refraccion" ? aj.Refraccion : id == "grosor" ? aj.Grosor : id == "brillo" ? aj.Brillo : id == "arcoiris" ? aj.Arcoiris : aj.Fuerza; };
            Action<string, double> lleva = delegate(string id, double a) { p.Rueda(id == "opaco" ? 9999 : -9999); andar(700, null); Point c = h.Sitio(id); if (c.IsEmpty) { log.AppendLine("MAL no se ve " + id); return; } double medio = (id == "opaco" ? 440 : 170) * h.E; h.Mover(c); h.Pulsar(); for (int i = 1; i <= 12; i++) { h.Mover(new Point(c.X + (int)(medio * (a - .5) * i / 12), c.Y)); andar(16, null); } h.Levantar(MouseButtons.Left); h.Mover(fuera); andar(500, null); };
            foreach (string s in ids) { string id = s; lleva(id, 1); int alto = vale(id); if (id == "fuerza") { p.Rueda(9999); andar(500, null); pulsa("tono-azul"); h.Mover(fuera); andar(400, null); } Foto(h, Path.Combine(dir, id + "-alto.png")); lleva(id, 0); int bajo = vale(id); if (id != "fuerza") Foto(h, Path.Combine(dir, id + "-bajo.png")); lleva(id, .5); if (id == "opaco") { aj.Opaco = 35; h.Despertar(); andar(500, null); } log.AppendLine((alto > 90 && bajo < 10 && (id == "opaco" || vale(id) == 50) ? "" : "MAL ") + id + ": de " + bajo + " a " + alto + ", al medio " + vale(id) + (id == "fuerza" ? "" : ", cambia el " + dista(id + "-alto", id + "-bajo").ToString("0.0") + " % de la imagen")); }
            p.Rueda(9999); andar(600, null); foreach (string c in new[] { "rosa", "verde", "naranja" }) { string id = c; fase("Color " + c, 900, delegate { pulsa("tono-" + id); }, null); h.Mover(fuera); andar(300, null); Foto(h, Path.Combine(dir, "color-" + c + ".png")); } log.AppendLine("Color puesto: " + aj.Tono);
            aj.Guardar(); Ajustes otra = new Ajustes(Path.Combine(dir, "casa")); log.AppendLine("Se guarda: " + (otra.Tono == "naranja" && otra.Desenfoque == 50 && otra.Opaco == 35)); foreach (string t in new[] { "claro", "oscuro" }) { Grafico.Claro = t == "claro"; h.Despertar(); andar(300, null); if (t == "claro") Foto(h, Path.Combine(dir, "claro.png")); }
            aj.Brillo = 80; p.Rueda(-9999); andar(700, null); Foto(h, Path.Combine(dir, "abajo.png")); pulsa("vidrio-nuevo"); h.Mover(fuera); andar(700, null); log.AppendLine("Como venía: " + (aj.Estilo == "Cristal" && aj.Tono == "" && aj.Opaco == 35 && aj.Brillo == 50));
        }
    }
}
