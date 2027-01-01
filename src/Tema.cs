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
        static bool WindowsClaro { get { object o = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1); return o is int && (int)o != 0; } }
        public bool TocaClaro { get { return aj.Tema == "claro" || aj.Tema == "auto" && WindowsClaro; } }
        public static bool EsClaroWindows { get { return WindowsClaro; } }
        UserPreferenceChangedEventHandler alTema;
        void SystemEvents_Tema()
        {
            alTema = delegate { if (aj.Tema == "auto" && TocaClaro != Grafico.Claro && entrada.IsHandleCreated) entrada.BeginInvoke((Action)Tenir); };
            SystemEvents.UserPreferenceChanged += alTema; Application.ApplicationExit += delegate { SystemEvents.UserPreferenceChanged -= alTema; };
        }
        public void PonerTema(string t) { if (aj.Tema != t) { aj.Tema = t; aj.Guardar(); } Tenir(); }
        void Tenir() { Grafico.Virar(TocaClaro, animar); Despertar(); DespertarGemelos(); Arribas(); hoja.Despertar(); globo.Despertar(); indica.Despertar(); mandos.Despertar(); }
        public void AbrirApps() { AbrirMenu(); }
    }

    static partial class Programa
    {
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