using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Foto fija de una pantalla, oscurecida, sobre la que se elige que recortar. Las coordenadas son las de esa pantalla.
    sealed class Lamina : Form
    {
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
        readonly Bitmap foto, oscura; Bitmap propia; readonly List<KeyValuePair<IntPtr, Rectangle>> ventanas = new List<KeyValuePair<IntPtr, Rectangle>>(); readonly float e; readonly Font letra;
        public readonly Rectangle Pantalla; public bool Simulado, Fija; public int Modo; Rectangle sel, origen; Point inicio; int asa = -1; bool tira; public Action Cambia, Copiar, Guardar, Dejar;
        public Lamina(Bitmap foto, Rectangle pantalla, float escala)
        {
            this.foto = foto; Pantalla = pantalla; e = escala; letra = new Font("Segoe UI Semibold", 12 * e, GraphicsUnit.Pixel);
            oscura = new Bitmap(foto.Width, foto.Height, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(oscura)) { g.DrawImageUnscaled(foto, 0, 0); using (Brush b = new SolidBrush(Color.FromArgb(120, 6, 8, 12))) g.FillRectangle(b, 0, 0, foto.Width, foto.Height); }
            // Se apuntan ahora: la foto ya no cambia aunque las ventanas se muevan.
            foreach (IntPtr h in Win.VentanasDeApps()) if (!Win.IsIconic(h)) { Rectangle r = Win.Marco(h); r.Offset(-pantalla.X, -pantalla.Y); if (r.Width > 20 && r.Height > 20 && r.IntersectsWith(new Rectangle(Point.Empty, pantalla.Size))) ventanas.Add(new KeyValuePair<IntPtr, Rectangle>(h, r)); }
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; TopMost = true; KeyPreview = true; Text = Programa.Nombre; Bounds = pantalla; Cursor = Cursors.Cross; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80; return p; } }
        public Rectangle Elegida { get { return sel; } }
        void Poner(Rectangle r) { if (r == sel) return; Rectangle a = sel; sel = r; Sucia(a); Sucia(r); }
        void Sucia(Rectangle r) { if (r.IsEmpty) return; r.Inflate((int)(150 * e), (int)(40 * e)); Invalidate(r); }
        void Fijar(bool si) { if (Fija != si) { Fija = si; Sucia(sel); } Cambia(); }
        void Soltar() { if (propia != null) { propia.Dispose(); propia = null; } }
        public void PonerModo(int m) { Soltar(); Modo = m; tira = false; asa = -1; Cursor = m == 1 ? Cursors.Hand : m == 2 ? Cursors.Default : Cursors.Cross; Poner(m == 2 ? new Rectangle(Point.Empty, Pantalla.Size) : Rectangle.Empty); Fijar(m == 2); }

        // Asas: 0 a 7 en el sentido del reloj desde arriba a la izquierda, 8 dentro.
        Point Asa(int i) { int x = i == 0 || i == 6 || i == 7 ? sel.Left : i == 1 || i == 5 ? sel.Left + sel.Width / 2 : sel.Right, y = i <= 2 ? sel.Top : i == 3 || i == 7 ? sel.Top + sel.Height / 2 : sel.Bottom; return new Point(x, y); }
        int Bajo(Point p)
        {
            if (Modo != 0 || !Fija) return -1; double m = 11 * e; for (int i = 0; i < 8; i++) { Point a = Asa(i); if (Math.Abs(a.X - p.X) <= m && Math.Abs(a.Y - p.Y) <= m) return i; } return sel.Contains(p) ? 8 : -1;
        }
        static Rectangle Entre(int x0, int y0, int x1, int y1) { return Rectangle.FromLTRB(Math.Min(x0, x1), Math.Min(y0, y1), Math.Max(x0, x1), Math.Max(y0, y1)); }
        public void Pulsar(Point p) { if (Modo != 0) return; asa = Bajo(p); inicio = p; origen = sel; tira = true; if (asa < 0) { Poner(Rectangle.Empty); Fijar(false); } }
        public void Mover(Point p)
        {
            if (Modo == 1 && !Fija) { int i = ventanas.FindIndex(delegate(KeyValuePair<IntPtr, Rectangle> v) { return v.Value.Contains(p); }); Poner(i < 0 ? Rectangle.Empty : ventanas[i].Value); return; }
            if (!tira) { if (Modo == 0) { int i = Bajo(p); Cursor = i < 0 ? Cursors.Cross : i == 8 ? Cursors.SizeAll : i == 0 || i == 4 ? Cursors.SizeNWSE : i == 2 || i == 6 ? Cursors.SizeNESW : i == 1 || i == 5 ? Cursors.SizeNS : Cursors.SizeWE; } return; }
            p.X = Math.Max(0, Math.Min(Pantalla.Width, p.X)); p.Y = Math.Max(0, Math.Min(Pantalla.Height, p.Y)); int dx = p.X - inicio.X, dy = p.Y - inicio.Y; Rectangle o = origen;
            if (asa < 0) Poner(Entre(inicio.X, inicio.Y, p.X, p.Y));
            else if (asa == 8) Poner(new Rectangle(Math.Max(0, Math.Min(Pantalla.Width - o.Width, o.X + dx)), Math.Max(0, Math.Min(Pantalla.Height - o.Height, o.Y + dy)), o.Width, o.Height));
            else Poner(Entre(o.Left + (asa == 0 || asa >= 6 ? dx : 0), o.Top + (asa <= 2 ? dy : 0), o.Right + (asa >= 2 && asa <= 4 ? dx : 0), o.Bottom + (asa >= 4 && asa <= 6 ? dy : 0)));
        }
        public void Levantar(Point p)
        {
            if (Modo == 1) { if (!Fija) { Mover(p); if (!sel.IsEmpty) { Tapada(p); Fijar(true); Sucia(sel); } } else { Soltar(); Fijar(false); Mover(p); } return; }
            if (!tira) return; Mover(p); tira = false; asa = -1; if (sel.Width < 5 || sel.Height < 5) { Poner(Rectangle.Empty); Fijar(false); } else Fijar(true);
        }
        // Si otra ventana la tapa o se sale de la pantalla, se le pide a ella misma su dibujo entero.
        void Tapada(Point p)
        {
            Soltar(); int i = ventanas.FindIndex(delegate(KeyValuePair<IntPtr, Rectangle> v) { return v.Value.Contains(p); }); IntPtr h = ventanas[i].Key; bool tapa = !new Rectangle(Point.Empty, Pantalla.Size).Contains(sel);
            for (int k = 0; k < i; k++) tapa |= ventanas[k].Value.IntersectsWith(sel); Win.RECT t; if (!tapa || Win.IsHungAppWindow(h) || !Win.GetWindowRect(h, out t)) return;
            Rectangle m = Win.Marco(h); if (m.Size != sel.Size || t.R <= t.L || t.B <= t.T) return; bool ok;
            using (Bitmap b = new Bitmap(t.R - t.L, t.B - t.T, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); try { ok = PrintWindow(h, dc, 2); } finally { g.ReleaseHdc(dc); } }
                Rectangle q = new Rectangle(m.X - t.L, m.Y - t.T, m.Width, m.Height); q.Intersect(new Rectangle(Point.Empty, b.Size)); if (ok && q.Size == sel.Size && !Lisa(b, q)) propia = b.Clone(q, PixelFormat.Format24bppRgb);
            }
        }
        // Algunos programas no saben dibujarse aparte y devuelven un rectangulo de un solo color.
        static bool Lisa(Bitmap b, Rectangle q) { int c = b.GetPixel(q.X + q.Width / 2, q.Y + q.Height / 2).ToArgb(); for (int y = 0; y < 24; y++) for (int x = 0; x < 24; x++) if (b.GetPixel(q.X + (q.Width - 1) * x / 23, q.Y + (q.Height - 1) * y / 23).ToArgb() != c) return false; return true; }
        public Bitmap Imagen()
        {
            if (propia != null) return (Bitmap)propia.Clone(); Rectangle r = sel; r.Intersect(new Rectangle(Point.Empty, foto.Size)); return foto.Clone(r, PixelFormat.Format24bppRgb);
        }

        protected override void OnMouseDown(MouseEventArgs a) { if (!Simulado && a.Button == MouseButtons.Left) { if (a.Clicks == 2 && Fija && sel.Contains(a.Location)) { tira = false; Copiar(); } else Pulsar(a.Location); } }
        protected override void OnMouseMove(MouseEventArgs a) { if (!Simulado) Mover(a.Location); }
        protected override void OnMouseUp(MouseEventArgs a) { if (Simulado) return; if (a.Button == MouseButtons.Left) Levantar(a.Location); else if (a.Button == MouseButtons.Right) Atras(); }
        public void Atras() { if (Fija && Modo != 2) PonerModo(Modo); else Dejar(); }
        protected override void OnKeyDown(KeyEventArgs a)
        {
            a.Handled = true; if (a.KeyCode == Keys.Escape) Atras(); else if (a.KeyData == Keys.Enter || a.KeyData == (Keys.Control | Keys.C)) { if (Fija) Copiar(); } else if (a.KeyData == (Keys.Control | Keys.S)) { if (Fija) Guardar(); }
        }
        protected override void OnPaint(PaintEventArgs a)
        {
            if (ida) return; Graphics g = a.Graphics; Rectangle c = a.ClipRectangle; g.CompositingMode = CompositingMode.SourceCopy; g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(oscura, c, c, GraphicsUnit.Pixel); if (sel.IsEmpty) return;
            Rectangle s = sel; s.Intersect(c); if (!s.IsEmpty) { if (propia != null) g.DrawImage(propia, s, new Rectangle(s.X - sel.X, s.Y - sel.Y, s.Width, s.Height), GraphicsUnit.Pixel); else g.DrawImage(foto, s, s, GraphicsUnit.Pixel); }
            g.CompositingMode = CompositingMode.SourceOver; g.PixelOffsetMode = PixelOffsetMode.Default; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Color.FromArgb(235, 255, 255, 255), 1.5f * e)) g.DrawRectangle(p, sel.X, sel.Y, sel.Width - 1, sel.Height - 1);
            if (Modo == 0 && Fija) for (int i = 0; i < 8; i++) { Point q = Asa(i); float k = 5 * e; using (Brush b = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillEllipse(b, q.X - k - 1, q.Y - k, 2 * k + 2, 2 * k + 2); g.FillEllipse(Brushes.White, q.X - k, q.Y - k, 2 * k, 2 * k); }
            string t = sel.Width + " × " + sel.Height; SizeF z = g.MeasureString(t, letra); float w = z.Width + 16 * e, h = 24 * e, x = Math.Max(6 * e, Math.Min(Width - w - 6 * e, sel.X)), y = sel.Y - h - 10 * e; if (y < 6 * e) y = Math.Max(6 * e, sel.Y + 12 * e); if (sel.Y < h + 16 * e) x = Math.Min(Width - w - 6 * e, x + 12 * e);
            using (GraphicsPath r = new GraphicsPath()) { r.AddArc(x, y, h, h, 90, 180); r.AddArc(x + w - h, y, h, h, 270, 180); r.CloseFigure(); using (Brush b = new SolidBrush(Color.FromArgb(190, 22, 24, 30))) g.FillPath(b, r); using (Pen p = new Pen(Color.FromArgb(70, 255, 255, 255), e)) g.DrawPath(p, r); }
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.DrawString(t, letra, Brushes.White, x + 8 * e, y + (h - z.Height) / 2);
        }
        bool ida; protected override void Dispose(bool si) { if (ida) return; ida = true; base.Dispose(si); if (si) { foto.Dispose(); oscura.Dispose(); letra.Dispose(); Soltar(); } } // Las fotos, al final: al cerrarse aun puede pedir un dibujo.
    }

    // Barrita de vidrio: primero que recortar, luego que hacer con ello, y al final el resultado.
    sealed class MandosRecorte : Contenido
    {
        static readonly float[] Acento = { .04f, .48f, 1f };
        readonly double e; public int Modo; public bool Lista; public string Hecho = "", Ruta = ""; Textura mini; double miniW, miniH; public Action<int> Elegir; public Action Copiar, Guardar, Cerrar, Carpeta;
        public MandosRecorte(double escala) { e = escala; }
        public override double Alto { get { return 62 * e; } }
        public override double Esquina { get { return 26; } }
        public override bool Continuo { get { return true; } }
        double Largo(string t) { return H.Medida(t, 13, 400 * e) + 50 * e; }
        public override double Ancho
        {
            get
            {
                double w = 12 * e; if (Hecho != "") return (mini.Ver != IntPtr.Zero ? miniW + 12 * e : 30 * e) + H.Medida(Hecho, 13.5, 420 * e) + 40 * e + (Ruta != "" ? Largo("Ver carpeta") + 6 * e : 0);
                foreach (string s in new[] { "Zona", "Ventana", "Pantalla" }) w += Largo(s) + 5 * e; if (Lista) w += 13 * e + Largo("Copiar") + Largo("Guardar") + 10 * e; return w + 53 * e;
            }
        }
        public void Terminar(string hecho, string ruta, Bitmap b)
        {
            Hecho = hecho; Ruta = ruta; Grafico.Soltar(ref mini); if (b == null) return; double k = Math.Min(1, Math.Min(74 * e / b.Width, 42 * e / b.Height)); int w = Math.Max(2, (int)(b.Width * k)), h = Math.Max(2, (int)(b.Height * k)); miniW = w; miniH = h;
            using (Bitmap q = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) { using (Graphics g = Graphics.FromImage(q)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(b, new Rectangle(0, 0, w, h)); } mini = H.G.DesdeImagen(q); }
        }
        double Chapa(string id, string s, string t, float[] tono, double fondo, double x, double y, double op, Action f)
        {
            double w = Largo(t), h = 40 * e; if (tono != null) H.Fondo(x, y, w, h, h / 2, op, tono); H.Boton(id, x, y, w, h, h / 2, fondo, op, f); H.Simbolo(s, 15, x + 22 * e, y + h / 2, op); H.Texto(t, 13, 400 * e, x + 35 * e, y + h / 2, 0, op); return x + w + 5 * e;
        }
        public override void Pintar(double x, double y, double op)
        {
            double b = y + 11 * e, m = y + Alto / 2; H.G.Recortar(new Rectangle((int)x, (int)y, (int)Ancho, (int)Alto));
            if (Hecho != "")
            {
                x += 14 * e; if (mini.Ver != IntPtr.Zero) { H.G.Pieza(mini, Math.Round(x), Math.Round(m - miniH / 2), miniW, miniH, 0, op, 1); x += miniW + 12 * e; } else { H.Simbolo("\uE7BA", 17, x + 10 * e, m, op); x += 30 * e; }
                x += H.Texto(Hecho, 13.5, 420 * e, x, m, 0, op) + 14 * e; if (Ruta != "") Chapa("carpeta", "\uE8B7", "Ver carpeta", null, .13, x, b, op, Carpeta);
            }
            else
            {
                string[] n = { "Zona", "Ventana", "Pantalla" }, s = { "\uE7A8", "\uE737", "\uE7F4" }; x += 12 * e; for (int i = 0; i < 3; i++) { int q = i; x = Chapa("modo" + i, s[i], n[i], null, i == Modo ? .24 : 0, x, b, op, delegate { Elegir(q); }); }
                if (Lista) { H.Fondo(x + 3 * e, m - 13 * e, Math.Max(1, e), 26 * e, 1.01, .22 * op, null); x = Chapa("copiar", "\uE8C8", "Copiar", Acento, 0, x + 13 * e, b, op, Copiar); x = Chapa("guardar", "\uE74E", "Guardar", null, .13, x, b, op, Guardar); }
                H.Boton("dejar", x, b, 40 * e, 40 * e, 20 * e, .08, op, Cerrar); H.Simbolo("\uE711", 11, x + 20 * e, m, op);
            }
            H.G.Recortar(Rectangle.Empty);
        }
    }

    sealed partial class Dock
    {
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id, uint f, IntPtr t, out IntPtr ruta);
        Hoja mandos; MandosRecorte recorte; Lamina lamina; IntPtr trasRecorte; readonly Timer hecho = new Timer(); public Action<Bitmap> AlCopiar = Copiar; public string CarpetaRecortes;
        public Lamina LaminaDe { get { return lamina; } }
        public Hoja MandosDe { get { return mandos; } }
        public MandosRecorte RecorteDe { get { return recorte; } }
        void PrepararRecorte()
        {
            mandos = new Hoja(g, escala, animar, Simulado, delegate { return Estilo.De(aj.Estilo, aj.Opaco); }, Empujar); mandos.ZonaW = 860; mandos.ZonaH = 180; recorte = new MandosRecorte(escala);
            recorte.Elegir = delegate(int m) { if (lamina != null) lamina.PonerModo(m); }; recorte.Copiar = delegate { Resolver(false); }; recorte.Guardar = delegate { Resolver(true); }; recorte.Cerrar = DejarRecorte;
            recorte.Carpeta = delegate { string r = recorte.Ruta; mandos.Cerrar(); try { Process.Start("explorer.exe", "/select,\"" + r + "\""); } catch (Win32Exception) { } };
            hecho.Interval = 3200; hecho.Tick += delegate { if (mandos.ConRaton) return; hecho.Stop(); if (lamina == null) mandos.Cerrar(); };
        }
        // El dock no sale en las capturas para que el vidrio no se vea a si mismo; aqui se le deja salir lo que dura la foto.
        Bitmap Fotografiar(Rectangle z)
        {
            Bitmap b = new Bitmap(z.Width, z.Height, PixelFormat.Format32bppRgb); Action<bool> deja = delegate(bool si) { Win.SetWindowDisplayAffinity(lienzo.Handle, si ? 0u : 0x11u); if (superior != null) superior.Captable(si); foreach (Superior s in otras) s.Captable(si); };
            try { deja(true); DwmFlush(); DwmFlush(); using (Graphics q = Graphics.FromImage(b)) q.CopyFromScreen(z.Location, Point.Empty, z.Size); } finally { deja(false); } return Noche.Limpiar(b);
        }
        public void Recortar()
        {
            if (cerrando || completa || lamina != null) return; Rectangle z = Simulado ? monitor : Screen.FromPoint(Cursor.Position).Bounds; hecho.Stop(); CerrarPanel(); mandos.Cerrar(); if (!HojaAbierta) trasRecorte = Win.GetForegroundWindow(); else trasRecorte = ultima; Bitmap f;
            try { f = Fotografiar(z); } catch (Win32Exception) { return; } // Windows no deja mirar la pantalla: bloqueo o permisos.
            Lamina l = lamina = new Lamina(f, z, (float)escala); l.Simulado = Simulado; l.Copiar = recorte.Copiar; l.Guardar = recorte.Guardar; l.Dejar = DejarRecorte; l.Cambia = delegate { recorte.Modo = l.Modo; recorte.Lista = l.Fija; mandos.Despertar(); };
            recorte.Terminar("", "", null); recorte.Modo = 0; recorte.Lista = false; l.Show(); Win.AlFrente(l.Handle); mandos.Abrir(recorte, z.X + z.Width / 2, z == monitor ? Base - AltoDock - 22 * escala : z.Bottom - 34 * escala, z, false, false); // Por encima del dock.
            if (!Simulado) l.Deactivate += delegate { if (lamina == l) DejarRecorte(); }; // Al pasar a otra ventana se deja.
        }
        void QuitarLamina() { Lamina l = lamina; if (l == null) return; bool mia = Win.GetForegroundWindow() == l.Handle; lamina = null; l.Close(); if (mia && trasRecorte != IntPtr.Zero) Win.SetForegroundWindow(trasRecorte); if (!refresco.Enabled) refresco.Start(); }
        void DejarRecorte() { if (lamina == null) return; QuitarLamina(); mandos.Cerrar(); }
        void Resolver(bool guarda)
        {
            if (lamina == null || !lamina.Fija) return;
            using (Bitmap b = lamina.Imagen())
            {
                string ruta = "", dice; Bitmap mini = b;
                try { if (guarda) { ruta = GuardarRecorte(b); dice = "Guardada en " + Path.GetFileName(Path.GetDirectoryName(ruta)); } else { AlCopiar(b); dice = "Copiada: pégala con Ctrl + V"; } }
                catch (ExternalException) { dice = guarda ? "No se pudo guardar" : "Otro programa está usando el portapapeles"; mini = null; }
                catch (IOException) { dice = "No se pudo guardar"; mini = null; }
                catch (UnauthorizedAccessException) { dice = "Windows no deja guardar en esa carpeta"; mini = null; }
                recorte.Terminar(dice, mini == null ? "" : ruta, mini);
            }
            QuitarLamina(); hecho.Stop(); hecho.Start(); mandos.Despertar();
        }
        // La misma carpeta que usa Windows para sus capturas.
        string GuardarRecorte(Bitmap b)
        {
            string c = CarpetaRecortes; if (c == null) { Guid id = new Guid("b7bede81-df94-4682-a7d8-57a52620b86f"); IntPtr p; if (SHGetKnownFolderPath(ref id, 0x8000, IntPtr.Zero, out p) == 0) { c = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); } else c = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures); }
            Directory.CreateDirectory(c); string n = Path.Combine(c, "Recorte " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss")), r = n + ".png"; for (int i = 2; File.Exists(r); i++) r = n + " (" + i + ").png"; b.Save(r, ImageFormat.Png); return r;
        }
        // En dos formas: la de siempre y PNG, que muchos programas prefieren.
        static void Copiar(Bitmap b)
        {
            using (MemoryStream m = new MemoryStream()) { b.Save(m, ImageFormat.Png); DataObject o = new DataObject(); o.SetImage(b); o.SetData("PNG", false, m); Clipboard.SetDataObject(o, true, 8, 60); }
        }
    }

    static partial class Programa
    {
        // No toca el portapapeles ni la carpeta de capturas: copia y guarda en la carpeta de la prueba. Usa dos ventanas propias.
        static void PruebaRecorte(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Process uno = null, dos = null; Bitmap copia = null; Rectangle m = Screen.PrimaryScreen.Bounds; IntPtr h1 = IntPtr.Zero, h2 = IntPtr.Zero, frente = IntPtr.Zero; Rectangle r1 = Rectangle.Empty; d.AjustesDe.Recorte = true; d.CarpetaRecortes = Path.Combine(dir, "guardadas"); d.AlCopiar = delegate(Bitmap b) { copia = (Bitmap)b.Clone(); };
            int azul = Color.SteelBlue.ToArgb(); Func<Process> abre = delegate { return Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--ventana") { UseShellExecute = false }); };
            Func<Bitmap, bool> todoAzul = delegate(Bitmap b) { for (int y = 0; y < b.Height; y += 7) for (int x = 0; x < b.Width; x += 7) if (b.GetPixel(x, y).ToArgb() != azul) return false; return true; }; Action<Point, Point> tira = delegate(Point a, Point b) { Lamina l = d.LaminaDe; l.Pulsar(a); l.Mover(new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2)); l.Levantar(b); };
            Action<string> clic = delegate(string id) { Hoja h = d.MandosDe; h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Mover(new Point(-9999, -9999)); }; Func<string> como = delegate { return "abierto " + (d.LaminaDe != null) + ", barrita " + d.MandosDe.Abierta; };
            Action fin = delegate { foreach (Process p in new[] { uno, dos }) if (p != null && !p.HasExited) p.CloseMainWindow(); uno = dos = null; }; Application.ApplicationExit += delegate { fin(); };
            en(5000, delegate { uno = abre(); dos = abre(); });
            en(1500, delegate { uno.Refresh(); dos.Refresh(); h1 = uno.MainWindowHandle; h2 = dos.MainWindowHandle; if (h1 == IntPtr.Zero || h2 == IntPtr.Zero) throw new InvalidOperationException("Las ventanas no se abrieron"); r1 = Win.Marco(h1); Win.Colocar(h2, new Rectangle(r1.X + 300, r1.Y + 250, r1.Width, r1.Height)); Win.SetWindowPos(h2, (IntPtr)(-1), 0, 0, 0, 0, 3); });
            en(500, delegate { frente = Win.GetForegroundWindow(); TeclaWin.Simular(0x5B, 0x10, 0x53); });
            en(1100, delegate { log.AppendLine("Windows + Mayus + S: " + como() + ", con teclado " + (d.LaminaDe != null && Win.GetForegroundWindow() == d.LaminaDe.Handle) + ", dock sigue " + !d.Escondido + ", el de Windows abierto " + (Process.GetProcessesByName("ScreenClippingHost").Length > 0)); d.MandosDe.Cuadro(Path.Combine(dir, "barrita.png")); Pantalla(Path.Combine(dir, "empieza.png"), m); tira(new Point(r1.X + 40, r1.Y + 60), new Point(r1.X + 240, r1.Y + 160)); });
            en(700, delegate { log.AppendLine("Zona: " + d.LaminaDe.Elegida.Size + ", lista " + d.LaminaDe.Fija); d.MandosDe.Cuadro(Path.Combine(dir, "lista.png")); Pantalla(Path.Combine(dir, "zona.png"), m); Rectangle s = d.LaminaDe.Elegida; tira(new Point(s.Right, s.Bottom), new Point(s.Right + 30, s.Bottom + 20)); string a = d.LaminaDe.Elegida.Size.ToString(); tira(new Point(s.X + 50, s.Y + 50), new Point(s.X + 60, s.Y + 45)); log.AppendLine("Estirar: " + a + "; mover: " + new Point(d.LaminaDe.Elegida.X - s.X, d.LaminaDe.Elegida.Y - s.Y)); clic("copiar"); });
            en(700, delegate { log.AppendLine("Copiar: " + como() + ", imagen " + (copia == null ? "ninguna" : copia.Size + ", del color esperado " + todoAzul(copia)) + ", dice <" + d.RecorteDe.Hecho + ">, vuelve a la de antes " + (Win.GetForegroundWindow() == frente)); d.MandosDe.Cuadro(Path.Combine(dir, "copiada.png")); });
            en(3900, delegate { log.AppendLine("Pasado el tiempo: " + como()); TeclaWin.Simular(0x2C); });
            en(1100, delegate { log.AppendLine("Impr Pant: " + como()); clic("modo1"); d.LaminaDe.Mover(new Point(r1.X + 60, r1.Y + 60)); Rectangle s = d.LaminaDe.Elegida; d.LaminaDe.Levantar(new Point(r1.X + 60, r1.Y + 60)); log.AppendLine("Ventana tapada: marco correcto " + (s == r1) + ", lista " + d.LaminaDe.Fija); });
            en(700, delegate { Pantalla(Path.Combine(dir, "ventana.png"), m); using (Bitmap b = d.LaminaDe.Imagen()) log.AppendLine("Sale entera, sin la que la tapa: " + (b.GetPixel(400, 262).ToArgb() == azul && b.GetPixel(302, 400).ToArgb() == azul) + ", tamano " + b.Size); clic("guardar"); });
            en(700, delegate { string[] f = Directory.Exists(d.CarpetaRecortes) ? Directory.GetFiles(d.CarpetaRecortes) : new string[0]; log.AppendLine("Guardar: " + como() + ", archivos " + f.Length + (f.Length > 0 ? " <" + Path.GetExtension(f[0]) + ">" : "") + ", dice <" + d.RecorteDe.Hecho + ">"); d.MandosDe.Cuadro(Path.Combine(dir, "guardada.png")); d.Recortar(); });
            en(1000, delegate { clic("modo2"); });
            en(500, delegate { log.AppendLine("Pantalla: " + d.LaminaDe.Elegida.Size + ", lista " + d.LaminaDe.Fija); using (Bitmap b = d.LaminaDe.Imagen()) b.Save(Path.Combine(dir, "pantalla.png")); clic("modo0"); tira(new Point(100, 100), new Point(300, 300)); TeclaWin.Simular(0x1B); });
            en(400, delegate { log.AppendLine("Esc: sigue abierto " + (d.LaminaDe != null) + ", sin zona " + (d.LaminaDe != null && d.LaminaDe.Elegida.IsEmpty)); TeclaWin.Simular(0x1B); });
            en(800, delegate { log.AppendLine("Esc otra vez: " + como() + ", dock sigue " + !d.Escondido); d.PulsaArriba("control", 0); });
            en(1300, delegate { Hoja h = d.HojaDe; h.Mover(h.Sitio("recorte")); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); });
            en(1000, delegate { log.AppendLine("Desde el centro de control: " + como() + ", centro cerrado " + !d.HojaDe.Abierta); clic("dejar"); });
            en(700, delegate { log.AppendLine("Con la x: " + como() + "; teclas sueltas " + (!TeclaWin.AltPulsado)); fin(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}