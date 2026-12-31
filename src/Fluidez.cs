using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    static partial class Programa
    {
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int que);
        static int Hercios() { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { IntPtr dc = g.GetHdc(); int h = GetDeviceCaps(dc, 116); g.ReleaseHdc(dc); return h > 20 ? h : 60; } }
        // Mide cada animacion cuadro a cuadro: cuantos salen, cuanto tarda el primero y cuantos llegan tarde.
        static void PruebaFluidez(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            // Un hilo aparte mira donde esta el principal cuando un cuadro tarda.
            System.Threading.Thread yo = System.Threading.Thread.CurrentThread; Dictionary<string, int> sitios = new Dictionary<string, int>(); double ultimo = 0; bool mira = true; string ahora = null; Stopwatch r = Stopwatch.StartNew();
            System.Threading.Thread vig = new System.Threading.Thread(delegate()
            {
                while (mira)
                {
                    System.Threading.Thread.Sleep(3); double u = ultimo; if (ahora == null || u == 0 || r.Elapsed.TotalMilliseconds - u < 11 || r.Elapsed.TotalMilliseconds - u > 90) continue; StackTrace s = null;
#pragma warning disable 618
                    try { yo.Suspend(); try { s = new StackTrace(yo, false); } finally { yo.Resume(); } } catch (Exception) { }
#pragma warning restore 618
                    if (s == null) continue; string k = ""; int n = 0; if (s.FrameCount > 0 && s.ToString().Contains("WaitMessage")) continue; foreach (StackFrame q in s.GetFrames() ?? new StackFrame[0]) { System.Reflection.MethodBase m = q.GetMethod(); if (m == null || m.DeclaringType == null) continue; if (n > 0 && m.DeclaringType.Namespace != "DockPropio") continue; k += m.DeclaringType.Name + "." + m.Name + " < "; if (++n > 4) break; } k = ahora + " | " + k; int c; sitios.TryGetValue(k, out c); sitios[k] = c + 1;
                }
            }); vig.IsBackground = true; vig.Start();
            const string M = "Mapa de caracteres"; Hoja h = d.HojaDe; d.AvisosDe.Solo = "Prueba Vitral"; Dictionary<Grafico, List<double>> l = new Dictionary<Grafico, List<double>>(); string fase = null; double desde = 0, cuadro = 1000.0 / Hercios(); int todos = 0, tarde = 0; log.AppendLine("Pantalla a " + Hercios() + " Hz");
            Dictionary<Grafico, int> quieto = new Dictionary<Grafico, int>(); Grafico.AlPresentar = delegate(Grafico g) { ultimo = r.Elapsed.TotalMilliseconds; if (fase == null) return; List<double> q; if (!l.TryGetValue(g, out q)) l[g] = q = new List<double>(); if (q.Count > 0 && quieto.ContainsKey(g) && quieto[g] != Dock.Quietos) q.Add(-1); quieto[g] = Dock.Quietos; q.Add(r.Elapsed.TotalMilliseconds); };
            Action clic = delegate { d.Pulsar(d.Sitio(M), MouseButtons.Left); d.Levantar(d.Sitio(M), MouseButtons.Left); };
            Action acabar = delegate
            {
                if (fase == null) return; List<double> q = new List<double>(); foreach (List<double> z in l.Values) if (z.Count > q.Count) q = z; int mal = 0; double peor = 0, dura = 0; int nq = 0; foreach (double z in q) if (z >= 0) nq++; for (int i = 1; i < q.Count; i++) { if (q[i] < 0 || q[i - 1] < 0) continue; double x = q[i] - q[i - 1]; dura += x; peor = Math.Max(peor, x); if (x > cuadro * 1.6) mal++; }
                todos += nq; tarde += mal; log.AppendLine(fase + ": " + nq + " cuadros en " + dura.ToString("0") + " ms, el primero a los " + (q.Count == 0 ? 0 : q[0] - desde).ToString("0") + " ms, tarde " + mal + ", el peor " + peor.ToString("0.0") + " ms"); fase = null;
            };
            Action<int, string, Action> f = delegate(int ms, string n, Action que) { en(ms, delegate { acabar(); l.Clear(); fase = ahora = n; ultimo = 0; desde = r.Elapsed.TotalMilliseconds; que(); }); };
            f(5500, "Abrir Ajustes", delegate { d.AbrirAjustes(); }); f(900, "Cambiar de sección", delegate { d.PreferenciasDe.Ir("escritorio"); }); f(900, "Cerrar", delegate { h.Cerrar(); });
            f(900, "Abrir aplicaciones", delegate { d.Pulsa("Inicio"); }); f(1200, "Cerrar aplicaciones", delegate { h.Cerrar(); }); f(900, "Centro de control", delegate { d.PulsaArriba("control", 0); }); f(900, "Más", delegate { h.Cambiar(d.RapidosDe); }); f(900, "Calendario", delegate { d.PulsaArriba("hora", 0); }); f(900, "Cerrar calendario", delegate { h.Cerrar(); });
            f(900, "Menú Archivo", delegate { d.SuperiorDe.Clic("archivo"); }); f(900, "Cerrar el menú", delegate { h.Cerrar(); }); f(900, "Abrir una aplicación (rebote)", delegate { d.Rebotar(1); Process.Start("charmap.exe"); });
            f(2500, "Ratón sobre el dock", delegate { d.Mover(d.CentroDe(0)); }); for (int i = 1; i <= 40; i++) { int n = i; en(16, delegate { Point a = d.CentroDe(0), b = d.CentroDe(d.Cuantas - 1); d.Mover(new Point(a.X + (b.X - a.X) * n / 40, a.Y)); }); } f(700, "Quitar el ratón", delegate { d.Salir(); });
            f(900, "Minimizar", delegate { clic(); }); f(1300, "Recuperar", delegate { clic(); }); f(1300, "Todas las ventanas", delegate { d.VerTodas(); }); f(1200, "Volver", delegate { d.VerTodas(); });
            en(1200, delegate { acabar(); mira = false; ahora = null; List<KeyValuePair<string, int>> ls = new List<KeyValuePair<string, int>>(sitios); ls.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> c) { return c.Value - a.Value; }); foreach (KeyValuePair<string, int> k in ls.GetRange(0, Math.Min(22, ls.Count))) log.AppendLine("  atasco " + k.Value + " " + k.Key); log.AppendLine("Tarde: " + tarde + " de " + todos + " cuadros"); d.CerrarApp(M); Grafico.AlPresentar = null; }); 
            // Tiras de fotos: como nace un panel, un menu y un aviso.
            Action<string, Action, Hoja> tira = delegate(string n, Action abre, Hoja q) { en(900, delegate { abre(); }); for (int i = 0; i < 6; i++) { int k = i; en(i == 0 ? 45 : 15, delegate { q.Cuadro(Path.Combine(dir, n + k + ".png")); }); } en(700, delegate { q.Cuadro(Path.Combine(dir, n + "9.png")); q.Cerrar(); }); };
            tira("centro", delegate { d.PulsaArriba("control", 0); }, h); tira("ajustes", delegate { d.AbrirAjustes(); }, h); tira("menu", delegate { d.SuperiorDe.Clic("archivo"); }, h); tira("apps", delegate { d.Pulsa("Inicio"); }, h);
            en(700, delegate { d.Mover(d.CentroDe(2)); }); for (int i = 0; i < 5; i++) { int k = i; en(i == 0 ? 20 : 18, delegate { d.Cuadro(Path.Combine(dir, "dock" + k + ".png")); }); } en(500, delegate { d.Cuadro(Path.Combine(dir, "dock9.png")); d.Salir(); });
            en(900, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}