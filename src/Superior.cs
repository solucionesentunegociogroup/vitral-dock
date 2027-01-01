using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DockPropio
{
    // Barra de vidrio en lo alto de la pantalla: aplicacion activa, musica, estado y hora.
    sealed class Superior : Pincel
    {
        readonly Lienzo lienzo = new Lienzo(); public readonly Entrada Entrada = new Entrada();
        readonly Muelle baja = new Muelle(0, 190, 28), pw = new Muelle(0, 260, 33), cw = new Muelle(0, 260, 33), pasa = new Muelle(1, 200, 29); string dichoAntes; public Vivo Vivo; readonly bool animar; readonly Action despertar; readonly Stopwatch reloj = Stopwatch.StartNew(); readonly Timer ritmo = new Timer();
        public Func<Estilo> Estilo; public Func<int> Opaco; public Func<string> Nombre; public Func<bool> Reloj; public Musica Musica; public List<App> Estado = new List<App>(); public Action<string, double> Al; public Func<string, bool> Ve = delegate { return true; }; public App Flecha; public Func<int> Nuevas; public Func<string> Abierto = delegate { return ""; }; public Func<List<string[]>> Modos = delegate { return new List<string[]>(); };
        // Los menus de la izquierda, en orden. «logo» y «app» van delante.
        public static readonly string[][] Menus = { new[] { "archivo", "Archivo" }, new[] { "edicion", "Edición" }, new[] { "ver", "Ver" }, new[] { "ir", "Ir" }, new[] { "ventana", "Ventana" } };
        public static bool EsMenu(string id) { return id == "logo" || id == "app" || Array.Exists(Menus, delegate(string[] m) { return m[0] == id; }); }
        static readonly float[] Acento = { .04f, .48f, 1f };
        public Rectangle Zona, Monitor; Textura logo; double antes; public bool Activa, Visible, Simulado; public int Cuadros;
        public double Alto { get { return 32 * E; } }

        public Superior(Grafico padre, double escala, bool animar, Action despertar)
        {
            this.animar = animar; this.despertar = despertar; lienzo.Bounds = new Rectangle(0, 0, 64, 64); IntPtr v = lienzo.Handle; Win.SetLayeredWindowAttributes(v, 0, 255, 2);
            Win.SetWindowDisplayAffinity(v, 0x11); Win.SetWindowDisplayAffinity(Entrada.Handle, 0x11); Entrada.AllowDrop = false;
            Preparar(new Grafico(v, 64, 64, padre), escala);
            using (Icon i = Icon.ExtractAssociatedIcon(Application.ExecutablePath)) using (Bitmap b = i.ToBitmap()) logo = G.DesdeImagen(b);
            Entrada.MouseMove += delegate { if (!Simulado) Mover(Cursor.Position); };
            Entrada.MouseDown += delegate { if (!Simulado) { Mover(Cursor.Position); pulsada = Bajo(); Despertar(); } };
            Entrada.MouseUp += delegate { if (!Simulado) { Mover(Cursor.Position); Zona a = pulsada, q = Bajo(); pulsada = null; Despertar(); if (a != null && q != null && a.Id == q.Id && q.Clic != null) q.Clic(); } };
            Entrada.MouseLeave += delegate { if (!Simulado) { raton = new PointF(-1, -1); Despertar(); } };
            ritmo.Interval = 50; ritmo.Tick += delegate { if (Visible && Musica.Sonando) Despertar(); else ritmo.Stop(); };
        }
        public void Mostrar(bool si, Rectangle monitor)
        {
            Monitor = monitor; Rectangle z = new Rectangle(monitor.X, monitor.Y, monitor.Width, (int)(Alto + 14 * E)); bool cambia = z != Zona;
            if (si == Visible && !cambia) return;
            Visible = si; if (!si) { Win.ShowWindow(lienzo.Handle, 0); Win.ShowWindow(Entrada.Handle, 0); Activa = false; baja.Fijar(0); raton = new PointF(-1, -1); return; }
            Zona = z; if (cambia) G.Redimensionar(z.Width, z.Height);
            Win.SetWindowPos(lienzo.Handle, (IntPtr)(-1), z.X, z.Y, z.Width, z.Height, 0x50); Win.SetWindowPos(Entrada.Handle, (IntPtr)(-1), z.X, z.Y, z.Width, (int)Alto, 0x50);
            baja.Meta = 1; Despertar();
        }
        // Las pantallas secundarias capturan su propio fondo; la principal comparte la captura del dock.
        Captura propia; int pendiente;
        public void Capturar(Rectangle real)
        {
            propia = new Captura(G, Win.MonitorFromPoint(new Point(real.X + 5, real.Y + 5), 1), 33, delegate
            {
                if (System.Threading.Interlocked.Exchange(ref pendiente, 1) != 0) return;
                try { Entrada.BeginInvoke((Action)delegate { pendiente = 0; if (propia == null || !Visible) return; Rectangle z = new Rectangle(Zona.X - real.X, Zona.Y - real.Y, Zona.Width, Zona.Height); Destino q = new Destino(G, z, z, Despertar); propia.Recoger(q); }); }
                catch (InvalidOperationException) { }
            });
        }
        public void Captable(bool si) { Win.SetWindowDisplayAffinity(lienzo.Handle, si ? 0u : 0x11u); }
        public void Subir() { Win.SetWindowPos(lienzo.Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); Win.SetWindowPos(Entrada.Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); }
        public void Quitar() { Mostrar(false, Monitor); if (propia != null) { propia.Dispose(); propia = null; } Barra.Arriba.Soltar(Entrada.Handle); ritmo.Dispose(); lienzo.Close(); Entrada.Close(); }
        public Point Sitio(string id) { return new Point((int)CentroDe(id), (int)(Zona.Y + Alto / 2)); }
        public void Clic(string id) { Mover(Sitio(id)); Zona q = Bajo(); if (q != null && q.Clic != null) q.Clic(); raton = new PointF(-1, -1); }
        public void Despertar() { if (!Visible) return; if (Musica != null && Musica.Sonando && !ritmo.Enabled) ritmo.Start(); Activa = true; despertar(); }
        public Point? Pulso { get { if (raton.X < 0) return null; return new Point((int)(Zona.X + raton.X), (int)(Zona.Y + raton.Y)); } } // Donde esta el raton, si esta en la barra.
        public void Mover(Point p) { raton = new PointF(p.X - Zona.X, p.Y - Zona.Y); Zona q = Bajo(); string id = q == null ? "" : q.Id, ya = Abierto(); if (id != encima) Despertar();
            // Con un menu abierto basta pasar el raton por encima de otro.
            if (id != "" && id != ya && EsMenu(ya) && EsMenu(id)) Al(id, CentroDe(id));
        }
        public double IzquierdaDe(string id) { foreach (Zona z in zonas) if (z.Id == id) return Zona.X + z.R.X; return Zona.X; }
        public bool Tiene(string id) { return zonas.Exists(delegate(Zona z) { return z.Id == id; }); }
        // Centro de un boton en pantalla, para que el panel nazca justo debajo.
        public double CentroDe(string id) { foreach (Zona z in zonas) if (z.Id == id) return Zona.X + z.R.X + z.R.Width / 2; return id == "control" || id == "hora" || id == "bandeja" ? Zona.Right - 27 * E : Zona.X + Zona.Width / 2; } // Un icono oculto abre su panel a la derecha, donde estaria.
        double Opcion(string id, double x, double ancho, double my, double op)
        { Boton(id, x, my - 13 * E, ancho, 26 * E, 13 * E, abierto == id ? .22 : 0, op, delegate { Al(id, CentroDe(id)); }); return x + ancho; } string abierto = "";

        // El nombre de la aplicacion cambia fundiendose, y los menus se corren a su nuevo sitio.
        readonly Ritmo compas = new Ritmo(); readonly Muelle nom = new Muelle(1, 200, 29), corre = new Muelle(0, 300, 35); string nomAntes;
        public void Cuadro(string guardar)
        {
            compas.En(Monitor); double t = reloj.Elapsed.TotalSeconds, dt = compas.Paso(t, t - antes < .1); antes = t;
            if (!Visible || !G.FondoListo) { Activa = false; return; }
            Limpiar(); Compas(animar ? dt : 1); if (!animar) baja.Fijar(1); Estilo es = Estilo();
            // En la pildora manda el aviso corto; luego, la musica. La cuenta atras va en la suya, al lado, o sola en el centro.
            bool avisa = Vivo.Destello; string tema = avisa ? Vivo.Dicho : Musica.Hay && Ve("musica") ? Musica.Titulo : "", cuenta = Vivo.Cuenta ? Vivo.Tiempo : ""; double tw = tema == "" ? 0 : Medida(tema, 12.5, 230 * E); pw.Meta = tema == "" ? 0 : tw + (!avisa ? 66 : Vivo.Nivel >= 0 ? 92 : 42) * E;
            cw.Meta = cuenta == "" ? 0 : Medida(cuenta.Length > 5 ? "00:00:00" : cuenta.Length > 4 ? "00:00" : "0:00", 12.5, 200 * E) + 38 * E; if (tema != dichoAntes) { if (dichoAntes != null) { pasa.Fijar(0); pasa.Meta = 1; } dichoAntes = tema; } if (!animar) { pw.Fijar(pw.Meta); cw.Fijar(cw.Meta); pasa.Fijar(1); }
            bool vivo = baja.Paso(dt) | pw.Paso(dt) | cw.Paso(dt) | pasa.Paso(dt) | nom.Paso(dt); double caida = (baja.X - 1) * (Alto + 8 * E), my = Alto / 2 + caida, op = Math.Max(0, Math.Min(1, baja.X));
            Escena e = new Escena(); e.Opacidad = (float)op; e.DockX = (float)(-80 * E); e.DockY = (float)(caida - 80 * E); e.DockW = (float)(Zona.Width + 160 * E); e.DockH = (float)(80 * E + Alto);
            e.Radio = 4; e.Borde = (float)(7 * E); e.Curvatura = 0; e.Brillo = 0; e.Deshace = (float)(16 * E); e.LuzX = -.45f; e.LuzY = -.86f; e.Dispersion = Math.Min(.02f, es.Dispersion); e.Tinte = es.Barra; e.Contraste = es.BarraContraste;
            G.Empezar(e, (float)(es.Desenfoque(10) * E), new Rectangle(0, 0, Zona.Width, Zona.Height));
            Zona q = Bajo(); encima = pulsada != null ? pulsada.Id : q == null ? "" : q.Id; zonas.Clear(); abierto = Abierto();

            double x = Opcion("logo", 10 * E, 34 * E, my, op); G.Pieza(logo, 18 * E, my - 9 * E, 18 * E, 18 * E, 0, op, 1);
            string n = Nombre(); if (n != nomAntes) { if (nomAntes != null && animar) { nom.Fijar(0); nom.Meta = 1; vivo = true; } } double a = Medida(n, 13.5, 300 * E, Letra.Negra) + 20 * E; Opcion("app", x + 2 * E, a, my, op); Texto(n, 13.5, 300 * E, x + 12 * E, my, 0, op * Math.Max(0, Math.Min(1, nom.X)), Letra.Negra); x += a + 4 * E;
            corre.Meta = x; if (nomAntes == null || !animar) corre.Fijar(x); else vivo |= corre.Paso(dt); nomAntes = n; x = Math.Round(corre.X);
            // En una pantalla estrecha se ven los que caben.
            foreach (string[] m in Menus) { a = Medida(m[1], 13, 200 * E) + 20 * E; if (x + a > Zona.Width * .46) break; Opcion(m[0], x, a, my, op); Texto(m[1], 13, 200 * E, x + 10 * E, my, 0, op); x += a; }
            double fin = x + 12 * E;

            x = Zona.Width - 10 * E;
            if (Reloj())
            {
                DateTime h = DateTime.Now; string s = h.ToString(Idioma.Medio) + "   " + h.ToString("t"); bool hay = Nuevas() > 0; double mas = hay ? 13 * E : 0; a = Medida(s, 13, 400 * E) + 20 * E + mas; x -= a; Opcion("hora", x, a, my, op);
                if (hay) Fondo(x + 10 * E, my - 3.5 * E, 7 * E, 7 * E, 3.5 * E, op, Acento); Texto(s, 13, 400 * E, x + 10 * E + mas, my, 0, op); x -= 2 * E;
            }
            a = 34 * E; if (Ve("control")) { x -= a; Opcion("control", x, a, my, op); Simbolo("\uE9E9", 16.5, x + a / 2, my, op); }
            if (Ve("buscar")) { x -= a; Opcion("buscar", x, a, my, op); Simbolo("\uE721", 15.5, x + a / 2, my, op); }
            for (int i = Estado.Count - 1; i >= 0; i--) { App p = Estado[i]; x -= a; Opcion(p == Flecha ? "bandeja" : "estado" + i, x, a, my, op); double l = 20 * E; G.Pieza(p.Icono, Math.Round(x + a / 2 - l / 2), Math.Round(my - l / 2), l, l, 3, op, 1); }
            // Lo que esta encendido y conviene recordar: No molestar, luz nocturna, mantener despierto.
            if (Ve("modos")) foreach (string[] m in Modos()) { x -= a; Opcion(m[0], x, a, my, op); Fondo(x + a / 2 - 10 * E, my - 10 * E, 20 * E, 20 * E, 10 * E, .95 * op, m[0] == "modo-noche" ? Tinte.Naranja : m[0] == "modo-molestar" ? Tinte.Violeta : Tinte.Verde); Simbolo(m[1], 11, x + a / 2, my, op); }

            double acaba = Zona.Width / 2.0;
            if (pw.X > 20 * E)
            {
                double w = pw.X, px = Math.Max(fin, Zona.Width / 2.0 - w / 2), v = pw.Meta == 0 ? 0 : op * Math.Max(0, Math.Min(1, (w / pw.Meta - .6) / .3)) * Math.Max(0, Math.Min(1, pasa.X)); acaba = px + w; Fondo(px, my - 13 * E, w, 26 * E, 13 * E, .15 * op, null);
                G.Recortar(new Rectangle((int)px, (int)(my - 13 * E), (int)Math.Ceiling(w), (int)(26 * E)));
                if (avisa)
                {
                    Boton("destello", px, my - 13 * E, w, 26 * E, 13 * E, 0, op, delegate { Al(Vivo.Abre, CentroDe("destello")); }); Simbolo(Vivo.Icono, 13, px + 17 * E, my, v); Texto(tema, 12.5, 230 * E, px + 29 * E, my, 0, v);
                    if (Vivo.Nivel >= 0) { float[] tn = Vivo.Nivel <= 15 ? Tinte.Rojo : Vivo.Nivel <= 30 ? Tinte.Naranja : Tinte.Verde; Texto(Vivo.Nivel + " %", 11.5, 60 * E, px + w - 25 * E, my, 1, .8 * v); Anillo(px + w - 14 * E, my, 6 * E, 2.6 * E, 1, .25 * v, null); Anillo(px + w - 14 * E, my, 6 * E, 2.6 * E, Math.Max(.02, Vivo.Nivel / 100.0), v, tn); }
                }
                else if (tema != "") Boton("musica", px, my - 13 * E, w, 26 * E, 13 * E, 0, op, delegate { Al("musica", CentroDe("musica")); });
                if (!avisa && tema != "" && v > 0)
                {
                    Musica.Dibujar(this, px + 5 * E, my - 9 * E, 18 * E, v); Texto(tema, 12.5, 230 * E, px + 29 * E, my, 0, v);
                    // Con el raton encima, las barras dejan su sitio al boton de pausa.
                    double bx = px + w - 29 * E; bool en = encima == "musica" || encima == "pausa"; Boton("pausa", bx, my - 13 * E, 27 * E, 26 * E, 13 * E, 0, op, Musica.Alternar); if (en) Simbolo(Musica.Sonando ? "\uE769" : "\uE768", 12.5, bx + 13 * E, my, v);
                    else for (int i = 0; i < 4; i++) { double k = Musica.Sonando ? .35 + .65 * Math.Abs(Math.Sin(t * (3.1 + i * .9) + i * 1.7)) : .22, bh = 13 * E * k; Fondo(px + w - (25 - i * 4.4) * E, my - bh / 2, 2.6 * E, bh, 1.3 * E, .9 * v, null); }
                }
            }
            G.Recortar(Rectangle.Empty);
            if (cw.X > 20 * E)
            {
                double w = cw.X, k = Math.Max(0, Math.Min(1, pw.X / (60 * E))), sola = Zona.Width / 2.0 - w / 2, px = Math.Max(fin, sola + (acaba + 6 * E - sola) * k), v = cw.Meta == 0 ? 0 : op * Math.Max(0, Math.Min(1, (w / cw.Meta - .6) / .3)); Fondo(px, my - 13 * E, w, 26 * E, 13 * E, .15 * op, null);
                if (cuenta != "") { Boton("cuenta", px, my - 13 * E, w, 26 * E, 13 * E, 0, op, delegate { Al("cuenta", CentroDe("cuenta")); }); Anillo(px + 16 * E, my, 6.5 * E, 2.8 * E, 1, .25 * v, null); Anillo(px + 16 * E, my, 6.5 * E, 2.8 * E, Math.Max(.02, Vivo.Parte), (Vivo.Quieto ? .5 : 1) * v, Vivo.Marcha > 0 ? Tinte.Naranja : Tinte.Verde); Texto(cuenta, 12.5, 200 * E, px + 28 * E, my, 0, (Vivo.Quieto ? .6 : 1) * v); }
            }
            if (guardar != null) G.Guardar(guardar);
            G.Presentar(); Cuadros++; Activa = vivo || Luciendo || Grafico.Virando;
        }
    }

    sealed partial class Dock
    {
        [DllImport("user32.dll")] static extern bool LockWorkStation();
        Superior superior; Musica musica;
        bool ConBarra { get { return superior != null && aj.BarraArriba; } }
        bool BarraVisible { get { return ConBarra && !completa && !cerrando; } }
        void PrepararSuperior()
        {
            musica = new Musica(g, escala, entrada, delegate { Arribas(); if (HojaAbierta && hoja.Actual == centroControl) hoja.Despertar(); }); centroControl.Musica = musica; centroControl.Tema = delegate { PonerTema(Grafico.Claro ? "oscuro" : "claro"); hoja.Despertar(); }; centroControl.Ventanas = delegate { hoja.Cerrar(); VerTodas(); }; centroControl.Molestar = delegate { CambiarMolestar(); hoja.Despertar(); }; centroControl.Aj = aj; musica.ConLetra = delegate { return aj.Letra; }; confirmaNombre.Interval = 400; confirmaNombre.Tick += delegate { confirmaNombre.Stop(); Arribas(); }; superior = NuevaSuperior(escala); CambiarSuperior();
        }
        Superior NuevaSuperior(double esc)
        {
            Superior n = new Superior(g, esc, animar, Empujar); n.Simulado = Simulado; n.Estilo = delegate { return Estilo.De(aj); }; n.Opaco = delegate { return aj.Opaco; };
            n.Reloj = delegate { return aj.Reloj; }; n.Nombre = NombreArriba; n.Ve = delegate(string id) { return !aj.Oculta(id); }; n.Flecha = ocultos; n.Musica = musica; n.Vivo = vivo; n.Nuevas = delegate { return avisos.Nuevas; };
            n.Abierto = delegate { return HojaAbierta && hoja.Actual == deArriba && barraDe == n ? ultimoMenu : ""; }; n.Modos = ModosPuestos; n.Al = delegate(string id, double x) { PulsaArriba(n, id, x); };
            n.Entrada.MouseWheel += delegate(object s, MouseEventArgs e) { Rueda(e.Delta); };
            return n;
        }
        // Al pasar de una ventana a otra hay un instante sin ninguna: se espera a que sea verdad, o los botones de al lado irian y vendrian.
        string nombreArriba = "Escritorio"; DateTime sinApp = DateTime.MinValue; readonly Timer confirmaNombre = new Timer();
        string NombreArriba()
        {
            App a = ActivaApp; if (a != null) { sinApp = DateTime.MinValue; return nombreArriba = a.Nombre; } if (nombreArriba == "Escritorio") return nombreArriba;
            if (sinApp == DateTime.MinValue) { sinApp = DateTime.UtcNow; confirmaNombre.Stop(); confirmaNombre.Start(); }
            return (DateTime.UtcNow - sinApp).TotalMilliseconds < 380 ? nombreArriba : nombreArriba = "Escritorio";
        }
        // Una barra mas por cada pantalla secundaria. El dock sigue solo en la principal, como en macOS.
        readonly List<Superior> otras = new List<Superior>();
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int tipo, out uint x, out uint y);
        void ArmarOtras()
        {
            foreach (Superior s in otras) s.Quitar(); otras.Clear(); if (!ConBarra || !aj.Todas) return;
            foreach (Screen p in Screen.AllScreens) if (!p.Primary) Otra(p.Bounds, p.Bounds, true);
        }
        public void Otra(Rectangle zona_, Rectangle real, bool reservar)
        {
            uint a, b; double esc = GetDpiForMonitor(Win.MonitorFromPoint(new Point(real.X + 5, real.Y + 5), 1), 0, out a, out b) == 0 ? a / 96.0 : escala;
            Superior s = NuevaSuperior(esc); s.Estado = superior.Estado; otras.Add(s); if (reservar) Barra.Arriba.Pedir(s.Entrada.Handle, zona_, (int)s.Alto); s.Mostrar(!cerrando, zona_); s.Capturar(real);
        }
        static bool Viva(Superior s) { return s.Activa; }
        void Arribas() { if (superior != null) superior.Despertar(); foreach (Superior s in otras) s.Despertar(); foreach (Widget w in widgets) w.Despertar(); }
        public List<Superior> OtrasDe { get { return otras; } }
        // El estado y la hora viven arriba o en el dock, nunca en los dos sitios.
        void CambiarSuperior()
        {
            ArmarEstado(); Hora(); if (ConBarra) Barra.Arriba.Pedir(superior.Entrada.Handle, monitor, (int)superior.Alto); else Barra.Arriba.Soltar();
            ArmarOtras(); Reiniciar(); Recolocar(); Despertar();
        }
        App ActivaApp { get { if (ultima == IntPtr.Zero || !Win.IsWindowVisible(ultima) || Win.IsIconic(ultima)) return null; foreach (App a in apps) if (a.Ventanas.Contains(ultima)) return a; return null; } }
        public void PulsaArriba(string id, double x) { PulsaArriba(superior, id, x); }
        void PulsaArriba(Superior s, string id, double x)
        {
            if (id == "buscar") { AbrirBuscar(); return; } if (id == "modo-portal") { AbrirPortal(); return; } if (id.StartsWith("modo-")) { Bajar(s, rapidos, s.CentroDe(id)); ultimoMenu = id; Arribas(); return; }
            if (id == "copiado") { AbrirPorta(); return; } if (id == "cuenta" || id == "sonido") { Bajar(s, id == "cuenta" ? (Contenido)vivo : mezclador, x); ultimoMenu = ""; return; }
            if (id == "musica") { Bajar(s, musica, x); ultimoMenu = ""; return; }
            if (id == "control" || id.StartsWith("estado")) { sistema.Interval = 700; Bajar(s, centroControl, s.CentroDe("control")); ultimoMenu = "control"; return; }
            if (id == "hora") { Bajar(s, avisos, s.CentroDe("hora")); ultimoMenu = "hora"; return; }
            if (id == "bandeja") { if (bandejero.Viva) { Bajar(s, bandeja, s.CentroDe("bandeja")); ultimoMenu = "bandeja"; } else { if (HojaAbierta) hoja.Cerrar(); Asomar(); } return; }
            if (HojaAbierta && ultimoMenu == id) { hoja.Cerrar(); return; }
            AbrirMenuDe(s, id);
        }
        string ultimoMenu = ""; Contenido deArriba; Superior barraDe;
        static void Energia(string o) { ProcessStartInfo i = new ProcessStartInfo("shutdown.exe", o); i.CreateNoWindow = true; i.UseShellExecute = false; Process.Start(i); }
        void Bajar(Superior s, Contenido c, double x) { ultimoMenu = ""; deArriba = c; barraDe = s; Arribas(); CerrarPanel(); CerrarGlobo(); hoja.NaceEn = s.Pulso; hoja.Abrir(c, x, s.Monitor.Top + s.Alto + 8 * escala, s.Monitor, true); }
        public Superior SuperiorDe { get { return superior; } }
        public Musica MusicaDe { get { return musica; } }
    }
}