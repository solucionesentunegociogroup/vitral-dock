using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Volumen o brillo, un momento bajo la barra superior al usar las teclas. Tambien se puede arrastrar.
    sealed class Indicador : Contenido
    {
        readonly double e; readonly Muelle m = new Muelle(0, 420, 41); public bool Luz, Mudo; public int Valor; public Action<int> Poner; public Action Callar;
        public Indicador(double escala) { e = escala; }
        public void Mostrar(bool luz, int valor, bool mudo, bool nuevo) { if (nuevo || luz != Luz) m.Fijar(valor); Luz = luz; Valor = valor; Mudo = mudo; }
        public override double Ancho { get { return 300 * e; } }
        public override double Alto { get { return 66 * e; } }
        public override double Esquina { get { return 24; } } public override bool AlInstante { get { return true; } }
        public override bool Continuo { get { return true; } }
        public override bool Paso(double dt) { m.Meta = Valor; return m.Paso(dt); }
        public override void Pintar(double x, double y, double op)
        {
            H.G.Recortar(new Rectangle((int)x, (int)y, (int)Ancho, (int)Math.Ceiling(H.AltoAhora))); int v = Math.Max(0, Math.Min(100, (int)Math.Round(m.X)));
            if (Luz) Centro.Mando(H, e, "nivel", "Pantalla", "\uEC8A", "\uE706", v, x, y, Ancho, op, Poner, null);
            else Centro.Mando(H, e, "nivel", Mudo ? "Sonido (silenciado)" : "Sonido", Mudo || Valor == 0 ? "\uE74F" : "\uE992", "\uE995", v, x, y, Ancho, op, Poner, Callar);
            H.G.Recortar(Rectangle.Empty);
        }
    }

    sealed partial class Dock
    {
        Hoja indica; Indicador indicador; readonly Timer apaga = new Timer(); int luz = -1, luzSuma; bool leyendoLuz; DateTime luzDe;
        public Hoja IndicaDe { get { return indica; } }
        public Indicador IndicadorDe { get { return indicador; } }
        void PrepararIndicador()
        {
            indica = new Hoja(g, escala, animar, Simulado, delegate { return Estilo.De(aj); }, Empujar); indica.ZonaW = 380; indica.ZonaH = 170; indicador = new Indicador(escala);
            indicador.Poner = delegate(int v) { if (indicador.Luz) { luzSuma = v - luz; AplicarLuz(); } else { Sonido.Poner(v); Sonido.Callar(false); Sonar(); } }; indicador.Callar = delegate { Nivel(12); };
            apaga.Interval = 1700; apaga.Tick += delegate { if (indica.ConRaton) return; apaga.Stop(); indica.Cerrar(); };
        }
        // La rueda sobre el dock o la barra superior.
        void Rueda(int d) { if (aj.Indicador) Nivel(d > 0 ? 10 : 11); else { Barra.Teclas((byte)(d > 0 ? 0xAF : 0xAE)); entrada.BeginInvoke((Action)Sistema); } }
        void Nivel(int q)
        {
            if (q >= 13) { Luminar(q == 13 ? 5 : -5); return; }
            bool mudo; int v = Sonido.Leer(out mudo); if (v < 0) return;
            if (q == 12) Sonido.Callar(!mudo); else { Sonido.Poner(Math.Max(0, Math.Min(100, v + (q == 10 ? 2 : -2)))); if (mudo && q == 10) Sonido.Callar(false); }
            Sonar();
        }
        void Sonar()
        {
            if (VerVolumen()) { Despertar(); Arribas(); } if (HojaAbierta && hoja.Actual == centroControl) { centroControl.Actualizar(); return; }
            bool mudo; int v = Sonido.Leer(out mudo); Indicar(false, v, mudo);
        }
        // El monitor tarda en decir su brillo: se le pregunta una vez y luego se suma lo que se haya pulsado.
        void Luminar(int d)
        {
            luzSuma += d; if (leyendoLuz) return; if (luz >= 0 && (DateTime.UtcNow - luzDe).TotalSeconds < 3) { AplicarLuz(); return; }
            leyendoLuz = true; Brillo.Leer(MonitorDe, delegate(int v) { try { entrada.BeginInvoke((Action)delegate { leyendoLuz = false; luz = v; AplicarLuz(); }); } catch (InvalidOperationException) { } });
        }
        void AplicarLuz()
        {
            int s = luzSuma; luzSuma = 0; if (luz < 0) return; luz = Math.Max(0, Math.Min(100, luz + s)); luzDe = DateTime.UtcNow; Brillo.Poner(MonitorDe, luz); centroControl.Luz = luz;
            if (HojaAbierta && hoja.Actual == centroControl) hoja.Despertar(); else Indicar(true, luz, false);
        }
        void Indicar(bool esLuz, int v, bool mudo)
        {
            if (cerrando || completa) return; indicador.Mostrar(esLuz, v, mudo, !indica.Abierta); apaga.Stop(); apaga.Start();
            if (indica.Abierta) indica.Despertar(); else indica.Abrir(indicador, monitor.X + monitor.Width / 2, monitor.Top + (ConBarra ? superior.Alto : 0) + 8 * escala, monitor, true, false);
        }
        // Para pruebas: vuelve a poner el dock por encima de las demas ventanas.
        public void Subir() { Win.SetWindowPos(lienzo.Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); superior.Subir(); }
    }

    static partial class Programa
    {
        sealed class Quieta : Form { protected override bool ShowWithoutActivation { get { return true; } } }
        // Consumo con la pantalla tal cual y con un fondo quieto propio que la tapa unos segundos.
        static void PruebaGasto(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Process yo = Process.GetCurrentProcess(); TimeSpan cpu = TimeSpan.Zero; int cd = 0, cs = 0; Stopwatch r = new Stopwatch(); Form f = new Quieta(); Rectangle z = Screen.PrimaryScreen.Bounds; Label punto = new Label();
            Action cero = delegate { yo.Refresh(); cpu = yo.TotalProcessorTime; cd = d.Cuadros; cs = d.SuperiorDe.Cuadros; r.Restart(); };
            Action<string> medir = delegate(string n) { yo.Refresh(); double s = r.Elapsed.TotalSeconds; log.AppendLine(n + ": CPU " + ((yo.TotalProcessorTime - cpu).TotalSeconds / s * 100).ToString("0.00") + " % de un nucleo, por segundo: dock " + ((d.Cuadros - cd) / s).ToString("0.0") + ", barra " + ((d.SuperiorDe.Cuadros - cs) / s).ToString("0.0") + "; musica " + d.MusicaDe.Sonando + "; " + d.Datos()); };
            en(9000, cero);
            en(8000, delegate { medir("Tal cual"); log.AppendLine("Listo a los " + d.Nacio.ToString("0") + " ms de abrirse"); foreach (string q in Memoria.Hitos) log.AppendLine(q); log.AppendLine("  Ahora la tarjeta: " + Grafico.Ocupa().ToString("0.0") + " MB"); f.FormBorderStyle = FormBorderStyle.None; f.ShowInTaskbar = false; f.StartPosition = FormStartPosition.Manual; f.BackColor = Color.SteelBlue; f.Bounds = new Rectangle(z.X, z.Y, z.Width - 1, z.Height); punto.BackColor = Color.Orange; punto.SetBounds(z.Width / 2, z.Height - 60, 40, 40); punto.Visible = false; f.Controls.Add(punto); f.Show(); Win.SetWindowPos(f.Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); d.Subir(); });
            en(2500, cero); en(8000, delegate { medir("Fondo quieto"); d.Cuadro(Path.Combine(dir, "antes.png")); });
            // Un cambio pequeno detras del vidrio se tiene que ver aunque el dock este en reposo.
            en(2500, delegate { cero(); punto.Visible = true; }); en(500, delegate { medir("Aparece un punto detras"); d.Cuadro(Path.Combine(dir, "despues.png")); f.Close(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
        // Baja y sube un paso el volumen y el brillo, y al final los deja como estaban.
        static void PruebaIndicador(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.IndicaDe; Indicador n = d.IndicadorDe; bool mudo; int antes = 0; IntPtr frente = IntPtr.Zero; Rectangle m = Screen.PrimaryScreen.Bounds, abajo = new Rectangle(m.X + m.Width / 2 - 250, m.Bottom - 330, 500, 330); d.AjustesDe.Indicador = true;
            Func<string> como = delegate { return "abierto " + h.Abierta + (h.Abierta ? ", " + (n.Luz ? "brillo " : "volumen ") + n.Valor + (n.Mudo ? " silenciado" : "") : "") + ", real " + Sonido.Leer(out mudo) + (mudo ? " silenciado" : ""); };
            en(6000, delegate { antes = Sonido.Leer(out mudo); frente = Win.GetForegroundWindow(); log.AppendLine("Al empezar: volumen " + antes + (mudo ? " silenciado" : "")); TeclaWin.Simular(0xAE); });
            en(700, delegate { log.AppendLine("Bajar: " + como() + ", sin robar el teclado " + (Win.GetForegroundWindow() == frente)); h.Cuadro(Path.Combine(dir, "volumen.png")); Pantalla(Path.Combine(dir, "sin-windows.png"), abajo); TeclaWin.Simular(0xAF); });
            en(700, delegate { log.AppendLine("Subir: " + como()); });
            en(2500, delegate { log.AppendLine("Pasado el tiempo: " + como()); if (d.MusicaDe.Sonando) log.AppendLine("Silenciar: sin probar, hay algo sonando"); else TeclaWin.Simular(0xAD); });
            en(600, delegate { if (!d.MusicaDe.Sonando) { log.AppendLine("Silenciar: " + como()); h.Cuadro(Path.Combine(dir, "mudo.png")); TeclaWin.Simular(0xAD); } });
            en(600, delegate { log.AppendLine("Otra vez: " + como()); TeclaWin.Simular1(0xA2, true); TeclaWin.Simular(0xAE); });
            en(900, delegate { log.AppendLine("Ctrl y bajar: " + como()); h.Cuadro(Path.Combine(dir, "brillo.png")); TeclaWin.Simular(0xAF); });
            en(300, delegate { TeclaWin.Simular1(0xA2, false); });
            en(900, delegate { log.AppendLine("Ctrl y subir: " + como()); });
            en(2500, delegate { int b; bool q = Brillo.Probar(d.MonitorDe, out b); log.AppendLine("Brillo del monitor: " + b + ", responde " + q); d.AjustesDe.Indicador = false; TeclaWin.Simular(0xAE); });
            en(700, delegate { log.AppendLine("Apagado en ajustes: " + como()); Pantalla(Path.Combine(dir, "con-windows.png"), abajo); TeclaWin.Simular(0xAF); });
            en(500, delegate { if (Sonido.Leer(out mudo) != antes) Sonido.Poner(antes); log.AppendLine("Al terminar: volumen " + Sonido.Leer(out mudo)); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}