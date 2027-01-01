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
        // Abre el panel de aplicaciones y compara cada cuadro con el anterior, por cuadritos: al asentarse nada debe cambiar de golpe.
        static void PruebaAsiento(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; const int P = 12;
            List<float[]> v = new List<float[]>(); List<double> cuando = new List<double>(); List<Bitmap> fotos = new List<Bitmap>(); Stopwatch r = new Stopwatch(); int cw = 0; Rectangle z = Rectangle.Empty;
            List<byte[]> crudos = new List<byte[]>(); // Se guardan y se miran al final: hacerlo sobre la marcha frenaba la animacion y salian saltos que no existen.
            Action<Hoja, double, double, double> mira = delegate
            {
                if (z.IsEmpty) { z = h.PanelDe; z.Offset(-h.ZonaDe.X, -h.ZonaDe.Y); z.Inflate(60, 60); z.Intersect(new Rectangle(0, 0, h.ZonaDe.Width, h.ZonaDe.Height)); }
                crudos.Add(h.G.Trozo(z)); cuando.Add(r.Elapsed.TotalMilliseconds);
            };
            Action analiza = delegate { foreach (byte[] b in crudos)
            {
                cw = z.Width / P; int ch = z.Height / P; float[] c = new float[cw * ch]; for (int y = 0; y < ch * P; y += 2) for (int x = 0; x < cw * P; x += 2) { int i = (y * z.Width + x) * 4; c[y / P * cw + x / P] += b[i] * .114f + b[i + 1] * .587f + b[i + 2] * .299f + (255 - b[i + 3]) * .5f; } for (int i = 0; i < c.Length; i++) c[i] /= P * P / 4; v.Add(c);
                if (v.Count % 3 == 0 && fotos.Count < 40) { Bitmap m = new Bitmap(z.Width / 3, z.Height / 3); for (int y = 0; y < m.Height; y++) for (int x = 0; x < m.Width; x++) { int i = (y * 3 * z.Width + x * 3) * 4; int k = (255 - b[i + 3]) * 150 / 255; m.SetPixel(x, y, Color.FromArgb(Math.Min(255, b[i + 2] + k), Math.Min(255, b[i + 1] + k), Math.Min(255, b[i] + k))); } fotos.Add(m); }
            } crudos.Clear(); };
            en(6000, delegate { d.Pulsa("Inicio"); }); en(1500, delegate { h.Cerrar(); }); en(1200, delegate { r.Restart(); h.AlMedir = mira; d.Pulsa("Inicio"); });
            en(2600, delegate
            { h.AlMedir = null; analiza();
                h.AlMedir = null; int golpes = 0; for (int i = 1; i < v.Count; i++) { int n = 0, donde = 0; double peor = 0, pm = 0; for (int k = 0; k < v[i].Length; k++) { double q = Math.Abs(v[i][k] - v[i - 1][k]), an = i > 1 ? Math.Abs(v[i - 1][k] - v[i - 2][k]) : 999; if (q > 6) n++; if (q > peor) { peor = q; donde = k; } if (q > 8 && an < 2.5) pm = Math.Max(pm, q); } if (pm > 0 && cuando[i] > 330) golpes++; log.AppendLine(cuando[i].ToString("0") + " ms: cambian " + n + ", el que más " + peor.ToString("0.0") + " en " + donde % cw * P + "," + donde / cw * P + (pm > 0 ? ", de golpe " + pm.ToString("0.0") : "")); }
                log.Insert(0, (golpes == 0 ? "Bien" : "MAL") + ", al asentarse hay " + golpes + " saltos de golpe en " + v.Count + " cuadros\r\n"); int w = fotos[0].Width, a = fotos[0].Height, por = 4, filas = Math.Min(4, (fotos.Count + por - 1) / por); using (Bitmap m = new Bitmap(w * por, a * filas)) { using (Graphics g = Graphics.FromImage(m)) for (int i = 0; i < Math.Min(fotos.Count, por * filas); i++) { g.DrawImage(fotos[i], i % por * w, i / por * a, w, a); g.DrawString(cuando[i * 3 + 2].ToString("0") + " ms", SystemFonts.DefaultFont, Brushes.Yellow, i % por * w + 4, i / por * a + 4); } m.Save(Path.Combine(dir, "tira.png")); }
                h.Cerrar(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir();
            }); Correr(pasos, log, dir);
        }
        // Pasa el raton por el centro de control: lo que no se toca no debe cambiar de golpe.
        static void PruebaEncima(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; const int P = 8;
            float[] an = null; string fase = ""; int peor = 0, n = 0; double mayor = 0; Rectangle z = Rectangle.Empty; int mal = 0; Action corta = delegate { if (fase != "") { bool b = peor <= 12; if (!b) mal++; log.AppendLine((b ? "Bien" : "MAL") + ", " + fase + ": " + n + " cuadros, de un cuadro a otro cambian como mucho " + peor + " cuadritos de borde, " + mayor.ToString("0.0") + " el que más"); } peor = n = 0; mayor = 0; };
            Action<Hoja, double, double, double> mira = delegate
            {
                byte[] b = h.G.Trozo(z); int cw = z.Width / P, ch = z.Height / P; float[] c = new float[cw * ch]; for (int y = 0; y < ch * P; y++) for (int x = 0; x < cw * P; x++) { int i = (y * z.Width + x) * 4; c[y / P * cw + x / P] += (b[i] + b[i + 1] + b[i + 2]) / 3f / (P * P); }
                if (an != null) { int k = 0; for (int i = 0; i < c.Length; i++) { double q = Math.Abs(c[i] - an[i]); if (q > 5) k++; mayor = Math.Max(mayor, q); } peor = Math.Max(peor, k); } an = c; n++;
            };
            Action<string, string, int> pasa = delegate(string nom, string id, int dx) { en(900, delegate { corta(); fase = nom; h.Mover(id == "" ? new Point(-9999, -9999) : new Point(h.Sitio(id).X + (int)(dx * h.E), h.Sitio(id).Y)); if (id == "") h.Salir(); }); };
            en(5500, delegate { d.PulsaArriba("control", 0); }); en(1500, delegate { z = h.PanelDe; z.Offset(-h.ZonaDe.X, -h.ZonaDe.Y); z = new Rectangle(z.X, z.Y + z.Height / 2, z.Width, z.Height / 2); z.Intersect(new Rectangle(0, 0, h.ZonaDe.Width, h.ZonaDe.Height)); h.AlMedir = mira; });
            pasa("entrar por Wi-Fi", "wifi", -40); pasa("pasar a sus redes", "wifi-mas", 0); en(300, delegate { h.Cuadro(Path.Combine(dir, "wifi.png")); }); pasa("bajar a Bluetooth", "bluetooth", 0); pasa("salir", "", 0); pasa("volver a entrar", "bluetooth", 0); pasa("salir otra vez", "", 0);
            en(900, delegate { corta(); h.AlMedir = null; h.Cerrar(); log.Insert(0, (mal == 0 ? "Bien" : "MAL") + ", movimientos con saltos: " + mal + "\r\n"); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // Oculta y saca el dock muchas veces, pidiendo el sitio a Windows en el acto y al terminar. Otro hilo mide el ritmo del escritorio, para saber quien se para.
        static void PruebaOcultar(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Stopwatch r = Stopwatch.StartNew(); double u = 0, ini = 0, suyo = 0, mio = 0, cuando = 0; int q0 = -1, tarde = 0, total = 0; bool mira = true; object llave = new object(); Preferencias p = d.PreferenciasDe; List<double> ms_ = new List<double>(), ss = new List<double>(); double hz = 1000.0 / Win.HerciosDe(Screen.PrimaryScreen.Bounds);
            System.Threading.Thread v = new System.Threading.Thread(delegate() { double a = 0; while (mira) { Win.DwmFlush(); double b = r.Elapsed.TotalMilliseconds; lock (llave) if (a > ini && b - ini < 600) suyo = Math.Max(suyo, b - a); a = b; } }); v.IsBackground = true; v.Start();
            Grafico.AlPresentar = delegate { double x = r.Elapsed.TotalMilliseconds; if (ini > 0 && u > ini && q0 == Dock.Quietos) { total++; if (x - u > hz * 1.8) tarde++; if (x - u > mio) { mio = x - u; cuando = u - ini; } } u = x; q0 = Dock.Quietos; };
            Action<string> cierra = delegate(string n) { ms_.Sort(); ss.Sort(); if (ms_.Count > 0) log.AppendLine(n + ": " + ms_.Count + " veces, peor hueco del dock: medio " + ms_[ms_.Count / 2].ToString("0") + " ms, mayor " + ms_[ms_.Count - 1].ToString("0") + "; del escritorio: medio " + ss[ss.Count / 2].ToString("0") + ", mayor " + ss[ss.Count - 1].ToString("0") + "; cuadros tarde " + tarde + " de " + total); ms_.Clear(); ss.Clear(); tarde = total = 0; ini = 0; };
            en(6000, delegate { log.AppendLine("Pantalla a " + (1000 / hz).ToString("0") + " Hz"); });
            foreach (string s in new[] { "ocultar", "sustituir" }) foreach (bool b in new[] { true, false }) { string id = s; bool ya = b; en(900, delegate { Dock.BarraYa = ya; }); for (int i = 0; i < 12; i++) { en(1000, delegate { lock (llave) { if (ini > 0) { ms_.Add(mio); ss.Add(suyo); } mio = suyo = 0; ini = r.Elapsed.TotalMilliseconds; } foreach (Interruptor t in p.Todos) if (t.Id == id) t.Cambiar(); }); } en(1000, delegate { ms_.Add(mio); ss.Add(suyo); cierra(id + (ya ? ", en el acto" : ", al terminar")); log.AppendLine("   " + d.Barras() + ", " + d.Medidas()); }); }
            en(500, delegate { mira = false; Grafico.AlPresentar = null; File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // Toca los ajustes que mas trabajo dan y apunta cuanto se queda parado el hilo que dibuja, y en que funcion.
        static void PruebaTirones(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            System.Threading.Thread yo = System.Threading.Thread.CurrentThread; bool mira = true; string ahora = null; Dictionary<string, Dictionary<string, int>> sitios = new Dictionary<string, Dictionary<string, int>>(); Dictionary<string, double> peor = new Dictionary<string, double>(); double u = 0; Stopwatch r = Stopwatch.StartNew(); int q0 = -1, cuadros = 0; double cpu = 0; Func<double> gasta = delegate { using (Process yo_ = Process.GetCurrentProcess()) return yo_.TotalProcessorTime.TotalMilliseconds; }; Dictionary<int, double> hilos = new Dictionary<int, double>(); int nuevas = 0;
            System.Threading.Thread vig = new System.Threading.Thread(delegate()
            {
                while (mira)
                {
                    System.Threading.Thread.Sleep(2); string que = ahora; double v = u; if (que == null || que != "reposo" && (v == 0 || r.Elapsed.TotalMilliseconds - v < 14 || r.Elapsed.TotalMilliseconds - v > 900)) continue; StackTrace s = null;
#pragma warning disable 618
                    try { yo.Suspend(); try { s = new StackTrace(yo, false); } finally { yo.Resume(); } } catch (Exception) { }
#pragma warning restore 618
                    if (s == null || s.ToString().Contains("WaitMessage")) continue; string k = ""; int n = 0; foreach (StackFrame q in s.GetFrames() ?? new StackFrame[0]) { System.Reflection.MethodBase m = q.GetMethod(); if (m == null || m.DeclaringType == null || n > 0 && m.DeclaringType.Namespace != "DockPropio") continue; k += m.DeclaringType.Name + "." + m.Name + " < "; if (++n > 5) break; }
                    lock (sitios) { Dictionary<string, int> l; if (!sitios.TryGetValue(que, out l)) sitios[que] = l = new Dictionary<string, int>(); int c; l.TryGetValue(k, out c); l[k] = c + 1; }
                }
            }); vig.IsBackground = true; vig.Start(); Hoja h = d.HojaDe; Preferencias p = d.PreferenciasDe;
            Grafico.AlPresentar = delegate { double x = r.Elapsed.TotalMilliseconds; if (ahora == "reposo") cuadros++; if (ahora != null && ahora != "reposo" && u > 0 && q0 == Dock.Quietos) { double y; peor.TryGetValue(ahora, out y); peor[ahora] = Math.Max(y, x - u); } u = x; q0 = Dock.Quietos; };
            en(5500, delegate { d.AbrirAjustes(); }); foreach (string s in new[] { "ocultar", "sustituir", "barra", "uniformes" }) { string id = s; for (int i = 0; i < 4; i++) en(700, delegate { u = 0; ahora = id; foreach (Interruptor t in p.Todos) if (t.Id == id) t.Cambiar(); h.Despertar(); }); en(700, delegate { ahora = null; }); }
            en(100, delegate { p.Ir("tamano"); }); en(600, delegate { u = 0; ahora = "tamano"; }); for (int i = 0; i < 60; i++) { int v = 40 + (i < 30 ? i : 60 - i); en(20, delegate { p.TamanoDe(v); }); } en(900, delegate { ahora = null; h.Cerrar(); });
            for (int i = 0; i < 4; i++) { int j = i; en(500, delegate { u = 0; ahora = "clic derecho"; d.Menu(d.Iconos[j % d.Iconos.Count]); }); en(500, delegate { h.Cerrar(); }); }
            en(3500, delegate { nuevas = GC.CollectionCount(0); cuadros = 0; using (Process p_ = Process.GetCurrentProcess()) foreach (ProcessThread x in p_.Threads) try { hilos[x.Id] = x.TotalProcessorTime.TotalMilliseconds; } catch (Exception) { } cpu = gasta(); }); en(12000, delegate { log.AppendLine("Reposo 12 s: " + ((gasta() - cpu) / 120).ToString("0.00") + " % de un núcleo, " + cuadros + " cuadros, " + (GC.CollectionCount(0) - nuevas) + " limpiezas"); List<string> hs = new List<string>(); using (Process p_ = Process.GetCurrentProcess()) foreach (ProcessThread x in p_.Threads) try { double a; hilos.TryGetValue(x.Id, out a); a = x.TotalProcessorTime.TotalMilliseconds - a; if (a > 10) hs.Add((x.Id == Win.GetCurrentThreadId() ? "el del dibujo " : "otro ") + a.ToString("0") + " ms"); } catch (Exception) { } log.AppendLine("  por hilo: " + string.Join(", ", hs.ToArray())); ahora = "reposo"; }); en(9000, delegate { ahora = null; });
            en(700, delegate { ahora = null; mira = false; Grafico.AlPresentar = null; foreach (KeyValuePair<string, double> k in peor) log.AppendLine(k.Key + ": el peor hueco " + k.Value.ToString("0") + " ms"); lock (sitios) foreach (KeyValuePair<string, Dictionary<string, int>> k in sitios) { List<KeyValuePair<string, int>> ls = new List<KeyValuePair<string, int>>(k.Value); ls.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> c) { return c.Value - a.Value; }); foreach (KeyValuePair<string, int> q in ls.GetRange(0, Math.Min(7, ls.Count))) log.AppendLine("  " + k.Key + " " + q.Value + " " + q.Key); } File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // Mide cada animacion cuadro a cuadro: cuantos salen, cuanto tarda el primero y cuantos llegan tarde.
        static void PruebaFluidez(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            // Un hilo aparte mira donde esta el principal cuando un cuadro tarda.
            System.Threading.Thread yo = System.Threading.Thread.CurrentThread; Dictionary<string, int> sitios = new Dictionary<string, int>(); double ultimo = 0, empezo = 0; bool mira = true; string ahora = null; Stopwatch r = Stopwatch.StartNew();
            System.Threading.Thread vig = new System.Threading.Thread(delegate()
            {
                while (mira)
                {
                    System.Threading.Thread.Sleep(3); double u = ultimo; bool nace = u == 0 && r.Elapsed.TotalMilliseconds - empezo < 120; if (ahora == null || !nace && (u == 0 || r.Elapsed.TotalMilliseconds - u < 11 || r.Elapsed.TotalMilliseconds - u > 90)) continue; StackTrace s = null;
#pragma warning disable 618
                    try { yo.Suspend(); try { s = new StackTrace(yo, false); } finally { yo.Resume(); } } catch (Exception) { }
#pragma warning restore 618
                    if (s == null) continue; string k = ""; int n = 0; if (s.FrameCount > 0 && s.ToString().Contains("WaitMessage")) continue; foreach (StackFrame q in s.GetFrames() ?? new StackFrame[0]) { System.Reflection.MethodBase m = q.GetMethod(); if (m == null || m.DeclaringType == null) continue; if (n > 0 && m.DeclaringType.Namespace != "DockPropio") continue; k += m.DeclaringType.Name + "." + m.Name + " < "; if (++n > (nace ? 6 : 4)) break; } k = ahora + (nace ? " (nace) | " : " | ") + k; int c; sitios.TryGetValue(k, out c); sitios[k] = c + 1;
                }
            }); vig.IsBackground = true; vig.Start();
            const string M = "Mapa de caracteres"; Hoja h = d.HojaDe; d.AvisosDe.Solo = "Prueba Vitral"; Dictionary<Grafico, List<double>> l = new Dictionary<Grafico, List<double>>(); string fase = null; double desde = 0, cuadro = 1000.0 / Hercios(); int todos = 0, tarde = 0, pronto = 0; Grafico.SinReloj = Environment.GetEnvironmentVariable("VITRAL_SIN_RELOJ") == "1"; log.AppendLine("Pantalla a " + Hercios() + " Hz"); System.Windows.Forms.Timer son = new System.Windows.Forms.Timer(); son.Interval = 50; son.Tick += delegate { d.SuperiorDe.Despertar(); }; son.Start(); // Como si sonara musica.
            Dictionary<Grafico, int> quieto = new Dictionary<Grafico, int>(); Grafico.AlPresentar = delegate(Grafico g) { ultimo = r.Elapsed.TotalMilliseconds; if (fase == null) return; List<double> q; if (!l.TryGetValue(g, out q)) l[g] = q = new List<double>(); if (q.Count > 0 && quieto.ContainsKey(g) && quieto[g] != Dock.Quietos) q.Add(-1); quieto[g] = Dock.Quietos; q.Add(r.Elapsed.TotalMilliseconds); };
            Action clic = delegate { d.Pulsar(d.Sitio(M), MouseButtons.Left); d.Levantar(d.Sitio(M), MouseButtons.Left); };
            Action acabar = delegate
            {
                if (fase == null) return; List<double> q = new List<double>(); foreach (List<double> z in l.Values) if (z.Count > q.Count) q = z; int mal = 0; double peor = 0, dura = 0; int nq = 0; foreach (double z in q) if (z >= 0) nq++; for (int i = 1; i < q.Count; i++) { if (q[i] < 0 || q[i - 1] < 0) continue; double x = q[i] - q[i - 1]; dura += x; peor = Math.Max(peor, x); if (x > cuadro * 1.6) mal++; if (x < cuadro * .5) pronto++; }
                todos += nq; tarde += mal; log.AppendLine(fase + ": " + nq + " cuadros en " + dura.ToString("0") + " ms, el primero a los " + (q.Count == 0 ? 0 : q[0] - desde).ToString("0") + " ms, tarde " + mal + ", el peor " + peor.ToString("0.0") + " ms"); fase = null;
            };
            Action<int, string, Action> f = delegate(int ms, string n, Action que) { en(ms, delegate { acabar(); l.Clear(); fase = ahora = n; ultimo = 0; desde = empezo = r.Elapsed.TotalMilliseconds; que(); }); };
            f(5500, "Abrir Ajustes", delegate { d.AbrirAjustes(); }); f(900, "Cambiar de sección", delegate { d.PreferenciasDe.Ir("escritorio"); }); f(900, "Cerrar", delegate { h.Cerrar(); });
            f(900, "Abrir aplicaciones", delegate { d.Pulsa("Inicio"); }); f(1200, "Cerrar aplicaciones", delegate { h.Cerrar(); }); f(900, "Centro de control", delegate { d.PulsaArriba("control", 0); }); f(900, "Más", delegate { h.Cambiar(d.RapidosDe); }); f(900, "Calendario", delegate { d.PulsaArriba("hora", 0); }); f(900, "Cerrar calendario", delegate { h.Cerrar(); });
            f(900, "Menú Archivo", delegate { d.SuperiorDe.Clic("archivo"); }); f(900, "Cerrar el menú", delegate { h.Cerrar(); }); f(900, "Abrir una aplicación (rebote)", delegate { d.Rebotar(1); Process.Start("charmap.exe"); });
            f(2500, "Ratón sobre el dock", delegate { d.Mover(d.CentroDe(0)); }); for (int i = 1; i <= 40; i++) { int n = i; en(16, delegate { Point a = d.CentroDe(0), b = d.CentroDe(d.Cuantas - 1); d.Mover(new Point(a.X + (b.X - a.X) * n / 40, a.Y)); }); } f(700, "Quitar el ratón", delegate { d.Salir(); });
            f(900, "Minimizar", delegate { clic(); }); f(1300, "Recuperar", delegate { clic(); }); f(1300, "Todas las ventanas", delegate { d.VerTodas(); }); f(1200, "Volver", delegate { d.VerTodas(); });
            f(1200, "Ajustes otra vez", delegate { d.AbrirAjustes(); }); f(700, "-", delegate { h.Cerrar(); }); f(600, "Aplicaciones otra vez", delegate { d.Pulsa("Inicio"); }); f(700, "-", delegate { h.Cerrar(); }); f(600, "Control otra vez", delegate { d.PulsaArriba("control", 0); }); f(700, "-", delegate { h.Cerrar(); }); f(600, "Menú otra vez", delegate { d.SuperiorDe.Clic("archivo"); }); f(700, "-", delegate { h.Cerrar(); }); en(900, delegate { acabar(); mira = false; ahora = null; List<KeyValuePair<string, int>> ls = new List<KeyValuePair<string, int>>(sitios); ls.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> c) { return c.Value - a.Value; }); foreach (KeyValuePair<string, int> k in ls.GetRange(0, Math.Min(60, ls.Count))) log.AppendLine("  atasco " + k.Value + " " + k.Key); son.Dispose(); log.AppendLine("Tarde: " + tarde + " de " + todos + " cuadros, apretados " + pronto + ", reloj " + (Grafico.SinReloj ? "no" : "si")); d.CerrarApp(M); Grafico.AlPresentar = null; }); 
            // Tiras de fotos: como nace un panel, un menu y un aviso.
            Action<string, Action, Hoja> tira = delegate(string n, Action abre, Hoja q) { en(900, delegate { abre(); }); for (int i = 0; i < 6; i++) { int k = i; en(i == 0 ? 45 : 15, delegate { q.Cuadro(Path.Combine(dir, n + k + ".png")); }); } en(700, delegate { q.Cuadro(Path.Combine(dir, n + "9.png")); q.Cerrar(); }); };
            tira("centro", delegate { d.PulsaArriba("control", 0); }, h); tira("ajustes", delegate { d.AbrirAjustes(); }, h); tira("menu", delegate { d.SuperiorDe.Clic("archivo"); }, h); tira("apps", delegate { d.Pulsa("Inicio"); }, h);
            en(700, delegate { d.Mover(d.CentroDe(2)); }); for (int i = 0; i < 5; i++) { int k = i; en(i == 0 ? 20 : 18, delegate { d.Cuadro(Path.Combine(dir, "dock" + k + ".png")); }); } en(500, delegate { d.Cuadro(Path.Combine(dir, "dock9.png")); d.Salir(); });
            en(900, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}