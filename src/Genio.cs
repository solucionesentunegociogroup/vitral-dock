using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // La animacion de Windows al minimizar se apaga ventana por ventana: si no, se verian las dos. Apagarla para todo dejaba tambien sin animacion abrir una ventana nueva.
    static class Encoge
    {
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Cambiar(uint a, uint b, [In, Out] int[] v, uint f);
        const string Marca = "VitralQuieta"; delegate bool Una(IntPtr h, IntPtr p); static readonly Dictionary<IntPtr, int> nuevas = new Dictionary<IntPtr, int>();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);
        [DllImport("user32.dll")] static extern bool EnumWindows(Una f, IntPtr p);
        // La entrada de Windows sobra si la ventana sale de su icono.
        public static void Entrada(IntPtr h, bool si) { if (si && GetProp(h, Marca) != IntPtr.Zero) return; int v = si ? 0 : 1; Win.DwmSetWindowAttribute(h, 3, ref v, 4); }
        // Se espera a que termine de abrirse, para no cortarle esa animacion.
        public static void Quietar(IntPtr h) { if (h != IntPtr.Zero && !nuevas.ContainsKey(h) && GetProp(h, Marca) == IntPtr.Zero) nuevas[h] = Environment.TickCount; }
        public static void Avanzar() { if (nuevas.Count > 0) foreach (IntPtr h in new List<IntPtr>(nuevas.Keys)) if (unchecked(Environment.TickCount - nuevas[h]) > 700) { nuevas.Remove(h); int v = 1; if (SetProp(h, Marca, (IntPtr)1)) Win.DwmSetWindowAttribute(h, 3, ref v, 4); } }
        public static bool Activo { get { int[] v = { 8, 0 }; return Cambiar(0x48, 8, v, 0) && v[1] != 0; } }
        static void Poner(bool si) { Cambiar(0x49, 8, new[] { 8, si ? 1 : 0 }, 0); }
        // Lo que la persona tiene guardado en Windows; sin valor, esta encendida.
        public static bool Guardado { get { object o = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop\WindowMetrics", "MinAnimate", "1"); return o == null || o.ToString() != "0"; } }
        public static void Reponer() { if (!Activo && Guardado) Poner(true); Devolver(); }
        public static void Devolver() { nuevas.Clear(); EnumWindows(delegate(IntPtr h, IntPtr p) { if (GetProp(h, Marca) != IntPtr.Zero) { int v = 0; Win.DwmSetWindowAttribute(h, 3, ref v, 4); RemoveProp(h, Marca); } return true; }, IntPtr.Zero); }
    }

    // La ventana se estira hacia su icono y se cuela en el. Windows presta una imagen de la ventana ya minimizada y Malla la dobla.
    sealed class Genio
    {
        // Tiras: vistas de Windows. Una tapa el hueco mientras llega la imagen; si no llega, varias hacen el efecto a la antigua.
        sealed class Vuelo { public IntPtr V; public IntPtr[] Tiras; public Size Fuente; public Point Borde; public Rectangle De; public PointF A; public double Ancho, P, Nace; public int Hacia, Vistos; public long Fin; public bool Viejo, Abre; public Textura Foto; }
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        readonly Lienzo lienzo = new Lienzo(), taller = new Lienzo(); readonly List<Vuelo> vuelos = new List<Vuelo>(); readonly Dictionary<IntPtr, Rectangle[]> marcos = new Dictionary<IntPtr, Rectangle[]>(); readonly Stopwatch reloj = Stopwatch.StartNew(); Rectangle zona;
        readonly Ritmo compas = new Ritmo(); public int Cuadros, Hechos; public double Preparar, Largo; public uint Aviso; public int Espera = -1; double inicio; Size cabe; Thread hilo;
        // Solo del hilo del efecto: la vista que esta en el taller y desde cuando.
        Malla malla; Vuelo puesto; IntPtr mini, lamina_; bool vaciando = true; double cambio;
        public static Action<string, double> Mide; public static bool Quieto, SinMalla; const double Dura = .42, Vuelve = .36; const int Varias = 4; // Quieto y SinMalla son para las pruebas.
        public string Fallo = "";
        public Genio() { lienzo.Bounds = new Rectangle(0, 0, 64, 64); Win.SetLayeredWindowAttributes(lienzo.Handle, 0, 255, 2); Win.SetLayeredWindowAttributes(taller.Handle, 0, 255, 2); }
        public int Cuantos { get { lock (vuelos) return vuelos.Count; } }
        public bool SeVe { get { return Win.IsWindowVisible(lienzo.Handle); } }
        // El taller mide como la pantalla mayor, para que quepa cualquier ventana.
        void Taller()
        {
            Size m = Size.Empty; foreach (Screen s in Screen.AllScreens) m = new Size(Math.Max(m.Width, s.Bounds.Width), Math.Max(m.Height, s.Bounds.Height)); if (m == cabe) return; cabe = m;
            Win.SetWindowPos(taller.Handle, (IntPtr)1, -30000, -30000, m.Width, m.Height, 0x50);
        }
        public void Encender() { if (hilo != null) return; Taller(); IntPtr a = lienzo.Handle, b = taller.Handle; hilo = new Thread((ThreadStart)delegate { Volar(a, b); }); hilo.IsBackground = true; hilo.Priority = ThreadPriority.AboveNormal; hilo.Name = "Genio"; hilo.Start(); }
        // Donde estaba cada ventana: una vez minimizada, Windows ya no lo dice. Tambien cuanto ocupa su borde invisible, que la imagen si trae.
        public void Anotar(IntPtr h)
        {
            if (h == IntPtr.Zero || Win.IsIconic(h)) return; Win.RECT w; Rectangle[] ya; Win.GetWindowRect(h, out w); if (marcos.TryGetValue(h, out ya) && ya[1] == Rectangle.FromLTRB(w.L, w.T, w.R, w.B)) return; Rectangle r = Win.Marco(h); if (r.Width < 40 || r.Height < 30) return; // Si no se ha movido, ya esta apuntada.
            if (marcos.Count > 200) foreach (IntPtr v in new List<IntPtr>(marcos.Keys)) if (!Win.IsWindowVisible(v)) marcos.Remove(v); marcos[h] = new[] { r, Rectangle.FromLTRB(w.L, w.T, w.R, w.B) };
        }
        static bool Poner(Vuelo f, IntPtr donde, int n)
        {
            f.Tiras = new IntPtr[n]; for (int i = 0; i < n; i++) if (Win.DwmRegisterThumbnail(donde, f.V, out f.Tiras[i]) < 0) { f.Tiras[i] = IntPtr.Zero; Quitar(f); return false; } return true;
        }
        static void Quitar(Vuelo f) { if (f.Tiras != null) foreach (IntPtr t in f.Tiras) if (t != IntPtr.Zero) Win.DwmUnregisterThumbnail(t); f.Tiras = null; }
        static void Soltar(Vuelo f) { if (f.Abre) Naciente.Destapar(f.V); Quitar(f); Grafico.Soltar(ref f.Foto); }
        Vuelo Hacer(IntPtr h, PointF a, double ancho, IntPtr debajo)
        {
            Rectangle[] m; if (vuelos.Count >= Varias || !marcos.TryGetValue(h, out m)) return null; double t = reloj.Elapsed.TotalMilliseconds; Taller();
            Vuelo f = new Vuelo(); f.V = h; f.De = m[0]; f.A = a; f.Ancho = ancho; f.Nace = t; f.Borde = new Point(Math.Max(0, m[0].X - m[1].X), Math.Max(0, m[0].Y - m[1].Y));
            if (vuelos.Count == 0) { zona = SystemInformation.VirtualScreen; inicio = reloj.Elapsed.TotalSeconds; Cuadros = 0; Win.SetWindowPos(lienzo.Handle, debajo, zona.X, zona.Y, zona.Width, zona.Height, 0x50); }
            if (!Poner(f, lienzo.Handle, 1) || Win.DwmQueryThumbnailSourceSize(f.Tiras[0], out f.Fuente) < 0 || f.Fuente.Width < 2 || f.Fuente.Height < 2) { Soltar(f); Vacio(); return null; }
            // Si cambio de tamano sin que se notara, manda el de su ultima imagen.
            if (Math.Abs(f.Fuente.Width - m[0].Width) > 24 || Math.Abs(f.Fuente.Height - m[0].Height) > 24) { f.De.Size = f.Fuente; f.Borde = Point.Empty; }
            vuelos.Add(f); Hechos++; Preparar = reloj.Elapsed.TotalMilliseconds - t; return f;
        }
        public bool Encoger(IntPtr h, PointF a, double ancho, IntPtr debajo)
        {
            lock (vuelos)
            {
                Vuelo f = vuelos.Find(delegate(Vuelo x) { return x.V == h; }); if (f != null) { if (f.Fin != 0 || f.Abre) { Soltar(f); vuelos.Remove(f); } else { f.Hacia = 1; return true; } }
                f = Hacer(h, a, ancho, debajo); if (f == null) return false; f.Hacia = 1; Dibujar(f); Espera = Aviso == 0 ? -1 : Environment.TickCount - (int)Aviso; Monitor.PulseAll(vuelos); return true;
            }
        }
        public bool Sacar(IntPtr h, PointF a, double ancho, IntPtr debajo)
        {
            lock (vuelos)
            {
                Vuelo f = vuelos.Find(delegate(Vuelo x) { return x.V == h; }); if (f != null) { f.Hacia = -1; return true; } // A medio camino: da la vuelta.
                f = Hacer(h, a, ancho, debajo); if (f == null) return false; f.Hacia = -1; f.P = 1; Dibujar(f); Monitor.PulseAll(vuelos); return true;
            }
        }
        // Una ventana recien abierta, ya tapada, crece desde su icono.
        public bool Nacer(IntPtr h, PointF a, double ancho, IntPtr debajo)
        {
            lock (vuelos)
            {
                if (vuelos.Exists(delegate(Vuelo x) { return x.V == h; })) return false; Anotar(h); Vuelo f = Hacer(h, a, ancho, debajo); if (f == null) return false;
                f.Abre = f.Viejo = true; f.Hacia = -1; f.P = 1; Dibujar(f); Monitor.PulseAll(vuelos); return true;
            }
        }
        const double Crece = .38, Respira = 45; // Segundos que tarda, y milisegundos que se le dan para pintarse antes de salir.
        void Crecer(Vuelo f)
        {
            Rectangle m = Win.Marco(f.V); Win.RECT w; if (m.Width > 40 && Win.GetWindowRect(f.V, out w)) { f.De = m; f.Borde = new Point(Math.Max(0, m.X - w.L), Math.Max(0, m.Y - w.T)); Size q; if (f.Tiras.Length > 0 && Win.DwmQueryThumbnailSourceSize(f.Tiras[0], out q) >= 0 && q.Width > 1) f.Fuente = q; } // Algunas se recolocan nada mas abrirse.
            double t = 1 - f.P, k = 1 - Math.Pow(1 - t, 3), s = f.Ancho / Math.Max(1, Math.Max(f.De.Width, f.De.Height)); s = s + (1 - s) * k; double cx = f.A.X + (f.De.X + f.De.Width / 2.0 - f.A.X) * k, cy = f.A.Y + (f.De.Y + f.De.Height / 2.0 - f.A.Y) * k, W = f.De.Width * s, A = f.De.Height * s;
            Win.MINI o = new Win.MINI(); o.Que = 0x1 | 0x2 | 0x4 | 0x8; o.Visible = t > 0 ? 1 : 0; o.Opacidad = (byte)(255 * Suave(t / .3)); o.Donde.L = (int)Math.Round(cx - W / 2) - zona.X; o.Donde.T = (int)Math.Round(cy - A / 2) - zona.Y; o.Donde.R = o.Donde.L + Math.Max(1, (int)Math.Round(W)); o.Donde.B = o.Donde.T + Math.Max(1, (int)Math.Round(A));
            o.Fuente.L = f.Borde.X; o.Fuente.T = f.Borde.Y; o.Fuente.R = Math.Min(f.Fuente.Width, f.Borde.X + f.De.Width); o.Fuente.B = Math.Min(f.Fuente.Height, f.Borde.Y + f.De.Height); foreach (IntPtr v in f.Tiras) Win.DwmUpdateThumbnailProperties(v, ref o);
        }
        // Alguien la ha ensenado por su cuenta: lo que se este dibujando sobra.
        public void Volvio(IntPtr h) { lock (vuelos) { Vuelo f = vuelos.Find(delegate(Vuelo x) { return x.V == h && x.Fin == 0; }); if (f == null) return; Soltar(f); vuelos.Remove(f); Monitor.PulseAll(vuelos); } }
        public void Acabar()
        {
            List<IntPtr> faltan = new List<IntPtr>(); lock (vuelos) { foreach (Vuelo f in vuelos) { if (!f.Abre && f.Hacia < 0 && (f.Fin == 0 || f.Fin == long.MaxValue)) faltan.Add(f.V); Soltar(f); } vuelos.Clear(); Vacio(); }
            foreach (IntPtr h in faltan) { Win.Recuperar(h); Win.AlFrente(h); }
        }
        // La lamina es del hilo principal: se esconde desde alli, si nadie ha empezado otro vuelo entretanto.
        void Vacio() { if (vuelos.Count == 0) try { lienzo.BeginInvoke((Action)delegate { lock (vuelos) if (vuelos.Count == 0) Win.ShowWindow(lienzo.Handle, 0); }); } catch (InvalidOperationException) { } }
        // Una aplicacion lenta puede tardar en volver: se le pide aparte y la lamina la tapa hasta que este.
        void Ensenar(Vuelo f)
        {
            f.Fin = long.MaxValue;
            Firme.Aparte(delegate
            {
                double z = reloj.Elapsed.TotalMilliseconds; try { Win.Recuperar(f.V); Win.AlFrente(f.V); } finally { lock (vuelos) f.Fin = reloj.ElapsedMilliseconds + 90; }
                if (Mide != null) Mide("ensenar", reloj.Elapsed.TotalMilliseconds - z);
            });
        }

        static double Suave(double v) { v = Math.Max(0, Math.Min(1, v)); return v * v * (3 - 2 * v); }
        // Primero se dobla y estira hacia el icono; despues la parte de arriba baja detras.
        static void Forma(Vuelo f, out double arriba, out double abajo, out double dobla, out double alto, out double op)
        { double p = f.P; dobla = Suave(p / .50); arriba = f.De.Top + (f.A.Y - f.De.Top) * Suave((p - .22) / .78); abajo = f.De.Bottom + (f.A.Y - f.De.Bottom) * Suave(p / .55); alto = Math.Max(40, f.A.Y - f.De.Top); op = p >= .995 ? 0 : Math.Max(0, Math.Min(1, (1 - p) * 8)); }
        void Dibujar(Vuelo f)
        {
            if (f.Abre) { Crecer(f); return; } double arriba, abajo, dobla, alto, op; Forma(f, out arriba, out abajo, out dobla, out alto, out op); int n = f.Tiras.Length, y0 = (int)Math.Round(arriba);
            for (int i = 0; i < n; i++)
            {
                int y1 = (int)Math.Round(arriba + (abajo - arriba) * (i + 1) / n); double v = Suave(((y0 + y1) / 2.0 - f.De.Top) / alto) * dobla, l = f.De.Left + (f.A.X - f.Ancho / 2 - f.De.Left) * v, r = f.De.Right + (f.A.X + f.Ancho / 2 - f.De.Right) * v;
                Win.MINI m = new Win.MINI(); m.Que = 0x1 | 0x2 | 0x4 | 0x8; m.Visible = y1 > y0 && op > 0 ? 1 : 0; m.Opacidad = (byte)(255 * op);
                m.Donde.L = (int)Math.Round(l) - zona.X; m.Donde.R = Math.Max(m.Donde.L + 1, (int)Math.Round(r) - zona.X); m.Donde.T = y0 - zona.Y; m.Donde.B = Math.Max(y1, y0 + 1) - zona.Y;
                m.Fuente.L = f.Borde.X; m.Fuente.R = f.Borde.X + f.Fuente.Width; m.Fuente.T = f.Borde.Y + f.Fuente.Height * i / n; m.Fuente.B = f.Borde.Y + f.Fuente.Height * (i + 1) / n; Win.DwmUpdateThumbnailProperties(f.Tiras[i], ref m); if (y1 > y0) y0 = y1;
            }
        }

        // Va en su propio hilo, al paso de la pantalla: asi no espera a que se pinten el dock, la barra y los widgets.
        void Volar(IntPtr lamina, IntPtr mesa)
        {
            try { malla = new Malla(lamina, mesa, delegate { lock (vuelos) Monitor.PulseAll(vuelos); }); } catch (Exception e) { Fallo = e.Message; malla = null; }
            bool grande = false; lamina_ = lamina;
            while (true)
            {
                bool pinta;
                lock (vuelos)
                {
                    while (vuelos.Count == 0) { Foto(mesa); if (!Monitor.Wait(vuelos, grande || vaciando ? 1500 : Timeout.Infinite) && vuelos.Count == 0 && grande) { malla.Medir(8, 8); grande = false; } }
                    if (malla != null) { malla.Medir(zona.Width, zona.Height); grande = true; }
                    pinta = Cuadro(mesa);
                    if (vuelos.Count == 0 && malla == null) Vacio();
                }
                if (pinta) { if (!malla.Presentar()) { Fallo = "se perdio la tarjeta"; lock (vuelos) { malla = null; grande = false; foreach (Vuelo f in vuelos) { if (f.Abre) continue; Quitar(f); f.Vistos = 0; f.Viejo = true; if (!Poner(f, lamina, 40)) f.Tiras = new IntPtr[0]; } } } else lock (vuelos) Vacio(); }
                else if (DwmFlush() < 0) Thread.Sleep(4);
            }
        }
        // Pide la imagen de una ventana cada vez. Entre dos se espera a que el taller quede vacio, para no confundirlas.
        void Foto(IntPtr mesa)
        {
            if (malla == null) return; double t = reloj.Elapsed.TotalMilliseconds; Textura nada = new Textura();
            if (puesto != null)
            {
                bool sigue = vuelos.Contains(puesto) && !puesto.Viejo; Size s = puesto.Fuente; if (sigue) { s = Cabe(s); sigue = !malla.Foto(s.Width, s.Height, ref puesto.Foto); }
                if (sigue) return; Win.DwmUnregisterThumbnail(mini); mini = IntPtr.Zero; puesto = null; vaciando = true; cambio = t;
            }
            else if (malla.Foto(0, 0, ref nada)) vaciando = false; else if (vaciando && t - cambio > 60) vaciando = false;
            if (vaciando) return; Vuelo f = vuelos.Find(delegate(Vuelo x) { return x.Foto.Ver == IntPtr.Zero && !x.Viejo && x.Fin == 0; }); if (f == null || SinMalla) return;
            if (Win.DwmRegisterThumbnail(mesa, f.V, out mini) < 0) { mini = IntPtr.Zero; f.Nace = -1000; return; }
            Size c = Cabe(f.Fuente); Win.MINI m = new Win.MINI(); m.Que = 0x1 | 0x2 | 0x4 | 0x8; m.Visible = 1; m.Opacidad = 255; m.Donde.R = c.Width; m.Donde.B = c.Height; m.Fuente.L = f.Borde.X; m.Fuente.T = f.Borde.Y; m.Fuente.R = f.Borde.X + f.Fuente.Width; m.Fuente.B = f.Borde.Y + f.Fuente.Height; Win.DwmUpdateThumbnailProperties(mini, ref m); puesto = f;
        }
        Size Cabe(Size s) { double k = Math.Min(1, Math.Min((double)cabe.Width / s.Width, (double)cabe.Height / s.Height)); return new Size(Math.Max(1, (int)(s.Width * k)), Math.Max(1, (int)(s.Height * k))); }
        bool Cuadro(IntPtr mesa)
        {
            Foto(mesa); if (vuelos.Count > 0) compas.En(vuelos[0].De); double t = reloj.Elapsed.TotalSeconds, dt = compas.Paso(t, true), z = t * 1000; bool mueve = false;
            foreach (Vuelo f in vuelos.ToArray())
            {
                if (f.Fin != 0) { if (reloj.ElapsedMilliseconds > f.Fin) { Soltar(f); vuelos.Remove(f); } continue; }
                if (f.Foto.Ver == IntPtr.Zero && !f.Viejo) { if (malla != null && !SinMalla && z - f.Nace < 180) continue; Quitar(f); f.Viejo = true; if (!Poner(f, lamina_, 40)) f.Tiras = new IntPtr[0]; }
                if (f.Abre && z - f.Nace < Respira) continue; if (!Quieto) f.P = Math.Max(0, Math.Min(1, f.P + f.Hacia * dt / (f.Abre ? Crece : f.Hacia > 0 ? Dura : Vuelve))); mueve = true;
                if (f.Viejo) Dibujar(f); else if (f.Vistos++ == 2) Quitar(f); // La imagen ya se ve: sobra la vista que tapaba el hueco.
                if (f.Hacia > 0 && f.P >= 1) { Soltar(f); vuelos.Remove(f); } else if (f.Abre && f.P <= 0) { Naciente.Destapar(f.V); f.Fin = reloj.ElapsedMilliseconds + 60; } else if (f.Hacia < 0 && f.P <= 0) Ensenar(f); // Se queda un momento tapando mientras la de verdad se dibuja.
            }
            if (malla != null)
            {
                malla.Empezar(); foreach (Vuelo f in vuelos)
                {
                    if (f.Foto.Ver == IntPtr.Zero) continue; double arriba, abajo, dobla, alto, op; Forma(f, out arriba, out abajo, out dobla, out alto, out op); if (op <= 0) continue;
                    RectangleF de = f.De; de.Offset(-zona.X, -zona.Y); malla.Doblar(f.Foto, de, new PointF(f.A.X - zona.X, f.A.Y - zona.Y), f.Ancho, alto, arriba - zona.Y, abajo - zona.Y, dobla, op);
                }
            }
            if (mueve && Mide != null) Mide("cuadro", reloj.Elapsed.TotalMilliseconds - z);
            Cuadros++; if (vuelos.Count == 0) Largo = t - inicio; return malla != null;
        }
    }
    sealed partial class Dock
    {
        Genio genio; readonly System.Windows.Forms.Timer anota = new System.Windows.Forms.Timer(); public Genio GenioDe { get { return genio; } }
        void PrepararGenio()
        {
            genio = new Genio(); anota.Interval = 400; anota.Tick += delegate { Anotar(Win.GetForegroundWindow()); Encoge.Avanzar(); }; Win.Volver = Sacar; PonerGenio(aj.Genio); PonerApertura(aj.Apertura);
        }
        bool ConGenio { get { return genio != null && aj.Genio && animar && Encoge.Guardado; } }
        public void PonerGenio(bool si) { aj.Genio = si; if (ConGenio) { genio.Encender(); Vigilante(); Encoge.Reponer(); anota.Start(); Refrescar(); } else { anota.Stop(); genio.Acabar(); Encoge.Devolver(); } }
        void Anotar(IntPtr h) { if (ConGenio) { genio.Anotar(h); Encoge.Quietar(h); } }
        bool Hasta(IntPtr h, out PointF a, out double w)
        {
            a = PointF.Empty; w = 0; App x = ConGenio && !completa && !cerrando ? apps.Find(delegate(App q) { return q.Ventanas.Contains(h); }) : null; if (x == null) return false;
            bool fuera = oculto.Meta == 1; w = Icono * .7; a = new PointF((float)(zona.X + x.Centro), (float)(fuera ? monitor.Bottom : Base - AltoDock / 2)); return true;
        }
        void Encoger(IntPtr h, uint ms) { PointF a; double w; if (!Hasta(h, out a, out w)) return; genio.Aviso = ms; genio.Encoger(h, a, w, lienzo.Handle); }
        bool Sacar(IntPtr h) { PointF a; double w; return Hasta(h, out a, out w) && genio.Sacar(h, a, w, lienzo.Handle); }
    }

    static partial class Programa
    {
        // Mide el efecto de minimizar cuadro a cuadro, varias veces, con una ventana normal y otra a pantalla llena.
        static void PruebaMinimizar(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Stopwatch r = Stopwatch.StartNew(); List<double> sellos = new List<double>(), cuestan = new List<double>(), ensenan = new List<double>(); double desde = 0, T = 1000.0 / Hercios(); string fase = null; Rectangle marco = Rectangle.Empty; Process mapa = null; IntPtr m = IntPtr.Zero; Dictionary<string, List<double[]>> todo = new Dictionary<string, List<double[]>>();
            Genio.Mide = delegate(string q, double ms) { lock (sellos) { if (q == "ensenar") ensenan.Add(ms); else { sellos.Add(r.Elapsed.TotalMilliseconds); cuestan.Add(ms); } } };
            Action cierra = delegate
            {
                if (fase == null) return; lock (sellos)
                {
                    double peor = 0, tarde = 0, coste = 0; for (int i = 1; i < sellos.Count; i++) { double x = sellos[i] - sellos[i - 1]; peor = Math.Max(peor, x); if (x > T * 1.6) tarde++; } foreach (double c in cuestan) coste = Math.Max(coste, c);
                    if (!todo.ContainsKey(fase)) todo[fase] = new List<double[]>(); todo[fase].Add(new[] { sellos.Count, sellos.Count < 2 ? 0 : (sellos.Count - 1) * 1000 / (sellos[sellos.Count - 1] - sellos[0]), sellos.Count == 0 ? -1 : sellos[0] - desde, tarde, peor, coste, ensenan.Count == 0 ? 0 : ensenan[0] });
                    sellos.Clear(); cuestan.Clear(); ensenan.Clear(); fase = null;
                }
            };
            Action<int, string, Action> f = delegate(int ms, string n, Action que) { en(ms, delegate { cierra(); lock (sellos) { sellos.Clear(); cuestan.Clear(); ensenan.Clear(); } fase = n; desde = r.Elapsed.TotalMilliseconds; que(); }); };
            Action<string> vueltas = delegate(string n) { for (int i = 0; i < 6; i++) { f(i == 0 ? 1200 : 1000, n + ", minimizar", delegate { Win.ShowWindow(m, 6); }); f(1000, n + ", recuperar", delegate { Win.Activar(m); }); } en(1000, cierra); };
            en(5000, delegate { mapa = Process.Start("charmap.exe"); }); en(2000, delegate { mapa.Refresh(); m = mapa.MainWindowHandle; if (m == IntPtr.Zero) throw new InvalidOperationException("El mapa no se abrió"); Win.AlFrente(m); }); vueltas("Normal");
            Bitmap era = null; Func<Bitmap> foto = delegate { Rectangle z = Win.Marco(m); if (era != null) z = marco; else marco = z; Bitmap p = new Bitmap(z.Width, z.Height); using (Graphics g = Graphics.FromImage(p)) g.CopyFromScreen(z.Location, Point.Empty, z.Size); return p; };
            Action<string> encaja = delegate(string n)
            {
                en(700, delegate { d.Mover(new Point(0, 0)); d.Salir(); era = null; era = foto(); era.Save(Path.Combine(dir, n + "-real.png")); Genio.Quieto = true; Win.ShowWindow(m, 6); });
                en(400, delegate { using (Bitmap p = foto()) { p.Save(Path.Combine(dir, n + "-imagen.png")); int mejor = 0; double menos = double.MaxValue, en0 = 0; for (int c = -10; c <= 10; c++) { double s = 0; int k = 0; for (int y = 60; y < p.Height - 20; y += 7) for (int x = 40; x < p.Width - 40; x += 5) { Color u = era.GetPixel(x, y), w = p.GetPixel(x + c, y); s += Math.Abs(u.R - w.R) + Math.Abs(u.G - w.G) + Math.Abs(u.B - w.B); k++; } s /= k * 3; if (c == 0) en0 = s; if (s < menos) { menos = s; mejor = c; } } log.AppendLine(n + ": la imagen cae a " + mejor + " puntos de la ventana, diferencia " + en0.ToString("0.0") + " de 255"); } Genio.Quieto = false; });
                en(700, delegate { Win.Activar(m); }); en(160, delegate { Pantalla(Path.Combine(dir, n + "-vuelta.png"), Screen.PrimaryScreen.Bounds); });
            };
            encaja("normal"); Genio.SinMalla = false; en(900, delegate { Genio.SinMalla = true; Win.ShowWindow(m, 6); }); en(900, delegate { log.AppendLine("A la antigua: minimizada " + Win.IsIconic(m) + ", vuelos " + d.GenioDe.Cuantos); Win.Activar(m); }); en(900, delegate { log.AppendLine("  vuelve: " + !Win.IsIconic(m) + ", vuelos " + d.GenioDe.Cuantos + ", fallo <" + d.GenioDe.Fallo + ">"); Genio.SinMalla = false; });
            en(300, delegate { mapa.CloseMainWindow(); mapa = Process.Start(Application.ExecutablePath, "--ventana"); }); en(2000, delegate { mapa.Refresh(); m = mapa.MainWindowHandle; if (m == IntPtr.Zero) throw new InvalidOperationException("La ventana no se abrió"); Win.AlFrente(m); Win.ShowWindow(m, 3); }); vueltas("Pantalla llena"); encaja("llena"); List<Process> tres = new List<Process>(); List<IntPtr> vs = new List<IntPtr>(); en(700, delegate { for (int i = 0; i < 3; i++) tres.Add(Process.Start("charmap.exe")); }); en(2500, delegate { foreach (Process p in tres) { p.Refresh(); vs.Add(p.MainWindowHandle); } });
            for (int i = 0; i < 2; i++) { f(900, "Tres a la vez, minimizar", delegate { foreach (IntPtr h in vs) Win.ShowWindow(h, 6); }); f(1100, "Tres a la vez, recuperar", delegate { foreach (IntPtr h in vs) Win.Activar(h); }); } en(1100, delegate { cierra(); int bien = 0; foreach (IntPtr h in vs) if (!Win.IsIconic(h)) bien++; log.AppendLine("Tres a la vez: vuelven " + bien + ", vuelos " + d.GenioDe.Cuantos + ", fallo <" + d.GenioDe.Fallo + ">"); foreach (Process p in tres) p.CloseMainWindow(); });
            en(300, delegate
            {
                mapa.CloseMainWindow(); Genio.Mide = null; log.AppendLine("Pantalla a " + Hercios() + " Hz");
                foreach (KeyValuePair<string, List<double[]>> k in todo) { log.AppendLine(k.Key); foreach (double[] x in k.Value) log.AppendLine(string.Format("  {0:0} cuadros a {1:0} por segundo, el primero a los {2:0} ms, tarde {3:0}, el peor {4:0.0} ms, dibujar {5:0.0} ms, ensenar {6:0} ms", x[0], x[1], x[2], x[3], x[4], x[5], x[6])); }
                File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir();
            }); Correr(pasos, log, dir);
        }
        // Solo minimiza el Mapa de caracteres que abre ella misma.
        static void PruebaGenio(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            const string N = "Mapa de caracteres"; Genio v = d.GenioDe; Process mapa = null; IntPtr m = IntPtr.Zero; Rectangle era = Rectangle.Empty, todo = Screen.PrimaryScreen.Bounds; int hechos = 0; Func<string, string> f = delegate(string n) { return Path.Combine(dir, n + ".png"); };
            // La ventana entera: Windows cambia a veces el grosor del borde que dibuja al recuperarla.
            Func<Rectangle> sitio = delegate { Win.RECT w; Win.GetWindowRect(m, out w); return Rectangle.FromLTRB(w.L, w.T, w.R, w.B); };
            Action clic = delegate { Point p = d.Sitio(N); d.Mover(p); d.Pulsar(p, MouseButtons.Left); d.Levantar(p, MouseButtons.Left); }; Func<string> como = delegate { return "minimizada " + Win.IsIconic(m) + ", vuelos " + v.Cuantos + ", lamina visible " + v.SeVe + ", al frente el mapa " + (Win.GetForegroundWindow() == m) + ", mismo sitio " + (Win.IsIconic(m) ? "-" : sitio() == era ? "True" : "False, estaba en " + era + " y esta en " + sitio()); };
            Func<string> negra = delegate { Win.RECT w; Win.GetWindowRect(m, out w); using (Bitmap p = new Bitmap(1, 40)) { using (Graphics g = Graphics.FromImage(p)) g.CopyFromScreen(w.L + 207, w.T + 20, 0, 0, p.Size); int n = 0; for (int y = 0; y < 40; y++) if (p.GetPixel(0, y).GetBrightness() < .05) n++; return ", linea negra " + (n > 0); } };
            en(5000, delegate { log.AppendLine("Animacion de Windows: activa " + Encoge.Activo + ", guardada " + Encoge.Guardado); mapa = Process.Start("charmap.exe"); });
            en(2000, delegate { mapa.Refresh(); m = mapa.MainWindowHandle; if (m == IntPtr.Zero) throw new InvalidOperationException("El mapa no se abrió"); Win.AlFrente(m); Win.SetWindowPos(m, IntPtr.Zero, todo.X + 1500, todo.Y + 300, 0, 0, 0x15); });
            en(900, delegate { era = sitio(); Pantalla(f("antes"), todo); Win.ShowWindow(m, 6); }); en(110, delegate { Pantalla(f("ida-1"), todo); }); en(60, delegate { Pantalla(f("ida-2"), todo); }); en(50, delegate { Pantalla(f("ida-3"), todo); });
            en(900, delegate { log.AppendLine("Minimizar: " + como() + ", volaron " + v.Hechos); Win.Recuperar(m); Win.AlFrente(m); }); en(700, delegate { Win.ShowWindow(m, 6); });
            en(1200, delegate { log.AppendLine("Sin fotos: cuadros " + v.Cuadros + " en " + v.Largo.ToString("0.00") + " s, preparar " + v.Preparar.ToString("0.0") + " ms, desde el aviso " + v.Espera + " ms"); clic(); }); en(130, delegate { Pantalla(f("vuelta"), todo); }); en(1100, delegate { log.AppendLine("Clic en el dock: " + como() + negra()); clic(); });
            en(1100, delegate { log.AppendLine("Otro clic: " + como()); clic(); }); en(1000, delegate { Win.ShowWindow(m, 6); }); en(150, delegate { log.AppendLine("A medio camino: " + como()); clic(); }); en(1000, delegate { log.AppendLine("Da la vuelta: " + como() + negra()); Win.ShowWindow(m, 6); });
            en(120, delegate { Win.Recuperar(m); }); en(300, delegate { log.AppendLine("La recupera otro programa: " + como()); d.AutoOcultar(true); d.Salir(); Win.AlFrente(m); }); en(1200, delegate { Win.ShowWindow(m, 6); }); en(900, delegate { log.AppendLine("Dock escondido " + d.Escondido + ": " + como()); d.AutoOcultar(false); Win.Activar(m); });
            en(1000, delegate { log.AppendLine("Vuelve: " + como() + negra()); hechos = v.Hechos; d.PonerGenio(false); log.AppendLine("Apagada: la de Windows activa " + Encoge.Activo); Win.ShowWindow(m, 6); }); en(900, delegate { log.AppendLine("  volaron " + (v.Hechos - hechos) + ", " + como()); d.PonerGenio(true); log.AppendLine("Encendida: la de Windows activa " + Encoge.Activo); Win.Activar(m); });
            en(1000, delegate { d.PanoramaDe.Simulado = true; Win.ShowWindow(m, 6); }); en(900, delegate { d.VerTodas(); }); en(900, delegate { Panorama p = d.PanoramaDe; p.Mover(p.Sitio("v", m)); p.Pulsar(); p.Levantar(MouseButtons.Left); }); en(1200, delegate { log.AppendLine("Desde la vista de ventanas: " + como() + negra()); mapa.CloseMainWindow(); mapa = Process.Start(Application.ExecutablePath, "--ventana"); });
            en(2000, delegate { mapa.Refresh(); m = mapa.MainWindowHandle; if (m == IntPtr.Zero) throw new InvalidOperationException("La ventana no se abrió"); Win.AlFrente(m); Win.ShowWindow(m, 3); }); en(900, delegate { era = sitio(); Win.ShowWindow(m, 6); }); en(150, delegate { Pantalla(f("grande"), todo); });
            en(900, delegate { log.AppendLine("Maximizada " + era + ": " + como()); Win.Activar(m); }); en(1000, delegate { log.AppendLine("Vuelve maximizada " + Win.IsZoomed(m) + ": " + como()); mapa.CloseMainWindow(); });
            en(900, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}