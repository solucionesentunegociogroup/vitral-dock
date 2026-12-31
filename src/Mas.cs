using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Luz nocturna propia. Windows la quita solo si el dock se cierra, aunque sea de golpe: no se guarda nada en sus ajustes.
    static class Noche
    {
        [DllImport("Magnification.dll")] static extern bool MagInitialize();
        [DllImport("Magnification.dll")] static extern bool MagSetFullscreenColorEffect(float[] m);
        static bool lista; static readonly Timer paso = new Timer(); static float metaV = 1, metaA = 1, verde = 1, azul = 1; public static bool Va = true;
        public static bool Activa { get { return verde < .999f; } }
        static void Aplicar(float v, float a)
        {
            if (!lista) { lista = true; Va = MagInitialize(); paso.Interval = 16; paso.Tick += delegate { Avanzar(); }; }
            if (Va) Va = MagSetFullscreenColorEffect(new float[] { 1, 0, 0, 0, 0, 0, v, 0, 0, 0, 0, 0, a, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1 }); if (Va) { verde = v; azul = a; }
        }
        static void Avanzar()
        {
            float dv = metaV - verde, da = metaA - azul; if (Math.Abs(dv) + Math.Abs(da) < .004f || !Va) { paso.Stop(); Aplicar(metaV, metaA); return; }
            Aplicar(verde + dv * .16f, azul + da * .16f);
        }
        public static void Poner(bool si, int calor) { if (!si && !lista) return; double t = si ? .2 + .8 * calor / 100 : 0; metaV = (float)(1 - .30 * t); metaA = (float)(1 - .70 * t); if (!lista) Aplicar(1, 1); paso.Start(); }
        // Las capturas salen con los colores de verdad.
        public static Bitmap Limpiar(Bitmap b)
        {
            if (!Activa) return b; Bitmap n = new Bitmap(b.Width, b.Height, b.PixelFormat); ColorMatrix m = new ColorMatrix(); m.Matrix11 = 1 / verde; m.Matrix22 = 1 / azul;
            using (b) using (Graphics g = Graphics.FromImage(n)) using (ImageAttributes i = new ImageAttributes()) { i.SetColorMatrix(m); g.DrawImage(b, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, i); } return n;
        }
    }

    // Lo que Windows tiene en sus ajustes rapidos y no cabe en el centro de control.
    sealed class Rapidos : Contenido
    {
        static readonly float[] Acento = { .04f, .48f, 1f }; readonly double e; readonly Ajustes aj; readonly Centro c; public Func<bool> Despierto; public Action Nocturna, Molestar, Despertar; public Action<int> Calor; readonly Muelle abre = new Muelle(0, 260, 33);
        public Rapidos(double escala, Ajustes aj, Centro c) { e = escala; this.aj = aj; this.c = c; }
        public override double Ancho { get { return 372 * e; } }
        public override double Alto { get { return (52 + 72 + 72 + 76 * Math.Max(0, Math.Min(1, abre.X)) + 88) * e; } }
        public override bool Continuo { get { return true; } }
        public override void AlAbrir() { abre.Fijar(aj.Noche ? 1 : 0); }
        public override bool Paso(double dt) { abre.Meta = aj.Noche ? 1 : 0; return abre.Paso(dt); }
        public override void Tecla(Keys k) { if (k == Keys.Back || k == Keys.Left) H.Cambiar(c); }
        void Ficha(string id, string simbolo, string nombre, string dice, bool si, double x, double y, double w, double op, Action f)
        {
            double a = 62 * e, k = 42 * e, g = 10 * e; H.Fondo(x, y, w, a, a / 2, .11 * op, null); H.Boton(id, x, y, w, a, a / 2, 0, op, f); H.Fondo(x + g, y + g, k, k, k / 2, (si ? 1 : .16) * op, si ? Acento : null); H.Simbolo(simbolo, 18, x + g + k / 2, y + a / 2, op);
            H.Texto(nombre, 13, w - 66 * e, x + 60 * e, y + 22 * e, 0, op); H.Texto(dice, 11.5, w - 66 * e, x + 60 * e, y + 40 * e, 0, .7 * op);
        }
        public override void Pintar(double x, double y, double op)
        {
            H.G.Recortar(new Rectangle((int)x, (int)y, (int)Ancho, (int)Math.Ceiling(H.AltoAhora))); double m = 16 * e, W = Ancho - 2 * m, medio = (W - 10 * e) / 2, d = x + m + medio + 10 * e, b = 30 * e; x += m;
            H.Boton("volver", x, y + 12 * e, b, b, b / 2, .10, op, delegate { H.Cambiar(c); }); H.Simbolo("\uE76B", 11, x + b / 2, y + 27 * e, op); H.Texto("Más", 15, 200 * e, x + 42 * e, y + 27 * e, 0, op); y += 52 * e;
            Func<bool, string> di = delegate(bool s) { return s ? "Activado" : "Desactivado"; };
            Ficha("avion", "\uE709", "Modo avión", !c.HayRadios ? "Sin radios" : c.Fallo != "" ? "No se pudo" : di(c.Avion), c.Avion, x, y, medio, op * (c.HayRadios ? 1 : .5), delegate { if (c.HayRadios) c.CambiarAvion(); }); Ficha("nocturna", "\uE708", "Luz nocturna", Noche.Va ? di(aj.Noche) : "No disponible", aj.Noche, d, y, medio, op, Nocturna); y += 72 * e;
            Ficha("molestar", "\uE7ED", "No molestar", di(aj.NoMolestar), aj.NoMolestar, x, y, medio, op, Molestar); Ficha("despierto", "\uE7B3", "Despierto", Despierto() ? "No se apaga" : "Normal", Despierto(), d, y, medio, op, Despertar); y += 72 * e;
            double q = Math.Max(0, Math.Min(1, abre.X)); if (q > .02) Centro.Mando(H, e, "calor", "Calidez de la luz nocturna", "\uE706", "\uE708", aj.Calor, x, y, W, op * q, Calor, null); y += 76 * e * q;
            double k = 54 * e, paso = (W - k) / 3, bx = x;
            foreach (string[] s in new[] { new[] { "acceso", "\uE776", "Accesibilidad", "ms-settings:easeofaccess" }, new[] { "zona", "\uE88A", "Zona Wi-Fi", "ms-settings:network-mobilehotspot" }, new[] { "compartir", "\uE72D", "Compartir", "ms-settings:crossdevice" }, new[] { "energia", "\uE945", "Energía", "ms-settings:powersleep" } })
            { string pagina = s[3]; H.Boton(s[0], bx, y, k, k, k / 2, .13, op, delegate { H.Cerrar(); Process.Start(pagina); }); H.Simbolo(s[1], 19, bx + k / 2, y + k / 2, op); H.Texto(s[2], 11, 90 * e, bx + k / 2, y + k + 11 * e, .5, .75 * op); bx += paso; }
            H.G.Recortar(Rectangle.Empty);
        }
    }

    sealed partial class Dock
    {
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
        Rapidos rapidos; bool despierto; public uint AntesDespierto;
        public Rapidos RapidosDe { get { return rapidos; } }
        void PrepararMas()
        {
            rapidos = new Rapidos(escala, aj, centroControl); centroControl.Mas = rapidos; rapidos.Despierto = delegate { return despierto; }; rapidos.Nocturna = CambiarNoche; rapidos.Molestar = CambiarMolestar; rapidos.Despertar = CambiarDespierto; rapidos.Calor = PonerCalor; Noche.Poner(aj.Noche, aj.Calor);
        }
        void Repintar() { Despertar(); Arribas(); if (HojaAbierta) hoja.Despertar(); }
        void CambiarNoche() { aj.Noche = !aj.Noche; aj.Guardar(); Noche.Poner(aj.Noche, aj.Calor); Repintar(); }
        void PonerCalor(int v) { if (v == aj.Calor) return; aj.Calor = v; Noche.Poner(aj.Noche, v); encaja.Stop(); encaja.Start(); Repintar(); }
        void CambiarMolestar() { aj.NoMolestar = !aj.NoMolestar; aj.Guardar(); if (aj.NoMolestar) CerrarGlobo(); Repintar(); }
        // Solo mientras el dock esta abierto: Windows lo olvida al cerrarse.
        void CambiarDespierto() { despierto = !despierto; AntesDespierto = SetThreadExecutionState(despierto ? 0x80000003 : 0x80000000); Repintar(); }
    }

    static partial class Programa
    {
        // No apaga las radios: solo apunta lo que pediria. La luz nocturna si se ve unos segundos.
        static void PruebaMas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; Ajustes aj = d.AjustesDe; string pedido = "nada"; d.CentroDe_.Mandar = delegate(List<Windows.Devices.Radios.Radio> l, Windows.Devices.Radios.RadioState s) { pedido = s + " a " + l.Count; };
            Action<string> clic = delegate(string id) { h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Mover(new Point(-9999, -9999)); }; Func<Contenido, bool> hay = delegate(Contenido c) { return h.Abierta && h.Actual == c; };
            Func<string, string> color = delegate(string n) { string f = Path.Combine(dir, n + ".png"); h.Cuadro(f); double r = 0, v = 0, a = 0; Rectangle p = h.PanelDe; p.Offset(-h.ZonaDe.X, -h.ZonaDe.Y); using (Bitmap b = new Bitmap(f)) for (int i = 0; i < 40; i++) { Color c = b.GetPixel(p.Left + 130 + i, p.Top + 27); r += c.R; v += c.G; a += c.B; } return (int)(r / 40) + "," + (int)(v / 40) + "," + (int)(a / 40); };
            Func<string> pantalla = delegate { using (Bitmap b = new Bitmap(1, 1)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(Screen.PrimaryScreen.Bounds.Right - 60, 700, 0, 0, b.Size); return b.GetPixel(0, 0).R + "," + b.GetPixel(0, 0).G + "," + b.GetPixel(0, 0).B; } };
            Form fondo = new Form(); fondo.FormBorderStyle = FormBorderStyle.None; fondo.ShowInTaskbar = false; fondo.StartPosition = FormStartPosition.Manual; fondo.BackColor = Color.FromArgb(200, 200, 200); Rectangle m = Screen.PrimaryScreen.Bounds; fondo.Bounds = new Rectangle(m.Right - 700, m.Top + 32, 700, 760);
            en(5000, delegate { fondo.Show(); }); en(500, delegate { TeclaWin.Simular(0x5B, 0x41); });
            en(1500, delegate { log.AppendLine("Windows + A: centro " + hay(d.CentroDe_) + ", con teclado " + h.TieneFoco + ", al frente " + Win.Clase(Win.GetForegroundWindow())); clic("mas"); });
            en(1200, delegate { log.AppendLine("Mas: " + hay(d.RapidosDe) + ", color del vidrio " + color("mas") + ", pantalla " + pantalla()); clic("avion"); log.AppendLine("Modo avion pediria: " + pedido); clic("molestar"); clic("despierto"); });
            en(500, delegate { log.AppendLine("No molestar " + aj.NoMolestar + "; despierto, antes " + d.AntesDespierto.ToString("X")); clic("despierto"); log.AppendLine("Al soltar, estaba " + d.AntesDespierto.ToString("X")); clic("molestar"); clic("nocturna"); });
            en(1500, delegate { log.AppendLine("Luz nocturna " + aj.Noche + ", va " + Noche.Va + ": vidrio " + color("noche") + ", pantalla " + pantalla()); using (Bitmap b = new Bitmap(4, 4, PixelFormat.Format32bppRgb)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(m.Right - 60, 700, 0, 0, b.Size); using (Bitmap n = Noche.Limpiar(new Bitmap(b))) log.AppendLine("Captura corregida: " + n.GetPixel(1, 1)); } clic("nocturna"); });
            en(1500, delegate { log.AppendLine("Apagada: vidrio " + color("fin") + ", pantalla " + pantalla()); clic("volver"); });
            en(900, delegate { log.AppendLine("Volver: centro " + hay(d.CentroDe_)); h.Cuadro(Path.Combine(dir, "centro.png")); TeclaWin.Simular(0x5B, 0x4E); });
            en(1200, delegate { log.AppendLine("Windows + N: calendario " + hay(d.AvisosDe)); TeclaWin.Simular(0x5B, 0x53); });
            en(1200, delegate { log.AppendLine("Windows + S: busqueda " + hay(d.BuscaDe) + ", al frente " + Win.Clase(Win.GetForegroundWindow())); h.Cerrar(); aj.Rapidos = false; log.AppendLine("Teclas sueltas " + (!TeclaWin.AltPulsado)); fondo.Close(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}