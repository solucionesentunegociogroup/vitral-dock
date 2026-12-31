using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Un clic en la esquina de abajo a la derecha ensena el escritorio, y otro lo devuelve todo a su sitio.
    sealed partial class Dock
    {
        readonly Entrada rincon = new Entrada(); public Action VerEscritorio = delegate { Barra.Teclas(WIN, 0x44); }; bool rinconListo;
        // Esquinas activas: parar el raton un momento arriba a la izquierda ensena todas las ventanas, y arriba a la derecha el centro de control.
        readonly System.Windows.Forms.Timer esquinas = new System.Windows.Forms.Timer(); int enEsquina, esquinaDesde; bool esquinaHecha;
        void PonerEsquinas() { if (esquinas.Interval != 90) { esquinas.Interval = 90; esquinas.Tick += delegate { if (!Simulado && !completa && !cerrando) MirarEsquina(Cursor.Position, Control.MouseButtons != MouseButtons.None, Environment.TickCount); }; } esquinas.Enabled = aj.Esquinas; }
        // Devuelve 1 o 2 cuando toca abrir algo. Hay que salir de la esquina para que vuelva a contar.
        public int MirarEsquina(Point p, bool pulsado, int ahora)
        {
            int l = Math.Max(2, (int)(3 * escala)), cual = p.Y < monitor.Top || p.Y >= monitor.Top + l ? 0 : p.X >= monitor.Left && p.X < monitor.Left + l ? 1 : p.X < monitor.Right && p.X >= monitor.Right - l ? 2 : 0;
            if (cual != enEsquina) { enEsquina = cual; esquinaDesde = ahora; esquinaHecha = false; } if (pulsado) esquinaHecha = true; if (cual == 0 || esquinaHecha || ahora - esquinaDesde < 180) return 0;
            esquinaHecha = true; if (cual == 1) VerTodas(); else if (!(HojaAbierta && hoja.Actual == centroControl)) AbrirCentro(red); return cual;
        }
        public Rectangle RinconDe { get { return rincon.Visible ? rincon.Bounds : Rectangle.Empty; } }
        public void PulsarRincon() { VerEscritorio(); }
        void PonerRincon()
        {
            if (!rinconListo) { rinconListo = true; rincon.AllowDrop = false; rincon.MouseUp += delegate(object s, MouseEventArgs q) { if (!Simulado && q.Button == MouseButtons.Left) PulsarRincon(); }; }
            bool si = aj.Rincon && aj.Sustituir && !completa && !cerrando && !asomada; int l = (int)Math.Max(6, 8 * escala); if (!si) { if (rincon.Visible) rincon.Hide(); return; }
            rincon.Show(); Win.SetWindowPos(rincon.Handle, (IntPtr)(-1), monitor.Right - l, monitor.Bottom - l, l, l, 0x50);
        }
    }

    static partial class Programa
    {
        static void PruebaAncho(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; Action<string> clic = delegate(string id) { d.PreferenciasDe.Ir(id); h.Cuadro(null); h.Mover(h.Sitio(id)); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Cuadro(null); h.Mover(new Point(-9999, -9999)); }; int escritorio = 0; d.VerEscritorio = delegate { escritorio++; }; Rectangle m = Screen.PrimaryScreen.Bounds;
            en(4500, delegate { Point i = m.Location, o = new Point(m.X + 700, m.Y + 700), r = new Point(m.Right - 1, m.Top); int pasa = d.MirarEsquina(i, false, 1000) + d.MirarEsquina(o, false, 1090), con = d.MirarEsquina(i, true, 2000) + d.MirarEsquina(i, false, 2400) + d.MirarEsquina(o, false, 2500), quieto = d.MirarEsquina(r, false, 3000) + d.MirarEsquina(r, false, 3090), abre = d.MirarEsquina(r, false, 3200), otra = d.MirarEsquina(r, false, 9000); d.MirarEsquina(o, false, 9100); log.AppendLine("Esquinas: de paso " + pasa + ", arrastrando " + con + ", antes de tiempo " + quieto + ", parado " + abre + ", sin salir " + otra + "; centro abierto " + h.Abierta + "; de fábrica " + d.AjustesDe.Esquinas); h.Cerrar(); }); en(1000, delegate { d.PulsarRincon(); log.AppendLine("Rincón en su esquina: " + (d.RinconDe.Right == m.Right && d.RinconDe.Bottom == m.Bottom) + ", clics " + escritorio); d.AbrirAjustes(); }); en(1100, delegate { d.PreferenciasDe.Ir("dock"); }); en(500, delegate { h.Cuadro(Path.Combine(dir, "dock-arriba.png")); d.PreferenciasDe.Rueda(-3000); }); en(800, delegate { h.Cuadro(Path.Combine(dir, "dock-abajo.png")); clic("completo"); });
            en(900, delegate { log.AppendLine("De lado a lado: " + d.AjustesDe.Completo + ", " + d.Medidas()); h.Cerrar(); }); en(900, delegate { d.Cuadro(Path.Combine(dir, "completo.png")); d.Mover(d.CentroDe(3)); }); en(800, delegate { d.Cuadro(Path.Combine(dir, "sobre-icono.png")); d.Mover(new Point(m.X + 200, d.CentroDe(3).Y)); }); en(800, delegate { d.Cuadro(Path.Combine(dir, "sobre-vacio.png")); d.Salir(); d.AbrirAjustes(); });
            en(1000, delegate { clic("completo"); clic("rincon"); log.AppendLine("Sin rincón: " + d.RinconDe.IsEmpty); clic("rincon");
                Superior u = d.SuperiorDe; Func<string> hay = delegate { u.Cuadro(null); List<string> r = new List<string>(); foreach (string s in new[] { "control", "buscar", "bandeja", "estado0", "estado1", "estado2", "hora", "app" }) if (u.Tiene(s)) r.Add(s); return string.Join(" ", r.ToArray()); }; string todos = hay(); u.Cuadro(Path.Combine(dir, "barra-todo.png")); string[] ic = { "control", "buscar", "volumen", "red", "flecha", "modos", "musica" }; h.Cuadro(Path.Combine(dir, "iconos.png"));
                foreach (string s in ic) clic("icono-" + s); string nada = hay(); u.Cuadro(Path.Combine(dir, "barra-nada.png")); int fuera = new Ajustes(AppDomain.CurrentDomain.BaseDirectory).SinIcono.Count; clic("icono-red"); string una = hay(); clic("icono-red"); foreach (string s in ic) clic("icono-" + s); log.AppendLine("Iconos de la barra: <" + todos + ">, sin ellos <" + nada + ">, solo red <" + una + ">, guardados " + fuera + " de 7, de vuelta " + (hay() == todos && d.AjustesDe.SinIcono.Count == 0)); d.PreferenciasDe.Ir("superior"); for (int i = 0; i < 60; i++) h.Cuadro(null); h.Cuadro(Path.Combine(dir, "iconos.png")); foreach (string s in new[] { "superior", "general", "ventanas" }) { d.PreferenciasDe.Ir(s); for (int i = 0; i < 60; i++) h.Cuadro(null); h.Cuadro(Path.Combine(dir, "sec-" + s + ".png")); } h.Cerrar(); }); en(900, delegate { d.Cuadro(Path.Combine(dir, "normal.png")); log.AppendLine("De vuelta: " + d.Medidas()); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // La letra es inventada; la musica que suene no se toca. Una consulta de verdad comprueba el servicio, sin guardar su texto.
        static void PruebaLetra(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; Musica u = d.MusicaDe; string cuenta = "todavía nada";
            StringBuilder s = new StringBuilder("[ar:prueba]\n"); for (int i = 0; i < 30; i++) s.Append("[00:" + (i * 2).ToString("00") + ".50]Renglón de prueba número " + (i + 1) + (i == 4 ? ", este es bastante más largo que los demás para ver cómo se corta" : "") + "\n"); s.Append("[01:05.00][01:09.00]Se repite\nsin tiempo\n[01:12.00]\n"); List<Verso> l = Letrista.Entender(s.ToString());
            en(3500, delegate { log.AppendLine("Renglones " + l.Count + " de 33, a los 7 s el " + (Letrista.Cual(l, 7) + 1) + ", antes de empezar el " + (Letrista.Cual(l, 0) + 1) + "; «" + Letrista.Limpio("Canción (Official Video) [4K]") + "» «" + Letrista.Limpio("Canción (en vivo)") + "»; apagada de fábrica " + !d.AjustesDe.Letra); Letrista.Buscar("Bohemian Rhapsody", "Queen", 0, delegate(List<Verso> r) { cuenta = r == null ? "no contesta" : r.Count + " renglones"; });
                u.Fingir("Canción de prueba", "Artista de prueba", 90, 6); d.AjustesDe.Letra = true; u.PonerLetra(l); d.PulsaArriba("musica", Screen.PrimaryScreen.Bounds.Width / 2.0); });
            Rectangle p = Rectangle.Empty; en(1300, delegate { p = h.PanelDe; h.Cuadro(Path.Combine(dir, "letra.png")); }); en(2300, delegate { h.Cuadro(Path.Combine(dir, "avanza.png")); log.AppendLine("Mismo panel al avanzar: " + (p == h.PanelDe)); u.PonerLetra(new List<Verso>()); }); en(400, delegate { h.Cuadro(Path.Combine(dir, "sin.png")); log.AppendLine("Y sin letra: " + (p == h.PanelDe)); h.Cerrar(); }); en(5000, delegate { log.AppendLine("El servicio de verdad: " + cuenta); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}