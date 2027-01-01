using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // El mismo dock en otra pantalla: mismas aplicaciones e iconos, con su propio vidrio y su propio tamano. El orden y las carpetas se cambian en el principal.
    sealed class Gemelo : Pincel
    {
        readonly Lienzo lienzo = new Lienzo(); public readonly Entrada Entrada = new Entrada(); public Rectangle Monitor, Zona; readonly bool animar; public bool Activa, Visible, Simulado; readonly Action despertar; readonly Stopwatch reloj = Stopwatch.StartNew(); readonly Ritmo compas = new Ritmo(); double antes; public int Cuadros;
        public List<App> Apps; public Func<Estilo> Estilo; public Func<int> Opaco, Tamano, Aumento; public Func<double> Bote; public Func<IntPtr> Frente; public Action<Gemelo, App> Pulsa, Menu; readonly Muelle sale = new Muelle(0, 190, 28), encima_ = new Muelle(0, 230, 31), bulto = new Muelle(0, 420, 41), rotulo = new Muelle(0, 260, 33); bool dentro; double izq, ancho; App dada, ultima; readonly Dictionary<App, double> sitios = new Dictionary<App, double>(), lados = new Dictionary<App, double>();
        public Gemelo(Grafico padre, double escala, bool animar, Action despertar)
        {
            this.animar = animar; this.despertar = despertar; lienzo.Bounds = new Rectangle(0, 0, 64, 64); IntPtr v = lienzo.Handle; Win.SetLayeredWindowAttributes(v, 0, 255, 2); Win.SetWindowDisplayAffinity(v, 0x11); Win.SetWindowDisplayAffinity(Entrada.Handle, 0x11); Entrada.AllowDrop = false; Preparar(new Grafico(v, 64, 64, padre), escala);
            Entrada.MouseMove += delegate { if (!Simulado) Mover(Cursor.Position); }; Entrada.MouseLeave += delegate { if (!Simulado) Salir(); };
            Entrada.MouseDown += delegate { if (!Simulado) Pulsar(Cursor.Position); }; Entrada.MouseUp += delegate(object s, MouseEventArgs q) { if (!Simulado) Levantar(Cursor.Position, q.Button); };
        }
        double Icono { get { return Math.Max(20 * E, Math.Min(Tamano() * E, (Monitor.Width - 110 * E) / (Math.Max(Apps.Count, 3) + 1.3) - 9 * E)); } } double Celda { get { return Icono + 9 * E; } } double AltoDock { get { return Icono + 26 * E; } } double Lupa { get { return 1 + Aumento() / 100.0; } } double Base { get { return Monitor.Bottom - 10 * E; } }
        public int Reserva { get { return (int)(AltoDock + 18 * E); } }
        public void Mostrar(bool si, Rectangle monitor)
        {
            Monitor = monitor; int alto = (int)(AltoDock + Icono * (Lupa - 1) + 90 * E); Rectangle z = new Rectangle(monitor.X, monitor.Bottom - alto, monitor.Width, alto); bool cambia = z != Zona; if (si == Visible && !cambia) return;
            Visible = si; if (!si) { Win.ShowWindow(lienzo.Handle, 0); Win.ShowWindow(Entrada.Handle, 0); Activa = false; sale.Fijar(0); return; } Zona = z; if (cambia) G.Redimensionar(z.Width, z.Height); Win.SetWindowPos(lienzo.Handle, (IntPtr)(-1), z.X, z.Y, z.Width, z.Height, 0x50); sale.Meta = 1; marco = Rectangle.Empty; Disponer(); Colocar(); Despertar();
        }
        Rectangle marco; void Colocar() { double extra = dentro ? 2 * Celda : 0, sube = dentro ? Icono * (Lupa - 1) + 4 : 0; double w = total + 24 * E + 2 * extra; Rectangle r = new Rectangle((int)(Zona.X + (Zona.Width - w) / 2), (int)(Base - AltoDock - sube), (int)w, (int)(AltoDock + sube)); if (r == marco) return; marco = r; Win.SetWindowPos(Entrada.Handle, (IntPtr)(-1), r.X, r.Y, r.Width, r.Height, 0x50); }
        Captura propia; int pendiente;
        public void Capturar(Rectangle real)
        {
            propia = new Captura(G, Win.MonitorFromPoint(new Point(real.X + 5, real.Y + 5), 1), 33, delegate { if (System.Threading.Interlocked.Exchange(ref pendiente, 1) != 0) return; try { Entrada.BeginInvoke((Action)delegate { pendiente = 0; if (propia == null || !Visible) return; Rectangle z = new Rectangle(Zona.X - real.X, Zona.Y - real.Y, Zona.Width, Zona.Height), v = new Rectangle(z.X + (int)(izq - 38 * E), z.Bottom - (int)(AltoDock + 48 * E), (int)(ancho + 76 * E), (int)(AltoDock + 48 * E)); propia.Recoger(new Destino(G, z, v, Despertar)); }); } catch (InvalidOperationException) { } });
        }
        public void Quitar() { Mostrar(false, Monitor); if (propia != null) { propia.Dispose(); propia = null; } Barra.Abajo.Soltar(Entrada.Handle); lienzo.Close(); Entrada.Close(); }
        public void Despertar() { if (Visible) { Activa = true; despertar(); } }
        App Bajo(Point p) { double x = p.X - Zona.X; foreach (App a in Apps) { double c, l; if (sitios.TryGetValue(a, out c) && lados.TryGetValue(a, out l) && Math.Abs(x - c) <= l / 2 + 6 * E) return a; } return null; }
        public Point Donde(int i) { double c; return i < Apps.Count && sitios.TryGetValue(Apps[i], out c) ? new Point((int)(Zona.X + c), (int)(Base - AltoDock / 2)) : Point.Empty; }
        public Point CentroDe(App a) { return sitios.ContainsKey(a) ? new Point(Zona.X + (int)Math.Round(sitios[a]), (int)(Base - AltoDock / 2)) : Point.Empty; }
        public double X { get { return ultima != null && sitios.ContainsKey(ultima) ? Zona.X + sitios[ultima] : Zona.X + Zona.Width / 2; } } public double Techo { get { return Base - AltoDock - 26 * E; } }
        public void Mover(Point p) { raton = new PointF(p.X - Zona.X, p.Y - Zona.Y); if (!dentro) { dentro = true; encima_.Meta = 1; Colocar(); } Despertar(); } public void Salir() { dentro = false; encima_.Meta = 0; dada = null; Colocar(); Despertar(); }
        public void Pulsar(Point p) { Mover(p); dada = Bajo(p); Despertar(); } public void Levantar(Point p, MouseButtons b) { App a = dada, q = Bajo(p); dada = null; Despertar(); if (a == null || a != q) { if (b == MouseButtons.Right) { ultima = null; Menu(this, null); } return; } ultima = a; if (b == MouseButtons.Right) Menu(this, a); else if (b == MouseButtons.Left) Pulsa(this, a); }
        double total; int corte;
        void Disponer()
        {
            int n = Apps.Count; double[] w = new double[n], c = new double[n]; total = 0; corte = -1; bool hay = false; for (int i = 0; i < n; i++) { if (Apps[i].Anclada || Apps[i].EnSitio) hay = true; else if (hay && corte < 0) corte = i; w[i] = Celda * Math.Max(0, Apps[i].Aparece.X); total += w[i]; } double hueco = corte >= 0 ? 16 * E : 0; total += hueco;
            double i0 = (Zona.Width - total) / 2, u = Math.Max(0, Math.Min(total, raton.X - i0)), x = 0, xx = 0, f = 0; for (int i = 0; i < n; i++) { if (i == corte) { if (u >= x && u <= x + hueco) f = xx + u - x; x += hueco; xx += hueco; } double d = Math.Min(1, Math.Abs(x + w[i] / 2 - u) / (2.5 * Celda)), k = Math.Cos(d * Math.PI / 2), s = 1 + (Lupa - 1) * encima_.X * k * k; if (u >= x && u <= x + w[i]) f = xx + (u - x) * s; lados[Apps[i]] = Icono * s * Math.Max(0, Apps[i].Aparece.X); c[i] = xx + w[i] * s / 2; x += w[i]; xx += w[i] * s; }
            if (u >= x) f = xx; double i2 = i0 + u - f; izq = i2 - 12 * E; ancho = xx + 24 * E; for (int i = 0; i < n; i++) sitios[Apps[i]] = i2 + c[i]; if (sitios.Count > n + 30) { sitios.Clear(); lados.Clear(); }
        }
        public void Cuadro(string guardar)
        {
            compas.En(Monitor); double t = reloj.Elapsed.TotalSeconds, dt = compas.Paso(t, Activa && t - antes < .1); antes = t; if (!Visible || !G.FondoListo) { Activa = false; return; } Limpiar(); Compas(animar ? dt : 1); bool vivo = sale.Paso(dt) | encima_.Paso(dt); if (!animar) { sale.Fijar(1); encima_.Fijar(encima_.Meta); } Disponer();
            App en = dentro ? Bajo(new Point((int)raton.X + Zona.X, 0)) : null; if (en != null) { if (encima_.X < .15 || rotulo.X < .02) bulto.Fijar(sitios[en]); bulto.Meta = sitios[en]; } rotulo.Meta = en != null ? 1 : 0; vivo |= bulto.Paso(dt) | rotulo.Paso(dt); foreach (App a in Apps) vivo |= a.Aparece.X != a.Aparece.Meta || a.Salto.X != 0 || a.Punto.X != a.Punto.Meta;
            Estilo es = Estilo(); Escena s = new Escena(); double op = Math.Max(0, Math.Min(1, sale.X)), suelo = Zona.Height - 10 * E + (1 - sale.X) * (AltoDock + 20 * E), piso = suelo - 13 * E, grande = Icono * (1 + (Lupa - 1) * encima_.X); s.Opacidad = (float)op; s.Dispersion = es.Dispersion; s.DockX = (float)izq; s.DockY = (float)(suelo - AltoDock); s.DockW = (float)ancho; s.DockH = (float)AltoDock; s.Radio = (float)(24 * E); s.Borde = (float)(es.DockBorde * E); s.Curvatura = (float)(es.DockCurvatura * E); s.Brillo = es.DockBrillo; s.LuzX = -.45f; s.LuzY = -.86f; s.E3 = es.DockVelo; s.SinSombra = .55f; s.Tinte = es.DockTinte; s.Contraste = es.DockContraste;
            s.BultoX = (float)bulto.X; s.BultoY = (float)(piso - grande * .44); s.BultoR = (float)(grande * .60 * Math.Max(0, encima_.X)); s.BultoK = (float)(74 * E); double tw = en != null ? Medida(en.Nombre, 13, 1000) + 24 * E : ultimoW, v = Math.Max(0, Math.Min(1, rotulo.X)), eh = 28 * E, ey = suelo - AltoDock - Icono * (Lupa - 1) - 18 * E - eh; ultimoW = tw; if (v > .02) { s.EtX = (float)(bulto.X - tw / 2); s.EtY = (float)ey; s.EtW = (float)tw; s.EtH = (float)eh; s.EtRadio = 999; s.EtFuera = (float)(1 - v); s.Cuello = 14; s.E1 = .34f + .0045f * Opaco(); }
            G.Empezar(s, (float)(es.DockDesenfoque * E), new Rectangle(0, 0, Zona.Width, Zona.Height)); zonas.Clear(); if (corte > 0) { double sx = (sitios[Apps[corte - 1]] + lados[Apps[corte - 1]] / 2 + sitios[Apps[corte]] - lados[Apps[corte]] / 2) / 2; Fondo(sx - E, suelo - AltoDock / 2 - Icono * .3, 2 * E, Icono * .6, 1.01, .28 * op, null); }
            IntPtr f = Frente(); foreach (App a in Apps)
            {
                double l = lados[a], cx = sitios[a], cy = piso - l / 2 - Math.Max(0, a.Salto.X) * E / Math.Max(.1, Bote()), o = op * Math.Max(0, Math.Min(1, a.Aparece.X)); if (l < 2) continue; G.Pieza(a.Icono, cx - l * .625, cy - l * .58, l * 1.25, l * 1.25, 1, .34 * o, Placa.Activa && !a.Libre ? 2 : 1); G.Pieza(a.Icono, cx - l / 2, cy - l / 2, l, l, 0, o, a == dada ? .8 : a == en ? 1.07 : 1);
                if (a.Dentro != null) { bool muchas = a.Dentro.Count > 4; int c = muchas ? 3 : 2, n = Math.Min(a.Dentro.Count, c * c); double k = l * (muchas ? .225 : .335), paso = l * (muchas ? .265 : .39); for (int i = 0; i < n; i++) G.Pieza(a.Dentro[i].Icono, cx + (i % c - (c - 1) / 2.0) * paso - k / 2, cy + (i / c - (c - 1) / 2.0) * paso - k / 2, k, k, 0, o, 1); }
                if (a.Ventanas.Count > 0) { bool usa = a.Ventanas.Contains(f); double pw = (usa ? 13 : 4) * E; Fondo(cx - pw / 2, piso + 4.5 * E, pw, 4 * E, 2 * E, .9 * o, a.Aviso ? Tinte.Naranja : null); }
                if (a.Numero > 0) { string q = a.Numero > 99 ? "99+" : a.Numero.ToString(); double al = 20 * E, an = Math.Max(al, Medida(q, 12, 200) + 9 * E); Fondo(cx + l * .53 - an, cy - l * .55, an, al, al / 2, o, Tinte.Rojo); Texto(q, 12, 200, cx + l * .53 - an / 2, cy - l * .55 + al / 2, .5, o); }
            }
            if (en != null && v > .3) Texto(en.Nombre, 13, 1000, bulto.X, ey + eh / 2, .5, Math.Max(0, v * 2.5 - 1.5) * op); if (guardar != null) G.Guardar(guardar); G.Presentar(); Cuadros++; Activa = vivo || Grafico.Virando;
        }
        double ultimoW;
    }

    sealed partial class Dock
    {
        readonly List<Gemelo> gemelos = new List<Gemelo>(); public List<Gemelo> GemelosDe { get { return gemelos; } } Gemelo desdeG; readonly HashSet<IntPtr> tapadas = new HashSet<IntPtr>();
        // Otra pantalla, otro dock. Alli tambien se guarda la barra de tareas de Windows, mientras el dock este abierto.
        void ArmarGemelos()
        {
            foreach (Gemelo q in gemelos) q.Quitar(); gemelos.Clear(); bool si = aj.Gemelos && aj.Sustituir && !cerrando; Barra.VerOtras(!si); if (si) foreach (Screen p in Screen.AllScreens) if (!p.Primary) NuevoGemelo(p.Bounds, p.Bounds, true);
        }
        public void NuevoGemelo(Rectangle zona_, Rectangle real, bool reservar)
        {
            uint a, b; double esc = GetDpiForMonitor(Win.MonitorFromPoint(new Point(real.X + 5, real.Y + 5), 1), 0, out a, out b) == 0 ? a / 96.0 : escala; Gemelo q = new Gemelo(g, esc, animar, Empujar); q.Simulado = Simulado; q.Apps = apps; q.Estilo = delegate { return Estilo.De(aj); }; q.Opaco = delegate { return aj.Opaco; }; q.Tamano = delegate { return aj.Icono; }; q.Aumento = delegate { return aj.Aumento; }; q.Bote = delegate { return escala; }; q.Frente = delegate { return ultima; };
            q.Pulsa = delegate(Gemelo d, App p) { desdeG = d; previa = Win.GetForegroundWindow(); try { if (HojaAbierta) hoja.Cerrar(); if (p.Ventanas.Count == 0) Lanzar(p); else Alternar(p); } finally { desdeG = null; } }; q.Menu = delegate(Gemelo d, App p) { desdeG = d; try { Menu(p); } finally { desdeG = null; } };
            gemelos.Add(q); if (reservar) Barra.Abajo.Pedir(q.Entrada.Handle, zona_, 0, 0); q.Mostrar(true, zona_); if (reservar) Barra.Abajo.Pedir(q.Entrada.Handle, zona_, 0, q.Reserva); q.Capturar(real);
        }
        void DespertarGemelos() { foreach (Gemelo q in gemelos) q.Despertar(); }
        void CompletaGemelos(IntPtr f, string k) { foreach (Gemelo q in gemelos) q.Mostrar(!cerrando && !Cubre(f, k, q.Monitor), q.Monitor); }
    }

    static partial class Programa
    {
        // Con una sola pantalla, la segunda se finge en la mitad de arriba.
        static void PruebaGemelo(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Rectangle m = Screen.PrimaryScreen.Bounds, z = new Rectangle(m.X, m.Y, m.Width, m.Height * 2 / 3); Gemelo q = null; Hoja h = d.HojaDe; Process mapa = null;
            en(5000, delegate { d.NuevoGemelo(z, m, false); q = d.GemelosDe[0]; }); en(1500, delegate { q.Cuadro(Path.Combine(dir, "quieto.png")); log.AppendLine("Segundo dock: visible " + q.Visible + ", dibujado " + (q.Cuadros > 5) + ", aplicaciones " + q.Apps.Count + ", quieto " + !q.Activa); q.Mover(q.Donde(3)); }); en(900, delegate { q.Cuadro(Path.Combine(dir, "encima.png")); q.Salir(); q.Mover(q.Donde(0)); });
            en(500, delegate { q.Pulsar(q.Donde(0)); q.Levantar(q.Donde(0), MouseButtons.Left); }); en(1200, delegate { log.AppendLine("Inicio abre en su pantalla: " + (h.Abierta && h.PanelDe.Bottom <= z.Bottom) + ", " + h.PanelDe); h.Cerrar(); q.Salir(); }); en(900, delegate { q.Pulsar(q.Donde(2)); q.Levantar(q.Donde(2), MouseButtons.Right); }); en(1200, delegate { log.AppendLine("Menú sobre su icono: " + (h.Abierta && h.PanelDe.Bottom < z.Bottom && h.PanelDe.Bottom > z.Bottom - 300) + ", " + h.PanelDe); h.Cuadro(Path.Combine(dir, "menu.png")); h.Cerrar(); q.Salir(); mapa = Process.Start("charmap.exe"); });
            en(3000, delegate { q.Cuadro(Path.Combine(dir, "con-otra.png")); log.AppendLine("Con otra aplicación: " + q.Apps.Count); mapa.Kill(); }); en(2500, delegate { q.Quitar(); d.GemelosDe.Clear(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}