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
            en(4500, delegate { d.PulsarRincon(); log.AppendLine("Rincón en su esquina: " + (d.RinconDe.Right == m.Right && d.RinconDe.Bottom == m.Bottom) + ", clics " + escritorio); d.AbrirAjustes(); }); en(1100, delegate { d.PreferenciasDe.Ir("dock"); }); en(500, delegate { h.Cuadro(Path.Combine(dir, "dock-arriba.png")); d.PreferenciasDe.Rueda(-3000); }); en(800, delegate { h.Cuadro(Path.Combine(dir, "dock-abajo.png")); clic("completo"); });
            en(900, delegate { log.AppendLine("De lado a lado: " + d.AjustesDe.Completo + ", " + d.Medidas()); h.Cerrar(); }); en(900, delegate { d.Cuadro(Path.Combine(dir, "completo.png")); d.Mover(d.CentroDe(3)); }); en(800, delegate { d.Cuadro(Path.Combine(dir, "sobre-icono.png")); d.Mover(new Point(m.X + 200, d.CentroDe(3).Y)); }); en(800, delegate { d.Cuadro(Path.Combine(dir, "sobre-vacio.png")); d.Salir(); d.AbrirAjustes(); });
            en(1000, delegate { clic("completo"); clic("rincon"); log.AppendLine("Sin rincón: " + d.RinconDe.IsEmpty); clic("rincon"); foreach (string s in new[] { "superior", "general", "ventanas" }) { d.PreferenciasDe.Ir(s); for (int i = 0; i < 60; i++) h.Cuadro(null); h.Cuadro(Path.Combine(dir, "sec-" + s + ".png")); } h.Cerrar(); }); en(900, delegate { d.Cuadro(Path.Combine(dir, "normal.png")); log.AppendLine("De vuelta: " + d.Medidas()); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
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