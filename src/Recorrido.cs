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
    sealed partial class Dock
    {
        // Para las pruebas: el lienzo del dock y el trozo donde estan sus iconos.
        public Grafico LienzoDe { get { return g; } } public int ZonaAncho { get { return zona.Width; } } public int ZonaAlto { get { return zona.Height; } }
        public Rectangle TrozoDe { get { int a = (int)AltoDock, w = (int)Math.Min(ancho, 300 * escala); return new Rectangle(zona.Width / 2 - w / 2, (int)(Base - zona.Y - a), w, a); } }
    }

    static partial class Programa
    {
        [StructLayout(LayoutKind.Sequential)] struct Entrada_ { public uint N, T; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Entrada_ e);
        [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p, int que);
        static double SinTocar() { Entrada_ e = new Entrada_(); e.N = 8; GetLastInputInfo(ref e); return unchecked((uint)Environment.TickCount - e.T) / 1000.0; }

        // Da vueltas por toda la interfaz durante el tiempo de VITRAL_MINUTOS (60 si no se dice). Cada vuelta usa otro vidrio, color, tema, idioma y tamano.
        // No pulsa nada que apague radios, cambie el volumen, el brillo o el inicio con Windows, mande datos fuera, borre avisos ni toque ventanas ajenas.
        static void PruebaRecorrido(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); double minutos; if (!double.TryParse(Environment.GetEnvironmentVariable("VITRAL_MINUTOS"), out minutos)) minutos = 60;
            Stopwatch reloj = Stopwatch.StartNew(); Hoja h = d.HojaDe; d.AvisosDe.Solo = "Prueba Vitral"; d.PanoramaDe.Simulado = true; Rectangle s = Screen.PrimaryScreen.Bounds; Point fuera = new Point(-9999, -9999); Preferencias p = d.PreferenciasDe; Ajustes aj = d.AjustesDe;
            LinkedList<KeyValuePair<int, Action>> cola = new LinkedList<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { cola.AddLast(new KeyValuePair<int, Action>(ms, a)); };
            int k; int.TryParse(Environment.GetEnvironmentVariable("VITRAL_VUELTA"), out k); int hechos = 0, comprobados = 0, visitas = 0, usado = 0; string donde = ""; Dictionary<string, int> fallos = new Dictionary<string, int>(); Dictionary<string, string> primero = new Dictionary<string, string>(); List<string> vueltas = new List<string>();
            Action<string, string> falla = delegate(string q, string detalle) { if (SinTocar() < 3 && donde != "Alt + Tab") { usado++; return; } int n; fallos.TryGetValue(q, out n); fallos[q] = n + 1; if (n == 0) primero[q] = "vuelta " + (k + 1) + (detalle == "" ? "" : ", " + detalle); };
            Action<string, bool> bien = delegate(string q, bool v) { comprobados++; if (!v) falla(q, donde); };

            // Tirones: huecos entre cuadros de una misma animacion, y ratos en que la interfaz no responde.
            double previo = 0; int calma = -1; double cuadro = 1000.0 / Hercios(), peorCuadro = 0; long cuadros = 0, tarde = 0, cuadrosV = 0, tardeV = 0; Dictionary<string, int> atascos = new Dictionary<string, int>(); bool fotos = false;
            List<double> dockAlfa = null; Medidor m = new Medidor(d, new StringBuilder()); StringBuilder notas = new StringBuilder(); m = new Medidor(d, notas);
            Grafico.AlPresentar += delegate(Grafico g)
            {
                double t = reloj.Elapsed.TotalMilliseconds, u; int q; cuadros++; cuadrosV++; q = calma; u = previo; if (u > 0 && q == Dock.Quietos && !fotos) { double x = t - u; if (x > cuadro * 1.6) { tarde++; tardeV++; } if (x > peorCuadro && x < 5000) peorCuadro = x; if (x > 50) { int n; atascos.TryGetValue(donde, out n); atascos[donde] = n + 1; } }
                previo = t; calma = Dock.Quietos; if (dockAlfa != null && g == d.LienzoDe) { Rectangle r = d.TrozoDe; r.Intersect(new Rectangle(0, 0, d.ZonaAncho, d.ZonaAlto)); if (r.Width > 8 && r.Height > 8) { byte[] b = g.Trozo(r); double a = 0; int n = 0; for (int i = 3; i < b.Length; i += 164) { a += b[i]; n++; } dockAlfa.Add(a / n); } }
            };
            Action<string> foto = delegate(string n) { if (k > 4 && k % 8 != 0) return; fotos = true; try { Parpadeo.Foto(h, Path.Combine(dir, (k + 1).ToString("00") + "-" + n + ".png")); } catch (Exception x) { falla("foto " + n, x.Message); } previo = 0; fotos = false; };

            Action<string> clic = delegate(string id) { Point q = h.Sitio(id); if (q.IsEmpty) { falla("no aparece «" + id + "»", donde); return; } h.Mover(q); h.Pulsar(); h.Levantar(MouseButtons.Left); hechos++; };
            // El raton se pasea por los botones que haya, sin pulsar.
            Action<int> pasea = delegate(int n) { for (int i = 0; i < n; i++) { int j = i; en(45, delegate { List<Zona> z = h.Zonas; if (z.Count == 0) return; RectangleF r = z[(j * 3 + k + j / 7) % z.Count].R; h.Mover(new Point((int)(h.ZonaDe.X + r.X + r.Width / 2), (int)(h.ZonaDe.Y + r.Y + r.Height / 2))); visitas++; }); } en(30, delegate { h.Mover(fuera); }); };
            Action<int, string, Action> f = delegate(int ms, string n, Action que) { en(ms, delegate { if (k % 4 == 1) m.Empezar(n); donde = n; que(); }); };
            Action<int, string, Func<bool>> ve = delegate(int ms, string q, Func<bool> v) { en(ms, delegate { bien(q, v()); if (k % 4 == 1) m.Acabar(); }); };
            Action<string> cierra = delegate(string n) { f(120, "Cerrar " + n, delegate { h.Cerrar(); }); ve(500, n + " se cierra", delegate { return !h.Abierta; }); };
            Action<string, double> lleva = delegate(string id, double a)
            {
                en(250, delegate { donde = "Mover " + id; Point q = h.Sitio(id); if (q.IsEmpty) { falla("no aparece «" + id + "»", donde); return; } h.Mover(q); h.Pulsar(); }); for (int i = 1; i <= 10; i++) { double t = i / 10.0; en(20, delegate { Point q = h.Sitio(id); if (!q.IsEmpty) { double medio = 0; foreach (Zona z in h.Zonas) if (z.Id == id) medio = z.R.Width; h.Mover(new Point(q.X + (int)(medio * (a - .5) * t), q.Y)); } }); } en(30, delegate { h.Levantar(MouseButtons.Left); h.Mover(fuera); });
            };
            Dictionary<string, Func<int>> valor = new Dictionary<string, Func<int>> { { "opaco", delegate { return aj.Opaco; } }, { "desenfoque", delegate { return aj.Desenfoque; } }, { "refraccion", delegate { return aj.Refraccion; } }, { "grosor", delegate { return aj.Grosor; } }, { "brillo", delegate { return aj.Brillo; } }, { "arcoiris", delegate { return aj.Arcoiris; } }, { "fuerza", delegate { return aj.Fuerza; } } };
            string[] secciones = { "aspecto", "vidrio", "dock", "superior", "escritorio", "fondo", "avisos", "ventanas", "teclado", "noche", "general" }, ajenos = { "inicio", "versiones", "solas", "letra" }; List<Interruptor> todos = p.Todos.FindAll(delegate(Interruptor i) { return Array.IndexOf(ajenos, i.Id) < 0; });

            // Donde se queda la memoria: se mira al acabar cada tramo, ya soltado lo que sobra. La primera vuelta no cuenta.
            Action antes_ = delegate { previo = 0; }; double ultimaP = 0; Dictionary<string, double> porPedida = new Dictionary<string, double>(); double ultimaM = 0; List<string> tramos = new List<string>(); Dictionary<string, List<double>> porTramo = new Dictionary<string, List<double>>(); int nace0 = k;
            Action<string> marca = delegate(string n) { en(700, delegate { GC.Collect(); GC.WaitForPendingFinalizers(); Memoria.Soltar(); double x, r, pe, ap; Memoria.Leer(out x, out r); Memoria.Montones(out pe, out ap); if (k > nace0) { double y; porPedida.TryGetValue(n, out y); porPedida[n] = y + pe - ultimaP; } ultimaP = pe; if (k > nace0) { List<double> l; if (!porTramo.TryGetValue(n, out l)) { porTramo[n] = l = new List<double>(); tramos.Add(n); } l.Add(r - ultimaM); } ultimaM = r; antes_(); }); };
            Action monta = delegate
            {
                string estilo = Estilo.Todos[k % 5], tema = new[] { "oscuro", "claro", "auto" }[k % 3], lengua = k % 2 == 0 ? "es" : "en", tono = Estilo.Colores[k % Estilo.Colores.Length].Id, boton = "tono-" + (tono == "" ? "no" : tono);
                // ---------- Ajustes ----------
                f(400, "Abrir Ajustes", delegate { d.AbrirAjustes(); }); ve(700, "Ajustes se abre", delegate { return h.Abierta && h.Actual == p; });
                foreach (string q in secciones) { string id = q; f(60, "Ajustes, " + id, delegate { clic("sec-" + id); }); ve(420, "sección " + id, delegate { return p.EnSeccion == id; }); en(10, delegate { foto("ajustes-" + id); }); pasea(9); en(30, delegate { p.Rueda(-500); h.Despertar(); }); pasea(4); en(30, delegate { p.Rueda(9999); h.Despertar(); }); }
                marca("Ajustes, secciones");
                en(200, delegate { donde = "Elegir"; p.Ir("tema-" + tema); }); en(300, delegate { clic("tema-" + tema); }); ve(500, "el tema cambia", delegate { return aj.Tema == tema; });
                en(60, delegate { p.Ir("vidrio-" + estilo); }); en(300, delegate { clic("vidrio-" + estilo); }); ve(700, "el vidrio cambia", delegate { return aj.Estilo == estilo; }); en(20, delegate { clic(boton); }); ve(500, "el color cambia", delegate { return aj.Tono == tono; });
                marca("Ajustes, tema, vidrio y color");
                string[] mandos = { "opaco", "desenfoque", "refraccion", "grosor", "brillo", "arcoiris", "fuerza" }; for (int i = 0; i < 3; i++)
                { string id = mandos[(k * 3 + i) % 7]; int era = 0; en(20, delegate { p.Rueda(id == "opaco" ? 9999 : -9999); h.Despertar(); }); en(500, delegate { era = valor[id](); }); double a = new[] { .1, .9, .5, .75 }[(k + i) % 4]; lleva(id, a); double a_ = a; ve(150, "el mando " + id + " se mueve", delegate { return Math.Abs(valor[id]() - a_ * 100) < 30 || valor[id]() != era; }); }
                en(100, delegate { foto("vidrio-puesto"); });
                marca("Ajustes, controles");
                en(60, delegate { p.Ir("tamano"); }); int cuanto = 0; en(500, delegate { cuanto = aj.Icono; dockAlfa = new List<double>(); }); double talla = new[] { .1, .5, .95, .3 }[k % 4]; lleva("tamano", talla); en(700, delegate { donde = "Cambiar el tamaño"; List<double> l = dockAlfa; dockAlfa = null; if (l.Count < 4) return; List<double> o = new List<double>(l); o.Sort(); double medio = o[o.Count / 2]; int mal = 0; foreach (double x in l) if (x < medio * .6) mal++; comprobados++; if (mal > 0) falla("el dock se apaga al cambiar su tamaño", mal + " cuadros de " + l.Count); });
                marca("Ajustes, tamaño");
                en(60, delegate { p.Ir("idioma-" + lengua); p.Rueda(-9999); }); en(500, delegate { if (h.Sitio("idioma-" + lengua).IsEmpty) p.Rueda(9999); }); en(500, delegate { clic("idioma-" + lengua); }); ve(500, "el idioma cambia", delegate { return aj.Idioma == lengua; });
                marca("Ajustes, idioma");
                for (int i = 0; i < todos.Count; i++)
                {
                    if (i % 3 != k % 3) continue; Interruptor t = todos[i]; bool era = false; en(60, delegate { donde = "Interruptor " + t.Id; p.Ir(t.Id); era = t.Ver(); }); en(420, delegate { clic(t.Id); }); ve(330, "el interruptor " + t.Id + " cambia", delegate { return t.Ver() != era; }); en(60, delegate { clic(t.Id); }); ve(330, "el interruptor " + t.Id + " vuelve", delegate { return t.Ver() == era; });
                    en(1, delegate { if (!h.Abierta) { falla("Ajustes se cierra al tocar " + t.Id, ""); d.AbrirAjustes(); } });
                }
                marca("Ajustes, interruptores");
                string fondo = k % 3 == 0 ? DockPropio.Fondo.Todos[k / 3 % DockPropio.Fondo.Todos.Length][0] : null; if (fondo != null) { en(100, delegate { donde = "Fondo animado"; p.Ir("fondo-" + fondo); }); en(400, delegate { clic("fondo-" + fondo); }); ve(1500, "el fondo animado se pone", delegate { return aj.Fondo == fondo; }); en(50, delegate { clic("fondo-no"); }); ve(700, "el fondo animado se quita", delegate { return aj.Fondo == ""; }); }
                marca("Fondo animado"); cierra("Ajustes"); marca("Cerrar Ajustes");
                // ---------- Aplicaciones y busqueda ----------
                f(200, "Abrir aplicaciones", delegate { d.Pulsa("Inicio"); }); ve(800, "aplicaciones se abre", delegate { return h.Abierta && h.Actual == d.MenuDe; }); en(10, delegate { foto("aplicaciones"); bien("los iconos de las aplicaciones están", d.MenuDe.ConIcono > d.MenuDe.Total * .9); }); pasea(14); en(30, delegate { d.MenuDe.Rueda(-600); }); pasea(8); en(30, delegate { d.MenuDe.Rueda(9999); });
                en(350, delegate { donde = "Categorías"; List<string> c = h.Botones("cat-"); if (c.Count > 0) clic(c[k % c.Count]); }); pasea(5); en(300, delegate { foto("categoria"); List<string> c = h.Botones("cat-"); if (c.Count > 0) clic(c[k % c.Count]); });
                foreach (char c in "mapa de") { char q = c; en(60, delegate { donde = "Buscar aplicaciones"; d.MenuDe.Letra(q); }); } ve(400, "encuentra el Mapa de caracteres", delegate { return d.MenuDe.Visibles > 0; });
                en(20, delegate { Point q = h.Sitio("app0"); h.Mover(q); h.Pulsar(false); h.Levantar(MouseButtons.Right); }); ve(400, "menú de una aplicación", delegate { return d.MenuDe.ConMenu; }); pasea(6); en(60, delegate { d.MenuDe.Tecla(Keys.Escape); }); en(200, delegate { while (d.MenuDe.Busqueda != "") d.MenuDe.Letra((char)8); }); cierra("aplicaciones");
                marca("Aplicaciones"); f(200, "Abrir la búsqueda", delegate { d.AbrirBuscar(); }); foreach (char c in "calc") { char q = c; en(90, delegate { h.Actual.Letra(q); }); } ve(700, "la búsqueda se abre", delegate { return h.Abierta && h.Actual == d.BuscaDe; }); en(40, delegate { h.Actual.Tecla(Keys.Down); }); en(80, delegate { h.Actual.Tecla(Keys.Down); }); en(80, delegate { h.Actual.Tecla(Keys.Up); }); pasea(5); en(30, delegate { for (int i = 0; i < 6 && h.Actual == d.BuscaDe; i++) d.BuscaDe.Letra((char)8); }); cierra("la búsqueda");
                // ---------- Barra superior ----------
                marca("Búsqueda"); f(200, "Centro de control", delegate { d.PulsaArriba("control", 0); }); ve(700, "el centro de control se abre", delegate { return h.Abierta && h.Actual == d.CentroDe_; }); en(10, delegate { foto("centro"); }); pasea(9);
                foreach (string q in new[] { "mas", "sonido-mas", "wifi-mas", "reloj" })
                {
                    string id = q; en(150, delegate { if (id == "wifi-mas" && h.Sitio(id).IsEmpty) return; donde = "Centro, " + id; if (k % 4 == 1) m.Empezar(donde); clic(id); }); en(650, delegate { if (k % 4 == 1) m.Acabar(); if (h.Actual != d.CentroDe_ && id != "wifi-mas") foto("centro-" + id); }); if (id != "wifi-mas") pasea(8);
                    if (id == "mas") foreach (string z in new[] { "molestar", "despierto" }) { string c = z; en(100, delegate { if (h.Actual == d.RapidosDe) clic(c); }); en(350, delegate { if (h.Actual == d.RapidosDe) clic(c); }); }
                    if (id == "reloj") { en(100, delegate { clic("pestana-crono"); }); en(400, delegate { clic("pestana-tempo"); }); }
                    en(300, delegate { if (h.Actual != d.CentroDe_) h.Cambiar(d.CentroDe_); }); ve(500, "vuelve al centro desde " + id, delegate { return h.Actual == d.CentroDe_; });
                }
                marca("Centro"); f(100, "Calendario", delegate { d.PulsaArriba("hora", 0); }); ve(700, "el calendario se abre", delegate { return h.Abierta && h.Actual == d.AvisosDe; }); foreach (string q in new[] { "mas", "mas", "menos", "hoy" }) { string id = q; en(300, delegate { if (id != "hoy" || !h.Sitio(id).IsEmpty) clic(id); }); } en(400, delegate { foto("calendario"); }); pasea(9); cierra("el calendario");
                marca("Calendario"); foreach (string[] q in Superior.Menus) { string id = q[0]; f(120, "Menú " + id, delegate { if (h.Abierta && h.Actual is MenuVidrio) d.SuperiorDe.Mover(d.SuperiorDe.Sitio(id)); else d.SuperiorDe.Clic(id); }); ve(420, "el menú " + id + " se abre", delegate { return h.Abierta && h.Actual is MenuVidrio; }); if (id == "archivo") en(5, delegate { foto("menu-archivo"); }); pasea(6); } cierra("el menú");
                marca("Menús de la barra"); f(150, "Portapapeles", delegate { d.AbrirPorta(); }); ve(600, "el portapapeles se abre", delegate { return h.Abierta; }); cierra("el portapapeles"); f(150, "Proyectar", delegate { d.Proyectar(); }); ve(600, "proyectar se abre", delegate { return h.Abierta && h.Actual == d.ProyectarDe; }); en(5, delegate { foto("proyectar"); }); pasea(5); cierra("proyectar");
                // ---------- Dock ----------
                marca("Portapapeles y proyectar"); en(200, delegate { donde = "Ratón por el dock"; }); for (int i = 0; i <= 40; i++) { int j = i; en(16, delegate { Point a = d.CentroDe(0), b = d.CentroDe(d.Cuantas - 1); d.Mover(new Point(a.X + (b.X - a.X) * (j <= 20 ? j : 40 - j) / 20, a.Y)); }); } en(20, delegate { d.Salir(); });
                for (int i = 0; i < 3; i++) { int j = i; f(250, "Clic derecho en un icono", delegate { d.Menu(d.Iconos[(k * 3 + j) % d.Iconos.Count]); }); ve(450, "el clic derecho abre su menú", delegate { return h.Abierta && h.Actual is MenuVidrio; }); pasea(5); en(40, delegate { h.Cerrar(); }); }
                f(350, "Clic derecho en el dock", delegate { d.Menu(null); }); ve(450, "en una parte vacía del dock solo sale menú si no hay barra", delegate { return d.AjustesDe.BarraArriba ? !h.Abierta : h.Abierta && h.Actual is MenuVidrio; }); en(5, delegate { if (h.Abierta) foto("menu-dock"); }); cierra("el menú del dock");
                marca("Dock y clic derecho"); double sube = 0; Programita mapa = null; f(200, "Abrir una aplicación", delegate { foreach (Programita q in d.MenuDe.Encontrar("mapa de caracteres", 4)) if (q.Ruta.EndsWith("charmap.exe", StringComparison.OrdinalIgnoreCase)) mapa = q; if (mapa != null) d.MenuDe.Lanzar(mapa); }); for (int i = 0; i < 30; i++) en(16, delegate { App a = d.DeExe("charmap.exe"); if (a != null) sube = Math.Max(sube, a.Salto.X); });
                ve(1400, "la aplicación rebota y se abre", delegate { App a = d.DeExe("charmap.exe"); return sube > 8 && a != null && a.Ventanas.Count > 0; }); Func<Point> suyo = delegate { App a = d.DeExe("charmap.exe"); return a == null ? Point.Empty : d.CentroDe(d.Iconos.IndexOf(a)); };
                f(100, "Vista previa", delegate { d.Mover(suyo()); }); ve(1300, "la vista previa sale", delegate { return d.Etiqueta.Width > 0; }); Action pulsa = delegate { Point q = suyo(); d.Pulsar(q, MouseButtons.Left); d.Levantar(q, MouseButtons.Left); }; Func<IntPtr> van = delegate { App a = d.DeExe("charmap.exe"); return a == null || a.Ventanas.Count == 0 ? IntPtr.Zero : a.Ventanas[0]; };
                bool estaba = false; en(50, delegate { donde = "Minimizar"; estaba = van() != IntPtr.Zero && Win.IsIconic(van()); pulsa(); }); en(900, delegate { pulsa(); }); en(900, delegate { bien("minimizar y recuperar", van() != IntPtr.Zero && Win.IsIconic(van()) == estaba); d.Salir(); });
                marca("Abrir, vista previa y minimizar"); f(150, "Todas las ventanas", delegate { d.VerTodas(); }); ve(900, "todas las ventanas se abre", delegate { return d.PanoramaDe.Abierta; }); for (int i = 0; i < 8; i++) { int j = i; en(45, delegate { d.PanoramaDe.Mover(new Point(s.X + s.Width * (j + 1) / 9, s.Y + s.Height / 2 + (j % 2 * 160 - 80))); }); } f(60, "Cerrar todas las ventanas", delegate { d.VerTodas(); }); ve(900, "todas las ventanas se cierra", delegate { return !d.PanoramaDe.Abierta; });
                marca("Todas las ventanas"); if (k % 3 == 0) { Action<byte, bool> t = TeclaWin.Simular1; en(100, delegate { donde = "Alt + Tab"; if (SinTocar() < 3) return; t(0xA4, true); t(9, true); t(9, false); }); en(600, delegate { t(0x1B, true); t(0x1B, false); t(0xA4, false); }); en(500, delegate { donde = ""; }); }
                en(100, delegate { donde = "Cerrar la aplicación"; App a = d.DeExe("charmap.exe"); if (a != null) foreach (IntPtr v in a.Ventanas) Win.PostMessage(v, 0x10, IntPtr.Zero, IntPtr.Zero); }); en(1500, delegate { App a = d.DeExe("charmap.exe"); bien("al cerrar la aplicación su icono se va", a == null || a.Anclada); });
                // ---------- Lo demas ----------
                marca("Alt + Tab y cerrar"); f(100, "Indicador", delegate { d.IndicadorDe.Mostrar(k % 2 == 1, 10 + k * 7 % 90, false, true); d.IndicaDe.Abrir(d.IndicadorDe, s.X + s.Width / 2, s.Bottom - 150, s, false, false); }); ve(600, "el indicador sale", delegate { return d.IndicaDe.Abierta; }); en(20, delegate { d.IndicaDe.Cerrar(); });
                f(400, "Aviso", delegate { Programa.Avisar("Prueba Vitral", "Vuelta " + (k + 1)); }); ve(900, "el aviso sale", delegate { return d.GloboDe.Abierta; }); en(20, delegate { d.EmergentesDe.Vaciar(); d.GloboDe.Cerrar(); });
                marca("Indicador y aviso"); en(500, delegate { donde = "Widgets"; }); foreach (string q in new[] { "reloj", "tiempo", "equipo", "musica", "calendario", "pendientes" }) { string id = q; Point a = Point.Empty; en(40, delegate { Widget w = d.WidgetDe(id); if (w == null || !w.Visible) return; a = new Point(w.Sitio.X + 12, w.Sitio.Y + 12); w.Mover(new Point(w.Sitio.X + w.Sitio.Width / 2, w.Sitio.Y + w.Sitio.Height / 2)); }); en(80, delegate { Widget w = d.WidgetDe(id); if (w == null || a.IsEmpty) return; w.Pulsar(a); for (int i = 1; i <= 6; i++) w.Mover(new Point(a.X + i * 5, a.Y + i * 3)); for (int i = 6; i >= 0; i--) w.Mover(new Point(a.X + i * 5, a.Y + i * 3)); w.Levantar(a); w.Mover(fuera); }); }
                en(100, delegate { d.PonerWidget("equipo"); }); en(500, delegate { d.PonerWidget("equipo"); }); en(600, delegate { Widget w = d.WidgetDe("equipo"); bien("el widget se quita y vuelve", w != null); });
                marca("Widgets"); if (k % 2 == 0) { en(100, delegate { donde = "Recortar"; d.Recortar(); }); en(900, delegate { bien("recortar se abre", d.LaminaDe != null); if (d.LaminaDe == null) return; d.LaminaDe.PonerModo(0); d.LaminaDe.Pulsar(new Point(300, 300)); }); for (int i = 1; i <= 8; i++) { int j = i; en(25, delegate { if (d.LaminaDe != null) d.LaminaDe.Mover(new Point(300 + j * 60, 300 + j * 35)); }); } en(40, delegate { if (d.LaminaDe != null) d.LaminaDe.Levantar(new Point(780, 580)); }); en(400, delegate { if (d.LaminaDe != null) d.LaminaDe.PonerModo(1); }); en(400, delegate { if (d.LaminaDe != null) d.LaminaDe.PonerModo(2); }); for (int i = 0; i < 3; i++) en(300, delegate { if (d.LaminaDe != null) d.LaminaDe.Atras(); }); en(700, delegate { bien("recortar se cierra", d.LaminaDe == null); }); }
                marca("Recortar"); // En reposo no debe seguir dibujando.
                long van0 = 0; en(1500, delegate { donde = "En reposo"; h.Mover(fuera); d.Salir(); }); en(600, delegate { van0 = cuadros; }); en(1500, delegate { long n = cuadros - van0; if (d.MusicaDe == null || !d.MusicaDe.Sonando) bien("en reposo deja de dibujar", n < 100); });
            };
            Action<bool> apunta = delegate(bool fin)
            {
                foreach (string l in notas.ToString().Split('\n')) if (l.StartsWith("MAL")) { int i = l.IndexOf(':'); falla("vaivén en " + l.Substring(4, Math.Max(0, i - 4)), l.Substring(i + 1).Trim()); } notas.Length = 0;
                double pe0, ap0; Memoria.Montones(out pe0, out ap0); vueltas.Add("montones: pedida " + pe0.ToString("0.00") + ", apartada " + ap0.ToString("0.0")); double suya, llena, limpia; Memoria.Leer(out suya, out llena); long gestionada = GC.GetTotalMemory(true) / 1024; GC.WaitForPendingFinalizers(); Memoria.Soltar(); Memoria.Leer(out suya, out limpia); string tx = ""; foreach (string q in new[] { "reloj", "tiempo", "equipo", "calendario" }) { Widget w = d.WidgetDe(q); if (w != null) tx += " " + q + " " + w.Textos; } tx = "textos: panel " + h.Textos + ", barra " + d.SuperiorDe.Textos + "," + tx; vueltas.Add(tx); using (Process yo = Process.GetCurrentProcess()) vueltas.Add("vuelta " + (k + 1) + " a los " + (reloj.Elapsed.TotalMinutes).ToString("0.0") + " min: memoria " + yo.PrivateMemorySize64 / 1048576 + " MB, propia " + gestionada + " KB, objetos " + yo.HandleCount + ", dibujo " + GetGuiResources(yo.Handle, 0) + ", ventanas " + GetGuiResources(yo.Handle, 1) + ", hilos " + yo.Threads.Count + ", cuadros " + cuadrosV + ", tarde " + tardeV); cuadrosV = tardeV = 0;
                StringBuilder r = new StringBuilder(); r.AppendLine((fin ? "Terminado" : "En marcha") + ": " + reloj.Elapsed.TotalMinutes.ToString("0.0") + " minutos, " + (k + 1) + " vueltas, " + hechos + " clics, " + visitas + " botones recorridos, " + comprobados + " comprobaciones"); int total = 0; foreach (int n in fallos.Values) total += n; r.AppendLine("Fallos: " + total + (usado > 0 ? " (y " + usado + " sin contar porque alguien usaba el equipo)" : "")); foreach (KeyValuePair<string, int> q in fallos) r.AppendLine("MAL " + q.Key + ": " + q.Value + " veces, la primera en la " + primero[q.Key]);
                r.AppendLine("Cuadros: " + cuadros + ", tarde " + tarde + " (" + (tarde * 100.0 / Math.Max(1, cuadros)).ToString("0.00") + " %), el peor " + peorCuadro.ToString("0") + " ms"); foreach (KeyValuePair<string, int> q in atascos) r.AppendLine("  más de 50 ms en " + q.Key + ": " + q.Value); foreach (string v in vueltas) r.AppendLine(v); foreach (string n in tramos) { double x = 0; string c = ""; foreach (double v in porTramo[n]) { x += v; c += " " + v.ToString("0.0"); } r.AppendLine("  memoria, " + n + ": " + x.ToString("+0.0;-0.0") + " MB (" + c.Trim() + "), pedida " + porPedida[n].ToString("+0.00;-0.00")); } File.WriteAllText(Path.Combine(dir, "datos.txt"), r.ToString(), Encoding.UTF8);
            };
            Application.ThreadException += delegate(object o, System.Threading.ThreadExceptionEventArgs x) { falla("error interno", donde + ": " + x.Exception); };
            Timer t0 = new Timer(); Action sigue = delegate { t0.Interval = Math.Max(1, cola.First.Value.Key); t0.Start(); }; bool ultima = false;
            t0.Tick += delegate
            {
                t0.Stop(); Action a = cola.First.Value.Value; cola.RemoveFirst(); try { a(); } catch (Exception x) { falla("error en " + donde, x.ToString()); }
                if (cola.Count == 0)
                {
                    if (ultima) { apunta(true); d.Despedir(); return; } apunta(false); k++;
                    if (reloj.Elapsed.TotalMinutes < minutos) monta(); else { ultima = true; en(300, delegate { donde = "Como venía"; d.AbrirAjustes(); p.Ir("vidrio-Cristal"); }); en(900, delegate { p.Rueda(-9999); }); en(900, delegate { clic("vidrio-nuevo"); }); en(900, delegate { bien("el vidrio vuelve a como venía", aj.Estilo == "Cristal" && aj.Tono == "" && aj.Opaco == 35 && aj.Grosor == 50 && aj.Fuerza == 50); h.Cerrar(); }); for (int i = 0; i < 5; i++) { int j = i; en(j == 0 ? 6000 : 30000, delegate { GC.Collect(); GC.WaitForPendingFinalizers(); Memoria.Soltar(); double x, r, pe, ap; Memoria.Leer(out x, out r); Memoria.Montones(out pe, out ap); vueltas.Add("quieto " + j * 30 + " s: memoria " + r.ToString("0.0") + ", pedida " + pe.ToString("0.00") + ", apartada " + ap.ToString("0.0")); }); } en(700, delegate { k--; }); }
                }
                sigue();
            };
            en(6500, delegate { }); monta(); sigue();
        }
    }
}
