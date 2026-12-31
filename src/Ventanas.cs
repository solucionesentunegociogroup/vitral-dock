using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // El acople propio de Windows. Se apaga mientras el dock esta abierto, sin guardarlo en sus ajustes: apagarlo al
    // empezar cada arrastre llega tarde y se veria su guia ademas de la de vidrio.
    static class Acople
    {
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Cambiar(uint a, uint b, IntPtr v, uint f);
        static bool quitado;
        public static bool Activo { get { int v; return Win.SystemParametersInfo(0x90, 0, out v, 0) && v != 0; } }
        public static void Poner(bool si) { Cambiar(0x91, si ? 1u : 0u, IntPtr.Zero, 0); }
        // Lo que la persona tiene guardado en Windows; sin valor, esta encendido.
        public static void Reponer() { object o = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "DockMoving", "1"); if (!Activo && (o == null || o.ToString() != "0")) Poner(true); }
        public static void Quitar() { if (Activo) { quitado = true; Poner(false); } }
        public static void Devolver() { if (quitado) { quitado = false; Poner(true); } }
    }

    // Lamina de vidrio que ensena donde quedara la ventana. Va justo detras de la que se arrastra.
    sealed class Guia : Pincel
    {
        readonly Lienzo lienzo = new Lienzo(); readonly bool animar; readonly Func<Estilo> estilo; readonly Action despertar; readonly Stopwatch reloj = Stopwatch.StartNew(); double antes;
        readonly Muelle x = new Muelle(0, 340, 37), y = new Muelle(0, 340, 37), w = new Muelle(0, 340, 37), h = new Muelle(0, 340, 37), ver = new Muelle(0, 260, 33); Captura captura; Rectangle monitor; int pendiente; public bool Activa, Puesta;
        public Guia(Grafico padre, double escala, bool animar, Func<Estilo> estilo, Action despertar)
        {
            this.animar = animar; this.estilo = estilo; this.despertar = despertar; lienzo.Bounds = new Rectangle(0, 0, 64, 64); IntPtr v = lienzo.Handle; Win.SetLayeredWindowAttributes(v, 0, 255, 2); Win.SetWindowDisplayAffinity(v, 0x11); Preparar(new Grafico(v, 64, 64, padre), escala);
        }
        Rectangle Meta { get { return new Rectangle((int)x.Meta, (int)y.Meta, (int)w.Meta, (int)h.Meta); } }
        public void Mostrar(Rectangle r, Rectangle pantalla, Point desde, IntPtr delante)
        {
            if (captura == null || pantalla != monitor)
            {
                if (captura != null) captura.Dispose(); monitor = pantalla; G.Redimensionar(monitor.Width, monitor.Height); G.FondoListo = false; double g = 60 * E; x.Fijar(desde.X - monitor.X - g / 2); y.Fijar(desde.Y - monitor.Y - g / 2); w.Fijar(g); h.Fijar(g); ver.Fijar(0);
                captura = new Captura(G, Win.MonitorFromPoint(new Point(monitor.X + 5, monitor.Y + 5), 1), 33, Llego);
            }
            Win.SetWindowPos(lienzo.Handle, delante, monitor.X, monitor.Y, monitor.Width, monitor.Height, 0x50);
            double m = 7 * E; x.Meta = r.X - monitor.X + m; y.Meta = r.Y - monitor.Y + m; w.Meta = r.Width - 2 * m; h.Meta = r.Height - 2 * m; ver.Meta = 1; Puesta = true; Despertar();
        }
        public void Ocultar() { if (!Puesta) return; Puesta = false; ver.Meta = 0; Despertar(); }
        void Despertar() { Activa = true; despertar(); }
        void Llego()
        {
            if (System.Threading.Interlocked.Exchange(ref pendiente, 1) != 0) return;
            try { lienzo.BeginInvoke((Action)delegate { pendiente = 0; if (captura == null) return; Rectangle r = Meta; r.Inflate(30, 30); captura.Recoger(new Destino(G, new Rectangle(0, 0, monitor.Width, monitor.Height), r, Despertar)); }); } catch (InvalidOperationException) { }
        }
        readonly Ritmo compas = new Ritmo();
        public void Cuadro(string guardar)
        {
            compas.En(monitor); double t = reloj.Elapsed.TotalSeconds, dt = compas.Paso(t, Activa && t - antes < .1); antes = t; if (captura == null || (!G.FondoListo && Puesta)) { Activa = false; return; }
            bool vivo = x.Paso(dt) | y.Paso(dt) | w.Paso(dt) | h.Paso(dt) | ver.Paso(dt); if (!animar) { foreach (Muelle q in new[] { x, y, w, h, ver }) q.Fijar(q.Meta); vivo = false; }
            if (!Puesta && ver.X < .03) { captura.Dispose(); captura = null; Win.ShowWindow(lienzo.Handle, 0); G.Redimensionar(64, 64); Activa = false; return; }
            Estilo es = estilo(); Escena e = new Escena(); e.Opacidad = (float)Math.Max(0, Math.Min(1, ver.X)); e.DockX = (float)x.X; e.DockY = (float)y.X; e.DockW = (float)Math.Max(8, w.X); e.DockH = (float)Math.Max(8, h.X);
            e.Radio = (float)(18 * E); e.Borde = (float)(es.Borde * E); e.Curvatura = (float)(es.Curvatura * E); e.Brillo = es.Brillo; e.Dispersion = es.Dispersion; e.LuzX = -.45f; e.LuzY = -.86f; e.Tinte = .10f; e.Contraste = 1;
            Rectangle uso = Rectangle.FromLTRB((int)(x.X - 30 * E), (int)(y.X - 30 * E), (int)(x.X + w.X + 30 * E), (int)(y.X + h.X + 30 * E)); G.Empezar(e, (float)(12 * E), uso);
            if (guardar != null) G.Guardar(guardar); G.Presentar(); Activa = vivo;
        }
    }

    sealed partial class Dock
    {
        sealed class Puesto { public Size Antes, Ahora; }
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
        static bool Boton { get { return (GetAsyncKeyState(1) & 0x8000) != 0 || (GetAsyncKeyState(2) & 0x8000) != 0; } }
        Guia guia; IntPtr llevada; Rectangle destino; int tercio = -1, suelto; readonly Timer sigue = new Timer(); readonly Dictionary<IntPtr, Puesto> puestos = new Dictionary<IntPtr, Puesto>();
        public Guia GuiaDe { get { return guia; } }
        public Rectangle DestinoDe { get { return destino; } }
        void PrepararGuia()
        {
            guia = new Guia(g, escala, animar, delegate { return Estilo.De(aj); }, Empujar); PonerBordes(aj.Bordes);
            // Si no llega el aviso de que se solto, a la media ventana de tiempo se cancela.
            sigue.Interval = 15; sigue.Tick += delegate { suelto = Boton ? 0 : suelto + 1; if (suelto > 60) Acabar(Cursor.Position, false); else Seguir(Cursor.Position); };
        }
        public void PonerBordes(bool si) { aj.Bordes = si; if (si) { Vigilante(); Acople.Quitar(); } else Acople.Devolver(); }
        void Arrastre(bool empieza, IntPtr h)
        {
            if (!empieza) { if (h == llevada) Acabar(Cursor.Position, !Boton); return; } // Con Escape el boton sigue pulsado.
            if (Llevar(h, Estira())) { suelto = 0; sigue.Start(); }
        }
        [StructLayout(LayoutKind.Sequential)] struct Puntero { public int N, Visible; public IntPtr H; public Point P; }
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref Puntero p);
        [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr m, IntPtr n);
        // Al cambiar el tamano el puntero es una flecha doble. Su posicion no sirve: en un gesto rapido ya esta lejos.
        static bool Estira()
        {
            Puntero p = new Puntero(); p.N = Marshal.SizeOf(typeof(Puntero)); if (!GetCursorInfo(ref p)) return false; for (int i = 32642; i <= 32645; i++) if (LoadCursor(IntPtr.Zero, (IntPtr)i) == p.H) return true; return false;
        }
        public bool Llevar(IntPtr h, bool estira)
        {
            if (estira || !aj.Bordes || completa || cerrando || ((long)Win.GetWindowLongPtr(h, -16) & 0x40000) == 0) return false;
            llevada = h; destino = Rectangle.Empty; tercio = -1; Acople.Quitar(); return true;
        }
        public void Seguir(Point p)
        {
            Screen s = Screen.FromPoint(p); Rectangle z = Borde(p, s.Bounds, s.WorkingArea); if (z == destino) return;
            destino = z; if (z.IsEmpty) guia.Ocultar(); else guia.Mostrar(z, s.Bounds, p, llevada);
        }
        static Rectangle Parte(Rectangle a, int c0, int c1, int cs, int f0, int f1, int fs) { return Rectangle.FromLTRB(a.X + a.Width * c0 / cs, a.Y + a.Height * f0 / fs, a.X + a.Width * c1 / cs, a.Y + a.Height * f1 / fs); }
        // Lados: mitades, y cerca de las esquinas cuartos. Arriba: toda la pantalla. Abajo: tercios, o dos si se pasa al de al lado.
        Rectangle Borde(Point p, Rectangle b, Rectangle a)
        {
            int m = (int)(10 * escala); bool iz = p.X < b.Left + m, de = p.X >= b.Right - m; double f = (p.Y - b.Top) / (double)b.Height;
            if (iz || de) { tercio = -1; int c = de ? 1 : 0; return f < .22 ? Parte(a, c, c + 1, 2, 0, 1, 2) : f > .78 ? Parte(a, c, c + 1, 2, 1, 2, 2) : Parte(a, c, c + 1, 2, 0, 1, 1); }
            if (p.Y < b.Top + m) { tercio = -1; return a; }
            if (p.Y < b.Bottom - m) { tercio = -1; return Rectangle.Empty; }
            int i = Math.Min(2, (p.X - b.Left) * 3 / b.Width); if (tercio < 0 || Math.Abs(i - tercio) > 1) tercio = i; return Parte(a, Math.Min(i, tercio), Math.Max(i, tercio) + 1, 3, 0, 1, 1);
        }
        public void Acabar(Point p, bool vale)
        {
            sigue.Stop(); IntPtr h = llevada; Rectangle z = destino; llevada = IntPtr.Zero; destino = Rectangle.Empty; tercio = -1; guia.Ocultar(); if (!vale || h == IntPtr.Zero) return;
            Rectangle r = Win.Marco(h); if (r.IsEmpty) return; Puesto q; if (puestos.TryGetValue(h, out q) && q.Ahora != r.Size) { puestos.Remove(h); q = null; }
            if (z.IsEmpty)
            {
                // Al sacarla de su sitio recupera el tamano que tenia, con el raton en el mismo punto de la barra de titulo.
                if (q == null || p.Y < r.Top || p.Y > r.Bottom) return; puestos.Remove(h); double k = Math.Max(0, Math.Min(1, (p.X - r.X) / (double)r.Width));
                Win.Colocar(h, new Rectangle((int)(p.X - q.Antes.Width * k), r.Y, q.Antes.Width, q.Antes.Height)); return;
            }
            if (z == Screen.FromPoint(p).WorkingArea) { Win.ShowWindow(h, 3); return; }
            foreach (IntPtr v in new List<IntPtr>(puestos.Keys)) if (!Win.IsWindowVisible(v)) puestos.Remove(v);
            Size a = q == null ? r.Size : q.Antes; Win.Colocar(h, z); q = new Puesto(); q.Antes = a; q.Ahora = Win.Marco(h).Size; puestos[h] = q;
        }
    }

    static partial class Programa
    {
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
        // Ventana aparte para las pruebas: se cierra sola.
        static void VentanaDePrueba()
        {
            Win.SetProcessDpiAwarenessContext((IntPtr)(-4)); Rectangle m = Screen.PrimaryScreen.WorkingArea; Form f = new Form(); f.Text = "Prueba de ventana"; f.TopMost = true; f.BackColor = Color.SteelBlue; f.StartPosition = FormStartPosition.Manual; f.Bounds = new Rectangle(m.X + m.Width / 2 - 450, m.Y + m.Height / 2 - 300, 900, 600);
            Timer t = new Timer(); t.Interval = 60000; t.Tick += delegate { f.Close(); }; t.Start(); Application.Run(f);
        }
        // Primero sin raton. Despues mueve el raton de verdad, solo sobre su propia ventana.
        static void PruebaVentanas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Rectangle m = Screen.PrimaryScreen.Bounds; Process otro = null; IntPtr h = IntPtr.Zero; Rectangle nace = Rectangle.Empty; Point raton = Cursor.Position; bool abajo = false; Func<Point> titulo = delegate { Rectangle r = Win.Marco(h); return new Point(r.X + r.Width / 3, r.Y + 16); };
            Action<string, Point> ve = delegate(string n, Point p) { d.Seguir(p); log.AppendLine("  " + n + ": " + d.DestinoDe); };
            en(5000, delegate { otro = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--ventana") { UseShellExecute = false }); });
            en(1500, delegate { otro.Refresh(); h = otro.MainWindowHandle; if (h == IntPtr.Zero) throw new InvalidOperationException("La ventana no se abrió"); nace = Win.Marco(h); log.AppendLine("Libre " + Screen.PrimaryScreen.WorkingArea + ", ventana " + nace + ", acople de Windows " + Acople.Activo);
                log.AppendLine("Por el titulo: guia " + d.Llevar(h, false) + ", acople de Windows " + Acople.Activo);
                int cx = m.X + m.Width / 2, cy = m.Y + m.Height / 2; ve("centro", new Point(cx, cy)); ve("arriba izquierda", new Point(m.X, m.Y)); ve("abajo izquierda", new Point(m.X, m.Bottom - 1)); ve("arriba derecha", new Point(m.Right - 1, m.Y + 20)); ve("abajo derecha", new Point(m.Right - 1, m.Bottom - 20)); ve("arriba", new Point(cx, m.Y));
                ve("centro", new Point(cx, cy)); ve("abajo a la izquierda", new Point(m.X + 300, m.Bottom - 1)); ve("pasando al centro", new Point(cx, m.Bottom - 1)); ve("hasta la derecha", new Point(m.Right - 300, m.Bottom - 1)); ve("derecha", new Point(m.Right - 1, cy)); });
            en(120, delegate { d.GuiaDe.Cuadro(Path.Combine(dir, "nace.png")); });
            en(900, delegate { d.GuiaDe.Cuadro(Path.Combine(dir, "mitad.png")); d.Seguir(new Point(m.X + m.Width / 2, m.Bottom - 1)); });
            en(900, delegate { d.GuiaDe.Cuadro(Path.Combine(dir, "tercio.png")); d.Acabar(new Point(m.X + m.Width / 2, m.Bottom - 1), false); });
            en(700, delegate { log.AppendLine("Cancelado: en su sitio " + (Win.Marco(h) == nace) + ", guia escondida " + !d.GuiaDe.Puesta + ", acople de Windows " + Acople.Activo); });
            bool borde = false; int pasosRaton = 20; Action<Point, string> llevar = delegate(Point fin, string foto)
            {
                Point ini = Point.Empty; bool lado = borde; int P = pasosRaton; en(300, delegate { ini = titulo(); if (lado) ini = new Point(Win.Marco(h).X - 3, ini.Y + 250); SetCursorPos(ini.X, ini.Y); if (Win.GetAncestor(WindowFromPoint(ini), 2) != h) throw new InvalidOperationException("Hay otra ventana encima"); mouse_event(2, 0, 0, 0, IntPtr.Zero); abajo = true; });
                for (int i = 1; i <= P; i++) { int k = i; en(16, delegate { SetCursorPos(ini.X + (fin.X - ini.X) * k / P, ini.Y + (fin.Y - ini.Y) * k / P); }); }
                en(700, delegate { log.AppendLine("  arrastrando: pedido " + fin + ", raton " + Cursor.Position + ", destino " + d.DestinoDe + ", acople de Windows " + Acople.Activo); if (foto != null) Pantalla(Path.Combine(dir, foto + ".png"), m); mouse_event(4, 0, 0, 0, IntPtr.Zero); abajo = false; });
            };
            llevar(new Point(m.X, m.Y + m.Height / 2), "a-la-izquierda"); en(900, delegate { log.AppendLine("Raton a la izquierda: " + Win.Marco(h) + ", acople de Windows " + Acople.Activo); });
            llevar(new Point(m.X + m.Width / 2, m.Y + 400), null); en(700, delegate { log.AppendLine("Sacarla: " + Win.Marco(h) + ", tamano de antes " + (Win.Marco(h).Size == nace.Size)); });
            borde = true; llevar(new Point(m.X, m.Y + 700), null); borde = false; en(700, delegate { log.AppendLine("Tirar del lado hasta el borde: " + Win.Marco(h) + ", sin guia y mas ancha " + (Win.Marco(h).Width > 1200)); Win.Colocar(h, nace); });
            pasosRaton = 3; llevar(new Point(m.Right - 1, m.Y + 3), null); pasosRaton = 20; en(700, delegate { log.AppendLine("Raton a la esquina: " + Win.Marco(h)); });
            llevar(new Point(m.X + m.Width / 2, m.Y + 1), "arriba"); en(700, delegate { log.AppendLine("Raton arriba: maximizada " + Win.IsZoomed(h)); });
            llevar(new Point(m.X + 200, m.Bottom - 2), null); en(700, delegate { log.AppendLine("Raton abajo desde maximizada: " + Win.Marco(h)); d.PonerBordes(false); });
            llevar(new Point(m.X, m.Y + m.Height / 2), "apagado"); en(900, delegate { log.AppendLine("Apagado en ajustes, lo hace Windows: " + Win.Marco(h) + ", acople de Windows " + Acople.Activo); });
            Action fin_ = delegate { if (abajo) mouse_event(4, 0, 0, 0, IntPtr.Zero); abajo = false; SetCursorPos(raton.X, raton.Y); if (otro != null && !otro.HasExited) otro.CloseMainWindow(); }; Application.ApplicationExit += delegate { fin_(); };
            en(300, delegate { Barra.Teclas(0x1B); fin_(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}