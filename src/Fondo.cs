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
    // Lo difuso de un fondo, a la mitad de ancho y de alto: cuesta la cuarta parte y estirado se ve igual.
    unsafe sealed class Lejos
    {
        readonly IntPtr ctx; IntPtr tex, ver, rtv, muestra, ps; readonly int W, A;
        public Lejos(IntPtr dev, IntPtr ctx, IntPtr ps, int w, int h)
        {
            this.ctx = ctx; this.ps = ps; W = (w + 1) / 2; A = (h + 1) / 2; IntPtr r; int* e = stackalloc int[13]; e[0] = W; e[1] = A; e[2] = e[3] = 1; e[4] = 10; e[5] = 1; e[6] = e[7] = 0; e[8] = 0x28; e[9] = e[10] = 0; // Con mas precision que la pantalla, para que lo oscuro no salga a franjas.
            Com.Ok(Com.L(dev, 5, (long)e, 0, (long)&r)); tex = r; Com.Ok(Com.L(dev, 7, (long)tex, 0, (long)&r)); ver = r; Com.Ok(Com.L(dev, 9, (long)tex, 0, (long)&r)); rtv = r;
            for (int i = 0; i < 13; i++) e[i] = 0; e[0] = 0x15; e[1] = e[2] = e[3] = 3; e[5] = 1; e[6] = 1; Com.Ok(Com.L(dev, 23, (long)e, (long)&r)); muestra = r;
        }
        // Deja puesto lo pintado para el paso siguiente. Quien llama vuelve a poner su lienzo.
        public void Pintar(IntPtr vs)
        {
            IntPtr nada = IntPtr.Zero, v = ver, d = rtv, m = muestra; Com.L(ctx, 8, 0, 1, (long)&nada); Com.L(ctx, 33, 1, (long)&d, 0); float* z = stackalloc float[6]; z[0] = z[1] = z[4] = 0; z[2] = W; z[3] = A; z[5] = 1; Com.L(ctx, 44, 1, (long)z); int* q = stackalloc int[4]; q[0] = q[1] = 0; q[2] = W; q[3] = A; Com.L(ctx, 45, 1, (long)q);
            Com.L(ctx, 11, (long)vs, 0, 0); Com.L(ctx, 9, (long)ps, 0, 0); Com.L(ctx, 13, 3, 0); Com.L(ctx, 33, 1, (long)&nada, 0); Com.L(ctx, 8, 0, 1, (long)&v); Com.L(ctx, 10, 0, 1, (long)&m);
        }
        public void Soltar() { Com.Soltar(ref muestra); Com.Soltar(ref rtv); Com.Soltar(ref ver); Com.Soltar(ref tex); Com.Soltar(ref ps); }
    }

    // Fondo de escritorio animado: una ventana entre los iconos y el fondo de Windows, que no se cambia. Al quitarla reaparece.
    // Trabaja en su propio hilo y con su propia tarjeta logica, para no frenar el dock.
    unsafe sealed class Fondo
    {
        public static readonly string[][] Todos = { new[] { "aurora", "Aurora", "PsAurora", "PsAuroraLejos", "PsAuroraCerca" }, new[] { "ondas", "Ondas", "PsOndas" }, new[] { "seda", "Seda", "PsSeda" }, new[] { "olas", "Olas", "PsOlas" }, new[] { "gotas", "Gotas", "PsGotas" }, new[] { "noche", "Noche", "PsNoche", "PsNocheLejos", "PsNocheCerca" } };
        // Los colores de Ondas y Seda, en el mismo orden que en paisajes.hlsl. Las cifras son la muestra que sale en Ajustes.
        public static readonly string[] Colores = { "Lavanda", "Océano", "Atardecer", "Menta", "Cereza", "Dorado", "Neón", "Grafito" };
        public static readonly float[][] Muestras = { new[] { .58f, .48f, .90f }, new[] { .10f, .55f, .85f }, new[] { .98f, .50f, .30f }, new[] { .20f, .76f, .60f }, new[] { .90f, .24f, .46f }, new[] { .92f, .70f, .30f }, new[] { .62f, .16f, .96f }, new[] { .50f, .54f, .60f } };
        public static bool ConColor(string id) { return id == "ondas" || id == "seda"; }
        volatile int color; int previo; double mezcla = 1; public int Color { get { return color; } set { color = value; foreach (Fondo q in otros) q.Color = value; } }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr tras, string c, string t);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetParent(IntPtr h, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowEx(int ex, string c, string t, int s, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr d);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr a, IntPtr b, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref Point p);
        [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int v);
        sealed class Lamina { public IntPtr Salida; public bool SinSalida; public IntPtr H, Cadena, Rtv; public Rectangle De; public int W, A; }

        readonly Thread hilo; volatile bool fin; volatile string cual; volatile string fallo = ""; public string Fallo { get { return fallo; } } int cuadros, puestas; public int Cuadros { get { return cuadros; } } public int Laminas { get { int n = puestas; foreach (Fondo q in otros) n += q.Laminas; return n; } } volatile Rectangle[] tapadas = new Rectangle[0]; public Rectangle[] Tapadas { set { tapadas = value; foreach (Fondo q in otros) q.Tapadas = value; } }
        readonly List<Fondo> otros = new List<Fondo>(); // Uno por pantalla, cada uno en su hilo: asi cada una va a sus hercios y no a los de la mas lenta.
        readonly Rectangle[] pantallas; public string Cual { get { return cual; } set { cual = value; foreach (Fondo q in otros) q.Cual = value; } } public bool Vivo { get { return hilo.IsAlive; } }
        public Fondo(string cual, int color, Rectangle[] pantallas) { this.cual = cual; this.color = previo = puesto = color; for (int i = 1; i < pantallas.Length; i++) otros.Add(new Fondo(cual, color, new[] { pantallas[i] })); this.pantallas = new[] { pantallas[0] }; hilo = new Thread(Correr); hilo.IsBackground = true; hilo.Priority = ThreadPriority.BelowNormal; hilo.SetApartmentState(ApartmentState.STA); hilo.Start(); }
        public void Quitar() { fin = true; foreach (Fondo q in otros) q.Quitar(); hilo.Join(1500); }

        static IntPtr Padre(out IntPtr tras)
        {
            tras = IntPtr.Zero; IntPtr r, p = FindWindow("Progman", null); if (p == IntPtr.Zero) return p; SendMessageTimeout(p, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out r); IntPtr iconos = FindWindowEx(p, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (iconos != IntPtr.Zero && ((long)Win.GetWindowLongPtr(p, -20) & 0x200000) != 0) { tras = iconos; return p; } // Windows 11 24H2 en adelante: todo cuelga de la misma ventana.
            for (IntPtr w = IntPtr.Zero; (w = FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero; ) if (FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return FindWindowEx(IntPtr.Zero, w, "WorkerW", null); return iconos != IntPtr.Zero ? IntPtr.Zero : p;
        }
        public static byte[] Codigo() { using (Stream s = typeof(Fondo).Assembly.GetManifestResourceStream("paisajes.hlsl")) using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }
        IntPtr dev, ctx, cb, vs, ps, recorte; Lejos lejos; string hecho = ""; byte[] codigo; readonly List<Lamina> laminas = new List<Lamina>();
        IntPtr Sombra(string entrada, string perfil, int ranura)
        {
            return Grafico.Crear(dev, Grafico.Compilar(codigo, "paisajes.hlsl", entrada, perfil), ranura);
        }
        void Armar()
        {
            IntPtr tras, p = Padre(out tras); if (p == IntPtr.Zero) throw new InvalidOperationException("No se encuentra el escritorio"); IntPtr fabrica, r; Guid gf = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"), gt = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); Com.Ok(Grafico.CreateDXGIFactory2(0, ref gf, out fabrica));
            foreach (Rectangle m in pantallas)
            {
                Lamina l = new Lamina(); l.De = m; Point o = m.Location; ScreenToClient(p, ref o); l.H = CreateWindowEx(0x80000 | 0x8000000 | 0x20, "Static", "", unchecked((int)0x88000000), m.X, m.Y, m.Width, m.Height, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); if (l.H == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(); laminas.Add(l);
                Win.SetLayeredWindowAttributes(l.H, 0, 255, 2); Win.SetWindowLongPtr(l.H, -16, (IntPtr)0x48000000L); if (SetParent(l.H, p) == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
                double k = Math.Min(1, 2160.0 / m.Height); l.W = (int)(m.Width * k); l.A = (int)(m.Height * k); // A los puntos de la pantalla: estirado, los bordes salian en escalones.
                int* sc = stackalloc int[12]; sc[0] = l.W; sc[1] = l.A; sc[2] = 87; sc[3] = 0; sc[4] = 1; sc[5] = 0; sc[6] = 0x20; sc[7] = 2; sc[8] = 0; sc[9] = 4; sc[10] = 3; sc[11] = 0; Com.Ok(Com.L(fabrica, 15, (long)dev, (long)l.H, (long)sc, 0, 0, (long)&r)); l.Cadena = r;
                IntPtr buf; Com.Ok(Com.L(l.Cadena, 9, 0, (long)&gt, (long)&buf)); Com.Ok(Com.L(dev, 9, (long)buf, 0, (long)&r)); l.Rtv = r; Com.Soltar(ref buf); Pintar(l, 0); Win.SetWindowPos(l.H, tras, o.X, o.Y, m.Width, m.Height, 0x50);
            }
            Com.Soltar(ref fabrica); puestas = laminas.Count;
        }
        void Desarmar() { if (lejos != null) lejos.Soltar(); lejos = null; hecho = ""; foreach (Lamina l in laminas) { Com.Soltar(ref l.Salida); Com.Soltar(ref l.Rtv); Com.Soltar(ref l.Cadena); if (IsWindow(l.H)) DestroyWindow(l.H); } laminas.Clear(); puestas = 0; if (ctx != IntPtr.Zero) { Com.L(ctx, 110); Com.L(ctx, 111); } }
        readonly Stopwatch reloj = Stopwatch.StartNew(); double tiempo = 40, antes; int puesto;
        // Con una ventana maximizada delante solo se pinta lo que asoma: la barra, el dock y las esquinas. Lo tapado se queda con el ultimo cuadro.
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Win.RECT r, int n); [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmGetEntero(IntPtr h, int a, out int v, int n);
        public static volatile bool Bloqueada, Entero; IntPtr delante; double desdeDelante, reintento; int enteros; Rectangle hueco; public bool Asoma { get { return hueco.Width > 0; } }
        Rectangle Tapado(Rectangle m)
        {
            double t = reloj.Elapsed.TotalSeconds; IntPtr f = Win.GetForegroundWindow(); if (f != delante) { delante = f; desdeDelante = t; } if (Entero || f == IntPtr.Zero || !IsZoomed(f) || !IsWindowVisible(f)) { desdeDelante = t; return Rectangle.Empty; }
            if (t - desdeDelante < .7) return Rectangle.Empty; // Mientras se agranda aun se ve lo de detras.
            Win.RECT r; int fondo; if (((long)Win.GetWindowLongPtr(f, -20) & 0x80000) != 0 || (DwmGetEntero(f, 38, out fondo, 4) >= 0 && fondo == 3) || DwmGetWindowAttribute(f, 9, out r, 16) < 0) return Rectangle.Empty; // Las que dejan ver a traves no cuentan.
            Rectangle z = Rectangle.FromLTRB(r.L, r.T, r.R, r.B); z.Intersect(m); z.Inflate(-48, -48); if (z.Width < m.Width / 2 || z.Height < m.Height / 2) return Rectangle.Empty; z.Offset(-m.X, -m.Y); return z;
        }
        void Pintar(Lamina l, int espera)
        {
            string c = cual; if (c != hecho) { string[] q = Array.Find(Todos, delegate(string[] f) { return f[0] == c; }) ?? Todos[0]; Com.Soltar(ref ps); if (lejos != null) lejos.Soltar(); lejos = null; ps = Sombra(q.Length > 3 ? q[4] : q[2], "ps_5_0", 15); if (q.Length > 3) lejos = new Lejos(dev, ctx, Sombra(q[3], "ps_5_0", 15), l.W, l.A); hecho = c; }
            float* d = stackalloc float[12]; for (int i = 0; i < 12; i++) d[i] = 0; d[0] = l.W; d[1] = l.A; d[2] = (float)tiempo; d[3] = puesto; d[4] = previo; d[5] = (float)(mezcla * mezcla * (3 - 2 * mezcla)); float* v = stackalloc float[6]; v[0] = v[1] = v[4] = 0; v[2] = l.W; v[3] = l.A; v[5] = 1; IntPtr rt = l.Rtv, b = cb;
            Com.L(ctx, 48, (long)cb, 0, 0, (long)d, 0, 0); Com.L(ctx, 43, (long)recorte); Com.L(ctx, 24, 4); Com.L(ctx, 16, 1, 1, (long)&b); Com.L(ctx, 7, 1, 1, (long)&b); if (lejos != null) lejos.Pintar(vs); Com.L(ctx, 33, 1, (long)&rt, 0); Com.L(ctx, 44, 1, (long)v); Com.L(ctx, 11, (long)vs, 0, 0); Com.L(ctx, 9, (long)ps, 0, 0); int hr;
            Rectangle h = espera > 0 ? Tapado(l.De) : Rectangle.Empty; if (h != hueco) { hueco = h; enteros = 3; } int* tr = stackalloc int[4]; // Antes de recortar, los dos lienzos quedan completos.
            if (h.Width == 0 || enteros > 0) { enteros--; tr[0] = tr[1] = 0; tr[2] = l.W; tr[3] = l.A; Com.L(ctx, 45, 1, (long)tr); Com.L(ctx, 13, 3, 0); }
            else
            {
                double k = l.W / (double)l.De.Width; int x0 = (int)(h.X * k), y0 = (int)(h.Y * k), x1 = (int)(h.Right * k), y1 = (int)(h.Bottom * k); int[] z = { 0, 0, l.W, y0, 0, y1, l.W, l.A, 0, y0, x0, y1, x1, y0, l.W, y1 };
                for (int j = 0; j < 16; j += 4) { for (int q = 0; q < 4; q++) tr[q] = z[j + q]; Com.L(ctx, 45, 1, (long)tr); Com.L(ctx, 13, 3, 0); }
            }
            // El paso lo marca la pantalla donde esta. Con el de la ventana, Windows lo frenaba a un tercio en cuanto habia otra maximizada delante.
            if (l.SinSalida && antes > reintento) { l.SinSalida = false; reintento = antes + 5; } if (espera > 0 && l.Salida == IntPtr.Zero && !l.SinSalida) { IntPtr o; if (Com.L(l.Cadena, 15, (long)&o) >= 0) l.Salida = o; else l.SinSalida = true; }
            if (espera > 0 && l.Salida != IntPtr.Zero) { if (Com.L(l.Salida, 10) >= 0) espera = 0; else { Com.Soltar(ref l.Salida); l.SinSalida = true; } }
            hr = Com.L(l.Cadena, 8, espera, 0); if (hr < 0) Com.Ok(hr); cuadros++;
        }
        void Correr()
        {
            Win.SetThreadDpi();
            try
            {
                IntPtr r; Com.Ok(Grafico.D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x28, IntPtr.Zero, 0, 7, out dev, IntPtr.Zero, out ctx)); codigo = Codigo(); vs = Sombra("VsFondo", "vs_5_0", 12); int* d = stackalloc int[6]; d[0] = 48; d[1] = 0; d[2] = 4; d[3] = d[4] = d[5] = 0; Com.Ok(Com.L(dev, 3, (long)d, 0, (long)&r)); cb = r;
                int* rs = stackalloc int[10]; rs[0] = 3; rs[1] = 1; rs[2] = rs[3] = rs[4] = rs[5] = 0; rs[6] = 1; rs[7] = 1; rs[8] = rs[9] = 0; Com.Ok(Com.L(dev, 22, (long)rs, (long)&r)); recorte = r;
                const int cada = 1; Armar();
                while (!fin)
                {
                    Application.DoEvents(); if (laminas.Exists(delegate(Lamina l) { return !IsWindow(l.H); })) { Desarmar(); Thread.Sleep(2500); if (!fin) Armar(); } // El Explorador se reinicio.
                    double t = reloj.Elapsed.TotalSeconds; double dt = Math.Min(.1, t - antes); antes = t; Rectangle[] tapa = tapadas; List<Lamina> ver = laminas.FindAll(delegate(Lamina l) { return Array.IndexOf(tapa, l.De) < 0; }); if (ver.Count == 0 || Bloqueada) { Thread.Sleep(120); continue; }
                    tiempo += dt; if (mezcla >= 1 && color != puesto) { previo = puesto; puesto = color; mezcla = 0; } mezcla = Math.Min(1, mezcla + dt * 1.6); for (int i = 0; i < ver.Count; i++) Pintar(ver[i], i == ver.Count - 1 ? cada : 0); if (reloj.Elapsed.TotalSeconds - t < .0015) Thread.Sleep(8); // Con la pantalla apagada nada espera: que no de vueltas sin parar.
                }
            }
            catch (Exception x) { fallo = x.Message; }
            finally { try { Desarmar(); Com.Soltar(ref ps); Com.Soltar(ref vs); Com.Soltar(ref cb); Com.Soltar(ref recorte); Com.Soltar(ref ctx); Com.Soltar(ref dev); } catch (Exception) { } }
        }
    }

    // La presentacion de fondos de Windows. No tiene boton de pausa: se le pide que cambie cada 24 dias y despues se le devuelve su tiempo.
    static class Pase
    {
        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFondos { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); void k(); [PreserveSig] int Poner(int azar, uint cada); [PreserveSig] int Leer(out int azar, out uint cada); void l(); [PreserveSig] int Estado(out int e); }
        [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class Fondos { }
        public const uint Quieto = 0x7FFFFFFF; public static bool Ficticio; public static uint Falso = 1800000; // En las pruebas no se toca la de verdad.
        static bool Leer(out int azar, out uint cada) { azar = 1; cada = Falso; if (Ficticio) return true; IFondos f = (IFondos)new Fondos(); try { int e; return f.Leer(out azar, out cada) >= 0 && f.Estado(out e) >= 0 && (e & 2) != 0; } finally { Marshal.ReleaseComObject(f); } }
        static void Poner(int azar, uint cada) { if (Ficticio) { Falso = cada; return; } IFondos f = (IFondos)new Fondos(); try { f.Poner(azar, cada); } finally { Marshal.ReleaseComObject(f); } }
        public static void Cuidar(Ajustes aj, bool pausa)
        {
            if (!pausa && aj.PaseAntes == 0) return;
            try
            {
                int azar; uint cada; bool hay = Leer(out azar, out cada);
                if (pausa) { if (hay && cada != Quieto) { aj.PaseAntes = cada; aj.Guardar(); Poner(azar, Quieto); } return; } // Primero queda apuntado.
                if (cada == Quieto) Poner(azar, aj.PaseAntes); aj.PaseAntes = 0; aj.Guardar(); // Si la persona puso otro tiempo entretanto, manda el suyo.
            }
            catch (Exception) { }
        }
        public static void Reponer(string dir) { if (File.Exists(Path.Combine(dir, "ajustes.ini"))) Cuidar(new Ajustes(dir), false); }
    }

    sealed partial class Dock
    {
        void CuidarPase() { if (Simulado) Pase.Ficticio = true; Pase.Cuidar(aj, aj.Fondo != "" && aj.PausarPase && !cerrando); }
        Fondo fondo; public Fondo FondoDe { get { return fondo; } } public Captura CapturaDe { get { return captura; } }
        public void PonerFondo(string id)
        {
            aj.Fondo = id; aj.Guardar(); AplicarFondo(); if (HojaAbierta) hoja.Despertar();
        }
        void AplicarFondo()
        {
            CuidarPase(); if (aj.Fondo == "" || cerrando) { if (fondo != null) { fondo.Quitar(); fondo = null; } return; } if (fondo != null && fondo.Vivo) { fondo.Cual = aj.Fondo; fondo.Color = aj.FondoColor; return; }
            List<Rectangle> l = new List<Rectangle>(); foreach (Screen s in Screen.AllScreens) l.Add(s.Bounds); fondo = new Fondo(aj.Fondo, aj.FondoColor, l.ToArray()); VerFondo();
        }
        // A pantalla completa no se ve nada de el, y con la bateria gasta: ahi se queda quieto. Con una ventana maximizada sigue: se ve en la barra, en el dock y en las esquinas.
        void VerFondo()
        {
            if (fondo == null) return; List<Rectangle> t = new List<Rectangle>(); bool bateria = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline; IntPtr f = Win.GetForegroundWindow(); string k = Win.Clase(f);
            foreach (Screen s in Screen.AllScreens) if (bateria || Cubre(f, k, s.Bounds)) t.Add(s.Bounds); fondo.Tapadas = t.ToArray();
        }
        readonly Dictionary<string, Textura> muestras = new Dictionary<string, Textura>(); readonly Dictionary<string, IntPtr> pintores = new Dictionary<string, IntPtr>(); bool preparadas; Textura MuestraFondo(string id) { PrepararMuestras(); Textura t; muestras.TryGetValue(id, out t); return t; }
        // Las muestras de Ajustes se compilan en otro hilo y se pintan de una en una: las seis de golpe paraban la animacion.
        void PrepararMuestras()
        {
            if (preparadas) return; preparadas = true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    byte[] c = Fondo.Codigo(); foreach (string[] f in Fondo.Todos)
                    {
                        if (cerrando) return; string id = f[0]; IntPtr p = g.Pintor(c, f[2]);
                        entrada.BeginInvoke((MethodInvoker)delegate { if (cerrando) return; pintores[id] = p; muestras[id] = g.Paisaje(p, 336, 190, 46, aj.FondoColor); if (HojaAbierta) hoja.Despertar(); });
                    }
                }
                catch (Exception) { }
            });
        }
        // Fuera de un cuadro a medio dibujar: se vuelven a hacer las dos muestras que cambian de color.
        public void ColorDeFondo(int k)
        {
            aj.FondoColor = k; aj.Guardar(); if (fondo != null) fondo.Color = k; foreach (string q in new List<string>(muestras.Keys)) if (Fondo.ConColor(q)) { Textura v = muestras[q]; muestras[q] = g.Paisaje(pintores[q], 336, 190, 46, k); Grafico.Soltar(ref v); } if (HojaAbierta) hoja.Despertar();
        }
    }

    static partial class Programa
    {
        // Gasto de verdad con el dock en marcha: sin fondo, con cada uno, y con una ventana maximizada pintandolo entero o solo lo que asoma.
        static string Tarjeta() { try { using (Process p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"), "--query-gpu=utilization.gpu,clocks.gr,power.draw --format=csv,noheader") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true })) return p.StandardOutput.ReadToEnd().Trim(); } catch (Exception) { return ""; } }
        static void PruebaFondos(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Process yo = Process.GetCurrentProcess(), v = null; TimeSpan cpu = TimeSpan.Zero; int c0 = 0, dock = 0; Stopwatch r = new Stopwatch(); Dictionary<Grafico, int> por = new Dictionary<Grafico, int>(); int rec = 0, util = 0; string solo = Environment.GetEnvironmentVariable("VITRAL_SOLO"); Grafico.AlPresentar = delegate(Grafico g) { dock++; int k; por.TryGetValue(g, out k); por[g] = k + 1; };
            Action<string> mide = delegate(string n) { List<string> g = new List<string>(); en(2200, delegate { yo.Refresh(); cpu = yo.TotalProcessorTime; c0 = d.FondoDe == null ? 0 : d.FondoDe.Cuadros; dock = 0; por.Clear(); rec = d.CapturaDe == null ? 0 : d.CapturaDe.Recibidas; util = d.CapturaDe == null ? 0 : d.CapturaDe.Utiles; r.Restart(); g.Clear(); }); string mas = ""; double gasto = 0, s = 0; int f = 0, q = 0; en(3500, delegate { yo.Refresh(); s = r.Elapsed.TotalSeconds; gasto = (yo.TotalProcessorTime - cpu).TotalSeconds / s * 100; f = (d.FondoDe == null ? 0 : d.FondoDe.Cuadros) - c0; q = dock; foreach (KeyValuePair<Grafico, int> k in por) mas += " " + k.Key.Ancho + "x" + k.Key.Alto + ":" + (k.Value / s).ToString("0"); if (d.CapturaDe != null) mas += ", capturas " + ((d.CapturaDe.Recibidas - rec) / s).ToString("0") + ", con cambios " + ((d.CapturaDe.Utiles - util) / s).ToString("0"); }); for (int i = 0; i < 4; i++) en(200, delegate { g.Add(Tarjeta()); }); en(50, delegate { log.AppendLine(n + ": CPU " + gasto.ToString("0.0") + " % de un núcleo, fondo " + (f / s).ToString("0") + " por segundo, dock y barra " + (q / s).ToString("0") + " (" + mas.Trim() + "); tarjeta " + string.Join(" | ", g.ToArray()) + (d.FondoDe != null && d.FondoDe.Fallo != "" ? " FALTA " + d.FondoDe.Fallo : "")); }); };
            en(5000, delegate { d.PonerFondo(""); d.VerEscritorio(); }); mide("Sin fondo"); foreach (string[] q in DockPropio.Fondo.Todos) { string id = q[0]; if (!string.IsNullOrEmpty(solo) && solo != id) continue; en(50, delegate { d.PonerFondo(id); }); mide(q[1]); }
            en(50, delegate { d.PonerFondo("noche"); v = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--ventana") { UseShellExecute = false }); }); en(2000, delegate { v.Refresh(); Win.ShowWindow(v.MainWindowHandle, 3); Win.SetForegroundWindow(v.MainWindowHandle); DockPropio.Fondo.Entero = true; }); mide("Noche con una ventana maximizada, entero"); en(50, delegate { DockPropio.Fondo.Entero = false; }); mide("Noche con una ventana maximizada, lo que asoma"); en(50, delegate { log.AppendLine("Recorta: " + d.FondoDe.Asoma); Pantalla(Path.Combine(dir, "asoma.png"), Screen.PrimaryScreen.Bounds); Win.ShowWindow(v.MainWindowHandle, 6); }); en(60, delegate { log.AppendLine("Al minimizarla vuelve entero: " + !d.FondoDe.Asoma); });
            en(800, delegate { v.Kill(); DockPropio.Fondo.Bloqueada = true; }); en(400, delegate { c0 = d.FondoDe.Cuadros; }); en(800, delegate { log.AppendLine("Con el equipo bloqueado se para: " + (d.FondoDe.Cuadros == c0)); DockPropio.Fondo.Bloqueada = false; }); en(500, delegate { log.AppendLine("Al desbloquear sigue: " + (d.FondoDe.Cuadros > c0)); });
            en(100, delegate { Grafico.AlPresentar = null; d.PonerFondo(""); d.VerEscritorio(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // Cuanto tarda la tarjeta en pintar cada fondo a pantalla completa. Si en la carpeta hay un antes.hlsl, compara con el: tiempo e imagen.
        static unsafe void PruebaPintores(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); IntPtr dev, ctx, r; Rectangle z = Screen.PrimaryScreen.Bounds; int W = z.Width, A = z.Height; Com.Ok(Grafico.D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, IntPtr.Zero, out ctx));
            int* e = stackalloc int[11]; e[0] = W; e[1] = A; e[2] = e[3] = 1; e[4] = 87; e[5] = 1; e[6] = 0; e[7] = 0; e[8] = 0x20; e[9] = e[10] = 0; Com.Ok(Com.L(dev, 5, (long)e, 0, (long)&r)); IntPtr tex = r; Com.Ok(Com.L(dev, 9, (long)tex, 0, (long)&r)); IntPtr rtv = r; e[7] = 3; e[8] = 0; e[9] = 0x20000; Com.Ok(Com.L(dev, 5, (long)e, 0, (long)&r)); IntPtr lee = r;
            e[0] = 48; e[1] = 0; e[2] = 4; e[3] = e[4] = e[5] = 0; Com.Ok(Com.L(dev, 3, (long)e, 0, (long)&r)); IntPtr cb = r; e[0] = 2; e[1] = 0; Com.Ok(Com.L(dev, 24, (long)e, (long)&r)); IntPtr q1 = r; Com.Ok(Com.L(dev, 24, (long)e, (long)&r)); IntPtr q2 = r; e[0] = 3; Com.Ok(Com.L(dev, 24, (long)e, (long)&r)); IntPtr qd = r;
            string otro = Path.Combine(dir, "antes.hlsl"); byte[][] cods = { File.Exists(otro) ? File.ReadAllBytes(otro) : DockPropio.Fondo.Codigo(), DockPropio.Fondo.Codigo() }; float* v = stackalloc float[12]; float* vp = stackalloc float[6]; vp[0] = vp[1] = vp[4] = 0; vp[2] = W; vp[3] = A; vp[5] = 1; long* o = stackalloc long[2];
            Lejos lj = null; IntPtr dos = IntPtr.Zero; Action<IntPtr, IntPtr, int, float> pinta = delegate(IntPtr vs, IntPtr ps, int n, float t) { for (int i = 0; i < n; i++) { for (int k = 0; k < 12; k++) v[k] = 0; v[0] = W; v[1] = A; v[2] = t + i * .1f; v[5] = 1; IntPtr rt = rtv, b = cb; Com.L(ctx, 48, (long)cb, 0, 0, (long)v, 0, 0); Com.L(ctx, 24, 4); Com.L(ctx, 7, 1, 1, (long)&b); Com.L(ctx, 16, 1, 1, (long)&b); if (lj != null && ps == dos) lj.Pintar(vs); Com.L(ctx, 33, 1, (long)&rt, 0); Com.L(ctx, 44, 1, (long)vp); Com.L(ctx, 7, 1, 1, (long)&b); Com.L(ctx, 11, (long)vs, 0, 0); Com.L(ctx, 9, (long)ps, 0, 0); Com.L(ctx, 13, 3, 0); if (i % 10 == 9) Com.L(ctx, 111); } };
            Func<IntPtr, long> valor = delegate(IntPtr q) { while (Com.L(ctx, 29, (long)q, (long)o, q == qd ? 16 : 8, 0) != 0) Thread.Sleep(1); return o[0]; };
            Func<byte[]> copia = delegate { Com.L(ctx, 47, (long)lee, (long)tex); long* m = stackalloc long[2]; Com.Ok(Com.L(ctx, 14, (long)lee, 0, 1, 0, (long)m)); int paso = (int)(m[1] & 0xffffffff); byte[] s = new byte[W * A * 4]; for (int y = 0; y < A; y++) Marshal.Copy((IntPtr)(m[0] + (long)y * paso), s, y * W * 4, W * 4); Com.L(ctx, 15, (long)lee, 0); return s; };
            foreach (string[] f in DockPropio.Fondo.Todos)
            {
                IntPtr[] vs = new IntPtr[2], ps = new IntPtr[2]; for (int k = 0; k < 2; k++) { string n = k == 0 ? "antes.hlsl" : "paisajes.hlsl"; vs[k] = Grafico.Crear(dev, Grafico.Compilar(cods[k], n, "VsFondo", "vs_5_0"), 12); ps[k] = Grafico.Crear(dev, Grafico.Compilar(cods[k], n, f[2], "ps_5_0"), 15); }
                if (lj != null) lj.Soltar(); lj = null; dos = IntPtr.Zero; if (f.Length > 3) { ps[1] = dos = Grafico.Crear(dev, Grafico.Compilar(cods[1], "paisajes.hlsl", f[4], "ps_5_0"), 15); lj = new Lejos(dev, ctx, Grafico.Crear(dev, Grafico.Compilar(cods[1], "paisajes.hlsl", f[3], "ps_5_0"), 15), W, A); }
                double[] mejor = { 1e9, 1e9 }; for (int g = 0; g < 30; g++) pinta(vs[0], ps[0], 10, 40);
                for (int vuelta = 0; vuelta < 5; vuelta++) for (int k = 0; k < 2; k++) { Com.L(ctx, 27, (long)qd); Com.L(ctx, 28, (long)q1); pinta(vs[k], ps[k], 100, 40 + vuelta * 10); Com.L(ctx, 28, (long)q2); Com.L(ctx, 28, (long)qd); Com.L(ctx, 111); double hz = valor(qd); bool roto = (o[1] & 1) != 0; long b = valor(q2), a = valor(q1); if (!roto) mejor[k] = Math.Min(mejor[k], (b - a) * 1000.0 / hz / 100); }
                long suma = 0, lejos = 0; int peor = 0; foreach (float t in new[] { 46f, 83.3f, 500.7f }) { pinta(vs[0], ps[0], 1, t); byte[] a = copia(); pinta(vs[1], ps[1], 1, t); byte[] b = copia(); for (int i = 0; i < a.Length; i++) { int x = Math.Abs(a[i] - b[i]); suma += x; if (x > 3) lejos++; peor = Math.Max(peor, x); } }
                log.AppendLine(f[1] + ": " + mejor[0].ToString("0.000") + " ms -> " + mejor[1].ToString("0.000") + " ms por cuadro (" + (100 - mejor[1] * 100 / mejor[0]).ToString("0") + " % menos); imagen: diferencia media " + (suma / 3.0 / W / A / 4).ToString("0.0000") + " de 255, mayor " + peor + ", puntos distintos " + (lejos * 100.0 / 3 / W / A / 4).ToString("0.0000") + " %");
            }
            File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir();
        }
        // Pone cada fondo unos segundos y lo quita. El fondo de la persona no se cambia: al acabar tiene que verse igual que antes.
        static void PruebaFondo(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Rectangle m = Screen.PrimaryScreen.Bounds; Process yo = Process.GetCurrentProcess(); TimeSpan cpu = TimeSpan.Zero; int c0 = 0; Stopwatch r = new Stopwatch(); Process v = null;
            Func<int> suma = delegate { using (Bitmap b = new Bitmap(m.Width / 8, m.Height / 8)) { using (Bitmap p = new Bitmap(m.Width, m.Height)) { using (Graphics q = Graphics.FromImage(p)) q.CopyFromScreen(m.Location, Point.Empty, m.Size); using (Graphics q = Graphics.FromImage(b)) q.DrawImage(p, 0, 0, b.Width, b.Height); } int s = 0; for (int y = 10; y < b.Height - 20; y += 3) for (int x = 2; x < b.Width; x += 3) { Color k = b.GetPixel(x, y); s += k.R + k.G + k.B; } return s; } }; int antes = 0;
            en(4000, delegate { d.AbrirAjustes(); }); en(1000, delegate { d.PreferenciasDe.Ir("fondo"); }); en(700, delegate { d.HojaDe.Cuadro(Path.Combine(dir, "ajustes.png")); d.HojaDe.Cerrar(); d.VerEscritorio(); }); en(2200, delegate { antes = suma(); });
            en(100, delegate { Func<uint> ap = delegate { return new Ajustes(AppDomain.CurrentDomain.BaseDirectory).PaseAntes; }; log.Append("Fondos de Windows: ficticio " + Pase.Ficticio); d.PonerFondo("seda"); log.Append(", al poner uno se pausa " + (Pase.Falso == Pase.Quieto && ap() == 1800000)); d.PreferenciasDe.Alternar("pausarpase"); log.Append(", sin la opción sigue " + (Pase.Falso == 1800000 && ap() == 0)); d.PreferenciasDe.Alternar("pausarpase"); log.Append(", con ella para " + (Pase.Falso == Pase.Quieto)); Pase.Falso = 600000; d.PonerFondo(""); log.Append(", si lo cambia la persona manda el suyo " + (Pase.Falso == 600000 && ap() == 0)); Pase.Falso = 1800000; d.PonerFondo("aurora"); d.PonerFondo("ondas"); d.PonerFondo(""); log.AppendLine(", al quitarlo vuelve " + (Pase.Falso == 1800000)); });
            foreach (string[] q in DockPropio.Fondo.Todos) { string[] f = q; en(200, delegate { d.PonerFondo(f[0]); }); en(2600, delegate { Pantalla(Path.Combine(dir, f[0] + ".png"), m); if (d.FondoDe.Fallo != "") log.AppendLine(f[1] + ": " + d.FondoDe.Fallo); }); }
            for (int i = 0; i < DockPropio.Fondo.Colores.Length; i++) { int k = i; en(100, delegate { d.PonerFondo("ondas"); d.ColorDeFondo(k); }); en(1100, delegate { Pantalla(Path.Combine(dir, "ondas" + k + ".png"), m); if (d.FondoDe.Fallo != "") log.AppendLine("Color " + k + ": " + d.FondoDe.Fallo); }); }
            en(100, delegate { d.PonerFondo("seda"); d.ColorDeFondo(1); }); en(1100, delegate { Pantalla(Path.Combine(dir, "seda1.png"), m); d.PonerFondo("ondas"); log.AppendLine("Color guardado: " + (new Ajustes(AppDomain.CurrentDomain.BaseDirectory).FondoColor == 1)); });
            en(500, delegate { yo.Refresh(); cpu = yo.TotalProcessorTime; c0 = d.FondoDe.Cuadros; r.Restart(); }); en(5000, delegate { yo.Refresh(); double s = r.Elapsed.TotalSeconds; double a, b; Memoria.Leer(out a, out b); log.AppendLine("En marcha: " + ((d.FondoDe.Cuadros - c0) / s).ToString("0") + " cuadros por segundo, " + d.FondoDe.Laminas + " pantallas, CPU " + ((yo.TotalProcessorTime - cpu).TotalSeconds / s * 100).ToString("0.0") + " % de un núcleo, memoria " + a.ToString("0") + " MB"); v = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--ventana") { UseShellExecute = false }); }); en(2000, delegate { v.Refresh(); Win.ShowWindow(v.MainWindowHandle, 3); }); en(1500, delegate { c0 = d.FondoDe.Cuadros; });
            en(1000, delegate { log.AppendLine("Con una ventana maximizada sigue: " + (d.FondoDe.Cuadros - c0 > 10) + ", " + (d.FondoDe.Cuadros - c0) + " cuadros en un segundo"); v.Kill(); }); en(1500, delegate { c0 = d.FondoDe.Cuadros; }); en(700, delegate { log.AppendLine("Al cerrarla sigue: " + (d.FondoDe.Cuadros - c0 > 10)); d.PonerFondo(""); }); en(1500, delegate { int s = suma(); log.AppendLine("Al quitarlo vuelve el de siempre: " + (Math.Abs(s - antes) < antes / 200) + " (diferencia " + (Math.Abs(s - antes) * 100.0 / antes).ToString("0.00") + " %)"); Pantalla(Path.Combine(dir, "despues.png"), m); d.VerEscritorio(); }); en(1200, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}