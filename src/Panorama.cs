using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Todas las ventanas abiertas a la vez, en vivo. Cada una vuela desde su sitio real y vuelve a el al cerrar.
    sealed class Panorama : Pincel
    {
        sealed class Ficha { public IntPtr V, Mini; public string Titulo; public bool Abajo; public Size Real; public RectangleF Sitio; public Rectangle Puesta; public int Cierra; public readonly Muelle X = Nuevo(), Y = Nuevo(), W = Nuevo(), H = Nuevo(); }
        static Muelle Nuevo() { return new Muelle(0, 230, 31); }
        readonly Lienzo lienzo = new Lienzo(), minis = new Lienzo(); public readonly EntradaHoja Entrada = new EntradaHoja(); readonly bool animar; public bool Simulado, Activa, Abierta; public int Cuadros;
        readonly Func<Estilo> estilo; readonly Action despertar; readonly Func<IntPtr, Textura> icono; readonly Muelle q = Nuevo(); readonly List<Ficha> fichas = new List<Ficha>(); readonly Timer mira = new Timer(); readonly Stopwatch reloj = Stopwatch.StartNew();
        Captura captura; int turno; Rectangle monitor; RectangleF libre; int pendiente, sel = -1; double antes; IntPtr foco;
        public Panorama(Grafico padre, double escala, bool animar, bool prueba, Func<Estilo> estilo, Func<IntPtr, Textura> icono, Action despertar)
        {
            this.animar = animar; Simulado = prueba; this.estilo = estilo; this.icono = icono; this.despertar = despertar; foreach (Lienzo l in new[] { lienzo, minis }) { l.Bounds = new Rectangle(0, 0, 64, 64); Win.SetLayeredWindowAttributes(l.Handle, 0, 255, 2); }
            // A diferencia de los demas paneles, este si sale en las capturas: solo mira el fondo una vez, antes de dibujarse, y asi el dock lo refleja.
            Win.SetWindowDisplayAffinity(Entrada.Handle, 0x11); Preparar(new Grafico(lienzo.Handle, 64, 64, padre), escala); Entrada.Cursor = Cursors.Default; Entrada.Pide = delegate { Cerrar(IntPtr.Zero); };
            Entrada.MouseMove += delegate { if (!Simulado) Mover(Cursor.Position); };
            Entrada.MouseDown += delegate(object s, MouseEventArgs e) { if (!Simulado) { Mover(Cursor.Position); Pulsar(); } };
            Entrada.MouseUp += delegate(object s, MouseEventArgs e) { if (!Simulado) { Mover(Cursor.Position); Levantar(e.Button); } };
            Entrada.MouseLeave += delegate { if (!Simulado) { raton = new PointF(-1, -1); Despertar(); } };
            Entrada.KeyDown += delegate(object s, KeyEventArgs e) { Tecla(e.KeyCode, e.Shift); };
            Entrada.Deactivate += delegate { if (!Simulado) Cerrar(IntPtr.Zero); }; mira.Interval = 250; mira.Tick += delegate { Revisar(); };
        }
        void Despertar() { Activa = true; despertar(); }
        public int Cuantas { get { return fichas.Count; } }
        public int EnVivo { get { return fichas.FindAll(delegate(Ficha f) { return f.Mini != IntPtr.Zero; }).Count; } }
        public int Minimizadas { get { return fichas.FindAll(delegate(Ficha f) { return f.Abajo; }).Count; } }
        public IntPtr Elegida { get { return sel >= 0 && sel < fichas.Count ? fichas[sel].V : IntPtr.Zero; } }
        public bool TieneFoco { get { return Win.GetForegroundWindow() == Entrada.Handle; } }

        // ---------- Reparto ----------
        // Busca cuantas filas dejan las ventanas mas grandes. Todas se reducen igual, salvo las muy pequenas, que se ven algo mayores.
        public static List<RectangleF> Repartir(List<RectangleF> v, RectangleF a, double hueco, double pie)
        {
            int n = v.Count; List<RectangleF> r = new List<RectangleF>(); if (n == 0) return r; double[] fx = new double[n], w = new double[n], h = new double[n];
            for (int i = 0; i < n; i++) { fx[i] = Math.Max(1, Math.Min(.42 * a.Height / v[i].Height, .32 * a.Width / v[i].Width)); w[i] = v[i].Width * fx[i]; h[i] = v[i].Height * fx[i]; r.Add(RectangleF.Empty); }
            List<int> orden = new List<int>(); for (int i = 0; i < n; i++) orden.Add(i); orden.Sort(delegate(int i, int j) { int c = (v[i].Y + v[i].Height / 2).CompareTo(v[j].Y + v[j].Height / 2); return c != 0 ? c : i.CompareTo(j); });
            double todo = 0, mejor = 0; foreach (double q in w) todo += q; List<List<int>> filas = null;
            for (int nf = 1; nf <= n; nf++)
            {
                List<List<int>> l = new List<List<int>>(); double lleva = 0; List<int> fila = new List<int>();
                foreach (int i in orden) { if (fila.Count > 0 && lleva + w[i] / 2 > todo * (l.Count + 1) / nf) { l.Add(fila); fila = new List<int>(); } fila.Add(i); lleva += w[i]; } l.Add(fila);
                double alto = 0, k = .82; foreach (List<int> f in l) { double m = 0, s = 0; foreach (int i in f) { m = Math.Max(m, h[i]); s += w[i]; } alto += m; k = Math.Min(k, (a.Width - hueco * (f.Count - 1)) / s); }
                k = Math.Min(k, (a.Height - pie * l.Count - hueco * (l.Count - 1)) / alto); if (k > mejor) { mejor = k; filas = l; }
            }
            if (filas == null) return r; double total = -hueco; foreach (List<int> f in filas) { double m = 0; foreach (int i in f) m = Math.Max(m, h[i]); total += m * mejor + pie + hueco; } double y = a.Y + (a.Height - total) / 2;
            foreach (List<int> f in filas)
            {
                f.Sort(delegate(int i, int j) { int c = (v[i].X + v[i].Width / 2).CompareTo(v[j].X + v[j].Width / 2); return c != 0 ? c : i.CompareTo(j); }); double m = 0, s = -hueco; foreach (int i in f) { m = Math.Max(m, h[i] * mejor); s += w[i] * mejor + hueco; } double x = a.X + (a.Width - s) / 2;
                foreach (int i in f) { double t = Math.Min(1, mejor * fx[i]), aw = v[i].Width * t, ah = v[i].Height * t, sw = w[i] * mejor; r[i] = new RectangleF((float)(x + (sw - aw) / 2), (float)(y + (m - ah) / 2), (float)aw, (float)ah); x += sw + hueco; } y += m + pie + hueco;
            }
            return r;
        }
        RectangleF EnPantalla(IntPtr h) { Rectangle m = Win.Marco(h); if (m.Width > 0 && m.Height > 0) { m.Offset(-monitor.X, -monitor.Y); return m; } Win.RECT r; return Win.GetWindowRect(h, out r) ? new RectangleF(r.L - monitor.X, r.T - monitor.Y, Math.Max(1, r.R - r.L), Math.Max(1, r.B - r.T)) : RectangleF.Empty; }
        Ficha Hacer(IntPtr h)
        {
            Ficha f = new Ficha(); f.V = h; f.Titulo = Win.Titulo(h); f.Abajo = Win.IsIconic(h); if (!f.Abajo) Registrar(f); return f;
        }
        void Registrar(Ficha f) { f.Puesta = Rectangle.Empty; if (f.Mini != IntPtr.Zero) Win.DwmUnregisterThumbnail(f.Mini); if (Win.DwmRegisterThumbnail(minis.Handle, f.V, out f.Mini) < 0) f.Mini = IntPtr.Zero; }
        static void Soltar(Ficha f) { if (f.Mini != IntPtr.Zero) Win.DwmUnregisterThumbnail(f.Mini); f.Mini = IntPtr.Zero; }
        static void Ir(Ficha f, RectangleF r, bool ya) { f.X.Meta = r.X; f.Y.Meta = r.Y; f.W.Meta = r.Width; f.H.Meta = r.Height; if (ya) foreach (Muelle m in new[] { f.X, f.Y, f.W, f.H }) m.Fijar(m.Meta); }
        void Colocar()
        {
            List<Ficha> a = fichas.FindAll(delegate(Ficha f) { return !f.Abajo; }), b = fichas.FindAll(delegate(Ficha f) { return f.Abajo; }); RectangleF z = libre; if (b.Count > 0) z.Height -= (float)(66 * E);
            List<RectangleF> l = Repartir(a.ConvertAll<RectangleF>(delegate(Ficha f) { return EnPantalla(f.V); }), z, 38 * E, 36 * E); for (int i = 0; i < a.Count; i++) a[i].Sitio = l[i];
            double g = 10 * E, w = b.Count == 0 ? 0 : Math.Min(210 * E, (libre.Width - g * (b.Count - 1)) / b.Count), x = libre.X + (libre.Width - (w + g) * b.Count + g) / 2; foreach (Ficha f in b) { f.Sitio = new RectangleF((float)x, (float)(libre.Bottom - 44 * E), (float)w, (float)(44 * E)); x += w + g; }
            foreach (Ficha f in fichas) Ir(f, f.Sitio, false);
        }

        // ---------- Abrir y cerrar ----------
        public void Abrir(Rectangle m, double techo, double suelo, List<IntPtr> ventanas, IntPtr antesEstaba)
        {
            if (Abierta) return; if (captura != null || fichas.Count > 0 || Activa) Terminar(); monitor = m; foco = antesEstaba; double b = 34 * E; libre = RectangleF.FromLTRB((float)b, (float)(techo - m.Y + b * .8), (float)(m.Width - b), (float)(suelo - m.Y - b * .8));
            int mio = ++turno; Captura.Aparte(Entrada, G, Win.MonitorFromPoint(new Point(m.X + 5, m.Y + 5), 1), 33, Llego, delegate(Captura c) { if (mio != turno) { c.Fuera(); return; } captura = c; Llego(); }); G.Redimensionar(m.Width, m.Height); G.FondoListo = false; for (int i = ventanas.Count - 1; i >= 0; i--) fichas.Add(Hacer(ventanas[i])); Colocar(); // La de delante se apunta la ultima para que quede encima.
            foreach (Ficha f in fichas) { RectangleF r = f.Abajo ? f.Sitio : EnPantalla(f.V); foreach (KeyValuePair<Muelle, float> p in new[] { Par(f.X, r.X), Par(f.Y, r.Y), Par(f.W, r.Width), Par(f.H, r.Height) }) { double meta = p.Key.Meta; p.Key.Fijar(p.Value); p.Key.Meta = meta; } }
            q.Fijar(0); q.Meta = 1; sel = -1; pulsada = null; encima = ""; raton = new PointF(-1, -1); Abierta = true; Entrada.Bounds = m; Entrada.Show();
            foreach (IntPtr h in new[] { lienzo.Handle, minis.Handle, Entrada.Handle }) Win.SetWindowPos(h, (IntPtr)(-1), m.X, m.Y, m.Width, m.Height, 0x50); Win.AlFrente(Entrada.Handle);
            mira.Start(); Despertar();
        }
        static KeyValuePair<Muelle, float> Par(Muelle m, float v) { return new KeyValuePair<Muelle, float>(m, v); }
        void Llego()
        {
            if (System.Threading.Interlocked.Exchange(ref pendiente, 1) != 0) return;
            try { Entrada.BeginInvoke((Action)delegate { pendiente = 0; if (captura == null) return; Rectangle z = new Rectangle(0, 0, monitor.Width, monitor.Height); captura.Recoger(new Destino(G, z, z, Despertar)); if (G.FondoListo) { captura.Fuera(); captura = null; Despertar(); } }); } catch (InvalidOperationException) { }
        }
        public void Cerrar(IntPtr elegida)
        {
            if (!Abierta) return; Abierta = false; mira.Stop(); pulsada = null; bool mio = TieneFoco;
            if (elegida != IntPtr.Zero) { Ficha e = fichas.Find(delegate(Ficha f) { return f.V == elegida; }); if (e != null && !e.Abajo) { Registrar(e); fichas.Remove(e); fichas.Add(e); } Win.Activar(elegida); } else if (mio && foco != IntPtr.Zero) Win.SetForegroundWindow(foco);
            Entrada.Hide(); foreach (Ficha f in fichas) if (!f.Abajo) { RectangleF r = Win.IsIconic(f.V) || !Win.IsWindowVisible(f.V) ? RectangleF.Empty : EnPantalla(f.V); if (r.IsEmpty) Soltar(f); else Ir(f, r, false); }
            q.Meta = 0; sel = -1; Despertar();
        }
        void Terminar()
        {
            foreach (Ficha f in fichas) Soltar(f); fichas.Clear(); zonas.Clear(); turno++; if (captura != null) { captura.Fuera(); captura = null; } Win.ShowWindow(minis.Handle, 0); Win.ShowWindow(lienzo.Handle, 0); G.Redimensionar(64, 64); G.FondoListo = false; Activa = false;
        }
        // Ventanas que se abren, se cierran o cambian mientras se mira. Si una no se cierra, sera que pregunta algo: se va a ella.
        void Revisar()
        {
            if (!Abierta) return; List<IntPtr> l = Win.VentanasDeApps(); IntPtr sigue = Elegida; bool cambia = false; List<Ficha> nuevas = new List<Ficha>();
            foreach (Ficha f in fichas.ToArray())
            {
                if (l.Contains(f.V) && Win.IsIconic(f.V) == f.Abajo) { if (f.Cierra != 0 && Environment.TickCount - f.Cierra > 1300) { Cerrar(f.V); return; } string t = Win.Titulo(f.V); if (t != f.Titulo) { f.Titulo = t; Despertar(); } continue; }
                Soltar(f); fichas.Remove(f); cambia = true;
            }
            foreach (IntPtr h in l) if (!fichas.Exists(delegate(Ficha f) { return f.V == h; })) { Ficha f = Hacer(h); fichas.Add(f); nuevas.Add(f); cambia = true; }
            if (!cambia) return; Colocar(); foreach (Ficha f in nuevas) Ir(f, f.Sitio, true); sel = fichas.FindIndex(delegate(Ficha f) { return f.V == sigue; }); Despertar();
        }

        // ---------- Raton y teclado ----------
        public void Mover(Point p) { raton = new PointF(p.X - monitor.X, p.Y - monitor.Y); Zona z = Bajo(); if (z != null) { int i = int.Parse(z.Id.Substring(1)); if (i != sel) sel = i; } Despertar(); }
        public void Pulsar() { pulsada = Bajo(); nada = pulsada == null; Despertar(); }
        bool nada;
        public void Levantar(MouseButtons b)
        {
            Zona a = pulsada, z = Bajo(); pulsada = null; Despertar(); if (!Abierta) return; if (nada && z == null) { nada = false; Cerrar(IntPtr.Zero); return; } nada = false;
            if (b == MouseButtons.Left && a != null && z != null && a.Id == z.Id) z.Clic();
        }
        public void Tecla(Keys k, bool atras)
        {
            if (!Abierta) return; int n = fichas.Count;
            if (k == Keys.Escape) Cerrar(IntPtr.Zero); else if (k == Keys.Enter || k == Keys.Space) Cerrar(Elegida); else if (k == Keys.Delete && sel >= 0) Quitar(fichas[sel]);
            else if (k == Keys.Tab && n > 0) sel = sel < 0 ? n - 1 : (sel + (atras ? 1 : n - 1)) % n;
            else if (k >= Keys.Left && k <= Keys.Down && n > 0)
            {
                if (sel < 0) sel = n - 1;
                else
                {
                    int dx = k == Keys.Left ? -1 : k == Keys.Right ? 1 : 0, dy = k == Keys.Up ? -1 : k == Keys.Down ? 1 : 0, cual = -1; double mejor = 1e9; PointF c = Medio(fichas[sel].Sitio);
                    for (int i = 0; i < n; i++) { PointF p = Medio(fichas[i].Sitio); double va = (p.X - c.X) * dx + (p.Y - c.Y) * dy, lado = Math.Abs((p.X - c.X) * dy) + Math.Abs((p.Y - c.Y) * dx), d = va + 2 * lado; if (i != sel && va > 4 && lado < va * 3 && d < mejor) { mejor = d; cual = i; } } if (cual >= 0) sel = cual;
                }
            }
            Despertar();
        }
        static PointF Medio(RectangleF r) { return new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); }
        void Quitar(Ficha f) { f.Cierra = Environment.TickCount | 1; Win.PostMessage(f.V, 0x10, IntPtr.Zero, IntPtr.Zero); }

        readonly Ritmo compas = new Ritmo();
        public void Cuadro(string guardar)
        {
            compas.En(monitor); double t = reloj.Elapsed.TotalSeconds, dt = compas.Paso(t, Activa && t - antes < .1); antes = t; if (!G.FondoListo) { Activa = false; if (!Abierta) Terminar(); return; }
            Limpiar(); Compas(animar ? dt : 1); bool vivo = q.Paso(dt); foreach (Ficha f in fichas) vivo |= f.X.Paso(dt) | f.Y.Paso(dt) | f.W.Paso(dt) | f.H.Paso(dt); if (!animar) { q.Fijar(q.Meta); foreach (Ficha f in fichas) foreach (Muelle m in new[] { f.X, f.Y, f.W, f.H }) m.Fijar(m.Meta); vivo = false; }
            if (!Abierta && q.X < .004) { Terminar(); return; }
            // El fondo se cierra enseguida, mientras las vistas aun tapan las ventanas de verdad, y al volver se abre lo ultimo.
            double fondo = Math.Max(0, Math.Min(1, q.X * 5)), op = Math.Max(0, Math.Min(1, (q.X - .45) * 2.2)); Estilo es = estilo(); Escena e = new Escena(); float fuera = (float)(120 * E); e.Opacidad = (float)fondo; e.DockX = e.DockY = -fuera; e.DockW = monitor.Width + 2 * fuera; e.DockH = monitor.Height + 2 * fuera;
            e.Radio = 4; e.Borde = (float)(es.Borde * E); e.Curvatura = 1; e.Brillo = es.Brillo; e.LuzX = -.45f; e.LuzY = -.86f; e.Tinte = -.46f; e.Contraste = 1; G.Empezar(e, (float)(22 * E), new Rectangle(0, 0, monitor.Width, monitor.Height));
            Zona bajo = Abierta ? Bajo() : null; encima = pulsada != null ? pulsada.Id : bajo == null ? "" : bajo.Id; zonas.Clear(); if (fichas.Count == 0) Texto("No hay ventanas abiertas", 20, 600 * E, monitor.Width / 2.0, libre.Y + libre.Height / 2, .5, .8 * op);
            for (int i = 0; i < fichas.Count; i++)
            {
                Ficha f = fichas[i]; double x = f.X.X, y = f.Y.X, w = f.W.X, h = f.H.X; bool se = encima == "v" + i || encima == "x" + i; Textura ic = icono(f.V); float[] azul = i == sel ? Acento : null;
                if (f.Abajo)
                {
                    Fondo(x, y, w, h, h / 2, (i == sel ? .85 : .12) * op, azul); Boton("v" + i, x, y, w, h, h / 2, 0, op, delegate { Cerrar(f.V); }); double l = 26 * E; if (ic.Ver != IntPtr.Zero) G.Pieza(ic, w < 90 * E ? x + (w - l) / 2 : x + 10 * E, y + (h - l) / 2, l, l, 0, op, 1); if (w >= 90 * E) Texto(f.Titulo, 12.5, w - 58 * E, x + 44 * E, y + h / 2, 0, op); continue;
                }
                Rectangle va = Rectangle.FromLTRB((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(x + w), (int)Math.Round(y + h)); // A la que no se ha movido no se le dice nada: cada aviso a Windows cuesta.
                if (f.Mini != IntPtr.Zero && va != f.Puesta) { f.Puesta = va; Win.MINI p = new Win.MINI(); p.Que = 0x1 | 0x4 | 0x8; p.Visible = 1; p.Opacidad = 255; p.Donde.L = va.Left; p.Donde.T = va.Top; p.Donde.R = va.Right; p.Donde.B = va.Bottom; Win.DwmUpdateThumbnailProperties(f.Mini, ref p); }
                double b = 9 * E, pie = 32 * E, medio = x + w / 2, ly = y + h + 18 * E; if (i == sel) Fondo(x - b, y - b, w + 2 * b, h + b + pie, 16 * E, .80 * op, azul); Boton("v" + i, x - b, y - b, w + 2 * b, h + b + pie, 16 * E, 0, op, delegate { Cerrar(f.V); });
                if (f.Mini == IntPtr.Zero && ic.Ver != IntPtr.Zero) { double l = Math.Min(96 * E, Math.Min(w, h) * .6); Fondo(x, y, w, h, 12 * E, .10 * op, null); G.Pieza(ic, medio - l / 2, y + (h - l) / 2, l, l, 0, op, 1); }
                double tope = Math.Max(60 * E, w - 76 * E), tw = Medida(f.Titulo, 12.5, tope), k = 20 * E, ix = medio - (tw + k + 6 * E) / 2; if (ic.Ver != IntPtr.Zero) G.Pieza(ic, ix, ly - k / 2, k, k, 0, op, 1); Texto(f.Titulo, 12.5, tope, ix + k + 6 * E, ly, 0, op);
                if (se || i == sel) { double c = 22 * E, cx = x + w - c; Boton("x" + i, cx, ly - c / 2, c, c, c / 2, .18, op, delegate { Quitar(f); }); Simbolo("\uE711", 9.5, cx + c / 2, ly, op); }
            }
            if (guardar != null) G.Guardar(guardar); G.Presentar(); Cuadros++; Activa = vivo || Luciendo || Grafico.Virando;
        }
        static readonly float[] Acento = { .04f, .48f, 1f };
        // ---------- Para pruebas ----------
        public Point Sitio(string que, IntPtr h) { int i = fichas.FindIndex(delegate(Ficha f) { return f.V == h; }); foreach (Zona z in zonas) if (z.Id == que + i) return new Point((int)(monitor.X + z.R.X + z.R.Width / 2), (int)(monitor.Y + z.R.Y + z.R.Height / 2)); return Point.Empty; }
        public bool Tiene(IntPtr h) { return fichas.Exists(delegate(Ficha f) { return f.V == h; }); }
        public bool Bien { get { return Separadas(fichas.ConvertAll<RectangleF>(delegate(Ficha f) { return f.Sitio; }), libre); } }
        public static bool Separadas(List<RectangleF> l, RectangleF a) { a.Inflate(1, 1); for (int i = 0; i < l.Count; i++) { if (l[i].Width < 8 || !a.Contains(l[i])) return false; for (int j = 0; j < i; j++) if (l[i].IntersectsWith(l[j])) return false; } return true; }
    }

    sealed partial class Dock
    {
        Panorama panorama; public Panorama PanoramaDe { get { return panorama; } }
        void PrepararPanorama() { panorama = new Panorama(g, escala, animar, Simulado, delegate { return Estilo.De(aj); }, IconoDeVentana, Empujar); }
        public void VerTodas()
        {
            if (panorama.Abierta) { panorama.Cerrar(IntPtr.Zero); return; } if (cerrando || completa || lamina != null) return;
            uint pid; IntPtr f = Win.GetForegroundWindow(); Win.GetWindowThreadProcessId(f, out pid); using (Process yo = Process.GetCurrentProcess()) if (f == IntPtr.Zero || pid == yo.Id) f = ultima;
            CerrarPanel(); if (HojaAbierta) hoja.Cerrar(); Refrescar(); panorama.Abrir(monitor, Techo_, Suelo, Win.VentanasDeApps(), f);
            // El dock y la barra superior siguen encima, a mano.
            foreach (IntPtr h in new[] { lienzo.Handle, minis.Handle, entrada.Handle }) Win.SetWindowPos(h, (IntPtr)(-1), 0, 0, 0, 0, 0x13); if (ConBarra) superior.Subir();
        }
    }

    static partial class Programa
    {
        // Solo elige y cierra ventanas propias: el Mapa de caracteres y una que se niega a cerrarse.
        static void PruebaPanorama(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Panorama v = d.PanoramaDe; Process mapa = null, terca = null; IntPtr m = IntPtr.Zero, otra = IntPtr.Zero, t = IntPtr.Zero; int habia = 0; d.AjustesDe.Panorama = true; Rectangle todo = Screen.PrimaryScreen.Bounds; Func<string, string> f = delegate(string n) { return Path.Combine(dir, n + ".png"); };
            Action abre = delegate { TeclaWin.Simular(0x5B, 0x09); }; Func<string> quien = delegate { IntPtr h = Win.GetForegroundWindow(); return h == m ? "mapa" : h == t && t != IntPtr.Zero ? "la terca" : h == otra ? "la anterior" : h == v.Entrada.Handle ? "la vista" : Win.Clase(h); }; Action<string, IntPtr> clic = delegate(string q, IntPtr h) { v.Mover(v.Sitio("v", h)); v.Cuadro(null); v.Cuadro(null); v.Mover(v.Sitio(q, h)); v.Cuadro(null); v.Mover(v.Sitio(q, h)); v.Pulsar(); v.Levantar(MouseButtons.Left); };
            Random az = new Random(7); int mal = 0; for (int n = 1; n <= 30; n++) for (int r = 0; r < 20; r++) { List<RectangleF> l = new List<RectangleF>(); for (int i = 0; i < n; i++) l.Add(new RectangleF(az.Next(2000), az.Next(1000), 120 + az.Next(2440), 60 + az.Next(1380))); RectangleF a = new RectangleF(34, 60, 2492, 1240); if (!Panorama.Separadas(Panorama.Repartir(l, a, 38, 36), a)) mal++; } log.AppendLine("Repartos de 1 a 30 ventanas: 600, mal " + mal);
            en(5000, delegate { otra = Win.GetForegroundWindow(); mapa = Process.Start("charmap.exe"); }); en(2000, delegate { mapa.Refresh(); m = mapa.MainWindowHandle; if (m == IntPtr.Zero) throw new InvalidOperationException("El mapa no se abrió"); Win.AlFrente(m); });
            en(400, delegate { abre(); }); en(130, delegate { Pantalla(f("a-mitad"), todo); });
            en(1000, delegate { habia = v.Cuantas; log.AppendLine("Windows + Tab: abierta " + v.Abierta + ", ventanas " + v.Cuantas + " de " + Win.VentanasDeApps().Count + ", en vivo " + v.EnVivo + ", minimizadas " + v.Minimizadas + ", sin pisarse " + v.Bien + ", al frente " + quien() + ", dock escondido " + d.Escondido + ", cuadros " + v.Cuadros); v.Mover(v.Sitio("v", m)); v.Cuadro(null); v.Cuadro(null); });
            en(300, delegate { Pantalla(f("abierta"), todo); v.Cuadro(f("fondo")); d.Cuadro(f("dock")); v.Mover(new Point(-9999, -9999)); IntPtr antes = v.Elegida; bool cambia = false; foreach (byte k in new byte[] { 0x25, 0x26, 0x27, 0x28 }) { v.Tecla((Keys)k, false); cambia |= v.Elegida != antes; } log.AppendLine("Flechas: cambia la marcada " + cambia); if (v.TieneFoco) TeclaWin.Simular(0x1B); });
            en(130, delegate { Pantalla(f("volviendo"), todo); }); en(1000, delegate { log.AppendLine("Esc: abierta " + v.Abierta + ", terminada " + (v.Cuantas == 0 && !v.Activa) + ", al frente " + quien()); Win.AlFrente(otra); });
            en(400, delegate { abre(); }); en(900, delegate { clic("v", m); }); en(900, delegate { log.AppendLine("Clic en el mapa: abierta " + v.Abierta + ", al frente " + quien()); abre(); }); en(900, delegate { abre(); }); en(900, delegate { log.AppendLine("Otra vez Windows + Tab: abierta " + v.Abierta + ", al frente " + quien()); Win.ShowWindow(m, 6); });
            en(600, delegate { abre(); }); en(900, delegate { log.AppendLine("Con el mapa minimizado: minimizadas " + v.Minimizadas + ", sin pisarse " + v.Bien); Pantalla(f("minimizada"), todo); clic("v", m); }); en(900, delegate { log.AppendLine("Clic en la minimizada: al frente " + quien() + ", minimizada " + Win.IsIconic(m)); abre(); });
            en(900, delegate { clic("x", m); }); en(900, delegate { log.AppendLine("Cerrarla con la x: sigue en la vista " + v.Tiene(m) + ", quedan " + (v.Cuantas - habia) + ", abierta " + v.Abierta + ", sin pisarse " + v.Bien); v.Mover(new Point(todo.X + 3, todo.Y + todo.Height / 2)); v.Pulsar(); v.Levantar(MouseButtons.Left); });
            en(900, delegate { log.AppendLine("Clic en el vacio: abierta " + v.Abierta); ProcessStartInfo p = new ProcessStartInfo("powershell.exe", "-NoProfile -Command \"Add-Type -AssemblyName System.Windows.Forms; $f = New-Object Windows.Forms.Form; $f.Text = 'Ventana terca'; $f.Add_FormClosing({ $_.Cancel = $true }); [void]$f.ShowDialog()\""); p.UseShellExecute = false; p.CreateNoWindow = true; terca = Process.Start(p); });
            en(3500, delegate { t = Win.VentanasDeApps().Find(delegate(IntPtr h) { return Win.Titulo(h) == "Ventana terca"; }); Win.AlFrente(otra); }); en(300, delegate { abre(); }); en(900, delegate { log.AppendLine("Ventana que no se cierra: esta " + v.Tiene(t)); clic("x", t); });
            en(2500, delegate { log.AppendLine("Se va a ella: abierta " + v.Abierta + ", al frente " + quien()); terca.Kill(); }); en(700, delegate { Win.AlFrente(otra); d.Menu(d.Iconos[Math.Min(2, d.Iconos.Count - 1)]); }); en(900, delegate { d.HojaDe.Cuadro(f("menu")); d.HojaDe.Cerrar(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}