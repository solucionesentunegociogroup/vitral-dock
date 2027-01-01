using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DockPropio
{
    // Cuanto avanza cada cuadro. Medido con el reloj sale desigual (unas veces 9 ms y otras 24) y el movimiento tiembla: aqui se redondea a cuadros enteros de la pantalla, sin perder ni ganar tiempo.
    sealed class Ritmo
    {
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int que); static double cuadro; double antes, debe, suyo;
        // Al ritmo de la pantalla donde se dibuja, que puede no ser la principal.
        public void En(Rectangle pantalla) { if (visto == cambios && de == pantalla) return; visto = cambios; de = pantalla; suyo = 1.0 / Win.HerciosDe(pantalla); }
        static int cambios; int visto = -1; Rectangle de; public static void Olvidar() { cambios++; cuadro = 0; } // Han cambiado las pantallas o sus hercios.
        static double Cuadro_ { get { if (cuadro == 0) using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { IntPtr dc = g.GetHdc(); int h = GetDeviceCaps(dc, 116); g.ReleaseHdc(dc); cuadro = 1.0 / (h > 20 ? h : 60); } return cuadro; } }
        public double Paso(double t, bool seguia)
        {
            double T = suyo > 0 ? suyo : Cuadro_, r = t - antes; antes = t; if (!seguia || r > .1) { debe = 0; return T; }
            r += debe; double d = Math.Min(T * Math.Round(r / T), T < .01 ? .02 : 2 * T); // Tras un atasco se sigue donde iba, sin dar un salto.
            debe = Math.Max(-T, Math.Min(T, r - d)); return d;
        }
    }

    sealed class Muelle
    {
        public double X, V, Meta, Fuerza, Freno;
        public Muelle(double x, double fuerza, double freno) { X = Meta = x; Fuerza = fuerza; Freno = freno; }
        public void Fijar(double x) { X = Meta = x; V = 0; }
        public bool Paso(double dt)
        {
            for (int i = 0; i < 4; i++) { V += ((Meta - X) * Fuerza - V * Freno) * dt / 4; X += V * dt / 4; }
            if (Math.Abs(Meta - X) < 0.002 && Math.Abs(V) < 0.02) { X = Meta; V = 0; return false; }
            return true;
        }
    }

    sealed class App
    {
        public string Nombre, Ruta, Exe = "", Aumid = "";
        public bool Anclada, Saliendo, EnSitio, Aviso, Libre; /* Libre: dibujo suelto, sin placa. */ public Action Accion; public double Ancho = 30; public List<App> Dentro; public List<Hueco> Grupo; public int Numero; // Dentro: es una carpeta. Grupo: abre varias ventanas en su sitio.
        public Muelle Junta = new Muelle(0, 300, 35);
        public List<IntPtr> Ventanas = new List<IntPtr>();
        public Textura Icono; public float[] Tono; // El color que manda en su icono, o null si es gris.
        public Muelle Luz = new Muelle(0, 260, 33);
        public Muelle Aparece = new Muelle(0, 260, 33), Salto = new Muelle(0, 420, 15), Corre = new Muelle(0, 300, 35), Alza = new Muelle(0, 300, 35), Punto = new Muelle(0, 240, 31);
        public DateTime Lanzada, Movida; public bool Abierta;
        public double Centro, Arriba, Lado;
    }

    static class Win
    {
        public delegate bool EnumProc(IntPtr h, IntPtr p);
        public delegate void EventoProc(IntPtr gancho, uint ev, IntPtr h, int obj, int hijo, uint hilo, uint ms);
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
        [StructLayout(LayoutKind.Sequential)] struct Clave { public Guid G; public int Id; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public int Size, W, H; public short Planes, Bits; public int Comp, Img, X, Y, Used, Imp, C0; }

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool PeekMessage(out MSG m, IntPtr h, uint a, uint b, uint q);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr tras, int x, int y, int w, int a, uint f);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint c, byte a, uint f);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(Point p, uint f);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, EventoProc f, uint pid, uint hilo, uint fl);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr g);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
        [DllImport("user32.dll")] public static extern int GetDpiForSystem();
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, out int c, uint d);
        [StructLayout(LayoutKind.Sequential)] public struct MINI { public int Que; public RECT Donde, Fuente; public byte Opacidad; public int Visible, SoloCliente; }
        [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr en, IntPtr de, out IntPtr mini);
        [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr mini); [DllImport("dwmapi.dll")] public static extern int DwmFlush();
        [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(IntPtr mini, out Size s);
        [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr mini, ref MINI p);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool h, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IntPtr s);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetPropertyStoreFromParsingName(string r, IntPtr b, int f, ref Guid iid, out IntPtr s);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string r, IntPtr b, ref Guid iid, out IntPtr s);
        [DllImport("ole32.dll")] static extern int PropVariantClear(IntPtr p);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr b, uint a, uint n, byte[] d, ref BITMAPINFO i, uint u);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);

        public static string Titulo(IntPtr h) { StringBuilder s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
        public static string Clase(IntPtr h) { StringBuilder s = new StringBuilder(100); GetClassName(h, s, 100); return s.ToString(); }

        public static List<IntPtr> VentanasDeApps()
        {
            List<IntPtr> r = new List<IntPtr>(); uint yo = Barra.Yo;
            EnumWindows(delegate(IntPtr h, IntPtr p)
            {
                if (!IsWindowVisible(h)) return true;
                long ex = (long)GetWindowLongPtr(h, -20);
                bool forzada = (ex & 0x40000) != 0;
                if ((ex & 0x80) != 0 || ((ex & 0x08000000) != 0 && !forzada)) return true;
                if (GetWindow(h, 4) != IntPtr.Zero && !forzada) return true;
                int oculta; if (DwmGetWindowAttribute(h, 14, out oculta, 4) == 0 && oculta != 0) return true;
                uint pid; GetWindowThreadProcessId(h, out pid); if (pid == yo) return true;
                string c = Clase(h);
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || Titulo(h).Length == 0) return true;
                r.Add(h); return true;
            }, IntPtr.Zero);
            return r;
        }

        public static string Exe(IntPtr h)
        {
            uint pid; GetWindowThreadProcessId(h, out pid);
            IntPtr p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return "";
            StringBuilder s = new StringBuilder(1024); int n = 1024;
            bool ok = QueryFullProcessImageName(p, 0, s, ref n); CloseHandle(p);
            return ok ? s.ToString() : "";
        }

        unsafe static string LeerAumid(IntPtr almacen)
        {
            Clave k; k.G = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"); k.Id = 5;
            long* v = stackalloc long[3]; v[0] = v[1] = v[2] = 0;
            string r = "";
            if (Com.L(almacen, 5, (long)&k, (long)v) >= 0 && (v[0] & 0xffff) == 31 && v[1] != 0) r = Marshal.PtrToStringUni((IntPtr)v[1]);
            PropVariantClear((IntPtr)v); Com.Soltar(ref almacen);
            return r ?? "";
        }
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid c, IntPtr fuera, int donde, ref Guid i, out IntPtr r);
        // A que programa lleva un acceso directo. Con el ayudante de secuencias de comandos tardaba cincuenta veces mas y era lo que mas retrasaba el arranque.
        public static string Apunta(string lnk) { string id; return Apunta(lnk, out id); }
        public unsafe static string Apunta(string lnk, out string id)
        {
            id = "";
            Guid c = new Guid("00021401-0000-0000-C000-000000000046"), i = new Guid("000214F9-0000-0000-C000-000000000046"); IntPtr l, p = IntPtr.Zero; if (CoCreateInstance(ref c, IntPtr.Zero, 1, ref i, out l) < 0) return "";
            try { p = Com.Como(l, "0000010b-0000-0000-C000-000000000046"); char* b = stackalloc char[1024]; b[0] = (char)0; int hr; fixed (char* n = lnk) hr = Com.L(p, 5, (long)n, 0); if (hr >= 0) id = LeerAumid(Com.Como(l, "886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")); return hr < 0 || Com.L(l, 3, (long)b, 1024, 0, 0) < 0 ? "" : new string(b); }
            catch (Exception) { return ""; } finally { Com.Soltar(ref p); Com.Soltar(ref l); }
        }
        static Guid almacenes = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
        public static string Aumid(IntPtr h) { IntPtr s; Guid g = almacenes; return SHGetPropertyStoreForWindow(h, ref g, out s) < 0 ? "" : LeerAumid(s); }
        public static string Aumid(string lnk) { IntPtr s; Guid g = almacenes; return SHGetPropertyStoreFromParsingName(lnk, IntPtr.Zero, 0, ref g, out s) < 0 ? "" : LeerAumid(s); }

        // El programa que hay detras de una entrada de la lista de aplicaciones, para reconocer sus ventanas.
        public static string Programa(string id)
        {
            try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")), i = sh.NameSpace("shell:AppsFolder").ParseName(id); string s = i == null ? null : i.ExtendedProperty("System.Link.TargetParsingPath") as string; return s != null && s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(s) ? s : ""; }
            catch (Exception) { return ""; }
        }
        public unsafe static string NombreDe(string ruta)
        {
            Guid g = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"); IntPtr f, s = IntPtr.Zero;
            if (SHCreateItemFromParsingName(ruta, IntPtr.Zero, ref g, out f) < 0) return null;
            int hr = Com.L(f, 5, 0, (long)&s); Com.Soltar(ref f); if (hr < 0 || s == IntPtr.Zero) return null;
            string r = Marshal.PtrToStringUni(s); Marshal.FreeCoTaskMem(s); return string.IsNullOrWhiteSpace(r) ? null : r;
        }
        public unsafe static Bitmap Icono(string ruta)
        {
            Guid g = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"); IntPtr f, hb;
            if (SHCreateItemFromParsingName(ruta, IntPtr.Zero, ref g, out f) < 0) return null;
            int hr = Com.L(f, 3, (256L << 32) | 256L, 4, (long)&hb); // Solo el icono, a 256 px
            Com.Soltar(ref f);
            if (hr < 0) return null;
            BITMAPINFO bi = new BITMAPINFO(); bi.Size = 40; bi.W = 256; bi.H = -256; bi.Planes = 1; bi.Bits = 32;
            byte[] d = new byte[256 * 256 * 4]; IntPtr dc = GetDC(IntPtr.Zero);
            GetDIBits(dc, hb, 0, 256, d, ref bi, 0); ReleaseDC(IntPtr.Zero, dc); DeleteObject(hb);
            int x0 = 256, y0 = 256, x1 = -1, y1 = -1;
            for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) if (d[(y * 256 + x) * 4 + 3] > 8)
            { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            if (x1 < 0) return null;
            Bitmap b = new Bitmap(256, 256, PixelFormat.Format32bppPArgb);
            BitmapData bd = b.LockBits(new Rectangle(0, 0, 256, 256), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            Marshal.Copy(d, 0, bd.Scan0, d.Length); b.UnlockBits(bd);
            int lado = Math.Max(x1 - x0, y1 - y0) + 1;
            if (lado > 200) return b;
            // Los iconos antiguos vienen pequenos dentro de un lienzo grande: se recortan y amplian.
            Bitmap r = new Bitmap(256, 256, PixelFormat.Format32bppPArgb);
            using (Graphics gr = Graphics.FromImage(r))
            {
                gr.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                gr.DrawImage(b, new Rectangle(10, 10, 236, 236), new Rectangle((x0 + x1 + 1 - lado) / 2, (y0 + y1 + 1 - lado) / 2, lado, lado), GraphicsUnit.Pixel);
            }
            b.Dispose(); return r;
        }

        public static Func<IntPtr, bool> Volver; // Si alguien la anima, el la ensena al terminar.
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Pedir(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        // Se lo pide a la propia ventana, como su boton: con ShowWindow desde otro programa algunas se repintan mal (una linea negra bajo el titulo).
        public static void Recuperar(IntPtr h)
        {
            bool abajo = IsIconic(h); IntPtr r; if (!IsHungAppWindow(h)) Pedir(h, 0x112, (IntPtr)0xF120, IntPtr.Zero, 2, 500, out r);
            if (abajo ? IsIconic(h) : IsZoomed(h)) ShowWindow(h, 9); // No quiso o no se le puede pedir.
        }
        public static void Activar(IntPtr h) { if (IsIconic(h)) { if (Volver != null && Volver(h)) return; Recuperar(h); } AlFrente(h); }
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int MarcoReal(IntPtr h, int a, out RECT r, int n);
        // Coloca la ventana en una parte del espacio libre, descontando los bordes invisibles de Windows.
        public static void Acomodar(IntPtr h, double desde, double ancho)
        {
            Rectangle a = System.Windows.Forms.Screen.FromHandle(h).WorkingArea; Colocar(h, new Rectangle(a.X + (int)(a.Width * desde), a.Y, (int)(a.Width * ancho), a.Height)); AlFrente(h);
        }
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h); [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
        public static void Colocar(IntPtr h, Rectangle q)
        {
            if (IsHungAppWindow(h)) return; if (IsIconic(h) || IsZoomed(h)) Recuperar(h);
            // Entre pantallas con distinta escala la ventana se redimensiona sola al llegar: la segunda vez queda exacta.
            for (int i = 0; i < 2 && Marco(h) != q; i++)
            {
                RECT t, v; if (!GetWindowRect(h, out t) || MarcoReal(h, 9, out v, 16) != 0) return;
                SetWindowPos(h, IntPtr.Zero, q.X - (v.L - t.L), q.Y - (v.T - t.T), q.Width + (v.L - t.L) + (t.R - v.R), q.Height + (v.T - t.T) + (t.B - v.B), 0x14);
            }
        }
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr v); public static void SetThreadDpi() { SetThreadDpiAwarenessContext((IntPtr)(-4)); }
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int que); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string d, int que, byte[] modo);
        public static int HerciosDe(Rectangle r) { byte[] m = new byte[220]; m[68] = 220; int h = EnumDisplaySettingsW(System.Windows.Forms.Screen.FromRectangle(r).DeviceName, -1, m) ? BitConverter.ToInt32(m, 184) : 0; return h > 20 ? h : Hercios(); }
        public static int Hercios() { IntPtr dc = GetDC(IntPtr.Zero); int h = GetDeviceCaps(dc, 116); ReleaseDC(IntPtr.Zero, dc); return h > 20 ? h : 60; }
        // Lo que se ve de la ventana, sin sus bordes invisibles.
        public static Rectangle Marco(IntPtr h) { RECT v; return MarcoReal(h, 9, out v, 16) != 0 ? Rectangle.Empty : Rectangle.FromLTRB(v.L, v.T, v.R, v.B); }
        [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool si);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        // Windows solo cede el primer plano a quien acaba de recibir una orden; un movimiento nulo del raton cuenta como tal.
        public static void AlFrente(IntPtr h)
        {
            SetForegroundWindow(h); if (GetForegroundWindow() == h) return;
            mouse_event(1, 0, 0, 0, IntPtr.Zero); SetForegroundWindow(h); if (GetForegroundWindow() == h) return;
            uint p, yo = GetCurrentThreadId(), otro = GetWindowThreadProcessId(GetForegroundWindow(), out p);
            if (otro != 0 && otro != yo && AttachThreadInput(yo, otro, true)) { SetForegroundWindow(h); AttachThreadInput(yo, otro, false); }
        }
    }

    sealed class Ajustes
    {
        public const int Menor = 32, Mayor = 96; // Tamano de los iconos.
        public int Desenfoque = 50, Refraccion = 50, Grosor = 50, Brillo = 50, Arcoiris = 50, Fuerza = 50; public readonly List<string> SinDock = new List<string> { "buscar" }; /* Iconos propios que no salen en el dock. */ public readonly List<string> SinIcono = new List<string>(); public bool Oculta(string id) { return SinIcono.Contains(id); } /* Lo que no sale en la barra superior. */ public string Tono = ""; /* Mandos del vidrio: 50 es como de fabrica. */ public string Estilo = "Cristal", Tema = "oscuro"; public int Icono = 52, Opaco = 35, Aumento = 42, Calor = 50; public const int MasAumento = 80, RadioMenor = 8, RadioMayor = 32; public int Radio = 18; /* Esquinas de las ventanas; 8 es lo que hace Windows. */ public bool Herramientas; public bool Noche, NoMolestar, Rapidos = true, Uniformes = true, Ocultar, Reloj = true, Sustituir = true, TeclaWin = true, BarraArriba = true, AltTab = true, AltEspacio = true, Todas = true, AvisosVidrio = true, OcultarAvisos = true, Indicador = true, Bordes = true, Recorte = true, Panorama = true, Genio = true, Apertura = true, Redondas = true, Portapapeles = true, Vistazo = true, Insignias = true, Destellos = true, Papelera = true, Documentos = true, Rincon = true, Enviar = true, Esquinas, Nuevo, Letra, Completo, Gemelos; public string Sonidos = ""; /* Vacio: los de Windows. */ public uint PaseAntes; /* Cada cuanto cambiaba Windows su fondo antes de que una version anterior lo pausara: se le devuelve. */ public string Idioma = "auto"; public bool Citas = true, Versiones = true, Solas; public string Version = ""; public DateTime Mirado = DateTime.MinValue; public string Ciudad = ""; public double Lat, Lon;
        public List<string> Estante = new List<string>(), Escritorio = new List<string> { "reloj", "calendario", "tiempo", "equipo", "pendientes", "musica" }; public Dictionary<string, string> Sitios = new Dictionary<string, string>();
        public List<string> Ancladas = new List<string>();
        readonly string carpeta, archivo;
        public Ajustes(string dir)
        {
            carpeta = Path.Combine(dir, "anclados"); archivo = Path.Combine(dir, "ajustes.ini");
            Directory.CreateDirectory(carpeta);
            if (!Firme.Hay(archivo)) { Nuevo = true; Sembrar(); Guardar(); return; }
            bool nuevos = true, mandos = false; foreach (string l in Firme.Leer(archivo))
            {
                int i = l.IndexOf('='); if (i < 1) continue;
                string k = l.Substring(0, i), v = l.Substring(i + 1); int n;
                if (k == "estilo") Estilo = v;
                else if (k == "tema") Tema = v == "claro" || v == "auto" ? v : "oscuro";
                else if (k == "icono" && int.TryParse(v, out n)) Icono = Math.Max(Menor, Math.Min(Mayor, n));
                else if (k == "opaco" && int.TryParse(v, out n)) Opaco = Math.Max(0, Math.Min(100, n));
                else if (k == "desenfoque") { mandos = true; Mando(v, ref Desenfoque); } else if (k == "refraccion") Mando(v, ref Refraccion); else if (k == "grosor") Mando(v, ref Grosor); else if (k == "brillo") Mando(v, ref Brillo); else if (k == "arcoiris") Mando(v, ref Arcoiris); else if (k == "fuerza") Mando(v, ref Fuerza); else if (k == "tono") Tono = v;
                else if (k == "aumento" && int.TryParse(v, out n)) Aumento = Math.Max(0, Math.Min(MasAumento, n));
                else if (k == "radio" && int.TryParse(v, out n)) Radio = Math.Max(RadioMenor, Math.Min(RadioMayor, n)); else if (k == "herramientas") Herramientas = v == "si";
                else if (k == "calor" && int.TryParse(v, out n)) Calor = Math.Max(0, Math.Min(100, n));
                else if (k == "noche") Noche = v == "si";
                else if (k == "nomolestar") NoMolestar = v == "si";
                else if (k == "rapidos") Rapidos = v == "si";
                else if (k == "teclawin") TeclaWin = v == "si";
                else if (k == "avisosvidrio") AvisosVidrio = v == "si";
                else if (k == "indicador") Indicador = v == "si";
                else if (k == "bordes") Bordes = v == "si";
                else if (k == "recorte") Recorte = v == "si";
                else if (k == "panorama") Panorama = v == "si";
                else if (k == "genio") Genio = v == "si"; else if (k == "apertura") Apertura = v == "si"; else if (k == "redondas") Redondas = v == "si";
                else if (k == "ocultaravisos") OcultarAvisos = v == "si";
                else if (k == "alttab") AltTab = v == "si";
                else if (k == "altespacio") AltEspacio = v == "si";
                else if (k == "todas") Todas = v == "si";
                else if (k == "barraarriba") BarraArriba = v == "si";
                else if (k == "uniformes") Uniformes = v == "si";
                else if (k == "ocultar") Ocultar = v == "si";
                else if (k == "sustituir") Sustituir = v == "si";
                else if (k == "reloj") Reloj = v == "si";
                else if (k == "portapapeles") Portapapeles = v == "si";
                else if (k == "vistazo") Vistazo = v == "si";
                else if (k == "insignias") Insignias = v == "si";
                else if (k == "destellos") Destellos = v == "si";
                else if (k == "papelera") Papelera = v == "si"; else if (k == "sindock") { SinDock.Clear(); SinDock.AddRange(v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); }
                else if (k == "documentos") Documentos = v == "si";
                else if (k == "sonidos") Sonidos = Timbres.De(v) != null ? v : ""; else if (k == "paseantes") uint.TryParse(v, out PaseAntes);
                else if (k == "idioma") Idioma = v == "es" || v == "en" ? v : "auto"; else if (k == "citas") Citas = v == "si"; else if (k == "versiones") Versiones = v == "si"; else if (k == "solas") Solas = v == "si"; else if (k == "version") Version = v; else if (k == "mirado") { long q; if (long.TryParse(v, out q) && q > 0 && q < DateTime.MaxValue.Ticks) Mirado = new DateTime(q, DateTimeKind.Utc); }
                else if (k == "rincon") Rincon = v == "si"; else if (k == "esquinas") Esquinas = v == "si"; else if (k == "sinicono") { SinIcono.Clear(); SinIcono.AddRange(v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); }
                else if (k == "letra") Letra = v == "si"; else if (k == "enviar") Enviar = v == "si";
                else if (k == "completo") Completo = v == "si";
                else if (k == "gemelos") Gemelos = v == "si";
                else if (k == "escritorio") Escritorio = new List<string>(v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                else if (k == "widgets") nuevos = false;
                else if (k == "sitio" && (n = v.IndexOf(';')) > 0) Sitios[v.Substring(0, n)] = v.Substring(n + 1);
                else if (k == "ciudad") { string[] c = v.Split('|'); if (c.Length == 3 && Numero(c[1], out Lat) && Numero(c[2], out Lon)) Ciudad = c[0]; }
                else if (k == "estante") Estante.Add(v);
                else if (k == "ancla") Ancladas.Add(v);
            }
            if (!mandos && Estilo != "Cristal") Opaco = 35; // Antes la transparencia solo valia para Cristal: los demas se quedan como estaban.
            if (nuevos) foreach (string s in new[] { "calendario", "pendientes" }) if (!Escritorio.Contains(s)) Escritorio.Add(s); // Quien viene de una version anterior ve una vez los que han llegado despues.
        }
        static void Mando(string s, ref int m) { int n; if (int.TryParse(s, out n)) m = Math.Max(0, Math.Min(100, n)); }
        static bool Numero(string s, out double v) { return double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v); }
        // La primera vez copia los accesos directos de la barra de tareas, sin tocar los originales.
        void Sembrar()
        {
            string barra = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            if (Directory.Exists(barra)) foreach (string f in Directory.GetFiles(barra, "*.lnk")) Ancladas.Add(Copiar(f));
        }
        string Copiar(string f)
        {
            string d = Path.Combine(carpeta, Path.GetFileName(f));
            if (!File.Exists(d)) File.Copy(f, d);
            return Path.GetFileName(d);
        }
        public string RutaDe(string ancla) { return ancla.StartsWith("shell:") ? ancla : Path.Combine(carpeta, ancla); }
        public string Registrar(string ruta, string nombre)
        {
            if (ruta.StartsWith("shell:")) return ruta;
            if (ruta.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return Copiar(ruta);
            foreach (char c in Path.GetInvalidFileNameChars()) nombre = nombre.Replace(c, ' ');
            string d = Path.Combine(carpeta, nombre + ".lnk");
            if (!File.Exists(d))
            {
                dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic l = sh.CreateShortcut(d); l.TargetPath = ruta; l.WorkingDirectory = Path.GetDirectoryName(ruta); l.Save();
            }
            return Path.GetFileName(d);
        }
        public static string Destino(string lnk)
        {
            return Win.Apunta(lnk);
        }
        public void Guardar()
        {
            List<string> l = new List<string>();
            l.Add("estilo=" + Estilo); l.Add("radio=" + Radio); l.Add("herramientas=" + (Herramientas ? "si" : "no")); l.Add("tema=" + Tema); l.Add("opaco=" + Opaco); l.Add("desenfoque=" + Desenfoque); l.Add("refraccion=" + Refraccion); l.Add("grosor=" + Grosor); l.Add("brillo=" + Brillo); l.Add("arcoiris=" + Arcoiris); l.Add("tono=" + Tono); l.Add("fuerza=" + Fuerza); l.Add("aumento=" + Aumento); l.Add("calor=" + Calor); l.Add("noche=" + (Noche ? "si" : "no")); l.Add("nomolestar=" + (NoMolestar ? "si" : "no")); l.Add("rapidos=" + (Rapidos ? "si" : "no")); l.Add("barraarriba=" + (BarraArriba ? "si" : "no")); l.Add("avisosvidrio=" + (AvisosVidrio ? "si" : "no")); l.Add("indicador=" + (Indicador ? "si" : "no")); l.Add("bordes=" + (Bordes ? "si" : "no")); l.Add("recorte=" + (Recorte ? "si" : "no")); l.Add("panorama=" + (Panorama ? "si" : "no")); l.Add("genio=" + (Genio ? "si" : "no")); l.Add("apertura=" + (Apertura ? "si" : "no")); l.Add("redondas=" + (Redondas ? "si" : "no")); l.Add("ocultaravisos=" + (OcultarAvisos ? "si" : "no")); l.Add("alttab=" + (AltTab ? "si" : "no")); l.Add("altespacio=" + (AltEspacio ? "si" : "no")); l.Add("todas=" + (Todas ? "si" : "no")); l.Add("teclawin=" + (TeclaWin ? "si" : "no")); l.Add("uniformes=" + (Uniformes ? "si" : "no")); l.Add("icono=" + Icono); l.Add("ocultar=" + (Ocultar ? "si" : "no")); l.Add("sustituir=" + (Sustituir ? "si" : "no")); l.Add("reloj=" + (Reloj ? "si" : "no"));
            l.Add("portapapeles=" + (Portapapeles ? "si" : "no")); l.Add("vistazo=" + (Vistazo ? "si" : "no")); l.Add("insignias=" + (Insignias ? "si" : "no")); l.Add("escritorio=" + string.Join(",", Escritorio.ToArray())); l.Add("widgets=2"); l.Add("esquinas=" + (Esquinas ? "si" : "no")); l.Add("sinicono=" + string.Join(",", SinIcono.ToArray())); l.Add("sindock=" + string.Join(",", SinDock.ToArray())); l.Add("destellos=" + (Destellos ? "si" : "no")); l.Add("papelera=" + (Papelera ? "si" : "no")); l.Add("documentos=" + (Documentos ? "si" : "no")); l.Add("sonidos=" + Sonidos); if (PaseAntes != 0) l.Add("paseantes=" + PaseAntes); l.Add("idioma=" + Idioma); l.Add("citas=" + (Citas ? "si" : "no")); l.Add("versiones=" + (Versiones ? "si" : "no")); l.Add("solas=" + (Solas ? "si" : "no")); l.Add("version=" + Version); l.Add("mirado=" + Mirado.Ticks); l.Add("rincon=" + (Rincon ? "si" : "no")); l.Add("enviar=" + (Enviar ? "si" : "no")); l.Add("letra=" + (Letra ? "si" : "no")); l.Add("completo=" + (Completo ? "si" : "no")); l.Add("gemelos=" + (Gemelos ? "si" : "no"));
            foreach (KeyValuePair<string, string> s in Sitios) l.Add("sitio=" + s.Key + ";" + s.Value);
            if (Ciudad != "") l.Add("ciudad=" + Ciudad.Replace('|', ' ') + "|" + Lat.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + Lon.ToString(System.Globalization.CultureInfo.InvariantCulture));
            foreach (string a in Estante) l.Add("estante=" + a);
            foreach (string a in Ancladas) l.Add("ancla=" + a);
            try { Firme.Guardar(archivo, l.ToArray()); } catch (IOException x) { Firme.Escribir(x.ToString()); } catch (UnauthorizedAccessException x) { Firme.Escribir(x.ToString()); }
        }
    }
}
