using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    static class Memoria
    {
        // Solo para las pruebas: cuando pasa cada cosa al nacer y cuanta memoria de la tarjeta lleva.
        public static List<string> Hitos; public static void Hito(string n) { if (Hitos == null) return; using (Process yo = Process.GetCurrentProcess()) Hitos.Add("  " + (DateTime.Now - yo.StartTime).TotalMilliseconds.ToString("0").PadLeft(6) + " ms, tarjeta " + Grafico.Ocupa().ToString("0.0").PadLeft(6) + " MB: " + n); }
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr h, long[] d, int n);
        [DllImport("kernel32.dll")] static extern bool HeapSetInformation(IntPtr h, int que, int[] d, IntPtr n);
        [DllImport("kernel32.dll")] static extern bool K32EmptyWorkingSet(IntPtr h);
        // Devuelve a Windows lo que se uso al arrancar o en un panel ya cerrado. Lo que vuelva a hacer falta se recupera al momento.
        public static void Soltar()
        {
            try { System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(); HeapSetInformation(IntPtr.Zero, 3, new[] { 1, 0 }, (IntPtr)8); if (Sobra()) K32EmptyWorkingSet(GetCurrentProcess()); } catch (Exception) { }
        }
        // Con el equipo justo de memoria, lo que se suelta acaba comprimido o en el disco y volver a usarlo da un tiron: entonces se queda.
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(long[] d);
        static bool Sobra() { long[] d = new long[8]; d[0] = 64; return GlobalMemoryStatusEx(d) && (d[0] >> 32) < 75 && d[2] > 3L << 30; }
        [DllImport("kernel32.dll")] static extern bool SetPriorityClass(IntPtr h, uint c);
        // Por delante de los programas que trabajan de fondo: un dock que va a tirones porque otro ocupa el procesador no sirve. En reposo no gasta, asi que no les quita nada.
        public static void Delante() { SetPriorityClass(GetCurrentProcess(), 0x8000); }
        // Lo pedido de verdad a los montones de Windows, y lo que Windows tiene apartado para ellos, en MB.
        [DllImport("kernel32.dll")] static extern int GetProcessHeaps(int n, IntPtr[] h); [DllImport("kernel32.dll")] static extern bool HeapSummary(IntPtr h, int f, long[] d);
        public static void Montones(out double pedida, out double apartada) { pedida = apartada = 0; IntPtr[] h = new IntPtr[256]; int n = Math.Min(256, GetProcessHeaps(256, h)); for (int i = 0; i < n; i++) { long[] d = new long[5]; d[0] = 40; if (HeapSummary(h[i], 0, d)) { pedida += d[1] / 1048576.0; apartada += d[2] / 1048576.0; } } }
        // Lo que ensena el Administrador de tareas y lo reservado en total, en MB.
        public static void Leer(out double suya, out double reservada) { long[] d = new long[12]; d[0] = 96; K32GetProcessMemoryInfo(GetCurrentProcess(), d, 96); reservada = d[9] / 1048576.0; suya = d[10] / 1048576.0; }
    }

    sealed partial class Dock
    {
        public void SoltarPaneles() { foreach (Hoja q in new[] { hoja, globo, indica, mandos }) if (q != null) q.Encoger(); Grafico.Devolver(); }
        readonly Timer descanso = new Timer(); public int Descansos;
        void PrepararDescanso() { descanso.Interval = 20000; descanso.Tick += delegate { if (HojaAbierta || Moviendose || cerrando) return; descanso.Stop(); Descansos++; SoltarPaneles(); Firme.Aparte(delegate { Memoria.Soltar(); }); }; descanso.Start(); }
        // Otra vez, un rato despues de cerrar el ultimo panel.
        void PedirDescanso() { descanso.Stop(); descanso.Interval = 45000; descanso.Start(); }
    }

    static partial class Programa
    {
        // Cuanta memoria usa en cada momento.
        static void PruebaMemoria(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe;
            Action<string> di = delegate(string n) { double s, r; Memoria.Leer(out s, out r); log.AppendLine(n + ": Administrador de tareas " + s.ToString("0") + " MB, reservada " + r.ToString("0") + " MB, de .NET " + (GC.GetTotalMemory(false) / 1048576.0).ToString("0.0") + " MB, tarjeta " + Grafico.Ocupa().ToString("0.0") + " MB"); };
            di("Al nacer"); en(2000, delegate { di("A los 2 s"); }); en(8000, delegate { di("A los 10 s, con los iconos"); });
            Action<string, Action> abre = delegate(string n, Action a) { en(300, a); en(1100, delegate { di(n + " abierto"); h.Cerrar(); }); en(900, delegate { di(n + " cerrado"); }); };
            abre("Aplicaciones", delegate { d.Pulsa("Inicio"); }); abre("Centro", delegate { d.PulsaArriba("control", 0); }); abre("Calendario", delegate { d.PulsaArriba("hora", 0); }); abre("Ajustes", delegate { d.AbrirAjustes(); });
            en(200, delegate { d.VerTodas(); }); en(1200, delegate { di("Todas las ventanas"); d.VerTodas(); }); en(1200, delegate { di("Cerradas"); });
            for (int v = 1; v <= 6; v++) { int n = v; foreach (string s in new[] { "Inicio", "control", "hora", "ajustes" }) { string q = s; en(250, delegate { if (q == "Inicio") d.Pulsa(q); else if (q == "ajustes") d.AbrirAjustes(); else d.PulsaArriba(q, 0); }); en(350, delegate { h.Cerrar(); }); } en(900, delegate { di("Vuelta " + n); }); }
            Stopwatch t = new Stopwatch(); double primero = -1, ultimo = 0, peor = 0; Grafico.AlPresentar = delegate(Grafico g) { if (g != h.G || !t.IsRunning) return; double q = t.Elapsed.TotalMilliseconds; if (primero < 0) primero = q; else peor = Math.Max(peor, q - ultimo); ultimo = q; };
            Action<string> mide = delegate(string cual) { foreach (string s in new[] { "Inicio", "control", "hora" }) { string n = s; en(700, delegate { primero = -1; peor = 0; t.Restart(); if (n == "Inicio") d.Pulsa(n); else d.PulsaArriba(n, 0); }); en(700, delegate { t.Stop(); log.AppendLine("  " + cual + ", abrir " + n + ": primer cuadro a los " + primero.ToString("0") + " ms, el peor hueco " + peor.ToString("0.0") + " ms"); h.Cerrar(); }); } };
            mide("sin soltar"); en(700, delegate { Stopwatch q = Stopwatch.StartNew(); Memoria.Soltar(); di("Recién soltada, en " + q.ElapsedMilliseconds + " ms"); }); en(6000, delegate { di("6 s después"); }); mide("tras soltar"); mide("otra vez"); en(900, delegate { di("Después de usarlo"); Memoria.Soltar(); d.SoltarPaneles(); });
            en(8000, delegate { di("Soltada y 8 s en reposo"); log.AppendLine("Descansos por su cuenta: " + d.Descansos); Grafico.AlPresentar = null; File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}
