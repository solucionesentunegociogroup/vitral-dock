using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DockPropio
{
    // Pieza de vidrio en el escritorio, debajo de las ventanas. Se mueve arrastrandola.
    abstract class Widget : Pincel
    {
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        
        readonly Lienzo lienzo = new Lienzo(); public readonly Entrada Entrada = new Entrada(); public string Id; public double Ancho = 314, Alto; public Func<Estilo> Estilo; public Action Al; public Action<Widget> Movido, Menu; public Rectangle Sitio; public bool Activa, Visible, Tapado, Simulado, Animar = true; bool encima_, lleva; Point cogido; public int Cuadros;
        readonly Muelle ver = new Muelle(0, 200, 29), luzX = new Muelle(-.45, 90, 19), luzY = new Muelle(-.86, 90, 19); public float[] Fondo_Tono; public double Fuerza; readonly Stopwatch reloj = Stopwatch.StartNew(); double antes;
        protected Widget(string id, double alto, Grafico padre, double escala)
        {
            Id = id; Alto = alto; lienzo.Bounds = new Rectangle(0, 0, 64, 64); IntPtr v = lienzo.Handle; Win.SetLayeredWindowAttributes(v, 0, 255, 2); Win.SetWindowDisplayAffinity(v, 0x11); Win.SetWindowDisplayAffinity(Entrada.Handle, 0x11); Entrada.AllowDrop = false; Preparar(new Grafico(v, 64, 64, padre), escala);
            Entrada.MouseMove += delegate { if (!Simulado) Mover(Cursor.Position); }; Entrada.MouseDown += delegate(object s, MouseEventArgs e) { if (!Simulado && e.Button == MouseButtons.Left) Pulsar(Cursor.Position); }; Entrada.MouseUp += delegate(object s, MouseEventArgs e) { if (Simulado) return; if (e.Button == MouseButtons.Right) Menu(this); else Levantar(Cursor.Position); }; Entrada.MouseLeave += delegate { if (!Simulado && !lleva) { raton = new PointF(-1, -1); Despertar(); } }; Entrada.MouseWheel += delegate(object s, MouseEventArgs e) { Rueda(e.Delta); Despertar(); };
        }
        int M { get { return (int)(34 * E); } }
        public Rectangle Zona { get { return Rectangle.Inflate(Sitio, M, M); } }
        public Size Medida_ { get { return new Size((int)(Ancho * E), (int)(Alto * E)); } }
        static readonly IntPtr Fondo_ = (IntPtr)1;
        public void Colocar(Point p, Rectangle dentro)
        {
            Size t = Medida_; int m = (int)(10 * E); p.X = Math.Max(dentro.Left + m, Math.Min(dentro.Right - t.Width - m, p.X)); p.Y = Math.Max(dentro.Top + m, Math.Min(dentro.Bottom - t.Height - m, p.Y)); Sitio = new Rectangle(p, t); Rectangle z = Zona; G.Redimensionar(z.Width, z.Height); if (Visible) Situar();
        }
        void Situar() { Rectangle z = Zona; IntPtr tras = encima_ ? (IntPtr)(-1) : Fondo_; if (encima_) Win.SetWindowPos(lienzo.Handle, tras, z.X, z.Y, z.Width, z.Height, 0x50); Win.SetWindowPos(Entrada.Handle, tras, Sitio.X, Sitio.Y, Sitio.Width, Sitio.Height, 0x50); if (!encima_) Win.SetWindowPos(lienzo.Handle, tras, z.X, z.Y, z.Width, z.Height, 0x50); } // La que recibe el raton, siempre delante de la que dibuja.
        public string Toca { get { IntPtr h = WindowFromPoint(new Point(Sitio.X + Sitio.Width / 2, Sitio.Y + Sitio.Height / 2)); return h == Entrada.Handle ? "el widget" : h == lienzo.Handle ? "su dibujo" : Win.Clase(h); } }
        static int turno, ultimo; double espera; readonly Ritmo compas = new Ritmo(); // Si salen varios a la vez, uno detras de otro.
        public void Mostrar(bool si) { if (si == Visible) return; Visible = si; if (si) { G.FondoListo = false; ver.Fijar(0); ver.Meta = 1; turno = Environment.TickCount - ultimo < 80 ? turno + 1 : 0; ultimo = Environment.TickCount; espera = turno * .08; Situar(); Despertar(); } else { Win.ShowWindow(lienzo.Handle, 0); Win.ShowWindow(Entrada.Handle, 0); Activa = false; } }
        static bool DeEscritorio(IntPtr h) { h = Win.GetAncestor(h, 2); string c = Win.Clase(h); return c == "Progman" || c == "WorkerW"; }
        // Con «Mostrar el escritorio» Windows sube el escritorio por delante de todo: entonces el widget sube tambien.
        public void Vigilar()
        {
            if (!Visible) return; int suyos = 0, escritorio = 0; for (int i = 0; i < 9; i++) { IntPtr h = WindowFromPoint(new Point(Sitio.X + Sitio.Width * (1 + i % 3) / 4, Sitio.Y + Sitio.Height * (1 + i / 3) / 4)); if (h == Entrada.Handle) suyos++; else if (DeEscritorio(h)) escritorio++; }
            if (!encima_ && escritorio > 4) { encima_ = true; Situar(); suyos = 9; } else if (encima_ && !fijo && !DeEscritorio(Win.GetForegroundWindow())) { encima_ = false; Situar(); }
            bool t = suyos == 0; if (t != Tapado) { Tapado = t; if (!t) Despertar(); }
        }
        public bool Arriba { get { return encima_; } }
        public void Subir() { encima_ = fijo = true; if (Visible) Situar(); } public void Bajar() { encima_ = fijo = false; if (Visible) Situar(); } bool fijo; // Para las pruebas.
        public Destino Destino(Rectangle pantalla) { Rectangle z = Zona; z.Offset(-pantalla.X, -pantalla.Y); return new Destino(G, z, z, Despertar); }
        public void Despertar() { if (!Visible || Tapado) return; Activa = true; Al(); }
        public void Mover(Point p)
        {
            // Tambien se puede arrastrar cogiendolo por un boton: si el raton se aleja, deja de ser un clic.
            if (pulsada != null && Math.Abs(p.X - cogido.X) + Math.Abs(p.Y - cogido.Y) > 8 * E) { pulsada = null; lleva = true; }
            if (lleva) { int dx = p.X - cogido.X, dy = p.Y - cogido.Y; if (dx == 0 && dy == 0) return; Sitio.Offset(dx, dy); cogido = p; G.Mudar(G.Ancho, G.Alto, dx, dy); Situar(); Despertar(); return; } raton = new PointF(p.X - Zona.X, p.Y - Zona.Y); Despertar();
        }
        public void Pulsar(Point p) { Mover(p); pulsada = Bajo(); lleva = pulsada == null; cogido = p; Despertar(); }
        public void Levantar(Point p) { if (lleva) { lleva = false; Movido(this); return; } Mover(p); Zona a = pulsada, q = Bajo(); pulsada = null; Despertar(); if (a != null && q != null && a.Id == q.Id && q.Clic != null) q.Clic(); }
        public Point Donde(string id) { foreach (Zona z in zonas) if (z.Id == id) return new Point((int)(Zona.X + z.R.X + z.R.Width / 2), (int)(Zona.Y + z.R.Y + z.R.Height / 2)); return Point.Empty; }
        public virtual void Rueda(int d) { } protected virtual bool Paso(double dt) { return false; }
        public virtual void Latido() { } // Una vez por segundo, si se ve.
        protected abstract void Dibujar(double x, double y, double w, double h, double op);
        public void Cuadro(string guardar)
        {
            compas.En(Sitio); double t = reloj.Elapsed.TotalSeconds, dt = compas.Paso(t, Activa && t - antes < .1); antes = t; if (!Visible || !G.FondoListo) { Activa = false; return; } Limpiar(); Compas(Animar ? dt : 1); if (!Animar) { ver.Fijar(1); espera = 0; } bool nace_ = false; if (espera > 0) { espera -= dt; nace_ = true; } bool dentro = ConRaton && !lleva; double mx = (raton.X - M) / Sitio.Width * 2 - 1, my = (raton.Y - M) / Sitio.Height * 2 - 1, ml = Math.Max(.25, Math.Sqrt(mx * mx + my * my)); luzX.Meta = dentro ? mx / ml : -.45; luzY.Meta = dentro ? my / ml : -.86; // El brillo del canto mira hacia el raton.
            bool vivo = nace_ | (espera <= 0 && ver.Paso(dt)) | luzX.Paso(dt) | luzY.Paso(dt) | Paso(dt); double op = Math.Max(0, Math.Min(1, ver.X)), x = M, y = M, W = Sitio.Width, A = Sitio.Height; Estilo es = Estilo();
            Escena e = new Escena(); e.Opacidad = (float)op; e.Dispersion = es.Dispersion; e.DockX = (float)x; e.DockY = (float)y; e.DockW = (float)W; e.DockH = (float)A; e.Radio = (float)(28 * E); e.Borde = (float)(es.Borde * E); e.Curvatura = (float)(es.Curvatura * E); e.Brillo = es.Brillo; e.LuzX = (float)luzX.X; e.LuzY = (float)luzY.X + .001f; e.E3 = .10f; e.Tinte = es.Widget; e.Contraste = 1; // Nace como una gota en su centro y se derrama hasta su medida. Lo de dentro sale despues, ya en su sitio.
            if (op < 1) { double g0 = 40 * E, gw = g0 + (W - g0) * op, ga = g0 + (A - g0) * Math.Min(1, op * op * 1.1); e.DockX = (float)(x + (W - gw) / 2); e.DockY = (float)(y + (A - ga) / 2); e.DockW = (float)gw; e.DockH = (float)ga; e.Radio = (float)((28 + 60 * (1 - op)) * E); e.Tiembla = (float)(9 * E * op * (1 - op)); e.Fase = (float)(t * 14); e.Opacidad = (float)Math.Min(1, op * 5); op = Math.Max(0, op * 3.4 - 2.4); }
            G.Empezar(e, (float)(es.Desenfoque(14) * E), new Rectangle(0, 0, G.Ancho, G.Alto)); Zona q = Bajo(); encima = pulsada != null ? pulsada.Id : q == null ? "" : q.Id; zonas.Clear(); if (Fondo_Tono != null) Fondo(x, y, W, A, 28 * E, Fuerza * op, Fondo_Tono); Dibujar(M, y, Sitio.Width, Sitio.Height, op); if (guardar != null) G.Guardar(guardar); G.Presentar(); Cuadros++; Activa = vivo || Luciendo || Grafico.Virando;
        }
    }

    sealed partial class Dock
    {
        readonly List<Widget> widgets = new List<Widget>(); WTiempo wtiempo; readonly System.Windows.Forms.Timer segundo = new System.Windows.Forms.Timer();
        public Widget WidgetDe(string id) { return widgets.Find(delegate(Widget w) { return w.Id == id; }); }
        bool ConWidgets { get { return widgets.Exists(delegate(Widget w) { return w.Visible && !w.Tapado; }); } }
        void PrepararWidgets()
        {
            WPendientes lista = new WPendientes(g, escala, AppDomain.CurrentDomain.BaseDirectory); lista.Pedir = delegate { Escribir p = new Escribir(escala, "Añadir a pendientes", "¿Qué hay que hacer?", "", delegate(string s) { hoja.Cerrar(); lista.Apuntar(s); }); p.Tope = 90; Flotar(p); };
            Memoria.Hito("w lista"); widgets.Add(new WReloj(g, escala)); Memoria.Hito("w reloj"); widgets.Add(new WCalendario(g, escala, delegate { if (superior != null && ConBarra && aj.Reloj) superior.Clic("hora"); else reloj.Accion(); })); Memoria.Hito("w calendario"); widgets.Add(wtiempo = new WTiempo(g, escala, entrada)); Memoria.Hito("w tiempo"); widgets.Add(new WEquipo(g, escala, entrada)); Memoria.Hito("w equipo"); widgets.Add(lista); widgets.Add(new WMusica(g, escala, musica)); Memoria.Hito("w musica"); wtiempo.Ciudad = aj.Ciudad; wtiempo.Lat = aj.Lat; wtiempo.Lon = aj.Lon; wtiempo.Pedir = PedirCiudad;
            foreach (Widget w in widgets) { w.Simulado = Simulado; w.Animar = animar; w.Al = Empujar; w.Estilo = delegate { return Estilo.De(aj); }; w.Menu = MenuWidget; w.Movido = delegate(Widget q) { q.Colocar(Alinear(q), Dentro); aj.Sitios[q.Id] = (q.Sitio.X - monitor.X) + ";" + (q.Sitio.Y - monitor.Y); aj.Guardar(); Reiniciar(); }; }
            segundo.Interval = 1000; segundo.Tick += delegate { segundo.Interval = 1020 - DateTime.Now.Millisecond; VerWidgets(); VigilarEsquinas(); foreach (Widget w in widgets) { w.Vigilar(); if (w.Visible && !w.Tapado) w.Latido(); } if (ConWidgets && captura == null) Mostrar(); }; segundo.Start(); Memoria.Hito("w preparados"); AcomodarWidgets(); Memoria.Hito("w colocados"); VerWidgets();
        }
        Rectangle Dentro { get { return Rectangle.FromLTRB(monitor.Left, (int)Techo_, monitor.Right, monitor.Bottom - (int)(aj.Ocultar ? 0 : AltoDock + 18 * escala)); } }
        // Al soltarlo cerca de otro, se pone a su altura o a su lado, con la misma separacion.
        Point Alinear(Widget q)
        {
            Rectangle r = q.Sitio; int cerca = (int)(14 * escala), hueco = cerca, mejorX = cerca + 1, mejorY = cerca + 1, x = r.X, y = r.Y;
            foreach (Widget w in widgets)
            {
                if (w == q || !w.Visible) continue; Rectangle o = w.Sitio; bool alLado = r.Bottom > o.Top - cerca && r.Top < o.Bottom + cerca, enColumna = r.Right > o.Left - cerca && r.Left < o.Right + cerca; if (!alLado && !enColumna) continue;
                foreach (int c in new[] { o.Left, o.Right - r.Width, o.Right + hueco, o.Left - hueco - r.Width }) if (Math.Abs(c - r.X) < mejorX) { mejorX = Math.Abs(c - r.X); x = c; }
                foreach (int c in new[] { o.Top, o.Bottom - r.Height, o.Bottom + hueco, o.Top - hueco - r.Height }) if (Math.Abs(c - r.Y) < mejorY) { mejorY = Math.Abs(c - r.Y); y = c; }
            }
            return new Point(x, y);
        }
        // Los que no se han movido se apilan a la derecha, donde no suele haber iconos. Los pequenos van de dos en dos y, si no caben, empieza otra columna.
        public void AcomodarWidgets()
        {
            Rectangle z = Dentro; int hueco = (int)(14 * escala), ancha = (int)(314 * escala), izq = monitor.Right - ancha - (int)(20 * escala), y = z.Top + (int)(18 * escala), x = izq, fila = 0;
            foreach (Widget w in widgets)
            {
                Size t = w.Medida_; string s; int a, b; string[] c; Point p = new Point(izq, y);
                if (aj.Escritorio.Contains(w.Id) && !aj.Sitios.ContainsKey(w.Id))
                {
                    if (x + t.Width > izq + ancha + 2) { x = izq; y += fila + hueco; fila = 0; }
                    if (y + t.Height > z.Bottom - 10 * escala && y > z.Top + 20 * escala) { izq -= ancha + hueco; x = izq; y = z.Top + (int)(18 * escala); fila = 0; }
                    p = new Point(x, y); x += t.Width + hueco; fila = Math.Max(fila, t.Height);
                }
                if (aj.Sitios.TryGetValue(w.Id, out s) && (c = s.Split(';')).Length == 2 && int.TryParse(c[0], out a) && int.TryParse(c[1], out b)) p = new Point(monitor.X + a, monitor.Y + b); w.Colocar(p, z);
            }
        }
        void VerWidgets()
        {
            bool nuevo = false; foreach (Widget w in widgets) { bool si = aj.Escritorio.Contains(w.Id) && !cerrando && (w.Id != "musica" || musica.Hay); nuevo |= si && !w.Visible; w.Mostrar(si); } if (nuevo) Reiniciar();
        }
        public void PonerWidget(string id) { if (!aj.Escritorio.Remove(id)) aj.Escritorio.Add(id); aj.Guardar(); AcomodarWidgets(); VerWidgets(); Reiniciar(); }
        void MenuWidget(Widget w)
        {
            ContextMenuStrip m = new ContextMenuStrip(); if (w == wtiempo) m.Items.Add(Op("Cambiar de ciudad…", false, PedirCiudad)); WPendientes lp = w as WPendientes; if (lp != null) { m.Items.Add(Op("Añadir…", false, delegate { lp.Pedir(); })); if (lp.Hechos > 0) m.Items.Add(Op("Quitar los terminados", false, lp.QuitarHechos)); m.Items.Add(new ToolStripSeparator()); } m.Items.Add(Op("Quitar del escritorio", false, delegate { PonerWidget(w.Id); })); m.Items.Add(Op("Volver a su sitio", false, delegate { aj.Sitios.Remove(w.Id); aj.Guardar(); AcomodarWidgets(); Reiniciar(); })); m.Items.Add(new ToolStripSeparator()); m.Items.Add(Op("Ajustes de los widgets…", false, delegate { preferencias.Ir("escritorio"); AbrirAjustes(); })); Point p = Simulado ? w.Sitio.Location : Cursor.Position; hoja.Abrir(new MenuVidrio(m.Items, escala), p.X, p.Y, monitor, true);
        }
        void PedirCiudad()
        {
            Escribir p = null; p = new Escribir(escala, "¿De qué ciudad quieres ver el tiempo?", "Ciudad", "", delegate(string s)
            {
                p.Poner(new List<KeyValuePair<string, Action>>(), "Buscando…"); Firme.Aparte(delegate
                {
                    List<KeyValuePair<string, double[]>> l = null; try { l = WTiempo.Buscar(s); } catch (Exception) { }
                    AlVolver(delegate { List<KeyValuePair<string, Action>> o = new List<KeyValuePair<string, Action>>(); if (l != null) foreach (KeyValuePair<string, double[]> x in l) { KeyValuePair<string, double[]> q = x; o.Add(new KeyValuePair<string, Action>(q.Key, delegate { aj.Ciudad = q.Key; aj.Lat = q.Value[0]; aj.Lon = q.Value[1]; aj.Guardar(); wtiempo.Poner(q.Key, q.Value[0], q.Value[1]); })); } p.Poner(o, l == null ? "No hay conexión" : l.Count == 0 ? "No encuentro ese lugar" : ""); });
                });
            }); Flotar(p);
        }
    }

    static partial class Programa
    {
        // Los seis, en la copia. El tiempo se pide para Madrid, no para donde este la persona. Las ventanas abiertas no se tocan.
        static void PruebaWidgets(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; Ajustes a_ = d.AjustesDe; Form tapa = null; Process yo = Process.GetCurrentProcess(); TimeSpan cpu = TimeSpan.Zero; int cu = 0; Point antes = Point.Empty; string[] ids = { "reloj", "calendario", "tiempo", "equipo", "pendientes", "musica" }; string ini = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ajustes.ini"); Form fondo = null;
            Func<string> como = delegate { string s = ""; foreach (string i in ids) { Widget w = d.WidgetDe(i); s += i + (w.Visible ? w.Tapado ? " tapado" : " visible" : " no") + "; "; } return s; };
            en(5500, delegate { log.AppendLine("De fábrica: " + como() + "música sonando " + d.MusicaDe.Hay); Rectangle r = Rectangle.Empty; foreach (string i in ids) r = r.IsEmpty ? d.WidgetDe(i).Sitio : Rectangle.Union(r, d.WidgetDe(i).Sitio); Screen p = Screen.PrimaryScreen; log.AppendLine("Dentro de la pantalla: " + p.Bounds.Contains(r)); fondo = new Form(); fondo.FormBorderStyle = FormBorderStyle.None; fondo.ShowInTaskbar = false; fondo.StartPosition = FormStartPosition.Manual; fondo.Bounds = Rectangle.Inflate(r, 60, 60); fondo.BackgroundImage = Fondo(fondo.Size); fondo.TopMost = true; fondo.Show(); foreach (string i in ids) d.WidgetDe(i).Subir(); });
            en(1800, delegate { foreach (string i in ids) d.WidgetDe(i).Cuadro(Path.Combine(dir, i + ".png")); log.AppendLine("Delante: " + como() + "el ratón lo recibe " + d.WidgetDe("reloj").Toca); Widget w = d.WidgetDe("tiempo"); w.Pulsar(w.Donde("ciudad")); w.Levantar(w.Donde("ciudad")); });
            Action<string, string> toca = delegate(string i, string z) { Widget w = d.WidgetDe(i); w.Cuadro(null); w.Pulsar(w.Donde(z)); w.Levantar(w.Donde(z)); }; WPendientes lp = (WPendientes)d.WidgetDe("pendientes"); string pt = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pendientes.txt");
            en(900, delegate { log.AppendLine("Pedir la ciudad: abierto " + (h.Actual is Escribir)); foreach (char c in "Madrid") h.Actual.Letra(c); h.Actual.Tecla(Keys.Enter); }); en(3500, delegate { log.AppendLine("Encontradas: " + ((Escribir)h.Actual).Opciones.Count + " <" + ((Escribir)h.Actual).Nota + ">"); h.Cuadro(Path.Combine(dir, "ciudad.png")); h.Actual.Tecla(Keys.Enter); }); en(700, delegate { foreach (string i in ids) d.WidgetDe(i).Subir(); }); // Al cerrarse el panel, Windows sube el fondo de prueba.
            en(300, delegate { toca("pendientes", "anadir"); }); en(500, delegate { log.AppendLine("Añadir: abierto " + (h.Actual is Escribir)); foreach (char c in "Comprar pan") h.Actual.Letra(c); h.Actual.Tecla(Keys.Enter); }); en(700, delegate { foreach (string i in ids) d.WidgetDe(i).Subir(); foreach (string s in new[] { "Llamar al dentista", "Enviar el presupuesto antes del viernes por la tarde", "Regar las plantas", "Pagar la luz", "Devolver el libro" }) lp.Apuntar(s); lp.Rueda(120); lp.Rueda(120); toca("pendientes", "cosa1"); });
            en(700, delegate { lp.Cuadro(Path.Combine(dir, "pendientes2.png")); log.AppendLine("Pendientes: " + lp.Total + ", hechos " + lp.Hechos + ", guardados " + File.ReadAllLines(pt).Length + ", tachado <" + Array.Find(File.ReadAllLines(pt), delegate(string s) { return s[0] == '1'; }) + ">"); toca("pendientes", "cosa0"); lp.Cuadro(null); toca("pendientes", "quitar0"); log.AppendLine("Quitar el primero: quedan " + lp.Total + "; quitar terminados"); lp.QuitarHechos(); log.AppendLine("quedan " + lp.Total + ", fallo <" + lp.Fallo + ">"); });
            en(2300, delegate { WTiempo w = (WTiempo)d.WidgetDe("tiempo"); log.AppendLine("Tiempo: " + w.Ciudad.Split(',')[0] + ", con datos " + w.Hay + ", horas " + w.Horas + ", fallo <" + w.Fallo + ">, guardada " + File.ReadAllText(ini).Contains("ciudad=Madrid")); w.Cuadro(Path.Combine(dir, "tiempo2.png")); Widget r = d.WidgetDe("reloj"); antes = r.Sitio.Location; Point p = new Point(antes.X + 40, antes.Y + 20); r.Pulsar(p); r.Mover(new Point(p.X - 200, p.Y + 30)); r.Mover(new Point(p.X - 400, p.Y + 60)); r.Levantar(p); });
            en(1500, delegate { Widget r = d.WidgetDe("reloj"); log.AppendLine("Arrastrar: se movió " + (r.Sitio.X - antes.X) + "," + (r.Sitio.Y - antes.Y) + ", guardado " + File.ReadAllText(ini).Contains("sitio=reloj;")); r.Cuadro(Path.Combine(dir, "movido.png")); foreach (string i in ids) d.WidgetDe(i).Bajar(); fondo.Close(); tapa = new Form(); tapa.FormBorderStyle = FormBorderStyle.None; tapa.ShowInTaskbar = false; tapa.StartPosition = FormStartPosition.Manual; tapa.Bounds = new Rectangle(Screen.PrimaryScreen.Bounds.X, Screen.PrimaryScreen.Bounds.Y + 60, Screen.PrimaryScreen.Bounds.Width, 900); tapa.BackColor = Color.SteelBlue; tapa.TopMost = true; tapa.Show(); });
            en(2600, delegate { log.AppendLine("Con una ventana encima: " + como()); yo.Refresh(); cpu = yo.TotalProcessorTime; cu = d.WidgetDe("equipo").Cuadros; }); en(8000, delegate { yo.Refresh(); log.AppendLine("Tapados 8 s: CPU " + ((yo.TotalProcessorTime - cpu).TotalSeconds / 8 * 100).ToString("0.00") + " % de un nucleo, cuadros " + (d.WidgetDe("equipo").Cuadros - cu)); tapa.Close(); });
            en(2600, delegate { log.AppendLine("Sin ella: " + como()); d.PonerWidget("reloj"); d.PonerWidget("equipo"); }); en(900, delegate { log.AppendLine("Quitar dos: " + como() + "guardado " + File.ReadAllText(ini).Contains("escritorio=calendario,tiempo,pendientes,musica")); d.PreferenciasDe.Ir("escritorio"); d.AbrirAjustes(); }); en(1200, delegate { h.Cuadro(Path.Combine(dir, "ajustes.png")); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        static Bitmap Fondo(Size t) { Bitmap b = new Bitmap(t.Width, t.Height); using (Graphics g = Graphics.FromImage(b)) using (var s = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0, 0), new Point(t.Width, t.Height), Color.FromArgb(120, 190, 255), Color.FromArgb(40, 60, 170))) { g.FillRectangle(s, 0, 0, t.Width, t.Height); for (int y = 0; y < t.Height; y += 90) g.FillEllipse(Brushes.LightPink, y % 180 == 0 ? 60 : 240, y, 60, 60); } return b; }
    }
}