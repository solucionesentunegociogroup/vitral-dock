using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // Una ventana nueva sale de su icono y crece hasta su sitio. La de verdad se hace transparente en cuanto aparece y vuelve al terminar;
    // lo que crece es su imagen viva, que presta Windows. Una marca en la ventana permite devolverla aunque el dock se cierre a la fuerza.
    static class Naciente
    {
        const string Marca = "VitralAbre"; delegate bool Una(IntPtr h, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32.dll")] static extern bool EnumWindows(Una f, IntPtr p);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        static readonly HashSet<IntPtr> vistas = new HashSet<IntPtr>(); static Win.EventoProc oye; static Action<IntPtr> avisa; public static volatile bool Si; public static double Tardo; public static int Tarde; // Lo que se tardo en taparla, para las pruebas.

        static bool Oculta(IntPtr h) { int v; return DwmGetWindowAttribute(h, 14, out v, 4) == 0 && v != 0; }
        // Ventanas de verdad, con su marco: ni avisos, ni menus, ni pantallas de carga, ni dialogos de otra ventana.
        static bool Marco(IntPtr h) { long e = (long)Win.GetWindowLongPtr(h, -16), x = (long)Win.GetWindowLongPtr(h, -20); return (e & 0x40000000) == 0 && (e & 0xC80000) == 0xC80000 && (x & (0x80 | 0x20 | 0x08000000)) == 0; }
        static bool Sirve(IntPtr h)
        {
            if (!Win.IsWindowVisible(h) || Win.IsIconic(h) || !Marco(h) || Win.GetAncestor(h, 2) != h || GetWindow(h, 4) != IntPtr.Zero) return false;
            Win.RECT r; return Win.GetWindowRect(h, out r) && r.R - r.L > 160 && r.B - r.T > 100 && !Oculta(h);
        }
        public static bool Tapada(IntPtr h) { return GetProp(h, Marca) != IntPtr.Zero; }

        // Cambiar el estilo de una ventana ajena espera a que su programa conteste, y recien abierto puede tardar: cada una se pide aparte.
        sealed class Caso { public bool Lista, Vista, Suelta; public double Vio; }
        static readonly Dictionary<IntPtr, Caso> casos = new Dictionary<IntPtr, Caso>(); static readonly Stopwatch reloj = Stopwatch.StartNew(); public static List<string> Diario; // Para las pruebas: que paso con cada una.
        static void Apunta(IntPtr h, string t) { List<string> l = Diario; if (l != null) lock (l) l.Add(reloj.ElapsedMilliseconds % 100000 + " " + h.ToInt64().ToString("X") + " " + Win.Clase(h) + " " + t); }
        static void Tapar(IntPtr h, Caso c)
        {
            // Si ya se ve cuando el programa contesta, Windows ha empezado su propia entrada y no se puede cortar: se deja esa. Nunca las dos.
            SetProp(h, Marca, (IntPtr)1); Win.SetWindowLongPtr(h, -20, (IntPtr)((long)Win.GetWindowLongPtr(h, -20) | 0x80000)); bool si, ya;
            lock (vistas) { double paso = c.Vista ? reloj.Elapsed.TotalMilliseconds - c.Vio : 0; bool tarde = c.Vista || Win.IsWindowVisible(h) && !Oculta(h); si = ((long)Win.GetWindowLongPtr(h, -20) & 0x80000) != 0 && !c.Suelta && !tarde; Apunta(h, (si ? "tapada" : "sin tapar") + ", vista " + c.Vista + " hace " + paso.ToString("0") + ", tarde " + tarde + ", suelta " + c.Suelta); if (si) si = Win.SetLayeredWindowAttributes(h, 0, 0, 2); if (si) Encoge.Entrada(h, false); if (tarde) { Tardo = paso; Tarde++; } c.Lista = si; ya = c.Vista; Monitor.PulseAll(vistas); }
            if (!si) { Limpiar(h); return; } if (ya) Sale(h); 
        }
        static void Sale(IntPtr h) { Luego(h, 1500); if (Si) avisa(h); else Destapar(h); }
        // Vuelve a verse en el acto; quitarle la marca puede esperar a que el programa conteste.
        public static void Destapar(IntPtr h)
        {
            lock (vistas) { Caso c; if (!casos.TryGetValue(h, out c) || c.Suelta) return; c.Suelta = true; if (!c.Lista) return; Win.SetLayeredWindowAttributes(h, 0, 255, 2); } Firme.Aparte(delegate { Limpiar(h); });
        }
        static void Limpiar(IntPtr h)
        {
            if (!Tapada(h)) return; long x = (long)Win.GetWindowLongPtr(h, -20); if ((x & 0x80000) != 0) { Win.SetLayeredWindowAttributes(h, 0, 255, 2); Win.SetWindowLongPtr(h, -20, (IntPtr)(x & ~0x80000L)); } RemoveProp(h, Marca); Encoge.Entrada(h, true);
        }
        // Al cerrar, o desde el vigilante si el dock se cayo: todas a la vista. Un programa colgado no detiene a los demas.
        public static void Reponer()
        {
            List<IntPtr> l = new List<IntPtr>(); EnumWindows(delegate(IntPtr h, IntPtr p) { if (Tapada(h)) { l.Add(h); Win.SetLayeredWindowAttributes(h, 0, 255, 2); } return true; }, IntPtr.Zero); if (l.Count == 0) return;
            Thread t = new Thread((ThreadStart)delegate { foreach (IntPtr h in l) if (!Win.IsHungAppWindow(h)) Limpiar(h); }); t.IsBackground = true; t.Start(); t.Join(800);
        }

        // En su propio hilo: se entera a tiempo aunque el dock este dibujando.
        public static void Escuchar(Action<IntPtr> que)
        {
            if (oye != null) return; avisa = que; oye = Firme.Oye(Paso); ThreadPool.SetMinThreads(12, 8); EnumWindows(delegate(IntPtr h, IntPtr p) { if (Win.IsWindowVisible(h)) vistas.Add(h); return true; }, IntPtr.Zero);
            Thread t = new Thread((ThreadStart)delegate { Win.SetWinEventHook(0x8000, 0x8002, IntPtr.Zero, oye, 0, 0, 2); Win.SetWinEventHook(0x8018, 0x8018, IntPtr.Zero, oye, 0, 0, 2); Application.Run(); });
            t.IsBackground = true; t.Priority = ThreadPriority.Highest; t.Name = "Abre"; t.Start(); Thread g = new Thread(Guardia); g.IsBackground = true; g.Name = "Guardia"; g.Start();
        }
        static void Paso(IntPtr g, uint ev, IntPtr h, int obj, int hijo, uint hilo, uint ms)
        {
            if (obj != 0 || hijo != 0) return; if (ev == 0x8001) { lock (vistas) { vistas.Remove(h); casos.Remove(h); } return; }
            // Se empieza a tapar al crearse: al aparecer ya seria tarde y asomaria un instante en su sitio. Las que ya son transparentes por su cuenta no se tocan.
            if (ev == 0x8000)
            {
                if (!Si || Win.GetAncestor(h, 2) != h || GetWindow(h, 4) != IntPtr.Zero || !Marco(h) || ((long)Win.GetWindowLongPtr(h, -20) & 0x80000) != 0) return;
                Apunta(h, "creada"); Caso n = new Caso(); lock (vistas) { casos[h] = n; vistas.Remove(h); } Firme.Aparte(delegate { Tapar(h, n); }); Luego(h, 5000); return; // Muchas no llegan a ensenarse nunca: a los pocos segundos se dejan como estaban.
            }
            Ver(h);
        }
        // Por si Windows no avisa de que una tapada ya esta a la vista: ninguna se puede quedar escondida.
        static void Guardia()
        {
            while (true)
            {
                List<IntPtr> l = new List<IntPtr>(); lock (vistas) { foreach (KeyValuePair<IntPtr, Caso> q in casos) if (q.Value.Lista && !q.Value.Vista && !q.Value.Suelta) l.Add(q.Key); if (l.Count == 0) { Monitor.Wait(vistas); continue; } }
                try { foreach (IntPtr h in l) if (Win.IsWindowVisible(h)) Ver(h); } catch (Exception x) { Firme.Apuntar(x); } Thread.Sleep(10);
            }
        }
        static void Ver(IntPtr h)
        {
            if (Oculta(h)) return; Caso c; bool lista;
            // Al cambiar de escritorio Windows vuelve a ensenar las que ya estaban: esas no se abren, siguen ahi.
            lock (vistas) { if (!casos.TryGetValue(h, out c)) { if (Win.IsWindowVisible(h)) vistas.Add(h); return; } if (c.Vista || c.Suelta || !Win.IsWindowVisible(h)) return; c.Vista = true; c.Vio = reloj.Elapsed.TotalMilliseconds; lista = c.Lista; if (lista) Tardo = 0; }
            Apunta(h, "a la vista, tapada " + lista + ", sirve " + Sirve(h)); if (!Sirve(h)) { Destapar(h); return; } if (lista) Sale(h);
        }
        // Pase lo que pase, la ventana acaba a la vista.
        static void Luego(IntPtr h, int ms)
        {
            Caso c; lock (vistas) if (!casos.TryGetValue(h, out c)) return; System.Threading.Timer t = null; t = new System.Threading.Timer(delegate { t.Dispose(); bool mia, vista; lock (vistas) { Caso x; mia = casos.TryGetValue(h, out x) && x == c; vista = c.Vista; } try { if (mia && (ms < 5000 || !vista)) Destapar(h); } catch (Exception x) { Firme.Apuntar(x); } }, null, Timeout.Infinite, Timeout.Infinite); t.Change(ms, Timeout.Infinite);
        }
    }
    sealed partial class Dock
    {
        public bool ConApertura { get { return genio != null && aj.Apertura && animar && !cerrando; } }
        public void PonerApertura(bool si)
        {
            aj.Apertura = si; Naciente.Si = ConApertura; if (!Naciente.Si) return; genio.Encender(); Vigilante();
            Naciente.Escuchar(delegate(IntPtr h) { try { entrada.BeginInvoke((Action)delegate { Nacer(h); }); } catch (InvalidOperationException) { Naciente.Destapar(h); } });
        }
        void Nacer(IntPtr h)
        {
            if (!ConApertura || completa) { Naciente.Destapar(h); return; }
            string exe = Win.Exe(h), id = Win.Aumid(h); App a = apps.Find(delegate(App q) { return q.Ventanas.Contains(h); }) ?? apps.Find(delegate(App q) { return !q.Saliendo && Coincide(q, exe, id); }) ?? esperando;
            double x = a != null && apps.Contains(a) ? a.Centro : izquierda + ancho / 2, y = oculto.Meta == 1 ? monitor.Bottom : Base - AltoDock / 2;
            if (!genio.Nacer(h, new PointF((float)(zona.X + x), (float)y), Icono, lienzo.Handle)) Naciente.Destapar(h);
        }

        // Windows redondea todas las esquinas igual, pero deja cuadradas las de algunos programas: se le pide que redondee tambien esas.
        readonly HashSet<IntPtr> redondas = new HashSet<IntPtr>();
        void Redondear(IntPtr h)
        {
            bool debe = aj.Redondas && h != IntPtr.Zero && ((long)Win.GetWindowLongPtr(h, -16) & 0xC00000) != 0xC00000 && !Cubre(h, Win.Clase(h), Screen.FromHandle(h).Bounds); int v = debe ? 2 : 0; // A pantalla completa, un juego o un video van hasta las esquinas.
            if (debe ? redondas.Add(h) : redondas.Remove(h)) Win.DwmSetWindowAttribute(h, 33, ref v, 4); if (redondas.Count > 400) redondas.RemoveWhere(delegate(IntPtr q) { return !Win.IsWindowVisible(q); }); }
        void VigilarEsquinas() { IntPtr h = Win.GetForegroundWindow(); if (redondas.Contains(h)) Redondear(h); }
        void SinRedondear() { foreach (IntPtr h in redondas) { int v = 0; Win.DwmSetWindowAttribute(h, 33, ref v, 4); } redondas.Clear(); }
        public void Redondea(IntPtr h) { Redondear(h); } // Para la prueba.
        public void PonerRedondas(bool si) { aj.Redondas = si; if (si) Refrescar(); else SinRedondear(); PonerGrandes(); }
    }

    static partial class Programa
    {
        // Abre ventanas de prueba sobre un fondo liso y mira, cuadro a cuadro, cuanta pantalla ocupan: tienen que crecer desde el dock sin asomarse antes.
        static void PruebaAbrir(Dock d, string dir)
        {
            Naciente.Diario = new List<string>(); Directory.CreateDirectory(dir); string vacia = Path.Combine(dir, "carpeta de prueba"); Directory.CreateDirectory(vacia); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Form f = new Form(); f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.Manual; f.Bounds = Screen.PrimaryScreen.WorkingArea; f.BackColor = Color.FromArgb(200, 60, 160); f.ShowInTaskbar = false; Rectangle z = f.Bounds; IntPtr h = IntPtr.Zero; Form cuadrada = null;
            HashSet<IntPtr> antes = new HashSet<IntPtr>(); Func<IntPtr> nueva = delegate { foreach (IntPtr v in Win.VentanasDeApps()) if (!antes.Contains(v)) return v; return IntPtr.Zero; };
            Action<string, Action> prueba = delegate(string t, Action abre)
            {
                List<string> l = new List<string>(); List<double> area = new List<double>(); List<Bitmap> fotos = new List<Bitmap>(); List<long> horas = new List<long>(); bool para = false; Thread hilo = null; int c0 = 0, t0 = 0;
                en(500, delegate
                {
                    Win.AlFrente(f.Handle); antes = new HashSet<IntPtr>(Win.VentanasDeApps()); c0 = d.GenioDe.Hechos; t0 = Naciente.Tarde;
                    hilo = new Thread((ThreadStart)delegate
                    {
                        Stopwatch r = Stopwatch.StartNew(); using (Bitmap b = new Bitmap(z.Width / 8, z.Height / 8, PixelFormat.Format32bppRgb)) using (Graphics g = Graphics.FromImage(b)) while (!para)
                        {
                            IntPtr de = GetDC(IntPtr.Zero), a = g.GetHdc(); SetStretchBltMode(a, 3); StretchBlt(a, 0, 0, b.Width, b.Height, de, z.X, z.Y, z.Width, z.Height, 0xCC0020); g.ReleaseHdc(a); ReleaseDC(IntPtr.Zero, de); long ms = r.ElapsedMilliseconds;
                            BitmapData q = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); int n = 0; byte[] y = new byte[q.Stride * b.Height]; Marshal.Copy(q.Scan0, y, 0, y.Length); b.UnlockBits(q); for (int i = 0; i < y.Length; i += 4) if (Math.Abs(y[i] - 160) + Math.Abs(y[i + 1] - 60) + Math.Abs(y[i + 2] - 200) > 40) n++;
                            area.Add(400.0 * n / y.Length); horas.Add(ms); if (fotos.Count < 400) fotos.Add((Bitmap)b.Clone());
                        }
                    }); hilo.IsBackground = true; hilo.Start();
                });
                en(300, abre); en(3000, delegate { para = true; hilo.Join(); h = nueva(); });
                en(50, delegate
                {
                    double suelo = area[0], fin = area[area.Count - 1] - suelo; int i0 = area.FindIndex(delegate(double v) { return v - suelo > .15; }), i1 = -1; double baja = 0, salto = 0, tope = 0; if (fin < 1) i0 = -1;
                    if (i0 >= 0) for (int i = i0; i < area.Count; i++) { double v = (area[i] - suelo) / fin; if (i > i0) salto = Math.Max(salto, v - (area[i - 1] - suelo) / fin); baja = Math.Max(baja, tope - v); tope = Math.Max(tope, v); if (v > .97 && i1 < 0) i1 = i; }
                    if (Naciente.Tarde > t0) { log.AppendLine((h != IntPtr.Zero && !Naciente.Tapada(h) && baja < .08 ? "Bien" : "MAL") + ", " + t + ": contesta tarde (" + Naciente.Tardo.ToString("0") + " ms) y se abre sin efecto y sin parpadeo"); foreach (Bitmap b in fotos) b.Dispose(); return; }
                    bool bien = i0 >= 0 && i1 > i0 && horas[i1] - horas[i0] > 150 && baja < .08 && d.GenioDe.Hechos > c0 && h != IntPtr.Zero && !Naciente.Tapada(h); log.AppendLine((bien ? "Bien" : "MAL") + ", " + t + ": " + (i0 < 0 ? "no se vio" : "crece durante " + (horas[Math.Max(i0, i1)] - horas[i0]) + " ms en " + (i1 - i0) + " fotos, el mayor salto " + (salto * 100).ToString("0") + " %, lo que retrocede " + (baja * 100).ToString("0") + " %") + ", vuelos " + (d.GenioDe.Hechos - c0) + ", tapada a los " + Naciente.Tardo.ToString("0") + " ms, ventana devuelta " + !Naciente.Tapada(h) + ", estilo " + ((long)Win.GetWindowLongPtr(h, -20) & 0x80000));
                    if (i0 >= 0) using (Bitmap tira = new Bitmap(4 * 330, 3 * 190)) using (Graphics g = Graphics.FromImage(tira)) { int hasta = Math.Max(i1, i0 + 11); for (int k = 0; k < 12; k++) { int i = Math.Min(fotos.Count - 1, Math.Max(0, i0 - 1 + k * (hasta + 1 - i0) / 11)); g.DrawImage(fotos[i], k % 4 * 330, k / 4 * 190, 320, 180); } tira.Save(Path.Combine(dir, t.Replace(" ", "-") + ".png")); } foreach (Bitmap b in fotos) b.Dispose();
                });
            };
            Action cierra = delegate { en(100, delegate { if (h != IntPtr.Zero) Win.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }); en(1500, delegate { }); };
            en(6500, delegate { f.Show(); }); prueba("Mapa de caracteres", delegate { Process.Start("charmap.exe").Dispose(); }); cierra(); prueba("Explorador", delegate { Process.Start("explorer.exe", "\"" + vacia + "\"").Dispose(); }); cierra();
            en(1, delegate { }); prueba("Explorador otra vez", delegate { Process.Start("explorer.exe", "\"" + vacia + "\"").Dispose(); });
            cierra(); prueba("Calculadora", delegate { Process.Start("explorer.exe", "shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App").Dispose(); }); cierra(); prueba("Paint", delegate { Process.Start("mspaint.exe").Dispose(); }); cierra(); prueba("Terminal", delegate { Process.Start("cmd.exe").Dispose(); }); cierra();
            App nav = d.Iconos.Find(delegate(App q) { string[] v = Dock.Navega(q); return v != null && v.Length > 1 && v[0].StartsWith("--"); }); if (nav != null)
            {
                string perfil = "--user-data-dir=\"" + Path.Combine(dir, "perfil") + "\" --no-first-run --no-default-browser-check --remote-debugging-port=9339 "; Func<int> hojas = delegate { try { using (System.Net.WebClient w = new System.Net.WebClient()) { string q = w.DownloadString("http://127.0.0.1:9339/json"); int n = 0, i = -1; while ((i = q.IndexOf("\"type\": \"page\"", i + 1)) >= 0) n++; return n; } } catch (Exception) { return -1; } }; int eran = 0, con = 0;
                prueba("Navegador", delegate { Process.Start(nav.Exe, perfil + "about:blank").Dispose(); }); en(300, delegate { eran = hojas(); con = Win.VentanasDeApps().FindAll(delegate(IntPtr v) { return !antes.Contains(v); }).Count; d.Pestana(h); }); en(1800, delegate { log.AppendLine((hojas() == eran + 1 && Win.VentanasDeApps().FindAll(delegate(IntPtr v) { return !antes.Contains(v); }).Count == con ? "Bien" : "MAL") + ", Nueva pestaña: de " + eran + " a " + hojas() + ", en la misma ventana"); }); cierra(); prueba("Navegador otra vez", delegate { Process.Start(nav.Exe, perfil + "about:blank").Dispose(); }); cierra();
            }
            prueba("Mapa otra vez", delegate { Process.Start("charmap.exe").Dispose(); });
            en(100, delegate { Win.ShowWindow(h, 6); }); en(900, delegate { Win.Activar(h); }); en(900, delegate { log.AppendLine((!Win.IsIconic(h) && !Naciente.Tapada(h) ? "Bien" : "MAL") + ", minimizar y volver despues de abrir"); }); cierra();
            en(200, delegate { cuadrada = new Form(); cuadrada.FormBorderStyle = FormBorderStyle.None; cuadrada.StartPosition = FormStartPosition.Manual; cuadrada.BackColor = Color.Black; cuadrada.ShowInTaskbar = false; cuadrada.Bounds = new Rectangle(500, 300, 500, 400); cuadrada.Show(); d.Redondea(cuadrada.Handle); });
            en(500, delegate { log.AppendLine((Rosa(500, 300) ? "Bien" : "MAL") + ", una ventana cuadrada queda redonda"); cuadrada.Bounds = Screen.PrimaryScreen.Bounds; cuadrada.TopMost = true; d.Redondea(cuadrada.Handle); }); en(500, delegate { int by = Screen.PrimaryScreen.Bounds.Bottom - 1, bx = Screen.PrimaryScreen.Bounds.Right - 1; log.AppendLine((Rosa(0, by) == Rosa(20, by - 20) && Rosa(bx, by) == Rosa(bx - 20, by - 20) ? "Bien" : "MAL") + ", a pantalla completa no se redondea: esquinas " + Rosa(0, by) + Rosa(bx, by) + ", dentro " + Rosa(20, by - 20) + Rosa(bx - 20, by - 20)); cuadrada.Close(); });
            // Muchas seguidas, sin nadie mirando la pantalla: cuantas salen con su efecto.
            int h0 = 0, tn = 0; List<Process> varias = new List<Process>(); en(500, delegate { h0 = d.GenioDe.Hechos; tn = Naciente.Tarde; }); for (int i = 0; i < 4; i++) en(650, delegate { varias.Add(Process.Start("charmap.exe")); });
            en(1500, delegate { int hechas = d.GenioDe.Hechos - h0; bool tapadas = false; foreach (Process p in varias) { p.Refresh(); if (p.MainWindowHandle == IntPtr.Zero || Naciente.Tapada(p.MainWindowHandle)) tapadas = true; } log.AppendLine((hechas + Naciente.Tarde - tn >= 4 && !tapadas ? "Bien" : "MAL") + ", cuatro seguidas: con efecto " + hechas + ", sin el por llegar tarde " + (Naciente.Tarde - tn) + ", todas a la vista " + !tapadas); foreach (Process p in varias) { p.CloseMainWindow(); p.Dispose(); } });
            en(900, delegate { d.PonerApertura(false); }); en(300, delegate { Process.Start("charmap.exe").Dispose(); antes = new HashSet<IntPtr>(Win.VentanasDeApps()); }); en(200, delegate { }); en(900, delegate { h = nueva(); log.AppendLine((h != IntPtr.Zero && !Naciente.Tapada(h) ? "Bien" : "MAL") + ", apagado en Ajustes: Windows la abre a su manera"); }); cierra();
            // Que ofrece el boton derecho. No se escribe el titulo de ninguna ventana ni documento.
            en(300, delegate { bool ajeno = false; foreach (App a in d.Iconos.ToArray()) { string o = d.OpcionesDe(a); if (o.Contains("Vitral")) ajeno = true; if (a.Accion != null || a.Dentro != null || a.Grupo != null || Dock.Navega(a) != null || a.Nombre.StartsWith("Explorador")) log.AppendLine("  " + a.Nombre + ": " + o); } log.AppendLine((ajeno ? "MAL" : "Bien") + ", nada de Vitral en el menu de los iconos"); });
            en(300, delegate { d.HojaDe.Cerrar(); }); en(600, delegate { d.Menu(null); }); en(400, delegate { log.AppendLine((!d.HojaDe.Abierta ? "Bien" : "MAL") + ", en lo vacio del dock no sale menu"); });
            en(100, delegate { File.WriteAllLines(Path.Combine(dir, "diario.txt"), Naciente.Diario.ToArray(), Encoding.UTF8); });
            en(200, delegate { f.Close(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString() + "Fallo del efecto: <" + d.GenioDe.Fallo + ">\r\n", Encoding.UTF8); d.Despedir(); }); Correr(pasos, log, dir);
        }
        static bool Rosa(int x, int y) { using (Bitmap b = new Bitmap(1, 1)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(x, y, 0, 0, new Size(1, 1)); Color c = b.GetPixel(0, 0); return c.R + c.G + c.B > 60; } }
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc); [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int m); [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr a, int x, int y, int w, int h, IntPtr b, int x2, int y2, int w2, int h2, int op);
    }
}