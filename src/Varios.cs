using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Une con el dock el calendario, Alt+Tab, la busqueda rapida y los ajustes.
    sealed partial class Dock
    {
        Avisos avisos; Cambio cambioV; Busca busca; Preferencias preferencias; bool enTab; readonly Timer espera = new Timer(), vigila = new Timer();
        public Avisos AvisosDe { get { return avisos; } }
        public Cambio CambioDe { get { return cambioV; } }
        public Busca BuscaDe { get { return busca; } }
        public Ajustes AjustesDe { get { return aj; } }
        Textura IconoDeVentana(IntPtr h) { foreach (App a in apps) if (a.Ventanas.Contains(h)) return a.Icono; return new Textura(); }
        void PrepararVarios()
        {
            avisos = new Avisos(escala, delegate { Arribas(); Contar(); }, delegate(string id) { return menuApps.IconoDe(id); });
            cambioV = new Cambio(escala, Simulado, IconoDeVentana, delegate(IntPtr h) { TeclaWin.DejarTab(); Terminar(h); });
            busca = new Busca(g, escala, entrada, menuApps, Win.VentanasDeApps, IconoDeVentana);
            espera.Interval = 110; espera.Tick += delegate { espera.Stop(); if (enTab) { CerrarPanel(); hoja.Abrir(cambioV, monitor.X + monitor.Width / 2, monitor.Y + (monitor.Height - cambioV.Alto) / 2, monitor, true, false); } };
            // Si Windows se queda con la pulsacion de Alt (bloqueo, permisos), se cierra igual.
            vigila.Interval = 200; vigila.Tick += delegate { if (!enTab) vigila.Stop(); else if (!TeclaWin.AltPulsado) { TeclaWin.DejarTab(); Tabular(3); } };
            Memoria.Hito("varios"); PrepararGlobo(); Memoria.Hito("PrepararGlobo"); PrepararIndicador(); Memoria.Hito("PrepararIndicador"); PrepararGuia(); Memoria.Hito("PrepararGuia"); PrepararBandeja(); Memoria.Hito("PrepararBandeja"); PrepararRecorte(); Memoria.Hito("PrepararRecorte"); proyectar = new Proyectar(escala, entrada); PrepararMas(); Memoria.Hito("PrepararMas"); PrepararPanorama(); Memoria.Hito("PrepararPanorama"); PrepararGenio(); Memoria.Hito("PrepararGenio"); PrepararPorta(AppDomain.CurrentDomain.BaseDirectory); Memoria.Hito("PrepararPorta"); PrepararEstante(); Memoria.Hito("PrepararEstante"); PrepararPortal(); PrepararEnviar(); Memoria.Hito("PrepararPortal"); PrepararVistazo(); Memoria.Hito("PrepararVistazo"); PrepararInsignias(); Memoria.Hito("PrepararInsignias"); PrepararVivo(); Memoria.Hito("PrepararVivo"); PrepararMezclador(); Memoria.Hito("PrepararMezclador"); PrepararCitas(); Memoria.Hito("PrepararCitas"); PrepararPapelera(); Memoria.Hito("PrepararPapelera"); PrepararDescanso(); Memoria.Hito("PrepararDescanso"); PrepararRedes(); Memoria.Hito("PrepararRedes"); PrepararActualiza(); Memoria.Hito("PrepararActualiza"); MejorarInicio(); Memoria.Hito("MejorarInicio"); List<Interruptor> l = new List<Interruptor>();
            l.Add(new Interruptor("aspecto", "uniformes", "Iconos uniformes", "Todos con la misma forma redondeada", true, delegate { return aj.Uniformes; }, delegate { aj.Uniformes = Placa.Activa = !aj.Uniformes; aj.Guardar(); AdelantarIconos(); foreach (App q in apps) if (q.Accion == null) PonerIcono(q); SoltarAdelanto(); IconosFijos(); menuApps.Olvidar(); Despertar(); }));
            l.Add(new Interruptor("aspecto", "herramientas", "Herramientas de Windows en el panel", "Si no, solo salen al buscarlas por su nombre", false, delegate { return aj.Herramientas; }, delegate { aj.Herramientas = !aj.Herramientas; aj.Guardar(); }));
            l.Add(new Interruptor("dock", "ocultar", "Ocultar el dock", "Aparece al llevar el ratón abajo", false, delegate { return aj.Ocultar; }, delegate { aj.Ocultar = !aj.Ocultar; aj.Guardar(); if (aj.Sustituir) BarraLuego(); Mostrar(); }));
            l.Add(new Interruptor("avisos", "avisosvidrio", "Avisos de vidrio", "Salen bajo la barra superior", true, delegate { return aj.AvisosVidrio; }, delegate { aj.AvisosVidrio = !aj.AvisosVidrio; aj.Guardar(); if (!aj.AvisosVidrio) CerrarGlobo(); }));
            l.Add(new Interruptor("avisos", "ocultaravisos", "Ocultar los de Windows", "Solo si sale el de vidrio", true, delegate { return aj.OcultarAvisos; }, delegate { PonerOcultar(!aj.OcultarAvisos); aj.Guardar(); }));
            l.Add(new Interruptor("avisos", "indicador", "Indicador de volumen", "En lugar del de Windows, al usar las teclas", true, delegate { return aj.Indicador; }, delegate { aj.Indicador = !aj.Indicador; aj.Guardar(); }));
            l.Add(new Interruptor("dock", "sustituir", "Sustituir la barra de tareas", "Vuelve al cerrar Vitral Dock", true, delegate { return aj.Sustituir; }, delegate { aj.Sustituir = !aj.Sustituir; aj.Guardar(); Sustituir(); Recolocar(); Entradas(); Despertar(); ArmarGemelos(); PonerRincon(); }));
            l.Add(new Interruptor("superior", "barra", "Barra superior", "Aplicación activa, música, estado y hora", true, delegate { return aj.BarraArriba; }, delegate { aj.BarraArriba = !aj.BarraArriba; aj.Guardar(); CambiarSuperior(); }));
            l.Add(new Interruptor("superior", "todas", "Barra en todas las pantallas", "Si no, solo en la principal", true, delegate { return aj.Todas; }, delegate { aj.Todas = !aj.Todas; aj.Guardar(); CambiarSuperior(); }));
            l.Add(new Interruptor("superior", "reloj", "Mostrar el reloj", "Hora, fecha y notificaciones", true, delegate { return aj.Reloj; }, delegate { aj.Reloj = !aj.Reloj; aj.Guardar(); ArmarEstado(); Hora(); Despertar(); Arribas(); }));
            // Cada icono de la barra se puede quitar y volver a poner.
            foreach (string[] q in new[] { new[] { "control", "Centro de control", "También se abre con Windows + A" }, new[] { "buscar", "Buscar", "También se abre con Windows + S" }, new[] { "volumen", "Volumen", "Icono en la barra" }, new[] { "red", "Red", "Icono de Wi-Fi o cable" }, new[] { "bateria", "Batería", "Icono en la barra" }, new[] { "flecha", "Programas en segundo plano", "La flecha con sus iconos" }, new[] { "modos", "Modos encendidos", "No molestar, luz nocturna, Portal…" }, new[] { "musica", "Música", "Lo que suena, en el centro" } })
            {
                string cual = q[0]; if (cual == "bateria" && !HayBateria) continue; l.Add(new Interruptor("superior", "icono-" + cual, q[1], q[2], true, delegate { return !aj.Oculta(cual); }, delegate { if (!aj.SinIcono.Remove(cual)) aj.SinIcono.Add(cual); aj.Guardar(); ArmarEstado(); Despertar(); Arribas(); }));
            }
            l.Add(new Interruptor("superior", "destellos", "Avisos cortos en el centro", "Al copiar algo o conectar unos auriculares", true, delegate { return aj.Destellos; }, delegate { aj.Destellos = !aj.Destellos; aj.Guardar(); }));
            l.Add(new Interruptor("superior", "letra", "Letra de las canciones", "Envía título y artista a lrclib.net para buscarla", false, delegate { return aj.Letra; }, delegate { aj.Letra = !aj.Letra; aj.Guardar(); musica.BuscarLetra(); }));
            l.Add(new Interruptor("dock", "gemelos", "Dock en todas las pantallas", "Si no, solo en la principal", false, delegate { return aj.Gemelos; }, delegate { aj.Gemelos = !aj.Gemelos; aj.Guardar(); ArmarGemelos(); }));
            l.Add(new Interruptor("dock", "completo", "De lado a lado", "El vidrio ocupa todo el ancho de la pantalla", false, delegate { return aj.Completo; }, delegate { aj.Completo = !aj.Completo; aj.Guardar(); Recolocar(); Entradas(); Reiniciar(); }));
            foreach (string[] q in new[] { new[] { "inicio", "Inicio en el dock", "También se abre con la tecla Windows" }, new[] { "buscar", "Buscar en el dock", "También está en la barra y con Windows + S" } })
            {
                string cual = q[0]; l.Add(new Interruptor("dock", "fijo-" + cual, q[1], q[2], true, delegate { return !aj.SinDock.Contains(cual); }, delegate { CambiarFijo(cual); }));
            }
            l.Add(new Interruptor("dock", "papelera", "Papelera en el dock", "Suelta archivos en ella para tirarlos", true, delegate { return aj.Papelera; }, delegate { aj.Papelera = !aj.Papelera; aj.Guardar(); PonerPapelera(); }));
            l.Add(new Interruptor("dock", "documentos", "Documentos recientes", "Con el botón derecho sobre cada aplicación", true, delegate { return aj.Documentos; }, delegate { aj.Documentos = !aj.Documentos; aj.Guardar(); }));
            l.Add(new Interruptor("ventanas", "bordes", "Ventanas a los lados", "Guía de vidrio al llevarlas a un borde", true, delegate { return aj.Bordes; }, delegate { PonerBordes(!aj.Bordes); aj.Guardar(); }));
            l.Add(new Interruptor("ventanas", "recorte", "Recortar y proyectar", "Impr Pant, Windows + Mayús + S y Windows + P", true, delegate { return aj.Recorte; }, delegate { aj.Recorte = !aj.Recorte; aj.Guardar(); }));
            l.Add(new Interruptor("ventanas", "panorama", "Todas las ventanas", "Windows + Tab las enseña a la vez, en vivo", true, delegate { return aj.Panorama; }, delegate { aj.Panorama = !aj.Panorama; aj.Guardar(); }));
            l.Add(new Interruptor("ventanas", "esquinas", "Esquinas activas", "Arriba: todas las ventanas a la izquierda, controles a la derecha", false, delegate { return aj.Esquinas; }, delegate { aj.Esquinas = !aj.Esquinas; aj.Guardar(); PonerEsquinas(); })); PonerEsquinas();
            l.Add(new Interruptor("ventanas", "rincon", "Esquina de escritorio", "Clic en la esquina de abajo a la derecha para verlo", true, delegate { return aj.Rincon; }, delegate { aj.Rincon = !aj.Rincon; aj.Guardar(); PonerRincon(); }));
            l.Add(new Interruptor("ventanas", "genio", "Animación al minimizar", "La ventana se encoge hasta su icono", true, delegate { return aj.Genio; }, delegate { PonerGenio(!aj.Genio); aj.Guardar(); }));
            l.Add(new Interruptor("ventanas", "apertura", "Animación al abrir", "La ventana sale de su icono y crece hasta su sitio", true, delegate { return aj.Apertura; }, delegate { PonerApertura(!aj.Apertura); aj.Guardar(); }));
            l.Add(new Interruptor("ventanas", "redondas", "Redondear todas las ventanas", "También las que Windows deja con esquinas cuadradas", true, delegate { return aj.Redondas; }, delegate { PonerRedondas(!aj.Redondas); aj.Guardar(); }));
            l.Add(new Interruptor("general", "inicio", "Iniciar con Windows", "Lo primero que se abre al entrar", false, delegate { return ConWindows; }, delegate { ConWindows = !ConWindows; }));
            l.Add(new Interruptor("general", "enviar", "Enviar por el Portal", "Clic derecho en un archivo > Mostrar más opciones", true, delegate { return aj.Enviar; }, delegate { aj.Enviar = !aj.Enviar; aj.Guardar(); MenuDeWindows(); }));
            l.Add(new Interruptor("general", "versiones", "Buscar versiones nuevas", "Pregunta a GitHub una vez al día", true, delegate { return aj.Versiones; }, delegate { aj.Versiones = !aj.Versiones; aj.Guardar(); }));
            l.Add(new Interruptor("general", "solas", "Instalarlas sin preguntar", "El dock se cierra y vuelve a abrirse solo", false, delegate { return aj.Solas; }, delegate { aj.Solas = !aj.Solas; aj.Guardar(); }));
            l.Add(new Interruptor("teclado", "teclawin", "Tecla Windows", "Abre tus aplicaciones", true, delegate { return aj.TeclaWin; }, delegate { aj.TeclaWin = !aj.TeclaWin; aj.Guardar(); }));
            l.Add(new Interruptor("teclado", "alttab", "Alt + Tab", "Cambia de ventana con vistas en vivo", true, delegate { return aj.AltTab; }, delegate { aj.AltTab = !aj.AltTab; aj.Guardar(); }));
            l.Add(new Interruptor("teclado", "altespacio", "Alt + Espacio", "Abre la búsqueda rápida", true, delegate { return aj.AltEspacio; }, delegate { aj.AltEspacio = !aj.AltEspacio; aj.Guardar(); }));
            l.Add(new Interruptor("teclado", "rapidos", "Windows + A, N y S", "Centro de control, calendario y búsqueda de vidrio", true, delegate { return aj.Rapidos; }, delegate { aj.Rapidos = !aj.Rapidos; aj.Guardar(); }));
            l.Add(new Interruptor("teclado", "portapapeles", "Historial del portapapeles", "Windows + V enseña lo que has copiado", true, delegate { return aj.Portapapeles; }, delegate { aj.Portapapeles = !aj.Portapapeles; aj.Guardar(); if (!Simulado) porta.Oir(aj.Portapapeles); }));
            l.Add(new Interruptor("teclado", "vistazo", "Vista rápida", "Espacio enseña el archivo elegido en el Explorador", true, delegate { return aj.Vistazo; }, delegate { aj.Vistazo = !aj.Vistazo; aj.Guardar(); }));
            l.Add(new Interruptor("avisos", "insignias", "Números en los iconos", "Avisos sin ver y progreso de las descargas", true, delegate { return aj.Insignias; }, delegate { aj.Insignias = !aj.Insignias; aj.Guardar(); Contar(); Despertar(); }));
            foreach (string[] w in new[] { new[] { "reloj", "Reloj", "De agujas, con el día" }, new[] { "calendario", "Calendario", "El mes entero; al pulsarlo se abre en grande" }, new[] { "tiempo", "Tiempo", "Por horas y por días, en la ciudad que elijas" }, new[] { "equipo", "Equipo", "Procesador, memoria, disco y red" }, new[] { "pendientes", "Pendientes", "Una lista para apuntar y tachar" }, new[] { "musica", "Música", "Solo cuando algo suena" } })
            { string id = w[0]; l.Add(new Interruptor("escritorio", "w-" + id, w[1], w[2], true, delegate { return aj.Escritorio.Contains(id); }, delegate { PonerWidget(id); })); }
            l.Add(new Interruptor("avisos", "citas", "Avisar de las citas", "Diez minutos antes, con un aviso de vidrio", true, delegate { return aj.Citas; }, delegate { aj.Citas = !aj.Citas; aj.Guardar(); }));
            l.Add(new Interruptor("avisos", "molestar", "No molestar", "Solo salen llamadas y alarmas", false, delegate { return aj.NoMolestar; }, CambiarMolestar));
            l.Add(new Interruptor("noche", "luznoche", "Luz nocturna", "Colores más cálidos en toda la pantalla", false, delegate { return aj.Noche; }, CambiarNoche));
            l.Add(new Interruptor("noche", "despierto", "Mantener despierto", "La pantalla no se apaga mientras el dock siga abierto", false, delegate { return despierto; }, CambiarDespierto));
            preferencias = new Preferencias(escala, aj, l, PonerVidrio, PonerTamano, delegate(int v) { aj.Opaco = v; TocarVidrio(); }, PonerAumento, PonerCalor);
            preferencias.Radio = PonerRadio; PonerGrandes(); preferencias.Vidrio = TocarVidrio; Estilo.Suave = animar; guarda.Interval = 400; guarda.Tick += delegate { guarda.Stop(); aj.Guardar(); }; tine.Interval = 15; tine.Tick += delegate { Tenir(); if (!Estilo.Cambiando && --quedan <= 0) tine.Stop(); }; preferencias.Tema = PonerTema; preferencias.Lengua = PonerIdioma; preferencias.Vias = actualiza; preferencias.Mira = delegate { if (actualiza.Nueva == null) BuscarVersion(true); else Actualizar(); }; preferencias.Bienvenida = AbrirBienvenida; PrepararSonidos(); SaludarSiEsNuevo(); preferencias.Ciudad = PedirCiudad; SystemEvents_Tema(); preferencias.Salir = Despedir; preferencias.Carpeta = delegate { Process.Start("explorer.exe", "\"" + AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\') + "\""); };
            encaja.Interval = 300; encaja.Tick += delegate { encaja.Stop(); aj.Guardar(); if (aj.Sustituir) BarraLuego(); Recolocar(); Entradas(); Despertar(); };
        }
        // Al arrastrar, el dock cambia al momento; guardar y recolocar las ventanas maximizadas espera a que se pare.
        readonly Timer encaja = new Timer();
        public string Medidas() { return "ajuste " + aj.Icono + ", iconos de " + (int)Icono + ", dock de " + (int)ancho + " en pantalla de " + monitor.Width + ", cabe " + (ancho <= monitor.Width); }
        // El vidrio pasa poco a poco a su nuevo aspecto en todas partes a la vez; se guarda cuando se deja de tocar.
        readonly Timer guarda = new Timer(), tine = new Timer(); int quedan; void Apuntar() { guarda.Stop(); guarda.Start(); } void TocarVidrio() { Apuntar(); quedan = 3; Tenir(); tine.Start(); }
        void PonerVidrio(string n) { if (n == aj.Estilo) return; aj.Estilo = n; TocarVidrio(); }
        void PonerTamano(int v) { if (v == aj.Icono) return; aj.Icono = v; textoDe = null; encaja.Stop(); encaja.Start(); Disponer(); Entradas(); Despertar(); if (HojaAbierta) hoja.Despertar(); }
        void PonerAumento(int v) { if (v == aj.Aumento) return; aj.Aumento = v; encaja.Stop(); encaja.Start(); Disponer(); Despertar(); if (HojaAbierta) hoja.Despertar(); }
        public Preferencias PreferenciasDe { get { return preferencias; } }
        public void AbrirAjustes() { MirarInicio(); Flotar(preferencias); }
        public void AbrirBuscar() { CerrarPanel(); hoja.Abrir(busca, monitor.X + monitor.Width / 2, monitor.Y + monitor.Height * .22, monitor, true); }

        // 1 y -1 avanzan, 2 y -2 cambian de fila, 3 elige y 4 cancela.
        void Tabular(int q)
        {
            if (q == 3 || q == 4) { if (enTab) Terminar(q == 3 ? cambioV.Elegida : IntPtr.Zero); return; }
            if (!enTab)
            {
                if (Math.Abs(q) != 1) return; List<IntPtr> l = Win.VentanasDeApps(); IntPtr f = Win.GetForegroundWindow(); bool dentro = l.Remove(f); if (dentro) l.Insert(0, f); if (l.Count == 0) { TeclaWin.DejarTab(); return; }
                enTab = true; if (HojaAbierta) hoja.Cerrar(); cambioV.Preparar(l, q < 0 ? l.Count - 1 : dentro && l.Count > 1 ? 1 : 0); espera.Start(); vigila.Start(); return;
            }
            cambioV.Mover(q == 2 ? cambioV.PorFila : q == -2 ? -cambioV.PorFila : q);
        }
        void Terminar(IntPtr h) { enTab = false; espera.Stop(); vigila.Stop(); if (HojaAbierta && hoja.Actual == cambioV) hoja.Cerrar(); if (h != IntPtr.Zero) Win.Activar(h); }
    }

    // Pruebas de estas piezas. Las imagenes se guardan solo en la carpeta indicada.
    static partial class Programa
    {
        static void Pantalla(string f, Rectangle z) { using (Bitmap b = new Bitmap(z.Width, z.Height)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(z.Location, Point.Empty, z.Size); b.Save(f); } }
        // El guion que la llama envia antes un aviso titulado "Prueba Vitral". Solo se borra ese.
        static void PruebaAvisos(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Avisos v = d.AvisosDe; v.Solo = "Prueba Vitral"; int total = 0; Action<string> clic = delegate(string id) { Hoja h = d.HojaDe; h.Mover(h.Sitio(id)); h.Pulsar(); h.Levantar(MouseButtons.Left); };
            en(9000, delegate { total = v.Total; log.AppendLine("Permiso " + v.Permitido + ", de prueba " + v.DePrueba + ", nuevas al menos una " + (v.Nuevas > 0) + ", fallo <" + v.Fallo + ">"); d.SuperiorDe.Cuadro(Path.Combine(dir, "barra.png")); d.SuperiorDe.Clic("hora"); });
            en(1300, delegate { d.HojaDe.Cuadro(Path.Combine(dir, "avisos.png")); log.AppendLine("Panel abierto " + d.HojaDe.Abierta + ", con teclado " + d.HojaDe.TieneFoco + ", nuevas " + v.Nuevas + ", mes " + v.Mes); clic("mas"); });
            en(700, delegate { log.AppendLine("Siguiente mes " + v.Mes); d.HojaDe.Cuadro(Path.Combine(dir, "mes.png")); clic("hoy"); });
            en(700, delegate { log.AppendLine("Hoy " + v.Mes); int n = v.DePrueba; List<string> ids = d.HojaDe.Botones("aviso"); if (ids.Count > 0) { d.HojaDe.Mover(d.HojaDe.Sitio(ids[0])); d.HojaDe.Cuadro(null); d.HojaDe.Cuadro(Path.Combine(dir, "equis.png")); clic("x" + ids[0].Substring(5)); } });
            en(6500, delegate { log.AppendLine("Tras quitarla: de prueba " + v.DePrueba + ", las demas intactas " + (v.Total >= total - 1)); d.HojaDe.Cuadro(Path.Combine(dir, "vacio.png")); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
        static void PruebaTeclas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Action<byte, bool> t = TeclaWin.Simular1; Action tab = delegate { t(9, true); t(9, false); }; IntPtr mapa = IntPtr.Zero, otra = IntPtr.Zero, quiere = IntPtr.Zero; Process propio = null;
            Func<string> quien = delegate { IntPtr f = Win.GetForegroundWindow(); return f == mapa ? "mapa" : f == otra ? "la anterior" : Win.Clase(f); };
            en(6000, delegate { otra = Win.GetForegroundWindow(); propio = Process.Start("charmap.exe"); });
            en(2200, delegate { propio.Refresh(); mapa = propio.MainWindowHandle; if (mapa == IntPtr.Zero) throw new InvalidOperationException("El mapa no se abrió"); Win.AlFrente(mapa); });
            en(500, delegate { log.AppendLine("Al frente el mapa: " + (Win.GetForegroundWindow() == mapa)); t(0xA4, true); tab(); });
            en(1000, delegate { Cambio c = d.CambioDe; log.AppendLine("Alt+Tab: panel " + (d.HojaDe.Actual == c && d.HojaDe.Abierta) + ", ventanas " + c.Cuantas + ", en vivo " + c.EnVivo + ", marcada la anterior " + (c.Elegida == otra) + ", sin robar el teclado " + !d.HojaDe.TieneFoco); d.HojaDe.Cuadro(Path.Combine(dir, "tab.png")); Pantalla(Path.Combine(dir, "vivas.png"), d.HojaDe.ZonaDe); t(0xA4, false); });
            en(900, delegate { log.AppendLine("Al soltar: " + quien() + ", panel abierto " + d.HojaDe.Abierta); t(0xA4, true); tab(); t(0xA4, false); });
            en(900, delegate { log.AppendLine("Toque rapido: " + quien() + "; elegida " + (d.CambioDe.Elegida == mapa ? "mapa" : d.CambioDe.Elegida == otra ? "la anterior" : "otra") + ", orden del mapa " + Win.VentanasDeApps().IndexOf(mapa) + ", de la anterior " + Win.VentanasDeApps().IndexOf(otra)); t(0xA4, true); tab(); });
            en(500, delegate { t(0x1B, true); t(0x1B, false); t(0xA4, false); });
            en(700, delegate { log.AppendLine("Esc: " + quien() + ", panel abierto " + d.HojaDe.Abierta); t(0xA4, true); t(0x20, true); t(0x20, false); t(0xA4, false); });
            en(900, delegate { log.AppendLine("Alt+Espacio: panel " + (d.HojaDe.Actual == d.BuscaDe && d.HojaDe.Abierta) + ", con teclado " + d.HojaDe.TieneFoco); if (d.HojaDe.TieneFoco) TeclaWin.Simular(0x4D); });
            en(400, delegate { log.AppendLine("Escribir M: resultados " + (d.BuscaDe.Filas > 0)); foreach (char c in "\bmapa de") d.BuscaDe.Letra(c); });
            en(900, delegate { d.HojaDe.Cuadro(Path.Combine(dir, "busca.png")); log.AppendLine("Buscar <mapa de>: " + d.BuscaDe.Primera + "; fallo <" + d.BuscaDe.Fallo + ">"); for (int i = 0; i < 8; i++) d.BuscaDe.Letra('\b'); foreach (char c in "12*(3+4,5)") d.BuscaDe.Letra(c); });
            en(700, delegate { log.AppendLine("Cuenta 12*(3+4,5): " + d.BuscaDe.Primera); d.HojaDe.Cuadro(Path.Combine(dir, "cuenta.png")); for (int i = 0; i < 12; i++) d.BuscaDe.Letra('\b'); foreach (char c in "in") d.BuscaDe.Letra(c); });
            en(1500, delegate { log.AppendLine("Archivos con <in>: " + d.BuscaDe.Archivos + " en " + d.BuscaDe.Ms + " ms, fallo <" + d.BuscaDe.Fallo + ">"); d.HojaDe.Cerrar(); });
            en(600, delegate { propio.CloseMainWindow(); log.AppendLine("Alt suelto: " + !TeclaWin.AltPulsado); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
        // Prueba los ajustes de la copia y una segunda barra, simulada en la mitad de esta pantalla.
        static void PruebaAjustes(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Action<string> clic = delegate(string id) { Hoja h = d.HojaDe; d.PreferenciasDe.Ir(id); h.Cuadro(null); h.Mover(h.Sitio(id)); h.Pulsar(); h.Levantar(MouseButtons.Left); }; Ajustes a_ = d.AjustesDe; string ini = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ajustes.ini"); Func<string, bool> guarda = delegate(string s) { return File.ReadAllText(ini).Contains(s); }; Action<double> arrastra = delegate(double q) { Hoja h = d.HojaDe; d.PreferenciasDe.Ir("tamano"); h.Cuadro(null); Point p = h.Sitio("tamano"); h.Mover(p); h.Pulsar(); h.Mover(new Point((int)Math.Round(p.X + (q - .5) * Preferencias.Carril * h.E), p.Y)); h.Levantar(MouseButtons.Left); };
            en(5000, delegate { d.AbrirAjustes(); });
            en(1200, delegate { d.HojaDe.Cuadro(Path.Combine(dir, "ajustes.png")); log.AppendLine("Panel abierto " + d.HojaDe.Abierta); foreach (string s in new[] { "alttab", "reloj", "teclawin", "tamano", "vidrio-Ahumado" }) { clic(s); d.HojaDe.Cuadro(null); } });
            en(900, delegate { d.HojaDe.Cuadro(Path.Combine(dir, "cambiado.png")); d.Cuadro(Path.Combine(dir, "dock.png")); log.AppendLine("Cambiados y guardados: " + (!a_.AltTab && !a_.Reloj && !a_.TeclaWin && guarda("alttab=no") && guarda("reloj=no") && guarda("teclawin=no") && guarda("icono=64") && guarda("estilo=Ahumado"))); foreach (string s in new[] { "alttab", "reloj", "teclawin", "vidrio-Cristal" }) { clic(s); d.HojaDe.Cuadro(null); } arrastra(0); });
            en(900, delegate { log.AppendLine("Minimo: " + d.Medidas()); d.Cuadro(Path.Combine(dir, "minimo.png")); arrastra(1); });
            en(900, delegate { log.AppendLine("Maximo: " + d.Medidas() + ", area hasta " + Barra.Area().B); d.Cuadro(Path.Combine(dir, "maximo.png")); d.HojaDe.Cuadro(Path.Combine(dir, "tamano.png")); arrastra(.3125); });
            foreach (string s in new[] { "aspecto", "vidrio", "dock", "superior", "escritorio", "avisos", "ventanas", "teclado", "noche", "general" }) { string q = s; en(150, delegate { d.PreferenciasDe.Ir(q); d.HojaDe.Mover(new Point(-9999, -9999)); }); en(700, delegate { d.HojaDe.Cuadro(Path.Combine(dir, "sec-" + q + ".png")); }); }
            en(100, delegate { clic("aumento"); d.HojaDe.Cuadro(null); }); en(700, delegate { log.AppendLine("Aumento a la mitad: " + a_.Aumento + ", guardado " + guarda("aumento=" + a_.Aumento)); clic("restablecer"); d.HojaDe.Cuadro(null); });
            en(300, delegate { log.AppendLine("Restablecer, primer clic: aumento " + a_.Aumento); clic("restablecer"); });
            en(900, delegate { log.AppendLine("Segundo clic: aumento " + a_.Aumento + ", tamano " + a_.Icono + ", vidrio " + a_.Estilo + ", ancladas " + a_.Ancladas.Count); });
            en(900, delegate { log.AppendLine("De vuelta: " + d.Medidas() + ", area hasta " + Barra.Area().B); clic("ocultar"); d.HojaDe.Cuadro(null); });
            en(700, delegate { log.AppendLine("Ocultar: dock escondido " + d.Escondido); clic("ocultar"); d.HojaDe.Cuadro(null); clic("barra"); });
            en(900, delegate { log.AppendLine("Sin barra superior: visible " + d.SuperiorDe.Visible + ", area desde " + Barra.Area().T + ", " + d.Estados()); clic("barra"); });
            en(900, delegate { log.AppendLine("Con barra superior: visible " + d.SuperiorDe.Visible + ", area desde " + Barra.Area().T); clic("sustituir"); });
            en(900, delegate { log.AppendLine("Sin sustituir: " + d.Barras()); clic("sustituir"); });
            en(900, delegate { log.AppendLine("Sustituyendo: " + d.Barras()); clic("cerrar"); Rectangle m = Screen.PrimaryScreen.Bounds; d.Otra(new Rectangle(m.X, m.Y + 400, m.Width, m.Height - 400), m, false); });
            en(1500, delegate { Superior s = d.OtrasDe[0]; s.Cuadro(Path.Combine(dir, "segunda.png")); log.AppendLine("Segunda barra: visible " + s.Visible + ", dibujada " + (s.Cuadros > 1)); s.Clic("control"); });
            en(1200, delegate { log.AppendLine("Su panel: abierto " + d.HojaDe.Abierta + ", nace en su pantalla " + (d.HojaDe.ZonaDe.Y > 380)); d.HojaDe.Cerrar(); d.OtrasDe[0].Quitar(); d.OtrasDe.Clear(); });
            en(600, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}