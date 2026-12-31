using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // Que pantallas hay y como se reparten. Usa las mismas ordenes que el panel de Windows.
    static class Pantallas
    {
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out uint rutas, out uint modos);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref uint rutas, [Out] byte[] r, ref uint modos, [Out] byte[] m, IntPtr nada);
        [DllImport("user32.dll", EntryPoint = "QueryDisplayConfig")] static extern int Reparto(uint f, ref uint rutas, [Out] byte[] r, ref uint modos, [Out] byte[] m, out int cual);
        [DllImport("user32.dll")] static extern int SetDisplayConfig(uint rutas, IntPtr r, uint modos, IntPtr m, uint f);
        const int Ruta = 72, Modo = 64; static readonly uint[] Orden = { 1, 2, 4, 8 }; // Solo esta, duplicar, extender, solo la segunda.
        // Conectadas, aunque ahora no se usen.
        public static int Conectadas()
        {
            uint n, m; if (GetDisplayConfigBufferSizes(1, out n, out m) != 0) return 1; byte[] r = new byte[n * Ruta], q = new byte[m * Modo]; if (QueryDisplayConfig(1, ref n, r, ref m, q, IntPtr.Zero) != 0) return 1;
            HashSet<string> s = new HashSet<string>(); for (int i = 0; i < n; i++) if (BitConverter.ToInt32(r, i * Ruta + 60) != 0) s.Add(BitConverter.ToInt64(r, i * Ruta + 20) + "-" + BitConverter.ToInt32(r, i * Ruta + 28)); return Math.Max(1, s.Count);
        }
        // De 0 a 3, o -1 si Windows no lo dice.
        public static int Actual()
        {
            uint n, m; int c; if (GetDisplayConfigBufferSizes(4, out n, out m) != 0) return -1; byte[] r = new byte[n * Ruta], q = new byte[m * Modo]; return Reparto(4, ref n, r, ref m, q, out c) != 0 ? -1 : Array.IndexOf(Orden, (uint)c);
        }
        public static int Poner(int i) { return SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, 0x80 | Orden[i]); }
        // Pregunta si se podria, sin cambiar nada.
        public static int Probar(int i) { return SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, 0x40 | Orden[i]); }
    }

    sealed class Proyectar : Contenido
    {
        static readonly float[] Acento = { .04f, .48f, 1f }; static readonly string[] Nombres = { "Solo esta", "Duplicar", "Extender", "Solo la segunda" }, Detalles = { "La otra se apaga", "Lo mismo en las dos", "Más espacio", "Esta se apaga" };
        readonly double e; readonly Control hilo; public int Marca, Ahora = -1, Hay = 1; public string Fallo = ""; bool ocupado; const double W = 124, A = 132;
        public Func<int> Contar = Pantallas.Conectadas, Leer = Pantallas.Actual; public Func<int, int> Poner = Pantallas.Poner; public Action Volver;
        public Proyectar(double escala, Control hilo) { e = escala; this.hilo = hilo; }
        public override double Ancho { get { return (4 * W + 3 * 10 + 40) * e; } }
        public override double Alto { get { return (58 + A + 62) * e; } }
        public override bool Flota { get { return true; } }
        public override void AlAbrir() { Mirar(); }
        public override void AlCerrar() { Fallo = ""; }
        public void Mirar() { Hay = Contar(); Ahora = Leer(); Marca = Math.Max(0, Ahora); if (H != null && H.Actual == this) H.Despertar(); }
        bool Vale(int i) { return Hay > 1 && !ocupado || i == Ahora; }
        public void Mover(int d) { if (Hay > 1) { Marca = (Marca + d + 4) % 4; H.Despertar(); } }
        public override void Tecla(Keys k) { if (k == Keys.Left) Mover(-1); else if (k == Keys.Right || k == Keys.Tab) Mover(1); else if (k == Keys.Enter) Elegir(Marca); }
        // Se cierra antes de cambiar: el panel puede estar en la pantalla que se va a apagar.
        void Elegir(int i)
        {
            if (!Vale(i)) return; H.Cerrar(); if (i == Ahora) return; ocupado = true;
            ThreadPool.QueueUserWorkItem(delegate { int r = Poner(i); try { hilo.BeginInvoke((Action)delegate { ocupado = false; if (r == 0) return; Fallo = "Windows no pudo cambiarlo (" + r + ")"; Volver(); }); } catch (InvalidOperationException) { } });
        }
        void Dibujo(int i, double cx, double cy, double op)
        {
            double w = 36 * e, h = 25 * e, r = 4 * e, s = i == 1 ? 9 * e : 20 * e; Action<double, double, bool> una = delegate(double x, double y, bool si) { H.Fondo(x - w / 2, y - h / 2, w, h, r, (si ? .95 : .20) * op, si ? Acento : null); };
            if (i == 1) { una(cx - s, cy - 5 * e, true); H.Fondo(cx + s - w / 2 - 2 * e, cy + 5 * e - h / 2 - 2 * e, w + 4 * e, h + 4 * e, r + 2 * e, .55 * op, Grafico.Pozo); una(cx + s, cy + 5 * e, true); }
            else { una(cx - s, cy, i != 3); una(cx + s, cy, i != 0); }
        }
        public override void Pintar(double x, double y, double op)
        {
            H.G.Recortar(new Rectangle((int)x, (int)y, (int)Ancho, (int)Math.Ceiling(Alto))); H.Texto("Proyectar", 17, 300 * e, x + 26 * e, y + 31 * e, 0, op); double c = 30 * e, cx = x + Ancho - c - 18 * e; H.Boton("cerrar", cx, y + 16 * e, c, c, c / 2, .10, op, H.Cerrar); H.Simbolo("\uE711", 11, cx + c / 2, y + 31 * e, op);
            double bx = x + 20 * e, by = y + 58 * e, w = W * e, a = A * e;
            for (int i = 0; i < 4; i++)
            {
                int q = i; double o = op * (Vale(i) ? 1 : .38); H.Boton("modo" + i, bx, by, w, a, 20 * e, i == Marca ? .20 : .08, op, delegate { Marca = q; Elegir(q); });
                Dibujo(i, bx + w / 2, by + 42 * e, o); H.Texto(Nombres[i], 13, w - 8 * e, bx + w / 2, by + 86 * e, .5, o); H.Texto(i == Ahora ? "En uso" : Detalles[i], 11, w - 8 * e, bx + w / 2, by + 106 * e, .5, (i == Ahora ? .95 : .6) * o); bx += w + 10 * e;
            }
            string t = Fallo != "" ? Fallo : Hay > 1 ? Hay + " pantallas conectadas" : "Conecta otra pantalla para usar las demás opciones"; double py = y + Alto - 31 * e, ew = H.Medida("Ajustes de pantalla", 12.5, 200 * e) + 28 * e;
            H.Texto(t, 12.5, Ancho - ew - 60 * e, x + 26 * e, py, 0, .75 * op); H.Boton("ajustes", x + Ancho - ew - 20 * e, py - 16 * e, ew, 32 * e, 16 * e, .12, op, delegate { H.Cerrar(); try { Process.Start("ms-settings:display"); } catch (Win32Exception) { } }); H.Texto("Ajustes de pantalla", 12.5, 200 * e, x + Ancho - ew / 2 - 20 * e, py, .5, op); H.G.Recortar(Rectangle.Empty);
        }
    }

    sealed partial class Dock
    {
        Proyectar proyectar;
        public Proyectar ProyectarDe { get { return proyectar; } }
        // Pulsar otra vez Windows + P pasa a la siguiente opcion, como en Windows.
        public void Proyectar()
        {
            if (cerrando || completa || lamina != null) return; if (HojaAbierta && hoja.Actual == proyectar) { proyectar.Mover(1); return; }
            proyectar.Volver = Proyectar; Flotar(proyectar);
        }
    }

    static partial class Programa
    {
        // No cambia las pantallas: pregunta a Windows sin aplicar y finge una segunda para el resto.
        static void PruebaProyectar(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Proyectar p = d.ProyectarDe; Hoja h = d.HojaDe; List<int> pedidos = new List<int>(); int responde = 0, finge = 2; d.AjustesDe.Recorte = true; p.Poner = delegate(int i) { lock (pedidos) pedidos.Add(i); return responde; }; Action tecla = delegate { TeclaWin.Simular(0x5B, 0x50); };
            Action<string> clic = delegate(string id) { h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); }; Func<string> como = delegate { return "abierto " + (h.Abierta && h.Actual == p) + ", marcada " + p.Marca + ", pedidos [" + string.Join(",", pedidos.ConvertAll(delegate(int i) { return i.ToString(); }).ToArray()) + "]"; };
            en(5000, delegate { log.AppendLine("De verdad: conectadas " + Pantallas.Conectadas() + ", en uso " + Pantallas.Actual()); for (int i = 0; i < 4; i++) log.AppendLine("  se podria " + i + ": codigo " + Pantallas.Probar(i)); tecla(); });
            en(1200, delegate { log.AppendLine("Windows + P: " + como() + ", con teclado " + h.TieneFoco + ", el de Windows abierto " + (Process.GetProcessesByName("DisplaySwitch").Length > 0)); h.Cuadro(Path.Combine(dir, "una.png")); if (p.Hay < 2) { clic("modo2"); log.AppendLine("Con una sola, Extender no hace nada: " + como()); } h.Cerrar(); });
            en(900, delegate { p.Contar = delegate { return 2; }; p.Leer = delegate { return finge; }; tecla(); });
            en(1200, delegate { log.AppendLine("Con dos fingidas: " + como()); h.Mover(new Point(-9999, -9999)); h.Cuadro(Path.Combine(dir, "dos.png")); tecla(); });
            en(500, delegate { log.AppendLine("Otra vez Windows + P: " + como()); TeclaWin.Simular(0x25); TeclaWin.Simular(0x25); });
            en(500, delegate { log.AppendLine("Dos a la izquierda: " + como()); TeclaWin.Simular(0x0D); });
            en(900, delegate { log.AppendLine("Intro: " + como()); finge = 1; tecla(); });
            en(1200, delegate { clic("modo1"); }); en(700, delegate { log.AppendLine("Clic en la que esta en uso, solo cierra: " + como()); responde = 31; tecla(); });
            en(1200, delegate { clic("modo3"); }); en(1500, delegate { log.AppendLine("Si Windows falla: " + como() + ", dice <" + p.Fallo + ">"); h.Cuadro(Path.Combine(dir, "fallo.png")); TeclaWin.Simular(0x1B); });
            en(800, delegate { log.AppendLine("Esc: " + como()); d.PulsaArriba("control", 0); }); en(1300, delegate { clic("proyectar"); });
            en(1200, delegate { log.AppendLine("Desde el centro de control: " + como() + ", sin fallo anterior " + (p.Fallo == "")); h.Cerrar(); log.AppendLine("Al terminar: conectadas " + Pantallas.Conectadas() + ", en uso " + Pantallas.Actual() + ", pantalla " + Screen.PrimaryScreen.Bounds.Size); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}