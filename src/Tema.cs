using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DockPropio
{
    // Tema oscuro, claro o el que tenga Windows en ese momento. El cambio de tinta esta en Grafico.Pieza.
    sealed partial class Dock
    {
        const string Personal = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        static int falso = -1; // En las pruebas hace de Windows: 0 oscuro, 1 claro. Con -1 se usa el de verdad.
        static bool WindowsClaro { get { if (falso >= 0) return falso == 1; object o = Registry.GetValue(Personal, "AppsUseLightTheme", 1); return o is int && (int)o != 0; } }
        public static void FingirWindows(bool claro) { falso = claro ? 1 : 0; }
        public bool TocaClaro { get { return aj.Tema == "claro" || aj.Tema == "auto" && WindowsClaro; } }
        public static bool EsClaroWindows { get { return WindowsClaro; } }
        bool sabido; // Lo ultimo que se supo de Windows: solo se le sigue cuando cambia de verdad, no con cualquier otro aviso suyo.
        UserPreferenceChangedEventHandler alTema;
        void SystemEvents_Tema()
        {
            sabido = WindowsClaro; alTema = delegate { if (entrada.IsHandleCreated) entrada.BeginInvoke((Action)SeguirWindows); };
            SystemEvents.UserPreferenceChanged += alTema; Application.ApplicationExit += delegate { SystemEvents.UserPreferenceChanged -= alTema; };
        }
        public void SeguirWindows()
        {
            bool w = WindowsClaro, nuevo = w != sabido; sabido = w;
            if (nuevo && aj.Tema != "auto" && w != (aj.Tema == "claro")) { aj.Tema = w ? "claro" : "oscuro"; aj.Guardar(); Tenir(); }
            else if (aj.Tema == "auto" && w != Grafico.Claro) Tenir();
        }
        public void PonerTema(string t) { if (aj.Tema != t) { aj.Tema = t; aj.Guardar(); } Tenir(); LlevarWindows(); }
        // Pone Windows y sus aplicaciones igual que el dock. El aviso a las demas ventanas va aparte: alguna puede tardar en contestar.
        void LlevarWindows()
        {
            if (aj.Tema == "auto") return; bool claro = aj.Tema == "claro";
            if (falso >= 0) { falso = claro ? 1 : 0; sabido = claro; return; }
            object a = Registry.GetValue(Personal, "AppsUseLightTheme", 1), b = Registry.GetValue(Personal, "SystemUsesLightTheme", 1); int v = claro ? 1 : 0; sabido = claro; if (a is int && (int)a == v && b is int && (int)b == v) return;
            try { Registry.SetValue(Personal, "AppsUseLightTheme", v, RegistryValueKind.DWord); Registry.SetValue(Personal, "SystemUsesLightTheme", v, RegistryValueKind.DWord); } catch (Exception) { sabido = WindowsClaro; return; }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate { IntPtr q; AvisarTodas((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 300, out q); });
        }
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] static extern IntPtr AvisarTodas(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);
        void Tenir() { Grafico.Virar(TocaClaro, animar); Despertar(); DespertarGemelos(); Arribas(); hoja.Despertar(); globo.Despertar(); indica.Despertar(); mandos.Despertar(); }
        public void AbrirApps() { AbrirMenu(); }
    }

    static partial class Programa
    {
        // El tema del dock y el de Windows van juntos. Con VITRAL_DEVERDAD=si cambia el de verdad, lo mide y lo deja como estaba; si no, un Windows fingido.
        static void PruebaConWindows(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Ajustes aj = d.AjustesDe; Hoja h = d.HojaDe; bool real = Environment.GetEnvironmentVariable("VITRAL_DEVERDAD") == "si", era = Dock.EsClaroWindows; Action<bool, string> di = delegate(bool b, string n) { log.AppendLine((b ? "Bien" : "MAL") + ", " + n); }; Func<bool, bool> todo = delegate(bool c) { return Grafico.Claro == c && Dock.EsClaroWindows == c; };
            System.Diagnostics.Stopwatch r = new System.Diagnostics.Stopwatch(); List<double> v = new List<double>(); Action<string> cuenta = delegate(string n) { h.AlMedir = null; double peor = 0; int tarde = 0; for (int i = 1; i < v.Count; i++) { double q = v[i] - v[i - 1]; peor = Math.Max(peor, q); if (q > 12) { tarde++; n += " [" + v[i - 1].ToString("0") + "+" + q.ToString("0") + "]"; } } log.AppendLine(n + ": " + v.Count + " cuadros, tarde " + tarde + ", el peor " + peor.ToString("0.0") + " ms"); };
            Action mide = delegate { v.Clear(); r.Restart(); h.AlMedir = delegate { if (r.ElapsedMilliseconds < 900) v.Add(r.Elapsed.TotalMilliseconds); }; };
            if (real)
            {
                string[] otro = { era ? "oscuro" : "claro", era ? "claro" : "oscuro" }; en(5000, delegate { d.PulsaArriba("control", 0); });
                en(1600, delegate { mide(); Grafico.Virar(!era, true); h.Despertar(); }); en(1400, delegate { cuenta("Solo el dock"); Grafico.Virar(era, true); h.Despertar(); });
                en(1400, delegate { mide(); d.PonerTema(otro[0]); }); en(1500, delegate { cuenta("Con Windows, de ida"); di(todo(!era), "el dock y Windows cambian juntos"); mide(); d.PonerTema(otro[1]); }); en(1500, delegate { cuenta("Con Windows, de vuelta"); di(todo(era), "y vuelven juntos"); });
            }
            else
            {
                en(5000, delegate { Dock.FingirWindows(false); aj.Tema = "oscuro"; d.SeguirWindows(); d.PonerTema("claro"); di(todo(true), "claro en el dock: Windows también"); d.PonerTema("oscuro"); di(todo(false), "oscuro en el dock: Windows también"); });
                en(900, delegate { Dock.FingirWindows(true); d.SeguirWindows(); di(todo(true) && aj.Tema == "claro", "claro en Windows: el dock también"); Dock.FingirWindows(false); d.SeguirWindows(); di(todo(false) && aj.Tema == "oscuro", "oscuro en Windows: el dock también"); });
                en(900, delegate { d.PonerTema("claro"); Dock.FingirWindows(true); d.SeguirWindows(); d.SeguirWindows(); di(todo(true) && aj.Tema == "claro", "otro aviso de Windows no cambia nada"); });
                en(900, delegate { d.PonerTema("auto"); di(todo(true), "automático: el dock se pone como Windows"); Dock.FingirWindows(false); d.SeguirWindows(); di(todo(false) && aj.Tema == "auto", "automático: lo sigue y sigue siendo automático"); });
                en(900, delegate { d.PonerTema("oscuro"); d.PreferenciasDe.Ir("tema-claro"); d.AbrirAjustes(); }); en(1300, delegate { h.Mover(h.Sitio("tema-claro")); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); }); en(800, delegate { di(todo(true), "elegirlo en Ajustes cambia los dos"); di(new Ajustes(AppDomain.CurrentDomain.BaseDirectory).Tema == "claro", "y queda guardado"); h.Cerrar(); d.PulsaArriba("control", 0); });
                en(1300, delegate { h.Mover(h.Sitio("tema")); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); }); en(800, delegate { di(todo(false), "el botón del centro de control cambia los dos"); });
            }
            en(600, delegate { h.Cerrar(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // Fotos de cada panel con el tema claro. No ensena los avisos de la persona.
        static void PruebaTema(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; d.AvisosDe.Solo = "Prueba Vitral"; Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); }; Action<string> clic = delegate(string id) { h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); };
            Func<string, string> como = delegate(string n) { return n + ": claro " + Grafico.Claro + ", guardado " + new Ajustes(AppDomain.CurrentDomain.BaseDirectory).Tema; };
            en(5000, delegate { log.AppendLine(como("Al empezar")); d.PreferenciasDe.Ir("tema-claro"); d.AbrirAjustes(); }); en(1200, delegate { foto("ajustes-oscuro"); clic("tema-claro"); });
            en(900, delegate { log.AppendLine(como("Claro")); h.Mover(new Point(-9999, -9999)); foto("ajustes"); d.PreferenciasDe.Ir("dock"); }); en(900, delegate { foto("ajustes-dock"); d.Cuadro(Path.Combine(dir, "dock.png")); d.SuperiorDe.Cuadro(Path.Combine(dir, "barra.png")); h.Cerrar(); });
            en(900, delegate { d.AbrirApps(); }); en(1300, delegate { foto("apps"); h.Cerrar(); }); en(900, delegate { d.PulsaArriba("control", 0); }); en(1300, delegate { foto("centro"); clic("mas"); }); en(1000, delegate { foto("mas"); h.Cerrar(); });
            en(900, delegate { d.PulsaArriba("hora", 0); }); en(1200, delegate { foto("calendario"); h.Cerrar(); }); en(900, delegate { d.AbrirBuscar(); }); en(900, delegate { foreach (char c in "mapa") h.Actual.Letra(c); h.Despertar(); }); en(900, delegate { foto("buscar"); h.Cerrar(); });
            en(900, delegate { d.Menu(d.Iconos[Math.Min(2, d.Iconos.Count - 1)]); }); en(900, delegate { h.Mover(h.Sitio("linea1")); h.Cuadro(null); foto("menu"); h.Cerrar(); }); en(900, delegate { d.PanoramaDe.Simulado = true; d.VerTodas(); });
            en(900, delegate { log.AppendLine("Vista de ventanas abierta " + d.PanoramaDe.Abierta); d.PanoramaDe.Cerrar(IntPtr.Zero); d.PonerTema("auto"); log.AppendLine(como("Automatico") + ", Windows claro " + Dock.EsClaroWindows); });
            en(900, delegate { d.PonerTema("claro"); d.PreferenciasDe.Restablecer(); log.AppendLine(como("Restablecer")); }); en(700, delegate { d.Cuadro(Path.Combine(dir, "dock-oscuro.png")); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}