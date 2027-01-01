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
    static partial class Programa
    {
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        public static bool Tapada(IntPtr h) { int c; return DwmGetWindowAttribute(h, 14, out c, 4) != 0 || c != 0; }
        static bool AlaVista(IntPtr h) { int c; return h != IntPtr.Zero && Win.IsWindowVisible(h) && DwmGetWindowAttribute(h, 14, out c, 4) == 0 && c == 0; }
        // Avisos propios con distintas separaciones y el ajuste puesto desde el principio, como en el uso normal. De cada uno: cuanto se ve el de Windows y cuando sale el de vidrio.
        static void PruebaRafagas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            d.AvisosDe.Solo = "Prueba Vitral"; d.AjustesDe.AvisosVidrio = d.AjustesDe.OcultarAvisos = true; d.AjustesDe.NoMolestar = false; int asomos = 0, sin = 0, n = 0; double peor = 0; bool sigue = true; double visto = 0; object llave = new object(); object[] pix = new object[1];
            Thread ojo = new Thread(delegate() { Stopwatch r = Stopwatch.StartNew(); double ante = 0; while (sigue) { double ya = r.Elapsed.TotalMilliseconds; if (AlaVista(d.VentanitaDe)) lock (llave) visto += ya - ante; ante = ya; Thread.Sleep(1); } }); ojo.IsBackground = true; ojo.Start();
            System.Windows.Forms.Timer mira = new System.Windows.Forms.Timer(); mira.Interval = 15; Stopwatch s = new Stopwatch(); string busca = ""; long sale = -1; mira.Tick += delegate { if (sale < 0 && d.GloboDe.Abierta && d.EmergentesDe.Textos.Exists(delegate(string[] q) { return q[1] == busca; })) sale = s.ElapsedMilliseconds; }; en(5500, delegate { mira.Start(); });
            Rectangle w = Screen.PrimaryScreen.WorkingArea, z = new Rectangle(w.Right - 396, w.Bottom - 150, 386, 146);
            // Con VITRAL_LARGAS=si, esperas largas: a veces el de Windows volvia despues, sin venir a cuento.
            bool largas = Environment.GetEnvironmentVariable("VITRAL_LARGAS") == "si"; double luego = 0; foreach (int hueco in largas ? new[] { 0, 1500, 1500, 1500, 22000, 1500, 1500 } : new[] { 0, 6500, 1500, 3000, 5000, 5400, 5800, 6200, 7000, 9000, 1500, 1500, 4600, 5200, 5600, 6000 })
            {
                int g = hueco; en(Math.Max(20, g - 1400), delegate { lock (llave) { if (visto > 0) { luego += visto; log.AppendLine("   en la espera se vio " + visto.ToString("0") + " ms" + d.ComoVa); } visto = 0; } sale = -1; busca = "Ráfaga " + n++; string foto = Path.Combine(dir, "vista" + n + ".png"); Thread t = new Thread(delegate() { pix[0] = Mirar(1250, z, foto); }); t.IsBackground = true; t.Start(); });
                en(60, delegate { s.Restart(); Enviar(busca); });
                en(1320, delegate { double v; lock (llave) v = visto; if (v > 0) asomos++; lock (llave) visto = 0; if (sale < 0) sin++; peor = Math.Max(peor, v); log.AppendLine("a los " + g + " ms: el de Windows a la vista " + v.ToString("0") + " ms, " + pix[0] + "; el de vidrio " + (sale < 0 ? "NO SALE" : "a los " + sale + " ms") + d.ComoVa); });
            }
            en(largas ? 20000 : 300, delegate { luego += visto; sigue = false; mira.Stop(); for (int i = 0; i < enviados; i++) Windows.UI.Notifications.ToastNotificationManager.History.Remove("vitral" + i, "vitral", Remite); log.AppendLine("Resumen: asoma en " + asomos + " de " + n + ", el peor " + peor.ToString("0") + " ms; sin vidrio " + sin + "; en las esperas se vio " + luego.ToString("0") + " ms" + d.ComoVa); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}