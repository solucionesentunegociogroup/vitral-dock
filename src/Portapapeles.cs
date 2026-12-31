using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // Algo copiado: un texto, una imagen o unos archivos.
    sealed class Ficha
    {
        public string Texto, Clave; public byte[] Png; public string[] Archivos; public bool Fija; public Bitmap Mini; public Textura T; public int W, H; public string Uno = "", Dos = "";
        public void Preparar()
        {
            if (Texto != null)
            {
                Clave = "t" + Texto; List<string> l = new List<string>(); foreach (string s in Texto.Substring(0, Math.Min(Texto.Length, 2000)).Replace('\t', ' ').Split('\n')) { string q = s.Trim(); if (q != "") l.Add(q.Length > 90 ? q.Substring(0, 90) : q); if (l.Count == 2) break; }
                if (l.Count > 0) Uno = l[0]; Dos = l.Count > 1 ? l[1] : Texto.Length > 90 ? Texto.Length + " letras" : "Texto";
            }
            else if (Archivos != null) { Clave = "a" + string.Join("|", Archivos); Uno = Path.GetFileName(Archivos[0].TrimEnd('\\')) + (Archivos.Length > 1 ? " y " + (Archivos.Length - 1) + " más" : ""); Dos = Archivos.Length == 1 ? "Archivo" : Archivos.Length + " archivos"; }
            else
            {
                using (MD5 m = MD5.Create()) Clave = "i" + Convert.ToBase64String(m.ComputeHash(Png)); Uno = "Imagen"; using (MemoryStream s = new MemoryStream(Png)) using (Bitmap b = new Bitmap(s))
                {
                    W = b.Width; H = b.Height; Dos = W + " × " + H; Mini = new Bitmap(144, 144, PixelFormat.Format32bppPArgb); double k = Math.Max(144.0 / W, 144.0 / H); float w = (float)(W * k), h = (float)(H * k);
                    using (Bitmap c = new Bitmap(144, 144, PixelFormat.Format32bppPArgb)) using (GraphicsPath p = new GraphicsPath())
                    {
                        using (Graphics g = Graphics.FromImage(c)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, (144 - w) / 2, (144 - h) / 2, w, h); }
                        p.AddArc(1, 1, 44, 44, 180, 90); p.AddArc(98, 1, 44, 44, 270, 90); p.AddArc(98, 98, 44, 44, 0, 90); p.AddArc(1, 98, 44, 44, 90, 90); p.CloseFigure(); using (Graphics g = Graphics.FromImage(Mini)) using (TextureBrush t = new TextureBrush(c)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(t, p); }
                    }
                }
            }
        }
        public void Soltar() { Grafico.Soltar(ref T); if (Mini != null) { Mini.Dispose(); Mini = null; } }
    }

    // Historial del portapapeles (Windows + V). Esta solo en memoria; lo fijado se guarda cifrado para esta persona.
    sealed class Portapapeles : Contenido
    {
        sealed class Oyente : NativeWindow
        {
            [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h); [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h); public Action Al;
            public Oyente(Action al) { Al = al; CreateParams p = new CreateParams(); p.Parent = (IntPtr)(-3); CreateHandle(p); AddClipboardFormatListener(Handle); }
            protected override void WndProc(ref Message m) { if (m.Msg == 0x31D) Al(); base.WndProc(ref m); }
            public void Quitar() { RemoveClipboardFormatListener(Handle); DestroyHandle(); }
        }
        const int Tope = 60; const double Renglon = 64, Cabeza = 62; readonly double e; readonly Control hilo; readonly string archivo; readonly List<Ficha> todas = new List<Ficha>(); List<Ficha> vistas = new List<Ficha>(); Oyente oyente; volatile int vez; DateTime calla; // Lo que copia el propio panel ya esta apuntado.
        string busca = ""; int sel; DateTime confirma; readonly Muelle baja = new Muelle(0, 260, 33); public Action Pegar; public Action<Ficha> Copiar, Copiado = delegate { }; public string Fallo = "";
        public Portapapeles(double escala, Control hilo, string dir) { e = escala; this.hilo = hilo; archivo = Path.Combine(dir, "portapapeles.dat"); Copiar = AlPortapapeles; Cargar(); }
        public int Cuantas { get { return todas.Count; } }
        public int Vistas { get { return vistas.Count; } } public Ficha Vista(int i) { return vistas[i]; }
        public string Primera { get { return vistas.Count == 0 ? "" : vistas[0].Uno; } }
        public void Oir(bool si)
        {
            if (si == (oyente != null)) return; if (si) { oyente = new Oyente(Cambio); return; }
            oyente.Quitar(); oyente = null; vez++; Vaciar();
        }
        // Se lee en otro hilo: el programa que copio puede tardar en entregar los datos.
        void Cambio()
        {
            if (DateTime.UtcNow < calla) return; int yo = ++vez; Thread t = new Thread(delegate()
            {
                Thread.Sleep(90); if (yo != vez) return; Ficha f = null; string mal = "";
                try { f = Leer(Clipboard.GetDataObject()); if (f != null) f.Preparar(); } catch (Exception x) { f = null; mal = x.Message; }
                try { hilo.BeginInvoke((Action)delegate { Fallo = mal; if (f != null && yo == vez && oyente != null) { Copiado(f); Anadir(f); } }); } catch (InvalidOperationException) { }
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
        }
        // Devuelve null si no hay nada que apuntar o si quien lo copio pide que no se guarde, como hacen los gestores de contrasenas.
        public static Ficha Leer(IDataObject d)
        {
            if (d == null || d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return null;
            if (d.GetDataPresent("CanIncludeInClipboardHistory")) { MemoryStream m = d.GetData("CanIncludeInClipboardHistory") as MemoryStream; if (m == null || m.Length < 4 || BitConverter.ToInt32(m.ToArray(), 0) == 0) return null; }
            Ficha f = new Ficha(); if (d.GetDataPresent(DataFormats.FileDrop)) { f.Archivos = d.GetData(DataFormats.FileDrop) as string[]; return f.Archivos == null || f.Archivos.Length == 0 ? null : f; }
            if (d.GetDataPresent(DataFormats.UnicodeText)) { f.Texto = d.GetData(DataFormats.UnicodeText) as string; return string.IsNullOrWhiteSpace(f.Texto) || f.Texto.Length > 1000000 ? null : f; }
            if (!d.GetDataPresent(DataFormats.Bitmap)) return null;
            using (Image i = d.GetData(DataFormats.Bitmap, true) as Image) { if (i == null || (long)i.Width * i.Height > 40000000) return null; using (MemoryStream m = new MemoryStream()) { i.Save(m, ImageFormat.Png); f.Png = m.ToArray(); } } return f;
        }
        public void Anadir(Ficha f)
        {
            Ficha ya = todas.Find(delegate(Ficha q) { return q.Clave == f.Clave; }); if (ya != null) { todas.Remove(ya); if (ya != f) f.Soltar(); f = ya; } todas.Insert(0, f);
            int n = 0; long peso = 0; foreach (Ficha q in todas.ToArray()) if (!q.Fija) { n++; if (q.Png != null) peso += q.Png.Length; if (n > Tope || peso > 80000000) { todas.Remove(q); q.Soltar(); } } Filtrar();
        }
        void Filtrar()
        {
            string b = MenuApps.Llano(busca.Trim()); vistas = todas.FindAll(delegate(Ficha f) { return b == "" || MenuApps.Llano(f.Uno + " " + f.Dos).IndexOf(b, StringComparison.Ordinal) >= 0 || f.Texto != null && f.Texto.Length < 20000 && MenuApps.Llano(f.Texto).IndexOf(b, StringComparison.Ordinal) >= 0; });
            List<Ficha> l = vistas.FindAll(delegate(Ficha f) { return f.Fija; }); l.AddRange(vistas.FindAll(delegate(Ficha f) { return !f.Fija; })); vistas = l; sel = Math.Max(0, Math.Min(sel, l.Count - 1)); if (H != null && H.Actual == this) H.Despertar();
        }
        public void Vaciar() { foreach (Ficha f in todas.FindAll(delegate(Ficha q) { return !q.Fija; })) { todas.Remove(f); f.Soltar(); } Filtrar(); }
        void Quitar(Ficha f) { todas.Remove(f); f.Soltar(); if (f.Fija) Guardar(); Filtrar(); }
        void Fijar(Ficha f) { f.Fija = !f.Fija; Guardar(); Filtrar(); }
        void Guardar()
        {
            try
            {
                List<Ficha> l = todas.FindAll(delegate(Ficha f) { return f.Fija; }); if (l.Count == 0) { File.Delete(archivo); return; }
                using (MemoryStream m = new MemoryStream()) using (BinaryWriter w = new BinaryWriter(m)) { w.Write(l.Count); foreach (Ficha f in l) { if (f.Texto != null) { w.Write((byte)0); w.Write(f.Texto); } else if (f.Archivos != null) { w.Write((byte)1); w.Write(string.Join("|", f.Archivos)); } else { w.Write((byte)2); w.Write(f.Png.Length); w.Write(f.Png); } } w.Flush(); File.WriteAllBytes(archivo, ProtectedData.Protect(m.ToArray(), null, DataProtectionScope.CurrentUser)); }
            }
            catch (Exception x) { Fallo = x.Message; }
        }
        void Cargar()
        {
            if (!File.Exists(archivo)) return;
            try { using (MemoryStream m = new MemoryStream(ProtectedData.Unprotect(File.ReadAllBytes(archivo), null, DataProtectionScope.CurrentUser))) using (BinaryReader r = new BinaryReader(m)) for (int n = r.ReadInt32(); n > 0; n--) { Ficha f = new Ficha(); f.Fija = true; byte q = r.ReadByte(); if (q == 0) f.Texto = r.ReadString(); else if (q == 1) f.Archivos = r.ReadString().Split('|'); else f.Png = r.ReadBytes(r.ReadInt32()); f.Preparar(); todas.Add(f); } }
            catch (Exception x) { Fallo = x.Message; }
        }
        static void AlPortapapeles(Ficha f)
        {
            DataObject o = new DataObject(); if (f.Texto != null) o.SetText(f.Texto, TextDataFormat.UnicodeText); else if (f.Archivos != null) { StringCollection c = new StringCollection(); c.AddRange(f.Archivos); o.SetFileDropList(c); }
            else { MemoryStream m = new MemoryStream(f.Png); o.SetImage(new Bitmap(m)); o.SetData("PNG", false, new MemoryStream(f.Png)); } Clipboard.SetDataObject(o, true, 5, 60);
        }
        void Elegir(Ficha f) { H.Cerrar(); try { calla = DateTime.UtcNow.AddMilliseconds(500); Copiar(f); Anadir(f); } catch (Exception x) { Programa.Avisar("No se pudo copiar", x.Message); return; } Pegar(); }

        public override double Ancho { get { return 420 * e; } }
        double Hueco { get { return Math.Max(100, Math.Min(6.5 * Renglon, vistas.Count * Renglon)) * e; } }
        public override double Alto { get { return (Cabeza + 14) * e + Hueco; } }
        public override double Esquina { get { return 28; } }
        public override bool Flota { get { return true; } }
        public override void AlAbrir() { busca = ""; sel = 0; confirma = DateTime.MinValue; baja.Fijar(0); Filtrar(); }
        public override bool Paso(double dt) { return baja.Paso(dt); }
        void Mover(double d) { baja.Meta = Math.Max(0, Math.Min(Math.Max(0, vistas.Count * Renglon * e - Hueco), baja.Meta + d)); }
        public override void Rueda(int d) { Mover(-d * .8 * e); }
        public override void Letra(char c) { if (c == 8) { if (busca == "") return; busca = busca.Substring(0, busca.Length - 1); } else if (c < 32 || c == 127 || busca.Length > 60) return; else busca += c; sel = 0; baja.Meta = 0; Filtrar(); }
        public override void Tecla(Keys k)
        {
            if (vistas.Count == 0) return; if (k == Keys.Enter) { Elegir(vistas[sel]); return; } if (k == Keys.Delete) { Quitar(vistas[sel]); return; }
            if (k == Keys.Down || k == Keys.Tab) sel = (sel + 1) % vistas.Count; else if (k == Keys.Up || k == (Keys.Tab | Keys.Shift)) sel = (sel + vistas.Count - 1) % vistas.Count; else return;
            double a = sel * Renglon * e; if (a < baja.Meta) baja.Meta = a; else if (a + Renglon * e > baja.Meta + Hueco) baja.Meta = a + Renglon * e - Hueco;
        }
        public override void Pintar(double x, double y, double op)
        {
            double W = Ancho, m = 14 * e, cy = y + 31 * e; H.Simbolo("\uE77F", 17, x + 30 * e, cy, .85 * op); double tw = busca == "" ? 0 : H.Texto(busca, 16, 230 * e, x + 50 * e, cy, 0, op); if (busca == "") H.Texto("Portapapeles", 16, 230 * e, x + 54 * e, cy, 0, .6 * op); H.Fondo(x + 50 * e + tw, cy - 10 * e, 2 * e, 20 * e, 1.01, .8 * op, null);
            if (todas.Exists(delegate(Ficha f) { return !f.Fija; })) { bool si = DateTime.UtcNow < confirma; double bw = 104 * e, bh = 28 * e, bx = x + W - m - bw; H.Boton("vaciar", bx, cy - bh / 2, bw, bh, bh / 2, si ? .18 : .08, op, delegate { if (DateTime.UtcNow < confirma) { confirma = DateTime.MinValue; Vaciar(); } else confirma = DateTime.UtcNow.AddSeconds(4); }); H.Texto(si ? "Pulsa otra vez" : "Vaciar", 12, bw, bx + bw / 2, cy, .5, .9 * op); }
            double top = y + Cabeza * e, h = Hueco, fin = top + h; if (vistas.Count == 0) { H.Texto(busca == "" ? "Aquí irá saliendo lo que copies" : "Nada con ese texto", 13, W, x + W / 2, top + 44 * e, .5, .6 * op); return; }
            Mover(0); H.G.Recortar(new Rectangle((int)x, (int)top, (int)W, (int)h));
            for (int i = 0; i < vistas.Count; i++)
            {
                Ficha f = vistas[i]; int n = i; double ry = top + i * Renglon * e - baja.X, A = (Renglon - 6) * e; if (ry + A < top || ry > fin) continue; double zy = Math.Max(ry, top), zh = Math.Min(ry + A, fin) - zy; string id = "ficha" + i; bool en = H.Encima(id) || H.Encima("fija" + i) || H.Encima("quita" + i);
                H.Fondo(x + m, ry, W - 2 * m, A, 18 * e, (i == sel ? .22 : en ? .16 : .09) * op, null); if (zh > 2) H.Boton(id, x + m, zy, W - 2 * m, zh, 18 * e, 0, 0, delegate { sel = n; Elegir(f); });
                double k = 42 * e, ix = x + m + 8 * e, iy = ry + (A - k) / 2; if (f.Mini != null && f.T.Ver == IntPtr.Zero) f.T = H.G.DesdeImagen(f.Mini);
                if (f.T.Ver != IntPtr.Zero) H.G.Pieza(f.T, ix, iy, k, k, 0, op, 1); else { H.Fondo(ix, iy, k, k, 12 * e, .10 * op, null); H.Simbolo(f.Archivos != null ? "\uE8B7" : "\uE8D2", 17, ix + k / 2, iy + k / 2, .85 * op); }
                double tx = ix + k + 12 * e, tope = W - 2 * m - k - (en || f.Fija ? 96 : 36) * e; H.Texto(f.Uno, 13.5, tope, tx, ry + 20 * e, 0, op); H.Texto(f.Dos, 11.5, tope, tx, ry + 39 * e, 0, .6 * op); if (!en && !f.Fija) continue;
                double b = 28 * e, qx = x + W - m - 8 * e - b, qy = ry + (A - b) / 2; bool cabe = qy > top && qy + b < fin; if (en) { if (cabe) H.Boton("quita" + i, qx, qy, b, b, b / 2, .08, op, delegate { Quitar(f); }); H.Simbolo("\uE711", 10, qx + b / 2, qy + b / 2, op); }
                qx -= b + 4 * e; if (cabe) H.Boton("fija" + i, qx, qy, b, b, b / 2, f.Fija ? .22 : .08, op, delegate { Fijar(f); }); H.Simbolo(f.Fija ? "\uE841" : "\uE718", 12, qx + b / 2, qy + b / 2, op);
            }
            H.G.Recortar(Rectangle.Empty);
        }
    }

    sealed partial class Dock
    {
        Portapapeles porta; IntPtr destinoPegar; readonly System.Windows.Forms.Timer pega = new System.Windows.Forms.Timer();
        public Portapapeles PortaDe { get { return porta; } }
        void PrepararPorta(string dir)
        {
            porta = new Portapapeles(escala, entrada, dir); if (!Simulado) porta.Oir(aj.Portapapeles); porta.Pegar = delegate { if (destinoPegar == IntPtr.Zero) return; Win.AlFrente(destinoPegar); pega.Start(); };
            pega.Interval = 110; pega.Tick += delegate { pega.Stop(); if (Win.GetForegroundWindow() == destinoPegar) Barra.Teclas(0x11, 0x56); };
        }
        public void AbrirPorta() { IntPtr f = Win.GetForegroundWindow(); uint p, yo; using (System.Diagnostics.Process q = System.Diagnostics.Process.GetCurrentProcess()) yo = (uint)q.Id; Win.GetWindowThreadProcessId(f, out p); if (p != yo) destinoPegar = f; Flotar(porta); }
    }

    static partial class Programa
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowStation(string n, uint f, uint a, IntPtr s);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetProcessWindowStation(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string n, IntPtr a, IntPtr b, uint f, uint q, IntPtr s);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetThreadDesktop(IntPtr h);
        // Copia y lee de verdad, pero en un espacio aislado de Windows con su propio portapapeles: el de la persona no se toca.
        static void PruebaCopiado(string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); string dat = Path.Combine(dir, "portapapeles.dat"); if (File.Exists(dat)) File.Delete(dat); IntPtr e = CreateWindowStation(null, 0, 0x37F, IntPtr.Zero);
            if (e == IntPtr.Zero || !SetProcessWindowStation(e)) { File.WriteAllText(Path.Combine(dir, "datos.txt"), "Sin espacio aislado, no se prueba: " + Marshal.GetLastWin32Error()); return; } IntPtr w = CreateDesktop("vitral", IntPtr.Zero, IntPtr.Zero, 0, 0x1FF, IntPtr.Zero);
            Thread t = new Thread(delegate()
            {
                try
                {
                    if (!SetThreadDesktop(w)) throw new InvalidOperationException("escritorio " + Marshal.GetLastWin32Error()); Control c = new Control(); IntPtr h = c.Handle; Portapapeles p = new Portapapeles(1, c, dir); p.Oir(true); int paso = 0; System.Windows.Forms.Timer r = new System.Windows.Forms.Timer(); r.Interval = 700;
                    Action<string> di = delegate(string s) { log.AppendLine(s + ": " + p.Cuantas + " guardadas, la primera <" + p.Primera + ">, fallo <" + p.Fallo + ">"); };
                    r.Tick += delegate
                    {
                        DataObject o = new DataObject(); paso++;
                        try
                        {
                            if (paso == 1) Clipboard.SetDataObject("Uno de prueba\nsegunda línea", true, 5, 50); else if (paso == 2) { di("Texto"); using (Bitmap b = new Bitmap(320, 200)) { using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.Teal); Clipboard.SetImage(b); } } else if (paso == 3) { di("Imagen"); StringCollection s = new StringCollection(); s.Add(@"C:\Windows\notepad.exe"); Clipboard.SetFileDropList(s); }
                            else if (paso == 4) { di("Archivo"); o.SetText("secreto"); o.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[4])); Clipboard.SetDataObject(o, true, 5, 50); } else if (paso == 5) { di("Marcado como privado, no entra"); o.SetText("otro secreto"); o.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4])); Clipboard.SetDataObject(o, true, 5, 50); }
                            else if (paso == 6) { di("Sin permiso de historial, no entra"); Clipboard.SetDataObject("Uno de prueba\nsegunda línea", true, 5, 50); } else if (paso == 7) { di("Repetido, sube y no se duplica"); p.Copiar(p.Vista(1)); } else if (paso == 8) { log.AppendLine("Elegir el archivo lo vuelve a copiar: " + Clipboard.ContainsFileDropList()); p.Copiar(p.Vista(2)); } else if (paso == 9) { log.AppendLine("Elegir la imagen: " + Clipboard.ContainsImage()); p.Oir(false); di("Apagado, se vacía"); Application.ExitThread(); }
                        }
                        catch (Exception x) { log.AppendLine("fallo en " + paso + ": " + x.Message); if (paso > 8) Application.ExitThread(); }
                    }; r.Start(); Application.Run();
                }
                catch (Exception x) { log.AppendLine("fallo: " + x.Message); }
            });
            t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(20000); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); Environment.Exit(0);
        }
        // En la copia y sin portapapeles: las fichas se crean aqui y elegir una no copia ni pega nada.
        static void PruebaPortapapeles(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Portapapeles p = d.PortaDe; Hoja h = d.HojaDe; string copio = ""; int pego = 0; p.Copiar = delegate(Ficha f) { copio = f.Uno; }; p.Pegar = delegate { pego++; };
            Action<Ficha> mete = delegate(Ficha f) { f.Preparar(); p.Anadir(f); }; Action<string> clic = delegate(string id) { h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); };
            en(5000, delegate
            {
                for (int i = 1; i <= 8; i++) { Ficha f = new Ficha(); f.Texto = "Texto número " + i + "\nLa segunda línea de lo copiado"; mete(f); } using (Bitmap b = new Bitmap(800, 500)) { using (Graphics g = Graphics.FromImage(b)) using (LinearGradientBrush s = new LinearGradientBrush(new Point(0, 0), new Point(800, 500), Color.Coral, Color.RoyalBlue)) g.FillRectangle(s, 0, 0, 800, 500); using (MemoryStream m = new MemoryStream()) { b.Save(m, ImageFormat.Png); Ficha f = new Ficha(); f.Png = m.ToArray(); mete(f); } }
                Ficha a = new Ficha(); a.Archivos = new[] { @"C:\Carpeta\Informe final.docx", @"C:\Carpeta\Fotos.zip" }; mete(a); TeclaWin.Simular(0x5B, 0x56);
            });
            en(1300, delegate { log.AppendLine("Windows + V: abierto " + (h.Abierta && h.Actual == p) + ", con teclado " + h.TieneFoco + ", fichas " + p.Vistas); h.Cuadro(null); h.Mover(h.Sitio("ficha1")); h.Cuadro(null); h.Cuadro(Path.Combine(dir, "portapapeles.png")); });
            en(300, delegate { h.Cuadro(null); h.Mover(h.Sitio("ficha2")); h.Cuadro(null); h.Cuadro(null); clic("fija2"); log.AppendLine("Fijar: la primera <" + p.Primera + ">, guardado cifrado " + File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portapapeles.dat"))); foreach (char c in "numero 3") p.Letra(c); });
            en(400, delegate { log.AppendLine("Buscar: " + p.Vistas + " <" + p.Primera + ">"); p.Tecla(Keys.Enter); }); en(700, delegate { log.AppendLine("Intro: copia <" + copio + ">, pega " + pego + ", abierto " + h.Abierta); d.AbrirPorta(); });
            en(1000, delegate { clic("vaciar"); h.Cuadro(null); clic("vaciar"); log.AppendLine("Vaciar deja lo fijado: " + p.Cuantas); h.Cuadro(null); h.Mover(h.Sitio("ficha0")); h.Cuadro(null); h.Cuadro(null); clic("quita0"); log.AppendLine("Quitar: " + p.Cuantas); }); en(500, delegate { h.Cuadro(Path.Combine(dir, "vacio.png")); h.Cerrar(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}