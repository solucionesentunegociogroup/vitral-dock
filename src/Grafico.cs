using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;

namespace DockPropio
{
    // Llamadas a metodos COM por su posicion en la tabla. En x64 todo argumento ocupa 8 bytes.
    unsafe static class Com
    {
        delegate int D0(IntPtr o);
        delegate int D1(IntPtr o, long a);
        delegate int D2(IntPtr o, long a, long b);
        delegate int D3(IntPtr o, long a, long b, long c);
        delegate int D4(IntPtr o, long a, long b, long c, long d);
        delegate int D5(IntPtr o, long a, long b, long c, long d, long e);
        delegate int D6(IntPtr o, long a, long b, long c, long d, long e, long f);
        delegate int D8(IntPtr o, long a, long b, long c, long d, long e, long f, long g, long h);

        static class Cache<T> where T : class
        {
            [ThreadStatic] static Dictionary<IntPtr, T> tabla;
            public static T De(IntPtr o, int ranura)
            {
                if (tabla == null) tabla = new Dictionary<IntPtr, T>();
                IntPtr f = (*(IntPtr**)o)[ranura];
                T d;
                if (!tabla.TryGetValue(f, out d))
                    tabla[f] = d = (T)(object)Marshal.GetDelegateForFunctionPointer(f, typeof(T));
                return d;
            }
        }
        public static int L(IntPtr o, int r) { return Cache<D0>.De(o, r)(o); }
        public static int L(IntPtr o, int r, long a) { return Cache<D1>.De(o, r)(o, a); }
        public static int L(IntPtr o, int r, long a, long b) { return Cache<D2>.De(o, r)(o, a, b); }
        public static int L(IntPtr o, int r, long a, long b, long c) { return Cache<D3>.De(o, r)(o, a, b, c); }
        public static int L(IntPtr o, int r, long a, long b, long c, long d) { return Cache<D4>.De(o, r)(o, a, b, c, d); }
        public static int L(IntPtr o, int r, long a, long b, long c, long d, long e) { return Cache<D5>.De(o, r)(o, a, b, c, d, e); }
        public static int L(IntPtr o, int r, long a, long b, long c, long d, long e, long f) { return Cache<D6>.De(o, r)(o, a, b, c, d, e, f); }
        public static int L(IntPtr o, int r, long a, long b, long c, long d, long e, long f, long g, long h) { return Cache<D8>.De(o, r)(o, a, b, c, d, e, f, g, h); }

        public static void Ok(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
        public static IntPtr Como(IntPtr o, string iid)
        {
            Guid g = new Guid(iid); IntPtr r;
            Ok(Marshal.QueryInterface(o, ref g, out r));
            return r;
        }
        public static void Soltar(ref IntPtr o) { if (o != IntPtr.Zero) { Marshal.Release(o); o = IntPtr.Zero; } }
    }

    struct Textura { public IntPtr Tex, Ver, Pintar; public int Ancho, Alto; }

    [StructLayout(LayoutKind.Sequential)]
    struct Escena
    {
        public float Ancho, Alto, Opacidad, Dispersion;
        public float DockX, DockY, DockW, DockH;
        public float BultoX, BultoY, BultoR, BultoK;
        public float EtX, EtY, EtW, EtH;
        public float Radio, Borde, Curvatura, Brillo;
        public float LuzX, LuzY, Tinte, Contraste;
        public float OndaX, OndaY, OndaR, OndaF;
        public float EtRadio, E1, E2, E3;
        public float EtFuera, M1, Falta, M3; public float Tiembla, Fase, Cuello, M4, Filo, Deshace, SinSombra, F3; // La superficie ondula como un liquido; Cuello: cuanto se estira la union entre dos gotas. Falta: 1 si lo de dentro se recorta con la forma del vidrio.
    }

    unsafe sealed partial class Grafico
    {
        [DllImport("d3d11.dll")] internal static extern int D3D11CreateDevice(IntPtr ad, int tipo, IntPtr sw, int flags, IntPtr niveles, int n, int sdk, out IntPtr dev, IntPtr nivel, out IntPtr ctx);
        [DllImport("d3d11.dll")] internal static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr dev);
        [DllImport("dxgi.dll")] internal static extern int CreateDXGIFactory2(int flags, ref Guid iid, out IntPtr f);
        [DllImport("dcomp.dll")] internal static extern int DCompositionCreateDevice(IntPtr dxgi, ref Guid iid, out IntPtr dev);
        [DllImport("d3dcompiler_47.dll")] internal static extern int D3DCompile(byte[] src, IntPtr n, [MarshalAs(UnmanagedType.LPStr)] string nombre, IntPtr def, IntPtr inc, [MarshalAs(UnmanagedType.LPStr)] string entrada, [MarshalAs(UnmanagedType.LPStr)] string perfil, int f1, int f2, out IntPtr codigo, out IntPtr errores);

        IntPtr dev, ctx, dxgi, cadena, comp, destino, visual, rtv, fondoBuf;
        IntPtr vsPantalla, vsPieza, psDesenfoque, psVidrio, psPieza, cbEscena, cbPieza, muestreo, mezcla, recorte;
        Textura nitida, a, b;
        public int Ancho, Alto;
        public IDirect3DDevice Dispositivo;
        public bool FondoListo, Filo; public float[] Tono;
        // Tema claro: lo blanco pasa a tinta oscura, salvo la letra que cae sobre un boton de color.
        public static readonly float[] Tenido = new float[3]; public static float Ancho_ = 1; // Claro es el tema elegido; Claridad, cuanto se ha llegado ya a el (0 oscuro, 1 claro). El vidrio cambia poco a poco y la letra lo cruza deprisa a mitad de camino, para que se lea siempre.
        static bool claro, virando; static float claridad, desde_; static readonly System.Diagnostics.Stopwatch giro = System.Diagnostics.Stopwatch.StartNew(); public const double Vuelta = .7;
        public static bool Claro { get { return claro; } set { claro = value; claridad = value ? 1 : 0; virando = false; } }
        public static bool Virando { get { return virando; } } public static float Claridad { get { return claridad; } }
        public static void Virar(bool si, bool suave) { if (si == claro) return; if (!suave) { Claro = si; return; } desde_ = claridad; claro = si; virando = true; giro.Restart(); }
        static void Avanzar() { if (!virando) return; double t = giro.Elapsed.TotalSeconds / Vuelta, k = t >= 1 ? 1 : t * t * (3 - 2 * t); claridad = (float)(desde_ + ((claro ? 1 : 0) - desde_) * k); if (t >= 1) virando = false; }
        public static double Segun(double oscuro, double claro_) { return oscuro + (claro_ - oscuro) * claridad; }
        public static float[] Entre(float[] o, float[] c) { float z = claridad; if (z <= 0) return o; if (z >= 1) return c; z = Math.Max(0, Math.Min(1, (z - .32f) / .36f)); z = z * z * (3 - 2 * z); return new[] { o[0] + (c[0] - o[0]) * z, o[1] + (c[1] - o[1]) * z, o[2] + (c[2] - o[2]) * z }; }
        public static readonly float[] Blanco = { 1, 1, 1 }, Pozo = { .02f, .02f, .03f }; static readonly float[] Tinta = { .07f, .08f, .11f }, Palido = { .98f, .98f, 1f };
        readonly List<KeyValuePair<RectangleF, bool>> placas = new List<KeyValuePair<RectangleF, bool>>();
        float[] TintaEn(double cx, double cy) { for (int i = placas.Count - 1; i >= 0; i--) if (placas[i].Key.Contains((float)cx, (float)cy)) return placas[i].Value ? Blanco : Tinta; return Tinta; }
        // El controlador guarda lo soltado por si vuelve a hacer falta: en reposo se le dice que lo devuelva.
        public static void Devolver() { if (primera == IntPtr.Zero) return; IntPtr x = IntPtr.Zero; try { x = Com.Como(primera, "6007896c-3244-4afd-bf18-a6d3beda5023"); Com.L(x, 17); } catch (Exception) { } finally { Com.Soltar(ref x); } }
        // Memoria de la tarjeta que usa todo el programa, en MB.
        static IntPtr adaptador; public static double Ocupa() { if (primera == IntPtr.Zero) return 0; if (adaptador == IntPtr.Zero) { IntPtr x = Com.Como(primera, "54ec77fa-1377-44e6-8c32-88fd5f44c84c"), q; Com.Ok(Com.L(x, 7, (long)&q)); adaptador = Com.Como(q, "645967A4-1392-4310-A798-8053CE3E93FD"); } long* m = stackalloc long[4]; return Com.L(adaptador, 14, 0, 0, (long)m) < 0 ? -1 : m[1] / 1048576.0; }
        bool fondoSucio;
        float sigmaHecha = -1;

        // Al cambiar el controlador o si la tarjeta se cuelga, Windows la reinicia y todo lo que habia en ella deja de valer.
        static IntPtr primera;
        // La tarjeta del dock, para quien solo copia imagenes: cada una aparte trae su propio hilo del controlador y unos 12 MB. Quien la pide la suelta. Nada de cambiar como dibuja: eso es cosa del dock.
        internal static void Comun(out IntPtr d, out IntPtr c) { d = primera; c = IntPtr.Zero; if (d == IntPtr.Zero) { Com.Ok(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x28, IntPtr.Zero, 0, 7, out d, IntPtr.Zero, out c)); return; } Marshal.AddRef(d); IntPtr r; Com.L(d, 40, (long)&r); c = r; }
        public static bool SeFue() { return primera != IntPtr.Zero && Com.L(primera, 39) < 0; }
        public Grafico(IntPtr ventana, int ancho, int alto, Grafico padre)
        {
            IntPtr r;
            if (padre != null)
            {
                // Comparte tarjeta, sombreadores e iconos: una ventana mas casi no gasta memoria.
                dev = padre.dev; ctx = padre.ctx; dxgi = padre.dxgi; comp = padre.comp; Dispositivo = padre.Dispositivo; vsPantalla = padre.vsPantalla; vsPieza = padre.vsPieza; psDesenfoque = padre.psDesenfoque;
                psVidrio = padre.psVidrio; psPieza = padre.psPieza; cbEscena = padre.cbEscena; cbPieza = padre.cbPieza; muestreo = padre.muestreo; mezcla = padre.mezcla; recorte = padre.recorte;
                Ventana(ventana, ancho, alto); return;
            }
            // 8: sin los hilos de ayuda del controlador. Para tan poco dibujo gastaban cuatro veces mas que el propio dibujo.
            System.Threading.Tasks.Task<IntPtr[]> hecha = System.Threading.Interlocked.Exchange(ref tarjeta, null); IntPtr[] dc = hecha == null ? Tarjeta() : hecha.Result; dev = dc[0]; ctx = dc[1];
            if (dev == IntPtr.Zero) Com.Ok(D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, IntPtr.Zero, out ctx));
            primera = dev; IntPtr hilos = Com.Como(ctx, "9B7E4E00-342C-4106-A19F-4F2704F689F0");
            Com.L(hilos, 5, 1); Com.Soltar(ref hilos);
            dxgi = Com.Como(dev, "54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            IntPtr rt; Com.Ok(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out rt));
            Dispositivo = (IDirect3DDevice)Marshal.GetObjectForIUnknown(rt); Marshal.Release(rt);

            byte[] hlsl = Vidrio();
            vsPantalla = Sombreador(hlsl, "VsPantalla", "vs_5_0", 12);
            vsPieza = Sombreador(hlsl, "VsPieza", "vs_5_0", 12);
            psDesenfoque = Sombreador(hlsl, "PsDesenfoque", "ps_5_0", 15);
            psVidrio = Sombreador(hlsl, "PsVidrio", "ps_5_0", 15);
            psPieza = Sombreador(hlsl, "PsPieza", "ps_5_0", 15);
            cbEscena = Constantes(sizeof(Escena)); cbPieza = Constantes(48);

            int* sm = stackalloc int[13]; for (int i = 0; i < 13; i++) sm[i] = 0;
            sm[0] = 0x15; sm[1] = sm[2] = sm[3] = 3; sm[5] = 1; sm[6] = 1; ((float*)sm)[12] = float.MaxValue;
            Com.Ok(Com.L(dev, 23, (long)sm, (long)&r)); muestreo = r;
            int* bl = stackalloc int[66]; for (int i = 0; i < 66; i++) bl[i] = 0;
            bl[2] = 1; bl[3] = 2; bl[4] = 6; bl[5] = 1; bl[6] = 2; bl[7] = 6; bl[8] = 1; bl[9] = 15;
            Com.Ok(Com.L(dev, 20, (long)bl, (long)&r)); mezcla = r;

            int* rs = stackalloc int[10]; rs[0] = 3; rs[1] = 1; rs[2] = rs[3] = rs[4] = rs[5] = 0; rs[6] = 1; rs[7] = 1; rs[8] = rs[9] = 0;
            Com.Ok(Com.L(dev, 22, (long)rs, (long)&r)); recorte = r;

            Guid gd = new Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3");
            Com.Ok(DCompositionCreateDevice(dxgi, ref gd, out comp));
            Ventana(ventana, ancho, alto);
        }
        void Ventana(IntPtr ventana, int ancho, int alto)
        {
            IntPtr r; Guid gf = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"); IntPtr fabrica;
            Com.Ok(CreateDXGIFactory2(0, ref gf, out fabrica));
            int* sc = stackalloc int[12];
            sc[0] = ancho; sc[1] = alto; sc[2] = 87; sc[3] = 0; sc[4] = 1; sc[5] = 0; sc[6] = 0x20; sc[7] = 2; sc[8] = 0; sc[9] = 3; sc[10] = 1; sc[11] = 0;
            Com.Ok(Com.L(fabrica, 24, (long)dev, (long)sc, 0, (long)&r)); cadena = r;
            Com.Soltar(ref fabrica);

            Com.Ok(Com.L(comp, 6, (long)ventana, 1, (long)&r)); destino = r;
            Com.Ok(Com.L(comp, 7, (long)&r)); visual = r;
            Com.Ok(Com.L(visual, 15, (long)cadena));
            Com.Ok(Com.L(destino, 3, (long)visual));
            Com.Ok(Com.L(comp, 3));
            Preparar(ancho, alto);
        }

        // Cada sombreador se compila una vez y queda guardado. Se puede llamar desde cualquier hilo.
        static readonly System.Collections.Generic.Dictionary<string, Lazy<byte[]>> compilados = new System.Collections.Generic.Dictionary<string, Lazy<byte[]>>();
        static byte[] Vidrio() { using (Stream s = typeof(Grafico).Assembly.GetManifestResourceStream("vidrio.hlsl")) using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }
        // Al nacer: los dos sombreadores largos se adelantan en otros hilos mientras el dock lee sus iconos.
        static System.Threading.Tasks.Task<IntPtr[]> tarjeta;
        static IntPtr[] Tarjeta() { IntPtr d, c; return D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x28, IntPtr.Zero, 0, 7, out d, IntPtr.Zero, out c) < 0 ? new IntPtr[2] : new[] { d, c }; }
        public static void Adelantar() { tarjeta = System.Threading.Tasks.Task.Factory.StartNew<IntPtr[]>(Tarjeta); foreach (string q in new[] { "PsVidrio", "PsPieza" }) { string e = q; Firme.Aparte(delegate { try { Compilar(Vidrio(), "vidrio.hlsl", e, "ps_5_0"); } catch (Exception) { } }); } }
        internal static byte[] Compilar(byte[] src, string archivo, string entrada, string perfil)
        {
            string k = archivo + "|" + entrada; Lazy<byte[]> l; lock (compilados) if (!compilados.TryGetValue(k, out l)) compilados[k] = l = new Lazy<byte[]>(delegate { return Hacer(src, archivo, entrada, perfil); }); return l.Value; // Si otro hilo ya lo esta haciendo, se le espera.
        }
        // construir.ps1 los deja hechos dentro del programa: compilarlos en cada arranque retrasaba el dock. Cada uno lleva la huella de su texto; si no es la misma, se compila aqui.
        static readonly Lazy<System.Collections.Generic.Dictionary<string, byte[]>> hechos = new Lazy<System.Collections.Generic.Dictionary<string, byte[]>>(delegate
        {
            System.Collections.Generic.Dictionary<string, byte[]> d = new System.Collections.Generic.Dictionary<string, byte[]>(); Stream s = typeof(Grafico).Assembly.GetManifestResourceStream("efectos.bin"); if (s == null) return d;
            try { using (BinaryReader r = new BinaryReader(s)) for (int n = r.ReadInt32(); n > 0; n--) { string k = r.ReadString(); d[k] = r.ReadBytes(r.ReadInt32()); } } catch (Exception) { d.Clear(); } return d;
        });
        static string Huella(byte[] src, string entrada, string perfil) { using (System.Security.Cryptography.SHA1 h = new System.Security.Cryptography.SHA1CryptoServiceProvider()) return Convert.ToBase64String(h.ComputeHash(src)) + "|" + entrada + "|" + perfil; }
        public static void Apartar(string ruta)
        {
            byte[] v = Vidrio(), m = System.Text.Encoding.ASCII.GetBytes(Malla.Codigo); object[][] l = { new object[] { v, "VsPantalla", "vs_5_0" }, new object[] { v, "VsPieza", "vs_5_0" }, new object[] { v, "PsDesenfoque", "ps_5_0" }, new object[] { v, "PsVidrio", "ps_5_0" }, new object[] { v, "PsPieza", "ps_5_0" }, new object[] { m, "Vs", "vs_5_0" }, new object[] { m, "Ps", "ps_5_0" } };
            using (BinaryWriter w = new BinaryWriter(File.Create(ruta))) { w.Write(l.Length); foreach (object[] q in l) { byte[] c = Hacer((byte[])q[0], "efectos", (string)q[1], (string)q[2]); w.Write(Huella((byte[])q[0], (string)q[1], (string)q[2])); w.Write(c.Length); w.Write(c); } }
        }
        static byte[] Hacer(byte[] src, string archivo, string entrada, string perfil)
        {
            byte[] r; if (hechos.Value.TryGetValue(Huella(src, entrada, perfil), out r)) return r; IntPtr c, e; int hr = D3DCompile(src, (IntPtr)src.Length, archivo, IntPtr.Zero, IntPtr.Zero, entrada, perfil, 1 << 15, 0, out c, out e);
            if (hr < 0) throw new InvalidOperationException("Error en el shader " + entrada + ": " + (e == IntPtr.Zero ? hr.ToString("X") : Marshal.PtrToStringAnsi(Puntero(e)))); Com.Soltar(ref e);
            r = new byte[(int)Tamano(c)]; Marshal.Copy(Puntero(c), r, 0, r.Length); Com.Soltar(ref c); return r;
        }
        internal static IntPtr Crear(IntPtr dev, byte[] c, int ranura) { IntPtr s; fixed (byte* p = c) Com.Ok(Com.L(dev, ranura, (long)p, c.Length, 0, (long)&s)); return s; }
        IntPtr Sombreador(byte[] src, string entrada, string perfil, int ranura)
        {
            return Crear(dev, Compilar(src, "vidrio.hlsl", entrada, perfil), ranura);
        }
        delegate IntPtr Obtener(IntPtr o);
        static IntPtr Blob(IntPtr o, int r) { return ((Obtener)Marshal.GetDelegateForFunctionPointer((*(IntPtr**)o)[r], typeof(Obtener)))(o); }
        internal static IntPtr Puntero(IntPtr blob) { return Blob(blob, 3); }
        internal static long Tamano(IntPtr blob) { return (long)Blob(blob, 4); }

        IntPtr Constantes(int bytes)
        {
            int* d = stackalloc int[6]; d[0] = bytes; d[1] = 0; d[2] = 4; d[3] = d[4] = d[5] = 0;
            IntPtr r; Com.Ok(Com.L(dev, 3, (long)d, 0, (long)&r)); return r;
        }

        public Textura Crear(int w, int h, bool mips, bool lectura)
        {
            Textura t = new Textura(); t.Ancho = w; t.Alto = h;
            int* d = stackalloc int[11];
            d[0] = w; d[1] = h; d[2] = mips ? 0 : 1; d[3] = 1; d[4] = 87; d[5] = 1; d[6] = 0;
            d[7] = lectura ? 3 : 0; d[8] = lectura ? 0 : 0x28; d[9] = lectura ? 0x20000 : 0; d[10] = mips ? 1 : 0;
            IntPtr r; Com.Ok(Com.L(dev, 5, (long)d, 0, (long)&r)); t.Tex = r;
            if (!lectura)
            {
                Com.Ok(Com.L(dev, 7, (long)t.Tex, 0, (long)&r)); t.Ver = r;
                Com.Ok(Com.L(dev, 9, (long)t.Tex, 0, (long)&r)); t.Pintar = r;
            }
            return t;
        }
        public static void Soltar(ref Textura t) { Com.Soltar(ref t.Tex); Com.Soltar(ref t.Ver); Com.Soltar(ref t.Pintar); }

        // La imagen debe venir en PArgb (alfa premultiplicado).
        public Textura DesdeImagen(Bitmap bmp)
        {
            Textura t = Crear(bmp.Width, bmp.Height, true, false);
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            Com.L(ctx, 48, (long)t.Tex, 0, 0, (long)bd.Scan0, bd.Stride, 0);
            bmp.UnlockBits(bd);
            Com.L(ctx, 54, (long)t.Ver);
            return t;
        }

        void Preparar(int w, int h)
        {
            Ancho = w; Alto = h; FondoListo = false; desenfocado = Rectangle.Empty;
            IntPtr r; Guid g = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
            Com.Ok(Com.L(cadena, 9, 0, (long)&g, (long)&r)); fondoBuf = r;
            Com.Ok(Com.L(dev, 9, (long)fondoBuf, 0, (long)&r)); rtv = r;
            nitida = Crear(w, h, true, false);
            a = Crear((w + 1) / 2, (h + 1) / 2, false, false);
            b = Crear((w + 1) / 2, (h + 1) / 2, true, false);
        }

        // Lo que habia detras sigue valiendo: se corre a su nuevo sitio y el vidrio no se queda vacio mientras llega otra captura.
        Textura hueca;
        public void Mudar(int w, int h, int dx, int dy)
        {
            if (!FondoListo) { Redimensionar(w, h); return; } if (w == Ancho && h == Alto && dx == 0 && dy == 0) return; Textura vieja = nitida; int va = Ancho, vh = Alto; bool igual = w == Ancho && h == Alto;
            if (igual) { nitida = hueca.Tex == IntPtr.Zero ? Crear(w, h, true, false) : hueca; hueca = vieja; } else { nitida = new Textura(); Redimensionar(w, h); }
            int* c = stackalloc int[6]; c[0] = Math.Max(0, dx); c[1] = Math.Max(0, dy); c[2] = 0; c[3] = Math.Min(va, w + dx); c[4] = Math.Min(vh, h + dy); c[5] = 1;
            if (c[3] > c[0] && c[4] > c[1]) Com.L(ctx, 46, (long)nitida.Tex, 0, c[0] - dx, c[1] - dy, 0, (long)vieja.Tex, 0, (long)c); if (!igual) Soltar(ref vieja); fondoSucio = FondoListo = true;
        }
        public void Redimensionar(int w, int h)
        {
            if (w == Ancho && h == Alto) return; Soltar(ref hueca);
            Com.L(ctx, 110);
            Com.Soltar(ref rtv); Com.Soltar(ref fondoBuf);
            Soltar(ref nitida); Soltar(ref a); Soltar(ref b); Soltar(ref lector); firma = null; pedida = false;
            Com.L(ctx, 111);
            Com.Ok(Com.L(cadena, 13, 0, w, h, 0, 0));
            Preparar(w, h);
        }

        public void CopiarFondo(IntPtr textura, int x, int y, int anchoTotal, int altoTotal)
        {
            int* caja = stackalloc int[6];
            caja[0] = Math.Max(x, 0); caja[1] = Math.Max(y, 0); caja[2] = 0;
            caja[3] = Math.Min(x + Ancho, anchoTotal); caja[4] = Math.Min(y + Alto, altoTotal); caja[5] = 1;
            if (caja[3] <= caja[0] || caja[4] <= caja[1]) return;
            Com.L(ctx, 46, (long)nitida.Tex, 0, caja[0] - x, caja[1] - y, 0, (long)textura, 0, (long)caja);
            fondoSucio = FondoListo = true;
        }

        // Al dibujar, Windows avisa de que esa zona cambio, aunque detras siga todo igual. Se compara una copia
        // ocho veces menor del fondo para no volver a dibujar por culpa de uno mismo.
        Textura lector; byte[] firma; Rectangle firmaDe, pedidaDe; bool pedida;
        public void Pedir(Rectangle v)
        {
            v.Intersect(new Rectangle(0, 0, Ancho, Alto)); if (v.IsEmpty) return; Com.L(ctx, 54, (long)nitida.Ver);
            int x = v.Left >> 3, y = v.Top >> 3, w = Math.Min(Ancho >> 3, (v.Right + 7) >> 3) - x, h = Math.Min(Alto >> 3, (v.Bottom + 7) >> 3) - y; if (w < 1 || h < 1) return;
            if (lector.Tex == IntPtr.Zero || lector.Ancho != w || lector.Alto != h) { Soltar(ref lector); lector = Crear(w, h, false, true); firma = null; }
            int* caja = stackalloc int[6]; caja[0] = x; caja[1] = y; caja[2] = 0; caja[3] = x + w; caja[4] = y + h; caja[5] = 1; Com.L(ctx, 46, (long)lector.Tex, 0, 0, 0, 0, (long)nitida.Tex, 3, (long)caja); Com.L(ctx, 111); pedida = true; pedidaDe = v;
        }
        // 1 si cambio, 0 si no y -1 si la tarjeta aun no ha terminado. Nunca se espera: el controlador gastaria procesador mientras tanto.
        public int Cambio()
        {
            if (!pedida) return 0; long* m = stackalloc long[2]; int hr = Com.L(ctx, 14, (long)lector.Tex, 0, 1, 0x100000, (long)m); if (hr == unchecked((int)0x887A000A)) return -1;
            pedida = false; if (hr < 0) return 1; Rectangle v = pedidaDe; int w = lector.Ancho, h = lector.Alto; bool otra = firma == null || firmaDe != v; if (firma == null) firma = new byte[w * h * 4]; firmaDe = v; int paso = (int)(m[1] & 0xffffffff);
            fixed (byte* f = firma) for (int j = 0; j < h; j++) { int* q = (int*)(m[0] + (long)j * paso), s = (int*)(f + j * w * 4); for (int i = 0; i < w; i++) if (q[i] != s[i]) { s[i] = q[i]; otra = true; } }
            Com.L(ctx, 15, (long)lector.Tex, 0); return otra ? 1 : 0;
        }

        // Solo se trabaja en la parte de la ventana que tiene vidrio: el resto no gasta tarjeta grafica.
        void Limitar(Rectangle z, int entre) { int* q = stackalloc int[4]; q[0] = Math.Max(0, z.Left / entre); q[1] = Math.Max(0, z.Top / entre); q[2] = z.Right / entre + 1; q[3] = z.Bottom / entre + 1; Com.L(ctx, 45, 1, (long)q); }
        Rectangle desenfocado, usoActual;
        // Con un rectangulo vacio vuelve a la zona completa.
        // Mientras un panel crece no se dibuja nada fuera de su vidrio.
        public void Acotar(Rectangle z) { usoActual.Intersect(z); Limitar(usoActual, 1); }
        public static Action<Grafico> AlPresentar; public static Action<Grafico, IntPtr, double> AlPieza; // Para las pruebas: con que ancho se dibuja cada imagen.
        public void Recortar(Rectangle z) { if (z.IsEmpty) z = usoActual; else z.Intersect(usoActual); Limitar(z, 1); }
        void Vista(int w, int h) { float* v = stackalloc float[6]; v[0] = v[1] = v[4] = 0; v[2] = w; v[3] = h; v[5] = 1; Com.L(ctx, 44, 1, (long)v); }
        void Texturas(IntPtr t0, IntPtr t1) { IntPtr* t = stackalloc IntPtr[2]; t[0] = t0; t[1] = t1; Com.L(ctx, 8, 0, 2, (long)t); }
        void Destino(IntPtr r) { Com.L(ctx, 33, 1, (long)&r, 0); }
        void Subir(IntPtr cb, void* datos) { Com.L(ctx, 48, (long)cb, 0, 0, (long)datos, 0, 0); }

        void Filtrar(Textura destino, Textura origen, float dx, float dy, float sigma)
        {
            float* c = stackalloc float[12]; for (int i = 0; i < 12; i++) c[i] = 0;
            c[8] = dx / destino.Ancho; c[9] = dy / destino.Alto; c[10] = sigma;
            Subir(cbPieza, c);
            Texturas(IntPtr.Zero, IntPtr.Zero);
            Destino(destino.Pintar); Vista(destino.Ancho, destino.Alto);
            Texturas(origen.Ver, IntPtr.Zero);
            Com.L(ctx, 13, 3, 0);
        }

        static void Tenir(ref Escena e) { float k = 1 - .5f * claridad; e.E2 = claridad; e.M1 = Tenido[0] * k; e.M3 = Tenido[1] * k; e.M4 = Tenido[2] * k; e.Filo = Ancho_; } // El color que se le da al vidrio.
        public void Empezar(Escena e, float sigma, Rectangle uso)
        {
            IntPtr* cbs = stackalloc IntPtr[2]; cbs[0] = cbEscena; cbs[1] = cbPieza;
            IntPtr m = muestreo;
            Com.L(ctx, 7, 0, 2, (long)cbs); Com.L(ctx, 16, 0, 2, (long)cbs); Com.L(ctx, 10, 0, 1, (long)&m);
            Com.L(ctx, 35, 0, 0, 0xffffffffL);
            Com.L(ctx, 24, 4); Com.L(ctx, 43, (long)recorte);
            uso.Intersect(new Rectangle(0, 0, Ancho, Alto));
            Com.L(ctx, 11, (long)vsPantalla, 0, 0);
            // El desenfoque solo se rehace si el fondo o su intensidad han cambiado.
            if (fondoSucio || sigma != sigmaHecha || !desenfocado.Contains(uso))
            {
                Limitar(uso, 2); desenfocado = uso;
                Com.L(ctx, 9, (long)psDesenfoque, 0, 0);
                Filtrar(a, nitida, 1, 0, sigma / 2); Filtrar(b, a, 0, 1, sigma / 2);
                Texturas(IntPtr.Zero, IntPtr.Zero); Destino(IntPtr.Zero);
                Com.L(ctx, 54, (long)b.Ver);
                fondoSucio = false; sigmaHecha = sigma;
            }
            Avanzar(); e.Ancho = Ancho; e.Alto = Alto; Tenir(ref e); placas.Clear();
            Subir(cbEscena, &e);
            float* cero = stackalloc float[4]; cero[0] = cero[1] = cero[2] = cero[3] = 0;
            Destino(rtv); Vista(Ancho, Alto); Limitar(uso, 1); usoActual = uso;
            Com.L(ctx, 50, (long)rtv, (long)cero);
            if (FondoListo)
            {
                Texturas(nitida.Ver, b.Ver);
                Com.L(ctx, 9, (long)psVidrio, 0, 0);
                Com.L(ctx, 13, 3, 0);
            }
            Com.L(ctx, 35, (long)mezcla, 0, 0xffffffffL);
            Com.L(ctx, 24, 5);
            Com.L(ctx, 11, (long)vsPieza, 0, 0);
            Com.L(ctx, 9, (long)psPieza, 0, 0);
        }

        // Otra lamina de vidrio en el mismo cuadro, encima de lo ya dibujado.
        public void Otra(Escena e, Rectangle uso)
        {
            if (!FondoListo) return; uso.Intersect(usoActual); if (uso.IsEmpty) return;
            e.Ancho = Ancho; e.Alto = Alto; Tenir(ref e);
            Subir(cbEscena, &e); Limitar(uso, 1); Texturas(nitida.Ver, b.Ver); Com.L(ctx, 24, 4); Com.L(ctx, 11, (long)vsPantalla, 0, 0); Com.L(ctx, 9, (long)psVidrio, 0, 0); Com.L(ctx, 13, 3, 0);
            Com.L(ctx, 24, 5); Com.L(ctx, 11, (long)vsPieza, 0, 0); Com.L(ctx, 9, (long)psPieza, 0, 0); Limitar(usoActual, 1);
        }

        public void Pieza(Textura t, double x, double y, double w, double h, int tipo, double opacidad, double brillo)
        {
            if (opacidad <= 0.003 || w < 1 || h < 1) return; float[] tono = Tono; if (AlPieza != null && tipo == 0) AlPieza(this, t.Tex, w);
            // Tipos: 0 imagen, 1 sombra, 2 mancha (sin tono, blanca), 3 letra o simbolo.
            bool algo = claridad > 0; if (tipo == 3 && !algo && tono == null) tipo = 0;
            if (algo && tipo == 1) opacidad *= Segun(1, .35);
            if (algo && tipo == 3 && tono == null) tono = Entre(Blanco, TintaEn(x + w / 2, y + h / 2));
            if (algo && tipo == 2)
            {
                if (tono == Pozo) tono = Entre(Pozo, Palido);
                if (tono == null) { tono = Entre(Blanco, Tinta); if (opacidad < .35) opacidad *= Segun(1, .75); }
                else if (opacidad > .35) placas.Add(new KeyValuePair<RectangleF, bool>(new RectangleF((float)x, (float)y, (float)w, (float)h), .2126 * tono[0] + .7152 * tono[1] + .0722 * tono[2] < .72));
            }
            float* c = stackalloc float[12];
            c[0] = (float)x; c[1] = (float)y; c[2] = (float)w; c[3] = (float)h;
            c[4] = tipo; c[5] = (float)opacidad; c[6] = (float)brillo; c[7] = Filo && tipo == 2 ? 1 : 0; c[8] = c[9] = c[10] = c[11] = 0;
            if (tono != null) { c[8] = tono[0]; c[9] = tono[1]; c[10] = tono[2]; }
            Subir(cbPieza, c);
            Texturas(t.Ver, IntPtr.Zero);
            Com.L(ctx, 13, 4, 0);
        }

        // tipo 5: arco de un anillo (valor = que parte de la vuelta). tipo 6: raya desde el centro (valor = angulo en radianes, desde = donde empieza).
        public void Trazo(Textura t, double cx, double cy, double radio, int tipo, double grosor, double valor, double desde, double opacidad, float[] tono)
        {
            if (opacidad <= .003 || radio < 1) return; if (tono == null) tono = Entre(Blanco, Tinta); float* c = stackalloc float[12]; c[0] = (float)(cx - radio); c[1] = (float)(cy - radio); c[2] = c[3] = (float)(radio * 2); c[4] = tipo; c[5] = (float)opacidad; c[6] = (float)(grosor / 2); c[7] = (float)desde;
            c[8] = tono[0]; c[9] = tono[1]; c[10] = tono[2]; c[11] = (float)valor; Subir(cbPieza, c); Texturas(t.Ver, IntPtr.Zero); Com.L(ctx, 13, 4, 0);
        }

        // Cuantas superficies quedan por ensenar en esta vuelta. Solo la ultima espera a la pantalla: si esperan todas, se frenan unas a otras.
        public static int Faltan;
        // Un solo reloj para todas: si espera una u otra segun cual se mueva, al entrar o salir la barra se pierde el compas. Es de Windows 11; sin el, espera la ultima.
        public static bool SinReloj, EnVuelta;
        [DllImport("dcomp.dll")] static extern int DCompositionWaitForCompositorClock(int n, IntPtr h, int ms);
        public static void Esperar()
        {
            if (SinReloj) return;
            try { int r = DCompositionWaitForCompositorClock(0, IntPtr.Zero, 50); if (r != 0 && r != 0x102) SinReloj = true; } catch (EntryPointNotFoundException) { SinReloj = true; }
        }
        public bool Presentar()
        {
            Texturas(IntPtr.Zero, IntPtr.Zero); if (AlPresentar != null) AlPresentar(this);
            if (Com.L(cadena, 8, --Faltan > 0 || EnVuelta && !SinReloj ? 0 : 1, 0) >= 0) return true; if (SeFue()) Firme.Renacer(Firme.SinTarjeta, "La tarjeta gráfica se reinició."); return false;
        }

        // Solo para pruebas: une el fondo capturado con lo dibujado, porque el dock no sale en capturas.
        public void Guardar(string ruta)
        {
            byte[] f = Leer(nitida.Tex), d = Leer(fondoBuf);
            for (int i = 0; i < d.Length; i += 4)
            {
                int q = 255 - d[i + 3];
                for (int k = 0; k < 3; k++) d[i + k] = (byte)Math.Min(255, d[i + k] + f[i + k] * q / 255);
                d[i + 3] = 255;
            }
            using (Bitmap bmp = new Bitmap(Ancho, Alto, PixelFormat.Format32bppArgb))
            {
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, Ancho, Alto), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d, 0, bd.Scan0, d.Length); bmp.UnlockBits(bd);
                bmp.Save(ruta, ImageFormat.Png);
            }
        }
        // Para las pruebas: una parte de lo dibujado.
        Textura trozo; public byte[] Trozo(Rectangle z)
        {
            if (trozo.Tex == IntPtr.Zero || trozo.Ancho != z.Width || trozo.Alto != z.Height) { Soltar(ref trozo); trozo = Crear(z.Width, z.Height, false, true); } int* c = stackalloc int[6]; c[0] = z.X; c[1] = z.Y; c[2] = 0; c[3] = z.Right; c[4] = z.Bottom; c[5] = 1; Com.L(ctx, 46, (long)trozo.Tex, 0, 0, 0, 0, (long)fondoBuf, 0, (long)c);
            long* m = stackalloc long[2]; Com.Ok(Com.L(ctx, 14, (long)trozo.Tex, 0, 1, 0, (long)m)); byte[] r = new byte[z.Width * z.Height * 4]; int paso = (int)(m[1] & 0xffffffff); for (int y = 0; y < z.Height; y++) Marshal.Copy((IntPtr)(m[0] + (long)y * paso), r, y * z.Width * 4, z.Width * 4); Com.L(ctx, 15, (long)trozo.Tex, 0); return r;
        }
        byte[] Leer(IntPtr tex)
        {
            Textura t = Crear(Ancho, Alto, false, true);
            Com.L(ctx, 46, (long)t.Tex, 0, 0, 0, 0, (long)tex, 0, 0);
            long* m = stackalloc long[2];
            Com.Ok(Com.L(ctx, 14, (long)t.Tex, 0, 1, 0, (long)m));
            byte[] r = new byte[Ancho * Alto * 4]; int paso = (int)(m[1] & 0xffffffff);
            for (int y = 0; y < Alto; y++) Marshal.Copy((IntPtr)(m[0] + (long)y * paso), r, y * Ancho * 4, Ancho * 4);
            Com.L(ctx, 15, (long)t.Tex, 0);
            Soltar(ref t);
            return r;
        }
    }

    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICapturaInterop
    {
        IntPtr CreateForWindow(IntPtr hwnd, ref Guid iid);
        IntPtr CreateForMonitor(IntPtr monitor, ref Guid iid);
    }
    [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAccesoDxgi { IntPtr GetInterface(ref Guid iid); }

    sealed class Destino { public Grafico G; public Rectangle Zona, Visible; public bool Util; public Action Al; public Destino(Grafico g, Rectangle z, Rectangle v, Action al) { G = g; Zona = z; Visible = v; Al = al; } }

    // El temporizador de .NET crea una ventana oculta cada vez que arranca y la destruye al parar. Este, que arranca y para con cada cuadro del fondo, no.
    sealed class Latido
    {
        delegate void Toque(IntPtr h, uint m, IntPtr id, uint t); [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, Toque f); [DllImport("user32.dll")] static extern bool KillTimer(IntPtr h, IntPtr id);
        readonly uint cada; readonly Toque toque; IntPtr mio;
        public Latido(int ms, Action a) { cada = (uint)ms; toque = delegate { if (mio == IntPtr.Zero) return; try { a(); } catch (Exception x) { System.Windows.Forms.Application.OnThreadException(x); } }; }
        public void Start() { if (mio == IntPtr.Zero) mio = SetTimer(IntPtr.Zero, IntPtr.Zero, cada, toque); }
        public void Stop() { if (mio == IntPtr.Zero) return; KillTimer(IntPtr.Zero, mio); mio = IntPtr.Zero; }
    }

    // Captura el monitor y solo avisa si cambia algo dentro de la zona del dock.
    unsafe sealed class Captura : IDisposable
    {
        readonly Direct3D11CaptureFramePool cola;
        readonly GraphicsCaptureSession sesion;
        readonly Action aviso;
        readonly TypedEventHandler<Direct3D11CaptureFramePool, object> alLlegar;
        public int Recibidas, Utiles; readonly int normal; bool lenta, primera = true; int quieta = Environment.TickCount; readonly List<Destino> dudas = new List<Destino>(); readonly Latido mira;

        public Captura(Grafico g, IntPtr monitor, int ms, Action aviso)
        {
            this.aviso = aviso; normal = ms; mira = new Latido(10, Mirar);
            ICapturaInterop interop = (ICapturaInterop)(object)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
            Guid iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
            IntPtr p = interop.CreateForMonitor(monitor, ref iid);
            GraphicsCaptureItem item = (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(p); Marshal.Release(p);
            cola = Direct3D11CaptureFramePool.CreateFreeThreaded(g.Dispositivo, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size);
            sesion = cola.CreateCaptureSession(item);
            sesion.IsCursorCaptureEnabled = false;
            Opcional(delegate { SinBorde(); });
            Opcional(delegate { Ritmo(ms); });
            alLlegar = delegate { this.aviso(); };
            cola.FrameArrived += alLlegar;
            p = Marshal.GetIUnknownForObject(cola); directa = Com.Como(p, "24EB6D22-1975-422E-82E7-780DBD8DDF24"); Marshal.Release(p);
            sesion.StartCapture();
        }
        // Las imagenes se piden a Windows sin pasar por .NET: traducir cada una costaba mas que todo lo que se hacia con ella, y llegan varias por segundo.
        readonly object llave = new object(); IntPtr directa;
        static Guid conCambios = new Guid("37869CFA-2B48-5EBF-9AFB-DFFD805DEFDB"), cerrable = new Guid("30D5A829-7FA4-4026-83BB-D75BAE4EA99E"), imagen = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"), acceso = new Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");
        static void Cerrar(ref IntPtr c) { if (c == IntPtr.Zero) return; IntPtr q; if (Marshal.QueryInterface(c, ref cerrable, out q) >= 0) { Com.L(q, 6); Marshal.Release(q); } Com.Soltar(ref c); }
        IntPtr Siguiente() { IntPtr c = IntPtr.Zero; return Com.L(directa, 7, (long)&c) < 0 ? IntPtr.Zero : c; }
        // Falso si Windows no sabe decir que ha cambiado: entonces vale todo.
        static bool Cambiado(IntPtr cuadro, Destino[] ds, bool[] copiar)
        {
            IntPtr f, l = IntPtr.Zero; if (Marshal.QueryInterface(cuadro, ref conCambios, out f) < 0) return false; int hr = Com.L(f, 6, (long)&l); Marshal.Release(f); if (hr < 0 || l == IntPtr.Zero) return false;
            try
            {
                int n = 0, van = 0; if (Com.L(l, 7, (long)&n) < 0) return false; int* r = stackalloc int[64];
                while (van < n)
                {
                    int son = 0; if (Com.L(l, 9, van, 16, (long)r, (long)&son) < 0 || son < 1) return false; van += son;
                    for (int k = 0; k < son; k++) { Rectangle q = new Rectangle(r[k * 4], r[k * 4 + 1], r[k * 4 + 2], r[k * 4 + 3]); for (int i = 0; i < ds.Length; i++) { copiar[i] |= q.IntersectsWith(ds[i].Zona); ds[i].Util |= q.IntersectsWith(ds[i].Visible); } }
                }
                return true;
            }
            finally { Marshal.Release(l); }
        }
        static void Opcional(Action a) { try { a(); } catch (Exception) { } } // Versiones antiguas de Windows no lo admiten.
        void SinBorde() { sesion.IsBorderRequired = false; }
        void Ritmo(int ms) { sesion.MinUpdateInterval = TimeSpan.FromMilliseconds(ms); }

        void Mirar()
        {
            foreach (Destino x in dudas.ToArray()) { int c = x.G.Cambio(); if (c < 0) continue; dudas.Remove(x); if (c == 1) Hay(x); }
            if (dudas.Count == 0) mira.Stop();
        }
        void Hay(Destino x) { Utiles++; quieta = Environment.TickCount; if (lenta) { lenta = false; Opcional(delegate { Ritmo(normal); }); } x.Al(); }

        // Una sola captura sirve para el dock y la barra superior.
        public void Recoger(params Destino[] ds) { lock (llave) if (directa != IntPtr.Zero) Recoge(ds); }
        void Recoge(Destino[] ds)
        {
            IntPtr ultimo = IntPtr.Zero, c; bool[] copiar = new bool[ds.Length];
            bool[] nuevo = new bool[ds.Length]; for (int i = 0; i < ds.Length; i++) nuevo[i] = ds[i].Util = copiar[i] = !ds[i].G.FondoListo || primera;
            while ((c = Siguiente()) != IntPtr.Zero) { Recibidas++; if (!Cambiado(c, ds, copiar)) for (int i = 0; i < ds.Length; i++) ds[i].Util = copiar[i] = true; Cerrar(ref ultimo); ultimo = c; }
            if (ultimo == IntPtr.Zero) return; primera = false; IntPtr t = IntPtr.Zero; int* mide = stackalloc int[2]; mide[0] = mide[1] = 0;
            try
            {
            for (int i = 0; i < ds.Length; i++)
            {
                if (!copiar[i]) continue;
                if (t == IntPtr.Zero)
                {
                    IntPtr u = IntPtr.Zero, a; Com.Ok(Com.L(ultimo, 6, (long)&u)); int hr = Marshal.QueryInterface(u, ref acceso, out a); Marshal.Release(u); Com.Ok(hr);
                    fixed (Guid* g = &imagen) hr = Com.L(a, 3, (long)g, (long)&t); Marshal.Release(a); Com.Ok(hr); Com.Ok(Com.L(ultimo, 8, (long)mide));
                }
                ds[i].G.CopiarFondo(t, ds[i].Zona.X, ds[i].Zona.Y, mide[0], mide[1]);
                if (ds[i].Util) { Rectangle z = ds[i].Visible; z.Offset(-ds[i].Zona.X, -ds[i].Zona.Y); ds[i].G.Pedir(z); Grafico suyo = ds[i].G; dudas.RemoveAll(delegate(Destino x) { return x.G == suyo; }); if (nuevo[i]) Hay(ds[i]); else { dudas.Add(ds[i]); mira.Start(); } }
            }
            }
            finally { Com.Soltar(ref t); Cerrar(ref ultimo); }
            // Si detras del vidrio no cambia nada, basta con mirar diez veces por segundo.
            if (!lenta && Environment.TickCount - quieta > 1500) { lenta = true; Opcional(delegate { Ritmo(100); }); }
        }
        public void Dispose() { mira.Stop(); dudas.Clear(); Fin(); }
        void Fin() { lock (llave) Com.Soltar(ref directa); cola.FrameArrived -= alLlegar; sesion.Dispose(); cola.Dispose(); }
        // Montarla y desmontarla cuesta varios cuadros: se hace fuera del hilo que dibuja.
        public void Fuera() { mira.Stop(); dudas.Clear(); Firme.Aparte(delegate { Fin(); }); }
        public static void Aparte(System.Windows.Forms.Control hilo, Grafico g, IntPtr monitor, int ms, Action aviso, Action<Captura> lista)
        {
            Firme.Aparte(delegate
            {
                Captura c = null; try { c = new Captura(g, monitor, ms, aviso); } catch (Exception x) { Firme.Apuntar(x); }
                try { hilo.BeginInvoke((Action)delegate { lista(c ?? new Captura(g, monitor, ms, aviso)); }); } catch (InvalidOperationException) { if (c != null) c.Fin(); }
            });
        }
    }
}
