using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DockPropio
{
    // «Enviar por el Portal» en el clic derecho de Windows. Windows abre este mismo programa con --enviar y la ruta:
    // se la pasa al dock que ya esta abierto y termina. Nada sale del equipo hasta que alguien escanea el codigo.
    static class AlPortal
    {
        public const string DeVerdad = @"Software\Classes\", DePrueba = @"Software\VitralDock-Prueba\Classes\", Sitio = @"*\shell\VitralPortal";
        const string Titulo = "VitralDock-Portal"; const int Marca = 0x56504F52, Tope = 65536;
        [StructLayout(LayoutKind.Sequential)] struct Carta { public IntPtr Que; public int Largo; public IntPtr Datos; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr tras, string c, string t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, ref Carta l, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);

        public static string Orden(string exe) { return "\"" + exe + "\" --enviar \"%1\""; }
        // Solo escribe si algo ha cambiado: el idioma, la carpeta del programa o el interruptor.
        public static void Poner(string raiz, bool si, string exe, string texto)
        {
            try
            {
                if (!si) { Registry.CurrentUser.DeleteSubKeyTree(raiz + Sitio, false); return; }
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(raiz + Sitio)) using (RegistryKey c = k.CreateSubKey("command"))
                {
                    Pon(k, "MUIVerb", texto); Pon(k, "Icon", "\"" + exe + "\",0"); Pon(k, "MultiSelectModel", "Player"); Pon(c, "", Orden(exe));
                }
            }
            catch (UnauthorizedAccessException x) { Firme.Escribir(x.ToString()); } catch (System.Security.SecurityException x) { Firme.Escribir(x.ToString()); } catch (IOException x) { Firme.Escribir(x.ToString()); }
        }
        static void Pon(RegistryKey k, string n, string v) { if (k.GetValue(n) as string != v) k.SetValue(n, v); }

        // El lado de quien envia: corre en un proceso aparte que dura un instante.
        public static bool Mandar(string ruta, bool abrir)
        {
            try { ruta = Path.GetFullPath(ruta); } catch (Exception) { return false; } if (!File.Exists(ruta)) return false;
            IntPtr h = Buzon(); if (h == IntPtr.Zero)
            {
                if (!abrir) return false; ProcessStartInfo i = new ProcessStartInfo(Application.ExecutablePath); i.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory; i.UseShellExecute = false; using (Process p = Process.Start(i)) { }
                for (int n = 0; n < 150 && (h = Buzon()) == IntPtr.Zero; n++) Thread.Sleep(100); if (h == IntPtr.Zero) return false;
            }
            uint pid; Win.GetWindowThreadProcessId(h, out pid); AllowSetForegroundWindow(pid);
            Carta c = new Carta(); c.Que = (IntPtr)Marca; c.Largo = ruta.Length * 2; c.Datos = Marshal.StringToHGlobalUni(ruta); IntPtr r;
            try { return SendMessageTimeout(h, 0x4A, IntPtr.Zero, ref c, 2, 10000, out r) != IntPtr.Zero && r == (IntPtr)1; } finally { Marshal.FreeHGlobal(c.Datos); }
        }
        static IntPtr Buzon() { return FindWindowEx((IntPtr)(-3), IntPtr.Zero, null, Titulo); }

        // El lado del dock: una ventana sin nada que ver, que solo recibe rutas de archivos que existen.
        public sealed class Oyente : NativeWindow
        {
            readonly Action<string> llega;
            public Oyente(Action<string> al) { llega = al; CreateParams p = new CreateParams(); p.Parent = (IntPtr)(-3); p.Caption = Titulo; CreateHandle(p); }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg != 0x4A) { base.WndProc(ref m); return; }
                m.Result = IntPtr.Zero; if (m.LParam == IntPtr.Zero) return; Carta c = (Carta)Marshal.PtrToStructure(m.LParam, typeof(Carta));
                if (c.Que != (IntPtr)Marca || c.Datos == IntPtr.Zero || c.Largo < 2 || c.Largo > Tope || c.Largo % 2 != 0) return;
                llega(Marshal.PtrToStringUni(c.Datos, c.Largo / 2)); m.Result = (IntPtr)1;
            }
        }
    }

    sealed partial class Dock
    {
        AlPortal.Oyente buzon; readonly List<string> traen = new List<string>(); readonly System.Windows.Forms.Timer reune = new System.Windows.Forms.Timer(); public string RaizMenu = AlPortal.DePrueba;
        void PrepararEnviar()
        {
            if (!Simulado) RaizMenu = AlPortal.DeVerdad;
            // Windows abre un proceso por archivo elegido: se juntan un momento para abrir el Portal una sola vez.
            reune.Interval = 250; reune.Tick += delegate { reune.Stop(); string[] l = traen.ToArray(); traen.Clear(); if (l.Length == 0 || cerrando) return; portal.Poner(l); AbrirPortal(); };
            buzon = new AlPortal.Oyente(delegate(string r) { traen.Add(r); if (!reune.Enabled) reune.Start(); });
            if (Simulado) return; System.Windows.Forms.Timer luego = new System.Windows.Forms.Timer(); luego.Interval = 3000; luego.Tick += delegate { luego.Dispose(); MenuDeWindows(); }; luego.Start(); // Despues de arrancar, para no retrasarlo.
        }
        public void MenuDeWindows() { AlPortal.Poner(RaizMenu, aj.Enviar, Application.ExecutablePath, Idioma.De("Enviar por el Portal")); }
    }

    static partial class Programa
    {
        // Con VITRAL_MENU=si usa la rama de verdad del registro, para pedirselo al propio Windows. Nada sale del equipo.
        static void PruebaEnviar(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Portal p = d.PortalDe; Hoja h = d.HojaDe; bool real = Environment.GetEnvironmentVariable("VITRAL_MENU") == "si"; if (real) d.RaizMenu = AlPortal.DeVerdad; string raiz = d.RaizMenu, exe = Application.ExecutablePath;
            Action<string, bool> dice = delegate(string n, bool ok) { log.AppendLine((ok ? "Bien, " : "MAL, ") + n); }; Action<string> clic = delegate(string id) { h.Cuadro(null); h.Mover(h.Sitio(id)); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Mover(new System.Drawing.Point(-9999, -9999)); };
            Func<string, string, string> lee = delegate(string sub, string n) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(raiz + AlPortal.Sitio + sub)) return k == null ? null : k.GetValue(n) as string; };
            string raro = Path.Combine(dir, "año nuevo & 100% (1), «foto» 日本.txt"), otro = Path.Combine(dir, "segundo.txt"); File.WriteAllText(raro, "uno"); File.WriteAllText(otro, "dos"); List<Process> hijos = new List<Process>(); Stopwatch reloj = new Stopwatch(); Func<int> cuantos = delegate { lock (p.S.Salen) return p.S.Salen.Count; };
            Action<string> manda = delegate(string r) { ProcessStartInfo i = new ProcessStartInfo(exe, "--enviar \"" + r + "\""); i.UseShellExecute = false; hijos.Add(Process.Start(i)); }; Func<bool> todos = delegate { return hijos.TrueForAll(delegate(Process q) { return q.HasExited; }); };
            en(4500, delegate { d.MenuDeWindows(); dice("se apunta: " + lee("", "MUIVerb"), lee("", "MUIVerb") == Idioma.De("Enviar por el Portal")); dice("la orden lleva el programa y el archivo", lee(@"\command", "") == AlPortal.Orden(exe)); dice("cerrado al empezar", !p.S.Abierto && cuantos() == 0); manda(raro); });
            en(2500, delegate { dice("llega con su nombre raro", cuantos() == 1 && p.S.Salen[0] == raro); dice("se abre el Portal", h.Abierta && h.Actual == p && p.S.Abierto); dice("quien envía termina", todos()); h.Cuadro(Path.Combine(dir, "uno.png")); manda(raro); manda(otro); manda(Path.Combine(dir, "no existe.txt")); manda(dir); });
            en(2500, delegate { dice("el repetido, lo que no existe y una carpeta no entran: " + cuantos(), cuantos() == 2 && todos()); h.Cerrar(); });
            en(800, delegate { lock (p.S.Salen) p.S.Salen.Clear(); for (int i = 0; i < 20; i++) { string f = Path.Combine(dir, "varios " + i + ".txt"); File.WriteAllText(f, "x"); manda(f); } reloj.Start(); });
            en(6000, delegate { dice("veinte a la vez: " + cuantos(), cuantos() == 20 && todos()); dice("con una sola ventana", h.Abierta && h.Actual == p); h.Cuadro(Path.Combine(dir, "veinte.png")); p.S.Cerrar(); h.Cerrar(); lock (p.S.Salen) p.S.Salen.Clear(); });
            if (real)
            {
                en(900, delegate { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic f = sh.NameSpace(dir).ParseName(Path.GetFileName(raro)); bool esta = false; foreach (dynamic v in f.Verbs()) esta |= ((string)v.Name).Replace("&", "") == Idioma.De("Enviar por el Portal"); dice("Windows lo enseña en su menú", esta); dynamic c = sh.NameSpace(Path.GetDirectoryName(dir)).ParseName(Path.GetFileName(dir)); esta = false; foreach (dynamic v in c.Verbs()) esta |= ((string)v.Name).Replace("&", "") == Idioma.De("Enviar por el Portal"); dice("y no en las carpetas", !esta); f.InvokeVerb("VitralPortal"); });
                en(3500, delegate { dice("al elegirlo en Windows llega al Portal: " + cuantos(), cuantos() == 1 && p.S.Salen[0] == raro && h.Abierta && h.Actual == p); p.S.Cerrar(); h.Cerrar(); });
            }
            en(900, delegate { d.AbrirAjustes(); d.PreferenciasDe.Ir("general"); }); en(900, delegate { h.Cuadro(Path.Combine(dir, "ajustes.png")); dice("el interruptor está en Ajustes", !h.Sitio("enviar").IsEmpty); clic("enviar"); });
            en(500, delegate { dice("apagado: sale del menú y queda guardado", lee("", "MUIVerb") == null && !new Ajustes(AppDomain.CurrentDomain.BaseDirectory).Enviar); h.Cuadro(Path.Combine(dir, "apagado.png")); clic("enviar"); });
            en(500, delegate { dice("encendido: vuelve", lee(@"\command", "") == AlPortal.Orden(exe) && new Ajustes(AppDomain.CurrentDomain.BaseDirectory).Enviar); d.PonerIdioma("en"); dice("en inglés: " + lee("", "MUIVerb"), lee("", "MUIVerb") == "Send through the Portal"); d.PonerIdioma("es"); dice("y de vuelta", lee("", "MUIVerb") == "Enviar por el Portal"); h.Cerrar(); });
            en(700, delegate { Registry.CurrentUser.DeleteSubKeyTree(raiz + AlPortal.Sitio, false); if (!real) { Registry.CurrentUser.DeleteSubKeyTree(AlPortal.DePrueba.TrimEnd('\\'), false); const string casa = @"Software\VitralDock-Prueba"; bool vacia; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(casa)) vacia = k != null && k.SubKeyCount + k.ValueCount == 0; if (vacia) Registry.CurrentUser.DeleteSubKey(casa, false); } dice("no deja rastro", lee("", "MUIVerb") == null); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}
