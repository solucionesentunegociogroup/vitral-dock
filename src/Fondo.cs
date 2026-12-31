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
    // Fondo de escritorio animado: una ventana entre los iconos y el fondo de Windows, que no se cambia. Al quitarla reaparece.
    // Trabaja en su propio hilo y con su propia tarjeta logica, para no frenar el dock.
    unsafe sealed class Fondo
    {
        public static readonly string[][] Todos = { new[] { "aurora", "Aurora", "PsAurora" }, new[] { "ondas", "Ondas", "PsOndas" }, new[] { "seda", "Seda", "PsSeda" }, new[] { "olas", "Olas", "PsOlas" }, new[] { "gotas", "Gotas", "PsGotas" }, new[] { "noche", "Noche", "PsNoche" } };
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
        IntPtr dev, ctx, cb, vs, ps, recorte; string hecho = ""; byte[] codigo; readonly List<Lamina> laminas = new List<Lamina>();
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
        void Desarmar() { foreach (Lamina l in laminas) { Com.Soltar(ref l.Salida); Com.Soltar(ref l.Rtv); Com.Soltar(ref l.Cadena); if (IsWindow(l.H)) DestroyWindow(l.H); } laminas.Clear(); puestas = 0; if (ctx != IntPtr.Zero) { Com.L(ctx, 110); Com.L(ctx, 111); } }
        readonly Stopwatch reloj = Stopwatch.StartNew(); double tiempo = 40, antes; int puesto;
        void Pintar(Lamina l, int espera)
        {
            string c = cual; if (c != hecho) { string[] q = Array.Find(Todos, delegate(string[] f) { return f[0] == c; }) ?? Todos[0]; Com.Soltar(ref ps); ps = Sombra(q[2], "ps_5_0", 15); hecho = c; }
            float* d = stackalloc float[12]; for (int i = 0; i < 12; i++) d[i] = 0; d[0] = l.W; d[1] = l.A; d[2] = (float)tiempo; d[3] = puesto; d[4] = previo; d[5] = (float)(mezcla * mezcla * (3 - 2 * mezcla)); float* v = stackalloc float[6]; v[0] = v[1] = v[4] = 0; v[2] = l.W; v[3] = l.A; v[5] = 1; IntPtr rt = l.Rtv, b = cb;
            Com.L(ctx, 48, (long)cb, 0, 0, (long)d, 0, 0); Com.L(ctx, 33, 1, (long)&rt, 0); Com.L(ctx, 44, 1, (long)v); Com.L(ctx, 43, (long)recorte); Com.L(ctx, 24, 4); Com.L(ctx, 16, 1, 1, (long)&b); Com.L(ctx, 11, (long)vs, 0, 0); Com.L(ctx, 9, (long)ps, 0, 0); Com.L(ctx, 13, 3, 0); int hr;
            // El paso lo marca la pantalla donde esta. Con el de la ventana, Windows lo frenaba a un tercio en cuanto habia otra maximizada delante.
            if (espera > 0 && l.Salida == IntPtr.Zero && !l.SinSalida) { IntPtr o; if (Com.L(l.Cadena, 15, (long)&o) >= 0) l.Salida = o; else l.SinSalida = true; }
            if (espera > 0 && l.Salida != IntPtr.Zero) { if (Com.L(l.Salida, 10) >= 0) espera = 0; else { Com.Soltar(ref l.Salida); l.SinSalida = true; } }
            hr = Com.L(l.Cadena, 8, espera, 0); if (hr < 0) Com.Ok(hr); cuadros++;
        }
        void Correr()
        {
            Win.SetThreadDpi();
            try
            {
                IntPtr r; Com.Ok(Grafico.D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x28, IntPtr.Zero, 0, 7, out dev, IntPtr.Zero, out ctx)); codigo = Codigo(); vs = Sombra("VsFondo", "vs_5_0", 12); int* d = stackalloc int[6]; d[0] = 48; d[1] = 0; d[2] = 4; d[3] = d[4] = d[5] = 0; Com.Ok(Com.L(dev, 3, (long)d, 0, (long)&r)); cb = r;
                int* rs = stackalloc int[10]; rs[0] = 3; rs[1] = 1; rs[2] = rs[3] = rs[4] = rs[5] = 0; rs[6] = 1; rs[7] = rs[8] = rs[9] = 0; Com.Ok(Com.L(dev, 22, (long)rs, (long)&r)); recorte = r;
                const int cada = 1; Armar();
                while (!fin)
                {
                    Application.DoEvents(); if (laminas.Exists(delegate(Lamina l) { return !IsWindow(l.H); })) { Desarmar(); Thread.Sleep(2500); if (!fin) Armar(); } // El Explorador se reinicio.
                    double t = reloj.Elapsed.TotalSeconds; double dt = Math.Min(.1, t - antes); antes = t; Rectangle[] tapa = tapadas; List<Lamina> ver = laminas.FindAll(delegate(Lamina l) { return Array.IndexOf(tapa, l.De) < 0; }); if (ver.Count == 0) { Thread.Sleep(120); continue; }
                    tiempo += dt; if (mezcla >= 1 && color != puesto) { previo = puesto; puesto = color; mezcla = 0; } mezcla = Math.Min(1, mezcla + dt * 1.6); for (int i = 0; i < ver.Count; i++) Pintar(ver[i], i == ver.Count - 1 ? cada : 0);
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
        Fondo fondo; public Fondo FondoDe { get { return fondo; } }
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