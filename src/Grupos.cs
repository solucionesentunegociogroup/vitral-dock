using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Una ventana de un grupo: que aplicacion es y que parte de la pantalla ocupa.
    sealed class Hueco { public const string Marca = "grupo:"; public App A; public double X, Y, W, H; public bool Toda; public int Pantalla, Veces, Quieta; public IntPtr V; }

    // Panel para escribir un nombre, o para buscar algo y elegir entre lo encontrado.
    sealed class Escribir : Contenido
    {
        readonly double e; readonly string titulo, pista; readonly Action<string> vale; int sel; public string Texto = "", Nota = ""; public int Tope = 40; public bool Oculto, Ensena; public List<KeyValuePair<string, Action>> Opciones = new List<KeyValuePair<string, Action>>();
        public Escribir(double escala, string titulo, string pista, string texto, Action<string> vale) { e = escala; this.titulo = titulo; this.pista = pista; Texto = texto; this.vale = vale; }
        public override double Ancho { get { return 420 * e; } }
        public override double Alto { get { return (122 + Opciones.Count * 42 + (Nota != "" ? 26 : 0)) * e; } }
        public override double Esquina { get { return 28; } }
        public override bool Flota { get { return true; } }
        public void Poner(List<KeyValuePair<string, Action>> l, string nota) { Opciones = l; Nota = nota; sel = 0; if (H != null && H.Actual == this) H.Despertar(); }
        public override void Letra(char c) { if (c == 8) { if (Texto.Length > 0) Texto = Texto.Substring(0, Texto.Length - 1); } else if (c >= 32 && c != 127 && (c != '|' || Oculto) && Texto.Length < Tope) Texto += c; else return; Opciones.Clear(); Nota = ""; }
        public override void Tecla(Keys k) { if (k == Keys.Down && Opciones.Count > 0) sel = (sel + 1) % Opciones.Count; else if (k == Keys.Up && Opciones.Count > 0) sel = (sel + Opciones.Count - 1) % Opciones.Count; else if (k == Keys.Enter) Vale(); }
        void Vale() { if (Opciones.Count > 0) { Action a = Opciones[sel].Value; H.Cerrar(); a(); } else if (Texto.Trim() != "") vale(Oculto ? Texto : Texto.Trim()); }
        public override void Pintar(double x, double y, double op)
        {
            double W = Ancho, m = 20 * e, cy = y + 82 * e; H.Texto(titulo, 15.5, W - 2 * m, x + m, y + 32 * e, 0, op); double bw = 88 * e, bh = 38 * e, bx = x + W - m - bw; H.Fondo(x + m, cy - bh / 2, bx - x - m - 10 * e, bh, bh / 2, .12 * op, null);
            double tw = Texto == "" ? 0 : H.Texto(Oculto && !Ensena ? new string('•', Texto.Length) : Texto, 14.5, bx - x - m - (Oculto ? 80 : 44) * e, x + m + 14 * e, cy, 0, op); if (Oculto) { double ox = bx - 46 * e; H.Boton("ensena", ox, cy - 15 * e, 30 * e, 30 * e, 15 * e, 0, op, delegate { Ensena = !Ensena; }); H.Simbolo(Ensena ? "\uED1A" : "\uE7B3", 14, ox + 15 * e, cy, .8 * op); } if (Texto == "") H.Texto(pista, 14.5, bx - x - m - 44 * e, x + m + 20 * e, cy, 0, .45 * op); H.Fondo(x + m + 15 * e + tw, cy - 9 * e, 2 * e, 18 * e, 1.01, .85 * op, null);
            H.Fondo(bx, cy - bh / 2, bw, bh, bh / 2, op, new[] { .04f, .48f, 1f }); H.Boton("vale", bx, cy - bh / 2, bw, bh, bh / 2, 0, op, Vale); H.Texto("Aceptar", 13, bw, bx + bw / 2, cy, .5, op); double oy = y + 110 * e; if (Nota != "") { H.Texto(Nota, 12.5, W - 2 * m, x + m, oy + 12 * e, 0, .7 * op); oy += 26 * e; }
            for (int i = 0; i < Opciones.Count; i++) { int n = i; if (i == sel) H.Fondo(x + m, oy, W - 2 * m, 38 * e, 13 * e, .18 * op, null); H.Boton("opcion" + i, x + m, oy, W - 2 * m, 38 * e, 13 * e, 0, op, delegate { sel = n; Vale(); }); H.Texto(Opciones[i].Key, 13, W - 2 * m - 24 * e, x + m + 12 * e, oy + 19 * e, 0, op); oy += 42 * e; }
        }
    }

    sealed partial class Dock
    {
        readonly Timer abreGrupo = new Timer(); List<Hueco> abriendo; DateTime limiteGrupo;
        public bool GrupoListo { get { return abriendo == null; } }
        // Las ventanas que se ven ahora, de la de arriba a la de abajo.
        public List<Hueco> LeerHuecos(Predicate<IntPtr> cuales)
        {
            List<Hueco> l = new List<Hueco>(); Screen[] ps = Screen.AllScreens;
            foreach (IntPtr v in Win.VentanasDeApps())
            {
                if (l.Count == 8 || Win.IsIconic(v) || cuales != null && !cuales(v)) continue; IntPtr h = v; App de = apps.Find(delegate(App a) { return a.Ventanas.Contains(h); }); if (de == null) continue; Rectangle r = Win.Marco(h); if (r.IsEmpty) continue;
                Hueco q = new Hueco(); Screen s = Screen.FromHandle(h); Rectangle z = s.WorkingArea; q.Pantalla = Math.Max(0, Array.FindIndex(ps, delegate(Screen p) { return p.DeviceName == s.DeviceName; })); q.Toda = Win.IsZoomed(h);
                q.X = (r.X - z.X) / (double)z.Width; q.Y = (r.Y - z.Y) / (double)z.Height; q.W = r.Width / (double)z.Width; q.H = r.Height / (double)z.Height; if (q.Toda) { q.X = q.Y = 0; q.W = q.H = 1; }
                q.A = new App(); q.A.Nombre = de.Nombre; q.A.Exe = de.Exe; q.A.Aumid = de.Aumid; q.A.Ruta = de.Ruta.StartsWith("shell:") || !de.Anclada ? de.Ruta : Path.GetFileName(de.Ruta); l.Add(q);
            }
            return l;
        }
        static string NombreGrupo(List<Hueco> l) { List<string> n = new List<string>(); foreach (Hueco h in l) if (!n.Contains(h.A.Nombre)) n.Add(h.A.Nombre); return (n.Count == 1 ? n[0] : n.Count == 2 ? n[0] + " y " + n[1] : n[0] + " y " + (n.Count - 1) + " más").Replace('|', ' '); }
        void PedirGrupo()
        {
            List<Hueco> l = LeerHuecos(null); if (l.Count == 0) { Programa.Avisar("No hay ventanas que guardar", "Abre y coloca las que quieras. Las minimizadas no entran."); return; }
            Escribir q = new Escribir(escala, l.Count == 1 ? "Guardar 1 ventana como grupo" : "Guardar " + l.Count + " ventanas como grupo", "Nombre", NombreGrupo(l), delegate(string n) { hoja.Cerrar(); GuardarGrupo(n, l); }); Flotar(q);
        }
        public void GuardarGrupo(string nombre, List<Hueco> l)
        {
            App g_ = HacerGrupo(nombre, l); if (g_ == null) return; PonerIcono(g_); int n = 0; while (n < apps.Count && apps[n].Anclada) n++; apps.Insert(n, g_); GuardarOrden(); Refrescar(); Impulso(g_);
        }
        App HacerGrupo(string nombre, List<Hueco> l)
        {
            foreach (Hueco h in l) { App a = Anclada(aj.RutaDe(h.A.Ruta)); if (a.Exe == "" && !a.Ruta.StartsWith("shell:")) a.Exe = a.Ruta; if (a.Aumid == "") a.Aumid = h.A.Aumid; if (h.A.Nombre != null) a.Nombre = h.A.Nombre; string r = h.A.Ruta; h.A = a; h.A.Ruta = r; }
            if (l.Count == 0) return null; App g_ = new App(); g_.Nombre = nombre; g_.Ruta = Hueco.Marca; g_.Anclada = true; g_.Grupo = l; return g_;
        }
        static string Num(double v) { return v.ToString("0.#####", CultureInfo.InvariantCulture); }
        static string AnclaGrupo(App a) { return Hueco.Marca + a.Nombre + "|" + string.Join("|", a.Grupo.ConvertAll<string>(delegate(Hueco h) { return string.Join("*", new[] { h.A.Ruta, Num(h.X), Num(h.Y), Num(h.W), Num(h.H), h.Toda ? "1" : "0", h.Pantalla.ToString() }); }).ToArray()); }
        App LeerGrupo(string s)
        {
            string[] p = s.Substring(Hueco.Marca.Length).Split('|'); List<Hueco> l = new List<Hueco>();
            for (int i = 1; i < p.Length; i++)
            {
                string[] c = p[i].Split('*'); if (c.Length != 7) continue; double[] v = new double[4]; bool bien = true; for (int k = 0; k < 4; k++) bien &= double.TryParse(c[k + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out v[k]); string r = aj.RutaDe(c[0]); int pa; if (!bien || !int.TryParse(c[6], out pa) || !r.StartsWith("shell:") && !File.Exists(r)) continue;
                Hueco h = new Hueco(); h.A = new App(); h.A.Ruta = c[0]; h.X = v[0]; h.Y = v[1]; h.W = v[2]; h.H = v[3]; h.Toda = c[5] == "1"; h.Pantalla = pa; l.Add(h);
            }
            return HacerGrupo(p[0], l);
        }
        // Las ventanas pequenas se ensenan algo mayores, para que se reconozca su icono.
        static RectangleF Plano(Hueco h) { double w = Math.Max(.46, Math.Min(1, h.W)), a = Math.Max(.48, Math.Min(1, h.H)), x = Math.Max(0, Math.Min(1 - w, h.X)), y = Math.Max(0, Math.Min(1 - a, h.Y)); return new RectangleF((float)(28 + 200 * x), (float)(38 + 180 * y), (float)(200 * w) - 6, (float)(180 * a) - 6); }
        // El icono es un plano en pequeno: cada ventana en su sitio, con su icono.
        Bitmap DibujarGrupo(App a)
        {
            Bitmap b = Placa.Carpeta(); using (Graphics q = Graphics.FromImage(b))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.InterpolationMode = InterpolationMode.HighQualityBicubic;
                for (int i = a.Grupo.Count - 1; i >= 0; i--)
                {
                    Hueco h = a.Grupo[i]; RectangleF r = Plano(h); float d = 26;
                    using (GraphicsPath p = new GraphicsPath()) { p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); using (SolidBrush s = new SolidBrush(Color.FromArgb(225, 246, 248, 252))) q.FillPath(s, p); using (Pen s = new Pen(Color.FromArgb(70, 40, 50, 70), 3)) q.DrawPath(s, p); }
                    App m = h.A; string ruta = aj.RutaDe(m.Ruta); using (Bitmap c = Win.Icono(ruta) ?? (m.Exe != "" ? Win.Icono(m.Exe) : null) ?? SystemIcons.Application.ToBitmap()) { float k = Math.Min(92, Math.Min(r.Width, r.Height) * .78f); q.DrawImage(c, r.X + (r.Width - k) / 2, r.Y + (r.Height - k) / 2, k, k); }
                }
            }
            return b;
        }
        void AbrirGrupo(App g_)
        {
            abriendo = g_.Grupo; limiteGrupo = DateTime.UtcNow.AddSeconds(30); foreach (Hueco h in abriendo) { h.V = IntPtr.Zero; h.Veces = h.Quieta = 0; } Asignar();
            foreach (Hueco h in abriendo) if (h.V == IntPtr.Zero) try { string r = aj.RutaDe(h.A.Ruta); if (r.StartsWith("shell:")) Process.Start("explorer.exe", r); else Process.Start(r); } catch (Exception x) { h.Veces = 99; Programa.Avisar("No se pudo abrir " + h.A.Nombre, x.Message); }
            Impulso(g_); abreGrupo.Interval = 250; abreGrupo.Tick -= Colocando; abreGrupo.Tick += Colocando; abreGrupo.Start();
        }
        void Asignar()
        {
            List<IntPtr> vs = Win.VentanasDeApps(); foreach (Hueco h in abriendo) vs.Remove(h.V);
            foreach (Hueco x in abriendo) { Hueco h = x; if (h.V != IntPtr.Zero || h.Veces == 99) continue; int i = vs.FindIndex(delegate(IntPtr v) { return Coincide(h.A, Win.Exe(v), Win.Aumid(v)); }); if (i >= 0) { h.V = vs[i]; vs.RemoveAt(i); } }
        }
        // Algunas aplicaciones ensenan antes una portada, o recuperan su ultimo sitio al terminar de abrirse: se insiste hasta que la ventana lleva un segundo donde debe.
        void Colocando(object s, EventArgs a)
        {
            foreach (Hueco x in abriendo) if (x.V != IntPtr.Zero && !Win.IsWindow(x.V)) { x.V = IntPtr.Zero; x.Veces = x.Quieta = 0; } Asignar(); bool falta = false; Screen[] ps = Screen.AllScreens;
            foreach (Hueco h in abriendo)
            {
                if (h.V == IntPtr.Zero) { falta |= h.Veces != 99; continue; } if (h.Quieta >= 4 || h.Veces >= 24) continue; if (Control.MouseButtons != MouseButtons.None && Win.GetForegroundWindow() == h.V) { h.Veces = 24; continue; } h.Veces++; falta = true; Rectangle z = (h.Pantalla < ps.Length ? ps[h.Pantalla] : Screen.PrimaryScreen).WorkingArea;
                if (h.Toda) { if (Win.IsZoomed(h.V) && Screen.FromHandle(h.V).WorkingArea == z) { h.Quieta++; continue; } h.Quieta = 0; if (Win.IsIconic(h.V)) Win.Recuperar(h.V); if (Screen.FromHandle(h.V).WorkingArea != z) Win.Colocar(h.V, new Rectangle(z.X + z.Width / 8, z.Y + z.Height / 8, z.Width * 3 / 4, z.Height * 3 / 4)); Win.ShowWindow(h.V, 3); continue; }
                Rectangle q = new Rectangle(z.X + (int)Math.Round(h.X * z.Width), z.Y + (int)Math.Round(h.Y * z.Height), (int)Math.Round(h.W * z.Width), (int)Math.Round(h.H * z.Height)), era = Win.Marco(h.V); if (era.Location == q.Location && (era.Size == q.Size || h.Veces > 4) && !Win.IsIconic(h.V) && !Win.IsZoomed(h.V)) { h.Quieta++; continue; } h.Quieta = 0; Win.Colocar(h.V, q);
            }
            if (falta && DateTime.UtcNow < limiteGrupo) return; abreGrupo.Stop(); for (int i = abriendo.Count - 1; i >= 0; i--) if (abriendo[i].V != IntPtr.Zero) Win.AlFrente(abriendo[i].V); abriendo = null;
        }
        void MenuGrupo(App g_)
        {
            menu.Items.Add(Op("Abrir el grupo", false, delegate { AbrirGrupo(g_); })); menu.Items.Add(Op("Cambiar el nombre", false, delegate { Flotar(new Escribir(escala, "Nombre del grupo", "Nombre", g_.Nombre, delegate(string n) { g_.Nombre = n; hoja.Cerrar(); GuardarOrden(); textoDe = null; })); }));
            menu.Items.Add(Op("Guardar las ventanas de ahora aquí", false, delegate { List<Hueco> l = LeerHuecos(null); App n = HacerGrupo(g_.Nombre, l); if (n == null) { Programa.Avisar("No hay ventanas que guardar", "El grupo se queda como estaba."); return; } g_.Grupo = l; PonerIcono(g_); GuardarOrden(); })); menu.Items.Add(Op("Quitar del dock", false, delegate { Desanclar(g_); })); menu.Items.Add(new ToolStripSeparator());
        }
    }

    static partial class Programa
    {
        // Con el Mapa de caracteres y una ventana de prueba: guarda el grupo, las desordena, cierra una y lo abre.
        static void PruebaGrupos(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; const string G = "Trabajo de prueba"; const MouseButtons I = MouseButtons.Left; Rectangle q1 = Rectangle.Empty, z = Rectangle.Empty; IntPtr m1 = IntPtr.Zero, m2 = IntPtr.Zero;
            Func<List<IntPtr>> mapas = delegate { List<IntPtr> l = new List<IntPtr>(); foreach (Process p in Process.GetProcessesByName("charmap")) { p.Refresh(); if (p.MainWindowHandle != IntPtr.Zero) l.Add(p.MainWindowHandle); } return l; }; Func<IntPtr, string> donde = delegate(IntPtr h) { Rectangle r = Win.Marco(h); return (r.X - z.X) + "," + (r.Y - z.Y); };
            en(5000, delegate { Process.Start("charmap.exe"); }); en(1200, delegate { Process.Start("charmap.exe"); });
            en(2500, delegate { List<IntPtr> l = mapas(); if (l.Count != 2) throw new InvalidOperationException("mapas " + l.Count); z = Screen.PrimaryScreen.WorkingArea; m1 = l[0]; m2 = l[1]; Size t = Win.Marco(m1).Size; Win.Colocar(m1, new Rectangle(z.X + 200, z.Y + 150, t.Width, t.Height)); Win.Colocar(m2, new Rectangle(z.X + 1200, z.Y + 420, t.Width, t.Height)); });
            en(700, delegate { List<Hueco> l = d.LeerHuecos(delegate(IntPtr h) { return h == m1 || h == m2; }); log.AppendLine("Ventanas del grupo: " + l.Count + ", en " + donde(m1) + " y " + donde(m2)); d.GuardarGrupo(G, l); string[] ini = File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ajustes.ini")); log.AppendLine("Guardado: " + Array.Exists(ini, delegate(string s) { return s.StartsWith("ancla=grupo:" + G + "|"); })); });
            en(900, delegate { d.Mover(d.Sitio(G)); }); en(500, delegate { d.Cuadro(Path.Combine(dir, "grupo.png")); d.Salir(); Size t = Win.Marco(m1).Size; Win.Colocar(m1, new Rectangle(z.X + 700, z.Y + 600, t.Width, t.Height)); Win.PostMessage(m2, 0x10, IntPtr.Zero, IntPtr.Zero); });
            en(1500, delegate { log.AppendLine("Desordenado: ventanas " + mapas().Count + ", una en " + donde(mapas()[0])); Point p = d.Sitio(G); d.Mover(p); d.Pulsar(p, I); d.Levantar(p, I); }); en(5000, delegate { List<string> s = new List<string>(); foreach (IntPtr h in mapas()) s.Add(donde(h)); s.Sort(); log.AppendLine("Al abrir el grupo: listo " + d.GrupoListo + ", ventanas " + s.Count + ", en " + string.Join(" y ", s.ToArray())); foreach (IntPtr h in mapas()) Win.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); Point p = d.Sitio(G); d.Mover(p); d.Pulsar(p, MouseButtons.Right); d.Levantar(p, MouseButtons.Right); });
            en(1000, delegate { d.HojaDe.Cuadro(Path.Combine(dir, "menu.png")); Hoja h = d.HojaDe; h.Mover(h.Sitio("linea1")); h.Cuadro(null); h.Pulsar(); h.Levantar(I); }); en(1000, delegate { d.HojaDe.Cuadro(Path.Combine(dir, "nombre.png")); d.HojaDe.Actual.Letra('!'); d.HojaDe.Actual.Tecla(Keys.Enter); }); en(700, delegate { log.AppendLine("Cambiar el nombre: " + d.Estado(G + "!").Split(';')[0]); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}