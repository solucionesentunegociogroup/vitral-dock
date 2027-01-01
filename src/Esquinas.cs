using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Windows.Forms;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace DockPropio
{
    // Lee lo que hay detras de las esquinas: Windows lo pone, en vivo, en una ventana fuera de la pantalla, y de ahi se copia. Solo trabaja cuando algo de ahi cambia.
    unsafe sealed class Mirilla : IDisposable
    {
        IntPtr dev, ctx, lee; readonly int ancho, alto; readonly IDirect3DDevice rt; readonly Direct3D11CaptureFramePool cola; readonly GraphicsCaptureSession sesion; readonly TypedEventHandler<Direct3D11CaptureFramePool, object> alLlegar;
        public readonly int[] Puntos; public long Hora;
        public Mirilla(IntPtr ventana, int w, int h, Action llega)
        {
            ancho = w; alto = h; Puntos = new int[w * h]; IntPtr q; Grafico.Comun(out dev, out ctx);
            q = Com.Como(ctx, "9B7E4E00-342C-4106-A19F-4F2704F689F0"); Com.L(q, 5, 1); Com.Soltar(ref q); IntPtr dxgi = Com.Como(dev, "54ec77fa-1377-44e6-8c32-88fd5f44c84c"); Com.Ok(Grafico.CreateDirect3D11DeviceFromDXGIDevice(dxgi, out q)); Com.Soltar(ref dxgi); rt = (IDirect3DDevice)Marshal.GetObjectForIUnknown(q); Marshal.Release(q);
            int* d = stackalloc int[11]; d[0] = w; d[1] = h; d[2] = d[3] = 1; d[4] = 87; d[5] = 1; d[6] = 0; d[7] = 3; d[8] = 0; d[9] = 0x20000; d[10] = 0; IntPtr r; Com.Ok(Com.L(dev, 5, (long)d, 0, (long)&r)); lee = r;
            ICapturaInterop interop = (ICapturaInterop)(object)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem)); Guid iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760"); q = interop.CreateForWindow(ventana, ref iid); GraphicsCaptureItem item = (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(q); Marshal.Release(q);
            cola = Direct3D11CaptureFramePool.CreateFreeThreaded(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, new SizeInt32 { Width = w, Height = h }); sesion = cola.CreateCaptureSession(item); sesion.IsCursorCaptureEnabled = false; try { SinBorde(); } catch (Exception) { }
            alLlegar = delegate { llega(); }; cola.FrameArrived += alLlegar; sesion.StartCapture();
        }
        void SinBorde() { sesion.IsBorderRequired = false; }
        // Falso si no hay nada nuevo. La hora es la del cuadro, para saber si ya trae lo que se pidio.
        public bool Leer(bool prisa)
        {
            Direct3D11CaptureFrame ultimo = null, c; while ((c = cola.TryGetNextFrame()) != null) { if (ultimo != null) ultimo.Dispose(); ultimo = c; } if (ultimo == null) return false;
            using (ultimo)
            {
                Guid iid = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); IntPtr tx = ((IAccesoDxgi)(object)ultimo.Surface).GetInterface(ref iid); int* caja = stackalloc int[6]; caja[0] = caja[1] = caja[2] = 0; caja[3] = ancho; caja[4] = alto; caja[5] = 1;
                Com.L(ctx, 46, (long)lee, 0, 0, 0, 0, (long)tx, 0, (long)caja); Marshal.Release(tx); Hora = ultimo.SystemRelativeTime.Ticks; long* q = stackalloc long[2];
                // Al arrastrar se pregunta sin parar, para no perder ni un cuadro; si no, se descansa entre pregunta y pregunta.
                // Se pregunta sin quedarse esperando dentro de la tarjeta: asi el dock sigue dibujando.
                Com.L(ctx, 111); int mal, vez = 0; while ((mal = Com.L(ctx, 14, (long)lee, 0, 1, 0x100000, (long)q)) == unchecked((int)0x887A000A)) { if (++vez < (prisa ? 400 : 8)) Thread.Sleep(0); else Thread.Sleep(1); } Com.Ok(mal); int paso = (int)(q[1] & 0xffffffff);
                for (int y = 0; y < alto; y++) Marshal.Copy((IntPtr)(q[0] + (long)y * paso), Puntos, y * ancho, ancho); Com.L(ctx, 15, (long)lee, 0); return true;
            }
        }
        public static long Ahora { get { return (long)(Stopwatch.GetTimestamp() * (1e7 / Stopwatch.Frequency)); } }
        public void Dispose() { cola.FrameArrived -= alLlegar; sesion.Dispose(); cola.Dispose(); Com.Soltar(ref lee); Com.Soltar(ref ctx); Com.Soltar(ref dev); }
    }

    // Windows redondea las ventanas con un radio fijo, y las maximizadas nada. Aqui se redondean mas: en cada esquina se pone
    // una lamina diminuta con lo que hay detras de la ventana, recortado por la curva. No se toca la ventana ni se le pide nada.
    // Antes la curva la componia Windows con cientos de trozos, y el escritorio entero perdia cuadros: ahora es una imagen por esquina.
    unsafe sealed class Esquinas
    {
        [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref Win.RECT m);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint c, out byte a, out uint f);
        [DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int n); [DllImport("user32.dll")] static extern IntPtr DeferWindowPos(IntPtr d, IntPtr h, IntPtr tras, int x, int y, int w, int a, uint f); [DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr d);

        // La sombra que Windows pone a sus ventanas, medida: dos desenfoques de su caja. Por filas: clara activa, clara de atras, oscura activa, oscura de atras; arriba y abajo.
        static readonly double[][] Sombras = { new[] { .231, 31.370, 16.515, .108, 6.611, 2.090 }, new[] { .343, 59.341, 39.645, .156, 6.625, 6.602 }, new[] { .112, 15.325, 12.397, .103, 5.889, 1.457 }, new[] { .270, 11.365, 3.465, .053, 6.325, 109.639 }, new[] { .508, 30.788, 14.694, .281, 6.921, 2.012 }, new[] { .456, 7.954, 5.879, .705, 69.506, 43.105 }, new[] { .310, 11.788, 7.780, .168, 4.907, .518 }, new[] { .311, 25.003, 24.112, .347, 5.860, 3.516 } };
        static double Phi(double x) { double t = 1 / (1 + .3275911 * Math.Abs(x)), e = 1 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - .284496736) * t + .254829592) * t * Math.Exp(-x * x); return x < 0 ? -e : e; }
        static double Mancha(double x, double y, double s, double dy) { const double W = 224, H = 131; s *= 1.41421356; y -= dy; return .25 * (Phi(x / s) - Phi((x - W) / s)) * (Phi(y / s) - Phi((y - H) / s)); } // La caja con la que se midio.
        static double Oscuridad(double[] p, double x, double y) { return 1 - (1 - p[0] * Mancha(x, y, p[1], p[2])) * (1 - p[3] * Mancha(x, y, p[4], p[5])); }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Mezcla { public byte Op, Marca, Alfa, Formato; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dc, IntPtr p, ref Size t, IntPtr de, ref Point o, int c, ref Mezcla m, int f);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        [StructLayout(LayoutKind.Sequential)] struct Cabecera { public int N, W, H; public short Planos, Bits; public int Modo, Peso, X, Y, Usa, Valen; }
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr d, ref Cabecera c, int u, out IntPtr bits, IntPtr s, int o);
        readonly Dictionary<int, int[]> sombras = new Dictionary<int, int[]>(); int[] curva, curvaToda;
        // Lo que falta en la esquina recortada: la sombra, que sigue igual que alrededor, y el contorno fino de la ventana, que ahora va por la curva.
        int[] Sombra(int k, int modo, int r)
        {
            int[] b; int clave = modo * 4 + k; if (sombras.TryGetValue(clave, out b)) return b; bool abajo = k >= 2; double[] p = Sombras[modo * 2 + (abajo ? 1 : 0)]; double e = escala; b = new int[r * r]; double borde = Math.Max(1, Math.Round(e)), dentro = r - borde;
            for (int y = 0; y < r; y++) for (int x = 0; x < r; x++)
            {
                int fuera = 0, linea = 0; for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++) { double u = r - (x + (i + .5) / 8), v = r - (y + (j + .5) / 8), d = u * u + v * v; if (d > dentro * dentro) fuera++; if (d > dentro * dentro && d <= r * (double)r) linea++; }
                double s = Oscuridad(p, (x + .5) / e, abajo ? 131 - (y + .5) / e : (y + .5) / e) * fuera / 64, l = .405 * linea / 64, a = 1 - (1 - s) * (1 - l); int c = (int)Math.Round(116 * l); b[(abajo ? r - 1 - y : y) * r + (k % 2 == 0 ? x : r - 1 - x)] = (int)Math.Round(a * 255) << 24 | c << 16 | c << 8 | c;
            }
            return sombras[clave] = b;
        }
        // Cuanto tapa cada punto de la esquina de arriba a la izquierda, de 0 a 256.
        static int[] Curva(int r, double corte)
        {
            int[] l = new int[r * r]; for (int y = 0; y < r; y++) for (int x = 0; x < r; x++) { int d = 0; for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++) { double u = r - (x + (i + .5) / 8), v = r - (y + (j + .5) / 8); if (u * u + v * v > corte * corte) d++; } l[y * r + x] = d * 4; } return l;
        }
        static int Modo(IntPtr h, bool activa) { int v; return (DwmGetWindowAttribute(h, 20, out v, 4) >= 0 && v != 0 ? 2 : 0) + (activa ? 0 : 1); }

        sealed class Capa : Form
        {
            readonly Rectangle sitio;
            public Capa(Rectangle r) { sitio = r; BackColor = Color.Black; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; }
            protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x80000 | 0x8000000 | 0x20 | 0x80; c.Style = unchecked((int)0x80000000); c.X = sitio.X; c.Y = sitio.Y; c.Width = sitio.Width; c.Height = sitio.Height; return c; } }
            protected override bool ShowWithoutActivation { get { return true; } }
        }
        struct Detras { public IntPtr V; public Rectangle De; public Point Origen; }
        sealed class Pieza { public Capa A; public readonly List<Detras> De = new List<Detras>(); public readonly List<IntPtr> Minis = new List<IntPtr>(); public Point Donde; public long Pide; public bool Lista, Pintar; public int[] Visto; }
        sealed class Caso { public IntPtr V; public Rectangle De; public bool Toda, Vuela, Puesta; public int Modo = -1, Ranura; public readonly Pieza[] P = new Pieza[4]; }

        const int Tope = 12; readonly Thread hilo; Control ancla; volatile int radio; readonly Dictionary<IntPtr, Caso> casos = new Dictionary<IntPtr, Caso>(); readonly Win.EventoProc oye; readonly List<IntPtr> ganchos = new List<IntPtr>(); readonly bool[] ranuras = new bool[Tope];
        Pulso tras, espera; System.Windows.Forms.Timer ronda; IntPtr moviendo; int r; readonly double escala; volatile string fallo = ""; Capa taller; Mirilla mira; int avisado, seguidas; double ultima, descansa; readonly Stopwatch reloj = Stopwatch.StartNew(); IntPtr dc, dib, era; int* lienzo; List<Detras> fuentes = new List<Detras>();
        public volatile string Diario = ""; public string Fallo { get { return fallo; } }
        public volatile int Cuantas, Vueltas, Pintadas; public double Preparar;
        public int Radio { get { return radio; } set { if (radio == value) return; radio = value; Pedir_(); } }
        public Esquinas(int radio, double escala) { this.radio = radio; this.escala = escala; oye = Firme.Oye(Oir); hilo = new Thread(Correr); hilo.IsBackground = true; hilo.Name = "Esquinas"; hilo.SetApartmentState(ApartmentState.STA); hilo.Start(); }
        public void Quitar() { try { if (ancla != null) ancla.BeginInvoke((Action)Application.ExitThread); } catch (InvalidOperationException) { } hilo.Join(1200); }
        void Pedir_() { try { if (ancla != null) ancla.BeginInvoke((Action)delegate { Pedir(15); }); } catch (InvalidOperationException) { } }

        void Correr()
        {
            Win.SetThreadDpi(); Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { fallo = e.Exception.Message; Firme.Apuntar(e.Exception); };
            try
            {
                ancla = new Control(); IntPtr n = ancla.Handle; espera = new Pulso(); espera.Tick += delegate { espera.Stop(); Mirar(true); };
                tras = new Pulso(); tras.Tick += delegate { tras.Stop(); Repasar(); }; ronda = new System.Windows.Forms.Timer(); ronda.Interval = 1500; ronda.Tick += delegate { if (!tras.Enabled) Repasar(); }; ronda.Start();
                foreach (uint[] q in new[] { new uint[] { 3, 3 }, new uint[] { 0x0A, 0x0B }, new uint[] { 0x16, 0x17 }, new uint[] { 0x8001, 0x8003 }, new uint[] { 0x800B, 0x800B }, new uint[] { 0x8017, 0x8018 } }) ganchos.Add(Win.SetWinEventHook(q[0], q[1], IntPtr.Zero, oye, 0, 0, q[0] == 3 ? 0u : 2u)); // Tambien cuando pasa delante un panel propio: la ventana de atras cambia de sombra.
                Pedir(200); Application.Run();
            }
            catch (Exception x) { fallo = x.Message; Firme.Apuntar(x); }
            finally { foreach (IntPtr g in ganchos) Win.UnhookWinEvent(g); Desmontar(); if (tras != null) tras.DestroyHandle(); if (espera != null) espera.DestroyHandle(); if (ancla != null) ancla.Dispose(); }
        }
        // El taller mide cuatro esquinas de ancho y una fila por ventana.
        void Montar(int nuevo)
        {
            Desmontar(); r = nuevo; curva = Curva(r, r - Math.Max(1, Math.Round(escala))); curvaToda = Curva(r, r); taller = new Capa(new Rectangle(-30000, -30000, 4 * r, Tope * r)); IntPtr h = taller.Handle; Win.SetLayeredWindowAttributes(h, 0, 255, 2); Win.RECT t; t.L = t.T = t.R = t.B = -1; DwmExtendFrameIntoClientArea(h, ref t); Win.SetWindowPos(h, (IntPtr)1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40);
            Cabecera c = new Cabecera(); c.N = 40; c.W = r; c.H = -r; c.Planos = 1; c.Bits = 32; IntPtr b; dc = CreateCompatibleDC(IntPtr.Zero); dib = CreateDIBSection(dc, ref c, 0, out b, IntPtr.Zero, 0); era = SelectObject(dc, dib); lienzo = (int*)b;
            avisado = 0; Control a = ancla; mira = new Mirilla(h, 4 * r, Tope * r, delegate { if (Interlocked.Exchange(ref avisado, 1) == 0) try { a.BeginInvoke((Action)delegate { Mirar(false); }); } catch (InvalidOperationException) { } });
        }
        void Desmontar()
        {
            foreach (Caso c in new List<Caso>(casos.Values)) Soltar(c); if (mira != null) { mira.Dispose(); mira = null; } if (taller != null) { taller.Dispose(); taller = null; } if (dc != IntPtr.Zero) { SelectObject(dc, era); DeleteObject(dib); DeleteDC(dc); dc = IntPtr.Zero; } sombras.Clear(); r = 0;
        }
        // La grafica se ha reiniciado o no deja mirar: quedan las esquinas de Windows y se vuelve a intentar al rato. Solo se apunta la primera vez.
        void Falla(Exception x) { if (fallo == "") Firme.Apuntar(x); fallo = x.Message; try { Desmontar(); } catch (Exception) { casos.Clear(); mira = null; } descansa = reloj.Elapsed.TotalMilliseconds + (seguidas++ == 0 ? 1000 : 30000); }
        void Pedir(int ms) { tras.Stop(); tras.Interval = ms; tras.Start(); }
        readonly HashSet<IntPtr> conocidas = new HashSet<IntPtr>();
        void Oir(IntPtr g, uint ev, IntPtr h, int obj, int hijo, uint hilo, uint ms)
        {
            if (obj != 0 || hijo != 0) return; Caso c;
            if (ev == 0x800B)
            {
                // Si la lleva la persona, van con ella. Si la mueve un programa se esconden y vuelven en cuanto se para.
                if (!casos.TryGetValue(h, out c)) { if (Win.GetAncestor(h, 2) == h && !tras.Enabled) Pedir(120); return; }
                if (Win.IsIconic(h)) { Soltar(c); return; } if (c.Vuela) { Acompanar(c); return; } if (Sitio(h) != c.De) { Soltar(c); Pedir(60); } return;
            }
            if (ev == 0x0A) { moviendo = h; Coger(h); return; } if (ev == 0x0B) { moviendo = IntPtr.Zero; if (casos.TryGetValue(h, out c)) c.Vuela = false; Thread.CurrentThread.Priority = ThreadPriority.Normal; Pedir(30); return; }
            if (ev == 3) { foreach (Caso q in casos.Values) Sombrear(q); if (casos.TryGetValue(h, out c)) Subir(c); Pedir(60); return; }
            if ((ev == 0x16 || ev == 0x8001) && casos.TryGetValue(h, out c)) Soltar(c);
            if ((ev == 0x8001 || ev == 0x8003 || ev == 0x8018) && !conocidas.Contains(h)) return; // Se fue algo que no era una ventana: un globo, un menu. Detras de las esquinas todo sigue igual.
            if (Win.GetAncestor(h, 2) == h || ev == 0x8001) Pedir(ev == 0x17 || ev == 0x8002 ? 40 : 90);
        }

        static Rectangle Sitio(IntPtr h) { Rectangle q = Win.Marco(h); return Win.IsZoomed(h) ? Rectangle.Intersect(q, Screen.FromHandle(h).WorkingArea) : q; }
        static Rectangle Rincon(Rectangle d, int k, int r) { return new Rectangle(k % 2 == 0 ? d.Left : d.Right - r, k < 2 ? d.Top : d.Bottom - r, r, r); }
        static bool Coinciden(Rectangle a, Rectangle b, int k, int d) { return Math.Abs(k % 2 == 0 ? a.Left - b.Left : a.Right - b.Right) < d && Math.Abs(k < 2 ? a.Top - b.Top : a.Bottom - b.Bottom) < d; }
        bool Sirve(IntPtr h, Rectangle q, ref bool falta)
        {
            long e = (long)Win.GetWindowLongPtr(h, -16), x = (long)Win.GetWindowLongPtr(h, -20); if (q.Width < 240 || q.Height < 140 || h == moviendo || (e & 0xC40000) == 0 || Win.IsHungAppWindow(h)) return false;
            if ((x & 0x80000) != 0) { uint c, f; byte a; if (!GetLayeredWindowAttributes(h, out c, out a, out f)) return false; if ((f & 2) != 0 && a < 255) { falta = true; return false; } } // Aun esta saliendo de su icono.
            return !Dock.Cubre(h, Win.Clase(h), Screen.FromHandle(h).Bounds);
        }
        static bool Mesa(out Detras b) { b = new Detras(); b.V = FindWindow("Progman", null); Win.RECT m; if (b.V == IntPtr.Zero || !Win.GetWindowRect(b.V, out m)) return false; b.De = Rectangle.FromLTRB(m.L, m.T, m.R, m.B); b.Origen = new Point(m.L, m.T); return true; }
        // Lo que se ve detras de una esquina, de delante atras. Una que tiene ahi mismo su propia esquina tambien la ensena redonda: se mira mas atras.
        List<Detras> Fondo(List<Detras> l, int desde, Rectangle d, int k, Detras mesa)
        {
            Rectangle q = Rincon(d, k, r); List<Detras> f = new List<Detras>(); for (int j = desde; j < l.Count && f.Count < 3; j++) { if (!l[j].De.IntersectsWith(q) || Coinciden(l[j].De, d, k, r)) continue; f.Add(l[j]); if (l[j].De.Contains(q)) return f; } f.Add(mesa); return f;
        }
        List<Detras> Ventanas()
        {
            List<Detras> l = new List<Detras>(); foreach (IntPtr h in Win.VentanasDeApps()) { Win.RECT w; if (Win.IsIconic(h) || !Win.GetWindowRect(h, out w)) continue; Detras b = new Detras(); b.V = h; b.De = Sitio(h); b.Origen = new Point(w.L, w.T); l.Add(b); } return l;
        }
        void Repasar()
        {
            Vueltas++; StringBuilder nota = new StringBuilder(); if (reloj.Elapsed.TotalMilliseconds < descansa) return; if (mira == null || r != radio) { try { Montar(radio); } catch (Exception x) { Falla(x); return; } } Detras mesa; if (!Mesa(out mesa)) return; List<Detras> l = Ventanas(); conocidas.Clear(); foreach (Detras v in l) conocidas.Add(v.V); HashSet<IntPtr> siguen = new HashSet<IntPtr>(); bool falta = false; List<int> nuevas = new List<int>();
            for (int i = 0; i < l.Count && siguen.Count < Tope; i++)
            {
                IntPtr h = l[i].V; Rectangle d = l[i].De; Caso c; if (h == moviendo && casos.TryGetValue(h, out c) && c.Vuela) { siguen.Add(h); continue; }
                bool tapada = false; for (int j = 0; j < i && !tapada; j++) tapada = l[j].De.Contains(d) && l[j].De != d; bool sirve = !tapada && Sirve(h, d, ref falta); nota.Append(i + (tapada ? " tapada" : sirve ? " sirve" : " no sirve") + " " + d + "; "); if (sirve) { siguen.Add(h); nuevas.Add(i); }
            }
            foreach (Caso c in new List<Caso>(casos.Values)) if (!siguen.Contains(c.V)) Soltar(c);
            foreach (int i in nuevas)
            {
                IntPtr h = l[i].V; Rectangle d = l[i].De; bool toda = Win.IsZoomed(h); Caso c; if (casos.TryGetValue(h, out c) && (c.De != d || c.Toda != toda)) { Soltar(c); c = null; }
                if (c == null) { int n = Array.IndexOf(ranuras, false); if (n < 0) break; ranuras[n] = true; c = new Caso(); c.V = h; c.De = d; c.Toda = toda; c.Ranura = n; for (int k = 0; k < 4; k++) { c.P[k] = new Pieza(); c.P[k].A = new Capa(Rincon(d, k, r)); IntPtr q = c.P[k].A.Handle; } casos[h] = c; }
                for (int k = 0; k < 4; k++) Poner(c, k, Fondo(l, i + 1, d, k, mesa)); Sombrear(c); if (c.Puesta && !Encima(c)) Subir(c);
            }
            Contar(); Diario = nota.ToString(); if (falta) Pedir(150);
        }
        // Dice a Windows que poner en la casilla de esta esquina. Si las ventanas son las mismas basta con moverlas.
        void Poner(Caso c, int k, List<Detras> f)
        {
            Pieza p = c.P[k]; Rectangle q = Rincon(c.De, k, r); bool mismas = f.Count == p.De.Count && p.Minis.Count == f.Count, igual = mismas && p.Donde == q.Location; for (int i = 0; i < f.Count && mismas; i++) { mismas = f[i].V == p.De[i].V; igual &= mismas && f[i].De == p.De[i].De && f[i].Origen == p.De[i].Origen; } if (igual && mismas) return;
            if (!mismas) { foreach (IntPtr m in p.Minis) Win.DwmUnregisterThumbnail(m); p.Minis.Clear(); for (int i = f.Count - 1; i >= 0; i--) { IntPtr m; if (Win.DwmRegisterThumbnail(taller.Handle, f[i].V, out m) < 0) m = IntPtr.Zero; p.Minis.Insert(0, m); } } // De atras adelante.
            for (int i = 0; i < f.Count; i++)
            {
                Rectangle z = Rectangle.Intersect(q, f[i].De); Win.MINI n = new Win.MINI(); n.Que = 1 | 2 | 4 | 8; n.Visible = z.Width > 0 && z.Height > 0 ? 1 : 0; n.Opacidad = 255; n.Donde.L = k * r + z.X - q.X; n.Donde.T = c.Ranura * r + z.Y - q.Y; n.Donde.R = n.Donde.L + z.Width; n.Donde.B = n.Donde.T + z.Height;
                n.Fuente.L = z.X - f[i].Origen.X; n.Fuente.T = z.Y - f[i].Origen.Y; n.Fuente.R = n.Fuente.L + z.Width; n.Fuente.B = n.Fuente.T + z.Height; if (p.Minis[i] != IntPtr.Zero) Win.DwmUpdateThumbnailProperties(p.Minis[i], ref n);
            }
            p.De.Clear(); p.De.AddRange(f); p.Donde = q.Location; p.Pide = Mirilla.Ahora; p.Lista = false; if (!espera.Enabled) { espera.Interval = 90; espera.Start(); } // Si no llega cuadro es que se ve igual que antes.
        }
        // Ha llegado una imagen del taller. Con un video detras llegarian cientos por segundo: basta con treinta, salvo al arrastrar.
        void Mirar(bool yaEsta)
        {
            if (mira == null) return; double t = reloj.Elapsed.TotalMilliseconds; bool prisa = moviendo != IntPtr.Zero; if (!prisa && !yaEsta) foreach (Caso c in casos.Values) foreach (Pieza p in c.P) prisa |= !p.Lista;
            if (!prisa && !yaEsta && t - ultima < 33) { if (!espera.Enabled) { espera.Interval = Math.Max(1, (int)(34 - t + ultima)); espera.Start(); } return; }
            avisado = 0; try { if (mira.Leer(moviendo != IntPtr.Zero)) { seguidas = 0; fallo = ""; } } catch (Exception x) { Falla(x); return; } ultima = t; bool queda = false; int an = 4 * r; long tope = Mirilla.Ahora - 800000;
            foreach (Caso c in casos.Values)
            {
                bool todas = true; for (int k = 0; k < 4; k++)
                {
                    Pieza p = c.P[k]; if (!p.Lista) { if (mira.Hora > p.Pide || p.Pide < tope) p.Lista = true; else { queda = true; todas = false; if (!c.Vuela) continue; } }
                    int de = c.Ranura * r * an + k * r; bool cambia = p.Visto == null || p.Pintar; if (p.Visto == null) p.Visto = new int[r * r]; for (int y = 0; y < r && !cambia; y++) for (int x = 0; x < r; x++) if (p.Visto[y * r + x] != mira.Puntos[de + y * an + x]) { cambia = true; break; }
                    if (!cambia) continue; for (int y = 0; y < r; y++) Array.Copy(mira.Puntos, de + y * an, p.Visto, y * r, r); Pintar(c, k);
                }
                if (todas && !c.Puesta) { c.Puesta = true; Subir(c); }
            }
            if (queda && !espera.Enabled) { espera.Interval = 30; espera.Start(); } Contar();
        }
        void Pintar(Caso c, int k)
        {
            Pieza p = c.P[k]; if (p.Visto == null) { p.Pintar = true; return; } p.Pintar = false; Pintadas++; int[] m = c.Toda ? curvaToda : curva, s = c.Toda ? null : Sombra(k, Math.Max(0, c.Modo), r);
            for (int y = 0; y < r; y++) for (int x = 0; x < r; x++)
            {
                int i = y * r + x, v = p.Visto[i], t = m[(k < 2 ? y : r - 1 - y) * r + (k % 2 == 0 ? x : r - 1 - x)], a = t * 255 >> 8, rr = (v >> 16 & 255) * t >> 8, g = (v >> 8 & 255) * t >> 8, b = (v & 255) * t >> 8; if (t == 256) a = 255;
                if (s != null) { int q = s[i], n = 255 - (q >> 24 & 255); a = (q >> 24 & 255) + a * n / 255; rr = (q >> 16 & 255) + rr * n / 255; g = (q >> 8 & 255) + g * n / 255; b = (q & 255) + b * n / 255; } lienzo[i] = a << 24 | Math.Min(rr, a) << 16 | Math.Min(g, a) << 8 | Math.Min(b, a);
            }
            Point o = Point.Empty; Size z = new Size(r, r); Mezcla f = new Mezcla(); f.Alfa = 255; f.Formato = 1; UpdateLayeredWindow(p.A.Handle, IntPtr.Zero, IntPtr.Zero, ref z, dc, ref o, 0, ref f, 2);
        }
        void Sombrear(Caso c) { if (c.Toda) return; int m = Modo(c.V, Win.GetForegroundWindow() == c.V); if (c.Modo == m) return; c.Modo = m; for (int k = 0; k < 4; k++) Pintar(c, k); }

        // ---- Mientras se arrastra: las laminas van con la ventana y lo de detras se vuelve a leer en cada cuadro. ----
        void Coger(IntPtr h)
        {
            Caso c; if (!casos.TryGetValue(h, out c)) return; fuentes = Ventanas(); int n = fuentes.FindIndex(delegate(Detras b) { return b.V == h; }); fuentes.RemoveRange(0, n + 1); c.Vuela = true; Preparar = 0; Thread.CurrentThread.Priority = ThreadPriority.Highest;
        }
        void Acompanar(Caso c)
        {
            double t0 = reloj.Elapsed.TotalMilliseconds; Rectangle d = Sitio(c.V); if (d == c.De || d.Width < 2 * r || d.Height < 2 * r) return; c.De = d; IntPtr l = BeginDeferWindowPos(4);
            for (int k = 0; k < 4 && l != IntPtr.Zero; k++) { Rectangle q = Rincon(d, k, r); l = DeferWindowPos(l, c.P[k].A.Handle, IntPtr.Zero, q.X, q.Y, 0, 0, 0x1 | 0x4 | 0x10 | 0x200); } if (l != IntPtr.Zero) EndDeferWindowPos(l);
            bool toda = Win.IsZoomed(c.V); if (toda != c.Toda) { c.Toda = toda; c.Modo = -1; Sombrear(c); for (int k = 0; k < 4; k++) Pintar(c, k); }
            Detras mesa; if (Mesa(out mesa)) for (int k = 0; k < 4; k++) Poner(c, k, Fondo(fuentes, 0, d, k, mesa)); Preparar = Math.Max(Preparar, reloj.Elapsed.TotalMilliseconds - t0);
        }

        static bool Mia(Caso c, IntPtr h) { foreach (Pieza p in c.P) if (p.A.Handle == h) return true; return false; }
        // Justo encima de su ventana y debajo de todo lo demas.
        static bool Encima(Caso c) { IntPtr h = c.V; for (int i = 0; i < 4; i++) { h = GetWindow(h, 3); if (h == IntPtr.Zero || !Mia(c, h)) return false; } return Win.IsWindowVisible(h); }
        static void Subir(Caso c)
        {
            if (!c.Puesta || !Win.IsWindow(c.V) || Encima(c)) return; IntPtr p = GetWindow(c.V, 3); while (p != IntPtr.Zero && Mia(c, p)) p = GetWindow(p, 3); bool alta = ((long)Win.GetWindowLongPtr(c.V, -20) & 8) != 0;
            if (p == IntPtr.Zero) p = alta ? (IntPtr)(-1) : (IntPtr)(-2); // Pedir «la primera» no vale: Windows deja delante a la ventana activa. Detras de la que tiene encima, si.
            foreach (Pieza a in c.P) { Win.SetWindowPos(a.A.Handle, p, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40 | 0x200); p = a.A.Handle; } // De una en una: en bloque, las que se apoyan en otra que aun no esta puesta acaban detras.
        }
        void Contar() { int n = 0; foreach (Caso c in casos.Values) if (c.Puesta) n++; Cuantas = n; }
        void Soltar(Caso c)
        {
            casos.Remove(c.V); ranuras[c.Ranura] = false; foreach (Pieza p in c.P) { if (p == null) continue; foreach (IntPtr m in p.Minis) Win.DwmUnregisterThumbnail(m); p.Minis.Clear(); if (!p.A.IsDisposed) { Win.ShowWindow(p.A.Handle, 0); p.A.Dispose(); } } Contar(); // Al cerrar, las laminas ya no existen.
        }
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
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void NotifyWinEvent(uint e, IntPtr h, int o, int c);
        static void PruebaEsquinas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            int va = 0; Process a1 = null, b1 = null; IntPtr h = IntPtr.Zero, o = IntPtr.Zero; Rectangle libre = Screen.PrimaryScreen.WorkingArea, sitio = new Rectangle(libre.X + 500, libre.Y + 200, 900, 600); Process yo = Process.GetCurrentProcess(); TimeSpan cpu = TimeSpan.Zero; int vueltas = 0;
            Action<string, bool> di = delegate(string t, bool bien) { log.AppendLine((bien ? "Bien, " : "MAL, ") + t); };
            Action<string> foto = delegate(string n) { Rectangle m = Win.IsZoomed(h) ? libre : Win.Marco(h); using (Bitmap b = new Bitmap(4 * 480, 480)) using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half; for (int k = 0; k < 4; k++) using (Bitmap p = new Bitmap(48, 48)) { using (Graphics q = Graphics.FromImage(p)) q.CopyFromScreen(k % 2 == 0 ? m.Left - 12 : m.Right - 36, k < 2 ? m.Top - 12 : m.Bottom - 36, 0, 0, p.Size); g.DrawImage(p, k * 480, 0, 470, 470); } b.Save(Path.Combine(dir, n + ".png")); } };
            Func<int> cortadas = delegate { Rectangle m = Win.IsZoomed(h) ? libre : Win.Marco(h); int n = 0; using (Bitmap p = new Bitmap(1, 1)) using (Graphics q = Graphics.FromImage(p)) for (int k = 0; k < 4; k++) { q.CopyFromScreen(k % 2 == 0 ? m.Left + 4 : m.Right - 5, k < 2 ? m.Top + 4 : m.Bottom - 5, 0, 0, p.Size); Color fuera = p.GetPixel(0, 0); q.CopyFromScreen(k % 2 == 0 ? m.Left + 26 : m.Right - 27, k < 2 ? m.Top + 26 : m.Bottom - 27, 0, 0, p.Size); Color dentro = p.GetPixel(0, 0); if (Math.Abs(fuera.R - dentro.R) + Math.Abs(fuera.G - dentro.G) + Math.Abs(fuera.B - dentro.B) > 24) n++; } return n; };
            Func<Process> abre = delegate { return Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--ventana") { UseShellExecute = false }); };
            en(3500, delegate { libre = Screen.FromPoint(sitio.Location).WorkingArea; d.VerEscritorio(); }); en(1500, delegate { a1 = abre(); }); en(2500, delegate { a1.Refresh(); h = a1.MainWindowHandle; Win.Colocar(h, sitio); }); en(900, delegate { foto("normal"); di("ventana normal, esquinas cortadas " + cortadas() + " de 4", cortadas() == 4); Win.ShowWindow(h, 3); });
            en(1300, delegate { foto("llena"); di("maximizada, esquinas cortadas " + cortadas() + " de 4", cortadas() == 4); yo.Refresh(); cpu = yo.TotalProcessorTime; vueltas = d.GrandesDe.Vueltas; });
            en(5000, delegate { yo.Refresh(); log.AppendLine("Quieta 5 s: CPU de todo el dock " + ((yo.TotalProcessorTime - cpu).TotalSeconds / 5 * 100).ToString("0.0") + " % de un núcleo, repasos " + (d.GrandesDe.Vueltas - vueltas) + ", ventanas " + d.GrandesDe.Cuantas); b1 = abre(); });
            en(2500, delegate { b1.Refresh(); o = b1.MainWindowHandle; Win.ShowWindow(o, 3); }); en(1300, delegate { IntPtr era = h; h = o; di("dos maximizadas, se ve el fondo y no la de atrás: " + cortadas() + " de 4", cortadas() == 4); foto("dos"); log.AppendLine("  " + d.GrandesDe.Diario + " es " + o + " " + Win.Marco(o) + " delante " + (Win.GetForegroundWindow() == o)); h = era; Win.ShowWindow(h, 9); Win.Colocar(h, sitio); Win.Activar(h); });
            en(1300, delegate { foto("sobre-otra"); di("normal delante de una maximizada, sale delante " + (Win.GetForegroundWindow() == h), true); Win.ShowWindow(o, 6); }); en(1200, delegate { Win.Activar(h); });
            en(700, delegate { di("al volver a ella siguen: " + cortadas(), cortadas() == 4); Win.Colocar(h, new Rectangle(sitio.X + 260, sitio.Y + 90, 820, 560)); }); en(700, delegate { di("al moverla la siguen: " + cortadas(), cortadas() == 4); NotifyWinEvent(0x0A, h, 0, 0); });
            for (int z = 0; z < 12; z++) { int k = z; en(k == 0 ? 60 : 40, delegate { if (k > 0) { int c = cortadas(); va += c == 4 ? 1 : 0; if (k == 6) foto("arrastre"); } else va = 0; Win.Colocar(h, new Rectangle(sitio.X + 260 - k * 30, sitio.Y + 90 - k * 9, 820 + (k > 8 ? 20 : 0), 560)); }); }
            en(60, delegate { di("al arrastrarla van con ella en " + va + " de 11 paradas, prepararlas tarda " + d.GrandesDe.Preparar.ToString("0.0") + " ms, fallo <" + d.GrandesDe.Fallo + ">", va >= 11); NotifyWinEvent(0x0B, h, 0, 0); });
            en(700, delegate { di("al soltarla siguen: " + cortadas(), cortadas() == 4); foto("soltada"); d.PreferenciasDe.Alternar("redondas"); }); en(700, delegate { di("apagadas, ninguna lámina", d.GrandesDe == null); d.PreferenciasDe.Alternar("redondas"); });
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

