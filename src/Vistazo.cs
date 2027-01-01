using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Windows.Data.Pdf;
using Windows.Storage.Streams;

namespace DockPropio
{
    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServicios { [PreserveSig] int QueryService(ref Guid s, ref Guid i, out IntPtr r); }

    // Lo que hay que ensenar de un archivo, ya preparado en otro hilo.
    sealed class Previa { public string Ruta, Nombre, Detalle = "", Nota = ""; public Bitmap Imagen; public bool EsIcono; public List<string> Lineas; public int Pagina, Paginas; }

    // Vista rapida: Espacio sobre un archivo del Explorador o del escritorio. No quita el teclado al Explorador, asi que las flechas siguen eligiendo alli.
    sealed class Vistazo : Contenido
    {
        [StructLayout(LayoutKind.Sequential)] struct Hilo { public int N, Flags; public IntPtr Activa, Foco, Captura, Menu, Mueve, Cursor; public Win.RECT R; }
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint hilo, ref Hilo h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr tras, string c, string t);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string r, IntPtr b, ref Guid iid, out IntPtr s);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr StrFormatByteSizeW(long n, StringBuilder s, int t);
        static bool DeExplorador(IntPtr f) { string c = Win.Clase(f); return c == "CabinetWClass" || c == "Progman" || c == "WorkerW"; }
        // Solo con el teclado en la lista de archivos: al escribir un nombre o una busqueda, el espacio es un espacio.
        public static bool EnArchivos()
        {
            IntPtr f = Win.GetForegroundWindow(); if (!DeExplorador(f)) return false; uint p; Hilo h = new Hilo(); h.N = Marshal.SizeOf(typeof(Hilo)); if (!GetGUIThreadInfo(Win.GetWindowThreadProcessId(f, out p), ref h) || (h.Flags & 0x14) != 0) return false; string c = Win.Clase(h.Foco); return c == "DirectUIHWND" || c == "SysListView32";
        }
        static IntPtr Pestana(object w)
        {
            Guid s = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), i = new Guid("000214E2-0000-0000-C000-000000000046"); IntPtr b; IServicios q = w as IServicios; if (q == null || q.QueryService(ref s, ref i, out b) < 0) return IntPtr.Zero; IntPtr h = IntPtr.Zero; unsafe { Com.L(b, 3, (long)&h); } Marshal.Release(b); return h;
        }
        public static string Seleccion(IntPtr f)
        {
            try
            {
                dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")), ws = sh.Windows(), d = null; string c = Win.Clase(f);
                if (c == "CabinetWClass") { IntPtr t = FindWindowEx(f, IntPtr.Zero, "ShellTabWindowClass", null); for (int i = 0; i < (int)ws.Count; i++) { dynamic w = ws.Item(i); if (w == null || Convert.ToInt64((object)w.HWND) != (long)f) continue; if (t != IntPtr.Zero && Pestana((object)w) != t) continue; d = w; break; } }
                else { object[] a = { 0, null, 8, 0, 1 }; System.Reflection.ParameterModifier m = new System.Reflection.ParameterModifier(5); m[3] = true; d = ((object)ws).GetType().InvokeMember("FindWindowSW", System.Reflection.BindingFlags.InvokeMethod, null, (object)ws, a, new[] { m }, null, null); }
                if (d == null) return null; dynamic e = d.Document.SelectedItems(); if ((int)e.Count == 0) return null; string r = (string)e.Item(0).Path; return File.Exists(r) || Directory.Exists(r) ? r : null;
            }
            catch (Exception) { return null; } // El Explorador se cerro o esta ocupado.
        }

        readonly double e; readonly Grafico g; readonly Control hilo; readonly Func<Rectangle> pantalla; Previa ver; Textura imagen; double baja; volatile int vez; volatile int quierePagina = -1; volatile string ahora; public Action Cerrar, Mostrar;
        public Vistazo(Grafico g, double escala, Control hilo, Func<Rectangle> pantalla) { this.g = g; e = escala; this.hilo = hilo; this.pantalla = pantalla; }
        public Previa Viendo { get { return ver; } }
        void En(Action a) { try { hilo.BeginInvoke(a); } catch (InvalidOperationException) { } }
        // Mira que archivo esta elegido mientras el panel siga abierto. Si al empezar no hay ninguno, devuelve el espacio al Explorador.
        public void Empezar(IntPtr f, Action nada)
        {
            int yo = ++vez; ahora = null; quierePagina = -1; Rectangle p = pantalla(); int tw = (int)(p.Width * .6), th = (int)(p.Height * .66);
            Thread t = new Thread(delegate()
            {
                PdfDocument pdf = null; bool primera = true; try {
                while (yo == vez)
                {
                    if (Win.GetForegroundWindow() != f) { if (!primera) { En(delegate { if (yo == vez) Cerrar(); }); return; } }
                    string r = Seleccion(f); if (r == null) { if (primera) { En(nada); return; } }
                    else if (r != ahora) { ahora = r; quierePagina = -1; pdf = null; Previa v = Leer(r, tw, th, ref pdf); primera = false; En(delegate { if (yo == vez) Poner(v); else if (v.Imagen != null) v.Imagen.Dispose(); }); }
                    int q = quierePagina; if (q >= 0 && pdf != null) { quierePagina = -1; try { Bitmap b = Pagina(pdf, q, tw, th); En(delegate { if (yo != vez || ver == null) { b.Dispose(); return; } ver.Pagina = q; Cambiar(b); }); } catch (Exception) { } }
                    for (int i = 0; i < 8 && yo == vez && quierePagina < 0; i++) Thread.Sleep(25);
                } } catch (Exception x) { Firme.Apuntar(x); if (primera) En(nada); }
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
        }
        void Cambiar(Bitmap b) { Grafico.Soltar(ref imagen); if (b != null) { imagen = g.DesdeImagen(b); b.Dispose(); } if (H != null) H.Despertar(); }
        void Poner(Previa v) { ver = v; baja = 0; Cambiar(v.Imagen); v.Imagen = null; Mostrar(); }
        static string Peso(long n) { StringBuilder s = new StringBuilder(40); StrFormatByteSizeW(n, s, 40); return s.ToString(); }
        static bool En_(string x, string l) { return (" " + l + " ").Contains(" " + x + " "); }
        public static Previa Leer(string r, int tw, int th, ref PdfDocument pdf)
        {
            Previa v = new Previa(); v.Ruta = r; v.Nombre = Path.GetFileName(r.TrimEnd('\\')); if (v.Nombre == "") v.Nombre = r; string x = Path.GetExtension(r).ToLowerInvariant().TrimStart('.'); bool dir = Directory.Exists(r);
            try
            {
                if (dir) { int n = 0; foreach (string s in Directory.EnumerateFileSystemEntries(r)) if (++n == 5000) break; v.Detalle = n == 0 ? "Carpeta vacía" : n == 1 ? "1 elemento" : n == 5000 ? "Más de 5000 elementos" : n + " elementos"; }
                else
                {
                    FileInfo f = new FileInfo(r); v.Detalle = Peso(f.Length) + " · " + f.LastWriteTime.ToString("d MMM yyyy") + ", " + f.LastWriteTime.ToString("t"); if (((int)f.Attributes & 0x441000) != 0) v.Nota = "Está en la nube: ábrelo para descargarlo";
                    else if (En_(x, "jpg jpeg jfif png gif bmp tif tiff ico")) { v.Imagen = Foto(r, tw, th, v); }
                    else if (x == "pdf" && f.Length < 150000000) { pdf = Abrir(r); v.Paginas = (int)pdf.PageCount; v.Imagen = Pagina(pdf, 0, tw, th); }
                    else if (f.Length > 0 && f.Length < 50000000 && !En_(x, "exe dll zip rar 7z mp3 mp4 mkv avi mov webm webp heic avif docx xlsx pptx msi iso")) v.Lineas = Texto(r);
                    if (v.Imagen == null && v.Lineas == null && v.Nota == "") v.Imagen = Miniatura(r, Math.Min(1200, Math.Min(tw, th)));
                }
            }
            catch (Exception z) { v.Nota = z is UnauthorizedAccessException ? "Sin permiso para verlo" : "No se puede ver por dentro"; }
            if (v.Imagen == null && v.Lineas == null) { v.EsIcono = true; v.Imagen = Win.Icono(r); } return v;
        }
        // Una vista pequena de un archivo, o null si no tiene.
        public static Bitmap Pequena(string r, int lado) { string x = Path.GetExtension(r).ToLowerInvariant().TrimStart('.'); if (En_(x, "jpg jpeg jfif png gif bmp")) try { return Foto(r, lado, lado, new Previa()); } catch (Exception) { } return Miniatura(r, lado); }
        public static Bitmap Encajar(Image i, int tw, int th)
        {
            double k = Math.Min(1, Math.Min(tw / (double)i.Width, th / (double)i.Height)); int w = Math.Max(1, (int)(i.Width * k)), h = Math.Max(1, (int)(i.Height * k)); Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(i, new Rectangle(0, 0, w, h)); } return b;
        }
        static Bitmap Foto(string r, int tw, int th, Previa v)
        {
            using (FileStream f = new FileStream(r, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (Image i = Image.FromStream(f, false, false))
            {
                foreach (PropertyItem p in i.PropertyItems) if (p.Id == 0x112 && p.Value.Length > 0) { int o = p.Value[0]; if (o == 3) i.RotateFlip(RotateFlipType.Rotate180FlipNone); else if (o == 6) i.RotateFlip(RotateFlipType.Rotate90FlipNone); else if (o == 8) i.RotateFlip(RotateFlipType.Rotate270FlipNone); }
                v.Detalle = i.Width + " × " + i.Height + " · " + v.Detalle; return Encajar(i, tw, th);
            }
        }
        static T Espera<T>(Windows.Foundation.IAsyncOperation<T> o) { return Centro.Tarea(o).Result; }
        // Se copia a memoria para no dejar el archivo ocupado.
        static PdfDocument Abrir(string r)
        {
            byte[] d; using (FileStream f = new FileStream(r, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { d = new byte[f.Length]; int n = 0, q; while (n < d.Length && (q = f.Read(d, n, d.Length - n)) > 0) n += q; }
            InMemoryRandomAccessStream s = new InMemoryRandomAccessStream(); DataWriter w = new DataWriter(s); w.WriteBytes(d); Espera<uint>(w.StoreAsync()); w.DetachStream(); s.Seek(0); return Espera(PdfDocument.LoadFromStreamAsync(s));
        }
        static Bitmap Pagina(PdfDocument p, int n, int tw, int th)
        {
            using (PdfPage g = p.GetPage((uint)n)) using (InMemoryRandomAccessStream s = new InMemoryRandomAccessStream())
            {
                double k = Math.Min(tw / g.Size.Width, th / g.Size.Height); PdfPageRenderOptions o = new PdfPageRenderOptions(); o.DestinationWidth = (uint)(g.Size.Width * k); o.DestinationHeight = (uint)(g.Size.Height * k);
                Windows.Foundation.IAsyncAction a = g.RenderToStreamAsync(s, o); using (ManualResetEvent ya = new ManualResetEvent(false)) { a.Completed = delegate { ya.Set(); }; if (!ya.WaitOne(15000)) throw new TimeoutException(); } a.GetResults();
                byte[] d = new byte[s.Size]; using (DataReader r = new DataReader(s.GetInputStreamAt(0))) { Espera<uint>(r.LoadAsync((uint)s.Size)); r.ReadBytes(d); } using (MemoryStream m = new MemoryStream(d)) using (Bitmap b = new Bitmap(m)) return Encajar(b, tw, th);
            }
        }
        // Null si por dentro no es texto.
        static List<string> Texto(string r)
        {
            byte[] d = new byte[262144]; int n; long total; using (FileStream f = new FileStream(r, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { total = f.Length; n = f.Read(d, 0, d.Length); }
            string s; if (n > 1 && d[0] == 0xFF && d[1] == 0xFE) s = Encoding.Unicode.GetString(d, 2, n - 2); else if (n > 1 && d[0] == 0xFE && d[1] == 0xFF) s = Encoding.BigEndianUnicode.GetString(d, 2, n - 2);
            else
            {
                int raros = 0; for (int i = 0; i < n; i++) { if (d[i] == 0) return null; if (d[i] < 32 && d[i] != 9 && d[i] != 10 && d[i] != 13 && d[i] != 12) raros++; } if (raros * 50 > n) return null; int fin = n; if (total > n) while (fin > n - 4 && fin > 0 && d[fin - 1] >= 0x80) fin--;
                try { s = new UTF8Encoding(false, true).GetString(d, 0, fin); } catch (ArgumentException) { s = Encoding.Default.GetString(d, 0, n); }
            }
            List<string> l = new List<string>(); foreach (string q in s.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')) { string t = q.Replace("\t", "    ").Replace("\f", ""); l.Add(t.Length > 220 ? t.Substring(0, 220) : t); if (l.Count == 6000) break; } return l;
        }
        // La miniatura que prepara Windows: el primer cuadro de un video, la portada de un documento...
        unsafe static Bitmap Miniatura(string r, int lado)
        {
            Guid g = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"); IntPtr f, hb; if (SHCreateItemFromParsingName(r, IntPtr.Zero, ref g, out f) < 0) return null; int hr = Com.L(f, 3, ((long)lado << 32) | (uint)lado, 8, (long)&hb); Com.Soltar(ref f); if (hr < 0) return null;
            try { using (Bitmap b = Image.FromHbitmap(hb)) return Encajar(b, lado, lado); } finally { DeleteObject(hb); }
        }

        const double Cabeza = 58, Renglon = 18; const int Filas = 30; bool ConFoto { get { return ver != null && !ver.EsIcono && ver.Lineas == null && imagen.Ver != IntPtr.Zero; } }
        public override bool Flota { get { return true; } }
        public override bool Continuo { get { return true; } }
        public override double Esquina { get { return 26; } }
        public override double Ancho { get { return ver == null ? 460 * e : ver.Lineas != null ? 800 * e : ConFoto ? Math.Max(420 * e, imagen.Ancho + 28 * e) : 460 * e; } }
        public override double Alto { get { return ver == null ? 200 * e : ver.Lineas != null ? (Cabeza + 28 + Math.Max(6, Math.Min(Filas, ver.Lineas.Count)) * Renglon) * e : ConFoto ? Math.Max(120 * e, imagen.Alto) + (Cabeza + 14) * e : 236 * e; } }
        public override void AlAbrir() { TeclaWin.Mirando = true; }
        public override void AlCerrar() { TeclaWin.Mirando = false; vez++; }
        public override void Rueda(int d)
        {
            if (ver == null) return; if (ver.Lineas != null) baja = Math.Max(0, Math.Min(Math.Max(0, ver.Lineas.Count - Filas), baja - d / 40)); else if (ver.Paginas > 1) Pasar(d > 0 ? -1 : 1);
        }
        public void Pasar(int n) { int q = (quierePagina >= 0 ? quierePagina : ver.Pagina) + n; if (q >= 0 && q < ver.Paginas) quierePagina = q; }
        public override void Pintar(double x, double y, double op)
        {
            if (ver == null) return; double W = Ancho, m = 14 * e, cy = y + 29 * e, b = 30 * e, bx = x + W - m - b; H.Boton("cerrar", bx, cy - b / 2, b, b, b / 2, .10, op, H.Cerrar); H.Simbolo("\uE711", 11, bx + b / 2, cy, op); double aw = 66 * e; bx -= aw + 8 * e;
            string r = ver.Ruta; H.Boton("abrir", bx, cy - b / 2, aw, b, b / 2, .10, op, delegate { H.Cerrar(); try { System.Diagnostics.Process.Start(r); } catch (Exception z) { Programa.Avisar("No se pudo abrir " + Path.GetFileName(r), z.Message); } }); H.Texto("Abrir", 12.5, aw, bx + aw / 2, cy, .5, op); double tope = bx - x - 30 * e;
            H.Texto(ver.Nombre, 14, tope, x + 18 * e, cy - 9 * e, 0, op); H.Texto(ver.Paginas > 1 ? "Página " + (ver.Pagina + 1) + " de " + ver.Paginas + " · " + ver.Detalle : ver.Detalle, 11.5, tope, x + 18 * e, cy + 10 * e, 0, .6 * op); double top = y + Cabeza * e;
            if (ver.Lineas != null)
            {
                double h = Alto - (Cabeza + 14) * e; H.Fondo(x + m, top, W - 2 * m, h, 16 * e, .5 * op, Grafico.Pozo); int d = (int)baja, n = Math.Min(Filas, ver.Lineas.Count - d); for (int i = 0; i < n; i++) if (ver.Lineas[d + i] != "") H.Texto(ver.Lineas[d + i], 13, W - 2 * m - 34 * e, x + m + 12 * e, top + (7 + Renglon * (i + .5)) * e, 0, .95 * op, "Consolas");
                if (ver.Lineas.Count > Filas) { double bh = Math.Max(24 * e, h * Filas / ver.Lineas.Count); H.Fondo(x + W - m - 9 * e, top + (h - bh) * baja / (ver.Lineas.Count - Filas), 4 * e, bh, 2 * e, .35 * op, null); }
            }
            else if (ConFoto) H.G.Pieza(imagen, Math.Round(x + (W - imagen.Ancho) / 2), Math.Round(top + (Alto - (Cabeza + 14) * e - imagen.Alto) / 2), imagen.Ancho, imagen.Alto, 0, op, 1);
            else { double k = 116 * e; if (imagen.Ver != IntPtr.Zero) H.G.Pieza(imagen, x + (W - k) / 2, top + 10 * e, k, k, 0, op, 1); if (ver.Nota != "") H.Texto(ver.Nota, 12.5, W - 2 * m, x + W / 2, top + 148 * e, .5, .7 * op); }
        }
    }

    sealed partial class Dock
    {
        Vistazo vistazo; public Vistazo VistazoDe { get { return vistazo; } }
        void PrepararVistazo()
        {
            vistazo = new Vistazo(g, escala, entrada, delegate { return monitor; }); vistazo.Cerrar = delegate { if (HojaAbierta && hoja.Actual == vistazo) hoja.Cerrar(); };
            // Al pasar a otro archivo cambia de tamano y se vuelve a centrar.
            vistazo.Mostrar = delegate { double y = Techo_ + Math.Max(12 * escala, (Suelo - Techo_ - vistazo.Alto) / 2); if (HojaAbierta && hoja.Actual == vistazo) hoja.Centrar(monitor.X + monitor.Width / 2, y); else { CerrarPanel(); CerrarGlobo(); hoja.Abrir(vistazo, monitor.X + monitor.Width / 2, y, monitor, true, false); } };
        }
        void Mirar(int q) { if (HojaAbierta && hoja.Actual == vistazo) { hoja.Cerrar(); return; } if (q == 27) return; vistazo.Empezar(Win.GetForegroundWindow(), delegate { TeclaWin.Devolver(0x20); }); }
    }

    static partial class Programa
    {
        // Abre una ventana del Explorador en una carpeta de prueba, y al terminar la cierra.
        static void PruebaVistazo(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; Vistazo v = d.VistazoDe; string c = Path.Combine(dir, "Vistazo de prueba"); Directory.CreateDirectory(c); IntPtr f = IntPtr.Zero; List<IntPtr> yaEstaban = new List<IntPtr>();
            using (Bitmap b = new Bitmap(1600, 1000)) { using (Graphics g = Graphics.FromImage(b)) using (var s = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0, 0), new Point(1600, 1000), Color.Gold, Color.MediumPurple)) g.FillRectangle(s, 0, 0, 1600, 1000); b.Save(Path.Combine(c, "1 foto.png")); }
            StringBuilder t = new StringBuilder("// Texto de prueba: áéíóú ñ\n"); for (int i = 1; i < 200; i++) t.Append("línea ").Append(i).Append("\tcon tabulador\n"); File.WriteAllText(Path.Combine(c, "2 texto.cs"), t.ToString()); Pdf(Path.Combine(c, "3 documento.pdf")); Directory.CreateDirectory(Path.Combine(c, "0 carpeta")); File.WriteAllBytes(Path.Combine(c, "4 datos.bin"), new byte[5000]);
            Func<string> que = delegate { Previa p = v.Viendo; return p == null ? "nada" : p.Nombre + " [" + p.Detalle.Split('·')[0].Trim() + (p.Paginas > 0 ? ", página " + (p.Pagina + 1) + " de " + p.Paginas : "") + (p.Lineas != null ? ", líneas " + p.Lineas.Count : "") + (p.EsIcono ? ", icono" : "") + "]"; }; Func<string> como = delegate { return "abierto " + (h.Abierta && h.Actual == v) + ", " + que() + ", el Explorador sigue delante " + (Win.GetForegroundWindow() == f); };
            en(5000, delegate { yaEstaban = Win.VentanasDeApps(); System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + Path.Combine(c, "1 foto.png") + "\""); });
            en(3500, delegate { foreach (IntPtr q in Win.VentanasDeApps()) if (!yaEstaban.Contains(q) && Win.Clase(q) == "CabinetWClass" && Win.Titulo(q).StartsWith("Vistazo de prueba")) f = q; if (f == IntPtr.Zero) throw new InvalidOperationException("no se abrió la carpeta"); Win.AlFrente(f); });
            en(900, delegate { log.AppendLine("Teclado en la lista de archivos: " + Vistazo.EnArchivos() + ", elegido <" + Path.GetFileName(Vistazo.Seleccion(f) ?? "") + ">"); TeclaWin.Simular(0x20); }); en(1700, delegate { log.AppendLine("Espacio: " + como()); h.Cuadro(Path.Combine(dir, "foto.png")); TeclaWin.Simular(0x28); });
            en(1500, delegate { log.AppendLine("Flecha abajo: " + como()); v.Rueda(-1200); h.Cuadro(null); h.Cuadro(Path.Combine(dir, "texto.png")); TeclaWin.Simular(0x28); }); en(1700, delegate { log.AppendLine("Otra: " + como()); h.Cuadro(Path.Combine(dir, "pdf.png")); v.Rueda(-120); }); en(900, delegate { log.AppendLine("Girar la rueda: " + que()); TeclaWin.Simular(0x28); });
            en(1500, delegate { log.AppendLine("Otra: " + como()); h.Cuadro(Path.Combine(dir, "datos.png")); TeclaWin.Simular(0x1B); }); en(900, delegate { log.AppendLine("Esc: abierto " + h.Abierta); TeclaWin.Simular(0x24); }); en(500, delegate { TeclaWin.Simular(0x20); }); en(1500, delegate { log.AppendLine("Carpeta: " + como()); TeclaWin.Simular(0x20); }); en(900, delegate { log.AppendLine("Espacio otra vez: abierto " + h.Abierta); TeclaWin.Simular(0x71); });
            en(900, delegate { log.AppendLine("Cambiando un nombre, el espacio es del Explorador: " + !Vistazo.EnArchivos()); TeclaWin.Simular(0x1B); }); en(500, delegate { Win.PostMessage(f, 0x10, IntPtr.Zero, IntPtr.Zero); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // Un PDF minimo de dos paginas.
        static void Pdf(string f)
        {
            string[] o = { "<</Type/Catalog/Pages 2 0 R>>", "<</Type/Pages/Kids[3 0 R 4 0 R]/Count 2>>", "<</Type/Page/Parent 2 0 R/MediaBox[0 0 595 842]/Contents 5 0 R/Resources<</Font<</F 7 0 R>>>>>>", "<</Type/Page/Parent 2 0 R/MediaBox[0 0 595 842]/Contents 6 0 R/Resources<</Font<</F 7 0 R>>>>>>", "", "", "<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>" };
            for (int i = 0; i < 2; i++) { string s = "BT /F 40 Tf 80 700 Td (Pagina " + (i + 1) + ") Tj ET"; o[4 + i] = "<</Length " + s.Length + ">>stream\n" + s + "\nendstream"; } StringBuilder b = new StringBuilder("%PDF-1.4\n"); List<int> p = new List<int>(); for (int i = 0; i < o.Length; i++) { p.Add(b.Length); b.Append(i + 1).Append(" 0 obj").Append(o[i]).Append("endobj\n"); }
            int x = b.Length; b.Append("xref\n0 8\n0000000000 65535 f \n"); foreach (int i in p) b.Append(i.ToString("0000000000")).Append(" 00000 n \n"); b.Append("trailer<</Size 8/Root 1 0 R>>\nstartxref\n").Append(x).Append("\n%%EOF"); File.WriteAllText(f, b.ToString(), Encoding.ASCII);
        }
    }
}