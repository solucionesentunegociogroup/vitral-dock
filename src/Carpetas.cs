using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // El icono que acompana al raton mientras se lleva algo de un panel al dock.
    sealed class Fantasma : Form
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Mezcla { public byte Op, Flags, Alfa, Formato; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dc, ref Point p, ref Size t, IntPtr de, ref Point o, int c, ref Mezcla m, int f);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        int lado;
        public Fantasma() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Text = Programa.Nombre; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | 0x8 | 0x80 | 0x08000000; return p; } }
        public void Poner(Bitmap b, int lado)
        {
            this.lado = lado; using (Bitmap n = new Bitmap(lado, lado, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(n)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(b, new Rectangle(0, 0, lado, lado)); }
                IntPtr dc = GetDC(IntPtr.Zero), m = CreateCompatibleDC(dc), h = n.GetHbitmap(Color.FromArgb(0)), antes = SelectObject(m, h);
                try { Point p = new Point(-9999, -9999), o = Point.Empty; Size t = new Size(lado, lado); Mezcla z = new Mezcla(); z.Alfa = 235; z.Formato = 1; UpdateLayeredWindow(Handle, dc, ref p, ref t, m, ref o, 0, ref z, 2); }
                finally { SelectObject(m, antes); DeleteObject(h); DeleteDC(m); ReleaseDC(IntPtr.Zero, dc); }
            }
        }
        public void Llevar(Point p) { Win.SetWindowPos(Handle, (IntPtr)(-1), p.X - lado / 2, p.Y - lado / 2, 0, 0, 0x51); } // Sin activar ni cambiar de tamano.
        public void Quitar() { Win.ShowWindow(Handle, 0); }
        public bool SeVe { get { return Win.IsWindowVisible(Handle); } }
    }

    // Lo que hay en una carpeta del dock.
    sealed class Cajon : Contenido
    {
        public const string Marca = "carpeta:"; public const int Tope = 24; public readonly App De; readonly double e; public bool Escribe; string nombre;
        public Action<App> Abrir, Derecho; public Func<App, bool> Saca; public Func<App, bool> Ausente; public Action Guardar;
        public Cajon(App de, double escala) { De = de; e = escala; nombre = de.Nombre; }
        int Columnas { get { int n = De.Dentro.Count; return n <= 4 ? Math.Max(2, n) : n <= 12 ? 4 : 6; } }
        public override double Ancho { get { return Math.Max(280, Columnas * 100 + 36) * e; } }
        public override double Alto { get { return (64 + (De.Dentro.Count + Columnas - 1) / Columnas * 104 + 12) * e; } }
        public override double Esquina { get { return 28; } }
        public override void AlCerrar() { Fijar(); }
        void Fijar() { Escribe = false; string s = nombre.Trim(); if (s == "") s = "Carpeta"; nombre = s; if (s == De.Nombre) return; De.Nombre = s; Guardar(); }
        public override void Letra(char c) { if (!Escribe) return; if (c == 8) { if (nombre.Length > 0) nombre = nombre.Substring(0, nombre.Length - 1); } else if (c >= 32 && c != 127 && c != '|' && nombre.Length < 28) nombre += c; }
        public override void Tecla(Keys k) { if (k == Keys.Enter && Escribe) Fijar(); }
        public override void Pintar(double x, double y, double op)
        {
            double W = Ancho, m = x + W / 2, tw = H.Medida(nombre == "" ? " " : nombre, 15, W - 90 * e), aw = tw + 52 * e; if (Escribe) H.Fondo(m - aw / 2, y + 14 * e, aw, 34 * e, 17 * e, .14 * op, null);
            H.Boton("nombre", m - aw / 2, y + 14 * e, aw, 34 * e, 17 * e, 0, op, delegate { if (Escribe) Fijar(); else Escribe = true; }); if (nombre != "") H.Texto(nombre, 15, W - 90 * e, m, y + 31 * e, .5, op);
            if (Escribe) H.Fondo(m + tw / 2 + e, y + 22 * e, 2 * e, 18 * e, 1.01, .9 * op, null); else if (H.Encima("nombre")) H.Simbolo("\uE70F", 11, m + tw / 2 + 13 * e, y + 31 * e, .8 * op);
            int c = Columnas, n = De.Dentro.Count; double izq = x + (W - c * 100 * e) / 2;
            for (int i = 0; i < n; i++)
            {
                App a = De.Dentro[i]; double cx = izq + i % c * 100 * e, cy = y + (64 + i / c * 104) * e, o = op * (Ausente(a) ? .25 : 1); string id = "dentro" + i; Zona z = H.Boton(id, cx + 2 * e, cy, 96 * e, 100 * e, 20 * e, 0, op, delegate { Abrir(a); }); z.Derecho = delegate { Derecho(a); }; z.Saca = delegate { return Saca(a); };
                double l = 58 * e, mx = cx + 50 * e, my = cy + 40 * e; H.G.Pieza(a.Icono, mx - l * .625, my - l * .58, l * 1.25, l * 1.25, 1, .35 * o, 1); H.G.Pieza(a.Icono, mx - l / 2, my - l / 2, l, l, 0, o, 1); H.Texto(a.Nombre, 11.5, 88 * e, mx, cy + 84 * e, .5, .92 * o);
            }
        }
    }

    sealed partial class Dock
    {
        // ---------- Traer algo de un panel ----------
        App traida, origen; string porCopiar, rutaVieja; bool nueva, suelta, enDock; int puesto; Fantasma fantasma;
        public bool ConFantasma { get { return fantasma != null && fantasma.SeVe; } }
        bool Traer(Programita p)
        {
            string ruta = RutaDeMenu(p); App n = Anclada(ruta); if (n.Aumid == "") n.Aumid = p.Id;
            App x = apps.Find(delegate(App a) { return a.Accion == null && a.Dentro == null && !a.Saliendo && a.Anclada && (Igual(Path.GetFileName(a.Ruta), Path.GetFileName(ruta)) || Coincide(a, n.Exe, n.Aumid)); }) ?? apps.Find(delegate(App a) { return a.Accion == null && a.Dentro == null && !a.Saliendo && !a.Anclada && Coincide(a, n.Exe, n.Aumid); });
            porCopiar = x != null && x.Anclada ? null : ruta; nueva = x == null; suelta = x != null && !x.Anclada; Empezar(x ?? n, null); if (nueva) PonerIcono(n); return true;
        }
        bool Traer(App a, App carpeta) { porCopiar = null; nueva = true; suelta = false; Empezar(a, carpeta); return true; }
        void Empezar(App a, App carpeta)
        {
            traida = a; origen = carpeta; enDock = false; rutaVieja = a.Ruta; if (fantasma == null) { fantasma = new Fantasma(); Win.SetWindowDisplayAffinity(fantasma.Handle, 0x11); }
            using (Bitmap b = Dibujar(a)) fantasma.Poner(b, (int)(Math.Max(Icono, 52 * escala) * 1.15)); CerrarPanel(); Mostrar();
        }
        void Llevar(Point p)
        {
            double x = p.X - zona.X; bool ahi = p.Y > Base - AltoDock - (enDock ? 60 : 30) * escala && x > izquierda - 60 * escala && x < izquierda + ancho + 60 * escala;
            if (ahi != enDock) { if (ahi) Entra(p); else Sale(); } if (ahi) Mover(p); else fantasma.Llevar(p);
        }
        void Entra(Point p)
        {
            enDock = true; fantasma.Quitar(); puesto = apps.IndexOf(traida); if (nueva || suelta) { apps.Remove(traida); int n = 0; while (n < apps.Count && apps[n].Anclada) n++; apps.Insert(n, traida); traida.Anclada = true; traida.Saliendo = false; traida.Aparece.Fijar(1); }
            arrastrada = traida; raton = p; px = p.X - zona.X; sobre = true; encima.Meta = 1; lento.Stop(); Entradas(); Despertar();
        }
        // Deja el dock como estaba antes de entrar.
        void Sale()
        {
            enDock = false; arrastrada = null; SinJuntar(); apps.Remove(traida); if (nueva) traida.Anclada = false; else { if (suelta) { traida.Anclada = false; traida.Ruta = rutaVieja; } apps.Insert(Math.Min(puesto, apps.Count), traida); } Salir();
        }
        void Dejar(Point p, bool vale)
        {
            App a = traida; if (a == null) return; fantasma.Quitar(); bool dentro = enDock && vale && !(armada != null && armada == origen); if (enDock && !dentro) Sale();
            if (dentro)
            {
                enDock = false; if (porCopiar != null) a.Ruta = aj.RutaDe(aj.Registrar(porCopiar, a.Nombre)); if (origen != null) Vaciar(origen, a); traida = null; Soltar(p); Refrescar();
            }
            else if (nueva && origen == null) Grafico.Soltar(ref a.Icono);
            traida = origen = null; Mostrar(); if (HojaAbierta) hoja.Despertar();
        }

        // ---------- Carpetas ----------
        App candidata, armada; Timer junta; Textura placaVacia;
        Textura PlacaVacia { get { if (placaVacia.Ver == IntPtr.Zero) using (Bitmap b = Placa.Carpeta()) placaVacia = g.DesdeImagen(b); return placaVacia; } }
        void PonerPlaca(App a) { using (Bitmap b = Placa.Carpeta()) a.Icono = g.DesdeImagen(b); }
        void SinJuntar() { candidata = armada = null; if (junta != null) junta.Stop(); }
        // Con el icono quieto sobre otro se prepara la carpeta; si sigue de largo, solo cambia el orden.
        void Tantear()
        {
            if (EsFijo(arrastrada) || Fuera) { SinJuntar(); return; }
            App c = null; if (arrastrada.Dentro == null && arrastrada.Grupo == null && raton.Y > Base - AltoDock - 24 * escala) foreach (App a in apps) if (a != arrastrada && a.Anclada && a.Accion == null && a.Grupo == null && !a.Saliendo && (a.Dentro == null || a.Dentro.Count < Cajon.Tope) && Math.Abs(a.Centro - a.Corre.X - px) < .26 * a.Lado) { c = a; break; }
            if (c != candidata) { candidata = c; armada = null; if (junta == null) { junta = new Timer(); junta.Interval = 280; junta.Tick += delegate { junta.Stop(); if (arrastrada != null) { armada = candidata; Despertar(); } }; } junta.Stop(); if (c != null) junta.Start(); }
            if (c == null) Reordenar();
        }
        static string NombrePara(App a, App b) { string x = Clases.De(a.Aumid, a.Exe, a.Nombre), y = Clases.De(b.Aumid, b.Exe, b.Nombre); return x == y && x != "Otras" ? x : "Carpeta"; }
        void Juntar(App en, App a)
        {
            apps.Remove(a); App c = en; if (en.Dentro == null) { c = new App(); c.Ruta = Cajon.Marca; c.Anclada = true; c.Nombre = NombrePara(en, a); c.Dentro = new List<App>(); c.Aparece.Fijar(1); c.Junta.Fijar(1); PonerPlaca(c); apps[apps.IndexOf(en)] = c; Meter(c, en); }
            Meter(c, a); Impulso(c); GuardarOrden(); Refrescar();
        }
        static void Meter(App c, App a) { a.Ventanas.Clear(); a.Anclada = true; a.Aviso = false; c.Dentro.Add(a); }
        // Al quedar una sola aplicacion, la carpeta desaparece y queda ella.
        void Vaciar(App c, App a)
        {
            c.Dentro.Remove(a); if (c.Dentro.Count > 1) return; int i = apps.IndexOf(c); if (i >= 0) { if (c.Dentro.Count == 1) { App q = c.Dentro[0]; q.Aparece.Fijar(1); apps[i] = q; } else apps.RemoveAt(i); }
            if (armada == c) armada = null; if (HojaAbierta && hoja.Actual is Cajon && ((Cajon)hoja.Actual).De == c) hoja.Cerrar(); Grafico.Soltar(ref c.Icono);
        }
        void Deshacer(App c) { int i = apps.IndexOf(c); if (i < 0) return; apps.RemoveAt(i); foreach (App q in c.Dentro) q.Aparece.Fijar(0); apps.InsertRange(i, c.Dentro); Grafico.Soltar(ref c.Icono); GuardarOrden(); Refrescar(); }
        void PintarDentro(App a, double cx, double cy, double l, double op)
        {
            bool muchas = a.Dentro.Count > 4; int c = muchas ? 3 : 2, n = Math.Min(a.Dentro.Count, c * c); double k = l * (muchas ? .225 : .335), paso = l * (muchas ? .265 : .39);
            for (int i = 0; i < n; i++) g.Pieza(a.Dentro[i].Icono, cx + (i % c - (c - 1) / 2.0) * paso - k / 2, cy + (i / c - (c - 1) / 2.0) * paso - k / 2, k, k, 0, op, 1);
        }
        static string Ancla(App a) { if (a.Grupo != null) return AnclaGrupo(a); if (a.Dentro != null) return Cajon.Marca + a.Nombre + "|" + string.Join("|", a.Dentro.ConvertAll<string>(Ancla).ToArray()); return a.Ruta.StartsWith("shell:") ? a.Ruta : Path.GetFileName(a.Ruta); }
        App LeerCarpeta(string s)
        {
            string[] p = s.Substring(Cajon.Marca.Length).Split('|'); App c = new App(); c.Nombre = p[0]; c.Ruta = Cajon.Marca; c.Anclada = true; c.Dentro = new List<App>();
            for (int i = 1; i < p.Length; i++) { string r = aj.RutaDe(p[i]); if (r.StartsWith("shell:") || File.Exists(r)) c.Dentro.Add(Anclada(r)); } return c.Dentro.Count > 1 ? c : c.Dentro.Count == 1 ? c.Dentro[0] : null;
        }
        void AbrirCarpeta(App c, bool escribir)
        {
            Cajon k = new Cajon(c, escala); k.Escribe = escribir; k.Guardar = delegate { GuardarOrden(); textoDe = null; }; k.Ausente = delegate(App a) { return a == traida; }; k.Saca = delegate(App a) { return Traer(a, c); };
            k.Abrir = delegate(App a) { hoja.Cerrar(); App viva = apps.Find(delegate(App q) { return q.Ventanas.Count > 0 && Coincide(q, a.Exe, a.Aumid); }); if (viva != null) Win.Activar(viva.Ventanas[0]); else Lanzar(a); };
            k.Derecho = delegate(App a)
            {
                ContextMenuStrip m = new ContextMenuStrip(); m.Items.Add(Op("Abrir", false, delegate { k.Abrir(a); })); m.Items.Add(Op("Sacar de la carpeta", false, delegate { int i = apps.IndexOf(c); Vaciar(c, a); a.Aparece.Fijar(0); apps.Insert(Math.Min(i + 1, apps.Count), a); GuardarOrden(); Refrescar(); }));
                m.Items.Add(Op("Quitar del dock", false, delegate { Vaciar(c, a); Grafico.Soltar(ref a.Icono); GuardarOrden(); Refrescar(); })); hoja.Abrir(new MenuVidrio(m.Items, escala), hoja.ZonaDe.X + hoja.Raton.X, hoja.ZonaDe.Y + hoja.Raton.Y, monitor, true);
            };
            AbrirHoja(k, c);
        }
        void MenuCarpeta(App c)
        {
            menu.Items.Add(Op("Abrir", false, delegate { AbrirCarpeta(c, false); })); menu.Items.Add(Op("Cambiar el nombre", false, delegate { AbrirCarpeta(c, true); })); menu.Items.Add(Op("Deshacer la carpeta", false, delegate { Deshacer(c); })); menu.Items.Add(Op("Quitar del dock", false, delegate { Desanclar(c); })); menu.Items.Add(new ToolStripSeparator());
        }
        public string Carpetas() { string s = ""; foreach (App a in apps) if (a.Dentro != null) s += "[" + a.Nombre + ": " + string.Join(", ", a.Dentro.ConvertAll<string>(delegate(App q) { return q.Nombre + (q.Icono.Ver == IntPtr.Zero ? " SIN ICONO" : ""); }).ToArray()) + "]"; return s == "" ? "ninguna" : s; }
        public int Fijas { get { return apps.FindAll(delegate(App a) { return a.Anclada && a.Accion == null; }).Count; } }
        public double AnchoCelda { get { return Celda; } }
        public void FotoFantasma(string f) { Win.SetWindowDisplayAffinity(fantasma.Handle, 0); System.Threading.Thread.Sleep(120); Rectangle r = fantasma.Bounds; Win.RECT q; Win.GetWindowRect(fantasma.Handle, out q); r = Rectangle.FromLTRB(q.L - 40, q.T - 40, q.L + 120, q.T + 120); using (Bitmap b = new Bitmap(r.Width, r.Height)) { using (Graphics x = Graphics.FromImage(b)) x.CopyFromScreen(r.Location, Point.Empty, r.Size); b.Save(f); } Win.SetWindowDisplayAffinity(fantasma.Handle, 0x11); }
        public string Dicho { get { return aviso; } }
    }

    static partial class Programa
    {
        static void LeerCarpetas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>();
            pasos.Add(new KeyValuePair<int, Action>(3000, delegate { d.Cuadro(Path.Combine(dir, "otra-vez.png")); File.WriteAllText(Path.Combine(dir, "datos.txt"), "Al volver a abrir: " + d.Carpetas() + Environment.NewLine); d.Despedir(); })); Correr(pasos, log, dir);
        }
        // Menus de la carpeta, una tercera aplicacion y el dock escondido. No abre programas ni mueve el raton de verdad.
        static void PruebaCarpetas2(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; const string M = "Mapa de caracteres"; const MouseButtons I = MouseButtons.Left, R = MouseButtons.Right; int fijas = 0; Func<string> carpeta = delegate { return d.Carpetas().Substring(1).Split(':')[0]; }; Func<string> todo = delegate { return d.Carpetas() + ", fijas +" + (d.Fijas - fijas); };
            Action<string> coge = delegate(string s) { while (d.MenuDe.Busqueda.Length > 0) d.MenuDe.Letra((char)8); foreach (char c in s) d.MenuDe.Letra(c); h.Cuadro(null); h.Cuadro(null); h.Mover(h.Sitio("app0")); h.Cuadro(null); h.Pulsar(); Point p = h.Sitio("app0"); h.Mover(new Point(p.X + 6, p.Y + 12)); h.Mover(new Point(p.X + 30, p.Y + 90)); };
            Action<string> encima = delegate(string n) { for (int i = 0; i < 25; i++) { h.Mover(d.Sitio(n)); d.Cuadro(null); } }; Action final = delegate { for (int i = 0; i < 3; i++) { Point p = d.CentroDe(d.Fijas + d.Primeros - 1); h.Mover(new Point(p.X + (int)(d.AnchoCelda * .8), p.Y)); d.Cuadro(null); } };
            Action<string> clic = delegate(string id) { h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(I); }; Action<MouseButtons> pulsa = delegate(MouseButtons q) { Point p = d.Sitio(carpeta()); d.Mover(p); d.Pulsar(p, q); d.Levantar(p, q); }; Action derecho = delegate { h.Mover(h.Sitio("dentro0")); h.Cuadro(null); h.Pulsar(false); h.Levantar(R); };
            Action<string> juntar = delegate(string n) { en(900, delegate { coge(n); encima(d.Carpetas() == "ninguna" ? M : carpeta()); }); en(600, delegate { h.Levantar(I); }); };
            en(6000, delegate { fijas = d.Fijas; d.Pulsa("Inicio"); }); en(1200, delegate { coge("mapa de"); final(); }); en(400, delegate { h.Levantar(I); });
            juntar("calculadora"); en(700, delegate { log.AppendLine("De la ventana encima de otra: " + todo()); }); juntar("bloc de notas"); en(700, delegate { log.AppendLine("Tercera: " + todo()); h.Cerrar(); });
            en(800, delegate { pulsa(I); }); en(900, delegate { derecho(); }); en(900, delegate { log.AppendLine("Clic derecho dentro: menu " + (h.Actual is MenuVidrio)); clic("linea1"); }); en(900, delegate { log.AppendLine("Sacar de la carpeta: " + todo()); pulsa(R); });
            en(900, delegate { log.AppendLine("Clic derecho en la carpeta: menu " + (h.Actual is MenuVidrio)); clic("linea2"); }); en(900, delegate { log.AppendLine("Deshacer: " + todo()); d.Pulsa("Inicio"); });
            juntar("calculadora"); en(700, delegate { log.AppendLine("Una ya puesta, otra vez encima: " + todo()); h.Cerrar(); }); en(800, delegate { if (d.Carpetas() != "ninguna") pulsa(I); }); en(900, delegate { derecho(); }); en(900, delegate { clic("linea2"); });
            en(900, delegate { log.AppendLine("Quitar una de dos: " + todo()); d.Salir(); d.AutoOcultar(true); }); en(1500, delegate { log.AppendLine("Ocultar: escondido " + d.Escondido); d.Pulsa("Inicio"); }); en(1200, delegate { coge("calculadora"); }); en(600, delegate { log.AppendLine("Al coger una: escondido " + d.Escondido); final(); }); en(400, delegate { h.Levantar(I); });
            en(700, delegate { log.AppendLine("Soltada: " + todo()); h.Cerrar(); d.Salir(); }); en(1800, delegate { log.AppendLine("Despues: escondido " + d.Escondido); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
        // Usa el Mapa de caracteres y la Calculadora en la copia. No mueve el raton de verdad.
        static void PruebaCarpetas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; const string M = "Mapa de caracteres", C = "Calculadora"; const MouseButtons I = MouseButtons.Left; int fijas = 0; Func<string, string> f = delegate(string n) { return Path.Combine(dir, n + ".png"); }; Func<string, string> est = delegate(string n) { return d.Estado(n).Split(';')[0]; };
            Action<string> busca = delegate(string s) { while (d.MenuDe.Busqueda.Length > 0) d.MenuDe.Letra((char)8); foreach (char c in s) d.MenuDe.Letra(c); h.Cuadro(null); h.Cuadro(null); };
            Action<string> coge = delegate(string id) { h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); Point p = h.Sitio(id); h.Mover(new Point(p.X + 6, p.Y + 12)); h.Mover(new Point(p.X + 30, p.Y + 90)); }; Action<string> clic = delegate(string id) { h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(I); };
            Func<Point> final = delegate { Point p = d.CentroDe(d.Fijas + d.Primeros - 1); return new Point(p.X + (int)(d.AnchoCelda * .8), p.Y); }; // La ultima de las fijas.
            Action<Point> va = delegate(Point p) { h.Mover(p); d.Cuadro(null); d.Cuadro(null); h.Mover(p); };
            en(7000, delegate { fijas = d.Fijas; d.Pulsa("Inicio"); });
            en(1200, delegate { busca("mapa de"); coge("app0"); log.AppendLine("Coger: sacando " + h.Sacando + ", icono suelto " + d.ConFantasma + ", fijas igual " + (d.Fijas == fijas)); });
            en(300, delegate { d.FotoFantasma(f("fantasma")); va(final()); });
            en(500, delegate { log.AppendLine("Sobre el dock: hueco abierto " + (d.Fijas == fijas + 1) + ", icono suelto " + d.ConFantasma + ", dice <" + d.Dicho + ">"); d.Cuadro(f("hueco")); h.Mover(new Point(h.PanelDe.X + 300, h.PanelDe.Y + 300)); log.AppendLine("Al alejarse: fijas igual " + (d.Fijas == fijas) + ", icono suelto " + d.ConFantasma); h.Levantar(I); });
            en(500, delegate { log.AppendLine("Soltar fuera: " + est(M) + ", panel abierto " + h.Abierta + ", icono suelto " + d.ConFantasma); coge("app0"); va(final()); });
            en(500, delegate { h.Levantar(I); }); en(700, delegate { log.AppendLine("Soltar en el dock: " + est(M) + ", fijas +" + (d.Fijas - fijas) + ", panel abierto " + h.Abierta); coge("app0"); va(final()); });
            en(500, delegate { h.Levantar(I); }); en(600, delegate { log.AppendLine("Otra vez la misma: fijas +" + (d.Fijas - fijas)); busca("calculadora"); coge("app0"); va(final()); });
            en(500, delegate { h.Levantar(I); }); en(700, delegate { log.AppendLine("Calculadora: " + est(C) + ", fijas +" + (d.Fijas - fijas)); h.Cerrar(); });
            Action sobre = delegate { Point p = d.Sitio(C); d.Mover(p); d.Pulsar(p, I); for (int i = 0; i < 8; i++) { d.Mover(new Point((int)(p.X + (d.Sitio(M).X - p.X) * (i + 1) / 8.0), p.Y)); d.Cuadro(null); } for (int i = 0; i < 25; i++) { d.Mover(d.Sitio(M)); d.Cuadro(null); } };
            en(900, delegate { sobre(); }); en(700, delegate { log.AppendLine("Quieto encima: dice <" + d.Dicho + ">"); d.Cuadro(f("juntar")); d.Levantar(d.Sitio(M), I); });
            en(900, delegate { log.AppendLine("Carpeta: " + d.Carpetas() + ", fijas +" + (d.Fijas - fijas)); d.Cuadro(f("carpeta")); Point p = d.Sitio(d.Carpetas().Substring(1).Split(':')[0]); d.Pulsar(p, I); d.Levantar(p, I); });
            en(1200, delegate { log.AppendLine("Clic: abierta " + (h.Abierta && h.Actual is Cajon) + ", dentro " + h.Botones("dentro").Count); h.Mover(new Point(-9999, -9999)); h.Cuadro(f("abierta")); clic("nombre"); for (int i = 0; i < 20; i++) h.Actual.Letra((char)8); foreach (char c in "Mis | cosas") h.Actual.Letra(c); });
            en(300, delegate { h.Cuadro(f("nombre")); h.Actual.Tecla(Keys.Enter); log.AppendLine("Cambiar el nombre: " + d.Carpetas()); clic("dentro0"); });
            en(2500, delegate { log.AppendLine("Abrir la de dentro: " + est(M) + ", panel abierto " + h.Abierta); Point p = d.Sitio("Mis  cosas"); d.Pulsar(p, I); d.Levantar(p, I); });
            en(900, delegate { clic("dentro0"); }); en(1500, delegate { log.AppendLine("Otra vez, no se duplica: " + est(M)); d.CerrarApp(M); });
            en(1500, delegate { log.AppendLine("Al cerrarla: " + est(M) + ", " + d.Carpetas()); Point p = d.Sitio("Mis  cosas"); d.Pulsar(p, I); d.Levantar(p, I); });
            en(1000, delegate { Point p = d.Sitio("Mis  cosas"); d.Pulsar(p, I); d.Levantar(p, I); log.AppendLine("Segundo clic la cierra: " + !h.Abierta); }); en(900, delegate { Point p = d.Sitio("Mis  cosas"); d.Pulsar(p, I); d.Levantar(p, I); });
            en(1200, delegate { coge("dentro1"); va(final()); }); en(500, delegate { h.Levantar(I); });
            en(900, delegate { log.AppendLine("Sacar una: carpetas " + d.Carpetas() + "; " + est(M) + "; " + est(C) + "; panel abierto " + h.Abierta); d.Cuadro(f("sacada")); sobre(); });
            en(700, delegate { d.Levantar(d.Sitio(M), I); }); en(900, delegate { log.AppendLine("Juntar de nuevo: " + d.Carpetas() + ", fijas +" + (d.Fijas - fijas)); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}