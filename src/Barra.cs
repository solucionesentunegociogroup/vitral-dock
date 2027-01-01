using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DockPropio
{
    // Oculta la barra de tareas solo mientras el dock esta abierto. No cambia ningun ajuste guardado de Windows.
    static class Barra
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, ref Win.RECT r, uint f);
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint m, [In, Out] byte[] d);
        [DllImport("user32.dll")] static extern void keybd_event(byte v, byte s, uint f, IntPtr x);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr tras, string c, string t);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        // La del Explorador: la bandeja de vidrio tiene otra ventana con el mismo nombre.
        public static IntPtr Ventana
        {
            get
            {
                uint ex = 0, yo, p; IntPtr s = GetShellWindow(), h = IntPtr.Zero; if (s != IntPtr.Zero) Win.GetWindowThreadProcessId(s, out ex); yo = Yo;
                while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero) { Win.GetWindowThreadProcessId(h, out p); if (ex != 0 ? p == ex : p != yo) return h; } return IntPtr.Zero;
            }
        }
        public static readonly uint Yo = Mio(); static uint Mio() { using (Process q = Process.GetCurrentProcess()) return (uint)q.Id; } public static bool Visible { get { return Win.IsWindowVisible(Ventana); } }
        public static void Ver(bool si) { IntPtr h = Ventana; if (h != IntPtr.Zero && Win.IsWindowVisible(h) != si) ShowWindowAsync(h, si ? 8 : 0); } [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c); // Sin esperar: la barra es del Explorador, y si esta ocupado el dock se quedaba parado con el.
        public static Win.RECT Area() { Win.RECT r = new Win.RECT(); SystemParametersInfo(0x30, 0, ref r, 0); return r; }

        // Reserva oficial de espacio: el Explorador la libera solo si el programa desaparece.
        static IntPtr registrada; static int techo; static readonly Queue<Action> cola = new Queue<Action>(); static bool enello; static readonly ManualResetEvent hecho = new ManualResetEvent(true); /* Pedir sitio al Explorador puede tardar decimas: va en otro hilo, de uno en uno y en orden. */ public static void Luego(Action a) { lock (cola) { cola.Enqueue(a); hecho.Reset(); if (enello) return; enello = true; } Firme.Aparte(delegate { while (true) { Action q; lock (cola) { if (cola.Count == 0) { enello = false; hecho.Set(); return; } q = cola.Dequeue(); } try { q(); } catch (Exception) { } } }); } static void Acabar() { hecho.WaitOne(4000); }
        public static void Reservar(IntPtr h, Rectangle m, int arriba) { Luego(delegate { Reservar_(h, m, arriba); }); } static void Reservar_(IntPtr h, Rectangle m, int arriba)
        {
            if (arriba == techo && registrada == h) return;
            if (registrada != h) { Liberar_(); Pedir(0, h, m, arriba, m.Bottom); registrada = h; }
            byte[] d = Pedir(2, h, m, arriba, m.Bottom); int abajo = BitConverter.ToInt32(d, 36); // Se apoya sobre lo que reserva la barra original.
            Pedir(3, h, m, Math.Min(arriba, abajo), abajo); techo = arriba;
        }
        // Franja superior para la barra de vidrio.
        public static class Arriba
        {
            static readonly Dictionary<IntPtr, int> mias = new Dictionary<IntPtr, int>(); // Una franja por pantalla.
            public static void Pedir(IntPtr h, Rectangle m, int a) { Luego(delegate { Pedir_(h, m, a); }); } static void Pedir_(IntPtr h, Rectangle m, int a)
            {
                int alto; if (mias.TryGetValue(h, out alto)) { if (alto == a) return; } else Barra.Pedir(0, h, m, m.Top, m.Top + a, 1);
                byte[] d = Barra.Pedir(2, h, m, m.Top, m.Top + a, 1); int t = BitConverter.ToInt32(d, 28); Barra.Pedir(3, h, m, t, t + a, 1); mias[h] = a;
            }
            public static void Soltar(IntPtr h) { Luego(delegate { Fuera(h); }); Acabar(); } static void Fuera(IntPtr h) { if (mias.Remove(h)) Barra.Pedir(1, h, Rectangle.Empty, 0, 0); }
            public static void Soltar() { Luego(delegate { foreach (IntPtr h in new List<IntPtr>(mias.Keys)) Fuera(h); }); }
            public static void Olvidar() { Luego(mias.Clear); }
        }
        // Franja de abajo para el dock de cada pantalla secundaria. Con alto 0 solo se apunta.
        public static class Abajo
        {
            static readonly List<IntPtr> mias = new List<IntPtr>();
            public static void Pedir(IntPtr h, Rectangle m, int nada, int a) { Luego(delegate { Pedir_(h, m, a); }); } static void Pedir_(IntPtr h, Rectangle m, int a) { if (!mias.Contains(h)) { Barra.Pedir(0, h, m, m.Bottom - a, m.Bottom); mias.Add(h); } if (a <= 0) return; byte[] d = Barra.Pedir(2, h, m, m.Bottom - a, m.Bottom); int abajo = BitConverter.ToInt32(d, 36); Barra.Pedir(3, h, m, Math.Min(m.Bottom - a, abajo), abajo); }
            public static void Soltar(IntPtr h) { Luego(delegate { Fuera(h); }); Acabar(); } static void Fuera(IntPtr h) { if (mias.Remove(h)) Barra.Pedir(1, h, Rectangle.Empty, 0, 0); }
            public static void Soltar() { Luego(delegate { foreach (IntPtr h in mias.ToArray()) Fuera(h); }); }
        }
        // Las barras de tareas de las demas pantallas.
        public static bool Otras_ = true;
        public static void VerOtras(bool si) { Otras_ = si; for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero; ) if (Win.IsWindowVisible(h) != si) ShowWindowAsync(h, si ? 8 : 0); }
        public static void Liberar() { Luego(Liberar_); } static void Liberar_() { if (registrada != IntPtr.Zero) Pedir(1, registrada, Rectangle.Empty, 0, 0); registrada = IntPtr.Zero; techo = 0; }
        public static void Olvidar() { Luego(delegate { registrada = IntPtr.Zero; techo = 0; }); }
        static byte[] Pedir(uint orden, IntPtr h, Rectangle m, int arriba, int abajo, int borde = 3)
        {
            byte[] d = new byte[48]; BitConverter.GetBytes(48).CopyTo(d, 0); BitConverter.GetBytes((long)h).CopyTo(d, 8);
            BitConverter.GetBytes(0x8000 + 77).CopyTo(d, 16); BitConverter.GetBytes(borde).CopyTo(d, 20);
            BitConverter.GetBytes(m.Left).CopyTo(d, 24); BitConverter.GetBytes(arriba).CopyTo(d, 28); BitConverter.GetBytes(m.Right).CopyTo(d, 32); BitConverter.GetBytes(abajo).CopyTo(d, 36);
            SHAppBarMessage(orden, d); return d;
        }
        public static void Devolver() { Arriba.Soltar(); Abajo.Soltar(); Liberar(); Acabar(); Ver(true); VerOtras(true); }
        // Proceso minimo que espera al dock y devuelve la barra aunque este falle o lo cierren a la fuerza.
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int a, bool h, int p);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out uint c);
        // levantar: si el dock se cae por un fallo o deja de responder, lo vuelve a abrir. Si lo cerro la persona, no.
        public static void Vigilar(int pid, bool levantar, IntPtr ventana)
        {
            Memoria.Soltar(); uint c = 0; IntPtr h = OpenProcess(0x101001, false, pid); if (h != IntPtr.Zero) { int calla = 0; while (WaitForSingleObject(h, levantar && ventana != IntPtr.Zero ? calla > 0 ? 1000u : 5000u : 0xFFFFFFFF) == 258) { calla = Firme.Responde(ventana) ? 0 : calla + 1; if (calla >= 4) { Firme.Cortar(h); WaitForSingleObject(h, 5000); break; } } GetExitCodeProcess(h, out c); }
            Acople.Reponer(); Encoge.Reponer(); Naciente.Reponer(); Devolver(); if (levantar && Firme.FueFallo(c)) Firme.Levantar();
        }
        public static void Teclas(params byte[] t)
        {
            foreach (byte k in t) keybd_event(k, 0, 0, TeclaWin.Marca);
            for (int i = t.Length - 1; i >= 0; i--) keybd_event(t[i], 0, 2, TeclaWin.Marca);
        }
    }

    unsafe static class Sonido
    {
        // El valor decimal viaja por otro registro, asi que esta llamada necesita su propia firma.
        delegate int PonerNivel(IntPtr o, float v, IntPtr contexto);
        public static bool Poner(int v) { bool m; return Usar(v, -1, out m) >= 0; }
        public static void Callar(bool si) { bool m; Usar(-1, si ? 1 : 0, out m); }
        // Devuelve el volumen de 0 a 100, o -1 si no hay salida de audio.
        public static int Leer(out bool mudo) { return Usar(-1, -1, out mudo); }
        static int Usar(int nivel, int callar, out bool mudo)
        {
            mudo = false; IntPtr en = IntPtr.Zero, dis = IntPtr.Zero, vol = IntPtr.Zero, x;
            try
            {
                object o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
                IntPtr u = Marshal.GetIUnknownForObject(o); en = Com.Como(u, "A95664D2-9614-4F35-A746-DE8DB63617E6"); Marshal.Release(u); Marshal.ReleaseComObject(o);
                if (Com.L(en, 4, 0, 1, (long)&x) < 0) return -1; dis = x;
                Guid g = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
                if (Com.L(dis, 3, (long)&g, 23, 0, (long)&x) < 0) return -1; vol = x;
                if (nivel >= 0) Com.Ok(((PonerNivel)Marshal.GetDelegateForFunctionPointer((*(IntPtr**)vol)[7], typeof(PonerNivel)))(vol, nivel / 100f, IntPtr.Zero));
                if (callar >= 0) Com.Ok(Com.L(vol, 14, callar, 0));
                float f = 0; int m = 0; Com.L(vol, 9, (long)&f); Com.L(vol, 15, (long)&m); mudo = m != 0;
                return (int)Math.Round(f * 100);
            }
            catch (COMException) { return -1; }
            finally { Com.Soltar(ref vol); Com.Soltar(ref dis); Com.Soltar(ref en); }
        }
    }

    sealed partial class Dock
    {
        readonly List<App> estado = new List<App>();
        readonly System.Windows.Forms.Timer sistema = new System.Windows.Forms.Timer(), asomo = new System.Windows.Forms.Timer();
        App volumen, red, ocultos, reloj, bateria; bool asomada; DateTime asomadaDesde; int volVisto = -2; string redVista = "", batVista = "";
        double estadoW; readonly Muelle bulto = new Muelle(0, 260, 33);
        const byte WIN = 0x5B;

        static App Fijo(string n, Action f) { App a = new App(); a.Nombre = n; a.Ruta = ""; a.Anclada = true; a.Accion = f; a.Aparece.Fijar(1); return a; }

        void PrepararBarra()
        {
            ocultos = Fijo("Bandeja", delegate { if (ConBarra) PulsaArriba("bandeja", 0); else if (bandejero.Viva) AbrirHoja(bandeja, ocultos); else Asomar(); }); red = Fijo("Red", delegate { AbrirCentro(red); });
            volumen = Fijo("Volumen", delegate { AbrirCentro(volumen); }); bateria = Fijo("Batería", delegate { AbrirCentro(bateria); });
            reloj = Fijo("Notificaciones y calendario", delegate { if (ConBarra) PulsaArriba("hora", 0); else AbrirHoja(avisos, reloj); });
            ocultos.Icono = Simbolo("\uE70E"); ocultos.Ancho = 26;
            App ini = Fijo("Inicio", AbrirMenu), bus = Fijo("Buscar", AbrirBuscar);
            ini.Tono = bus.Tono = new[] { .30f, .82f, .82f }; ini.Aparece.Fijar(0); bus.Aparece.Fijar(0); fijos[0] = ini; fijos[1] = bus; IconosFijos();
            sistema.Interval = 3000; sistema.Tick += delegate { Sistema(); }; asomo.Interval = 250; asomo.Tick += delegate { Asomando(); };
            entrada.MouseWheel += delegate(object s, MouseEventArgs e) { if (aj.Sustituir) Rueda(e.Delta); };
            entrada.AlParpadear = Parpadea; entrada.AlRenacer = delegate { if (bandejero != null && bandejero.Propio) return; if (aj.Sustituir) { Barra.Olvidar(); Sustituir(); } if (superior != null) { Barra.Arriba.Olvidar(); CambiarSuperior(); } };
            entrada.Escuchar();
        }
        readonly App[] fijos = new App[2];
        Point SuIcono(Contenido c)
        {
            App a = c == menuApps ? fijos[0] : null; if (a == null || !apps.Contains(a)) return Point.Empty;
            return desdeG != null ? desdeG.CentroDe(a) : new Point(zona.X + (int)Math.Round(a.Centro), (int)(Base - AltoDock / 2));
        }

        // ---------- Paneles de vidrio ----------
        Hoja hoja; MenuApps menuApps; Centro centroControl;
        bool HojaAbierta { get { return hoja != null && hoja.Abierta; } }
        void PrepararHojas(string dir)
        {
            hoja = new Hoja(g, escala, animar, Simulado, delegate { return Estilo.De(aj); }, Empujar); hoja.ZonaH = 740; hoja.DeDonde = delegate { return new Point(sobre ? raton.X : zona.X + (int)(izquierda + ancho / 2), (int)(Base - AltoDock / 2)); }; hoja.SuIcono = SuIcono; hoja.AlSacar = Llevar; hoja.AlSoltar = Dejar;
            hoja.AlCerrar = delegate { PedirDescanso(); aj.Guardar(); if (superior != null) superior.Despertar(); foreach (Superior s in otras) s.Despertar(); sistema.Interval = 3000; if (aj.Ocultar) { lento.Stop(); lento.Start(); } };
            menuApps = new MenuApps(g, escala, entrada, dir, AnclarDesdeMenu); menuApps.Ajustes = AbrirAjustes; menuApps.Herramientas = delegate { return aj.Herramientas; }; menuApps.Llevar = Traer; menuApps.AlLanzar = delegate(Programita p) { if (!p.Papel) Arranca(@"shell:AppsFolder\" + p.Id, p.Ruta, p.Id, p.Nombre); };
            Func<Programita, App> suya = delegate(Programita p) { return apps.Find(delegate(App a) { return a.Accion == null && a.Dentro == null && a.Grupo == null && !a.Saliendo && Coincide(a, p.Ruta, p.Id); }); };
            menuApps.EnDock = delegate(Programita p) { return suya(p) != null; }; menuApps.VentanaDe = delegate(Programita p) { App a = suya(p); return a == null || a.Ventanas.Count == 0 ? IntPtr.Zero : a.Ventanas[0]; };
            menuApps.Pedir = delegate(string t, Action<string> vale) { Flotar(new Escribir(escala, t, "Nombre", "", delegate(string n) { vale(n); AbrirMenu(); })); };
            menuApps.BuscarTodo = delegate(string s) { AbrirBuscar(); foreach (char c in s) busca.Letra(c); };
            centroControl = new Centro(escala, entrada, delegate { return MonitorDe; }, Sistema);
            centroControl.LeerLuz(); centroControl.Recortar = delegate { if (aj.Recorte) Recortar(); else Barra.Teclas(0x5B, 0x10, 0x53); };
            centroControl.Proyectar = delegate { if (aj.Recorte) Proyectar(); else Barra.Teclas(0x5B, 0x50); };
            System.Windows.Forms.Timer luego = new System.Windows.Forms.Timer(); luego.Interval = 2500; luego.Tick += delegate { luego.Dispose(); menuApps.Cargar(); }; luego.Start(); PrepararVarios(); Memoria.Hito("ajustes y lo demas"); PrepararTecla(); Memoria.Hito("teclas"); PrepararSuperior(); Memoria.Hito("barra de arriba"); PrepararWidgets(); Memoria.Hito("widgets"); ArmarGemelos(); if (Simulado) Pase.Ficticio = true; Pase.Devolver(aj);
        }
        // A pantalla completa la tecla hace lo de siempre, para no estorbar en los juegos.
        void PrepararTecla() { TeclaWin.Escuchar(delegate(int q) { return (q == 0 ? aj.TeclaWin : q == 1 ? aj.AltTab : q == 3 ? aj.Indicador : q == 4 ? aj.Recorte : q == 5 ? aj.Rapidos : q == 6 ? aj.Panorama : q == 7 ? aj.Portapapeles : q == 8 ? aj.Vistazo : aj.AltEspacio) && !completa && !cerrando; }, delegate(int q) { try { entrada.BeginInvoke((Action)delegate { if (q == 0) AbrirMenu(); else if (q == 20) Recortar(); else if (q == 21) Proyectar(); else if (q == 22) AbrirCentro(red); else if (q == 23) reloj.Accion(); else if (q == 24) VerTodas(); else if (q == 25) AbrirPorta(); else if (q == 26 || q == 27) Mirar(q); else if (q >= 10) Nivel(q); else if (q == 5) AbrirBuscar(); else Tabular(q); }); } catch (InvalidOperationException) { } }); }
        void AbrirMenu() { menuApps.Tope = (desdeG != null ? desdeG.Techo - desdeG.Monitor.Top - 40 * escala : Suelo - Techo_) - 32 * escala; Flotar(menuApps); }
        // Panel suelto, centrado en el hueco que dejan la barra superior y el dock.
        double Techo_ { get { return monitor.Top + (BarraVisible ? superior.Alto : 0); } }
        double Suelo { get { return aj.Ocultar ? monitor.Bottom : Base - AltoDock; } }
        void Flotar(Contenido c) { CerrarPanel(); CerrarGlobo(); if (desdeG != null) { double hueco = desdeG.Techo - desdeG.Monitor.Top; hoja.Abrir(c, desdeG.Monitor.X + desdeG.Monitor.Width / 2, desdeG.Monitor.Top + Math.Max(40 * escala, (hueco - c.Alto) / 2), desdeG.Monitor, true); return; } hoja.Abrir(c, monitor.X + monitor.Width / 2, Techo_ + (Suelo - Techo_ - c.Alto) / 2, monitor, true); }
        void AbrirCentro(App desde) { if (ConBarra) { PulsaArriba("control", 0); return; } sistema.Interval = 700; AbrirHoja(centroControl, desde); }
        void AbrirHoja(Contenido c, App desde) { CerrarPanel(); if (desdeG != null) { hoja.Abrir(c, desdeG.X, desdeG.Techo, desdeG.Monitor); return; } hoja.Abrir(c, zona.X + (apps.Contains(desde) || estado.Contains(desde) ? desde.Centro : izquierda + ancho / 2), Base - AltoDock - 26 * escala, monitor); Mostrar(); }
        // Si la aplicacion tiene acceso directo en Inicio se copia ese, que conserva sus opciones de arranque.
        void AnclarDesdeMenu(Programita p) { Anclar(RutaDeMenu(p), p.Nombre, null); }
        static string RutaDeMenu(Programita p)
        {
            foreach (Environment.SpecialFolder s in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
                try { foreach (string f in System.IO.Directory.GetFiles(Environment.GetFolderPath(s), "*.lnk", System.IO.SearchOption.AllDirectories)) if (Igual(System.IO.Path.GetFileNameWithoutExtension(f), p.Nombre)) return f; }
                catch (UnauthorizedAccessException) { }
            return @"shell:AppsFolder\" + p.Id;
        }
        public IntPtr MonitorDe { get { return Win.MonitorFromPoint(new Point(monitor.X + 5, monitor.Y + 5), 1); } }
        public Hoja HojaDe { get { return hoja; } }
        public MenuApps MenuDe { get { return menuApps; } }
        public Centro CentroDe_ { get { return centroControl; } }

        // Aplica o retira la sustitucion segun el ajuste.
        // Inicio y Buscar se pueden quitar del dock y volver a poner desde Ajustes.
        static readonly string[] NombreFijo = { "inicio", "buscar" };
        void PonerFijos()
        {
            for (int i = 0; i < 2; i++)
            {
                App f = fijos[i]; bool quiere = aj.Sustituir && !aj.SinDock.Contains(NombreFijo[i]), esta = apps.Contains(f);
                if (quiere && esta && f.Saliendo) Quedarse(f); else if (quiere && !esta) { f.Corre.Fijar(0); f.Aparece.Fijar(0); apps.Insert(i == 1 && apps.Contains(fijos[0]) ? 1 : 0, f); } else if (!quiere && esta) { if (animar && !cerrando) Irse(f); else apps.Remove(f); }
            }
        }
        public void CambiarFijo(string id) { if (!aj.SinDock.Remove(id)) aj.SinDock.Add(id); aj.Guardar(); PonerFijos(); Recolocar(); Despertar(); DespertarGemelos(); }
        public int Primeros { get { return (apps.Contains(fijos[0]) ? 1 : 0) + (apps.Contains(fijos[1]) ? 1 : 0); } } bool EsFijo(App a) { return a != null && (a == fijos[0] || a == fijos[1] || a == papelera || a == cesta); }
        // De la cesta de archivos solo se olvida la lista: los archivos siguen en su sitio.
        void QuitarFijo(App a)
        {
            if (a == papelera) { aj.Papelera = false; aj.Guardar(); PonerPapelera(); } else if (a == cesta) foreach (string r in estante.Rutas.ToArray()) estante.Quitar(r); else CambiarFijo(NombreFijo[a == fijos[0] ? 0 : 1]);
        }
        // Pedir o soltar sitio hace que Windows recoloque el escritorio y se salte cuadros: se deja para cuando nada se mueve.
        public static bool BarraYa; bool soltando; DateTime barraDesde; readonly System.Windows.Forms.Timer barraLuego = new System.Windows.Forms.Timer { Interval = 60 }; bool barraLista;
        void BarraLuego()
        {
            if (!aj.Sustituir) soltando = true; if (BarraYa || !animar || !nacido) { barraLuego.Stop(); AcomodarBarra(); return; }
            if (!barraLista) { barraLista = true; barraLuego.Tick += delegate { if (Moviendose && (DateTime.UtcNow - barraDesde).TotalMilliseconds < 1500) return; barraLuego.Stop(); AcomodarBarra(); }; }
            barraDesde = DateTime.UtcNow; barraLuego.Stop(); barraLuego.Start();
        }
        void AcomodarBarra()
        {
            if (cerrando) return; if (aj.Sustituir) { soltando = false; Barra.Ver(asomada); Reservar(); return; }
            Barra.Liberar(); Barra.Luego(delegate { AlVolver(delegate { if (cerrando || aj.Sustituir) return; soltando = false; Recolocar(); Entradas(); Despertar(); }); }); Barra.Ver(true);
        }
        void Sustituir()
        {
            PonerFijos();
            if (aj.Sustituir)
            {

                Vigilante();

                BarraLuego(); ArmarEstado(); volVisto = -2; Sistema(); sistema.Start();
            }
            else { if (!ConBarra) sistema.Stop(); BarraLuego(); ArmarEstado(); }
        }
        static readonly bool HayBateria = (SystemInformation.PowerStatus.BatteryChargeStatus & (BatteryChargeStatus.NoSystemBattery | BatteryChargeStatus.Unknown)) == 0;
        void ArmarEstado()
        {
            List<App> l = new List<App>(); if (aj.Sustituir || ConBarra) { if (!aj.Oculta("flecha")) l.Add(ocultos); if (HayBateria && !aj.Oculta("bateria")) l.Add(bateria); if (!aj.Oculta("red")) l.Add(red); if (!aj.Oculta("volumen")) l.Add(volumen); }
            estado.Clear(); if (superior != null) superior.Estado = l; foreach (Superior s in otras) s.Estado = l; if (ConBarra) { volVisto = -2; Sistema(); sistema.Start(); return; }
            if (aj.Sustituir) estado.AddRange(l); if (aj.Reloj) estado.Add(reloj);
        }
        bool vigilante;
        void Vigilante() { if (vigilante) return; vigilante = true; using (Process yo = Process.GetCurrentProcess()) Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--vigilar " + yo.Id + (Simulado ? "" : " levantar " + entrada.Handle)) { UseShellExecute = false }).Dispose(); }
        // Las ventanas maximizadas terminan justo encima del dock.
        void Reservar()
        {
            if (aj.Ocultar) Barra.Liberar(); else Barra.Reservar(entrada.Handle, monitor, (int)(monitor.Bottom - AltoDock - 18 * escala));
        }
        void Asomar()
        {
            CerrarPanel(); asomada = true; asomadaDesde = DateTime.UtcNow; Barra.Ver(true); sobre = false; encima.Meta = 0; Mostrar(); asomo.Start();
        }
        void Asomando()
        {
            Win.RECT r; Win.GetWindowRect(Barra.Ventana, out r); string c = Win.Clase(Win.GetForegroundWindow());
            bool enUso = (!Simulado && Cursor.Position.Y >= r.T - 4) || c == "Shell_TrayWnd" || c == "TopLevelWindowForOverflowXamlIsland" || c == "XamlExplorerHostIslandWindow" || c == "#32768" || c.StartsWith("Windows.UI");
            if (enUso && (DateTime.UtcNow - asomadaDesde).TotalSeconds < 60) return;
            if ((DateTime.UtcNow - asomadaDesde).TotalSeconds < 3) return;
            asomo.Stop(); asomada = false; if (aj.Sustituir) Barra.Ver(false); Mostrar();
        }
        bool visto; // Mirar la red tarda: a media animacion se deja para la siguiente vuelta.
        void Sistema()
        {
            if (visto && Moviendose) return;
            // La primera vez hace falta ya; despues la red se mira en otro hilo, para no parar el dibujo.
            if (!visto) { visto = true; bool m_; int v_ = Sonido.Leer(out m_); Sistema(Red(), v_, m_); return; }
            if (mirandoRed) return; mirandoRed = true; int era = volVisto;
            Firme.Aparte(delegate { string t = redVista; bool mudo = false; int v = -1; try { t = RedLigera(t); } catch (Exception) { } try { v = Sonido.Leer(out mudo); } catch (Exception) { } try { entrada.BeginInvoke((Action)delegate { mirandoRed = false; if (cerrando) return; if (era != volVisto && volVisto != -2) v = -9; Sistema(t, v, mudo); }); /* -9: el volumen cambio mientras se miraba y lo leido ya no vale. */ } catch (InvalidOperationException) { } });
        }
        bool mirandoRed;
        // Preguntar por todas las redes cada tres segundos gastaba mas que todo lo demas de aqui. Windows avisa cuando cambian: se pregunta durante los quince segundos siguientes y, por si acaso, cada medio minuto.
        static bool oyeRed; static volatile int redAviso, redLeida;
        static string RedLigera(string era)
        {
            int n = Environment.TickCount; if (!oyeRed) { oyeRed = true; redAviso = n; NetworkChange.NetworkAddressChanged += delegate { redAviso = Environment.TickCount; }; }
            if (era != "" && unchecked(n - redAviso) > 15000 && unchecked(n - redLeida) < 30000) return era; redLeida = n; return Red();
        }
        static string Red()
        {

            string t = "sin"; foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
                if (n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0) { if (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) { t = "wifi"; break; } if (n.NetworkInterfaceType == NetworkInterfaceType.Ethernet) t = "cable"; else if (t == "sin") t = "otra"; }
            return t;
        }
        void Sistema(string t, int v, bool mudo)
        {
            bool cambio = v != -9 && VerVolumen(v, mudo); if (t != redVista) { redVista = t; Cambiar(red, t == "wifi" ? "\uE701" : t == "sin" ? "\uEB55" : "\uE839", t == "wifi" ? "Wi-Fi conectado" : t == "sin" ? "Sin conexión" : "Red conectada"); cambio = true; }
            if (HayBateria)
            {
                PowerStatus p = SystemInformation.PowerStatus; int b = (int)Math.Round(p.BatteryLifePercent * 100); bool carga = p.PowerLineStatus == PowerLineStatus.Online; string k = b + (carga ? "+" : "");
                if (k != batVista) { batVista = k; Cambiar(bateria, char.ConvertFromUtf32((carga ? 0xE85A : 0xE850) + Math.Min(9, b / 10)), "Batería: " + b + " %" + (carga ? ", cargando" : "")); cambio = true; }
            }
            if (cambio) { Despertar(); Arribas(); }
            if (HojaAbierta && hoja.Actual == centroControl) centroControl.Actualizar();
        }
        bool VerVolumen() { bool m; int v = Sonido.Leer(out m); return VerVolumen(v, m); } bool VerVolumen(int v, bool mudo)
        {
            int clave = mudo ? -10 - v : v; if (clave == volVisto) return false;
            volVisto = clave; Cambiar(volumen, mudo || v <= 0 ? "\uE74F" : v < 34 ? "\uE993" : v < 67 ? "\uE994" : "\uE995", v < 0 ? "Sin audio" : mudo ? "Volumen: silenciado" : "Volumen: " + v + " %"); return true;
        }
        void Cambiar(App a, string simbolo, string nombre) { Grafico.Soltar(ref a.Icono); a.Icono = Simbolo(simbolo); a.Nombre = nombre; a.Ancho = 30; }

        void Parpadea(IntPtr h)
        {
            foreach (App a in apps) if (a.Ventanas.Contains(h) && h != Win.GetForegroundWindow()) { if (!a.Aviso) Impulso(a); a.Aviso = true; Despertar(); return; }
        }

        Textura Simbolo(string s)
        {
            int n = (int)(20 * escala); using (Bitmap b = new Bitmap(n, n, PixelFormat.Format32bppPArgb))
            {
                using (Graphics gr = Graphics.FromImage(b)) using (Font f = new Font(Letra.Simbolos, (float)(16 * escala), GraphicsUnit.Pixel)) { float l = (float)(17.5 * escala); Signos.Pintar(gr, s, f, new RectangleF((n - l) / 2, (n - l) / 2, l, l)); }
                return g.DesdeImagen(b);
            }
        }
        void IconosFijos() { Grafico.Soltar(ref fijos[0].Icono); Grafico.Soltar(ref fijos[1].Icono); fijos[0].Icono = Dibujo(false); fijos[1].Icono = Dibujo(true); }
        // Iconos propios: un vitral para Inicio y una lente para Buscar.
        Textura Dibujo(bool lupa)
        {
            using (Bitmap b = lupa ? Placa.Lupa() : Placa.Inicio()) return g.DesdeImagen(b);
        }
        void MedirEstado() { estadoW = 0; foreach (App a in estado) estadoW += a == reloj ? relojW : a.Ancho * escala; if (estado.Count > 0) estadoW += 10 * escala; }
        void PintarEstado(double op, double suelo, App senalada)
        {
            double centro = suelo - AltoDock / 2, x = izquierda + ancho - 12 * escala - estadoW;
            g.Pieza(hora, x, centro - Icono * .3, 2 * escala, Icono * .6, 2, .28 * op, 1); x += 8 * escala;
            foreach (App a in estado)
            {
                double w = a == reloj ? relojW : a.Ancho * escala; a.Centro = x + w / 2; a.Lado = w - 12 * escala; x += w;
                if (a == senalada) g.Pieza(hora, a.Centro - w / 2 + 1, centro - 21 * escala, w - 2, 42 * escala, 2, a == pulsada ? .24 : .13, 11 * escala);
                if (a == reloj) continue;
                double l = 20 * escala; g.Pieza(a.Icono, Math.Round(a.Centro - l / 2), Math.Round(centro - l / 2), l, l, 3, op, 1);
            }
        }

        const string Clave = "VitralDock"; volatile int inicia = -1, tocado; // Se consulta al abrir Ajustes, aparte: preguntar a Windows tarda varios cuadros. Mientras contesta vale lo ultimo que dijo.
        void MirarInicio()
        {
            int antes = tocado; Firme.Aparte(delegate
            {
                int v = Vitral.Inicio.De(Clave) != "" ? 1 : 0; if (antes != tocado || v == inicia) return; inicia = v;
                try { entrada.BeginInvoke((Action)delegate { if (HojaAbierta) hoja.Despertar(); }); } catch (InvalidOperationException) { }
            });
        }
        bool ConWindows
        {
            get { if (inicia < 0) inicia = Vitral.Inicio.De(Clave) != "" ? 1 : 0; return inicia == 1; }
            set { tocado++; if (value) Vitral.Inicio.Poner(Clave, Application.ExecutablePath); else Vitral.Inicio.Quitar(Clave); inicia = -1; }
        }
        // Quien ya se abria con Windows por la lista habitual pasa a la tarea, que sale antes.
        void MejorarInicio()
        {
            bool prueba = Simulado; int antes = tocado; Firme.Aparte(delegate
            {
                string de = Vitral.Inicio.De(Clave); if (antes == tocado) inicia = de != "" ? 1 : 0;
                if (!prueba && antes == tocado && string.Equals(de, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) && !Vitral.Inicio.EsTarea(Clave)) Vitral.Inicio.Poner(Clave, Application.ExecutablePath);
            });
        }
        public string Barras() { Win.RECT a = Barra.Area(); return "barra visible " + Barra.Visible + ", zona libre hasta " + a.B + ", al frente " + Win.Clase(Win.GetForegroundWindow()); }
        List<App> TodoEstado { get { List<App> l = new List<App>(ConBarra ? superior.Estado : estado); if (ConBarra && aj.Reloj) l.Add(reloj); return l; } }
        public void Pulsa(string n) { foreach (App a in TodoEstado) if (a.Nombre.StartsWith(n)) { a.Accion(); return; } foreach (App a in fijos) if (a.Nombre == n) { a.Accion(); return; } apps[Buscar(n)].Accion(); }
        public string Estados() { List<string> l = new List<string>(); foreach (App a in TodoEstado) l.Add(a.Nombre); return (ConBarra ? "arriba: " : "en el dock: ") + string.Join(", ", l.ToArray()); }
        public Point SitioEstado(int i) { if (i >= estado.Count) return new Point(zona.X + zona.Width / 2, (int)(Base - AltoDock / 2)); return new Point((int)estado[i].Centro + zona.X, (int)(Base - AltoDock / 2)); }
    }
}
