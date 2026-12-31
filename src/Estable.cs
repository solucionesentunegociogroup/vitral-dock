using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Apunta en todos los cuadros el tamano del vidrio, el tamano y el sitio de cada boton y el ancho con que se dibuja cada icono.
    sealed class Medidor
    {
        // Una medida a lo largo del tiempo: desde donde, hasta donde, cuanto se paso y cuantas veces cambio de sentido.
        sealed class Curva
        {
            double primera = double.NaN, ultima, mayor = double.MinValue, menor = double.MaxValue; int sentido; public int Vueltas; public double Exceso { get { return mayor - Math.Max(primera, ultima); } }
            public void Poner(double v) { if (double.IsNaN(primera)) primera = ultima = v; double d = v - ultima; if (Math.Abs(d) > .3) { int s = Math.Sign(d); if (sentido != 0 && s != sentido) Vueltas++; sentido = s; ultima = v; } mayor = Math.Max(mayor, v); menor = Math.Min(menor, v); }
            public bool Quieta { get { return mayor - menor < .6; } }
            public override string ToString() { return Quieta ? primera.ToString("0") + " fijo" : primera.ToString("0") + "->" + ultima.ToString("0") + " (de " + menor.ToString("0") + " a " + mayor.ToString("0") + ", vueltas " + Vueltas + ")"; }
        }
        readonly Dock d; readonly StringBuilder log; readonly Dictionary<string, Curva> curvas = new Dictionary<string, Curva>(); readonly Dictionary<string, int> veces = new Dictionary<string, int>(); readonly Dictionary<Grafico, string> de = new Dictionary<Grafico, string>(); readonly Stopwatch reloj = new Stopwatch(); string fase; int giros = 1; bool vuelve; double antesS, salto; long primero; int fases; public int Malas;
        public Medidor(Dock dock, StringBuilder l)
        {
            d = dock; log = l; foreach (Hoja h in new[] { d.HojaDe, d.GloboDe, d.IndicaDe }) h.AlMedir = Panel; d.AlMedir = Iconos; de[d.HojaDe.G] = "panel"; de[d.GloboDe.G] = "aviso"; de[d.IndicaDe.G] = "indicador"; if (d.SuperiorDe != null) de[d.SuperiorDe.G] = "barra"; de[d.PanoramaDe.G] = "todas"; foreach (string s in new[] { "reloj", "tiempo", "equipo", "musica", "calendario", "pendientes" }) { Widget w = d.WidgetDe(s); if (w != null) de[w.G] = "widget " + s; }
            Grafico.AlPieza = delegate(Grafico g, IntPtr t, double an) { string n; if (fase == null || !de.TryGetValue(g, out n)) n = "dock"; if (fase == null) return; string k = "icono|" + n + " " + t; int i; veces.TryGetValue(k, out i); veces[k] = i + 1; Apuntar(k + "#" + i, an); };
            Grafico.AlPresentar = delegate(Grafico g) { string n; if (fase == null) return; if (!de.TryGetValue(g, out n)) n = "dock"; foreach (string k in new List<string>(veces.Keys)) if (k.StartsWith("icono|" + n + " ")) veces[k] = 0; Pincel p = n == "barra" ? d.SuperiorDe : n == "todas" ? (Pincel)d.PanoramaDe : n.StartsWith("widget") ? d.WidgetDe(n.Substring(7)) : null; if (p != null) Botones(n, p.Zonas); };
        }
        void Apuntar(string k, double v) { Curva c; if (!curvas.TryGetValue(k, out c)) curvas[k] = c = new Curva(); c.Poner(v); }
        void Botones(string n, List<Zona> l) { foreach (Zona z in l) { string id = n + "." + z.Id; Apuntar("boton|" + id + " ancho", z.R.Width); Apuntar("boton|" + id + " alto", z.R.Height); Apuntar("sitio|" + id + " x", z.R.X + z.R.Width / 2); Apuntar("sitio|" + id + " y", z.R.Y + z.R.Height / 2); } }
        void Panel(Hoja q, double W, double A, double o) { if (fase == null) return; if (primero < 0) primero = reloj.ElapsedMilliseconds; string n = q.Actual.GetType().Name; if (!double.IsNaN(antesS)) salto = Math.Max(salto, Math.Abs(q.Suelto - antesS)); antesS = q.Suelto; Apuntar("vidrio|" + n + " ancho", W); Apuntar("vidrio|" + n + " alto", A); Apuntar("luz|" + n, o * 100); if (o > .05) Botones(n, q.Zonas); }
        void Iconos()
        {
            if (fase == null) return; foreach (App a in d.Iconos) if (a.Aparece.Meta == 1 && a.Aparece.X > .99) Apuntar("dock|" + a.Nombre, a.Lado);
            if (d.Etiqueta.Width > 0) { string n = d.Etiqueta.Height > 60 ? "vistas" : "etiqueta de " + d.EtiquetaDe; Apuntar("vidrio|" + n + " ancho", d.Etiqueta.Width); Apuntar("vidrio|" + n + " alto", d.Etiqueta.Height); }
        }
        // Con arrepentimiento: el vidrio da solo las vueltas que se le piden, no se pasa de su medida y su forma no da saltos.
        public void Empezar(string n, int g = 0) { Acabar(); vuelve = g > 0; giros = vuelve ? g : 1; antesS = double.NaN; salto = 0; curvas.Clear(); veces.Clear(); primero = -1; reloj.Restart(); fase = n; }
        string Lista(string clase, bool solo) { List<string> l = new List<string>(); foreach (KeyValuePair<string, Curva> k in curvas) if (k.Key.StartsWith(clase + "|") && (solo ? k.Value.Vueltas > 0 : !k.Value.Quieta)) l.Add(k.Key.Substring(clase.Length + 1) + " " + k.Value); return l.Count == 0 ? "ninguno" : l.Count + " [" + string.Join("; ", l.GetRange(0, Math.Min(3, l.Count)).ToArray()) + "]"; }
        public void Acabar()
        {
            if (fase == null) return; fases++; string v = ""; foreach (KeyValuePair<string, Curva> k in curvas) if (k.Key.StartsWith("vidrio|")) v += k.Key.Substring(7) + " " + k.Value + ", "; string luz = Lista("luz", true); int mal = 0; foreach (KeyValuePair<string, Curva> k in curvas) if (k.Value.Vueltas > (k.Key.StartsWith("vidrio|") ? giros : 0) && !k.Key.StartsWith("luz|") || vuelve && k.Key.StartsWith("vidrio|") && k.Value.Exceso > 1.5) mal++; if (vuelve) { if (salto > .3) mal++; v += "salto de forma " + salto.ToString("0.00") + ", "; } /* El vidrio es liquido y se estira una vez al fluir; botones, iconos y sitios, ninguna. */ if (mal > 0) Malas++;
            log.AppendLine((mal > 0 ? "MAL " : "") + fase + ": " + v + (primero >= 0 ? "se ve a los " + primero + " ms, parpadeos " + luz + ", " : "") + "botones que cambian de tamaño " + Lista("boton", false) + ", de sitio " + Lista("sitio", false) + ", iconos " + Lista("icono", false) + ", con vaivén en el dock " + Lista("dock", true)); fase = null;
        }
        public string Total { get { return "Fases con vaivén: " + Malas + " de " + fases; } }
    }

    static partial class Programa
    {
        static void PruebaEstable(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; d.AvisosDe.Solo = "Prueba Vitral"; Medidor m = new Medidor(d, log); Action<int, string, Action> fase = delegate(int ms, string n, Action que) { en(ms, delegate { m.Empezar(n); que(); }); };
            fase(5500, "Abrir Ajustes", delegate { d.AbrirAjustes(); }); fase(800, "Cambiar de sección", delegate { d.PreferenciasDe.Ir("escritorio"); }); fase(800, "Ajustes a aplicaciones", delegate { d.Pulsa("Inicio"); }); fase(1000, "Cerrar aplicaciones", delegate { h.Cerrar(); });
            fase(800, "Abrir aplicaciones", delegate { d.Pulsa("Inicio"); }); fase(1000, "Ratón por las aplicaciones", delegate { h.Mover(h.Sitio("app9")); }); fase(700, "Aplicaciones a centro", delegate { d.PulsaArriba("control", 0); }); fase(900, "Centro a calendario", delegate { d.PulsaArriba("hora", 0); }); fase(900, "Cerrar calendario", delegate { h.Cerrar(); });
            fase(700, "Abrir búsqueda", delegate { d.AbrirBuscar(); }); fase(700, "Escribir una letra", delegate { h.Actual.Letra('m'); }); fase(700, "Escribir otra", delegate { h.Actual.Letra('a'); }); fase(1500, "Y otra", delegate { h.Actual.Letra('p'); }); fase(1500, "Cerrar búsqueda", delegate { h.Cerrar(); });
            en(700, delegate { m.Empezar("Abrir, cerrar y abrir deprisa", 2); d.AbrirAjustes(); }); en(90, delegate { h.Cerrar(); }); en(90, delegate { d.AbrirAjustes(); });
            en(900, delegate { m.Empezar("Cerrar y arrepentirse enseguida", 1); h.Cerrar(); }); en(40, delegate { d.AbrirAjustes(); }); en(900, delegate { m.Empezar("Cerrar y arrepentirse tarde", 1); h.Cerrar(); }); en(130, delegate { d.AbrirAjustes(); });
            fase(800, "Cerrar Ajustes", delegate { h.Cerrar(); }); fase(700, "Aviso con botones", delegate { EnviarConBotones("<action content=\"Aceptar\" arguments=\"a\" activationType=\"background\"/><action content=\"Descartar\" arguments=\"dismiss\" activationType=\"system\"/>"); }); fase(1700, "Cerrar el aviso", delegate { d.GloboDe.Cerrar(); });
            // El raton quieto sobre un icono mientras se abre y se cierra una ventana que anade otro.
            en(700, delegate { m.Acabar(); d.Mover(d.CentroDe(Math.Min(3, d.Cuantas - 1))); }); fase(900, "Abrir una ventana con el ratón quieto", delegate { Process.Start("charmap.exe"); }); fase(2200, "Cerrarla", delegate { d.CerrarApp("Mapa de caracteres"); });
            fase(1800, "Quitar el ratón", delegate { d.Salir(); });
            en(900, delegate { m.Acabar(); log.AppendLine(m.Total); for (int i = 0; i < enviados; i++) Retirar(i); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // Lo demas: barra superior, etiqueta y vistas del dock, menus, Alt+Tab, todas las ventanas, indicador y widgets. Solo abre y cierra el Mapa de caracteres.
        static void PruebaEstable2(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            const string M = "Mapa de caracteres"; Hoja h = d.HojaDe; d.AvisosDe.Solo = "Prueba Vitral"; Medidor m = new Medidor(d, log); Action<int, string, Action> fase = delegate(int ms, string n, Action que) { en(ms, delegate { m.Empezar(n); que(); }); }; Rectangle s = Screen.PrimaryScreen.Bounds; Action<byte, bool> t = TeclaWin.Simular1;
            fase(5500, "Abrir una ventana", delegate { Process.Start("charmap.exe"); }); fase(2200, "Etiqueta y vistas de su icono", delegate { d.Mover(d.Sitio(M)); }); en(1500, delegate { d.Cuadro(Path.Combine(dir, "vistas.png")); }); fase(100, "Pasar a otro icono", delegate { d.Mover(d.CentroDe(1)); }); fase(1200, "Quitar el ratón", delegate { d.Salir(); });
            en(900, delegate { m.Acabar(); d.Mover(d.Sitio(M)); }); fase(250, "Pulsar un icono", delegate { d.Pulsar(d.Sitio(M), MouseButtons.Left); }); en(180, delegate { d.Levantar(d.Sitio(M), MouseButtons.Left); }); fase(1300, "Pulsarlo otra vez", delegate { d.Pulsar(d.Sitio(M), MouseButtons.Left); d.Levantar(d.Sitio(M), MouseButtons.Left); });
            fase(1300, "Menú de un icono", delegate { d.Pulsar(d.Sitio(M), MouseButtons.Right); d.Levantar(d.Sitio(M), MouseButtons.Right); }); fase(800, "Cerrar el menú", delegate { h.Cerrar(); d.Salir(); });
            fase(800, "Menú Archivo", delegate { d.SuperiorDe.Clic("archivo"); }); fase(600, "Deslizar a Edición", delegate { d.SuperiorDe.Mover(d.SuperiorDe.Sitio("edicion")); }); fase(600, "Deslizar a Ventana", delegate { d.SuperiorDe.Mover(d.SuperiorDe.Sitio("ventana")); }); fase(800, "Centro de control", delegate { d.PulsaArriba("control", 0); }); fase(900, "Más", delegate { h.Cambiar(d.RapidosDe); }); fase(700, "Volver al centro", delegate { h.Cambiar(d.CentroDe_); }); fase(700, "Portapapeles", delegate { d.AbrirPorta(); }); fase(800, "Proyectar", delegate { d.Proyectar(); }); fase(800, "Cerrar proyectar", delegate { h.Cerrar(); });
            fase(700, "Alt+Tab", delegate { t(0xA4, true); t(9, true); t(9, false); }); fase(1000, "Cancelar Alt+Tab", delegate { t(0x1B, true); t(0x1B, false); t(0xA4, false); });
            fase(800, "Ver todas las ventanas", delegate { d.VerTodas(); }); fase(1300, "Cerrarlas", delegate { d.VerTodas(); });
            fase(1100, "Indicador de volumen", delegate { d.IndicadorDe.Mostrar(false, 40, false, true); d.IndicaDe.Abrir(d.IndicadorDe, s.X + s.Width / 2, s.Bottom - 150, s, false, false); }); fase(800, "Cerrar el indicador", delegate { d.IndicaDe.Cerrar(); });
            fase(700, "Quitar un widget", delegate { d.PonerWidget("equipo"); }); fase(700, "Volver a ponerlo", delegate { d.PonerWidget("equipo"); });
            fase(1300, "Cerrar la ventana", delegate { d.CerrarApp(M); });
            en(1800, delegate { m.Acabar(); log.AppendLine(m.Total); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}