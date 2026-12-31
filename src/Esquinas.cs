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
    // Windows redondea las ventanas con un radio fijo, y las maximizadas nada. Aqui se redondean mas: en cada esquina se pone
    // una lamina diminuta que ensena, en vivo, lo que hay detras de la ventana. No se toca la ventana ni se le pide nada.
    // Lo que se ve lo compone Windows, fila a fila y con el borde suave: en reposo no cuesta nada.
    sealed class Esquinas
    {
        [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref Win.RECT m);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint c, out byte a, out uint f);

        // La sombra que Windows pone a sus ventanas, medida: dos desenfoques de su caja. Por filas: clara activa, clara de atras, oscura activa, oscura de atras; arriba y abajo.
        static readonly double[][] Sombras = { new[] { .231, 31.370, 16.515, .108, 6.611, 2.090 }, new[] { .343, 59.341, 39.645, .156, 6.625, 6.602 }, new[] { .112, 15.325, 12.397, .103, 5.889, 1.457 }, new[] { .270, 11.365, 3.465, .053, 6.325, 109.639 }, new[] { .508, 30.788, 14.694, .281, 6.921, 2.012 }, new[] { .456, 7.954, 5.879, .705, 69.506, 43.105 }, new[] { .310, 11.788, 7.780, .168, 4.907, .518 }, new[] { .311, 25.003, 24.112, .347, 5.860, 3.516 } };
        static double Phi(double x) { double t = 1 / (1 + .3275911 * Math.Abs(x)), e = 1 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - .284496736) * t + .254829592) * t * Math.Exp(-x * x); return x < 0 ? -e : e; }
        static double Mancha(double x, double y, double s, double dy) { const double W = 224, H = 131; s *= 1.41421356; y -= dy; return .25 * (Phi(x / s) - Phi((x - W) / s)) * (Phi(y / s) - Phi((y - H) / s)); } // La caja con la que se midio.
        static double Oscuridad(double[] p, double x, double y) { return 1 - (1 - p[0] * Mancha(x, y, p[1], p[2])) * (1 - p[3] * Mancha(x, y, p[4], p[5])); }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Mezcla { public byte Op, Marca, Alfa, Formato; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dc, IntPtr p, ref Size t, IntPtr de, ref Point o, int c, ref Mezcla m, int f);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        readonly Dictionary<int, Bitmap> sombras = new Dictionary<int, Bitmap>();
        // Lo que falta en la esquina recortada: la sombra, que sigue igual que alrededor, y el contorno fino de la ventana, que ahora va por la curva.
        Bitmap Sombra(int k, int modo, int r)
        {
            Bitmap b; int clave = modo * 4 + k; if (sombras.TryGetValue(clave, out b)) return b; bool abajo = k >= 2; double[] p = Sombras[modo * 2 + (abajo ? 1 : 0)]; double e = escala; b = new Bitmap(r, r, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            System.Drawing.Imaging.BitmapData q = b.LockBits(new Rectangle(0, 0, r, r), System.Drawing.Imaging.ImageLockMode.WriteOnly, b.PixelFormat); int[] fila = new int[r]; double borde = Math.Max(1, Math.Round(e)), dentro = r - borde;
            for (int y = 0; y < r; y++)
            {
                for (int x = 0; x < r; x++)
                {
                    int fuera = 0, linea = 0; for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++) { double u = r - (x + (i + .5) / 8), v = r - (y + (j + .5) / 8), d = u * u + v * v; if (d > dentro * dentro) fuera++; if (d > dentro * dentro && d <= r * (double)r) linea++; }
                    double s = Oscuridad(p, (x + .5) / e, abajo ? 131 - (y + .5) / e : (y + .5) / e) * fuera / 64, l = .405 * linea / 64, a = 1 - (1 - s) * (1 - l); int c = (int)Math.Round(116 * l); fila[k % 2 == 0 ? x : r - 1 - x] = (int)Math.Round(a * 255) << 24 | c << 16 | c << 8 | c;
                }
                Marshal.Copy(fila, 0, (IntPtr)((long)q.Scan0 + (long)(abajo ? r - 1 - y : y) * q.Stride), r);
            }
            b.UnlockBits(q); return sombras[clave] = b;
        }
        static int Modo(IntPtr h, bool activa) { int v; return (DwmGetWindowAttribute(h, 20, out v, 4) >= 0 && v != 0 ? 2 : 0) + (activa ? 0 : 1); }
        void Sombrear(Caso c)
        {
            int m = Modo(c.V, Win.GetForegroundWindow() == c.V); if (c.Sombras.Count == 0 || c.Modo == m) return; c.Modo = m;
            for (int k = 0; k < 4; k++)
            {
                Bitmap b = Sombra(k, m, c.R); IntPtr dc = CreateCompatibleDC(IntPtr.Zero), i = b.GetHbitmap(Color.FromArgb(0)), era = SelectObject(dc, i); Point o = Point.Empty; Size t = b.Size; Mezcla z = new Mezcla(); z.Alfa = 255; z.Formato = 1;
                try { UpdateLayeredWindow(c.Sombras[k].Handle, IntPtr.Zero, IntPtr.Zero, ref t, dc, ref o, 0, ref z, 2); } finally { SelectObject(dc, era); DeleteObject(i); DeleteDC(dc); }
            }
        }
        sealed class Capa : Form
        {
            readonly Rectangle sitio;
            public Capa(Rectangle r, Color c) { sitio = r; BackColor = c; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; }
            protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x80000 | 0x8000000 | 0x20 | 0x80; c.Style = unchecked((int)0x80000000); c.X = sitio.X; c.Y = sitio.Y; c.Width = sitio.Width; c.Height = sitio.Height; return c; } }
            protected override bool ShowWithoutActivation { get { return true; } }
        }
        sealed class Caso { public int Modo = -1, R; public readonly List<Capa> Sombras = new List<Capa>(); public IntPtr V; public Rectangle De; public string Firma; public readonly List<Capa> Capas = new List<Capa>(); public readonly List<IntPtr> Minis = new List<IntPtr>(); }
        struct Tramo { public int X, Y, An; public byte Op; }
        struct Detras { public IntPtr V; public Rectangle De; public Point Origen; }

        const int Tope = 12; readonly Thread hilo; Control ancla; volatile int radio; readonly Dictionary<IntPtr, Caso> casos = new Dictionary<IntPtr, Caso>(); readonly Win.EventoProc oye; readonly List<IntPtr> ganchos = new List<IntPtr>();
        System.Windows.Forms.Timer tras, ronda; IntPtr moviendo; List<Tramo> tramos, llenos; int hechos; readonly double escala; volatile string fallo = "";
        public volatile string Diario = ""; public string Fallo { get { return fallo; } }
        public volatile int Cuantas, Vueltas;
        public int Radio { get { return radio; } set { if (radio == value) return; radio = value; Pedir_(); } }
        public Esquinas(int radio, double escala) { this.radio = radio; this.escala = escala; oye = Oir; hilo = new Thread(Correr); hilo.IsBackground = true; hilo.Name = "Esquinas"; hilo.SetApartmentState(ApartmentState.STA); hilo.Start(); }
        public void Quitar() { try { if (ancla != null) ancla.BeginInvoke((Action)Application.ExitThread); } catch (InvalidOperationException) { } hilo.Join(1200); }
        void Pedir_() { try { if (ancla != null) ancla.BeginInvoke((Action)delegate { Pedir(15); }); } catch (InvalidOperationException) { } }

        void Correr()
        {
            Win.SetThreadDpi();
            try
            {
                ancla = new Control(); IntPtr n = ancla.Handle;
                tras = new System.Windows.Forms.Timer(); tras.Tick += delegate { tras.Stop(); Repasar(); }; ronda = new System.Windows.Forms.Timer(); ronda.Interval = 1500; ronda.Tick += delegate { if (!tras.Enabled) Repasar(); }; ronda.Start();
                foreach (uint[] r in new[] { new uint[] { 3, 3 }, new uint[] { 0x0A, 0x0B }, new uint[] { 0x16, 0x17 }, new uint[] { 0x8001, 0x8003 }, new uint[] { 0x800B, 0x800B }, new uint[] { 0x8017, 0x8018 } }) ganchos.Add(Win.SetWinEventHook(r[0], r[1], IntPtr.Zero, oye, 0, 0, r[0] == 3 ? 0u : 2u)); // Tambien cuando pasa delante un panel propio: la ventana de atras cambia de sombra.
                Pedir(200); Application.Run();
            }
            catch (Exception x) { fallo = x.Message; }
            finally { foreach (IntPtr g in ganchos) Win.UnhookWinEvent(g); foreach (Caso c in new List<Caso>(casos.Values)) Soltar(c); foreach (Bitmap b in sombras.Values) b.Dispose(); if (ancla != null) ancla.Dispose(); }
        }
        void Pedir(int ms) { tras.Stop(); tras.Interval = ms; tras.Start(); }
        void Oir(IntPtr g, uint ev, IntPtr h, int obj, int hijo, uint hilo, uint ms)
        {
            if (obj != 0 || hijo != 0) return; Caso c;
            if (ev == 0x800B)
            {
                // Al moverla se quitan: irian un cuadro por detras. Vuelven en cuanto se para.
                if (!casos.TryGetValue(h, out c)) { if (Win.GetAncestor(h, 2) == h && !tras.Enabled) Pedir(120); return; }
                if (Sitio(h) != c.De) { Soltar(c); Pedir(120); } return;
            }
            if (ev == 0x0A) { moviendo = h; return; } if (ev == 0x0B) { moviendo = IntPtr.Zero; Pedir(30); return; }
            if (ev == 3) { foreach (Caso q in casos.Values) Sombrear(q); if (casos.TryGetValue(h, out c)) Subir(c); Pedir(60); return; }
            if ((ev == 0x16 || ev == 0x8001) && casos.TryGetValue(h, out c)) Soltar(c);
            if (Win.GetAncestor(h, 2) == h || ev == 0x8001) Pedir(90);
        }

        static Rectangle Sitio(IntPtr h) { Rectangle r = Win.Marco(h); return Win.IsZoomed(h) ? Rectangle.Intersect(r, Screen.FromHandle(h).WorkingArea) : r; }
        static bool Coinciden(Rectangle a, Rectangle b, int k, int d) { return Math.Abs(k % 2 == 0 ? a.Left - b.Left : a.Right - b.Right) < d && Math.Abs(k < 2 ? a.Top - b.Top : a.Bottom - b.Bottom) < d; }
        bool Sirve(IntPtr h, Rectangle r, ref bool falta)
        {
            long e = (long)Win.GetWindowLongPtr(h, -16), x = (long)Win.GetWindowLongPtr(h, -20); if (r.Width < 240 || r.Height < 140 || h == moviendo || (e & 0xC40000) == 0 || Win.IsHungAppWindow(h)) return false;
            if ((x & 0x80000) != 0) { uint c, f; byte a; if (!GetLayeredWindowAttributes(h, out c, out a, out f)) return false; if ((f & 2) != 0 && a < 255) { falta = true; return false; } } // Aun esta saliendo de su icono.
            return !Dock.Cubre(h, Win.Clase(h), Screen.FromHandle(h).Bounds);
        }
        // Cuanto tapa cada punto de la esquina de arriba a la izquierda. Los de en medio, uno a uno.
        static List<Tramo> Medir(int r, double corte)
        {
            List<Tramo> l = new List<Tramo>();
            for (int y = 0; y < r; y++)
            {
                int lleno = 0;
                for (int x = 0; x < r; x++)
                {
                    int d = 0; for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++) { double u = r - (x + (i + .5) / 8), v = r - (y + (j + .5) / 8); if (u * u + v * v > corte * corte) d++; }
                    if (d == 64) { lleno++; continue; } if (lleno > 0) { l.Add(new Tramo { Y = y, An = lleno, Op = 255 }); lleno = 0; } if (d == 0) break; l.Add(new Tramo { X = x, Y = y, An = 1, Op = (byte)(d * 255 / 64) });
                }
                if (lleno > 0) l.Add(new Tramo { Y = y, An = lleno, Op = 255 }); // La fila del contorno va entera.
            }
            return l;
        }
        void Repasar()
        {
            Vueltas++; StringBuilder nota = new StringBuilder(); int r = radio; if (tramos == null || hechos != r) { tramos = Medir(r, r - Math.Max(1, Math.Round(escala))); llenos = Medir(r, r); hechos = r; foreach (Bitmap b in sombras.Values) b.Dispose(); sombras.Clear(); foreach (Caso c in new List<Caso>(casos.Values)) c.Firma = ""; }
            List<IntPtr> l = Win.VentanasDeApps(); List<Rectangle> donde = new List<Rectangle>(); for (int i = l.Count - 1; i >= 0; i--) if (Win.IsIconic(l[i])) l.RemoveAt(i); foreach (IntPtr h in l) donde.Add(Sitio(h));
            HashSet<IntPtr> siguen = new HashSet<IntPtr>(); bool falta = false; IntPtr mesa = FindWindow("Progman", null); Win.RECT m; if (mesa == IntPtr.Zero || !Win.GetWindowRect(mesa, out m)) return;
            for (int i = 0; i < l.Count && siguen.Count < Tope; i++)
            {
                IntPtr h = l[i]; Rectangle d = donde[i]; bool tapada = false; for (int j = 0; j < i && !tapada; j++) tapada = donde[j].Contains(d) && donde[j] != d; nota.Append(i + (tapada ? " tapada" : Sirve(h, d, ref falta) ? " sirve" : " no sirve") + " " + d + "; "); if (tapada || !Sirve(h, d, ref falta)) continue;
                List<Detras>[] fondos = new List<Detras>[4]; StringBuilder firma = new StringBuilder(d + "|" + r);
                for (int k = 0; k < 4; k++)
                {
                    Rectangle q = new Rectangle(k % 2 == 0 ? d.Left : d.Right - r, k < 2 ? d.Top : d.Bottom - r, r, r); List<Detras> f = fondos[k] = new List<Detras>(); bool lleno = false;
                    // Una que tiene ahi mismo su propia esquina tambien la ensena redonda: se mira mas atras.
                    for (int j = i + 1; j < l.Count && f.Count < 3 && !lleno; j++) { if (!donde[j].IntersectsWith(q) || Coinciden(donde[j], d, k, r)) continue; Win.RECT w; if (!Win.GetWindowRect(l[j], out w)) continue; Detras b = new Detras(); b.V = l[j]; b.De = donde[j]; b.Origen = new Point(w.L, w.T); f.Add(b); lleno = donde[j].Contains(q); }
                    if (!lleno) { Detras b = new Detras(); b.V = mesa; b.De = Rectangle.FromLTRB(m.L, m.T, m.R, m.B); b.Origen = new Point(m.L, m.T); f.Add(b); }
                    firma.Append('|'); foreach (Detras b in f) firma.Append(b.V).Append(b.De);
                }
                siguen.Add(h); Caso c; string s = firma.ToString(); if (casos.TryGetValue(h, out c) && c.Firma == s) { Sombrear(c); if (!Encima(c)) Subir(c); continue; }
                Caso n = new Caso(); n.V = h; n.De = d; n.Firma = s; n.R = r; bool toda = Win.IsZoomed(h);
                if (!toda) { for (int k = 0; k < 4; k++) { Capa a = new Capa(new Rectangle(k % 2 == 0 ? d.Left : d.Right - r, k < 2 ? d.Top : d.Bottom - r, r, r), Color.Black); n.Sombras.Add(a); n.Capas.Add(a); } Sombrear(n); }
                for (int k = 0; k < 4; k++) Hacer(n, k, r, fondos[k], toda);
                casos[h] = n; Subir(n); if (c != null) Tirar(c); // La vieja se quita con la nueva ya puesta.
            }
            foreach (Caso c in new List<Caso>(casos.Values)) if (!siguen.Contains(c.V)) Soltar(c); Cuantas = casos.Count; Diario = nota.ToString(); if (falta) Pedir(150);
        }
        void Hacer(Caso c, int k, int r, List<Detras> f, bool toda)
        {
            Rectangle q = new Rectangle(k % 2 == 0 ? c.De.Left : c.De.Right - r, k < 2 ? c.De.Top : c.De.Bottom - r, r, r); Capa a = new Capa(q, Color.Black); IntPtr h = a.Handle; Win.SetLayeredWindowAttributes(h, 0, 255, 2); Win.RECT t; t.L = t.T = t.R = t.B = -1; DwmExtendFrameIntoClientArea(h, ref t); c.Capas.Add(a);
            foreach (Tramo p in toda ? llenos : tramos)
            {
                int x = k % 2 == 0 ? p.X : r - p.X - p.An, y = k < 2 ? p.Y : r - 1 - p.Y; Rectangle z = new Rectangle(q.X + x, q.Y + y, p.An, 1);
                // De atras adelante. En los puntos a medias solo la de delante: sumadas taparian de mas.
                if (p.Op == 255) for (int i = f.Count - 1; i >= 0; i--) Mini(c, h, f[i].V, f[i].Origen, q.Location, Rectangle.Intersect(z, f[i].De), 255);
                else { int i = f.FindIndex(delegate(Detras b) { return b.De.Contains(z); }); if (i >= 0) Mini(c, h, f[i].V, f[i].Origen, q.Location, z, p.Op); }
            }
        }
        static void Mini(Caso c, IntPtr en, IntPtr de, Point origen, Point esquina, Rectangle z, byte op)
        {
            if (z.Width <= 0 || z.Height <= 0) return; IntPtr m; if (Win.DwmRegisterThumbnail(en, de, out m) < 0) return; c.Minis.Add(m); Win.MINI p = new Win.MINI(); p.Que = 1 | 2 | 4 | 8; p.Visible = 1; p.Opacidad = op;
            p.Donde.L = z.X - esquina.X; p.Donde.T = z.Y - esquina.Y; p.Donde.R = p.Donde.L + z.Width; p.Donde.B = p.Donde.T + z.Height; p.Fuente.L = z.X - origen.X; p.Fuente.T = z.Y - origen.Y; p.Fuente.R = p.Fuente.L + z.Width; p.Fuente.B = p.Fuente.T + z.Height; Win.DwmUpdateThumbnailProperties(m, ref p);
        }
        static bool Mia(Caso c, IntPtr h) { foreach (Capa a in c.Capas) if (!a.IsDisposed && a.Handle == h) return true; return false; }
        // Justo encima de su ventana y debajo de todo lo demas.
        static bool Encima(Caso c) { IntPtr h = c.V; for (int i = 0; i < c.Capas.Count; i++) { h = GetWindow(h, 3); if (h == IntPtr.Zero || !Mia(c, h)) return false; } return true; }
        static void Subir(Caso c)
        {
            if (!IsWindow(c.V) || Encima(c)) return; IntPtr p = GetWindow(c.V, 3); while (p != IntPtr.Zero && Mia(c, p)) p = GetWindow(p, 3); bool alta = ((long)Win.GetWindowLongPtr(c.V, -20) & 8) != 0;
            if (p == IntPtr.Zero) p = alta ? (IntPtr)(-1) : (IntPtr)(-2); // Pedir «la primera» no vale: Windows deja delante a la ventana activa. Detras de la que tiene encima, si.
            foreach (Capa a in c.Capas) { Win.SetWindowPos(a.Handle, p, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40 | 0x200); p = a.Handle; }
        }
        void Soltar(Caso c) { casos.Remove(c.V); Cuantas = casos.Count; Tirar(c); }
        static void Tirar(Caso c) { foreach (Capa a in c.Capas) if (!a.IsDisposed) Win.ShowWindow(a.Handle, 0); foreach (IntPtr m in c.Minis) Win.DwmUnregisterThumbnail(m); foreach (Capa a in c.Capas) a.Dispose(); c.Capas.Clear(); c.Minis.Clear(); }
    }

    sealed partial class Dock
    {
        Esquinas grandes; public Esquinas GrandesDe { get { return grandes; } }
        // El ajuste «Redondear todas las ventanas» manda. Con el radio de Windows no hace falta nada mas.
        void PonerGrandes()
        {
            bool si = aj.Redondas && aj.Radio > Ajustes.RadioMenor && !cerrando; int r = (int)Math.Round(aj.Radio * escala);
            if (!si) { if (grandes != null) { grandes.Quitar(); grandes = null; } } else if (grandes == null) grandes = new Esquinas(r, escala); else grandes.Radio = r;
        }
        void PonerRadio(int v) { if (v == aj.Radio) return; aj.Radio = v; Apuntar(); PonerGrandes(); if (HojaAbierta) hoja.Despertar(); }
    }

    static partial class Programa
    {
        // Usa solo ventanas propias. Mira los puntos de las cuatro esquinas: fuera del arco, lo de detras; dentro, la ventana.
        static void PruebaEsquinas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Process a1 = null, b1 = null; IntPtr h = IntPtr.Zero, o = IntPtr.Zero; Rectangle libre = Screen.PrimaryScreen.WorkingArea, sitio = new Rectangle(libre.X + 500, libre.Y + 200, 900, 600); Process yo = Process.GetCurrentProcess(); TimeSpan cpu = TimeSpan.Zero; int vueltas = 0;
            Action<string, bool> di = delegate(string t, bool bien) { log.AppendLine((bien ? "Bien, " : "MAL, ") + t); };
            Action<string> foto = delegate(string n) { Rectangle m = Win.IsZoomed(h) ? libre : Win.Marco(h); using (Bitmap b = new Bitmap(4 * 480, 480)) using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half; for (int k = 0; k < 4; k++) using (Bitmap p = new Bitmap(48, 48)) { using (Graphics q = Graphics.FromImage(p)) q.CopyFromScreen(k % 2 == 0 ? m.Left - 12 : m.Right - 36, k < 2 ? m.Top - 12 : m.Bottom - 36, 0, 0, p.Size); g.DrawImage(p, k * 480, 0, 470, 470); } b.Save(Path.Combine(dir, n + ".png")); } };
            Func<int> cortadas = delegate { Rectangle m = Win.IsZoomed(h) ? libre : Win.Marco(h); int n = 0; using (Bitmap p = new Bitmap(1, 1)) using (Graphics q = Graphics.FromImage(p)) for (int k = 0; k < 4; k++) { q.CopyFromScreen(k % 2 == 0 ? m.Left + 4 : m.Right - 5, k < 2 ? m.Top + 4 : m.Bottom - 5, 0, 0, p.Size); Color fuera = p.GetPixel(0, 0); q.CopyFromScreen(k % 2 == 0 ? m.Left + 26 : m.Right - 27, k < 2 ? m.Top + 26 : m.Bottom - 27, 0, 0, p.Size); Color dentro = p.GetPixel(0, 0); if (Math.Abs(fuera.R - dentro.R) + Math.Abs(fuera.G - dentro.G) + Math.Abs(fuera.B - dentro.B) > 24) n++; } return n; };
            Func<Process> abre = delegate { return Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--ventana") { UseShellExecute = false }); };
            en(3500, delegate { libre = Screen.FromPoint(sitio.Location).WorkingArea; d.VerEscritorio(); }); en(1500, delegate { a1 = abre(); }); en(2500, delegate { a1.Refresh(); h = a1.MainWindowHandle; Win.Colocar(h, sitio); }); en(900, delegate { foto("normal"); di("ventana normal, esquinas cortadas " + cortadas() + " de 4", cortadas() == 4); Win.ShowWindow(h, 3); });
            en(1300, delegate { foto("llena"); di("maximizada, esquinas cortadas " + cortadas() + " de 4", cortadas() == 4); yo.Refresh(); cpu = yo.TotalProcessorTime; vueltas = d.GrandesDe.Vueltas; });
            en(5000, delegate { yo.Refresh(); log.AppendLine("Quieta 5 s: CPU de todo el dock " + ((yo.TotalProcessorTime - cpu).TotalSeconds / 5 * 100).ToString("0.0") + " % de un núcleo, repasos " + (d.GrandesDe.Vueltas - vueltas) + ", ventanas " + d.GrandesDe.Cuantas); b1 = abre(); });
            en(2500, delegate { b1.Refresh(); o = b1.MainWindowHandle; Win.ShowWindow(o, 3); }); en(1300, delegate { IntPtr era = h; h = o; di("dos maximizadas, se ve el fondo y no la de atrás: " + cortadas() + " de 4", cortadas() == 4); foto("dos"); log.AppendLine("  " + d.GrandesDe.Diario + " es " + o + " " + Win.Marco(o) + " delante " + (Win.GetForegroundWindow() == o)); h = era; Win.ShowWindow(h, 9); Win.Colocar(h, sitio); Win.Activar(h); });
            en(1300, delegate { foto("sobre-otra"); di("normal delante de una maximizada, sale delante " + (Win.GetForegroundWindow() == h), true); Win.ShowWindow(o, 6); }); en(1200, delegate { Win.Activar(h); });
            en(700, delegate { di("al volver a ella siguen: " + cortadas(), cortadas() == 4); Win.Colocar(h, new Rectangle(sitio.X + 260, sitio.Y + 90, 820, 560)); }); en(700, delegate { di("al moverla la siguen: " + cortadas(), cortadas() == 4); d.PreferenciasDe.Alternar("redondas"); }); en(700, delegate { di("apagadas, ninguna lámina", d.GrandesDe == null); d.PreferenciasDe.Alternar("redondas"); });
            en(1200, delegate { di("encendidas, vuelven: " + cortadas(), cortadas() == 4 && d.GrandesDe.Fallo == ""); Win.ShowWindow(h, 6); }); en(1200, delegate { di("minimizada, no queda nada: " + d.GrandesDe.Cuantas, d.GrandesDe.Cuantas == 0); a1.Kill(); b1.Kill(); });
            en(500, delegate { d.AbrirAjustes(); }); en(900, delegate { d.PreferenciasDe.Ir("radio"); }); en(700, delegate { d.HojaDe.Cuadro(Path.Combine(dir, "ajustes.png")); d.HojaDe.Cerrar(); d.VerEscritorio(); }); en(1200, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // Quita iconos de las cuatro maneras y mira que cada uno se vaya encogiendo en su sitio y los demas cierren el hueco sin saltos.
        static void PruebaQuitar(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            const string N = "Mapa de prueba"; const MouseButtons I = MouseButtons.Left; string exe = Path.Combine(Environment.SystemDirectory, "charmap.exe"); double t0 = 0, salto = 0, antesL = -1; int n = 0, baja = 0; App q = null; Stopwatch r = Stopwatch.StartNew(); Dictionary<App, double> era = new Dictionary<App, double>(); double fin = 0;
            Action mide = delegate { double t = r.Elapsed.TotalMilliseconds; if (q == null) return; n++; if (q.Lado < antesL - .01) baja++; antesL = q.Lado; foreach (App a in d.Iconos) { double x; if (a != q && era.TryGetValue(a, out x)) salto = Math.Max(salto, Math.Abs(a.Centro - x)); era[a] = a.Centro; } if (fin == 0 && d.Iconos.IndexOf(q) < 0) fin = t - t0; };
            Func<string> pap = delegate { App a = d.Iconos.Find(delegate(App z) { return z.Nombre.StartsWith("Papelera") && !z.Saliendo; }); return a == null ? "-" : a.Nombre; };
            d.AlMedir += mide; Action<string> empieza = delegate(string s) { q = d.Iconos.Find(delegate(App a) { return a.Nombre == s && !a.Saliendo; }); n = baja = 0; salto = fin = 0; antesL = double.MaxValue; era.Clear(); foreach (App a in d.Iconos) era[a] = a.Centro; t0 = r.Elapsed.TotalMilliseconds; };
            Action<string> acaba = delegate(string s) { log.AppendLine((q != null && fin > 200 && baja > 15 && salto < 12 ? "Bien, " : "MAL, ") + s + ": " + n + " cuadros, encoge en " + baja + ", tarda " + fin.ToString("0") + " ms, el mayor paso de los demás " + salto.ToString("0.0") + " puntos"); q = null; };
            Action pon = delegate { d.Anclar(exe, N, null); }; Action<int> tira = delegate(int k) { foreach (int ms in new[] { 50, 80, 80, 100 }) { string f = "q" + k + "-" + pasos.Count; en(ms, delegate { d.Cuadro(Path.Combine(dir, f + ".png")); }); } };
            en(4500, pon); en(1500, delegate { empieza(N); d.QuitarDelDock(N); }); en(1200, delegate { acaba("con el menú"); pon(); });
            en(1200, delegate { Point p = d.Sitio(N); d.Mover(p); d.Pulsar(p, I); d.Mover(new Point(p.X, p.Y - 20)); Point b = d.Sitio(pap()); d.Mover(new Point(b.X - 30, p.Y)); }); en(700, delegate { Point b = d.Sitio(pap()); d.Mover(b); }); en(500, delegate { empieza(N); d.Levantar(d.Sitio(pap()), I); }); tira(2); en(1200, delegate { acaba("a la papelera"); d.Salir_(); });
            en(500, pon); en(1200, delegate { empieza(N); d.QuitarDelDock(N); }); tira(3); en(1200, delegate { acaba("otra vez"); q = null; string nom = d.NombreDeFijo(0); empieza(nom); d.PreferenciasDe.Alternar("fijo-inicio"); }); en(1500, delegate { acaba("Inicio, desde Ajustes"); d.PreferenciasDe.Alternar("fijo-inicio"); });
            en(1200, delegate { log.AppendLine((d.Sitio(d.NombreDeFijo(0)) != Point.Empty ? "Bien" : "MAL") + ", Inicio vuelve"); empieza(pap()); d.PreferenciasDe.Alternar("papelera"); }); en(1500, delegate { acaba("la papelera"); d.PreferenciasDe.Alternar("papelera"); }); en(1200, delegate { log.AppendLine((d.Sitio(pap()) != Point.Empty ? "Bien" : "MAL") + ", la papelera vuelve"); d.PreferenciasDe.Alternar("papelera"); });
            en(120, delegate { d.PreferenciasDe.Alternar("papelera"); }); en(900, delegate { d.Mover(d.Sitio(d.NombreDeFijo(0))); }); en(800, delegate { d.Cuadro(Path.Combine(dir, "inicio-0.png")); Point p = d.Sitio(d.NombreDeFijo(0)); d.Pulsar(p, I); d.Levantar(p, I); }); for (int i = 1; i < 6; i++) { int k = i; en(40, delegate { d.Cuadro(Path.Combine(dir, "inicio-" + k + ".png")); }); } en(600, delegate { d.HojaDe.Cerrar(); d.Salir_(); }); en(1200, delegate { log.AppendLine((d.Sitio(pap()) != Point.Empty ? "Bien" : "MAL") + ", quitar y poner seguido la deja puesta"); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}
