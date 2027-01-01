using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle(DockPropio.Programa.Nombre)]
[assembly: System.Reflection.AssemblyProduct(DockPropio.Programa.Nombre)]
[assembly: System.Reflection.AssemblyDescription("Dock de vidrio gratuito para Windows")]
[assembly: System.Reflection.AssemblyCompany(DockPropio.Programa.Firma)]
[assembly: System.Reflection.AssemblyCopyright("Creado por " + DockPropio.Programa.Firma + ". Licencia MIT.")]
[assembly: System.Reflection.AssemblyVersion("0.27.1.0")]

namespace DockPropio
{
    // Ventana donde se dibuja. No recibe clics: de eso se ocupa Entrada.
    sealed class Lienzo : Form
    {
        public Lienzo() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Text = Programa.Nombre; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        { get { CreateParams p = base.CreateParams; p.Style = unchecked((int)0x80000000); p.ExStyle = 0x200000 | 0x80000 | 0x20 | 0x8 | 0x80 | 0x08000000; return p; } }
        protected override void OnPaintBackground(PaintEventArgs e) { }
    }

    sealed class Entrada : Form
    {
        public Entrada() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; MinimumSize = new Size(1, 1); Opacity = 0.01; AllowDrop = true; Text = Programa.Nombre; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8 | 0x80 | 0x08000000; return p; } }
        public Action<IntPtr> AlParpadear; public Action AlRenacer; uint avisos, renace;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
        public void Escuchar() { avisos = RegisterWindowMessage("SHELLHOOK"); renace = RegisterWindowMessage("TaskbarCreated"); RegisterShellHookWindow(Handle); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }
            if (avisos != 0 && m.Msg == avisos && ((long)m.WParam & 0xffff) == 0x8006) AlParpadear(m.LParam);
            if (renace != 0 && m.Msg == renace) AlRenacer(); // El Explorador se reinicio y volvio a crear la barra.
            base.WndProc(ref m);
        }
    }

    // Como el reloj de Windows Forms, pero al pararse no destruye su ventana ni crea otra al arrancar: eso costaba mas que lo que hacia.
    sealed class Pulso : NativeWindow
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, int ms, IntPtr f); [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool KillTimer(IntPtr h, IntPtr id);
        int ms = 100; public event EventHandler Tick; public bool Enabled { get; private set; }
        public int Interval { get { return ms; } set { ms = value; if (Enabled) Start(); } }
        public void Start() { if (Handle == IntPtr.Zero) { CreateParams c = new CreateParams(); c.Parent = (IntPtr)(-3); CreateHandle(c); } Enabled = SetTimer(Handle, (IntPtr)1, ms, IntPtr.Zero) != IntPtr.Zero; }
        public void Stop() { if (Enabled) KillTimer(Handle, (IntPtr)1); Enabled = false; }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x113) { if (Enabled && Tick != null) Tick(this, EventArgs.Empty); return; } base.WndProc(ref m); }
    }

    sealed partial class Dock
    {
        readonly Lienzo lienzo = new Lienzo(); readonly Entrada entrada = new Entrada();
        readonly Grafico g; readonly Ajustes aj; readonly List<App> apps = new List<App>();
        readonly Pulso refresco = new Pulso(); readonly System.Windows.Forms.Timer lento = new System.Windows.Forms.Timer();
        readonly Muelle encima = new Muelle(0, 230, 31), oculto = new Muelle(0, 170, 27), bultoX = new Muelle(0, 420, 41), etiqueta = new Muelle(0, 260, 33);
        readonly List<IntPtr> ganchos = new List<IntPtr>(); readonly Win.EventoProc alEvento;
        readonly Stopwatch cronometro = Stopwatch.StartNew(); readonly bool animar; readonly int dpi;
        Captura captura; Rectangle zona, monitor; Textura texto; App textoDe; int textoW, textoH; string aviso;
        readonly Ritmo compas = new Ritmo(); double antes, px, escala, total, izquierda; bool sobre, activo, completa, menuAbierto, encolado; int pendiente;
        App pulsada, arrastrada; Point inicio, raton; IntPtr ultima, previa;
        ContextMenuStrip menu;
        readonly Muelle cuerpo = new Muelle(0, 190, 28); double nacer; bool nacido, cerrando; const double Caida = .42;
        readonly System.Windows.Forms.Timer minuto = new System.Windows.Forms.Timer(); Textura hora, fecha; int horaW, horaH, fechaW, fechaH; double relojW;
        double ondaX, ondaR, ondaF;
        public int Cuadros; public Action AlMedir; public List<App> Iconos { get { return apps; } } public int ZonaX { get { return zona.X; } } public RectangleF Etiqueta; public string EtiquetaDe { get { return textoDe == null ? "" : textoDe.Nombre; } }

        // Con muchas aplicaciones los iconos encogen lo justo para que el dock quepa en la pantalla.
        double Icono { get { return Math.Max(20 * escala, Math.Min(aj.Icono * escala, (monitor.Width - estadoW - 110 * escala) / (Math.Max(apps.Count, 3) + 1.3) - 9 * escala)); } }
        double Celda { get { return Icono + 9 * escala; } }
        double AltoDock { get { return Icono + 26 * escala; } }
        double Base; double Lupa { get { return 1 + aj.Aumento / 100.0; } }

        public Dock(string dir, bool prueba)
        {
            Simulado = prueba; if (prueba && Environment.GetEnvironmentVariable("VITRAL_DEVERDAD") != "si") FingirWindows(WindowsClaro);
            aj = new Ajustes(dir); Idioma.Poner(aj.Idioma); Placa.Activa = aj.Uniformes; Grafico.Claro = TocaClaro; dpi = Win.GetDpiForSystem(); escala = dpi / 96.0;
            Memoria.Hito("ajustes leidos"); int an; animar = !Win.SystemParametersInfo(0x1042, 0, out an, 0) || an != 0;
            foreach (string s in aj.Ancladas.ToArray())
            {
                if (s.StartsWith(Cajon.Marca)) { App k = LeerCarpeta(s); if (k == null) aj.Ancladas.Remove(s); else apps.Add(k); continue; }
                if (s.StartsWith(Hueco.Marca)) { App k = LeerGrupo(s); if (k == null) aj.Ancladas.Remove(s); else apps.Add(k); continue; }
                string ruta = aj.RutaDe(s);
                if (!ruta.StartsWith("shell:") && !File.Exists(ruta)) { aj.Ancladas.Remove(s); continue; }
                apps.Add(Anclada(ruta));
            }
            Memoria.Hito("anclas"); AdelantarIconos(); Memoria.Hito("iconos pedidos"); monitor = Screen.PrimaryScreen.Bounds; Colocar();
            lienzo.Bounds = zona; IntPtr h = lienzo.Handle;
            Win.SetLayeredWindowAttributes(h, 0, 255, 2);
            if (!prueba) Win.SetWindowDisplayAffinity(minis.Handle, 0x11);
            Win.SetLayeredWindowAttributes(minis.Handle, 0, 255, 2); minis.Bounds = zona;
            Win.SetWindowDisplayAffinity(h, 0x11); Win.SetWindowDisplayAffinity(entrada.Handle, 0x11);
            Memoria.Hito("antes de la tarjeta"); g = new Grafico(h, zona.Width, zona.Height, null); temprana = System.Threading.Tasks.Task.Run(delegate { try { return Mira(); } catch (Exception x) { Firme.Apuntar(x); return null; } }); Memoria.Hito("tarjeta y dock " + zona.Width + "x" + zona.Height);
            foreach (App a in apps) PonerIcono(a);
            equis = Escribir("×", 15, 100, out equisW, out equisH); Hora();
            Memoria.Hito("iconos"); Raton(); PrepararBarra(); Memoria.Hito("barra"); Sustituir(); Recolocar(); Memoria.Hito("sustituir");
            alEvento = Evento;
            foreach (uint[] r in new[] { new uint[] { 3, 3 }, new uint[] { 0x16, 0x17 }, new uint[] { 0x0A, 0x0B }, new uint[] { 0x8001, 0x8003 }, new uint[] { 0x8017, 0x8018 } })
                ganchos.Add(Win.SetWinEventHook(r[0], r[1], IntPtr.Zero, alEvento, 0, 0, 2));
            refresco.Interval = 180; refresco.Tick += delegate { if (panorama != null && panorama.Activa && !panorama.Abierta && panorama.Cuantas > 0) return; refresco.Stop(); DeVerdad(); }; // Mientras las ventanas vuelven a su sitio, espera.
            lento.Interval = 450; lento.Tick += delegate { lento.Stop(); Plegar(); };
            abre.Interval = 380; abre.Tick += delegate { abre.Stop(); if (ultimaSenalada != null && ultimaSenalada.Ventanas.Count > 0) Abrir(ultimaSenalada); };
            minuto.Tick += delegate { Hora(); Despertar(); };
SystemEvents.DisplaySettingsChanged += delegate { Ritmo.Olvidar(); monitor = Screen.PrimaryScreen.Bounds; if (aj.Sustituir) Reservar(); if (ConBarra) { Barra.Arriba.Olvidar(); CambiarSuperior(); } Recolocar(); AcomodarWidgets(); Reiniciar(); ArmarGemelos(); };
            Application.Idle += delegate { Girar(); };
            lienzo.Show(); minis.Show(); entrada.Show(); Memoria.Hito("a la vista");
            ultima = Win.GetForegroundWindow(); Refrescar(); Despertar(); SoltarAdelanto(); Memoria.Hito("ventanas leidas"); PrepararHojas(dir); Memoria.Hito("paneles"); armado = true; Reiniciar(); if (temprana != null) { Captura sobra = temprana.Result; temprana = null; if (sobra != null) sobra.Fuera(); } Memoria.Hito("captura"); Despertar(); if (!Simulado) Vigilante();
        }

        // ---------- Aplicaciones ----------
        App Anclada(string ruta)
        {
            App a = new App(); a.Ruta = ruta; a.Anclada = true;
            if (ruta.StartsWith("shell:")) { a.Aumid = ruta.Substring(ruta.IndexOf('\\') + 1); a.Nombre = Win.NombreDe(ruta) ?? a.Aumid; int i = a.Nombre == a.Aumid ? a.Nombre.IndexOf('_') : -1; if (i > 0) a.Nombre = a.Nombre.Substring(a.Nombre.IndexOf('.') + 1, i - a.Nombre.IndexOf('.') - 1); }
            else { a.Nombre = Path.GetFileNameWithoutExtension(ruta); a.Exe = Win.Apunta(ruta, out a.Aumid); }
            if (a.Exe == "" && ruta.StartsWith("shell:") && a.Aumid.IndexOf('!') < 0) a.Exe = Win.Programa(a.Aumid);
            if (a.Exe == "" && a.Aumid == "Microsoft.Windows.Explorer") a.Exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            return a;
        }
        void PonerIcono(App a)
        {
            Grafico.Soltar(ref a.Icono); if (a.Dentro != null) { PonerPlaca(a); foreach (App q in a.Dentro) PonerIcono(q); return; }
            if (a.Grupo != null) { using (Bitmap p = DibujarGrupo(a)) { a.Icono = g.DesdeImagen(p); a.Tono = Placa.Tono(p); } return; }
            using (Bitmap p = Tomar(a)) { a.Icono = g.DesdeImagen(p); a.Tono = Placa.Tono(p); }
        }
        // El icono y el nombre de una aplicacion nueva se leen del disco aparte: hacerlo aqui detenia el dibujo justo al abrirla.
        sealed class Listo { public Bitmap Icono; public string Nombre = ""; public bool Ya; } readonly Dictionary<string, Listo> listos = new Dictionary<string, Listo>(StringComparer.OrdinalIgnoreCase);
        static string Describe(string exe) { try { return FileVersionInfo.GetVersionInfo(exe).FileDescription; } catch (Exception) { return ""; } }
        bool Preparado(App a, bool tienda)
        {
            Listo l; if (listos.TryGetValue(a.Ruta, out l)) return l.Ya; l = new Listo(); listos[a.Ruta] = l; App q = new App(); q.Ruta = a.Ruta; q.Exe = a.Exe;
            Firme.Aparte(delegate
            {
                Bitmap b = null; string n = ""; try { b = Dibujar(q); if (!tienda) n = Describe(q.Exe); } catch (Exception x) { Firme.Apuntar(x); }
                try { entrada.BeginInvoke((Action)delegate { l.Icono = b; l.Nombre = n; l.Ya = true; if (!cerrando) Refrescar(); }); } catch (InvalidOperationException) { if (b != null) b.Dispose(); }
            }); return false;
        }
        // Al nacer se leen todos a la vez mientras se prepara lo demas.
        readonly Dictionary<string, System.Threading.Tasks.Task<Listo>> adelanto = new Dictionary<string, System.Threading.Tasks.Task<Listo>>(StringComparer.OrdinalIgnoreCase);
        void Adelanta(string ruta, string exe, bool nombre)
        {
            if (string.IsNullOrEmpty(ruta) || adelanto.ContainsKey(ruta)) return; App q = new App(); q.Ruta = ruta; q.Exe = exe;
            adelanto[ruta] = System.Threading.Tasks.Task.Run(delegate { Listo l = new Listo(); try { l.Icono = Dibujar(q); if (nombre) l.Nombre = Describe(exe); } catch (Exception x) { Firme.Apuntar(x); } return l; });
        }
        void AdelantarIconos()
        {
            foreach (App a in apps) { if (a.Dentro != null) foreach (App q in a.Dentro) Adelanta(q.Ruta, q.Exe, false); else if (a.Grupo == null && a.Accion == null) Adelanta(a.Ruta, a.Exe, false); }
            foreach (IntPtr h in Win.VentanasDeApps()) { string exe = Win.Exe(h), id = Win.Aumid(h); bool tienda = exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase); if (exe == "" || apps.Exists(delegate(App a) { return Coincide(a, exe, id); })) continue; if (tienda && id != "") Adelanta(@"shell:AppsFolder\" + id, exe, false); else Adelanta(exe, exe, true); }
        }
        void SoltarAdelanto() { foreach (System.Threading.Tasks.Task<Listo> t in adelanto.Values) t.ContinueWith(delegate(System.Threading.Tasks.Task<Listo> q) { if (q.Result.Icono != null) q.Result.Icono.Dispose(); }); adelanto.Clear(); }
        Bitmap Tomar(App a) { Listo l; Bitmap b = null; System.Threading.Tasks.Task<Listo> t; if (adelanto.TryGetValue(a.Ruta, out t)) { adelanto.Remove(a.Ruta); b = t.Result.Icono; if (b != null) return b; } if (listos.TryGetValue(a.Ruta, out l) && l.Ya) { b = l.Icono; listos.Remove(a.Ruta); } return b ?? Dibujar(a); }
        static Bitmap Dibujar(App a) { using (Bitmap b = Win.Icono(a.Ruta) ?? (a.Exe != "" ? Win.Icono(a.Exe) : null) ?? SystemIcons.Application.ToBitmap()) return Placa.Hacer(b); }
        static bool Igual(string a, string b) { return a != "" && string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        static bool Coincide(App a, string exe, string id)
        {
            if (Igual(a.Aumid, id)) return true;
            bool web = id.IndexOf("_crx_", StringComparison.OrdinalIgnoreCase) >= 0 || a.Aumid.IndexOf("_crx_", StringComparison.OrdinalIgnoreCase) >= 0;
            return !web && Igual(a.Exe, exe) && !exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
        }
        // Los demas programas crean y cierran cosas sin parar, casi siempre diminutas. Se vuelve a mirar todo solo si pudo cambiar algo, o cada cinco segundos; y solo se dibuja si ha cambiado.
        bool aFondo = true; DateTime leido, pintado; string huella = "";
        bool Tiene(IntPtr h) { foreach (App a in apps) if (a.Ventanas.Contains(h)) return true; return false; }
        string Huella()
        {
            StringBuilder b = new StringBuilder(); IntPtr f = Win.GetForegroundWindow(); b.Append(f).Append(Win.Titulo(f)).Append(completa).Append(Screen.PrimaryScreen.WorkingArea);
            foreach (App a in apps) { b.Append('|').Append(a.Nombre).Append(a.Saliendo ? 's' : '-').Append(a.Abierta ? 'a' : '-').Append(a.Aviso ? 'v' : '-').Append(a.Anclada ? 'n' : '-'); foreach (IntPtr h in a.Ventanas) b.Append(h).Append(Win.IsIconic(h) ? 'm' : ' '); } return b.ToString();
        }
        void DeVerdad()
        {
            if (!aFondo && (DateTime.UtcNow - leido).TotalSeconds < 5) { Completa(); if (Huella() == huella) { Contar(); return; } } Refrescar(false);
        }
        void Refrescar() { Refrescar(true); }
        void Refrescar(bool pinta)
        {
            aFondo = false; leido = DateTime.UtcNow; IntPtr frente = Win.GetForegroundWindow(); foreach (App a in apps) { if (a.Ventanas.Contains(frente)) a.Aviso = false; a.Ventanas.Clear(); }
            foreach (IntPtr h in Win.VentanasDeApps())
            {
                string exe = Win.Exe(h), id = Win.Aumid(h); App suya = null;
                foreach (App a in apps) if (!a.Saliendo && Coincide(a, exe, id)) { suya = a; break; }
                if (suya == null)
                {
                    if (exe == "") continue;
                    bool tienda = exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
                    suya = new App(); suya.Exe = exe; suya.Aumid = id; suya.Ruta = tienda && id != "" ? @"shell:AppsFolder\" + id : exe;
                    if (vistas_ && !Preparado(suya, tienda)) continue;
                    string n = "";
                    Listo yaEsta; System.Threading.Tasks.Task<Listo> pronto; if (adelanto.TryGetValue(suya.Ruta, out pronto)) n = pronto.Result.Nombre; else if (listos.TryGetValue(suya.Ruta, out yaEsta)) n = yaEsta.Nombre; else if (!tienda) n = Describe(exe);
                    suya.Nombre = tienda ? Win.Titulo(h) : string.IsNullOrWhiteSpace(n) ? Path.GetFileNameWithoutExtension(exe) : n.Trim();
                    PonerIcono(suya); apps.Add(suya); if (esperando != null && esperando.Ventanas.Count == 0) { suya.Movida = esperando.Movida; esperando.Lanzada = DateTime.MinValue; esperando = null; } // La que esperaba se presenta con otro nombre: es esta.
                }
                suya.Ventanas.Add(h); Anotar(h); Redondear(h);
            }
            foreach (App a in apps) { bool hay = a.Ventanas.Count > 0; if (!a.Anclada && !hay && a != papelera && (DateTime.UtcNow - a.Lanzada).TotalSeconds > Aguarda) a.Saliendo = true; if (hay && !a.Abierta && vistas_ && (DateTime.UtcNow - a.Movida).TotalSeconds > 20) Impulso(a); a.Abierta = hay; if (hay) { a.Lanzada = DateTime.MinValue; if (a == esperando) esperando = null; } } vistas_ = true; // La que se abre por otro camino, como un doble clic en el escritorio, rebota tambien.
            PapeleraAlFinal(); Vigilar(); Completa(); string ahora = Huella(); if (!pinta && ahora == huella && (leido - pintado).TotalSeconds < 20) { Contar(); return; }
            huella = ahora; pintado = leido; Recolocar(); Despertar(); DespertarGemelos(); Arribas(); Contar();
        }
        void Evento(IntPtr gancho, uint ev, IntPtr h, int obj, int hijo, uint hilo, uint ms)
        {
            if (ev == 0x16 && obj == 0) Encoger(h, ms); else if (ev == 0x17 && obj == 0 && genio != null) genio.Volvio(h); else if (ev == 0x0B && obj == 0) Anotar(h);
            if (ev == 0x0A || ev == 0x0B) { if (obj == 0) Arrastre(ev == 0x0A, h); return; }
            if (ev == 0x8002 && obj == 0 && aj.Sustituir && !asomada && h == Barra.Ventana) { Barra.Ver(false); return; } if (ev == 0x8002 && obj == 0 && !Barra.Otras_ && Win.Clase(h) == "Shell_SecondaryTrayWnd") { Barra.VerOtras(false); return; }
            if (obj == 0 && hijo == 0 && (ev == 0x8017 || ev == 0x8018 || ev == 0x8002) && Emergente(ev, h)) return;
            if (ev == 3)
            {
                uint pid; Win.GetWindowThreadProcessId(h, out pid);
                if (pid != Barra.Yo) { previa = ultima = h; Anotar(h); Completa(); Despertar(); DespertarGemelos(); Arribas(); Contar(); }
            }
            else if (obj != 0 || hijo != 0 || (ev >= 0x8000 && ev != 0x8001 && Win.GetAncestor(h, 2) != h)) return;
            if (ev != 0x8001 && ev != 0x8003 && ev != 0x8018 || Tiene(h)) aFondo = true; if (!refresco.Enabled) refresco.Start();
        }
        // Con un juego o video a pantalla completa, el dock se quita y deja de capturar.
        void Completa() { Completa(Win.GetForegroundWindow()); }
        void Completa(IntPtr f)
        {
            if (lamina != null || (panorama != null && (panorama.Abierta || f == panorama.Entrada.Handle))) return; string k = Win.Clase(f); bool c = Cubre(f, k, monitor);
            if (c != completa) { completa = c; Mostrar(); }
            foreach (Superior s in otras) s.Mostrar(ConBarra && !cerrando && !Cubre(f, k, s.Monitor), s.Monitor); CompletaGemelos(f, k);
        }
        public static bool Cubre(IntPtr f, string k, Rectangle m)
        {
            Win.RECT r; return f != IntPtr.Zero && k != "Progman" && k != "WorkerW" && !k.StartsWith("Windows.UI") && Win.GetWindowRect(f, out r)
                && r.L <= m.Left && r.T <= m.Top && r.R >= m.Right && r.B >= m.Bottom && !Win.IsIconic(f) && ((long)Win.GetWindowLongPtr(f, -16) & 0xC00000) != 0xC00000;
        }

        // ---------- Posicion y captura ----------
        void Colocar()
        {
            Screen s = Screen.PrimaryScreen; monitor = s.Bounds; Base = (aj.Sustituir || soltando ? monitor.Bottom : s.WorkingArea.Bottom) - 10 * escala;
            int n = Math.Max(apps.Count, 3);
            double mayor = Ajustes.Mayor * escala, celda = Math.Min(mayor + 9 * escala, (monitor.Width - 110 * escala) / (n + 1.3)); int w = Math.Min(monitor.Width, (int)((n + 1) * celda + 4.2 * celda + 420 * escala)) & ~1; w = Math.Min(monitor.Width, Math.Max(w, (int)(900 * escala))); int paso = (int)(480 * escala) & ~1; w = Math.Min(monitor.Width, (w + paso - 1) / paso * paso); if (aj.Completo) w = monitor.Width; // Con sitio de sobra, una aplicacion mas no obliga a rehacer el lienzo a media animacion.
            int alto = (int)(mayor + 26 * escala + mayor * Ajustes.MasAumento / 100.0 + 245 * escala) & ~1; // Con sitio para el mayor tamano y aumento: moverlos en Ajustes no rehace el lienzo, que era un parpadeo.
            int abajo = Math.Min(monitor.Bottom, (int)(Base + 26 * escala));
            zona = new Rectangle(monitor.Left + (monitor.Width - w) / 2, abajo - alto, w, alto);
        }
        void Recolocar()
        {
            Rectangle v = zona; Colocar();
            if (v == zona) return;
            // El lienzo se ha movido: lo que se mide desde su borde (raton, etiqueta y onda) se mueve con el. Si no, los iconos ampliados saltaban.
            double corre = v.X - zona.X; px += corre; ondaX += corre; bultoX.X += corre; bultoX.Meta += corre;
            Win.DwmFlush(); // Recien empezado un cuadro da tiempo a mover la ventana y dibujarla antes de que se vea.
            Win.SetWindowPos(lienzo.Handle, (IntPtr)(-1), zona.X, zona.Y, zona.Width, zona.Height, 0x10);
            Win.SetWindowPos(minis.Handle, (IntPtr)(-1), zona.X, zona.Y, zona.Width, zona.Height, 0x10);
            g.Mudar(zona.Width, zona.Height, zona.X - v.X, zona.Y - v.Y); if (nacido && lienzo.Visible) Cuadro(null); Reiniciar();
        }
        void Reiniciar() { if (captura != null) { captura.Dispose(); captura = null; } Mostrar(); }
        bool armado; // Mientras nace, cada pieza pedia su captura y tiraba la anterior: se hace una sola, al final.
        System.Threading.Tasks.Task<Captura> temprana; // Se pide en cuanto hay tarjeta: cuando el dock esta listo, el fondo tambien.
        Captura Mira() { return new Captura(g, Win.MonitorFromPoint(new Point(monitor.X + 5, monitor.Y + 5), 1), SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline ? 66 : 33, Llego); }
        void Mostrar()
        {
            oculto.Meta = completa || asomada || (aj.Ocultar && !sobre && !menuAbierto && !(HojaAbierta && !hoja.DesdeArriba) && arrastrada == null && traida == null) ? 1 : 0;
            if (superior != null) superior.Mostrar(BarraVisible, monitor);
            if ((oculto.Meta == 0 || BarraVisible || ConWidgets) && armado && captura == null)
            {
                                if (temprana != null) { captura = temprana.Result; temprana = null; } if (captura == null) captura = Mira(); else Llego(); // La del arranque ya tiene el primer cuadro esperando.
            }
            PonerRincon(); Entradas(); Despertar();
        }
        void Llego()
        {
            if (Interlocked.Exchange(ref pendiente, 1) == 0)
                try { entrada.BeginInvoke((Action)delegate { pendiente = 0; if (captura != null) { if (!nacido) Memoria.Hito("llega el fondo"); Repartir(); if (!nacido) Memoria.Hito("fondo repartido"); } }); }
                catch (InvalidOperationException) { }
        }
        void Repartir()
        {
            Destino a = new Destino(g, new Rectangle(zona.X - monitor.X, zona.Y - monitor.Y, zona.Width, zona.Height), Visible(), Despertar);
            List<Destino> l = new List<Destino> { a }; foreach (Widget w in widgets) if (w.Visible && !w.Tapado) l.Add(w.Destino(monitor));
            if (!BarraVisible) { captura.Recoger(l.ToArray()); return; }
            Destino b = new Destino(superior.G, new Rectangle(0, 0, superior.Zona.Width, superior.Zona.Height), new Rectangle(0, 0, superior.Zona.Width, superior.Zona.Height), superior.Despertar);
            l.Add(b); captura.Recoger(l.ToArray());
        }
        // Parte de la pantalla que de verdad se ve a traves del vidrio; lo demas no obliga a redibujar.
        Rectangle Visible()
        {
            if (oculto.Meta == 1) return Rectangle.Empty;
            if (vista.Meta == 1) return new Rectangle(zona.X - monitor.X, zona.Y - monitor.Y, zona.Width, zona.Height);
            int m = (int)(38 * escala), arriba = sobre ? (int)(Techo - 70 * escala) : (int)(Base - AltoDock) - zona.Y - m;
            return new Rectangle(zona.X - monitor.X + (int)izquierda - m, zona.Y - monitor.Y + arriba, (int)ancho + 2 * m, zona.Height - arriba);
        }
        void Plegar() { Mostrar(); }

        Rectangle marco;
        void Entradas()
        {
            double w = aj.Completo ? zona.Width - 16 * escala : total + 24 * escala, extra = sobre || arrastrada != null ? (1.6 + 2.5 * Math.Max(0, Lupa - 1.42)) * Celda : 0, sube = sobre || arrastrada != null ? Icono * (Lupa - 1) + 4 : 0;
            Rectangle r = oculto.Meta == 1
                ? new Rectangle((int)(zona.X + (zona.Width - w) / 2), monitor.Bottom - 2, (int)w, completa || asomada ? 0 : 2)
                : new Rectangle((int)(zona.X + (zona.Width - w) / 2 - extra), (int)(Base - AltoDock - sube), (int)(w + 2 * extra), (int)(AltoDock + sube));
            if (vista.Meta == 1 && oculto.Meta == 0) r = new Rectangle(zona.X, zona.Y, zona.Width, (int)Base - zona.Y);
            if (r == marco) return; marco = r;
            Win.SetWindowPos(entrada.Handle, (IntPtr)(-1), r.X, r.Y, r.Width, r.Height, 0x10u | (r.Height == 0 ? 0x80u : 0x40u));
        }

        // ---------- Raton ----------
        void Raton()
        {
            entrada.MouseMove += delegate { if (!Simulado) Mover(Cursor.Position); };
            entrada.MouseDown += delegate(object s, MouseEventArgs e) { if (!Simulado) Pulsar(Cursor.Position, e.Button); };
            entrada.MouseUp += delegate(object s, MouseEventArgs e) { if (!Simulado) Levantar(Cursor.Position, e.Button); };
            entrada.MouseLeave += delegate { if (!Simulado && arrastrada == null && pulsada == null) Salir(); };
            PrepararSoltar();
        }
        public void Pulsar(Point p, MouseButtons b)
        {
            previa = Win.GetForegroundWindow(); conIzquierdo = b == MouseButtons.Left;
            if (enPanel) return;
            pulsada = Bajo(p); inicio = p; Despertar();
        }
        public void Levantar(Point p, MouseButtons b)
        {
            if (enPanel && pulsada == null) { if (apuntada >= 0 && b == MouseButtons.Left) ElegirTarjeta(); return; }
            App a = pulsada; pulsada = null; CerrarPanel();
            if (a != null && arrastrada == null) { ondaX = a.Centro; ondaR = 0; ondaF = 1; }
            if (arrastrada != null) { Soltar(p); return; }
            if (b == MouseButtons.Right) { Menu(a); return; }
            bool suya = a != null && a.Dentro != null && HojaAbierta && hoja.Actual is Cajon && ((Cajon)hoja.Actual).De == a; if (HojaAbierta && (a == null || a.Accion == null)) hoja.Cerrar(); if (suya) return;
            if (a == null || a != Bajo(p)) { Despertar(); return; }
            if (b == MouseButtons.Middle || a.Ventanas.Count == 0) Lanzar(a); else Alternar(a);
        }
        bool conIzquierdo; public bool Simulado; // En las pruebas se ignora el raton real.
        public void Mover(Point p)
        {
            double y = p.Y - zona.Y; if (arrastrada == null && pulsada == null && SobrePanel(p.X - zona.X, y)) { if (EnEquis || apuntada >= 0) Despertar(); return; }
            raton = p; px = p.X - zona.X;
            if (!sobre && oculto.Meta == 1) { if (completa || asomada) return; sobre = true; lento.Stop(); Mostrar(); }
            else if (arrastrada == null && pulsada == null)
            {
                bool dentro = px > izquierda - 14 * escala && px < izquierda + ancho + 14 * escala && y > zona.Height - (zona.Bottom - Base) - AltoDock - Icono * (Lupa - 1) * encima.X - 6;
                if (!dentro && sobre) { Salir(); return; }
                if (dentro && !sobre) { sobre = true; lento.Stop(); encima.Meta = 1; Entradas(); }
            }
            if (sobre && oculto.Meta == 0) encima.Meta = 1;
            if (pulsada != null && arrastrada == null && pulsada.Anclada && (pulsada.Accion == null || EsFijo(pulsada)) && Math.Abs(p.X - inicio.X) + Math.Abs(p.Y - inicio.Y) > 9 * escala && conIzquierdo) { CerrarPanel(); arrastrada = pulsada; Entradas(); }
            if (arrastrada != null) Tantear();
            Despertar();
        }
        public void Salir()
        {
            if (menuAbierto) return;
            sobre = false; encima.Meta = 0; CerrarPanel(); Entradas();
            if (aj.Ocultar) { lento.Stop(); lento.Start(); }
            Despertar();
        }
        App Bajo(Point p)
        {
            double x = p.X - zona.X;
            foreach (App a in estado) if (Math.Abs(x - a.Centro) <= a.Lado * .5 + 6 * escala) return a;
            foreach (App a in apps) if (!a.Saliendo && Math.Abs(x - a.Centro) <= a.Lado * .5 + 6 * escala) return a;
            return null;
        }
        // Un icono se quita soltandolo en la papelera del dock. Sin papelera, llevandolo muy arriba.
        bool Fuera { get { return arrastrada != null && (papelera != null && apps.Contains(papelera) ? raton.Y > Base - AltoDock - 40 * escala && Math.Abs(px - papelera.Centro) < .6 * papelera.Lado : raton.Y < Base - AltoDock - 70 * escala); } }
        void Reordenar()
        {
            int yo = apps.IndexOf(arrastrada), meta = 0;
            foreach (App a in apps) if (a != arrastrada && a.Anclada && (a.Accion != null || a.Centro < px)) meta++;
            if (meta == yo) return;
            Dictionary<App, double> antesDe = new Dictionary<App, double>();
            foreach (App a in apps) antesDe[a] = a.Centro;
            apps.RemoveAt(yo); apps.Insert(meta, arrastrada); Disponer();
            foreach (App a in apps) if (a != arrastrada) a.Corre.X = antesDe[a] - (a.Centro - a.Corre.X);
        }
        void Soltar(Point p)
        {
            raton = p; px = p.X - zona.X; App a = arrastrada; App en = armada; bool quitar = Fuera; arrastrada = null; SinJuntar(); if (quitar) { double propio = a.Centro - a.Corre.X, piso = Base - zona.Y - 13 * escala; a.Corre.X = a.Corre.Meta = px - propio; a.Corre.V = 0; a.Alza.Fijar(piso - Math.Max(a.Lado, Math.Min(piso, p.Y - zona.Y + a.Lado / 2))); } // Se va desde donde se solto.
            if (quitar) { if (papelera != null && apps.Contains(papelera)) Impulso(papelera); if (EsFijo(a)) QuitarFijo(a); else Desanclar(a); } else if (en != null) Juntar(en, a); else { a.Corre.X = px - a.Centro; GuardarOrden(); }
            Mover(p); if (!entrada.Bounds.Contains(p)) Salir();
        }

        // ---------- Acciones ----------
        void Lanzar(App a)
        {
            if (a.Accion != null) { a.Accion(); Despertar(); return; } if (a.Dentro != null) { AbrirCarpeta(a, false); return; } if (a.Grupo != null) { AbrirGrupo(a); return; }
            try
            {
                if (a.Ruta.StartsWith("shell:")) Process.Start("explorer.exe", a.Ruta);
                else Process.Start(a.Ruta);
                Arranca(a.Ruta, a.Exe, a.Aumid, a.Nombre);
            }
            catch (Exception e) { Programa.Avisar("No se pudo abrir " + a.Nombre, e.Message); }
            Despertar();
        }
        // La misma apertura para todas, desde el dock, el panel de aplicaciones, la busqueda, una carpeta o un aviso: su icono rebota hasta que sale la ventana.
        // Si no estaba en el dock, entra ya y espera ahi; si su ventana no llega, se va.
        App esperando; readonly System.Windows.Forms.Timer espera_ = new System.Windows.Forms.Timer(); const double Aguarda = 8;
        public void Arranca(string ruta, string exe, string id, string nombre)
        {
            App a = apps.Find(delegate(App q) { return q.Accion == null && q.Dentro == null && q.Grupo == null && !q.Saliendo && Coincide(q, exe, id); });
            if (a == null)
            {
                bool vale = id.IndexOf((char)33) > 0 || exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(exe); if (!vale || cerrando) return;
                a = new App(); a.Exe = exe; a.Aumid = id; a.Ruta = ruta; a.Nombre = nombre; a.Lanzada = DateTime.UtcNow; PonerIcono(a); apps.Add(a); esperando = a; PapeleraAlFinal(); Recolocar(); if (espera_.Interval == 100) { espera_.Interval = (int)(Aguarda * 1000) + 200; espera_.Tick += delegate { espera_.Stop(); esperando = null; Refrescar(); }; } espera_.Stop(); espera_.Start();
            }
            if (a.Ventanas.Count == 0) a.Lanzada = DateTime.UtcNow; a.Movida = DateTime.UtcNow; Impulso(a); Despertar(); DespertarGemelos();
        }
        bool vistas_; // La primera vuelta encuentra lo que ya estaba abierto: eso no rebota.
        public void Rebotar(int i) { Impulso(apps[i]); Despertar(); } // Para las pruebas.
        // Rebota como una pelota: sube y cae con la misma gravedad, y al terminar da un par de botes cada vez mas bajos.
        const double Bote = .56; double AltoSalto { get { return Math.Min(Icono * .60, 44 * escala); } }
        void Impulso(App a) { a.Salto.V = 4 * AltoSalto / Bote; }
        bool Saltar(App a, double dt)
        {
            Muelle s = a.Salto; if (s.X == 0 && s.V == 0) return false; double g = 8 * AltoSalto / (Bote * Bote); s.X += s.V * dt - g * dt * dt / 2; s.V -= g * dt; if (s.X > 0) return true;
            double v = 4 * AltoSalto / Bote; s.X = 0; if ((DateTime.UtcNow - a.Lanzada).TotalSeconds < 6) s.V = v; else s.V = -s.V > v * .3 ? -s.V * .42 : 0; return true;
        }
        void Alternar(App a)
        {
            int i = a.Ventanas.IndexOf(previa);
            if (i < 0) Win.Activar(a.Ventanas[0]);
            else if (a.Ventanas.Count == 1) { if (Win.IsIconic(previa)) Win.Activar(previa); else Win.ShowWindow(previa, 6); }
            else Win.Activar(a.Ventanas[(i + 1) % a.Ventanas.Count]);
        }
        public void Anclar(string ruta, string nombre, App existente)
        {
            string r = aj.RutaDe(aj.Registrar(ruta, nombre));
            foreach (App x in apps) if (x.Anclada && Igual(x.Ruta, r)) { Impulso(x); Despertar(); return; }
            App a = existente ?? Anclada(r); a.Ruta = r; a.Anclada = true;
            if (existente == null) PonerIcono(a); else apps.Remove(a);
            int n = 0; while (n < apps.Count && apps[n].Anclada) n++;
            apps.Insert(n, a); GuardarOrden(); Refrescar();
        }
        // Se encoge y se desvanece en su sitio mientras los demas cierran el hueco.
        void Irse(App a) { a.Saliendo = true; a.EnSitio = a != papelera; if (textoDe == a) textoDe = null; Despertar(); DespertarGemelos(); }
        void Quedarse(App a) { a.Saliendo = a.EnSitio = false; a.Corre.Fijar(0); a.Alza.Fijar(0); Despertar(); }
        public void QuitarDelDock(string n) { int i = Buscar(n); if (i >= 0) { if (EsFijo(apps[i])) QuitarFijo(apps[i]); else Desanclar(apps[i]); } } // Para las pruebas.
        public string NombreDeFijo(int i) { return fijos[i].Nombre; } public void Salir_() { Salir(); }
        void Desanclar(App a)
        {
            a.Anclada = false; a.EnSitio = false;
            if (a.Ventanas.Count > 0)
            {
                // Sigue abierta: se desliza hasta el grupo de las abiertas.
                Dictionary<App, double> era = new Dictionary<App, double>(); foreach (App q in apps) era[q] = q.Centro; apps.Remove(a); apps.Add(a); PapeleraAlFinal(); foreach (App q in apps) q.Corre.Meta = 0; Disponer(); foreach (App q in apps) q.Corre.X = era[q] - (q.Centro - q.Corre.X); a.Alza.Meta = 0;
            }
            else Irse(a);
            if (a.Exe != "" && !a.Ruta.StartsWith("shell:")) a.Ruta = a.Exe;
            GuardarOrden(); Refrescar();
        }
        void GuardarOrden()
        {
            aj.Ancladas.Clear();
            foreach (App a in apps) if (a.Anclada && a.Accion == null) aj.Ancladas.Add(Ancla(a));
            aj.Guardar();
        }
        static ToolStripMenuItem Op(string t, bool marcada, Action f) { ToolStripMenuItem i = new ToolStripMenuItem(t.Replace("&", "&&")); i.Checked = marcada; i.Click += delegate { f(); }; return i; }
        // La pestana se pide con su propia tecla, Ctrl + T, a la ventana que se uso la ultima: llamando al navegador abria otra ventana. Las privadas si se piden al llamarlo.
        public static string[] Navega(App a)
        {
            if (a.Exe == "" || a.Aumid.Contains("_crx_")) return null; string n = Path.GetFileNameWithoutExtension(a.Exe).ToLowerInvariant();
            if (n == "chrome" || n == "brave" || n == "vivaldi") return new[] { "--incognito", "Nueva ventana de incógnito" }; if (n == "msedge") return new[] { "--inprivate", "Nueva ventana InPrivate" };
            return n == "firefox" ? new[] { "-private-window", "Nueva ventana privada" } : n == "explorer" ? new string[0] : null;
        }
        void PonerPestanas(App a)
        {
            string[] q = Navega(a); if (q == null) return;
            if (a.Ventanas.Count > 0) menu.Items.Add(Op("Nueva pestaña", false, delegate { if (a.Ventanas.Count > 0) Pestana(a.Ventanas.Contains(ultima) ? ultima : a.Ventanas[0]); }));
            if (q.Length > 1) menu.Items.Add(Op(q[1], false, delegate { try { using (Process.Start(a.Exe, q[0])) { } } catch (Exception x) { Programa.Avisar("No se pudo abrir", x.Message); } }));
        }
        public void Pestana(IntPtr h) { if (Win.IsIconic(h)) Win.Activar(h); Mandar(h, 0x11, 0x54); }
        public string OpcionesDe(App a) { Menu(a); if (a == null && ConBarra) return ""; List<string> l = new List<string>(); foreach (ToolStripItem i in menu.Items) if (!(i is ToolStripSeparator)) l.Add(a != null && a.Ventanas.Exists(delegate(IntPtr v) { string t = Win.Titulo(v); return i.Text.Replace("&&", "&") == (t.Length > 50 ? t.Substring(0, 50) + "…" : t); }) ? "(ventana)" : i is ToolStripMenuItem && ((ToolStripMenuItem)i).DropDownItems.Count > 0 ? i.Text + " ›" : i.Text); return string.Join(" | ", l.ToArray()); }
        public void Menu(App a)
        {
            if (menu != null) menu.Dispose();
            CerrarPanel(); menu = new ContextMenuStrip(); if (HojaAbierta) hoja.Cerrar();
            if (a != null && a == papelera) { MenuPapelera(); menu.Items.Add(new ToolStripSeparator()); } else if (a != null && a.Accion != null) { menu.Items.Add(Op("Abrir", false, a.Accion)); if (EsFijo(a)) menu.Items.Add(Op("Quitar del dock", false, delegate { QuitarFijo(a); })); menu.Items.Add(new ToolStripSeparator()); } else if (a != null && a.Dentro != null) MenuCarpeta(a); else if (a != null && a.Grupo != null) MenuGrupo(a);
            else if (a != null)
            {
                PonerDocumentos(a); foreach (IntPtr v in a.Ventanas) { IntPtr h = v; string t = Win.Titulo(h); menu.Items.Add(Op(t.Length > 50 ? t.Substring(0, 50) + "…" : t, false, delegate { Win.Activar(h); })); }
                if (a.Ventanas.Count > 0) menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(Op(a.Ventanas.Count > 0 ? "Abrir otra ventana" : "Abrir", false, delegate { Lanzar(a); })); PonerPestanas(a);
                if (a.Anclada) menu.Items.Add(Op("Quitar del dock", false, delegate { Desanclar(a); }));
                else menu.Items.Add(Op("Dejar en el dock", false, delegate { Anclar(a.Ruta, a.Nombre, a); }));
                if (a.Ventanas.Count > 0) menu.Items.Add(Op(a.Ventanas.Count == 1 ? "Cerrar ventana" : "Cerrar todas las ventanas", false, delegate { foreach (IntPtr h in a.Ventanas) Win.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }));
                menu.Items.Add(new ToolStripSeparator());
            }
            // Cada icono ensena solo lo suyo. Lo de Vitral Dock esta en el logo de la barra de arriba; solo si esa barra esta apagada sale aqui, en una parte vacia, para no dejar sin camino a Ajustes.
            if (a == null && ConBarra) return;
            if (a == null) { menu.Items.Add(Op("Ver todas las ventanas", false, VerTodas)); menu.Items.Add(Op("Guardar las ventanas como grupo…", false, PedirGrupo)); menu.Items.Add(Op("Mostrar el escritorio", false, delegate { Barra.Teclas(WIN, 0x44); })); menu.Items.Add(Op("Administrador de tareas", false, delegate { Barra.Teclas(0x11, 0x10, 0x1B); })); menu.Items.Add(new ToolStripSeparator()); }
            if (a == null) { menu.Items.Add(Op("Ajustes de " + Programa.Nombre + "…", false, AbrirAjustes)); menu.Items.Add(Op("Cerrar " + Programa.Nombre, false, Despedir)); }
            while (menu.Items.Count > 0 && menu.Items[menu.Items.Count - 1] is ToolStripSeparator) menu.Items.RemoveAt(menu.Items.Count - 1);
            MostrarMenu(menu.Items, a == null ? px : a.Centro);
        }
        public void MostrarMenu(ToolStripItemCollection items, double x) { if (desdeG != null) { hoja.Abrir(new MenuVidrio(items, escala), desdeG.X, desdeG.Techo, desdeG.Monitor); return; } hoja.Abrir(new MenuVidrio(items, escala), zona.X + Math.Max(izquierda, Math.Min(izquierda + ancho, x)), Base - AltoDock - 26 * escala, monitor); Mostrar(); }

        // Al cerrar, los iconos se recogen y el dock vuelve a ser una gota.
        // El instalador avisa por aqui para que el dock se cierre bien antes de cambiar sus archivos.
        readonly EventWaitHandle orden_ = new EventWaitHandle(false, EventResetMode.AutoReset, "VitralDock-Cerrar");
        public void EscucharCierre() { orden_.Reset(); ThreadPool.RegisterWaitForSingleObject(orden_, delegate { try { entrada.BeginInvoke((Action)Despedir); } catch (InvalidOperationException) { } }, null, -1, true); }
        // La despedida tiene un limite: si la pantalla va lentisima se cierra sin acabar la animacion, y si ni asi, se corta; el vigilante devuelve la barra de Windows.
        System.Windows.Forms.Timer tope_; System.Threading.Timer corte_;
        void Limitar() { if (tope_ != null) return; tope_ = new System.Windows.Forms.Timer(); tope_.Interval = 2500; tope_.Tick += delegate { tope_.Stop(); Application.Exit(); }; tope_.Start(); corte_ = new System.Threading.Timer(delegate { Environment.Exit(0); }, null, 8000, -1); }
        public void Despedir() { Limitar(); DejarRecorte(); if (panorama != null) panorama.Cerrar(IntPtr.Zero); if (genio != null) genio.Acabar(); cerrando = true; rincon.Hide(); foreach (Gemelo q in gemelos) q.Mostrar(false, q.Monitor); segundo.Stop(); foreach (Widget w in widgets) w.Mostrar(false); if (superior != null) superior.Mostrar(false, monitor); foreach (Superior s in otras) s.Mostrar(false, s.Monitor); menuAbierto = false; CerrarPanel(); if (HojaAbierta) hoja.Cerrar(); CerrarGlobo(); if (indica != null) indica.Cerrar(); if (!animar) Application.Exit(); Despertar(); }

        void Hora()
        {
            DateTime n = DateTime.Now; Grafico.Soltar(ref hora); Grafico.Soltar(ref fecha); relojW = 0; minuto.Stop();
            if (!aj.Reloj) return;
            minuto.Interval = 60050 - n.Second * 1000 - n.Millisecond; minuto.Start(); if (ConBarra) { Arribas(); return; }
            hora = Escribir(n.ToString("t"), 19, 400, out horaW, out horaH); fecha = Escribir(n.ToString(Idioma.Medio), 11.5, 400, out fechaW, out fechaH);
            relojW = Math.Max(horaW, fechaW) + 24 * escala;
        }

        // ---------- Dibujo ----------
        double ancho;
        void Disponer()
        {
            MedirEstado(); int n = apps.Count; double[] w = new double[n]; total = 0; bool hayAnclada = false, separa = false; int corte = -1;
            for (int i = 0; i < n; i++)
            {
                if (apps[i].Anclada || apps[i].EnSitio) hayAnclada = true; else if (hayAnclada && !separa) { separa = true; corte = i; }
                w[i] = Celda * apps[i].Aparece.X; total += w[i];
            }
            separador = corte; double hueco = corte >= 0 ? 16 * escala * apps[corte].Aparece.X : 0; total += hueco; double cr = estadoW * Math.Max(0, Math.Min(1, cuerpo.X)); total += cr;
            double izq = (zona.Width - total) / 2, u = Math.Max(0, Math.Min(total, px - izq)), x = 0, xx = 0, f = 0; double[] c = new double[n]; double lente = (Lupa - 1) * encima.X * (aj.Completo ? Math.Max(0, 1 - Math.Abs(px - izq - u) / (2 * Celda)) : 1); // De lado a lado, lejos de los iconos no se amplia nada.
            for (int i = 0; i < n; i++)
            {
                if (i == corte) { if (u >= x && u <= x + hueco) f = xx + (u - x); x += hueco; xx += hueco; }
                double d = Math.Min(1, Math.Abs(x + w[i] / 2 - u) / (2.5 * Celda)), k = Math.Cos(d * Math.PI / 2);
                double s = 1 + lente * k * k;
                if (u >= x && u <= x + w[i] && w[i] > 0) f = xx + (u - x) * s;
                apps[i].Lado = Icono * s * Math.Max(0, apps[i].Aparece.X); c[i] = xx + w[i] * s / 2;
                x += w[i]; xx += w[i] * s;
            }
            if (u > x) f = xx + (u - x); xx += cr;
            double izq2 = izq + u - f; izquierda = izq2 - 12 * escala; ancho = xx + 24 * escala; if (aj.Completo) { izquierda = 8 * escala; ancho = zona.Width - 16 * escala; }
            for (int i = 0; i < n; i++) apps[i].Centro = izq2 + c[i] + apps[i].Corre.X;
        }
        int separador = -1;

        void Despertar() { activo = true; Empujar(); }
        void Empujar() { if (!encolado && entrada.IsHandleCreated) { encolado = true; entrada.BeginInvoke((Action)delegate { encolado = false; }); } }
        public static int Quietos; bool Moviendose { get { return (activo || (hoja != null && hoja.Activa) || (superior != null && superior.Activa) || (globo != null && globo.Activa) || (indica != null && indica.Activa) || (mandos != null && mandos.Activa) || (guia != null && guia.Activa) || (panorama != null && panorama.Activa) || otras.Exists(Viva) || gemelos.Exists(delegate(Gemelo q) { return q.Activa; }) || widgets.Exists(delegate(Widget w) { return w.Activa; })); } }
        static int Uno(bool v) { return v ? 1 : 0; }
        int Movidas() { int n = Uno(activo) + Uno(hoja != null && hoja.Activa) + Uno(globo != null && globo.Activa) + Uno(indica != null && indica.Activa) + Uno(mandos != null && mandos.Activa) + Uno(guia != null && guia.Activa) + Uno(panorama != null && panorama.Activa) + Uno(superior != null && superior.Activa); foreach (Superior s in otras) n += Uno(s.Activa); foreach (Gemelo q in gemelos) n += Uno(q.Activa); foreach (Widget w in widgets) n += Uno(w.Activa); return n; }
        public double Nacio; // Milisegundos desde que se abre el programa hasta que el vidrio tiene que ensenar.
        void Girar()
        {
            Win.MSG m;
            while (Moviendose && !Win.PeekMessage(out m, IntPtr.Zero, 0, 0, 0)) { Grafico.Faltan = Movidas(); Grafico.EnVuelta = true; try { if (activo) Cuadro(null); if (hoja != null && hoja.Activa) hoja.Cuadro(null); if (globo != null && globo.Activa) globo.Cuadro(null); if (indica != null && indica.Activa) indica.Cuadro(null); if (mandos != null && mandos.Activa) mandos.Cuadro(null); if (guia != null && guia.Activa) guia.Cuadro(null); if (panorama != null && panorama.Activa) panorama.Cuadro(null); if (superior != null && superior.Activa) superior.Cuadro(null); foreach (Superior s in otras) if (s.Activa) s.Cuadro(null); foreach (Gemelo q in gemelos) if (q.Activa) q.Cuadro(null); foreach (Widget w in widgets) if (w.Activa) w.Cuadro(null); } finally { Grafico.EnVuelta = false; } Grafico.Esperar(); } Grafico.Faltan = 0; if (!Moviendose) Quietos++; // Quietos: para medir la fluidez solo mientras algo se mueve.
        }

        void Texto(string s) { Grafico.Soltar(ref texto); texto = Escribir(s, 13, 1000, out textoW, out textoH); }
        Textura Escribir(string s, double tam, double tope, out int w, out int h)
        { return Letra.Crear(g, escala, Idioma.De(s), tam, tope, Letra.Normal, out w, out h); }

        public void Cuadro(string guardar)
        {
            compas.En(monitor); double t = cronometro.Elapsed.TotalSeconds, dt = compas.Paso(t, activo && t - antes < .1); antes = t;
            if (!animar) dt = .033;
            if (!nacido) { nacer = t; nacido = g.FondoListo; if (nacido) Memoria.Hito("primer cuadro"); if (nacido && Nacio == 0) using (Process yo = Process.GetCurrentProcess()) Nacio = (DateTime.Now - yo.StartTime).TotalMilliseconds; }
            double vida = t - nacer; bool cayendo = animar && vida < Caida; int orden = 0;
            App senalada = arrastrada ?? (enPanel ? panelDe : encima.Meta == 1 ? Bajo(new Point((int)px + zona.X, raton.Y)) : null);
            bool vivo = nacido && animar && vida < Caida + apps.Count * .05; if (!cerrando) Senalar(senalada);
            foreach (App a in apps.ToArray())
            {
                a.Aparece.Fuerza = a.Saliendo ? 130 : 260; a.Aparece.Freno = a.Saliendo ? 23 : 33; a.Aparece.Meta = a.Saliendo || cerrando || (animar && vida < Caida + orden++ * .05) ? 0 : 1; a.Punto.Meta = a.Ventanas.Count == 0 ? 0 : a.Ventanas.Contains(ultima) ? 2 : 1;
                vivo |= a.Aparece.Paso(dt) | a.Punto.Paso(dt) | a.Corre.Paso(dt) | a.Alza.Paso(dt); a.Luz.Meta = a == senalada && !cerrando ? 1 : 0; vivo |= a.Luz.Paso(dt); a.Junta.Meta = a == armada ? 1 : 0; vivo |= a.Junta.Paso(dt);
                bool salta = Saltar(a, dt); if (!animar) a.Salto.Fijar(0);
                vivo |= salta;
                if (a.Saliendo && a.Aparece.X < .02) { apps.Remove(a); if (a.Accion == null) Grafico.Soltar(ref a.Icono); else { a.Saliendo = a.EnSitio = false; a.Aparece.Fijar(0); a.Corre.Fijar(0); a.Alza.Fijar(0); } } // Los propios guardan su icono: pueden volver.
            }
            cuerpo.Meta = cerrando || cayendo ? 0 : 1; if (!animar) cuerpo.Fijar(1);
            vivo |= encima.Paso(dt) | oculto.Paso(dt) | cuerpo.Paso(dt) | vista.Paso(dt) | panelW.Paso(dt);
            if (ondaF > 0) { ondaR += 1000 * escala * dt; ondaF = Math.Max(0, ondaF - dt * 1.5); vivo = true; }
            if (vista.Meta == 0 && vista.X < .03 && tarjetas.Count > 0) SoltarTarjetas();
            if (!animar) { encima.Fijar(encima.Meta); oculto.Fijar(oculto.Meta); }
            Disponer(); if (!sobre) Entradas();

            if (senalada != null)
            {
                string quiere = Fuera ? "Soltar para quitar" : armada != null ? (armada.Dentro != null ? "Añadir a " + armada.Nombre : "Crear una carpeta") : senalada.Nombre;
                if (textoDe != senalada || aviso != quiere) { Texto(quiere); textoDe = senalada; aviso = quiere; }
                if (encima.X < .15) bultoX.Fijar(senalada.Centro);
                bultoX.Meta = arrastrada != null ? px : senalada.Centro;
            }
            etiqueta.Meta = senalada != null && !menuAbierto && (!HojaAbierta || arrastrada != null) ? 1 : 0;
            etiqueta.Fuerza = etiqueta.Meta == 1 ? 260 : 520; etiqueta.Freno = etiqueta.Meta == 1 ? 33 : 46; vivo |= bultoX.Paso(dt) | etiqueta.Paso(dt);

            double baja = oculto.X * (AltoDock + zona.Bottom - Base + 10), suelo = zona.Height - (zona.Bottom - Base) + baja, centroY = suelo - 13 * escala;
            Estilo es = Estilo.De(aj); vivo |= Estilo.Cambiando; Escena e = new Escena();
            e.Opacidad = (float)Math.Max(0, Math.Min(1, 1.6 - 1.6 * oculto.X)); e.Dispersion = es.Dispersion;
            double gota = 38 * escala, bq = Math.Max(0, cuerpo.X), dh = gota + (AltoDock - gota) * bq, dw = Math.Max(dh, gota + (ancho - gota) * Math.Min(1, bq));
            double cae = cayendo ? (1 - vida * vida / (Caida * Caida)) * (AltoDock + 130 * escala) : 0;
            e.DockX = (float)(izquierda + ancho / 2 - dw / 2); e.DockY = (float)(suelo - AltoDock / 2 - dh / 2 - cae); e.DockW = (float)dw; e.DockH = (float)dh;
            if (cayendo) e.Opacidad *= (float)Math.Min(1, vida / .1); if (cerrando) e.Opacidad *= (float)Math.Min(1, bq * 4);
            e.OndaX = (float)ondaX; e.OndaY = (float)(suelo - AltoDock / 2); e.OndaR = (float)ondaR; e.OndaF = (float)(ondaF * ondaF);
            double lado = Icono * (1 + (Lupa - 1) * encima.X), subir = arrastrada == null ? 0 : Math.Max(0, Base - AltoDock / 2 - raton.Y);
            e.BultoX = (float)bultoX.X; e.BultoY = (float)(centroY - lado * .62); e.BultoK = (float)(46 * escala);
            e.BultoR = (float)(lado * .54 * Math.Max(0, encima.X) * Math.Max(0, 1 - subir / (60 * escala)));
            bulto.Meta = senalada != null && estado.Contains(senalada) || aj.Completo && senalada == null ? 0 : 1; if (bulto.Paso(dt)) vivo = true; e.BultoR *= (float)Math.Max(0, bulto.X); if (aj.Estilo == "Cristal") { e.BultoY = (float)(centroY - lado * .44); e.BultoR *= 1.12f; e.BultoK = (float)(74 * escala); } // El vidrio se hincha un poco bajo el icono, como agua.
            if (ondaF > 0) { e.Tiembla = (float)(3.2 * escala * ondaF * ondaF); e.Fase = (float)(ondaR * .016 / escala); }
            // La etiqueta sale con su tamano y en su sitio: solo cambia su transparencia.
            double v = Math.Max(0, Math.Min(1, etiqueta.X)) * Math.Max(0, 1 - vista.X * 2), ew = textoW + 24 * escala, eh = 28 * escala, ey = suelo - AltoDock - Icono * (Lupa - 1) - 18 * escala - eh;
            if (v > .02 || vista.X > .01) { e.EtFuera = (float)(1 - Math.Min(1, v * 2.2)); e.Cuello = 14; e.EtX = (float)(bultoX.X - ew / 2); e.EtY = (float)ey; /* Aparece y se va en su sitio. Fundirse con el dock dejaba un bulto con una mancha al abrir un panel. */ e.EtW = (float)ew; e.EtH = (float)eh; e.EtRadio = 999; e.E1 = es.Etiqueta; if (vista.X > .01) MedirPanel(ref e); }
            e.Radio = (float)(24 * escala); e.Borde = (float)(es.DockBorde * escala); e.Curvatura = (float)(es.DockCurvatura * escala); e.Brillo = es.DockBrillo;
            double lx = zona.Width > 0 ? (px / zona.Width - .5) * encima.X : 0; e.LuzX = (float)(-.45 + lx * 1.3); e.LuzY = -.86f; e.Tinte = es.DockTinte; e.Contraste = es.DockContraste; e.E3 = es.DockVelo; e.SinSombra = .55f; if (relojW > 0 || estado.Count > 0) { e.Tinte = Math.Min(e.Tinte, es.Tinte); e.Contraste = Math.Max(e.Contraste, es.Contraste); } /* Con la hora y los simbolos en el dock hace falta el velo para leerlos. */ // Luz que entra por una esquina del vidrio.
            bool todo = vista.X > .01 || cayendo || cerrando || arrastrada != null; double ma = 110 * escala, ar = todo ? 0 : e.DockY - (encima.X > .01 || etiqueta.X > .01 ? 130 * escala : 50 * escala);
            g.Empezar(e, (float)(es.DockDesenfoque * escala), todo ? new Rectangle(0, 0, zona.Width, zona.Height) : new Rectangle((int)(e.DockX - ma), (int)ar, (int)(e.DockW + 2 * ma), zona.Height - (int)ar));

            double op = e.Opacidad;
            if (separador >= 0 && separador < apps.Count && separador > 0)
            {
                App q = apps[separador]; double sx = (apps[separador - 1].Centro + apps[separador - 1].Lado / 2 + q.Centro - q.Lado / 2) / 2;
                g.Pieza(texto, sx - escala, suelo - AltoDock * .5 - Icono * .3, 2 * escala, Icono * .6, 2, .28 * op * q.Aparece.X, 1);
            }
            foreach (App a in apps) if (a != arrastrada) Pintar(a, a.Centro, centroY, op * Math.Max(0, Math.Min(1, (cuerpo.X - .55) * 3)));
            if (arrastrada != null) Pintar(arrastrada, px, Math.Max(arrastrada.Lado, Math.Min(centroY, raton.Y - zona.Y + arrastrada.Lado / 2)), op * (Fuera ? .55 : 1));
            if (vista.X > .5) PintarPanel(op);
            double vr = Math.Max(0, Math.Min(1, (cuerpo.X - .7) * 4)) * op;
            if (estado.Count > 0 && vr > 0) PintarEstado(vr, suelo, senalada);
            if (relojW > 0 && vr > 0)
            {
                double rx = izquierda + ancho - 12 * escala - relojW / 2 + 4 * escala, ry = suelo - AltoDock / 2 - (horaH + fechaH) / 2.0;
                g.Pieza(hora, Math.Round(rx - horaW / 2.0), Math.Round(ry), horaW, horaH, 3, vr, 1);
                g.Pieza(fecha, Math.Round(rx - fechaW / 2.0), Math.Round(ry + horaH), fechaW, fechaH, 3, .85 * vr, 1);
            }
            Etiqueta = new RectangleF(e.EtX, e.EtY, v > .02 || vista.X > .5 ? e.EtW : 0, e.EtH); if (v > .02) g.Pieza(texto, Math.Round(bultoX.X - textoW / 2.0), Math.Round(ey + (eh - textoH) / 2), textoW, textoH, 3, Math.Max(0, v * 2.5 - 1.5) * op, 1);
            if (guardar != null) g.Guardar(guardar);
            g.Presentar();
            Cuadros++; if (AlMedir != null) AlMedir();
            if (!vivo && oculto.X == 1 && captura != null && !BarraVisible && !ConWidgets) { captura.Dispose(); captura = null; }
            activo = vivo || Grafico.Virando;
            if (cerrando && cuerpo.X < .04) { cerrando = false; Application.Exit(); }
        }
        static readonly float[] Sombrita = { .02f, .02f, .03f };
        static readonly float[] Neutro = { .86f, .90f, 1f };
        void Pintar(App a, double cx, double suelo, double op)
        {
            double l = a.Lado, y = suelo - l - Math.Max(0, a.Salto.X) - a.Alza.X - (a.EnSitio ? Math.Max(0, Icono - l) / 2 : 0), o = op * Math.Max(0, Math.Min(1, a.Aparece.X)); // Al irse se encoge hacia su centro.
            double j = Math.Max(0, Math.Min(1, a.Junta.X)), t = a.Dentro == null ? l * (1 - .30 * j) : l * (1 + .10 * j), cy = y + l / 2; if (a == arrastrada && armada != null) { t *= .62; cx += l * .22; cy -= l * .24; } // Deja ver sobre cual se va a soltar.
            // Al senalar un icono se enciende su color detras y en el vidrio de debajo. El icono no cambia.
            double luz = Math.Max(0, Math.Min(1, a.Luz.X)); double fu = a.Tono == null ? .4 * luz : luz; float[] tono = a.Tono ?? Neutro; g.Tono = tono; if (luz > .01) { double r = l * 1.02; g.Pieza(a.Icono, cx - r, cy - r, 2 * r, 2 * r, 4, .62 * fu * o, Grafico.Segun(.15, .5)); r = l * .62; g.Pieza(a.Icono, cx - r, suelo + 2 * escala - r * .42, 2 * r, r * .84, 4, .8 * fu * o, .2); } g.Tono = null;
            if (j > .01 && a.Dentro == null) { double m = l * 1.14; g.Pieza(PlacaVacia, cx - m / 2, cy - m / 2, m, m, 0, o * j, 1); }
            g.Pieza(a.Icono, cx - t * .625, cy - t * .58, t * 1.25, t * 1.25, 1, .34 * o, Placa.Activa && !a.Libre ? 2 : 1);
            g.Pieza(a.Icono, cx - t / 2, cy - t / 2, t, t, 0, o, a == pulsada ? .8 : 1 + .07 * luz); if (a.Dentro != null) PintarDentro(a, cx, cy, t, o);
            double p = a.Punto.X, pw = (4 + 9 * Math.Max(0, p - 1)) * escala;
            if (a.Aviso) { p = 2; pw = 13 * escala; g.Tono = new float[] { 1, .72f, .25f }; }
            else g.Tono = new[] { .45f + .55f * tono[0], .45f + .55f * tono[1], .45f + .55f * tono[2] };
            // Una luz por ventana, hasta tres; la de la aplicacion que se esta usando es alargada.
            int otras = a.Dentro != null ? 0 : Math.Min(2, a.Ventanas.Count - 1); double paso = 6.5 * escala, dx = a.Centro - (pw + Math.Max(0, otras) * paso) / 2;
            if (p > .02 && Grafico.Claridad < 1) { float[] era = g.Tono; g.Tono = Sombrita; g.Pieza(a.Icono, dx - 2 * escala, suelo + 2.5 * escala, pw + Math.Max(0, otras) * paso + 4 * escala, 8 * escala, 2, Math.Min(1, p) * Grafico.Segun(.30, 0) * o, 1); g.Tono = era; } // Sobre un fondo claro, sin velo, las luces se perdian.
            if (p > .02) { g.Pieza(a.Icono, dx, suelo + 4.5 * escala, pw, 4 * escala, 2, Math.Min(1, p) * .95 * o, 1); for (int i = 0; i < otras; i++) g.Pieza(a.Icono, dx + pw + (i + .5) * paso - 1.25 * escala, suelo + 4.5 * escala, 4 * escala, 4 * escala, 2, Math.Min(1, p) * .6 * o, 1); }
            g.Tono = null; PintarInsignias(a, cx, cy, t, o);
        }

        public void Cerrar()
        {
            if (musica != null) musica.EscuchaDe.Cerrar(); Naciente.Si = false; Naciente.Reponer(); SinRedondear(); if (grandes != null) { grandes.Quitar(); grandes = null; } Win.Volver = null; Encoge.Devolver(); Acople.Devolver(); bandejero.Acabar(); aj.Sustituir = false; Barra.Devolver(); SoltarTarjetas(); foreach (IntPtr h in ganchos) Win.UnhookWinEvent(h);
            if (captura != null) captura.Dispose();
        }

        // ---------- Prueba automatica: guarda imagenes y mediciones ----------
        public string Datos() { return "cuadros=" + Cuadros + " capturas=" + (captura == null ? "apagada" : captura.Recibidas + " utiles=" + captura.Utiles) + " apps=" + apps.Count + " activo=" + activo; }
        public Point CentroDe(int i) { return new Point((int)apps[i].Centro + zona.X, (int)(Base - AltoDock / 2)); }
        int Buscar(string n) { return apps.FindIndex(delegate(App a) { return a.Nombre == n && !a.Saliendo; }); }
        public Point Sitio(string n) { int i = Buscar(n); return i < 0 ? Point.Empty : CentroDe(i); }
        public string Estado(string n)
        {
            int i = Buscar(n); if (i < 0) return "no esta";
            App a = apps[i]; return "puesto " + i + (a.Anclada ? " anclada" : " suelta") + ", ventanas " + a.Ventanas.Count + (a.Ventanas.Count > 0 && Win.IsIconic(a.Ventanas[0]) ? " minimizada" : "") + "; guardado: " + string.Join("|", aj.Ancladas.ToArray());
        }
        public void CerrarApp(string n) { foreach (IntPtr h in apps[Buscar(n)].Ventanas) Win.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }
        public void Comprobar(IntPtr h) { Completa(h); }
        public bool Escondido { get { return oculto.Meta == 1; } }
        public int Cuantas { get { return apps.Count; } }
        public void Vidrio(string n) { aj.Estilo = n; Despertar(); }
        public void Opacidad(int v) { aj.Opaco = v; Despertar(); }
        public void AutoOcultar(bool v) { aj.Ocultar = v; Mostrar(); }
    }

    static partial class Programa
    {
        // El centro de control y la barra: como nace, sin y con musica, encima de un mando y con los dos temas.
        static void PruebaCentro(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); }; Action<string> barra = delegate(string n) { d.SuperiorDe.Cuadro(Path.Combine(dir, n + ".png")); };
            Action<string> clic = delegate(string id) { h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); }; Func<string> bien = delegate { return h.Abierta && h.Actual == d.CentroDe_ ? "abierto" : "cerrado"; };
            en(5000, delegate { barra("barra"); d.MusicaDe.Fingir("Canción de prueba con un nombre largo", "Grupo de prueba", 200, 60); d.PulsaArriba("control", 0); }); foreach (int ms in new[] { 90, 60, 60, 80 }) { string n = "nace-" + pasos.Count; en(ms, delegate { foto(n); }); }
            en(900, delegate { foto("oscuro"); log.AppendLine("Al abrir: " + bien() + ", botones " + h.Botones("").Count); foreach (string id in new[] { "wifi", "wifi-mas", "bluetooth", "musica-panel", "pausa", "portal", "ventanas", "proyectar", "tema", "recorte", "molestar", "brillo", "volumen", "sonido-mas", "reloj", "config", "mas" }) if (h.Sitio(id).IsEmpty) log.AppendLine("FALTA " + id); h.Mover(h.Sitio("volumen")); });
            en(500, delegate { foto("encima"); clic("molestar"); }); en(300, delegate { foto("molestar"); barra("barra-modo"); log.AppendLine("Encender No molestar: " + bien()); clic("molestar"); }); en(300, delegate { clic("tema"); }); en(700, delegate { foto("claro"); barra("barra-claro"); log.AppendLine("Tema claro: " + Grafico.Claro + ", " + bien()); clic("tema"); });
            en(500, delegate { log.AppendLine("De vuelta: " + !Grafico.Claro + ", " + bien()); clic("sonido-mas"); }); en(900, delegate { foto("sonido"); d.PulsaArriba("control", 0); }); en(900, delegate { clic("musica-panel"); }); en(900, delegate { foto("musica"); d.PulsaArriba("control", 0); }); en(900, delegate { clic("mas"); }); en(900, delegate { foto("mas"); h.Cerrar(); });
            en(90, delegate { foto("cierra"); }); en(700, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // El centro sobre colores vivos y sobre un fondo que cambia: las letras deben leerse siempre.
        static void PruebaLegible(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe;
            Color[][] c = { new[] { Color.FromArgb(255, 0, 70), Color.FromArgb(150, 0, 60) }, new[] { Color.FromArgb(255, 0, 60), Color.FromArgb(255, 170, 210) }, new[] { Color.FromArgb(255, 140, 0), Color.FromArgb(255, 220, 0) }, new[] { Color.FromArgb(0, 90, 255), Color.FromArgb(0, 200, 255) }, new[] { Color.FromArgb(0, 190, 90), Color.FromArgb(150, 0, 220) }, new[] { Color.White, Color.White }, new[] { Color.Black, Color.FromArgb(20, 24, 40) } }; int cual = 0;
            Form f = new Form(); f.FormBorderStyle = FormBorderStyle.None; f.ShowInTaskbar = false; f.StartPosition = FormStartPosition.Manual; Rectangle m = Screen.PrimaryScreen.Bounds; f.Bounds = new Rectangle(m.Right - 520, m.Top, 520, 900); f.Paint += delegate(object s, PaintEventArgs a) { using (System.Drawing.Drawing2D.LinearGradientBrush b = new System.Drawing.Drawing2D.LinearGradientBrush(f.ClientRectangle, c[cual][0], c[cual][1], 90f)) a.Graphics.FillRectangle(b, f.ClientRectangle); };
            en(4500, delegate { f.Show(); }); en(500, delegate { d.PulsaArriba("control", 0); }); for (int i = 0; i < c.Length; i++) { int k = i; en(500, delegate { cual = k; f.Invalidate(); }); en(700, delegate { h.Cuadro(Path.Combine(dir, "color" + k + ".png")); }); }
            en(400, delegate { h.Cerrar(); }); en(500, delegate { f.Close(); File.WriteAllText(Path.Combine(dir, "datos.txt"), "hecho"); d.Despedir(); }); Correr(pasos, log, dir);
        }
        // El cristal del dock sobre fondos distintos: claro, oscuro, con letras y con colores.
        static void PruebaCristal(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            int cual = 0; Form f = new Form(); f.FormBorderStyle = FormBorderStyle.None; f.ShowInTaskbar = false; f.StartPosition = FormStartPosition.Manual; f.Bounds = d.Zona;
            f.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics; Rectangle r = f.ClientRectangle; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; Color[][] c = { new[] { Color.White, Color.FromArgb(225, 235, 250) }, new[] { Color.FromArgb(16, 18, 26), Color.FromArgb(40, 34, 60) }, new[] { Color.FromArgb(250, 250, 250), Color.FromArgb(250, 250, 250) }, new[] { Color.FromArgb(30, 90, 200), Color.FromArgb(250, 120, 60) } };
                using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(r, c[cual][0], c[cual][1], 0f)) g.FillRectangle(b, r);
                if (cual == 2) using (Font t = new Font("Segoe UI", 15)) for (int y = 0; y < r.Height; y += 27) g.DrawString("El vidrio dobla lo que tiene detrás y deja leer casi todo lo que hay debajo, como una lente limpia. El vidrio dobla lo que tiene detrás y deja leer casi todo lo que hay debajo.", t, Brushes.Black, y % 54, y);
                if (cual == 3) for (int x = 0; x < r.Width; x += 90) using (Pen q = new Pen(x % 180 == 0 ? Color.Gold : Color.DeepPink, 16)) g.DrawBezier(q, x, r.Height, x + 160, r.Height - 160, x - 120, r.Height - 190, x + 60, 0);
            };
            en(6000, delegate { f.Show(); }); for (int i = 0; i < 4; i++) { int j = i; string n = new[] { "claro", "oscuro", "letras", "colores" }[i]; en(100, delegate { cual = j; f.Invalidate(); d.Salir(); }); en(900, delegate { d.Cuadro(Path.Combine(dir, n + ".png")); d.Mover(d.CentroDe(3)); }); en(900, delegate { d.Cuadro(Path.Combine(dir, n + "-encima.png")); }); }
            en(300, delegate { f.Close(); File.WriteAllText(Path.Combine(dir, "datos.txt"), "hecho"); d.Despedir(); }); Correr(pasos, log, dir);
        }
        public const string Firma = "Soluciones en tu Negocio"; public const string Nombre = "Vitral Dock"; // Unico lugar donde se cambia el nombre visible.
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--enviar") { AlPortal.Mandar(args[1], true); return; } if (args.Length == 2 && args[0] == "--musica") { Oyente.Correr(int.Parse(args[1])); return; }
            if (args.Length >= 2 && args[0] == "--vigilar") { Win.SetProcessDpiAwarenessContext((IntPtr)(-4)); Barra.Vigilar(int.Parse(args[1]), args.Length >= 3 && args[2] == "levantar", args.Length == 4 ? (IntPtr)long.Parse(args[3]) : IntPtr.Zero); return; }
            if (args.Length == 1 && args[0] == "--recuperar") { Win.SetProcessDpiAwarenessContext((IntPtr)(-4)); Acople.Reponer(); Encoge.Reponer(); Naciente.Reponer(); Barra.Devolver(); Pase.Reponer(AppDomain.CurrentDomain.BaseDirectory); try { Esquema.Quitar(AppDomain.CurrentDomain.BaseDirectory.TrimEnd((char)92)); } catch (Exception) { } return; }
            if (args.Length == 2 && args[0] == "--efectos") { Grafico.Apartar(args[1]); return; } // Al construirlo.
            if (args.Length == 2 && args[0] == "--parpadeo") { Parpadeo.Probar(args[1]); return; }
            if (args.Length == 2 && args[0] == "--teclado") { VentanaConTeclas(args[1]); return; }
            if (args.Length == 1 && args[0] == "--ventana") { VentanaDePrueba(); return; }
            if (args.Length == 2 && args[0] == "--icono") { IconoDePrueba(args[1]); return; }
            if (args.Length == 2 && args[0] == "--progreso") { Win.SetProcessDpiAwarenessContext((IntPtr)(-4)); VentanaConProgreso(args[1]); return; }
            if (args.Length == 2 && args[0] == "--copiado") { PruebaCopiado(args[1]); return; }
            bool nueva; using (Mutex uno = new Mutex(true, "VitralDock", out nueva))
            {
                if (!nueva) return;
                // Las pruebas abren y cierran su propio Mapa de caracteres: si ya hay uno, es de la persona y no se empieza.
                if (args.Length == 2 && Process.GetProcessesByName("charmap").Length > 0) { Directory.CreateDirectory(args[1]); File.WriteAllText(Path.Combine(args[1], "datos.txt"), "Cierra antes el Mapa de caracteres."); return; }
                // .NET apunta que funciones se usan al nacer y la vez siguiente las prepara en otro hilo.
                try { System.Runtime.ProfileOptimization.SetProfileRoot(AppDomain.CurrentDomain.BaseDirectory); System.Runtime.ProfileOptimization.StartProfile("arranque.perf"); } catch (Exception) { }
                Grafico.Adelantar(); Win.SetProcessDpiAwarenessContext((IntPtr)(-4));
                Application.EnableVisualStyles();
                // Al entrar en Windows se abre antes que nadie: espera a que el Explorador tenga su barra.
                if (args.Length == 1 && args[0] == "--inicio") for (int i = 0; i < 200 && Barra.Ventana == IntPtr.Zero; i++) Thread.Sleep(100);
                string dir = AppDomain.CurrentDomain.BaseDirectory; Dock d;
                // Un fallo suelto se apunta en error.txt y el dock sigue funcionando.
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Firme.Apuntar(e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Firme.Escribir("Fallo grave: " + e.ExceptionObject); };
                if (args.Length == 2) Memoria.Hitos = new List<string>(); Memoria.Hito("empieza"); Memoria.Delante(); try { d = new Dock(dir, args.Length == 2); }
                catch (Exception e) { File.WriteAllText(Path.Combine(dir, "error.txt"), e.ToString()); if (args.Length != 2) MessageBox.Show("No se pudo iniciar " + Nombre + ".\n" + e.Message, Nombre); return; }
                if (args.Length == 2 && args[0] == "--prueba") Prueba(d, args[1]);
                if (args.Length == 2 && args[0] == "--portapapeles") PruebaPortapapeles(d, args[1]);
                if (args.Length == 2 && args[0] == "--grupos") PruebaGrupos(d, args[1]);
                if (args.Length == 2 && args[0] == "--vistazo") PruebaVistazo(d, args[1]);
                if (args.Length == 2 && args[0] == "--estante") PruebaEstante(d, args[1]);
                if (args.Length == 2 && args[0] == "--insignias") PruebaInsignias(d, args[1]);
                if (args.Length == 2 && args[0] == "--widgets") PruebaWidgets(d, args[1]);
                if (args.Length == 2 && args[0] == "--proyectar") PruebaProyectar(d, args[1]);
                if (args.Length == 2 && args[0] == "--mas") PruebaMas(d, args[1]);
                if (args.Length == 2 && args[0] == "--carpetas") PruebaCarpetas(d, args[1]);
                if (args.Length == 2 && args[0] == "--carpetas2") PruebaCarpetas2(d, args[1]);
                if (args.Length == 2 && args[0] == "--leercarpetas") LeerCarpetas(d, args[1]);
                if (args.Length == 2 && args[0] == "--panorama") PruebaPanorama(d, args[1]);
                if (args.Length == 2 && args[0] == "--botones") PruebaBotones(d, args[1]);
                if (args.Length == 2 && args[0] == "--tema") PruebaTema(d, args[1]);
                if (args.Length == 2 && args[0] == "--conwindows") PruebaConWindows(d, args[1]);
                if (args.Length == 2 && args[0] == "--genio") PruebaGenio(d, args[1]);
                if (args.Length == 2 && args[0] == "--recorte") PruebaRecorte(d, args[1]);
                if (args.Length == 2 && args[0] == "--bandeja") PruebaBandeja(d, args[1]);
                if (args.Length == 2 && args[0] == "--ventanas") PruebaVentanas(d, args[1]);
                if (args.Length == 2 && args[0] == "--gasto") PruebaGasto(d, args[1]);
                if (args.Length == 2 && args[0] == "--indicador") PruebaIndicador(d, args[1]);
                if (args.Length == 2 && args[0] == "--avisos") PruebaAvisos(d, args[1]);
                if (args.Length == 2 && args[0] == "--estable") PruebaEstable(d, args[1]);
                if (args.Length == 2 && args[0] == "--estable2") PruebaEstable2(d, args[1]);
                if (args.Length == 2 && args[0] == "--menus") PruebaMenus(d, args[1]);
                if (args.Length == 2 && args[0] == "--encima") PruebaEncima(d, args[1]); if (args.Length == 2 && args[0] == "--ocultar") PruebaOcultar(d, args[1]); if (args.Length == 2 && args[0] == "--asiento") PruebaAsiento(d, args[1]); if (args.Length == 2 && args[0] == "--tirones") PruebaTirones(d, args[1]);
                if (args.Length == 2 && args[0] == "--fluidez") PruebaFluidez(d, args[1]);
                if (args.Length == 2 && args[0] == "--minimizar") PruebaMinimizar(d, args[1]);
                if (args.Length == 2 && args[0] == "--memoria") PruebaMemoria(d, args[1]);
                if (args.Length == 2 && args[0] == "--actualiza") PruebaActualiza(d, args[1]);
                if (args.Length == 2 && args[0] == "--ingles") PruebaIngles(d, args[1]);
                if (args.Length == 2 && args[0] == "--pase") PruebaPase(d, args[1]); if (args.Length == 2 && args[0] == "--sonidos") PruebaSonidos(d, args[1]);
                if (args.Length == 2 && args[0] == "--gemelo") PruebaGemelo(d, args[1]);
                if (args.Length == 2 && args[0] == "--bienvenida") PruebaBienvenida(d, args[1]);
                if (args.Length == 2 && args[0] == "--redes") PruebaRedes(d, args[1]);
                if (args.Length == 2 && args[0] == "--ancho") PruebaAncho(d, args[1]);
                if (args.Length == 2 && args[0] == "--letra") PruebaLetra(d, args[1]);
                if (args.Length == 2 && args[0] == "--vivo") PruebaVivo(d, args[1]);
                if (args.Length == 2 && args[0] == "--mezclador") PruebaMezclador(d, args[1]);
                if (args.Length == 2 && args[0] == "--citas") PruebaCitas(d, args[1]);
                if (args.Length == 2 && args[0] == "--apertura") PruebaApertura(d, args[1]);
                if (args.Length == 2 && args[0] == "--abrir") PruebaAbrir(d, args[1]);
                if (args.Length == 2 && args[0] == "--centro") PruebaCentro(d, args[1]); if (args.Length == 2 && args[0] == "--legible") PruebaLegible(d, args[1]);
                if (args.Length == 2 && args[0] == "--entradas") PruebaEntradas(d, args[1]); if (args.Length == 2 && args[0] == "--redondeo") PruebaEsquinas(d, args[1]); if (args.Length == 2 && args[0] == "--quitar") PruebaQuitar(d, args[1]); if (args.Length == 2 && args[0] == "--portal") PruebaPortal(d, args[1]); if (args.Length == 2 && args[0] == "--buscador") PruebaBuscador(d, args[1]); if (args.Length == 2 && args[0] == "--rafagas") PruebaRafagas(d, args[1]); if (args.Length == 2 && args[0] == "--menuwindows") PruebaEnviar(d, args[1]); if (args.Length == 2 && args[0] == "--granos") PruebaGranos(d, args[1]);
                if (args.Length == 2 && args[0] == "--cristal") PruebaCristal(d, args[1]);
                if (args.Length == 2 && args[0] == "--origen") PruebaOrigen(d, args[1]);
                if (args.Length == 2 && args[0] == "--fugas") PruebaFugas(d, args[1]);
                if (args.Length == 2 && args[0] == "--recorrido") PruebaRecorrido(d, args[1]);
                if (args.Length == 2 && args[0] == "--papelera") PruebaPapelera(d, args[1]);
                if (args.Length == 2 && args[0] == "--llamadas") PruebaLlamadas(d, args[1]);
                if (args.Length == 2 && args[0] == "--asomo") PruebaAsomo(d, args[1]);
                if (args.Length == 2 && args[0] == "--emergentes") PruebaEmergentes(d, args[1]);
                if (args.Length == 2 && args[0] == "--teclas") PruebaTeclas(d, args[1]);
                if (args.Length == 2 && args[0] == "--ajustes") PruebaAjustes(d, args[1]);
                if (args.Length == 2 && args[0] == "--arriba") PruebaArriba(d, args[1]);
                if (args.Length == 2 && args[0] == "--paneles") PruebaPaneles(d, args[1]);
                if (args.Length == 2 && args[0] == "--apps") PruebaApps(d, args[1]);
                if (args.Length == 2 && args[0] == "--barra") PruebaBarra(d, args[1]);
                if (args.Length == 2 && args[0] == "--funciones") Funciones(d, args[1]);
                d.EscucharCierre(); Application.Run(); d.Cerrar();
            }
        }
        static void Prueba(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); Process yo = Process.GetCurrentProcess();
            TimeSpan cpu = TimeSpan.Zero; int cuadros = 0; Stopwatch r = new Stopwatch();
            Action empezar = delegate { yo.Refresh(); cpu = yo.TotalProcessorTime; cuadros = d.Cuadros; r.Restart(); };
            Action<string> medir = delegate(string n) { yo.Refresh(); log.AppendLine(n + ": " + (d.Cuadros - cuadros) + " cuadros en " + r.Elapsed.TotalSeconds.ToString("0.0") + " s, CPU " + ((yo.TotalProcessorTime - cpu).TotalSeconds / r.Elapsed.TotalSeconds * 100).ToString("0.00") + " % de un nucleo, RAM " + yo.PrivateMemorySize64 / 1048576 + " MB; " + d.Datos()); };
            Func<string, string> f = delegate(string n) { return Path.Combine(dir, n + ".png"); };
            List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>();
            Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            foreach (int m in new[] { 200, 150, 120, 150 }) { string n = "0-entrada-" + pasos.Count; en(m, delegate { d.Cuadro(f(n)); }); }
            en(7000, delegate { d.Cuadro(f("1-reposo")); empezar(); });
            en(8000, delegate { medir("Reposo"); empezar(); d.Mover(d.CentroDe(Math.Min(1, d.Cuantas - 1))); });
            en(90, delegate { d.Cuadro(f("2-entrando")); });
            en(1000, delegate { d.Cuadro(f("3-encima")); medir("Al pasar el raton"); });
            Form claro = new Form(); claro.FormBorderStyle = FormBorderStyle.None; claro.ShowInTaskbar = false; claro.StartPosition = FormStartPosition.Manual; claro.Bounds = new Rectangle(d.Zona.X, d.Zona.Y + 60, d.Zona.Width, d.Zona.Height - 60);
            claro.Paint += delegate(object s, PaintEventArgs e) { using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(claro.ClientRectangle, Color.FromArgb(255, 236, 200), Color.FromArgb(170, 214, 255), 20f)) e.Graphics.FillRectangle(b, claro.ClientRectangle); for (int x = 0; x < claro.Width; x += 60) e.Graphics.FillEllipse(x % 120 == 0 ? Brushes.OrangeRed : Brushes.White, x, 80 + x % 7 * 14, 40, 40); };
            en(200, delegate { claro.Show(); }); en(400, delegate { d.Opacidad(0); }); en(200, delegate { d.Cuadro(f("4-claro")); d.Opacidad(100); }); en(200, delegate { d.Cuadro(f("4-opaco")); d.Opacidad(35); }); en(200, delegate { d.Cuadro(f("4-medio")); });
            foreach (string s_ in Estilo.Todos) { string n = s_; en(500, delegate { d.Vidrio(n); }); en(200, delegate { d.Cuadro(f("4-" + n)); }); }
            en(200, delegate { claro.Close(); d.Vidrio("Cristal"); d.Salir(); });
            en(1200, delegate { d.AutoOcultar(true); });
            en(1800, delegate { log.AppendLine("Oculto: " + d.Datos()); empezar(); });
            en(5000, delegate { medir("Oculto"); d.AutoOcultar(false); });
            en(1500, delegate { d.Cuadro(f("5-vuelve")); log.AppendLine("Vuelve: " + d.Datos()); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); Application.Exit(); });
            Correr(pasos, log, dir);
        }
        // Usa el Mapa de caracteres de Windows para comprobar abrir, minimizar, ordenar, quitar y cerrar.
        static void Funciones(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); const string N = "Mapa de prueba"; const MouseButtons I = MouseButtons.Left; Form tapa = null;
            List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>();
            Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Action<string> ver = delegate(string t) { log.AppendLine(t + ": " + d.Estado(N)); };
            Action clic = delegate { Point p = d.Sitio(N); d.Pulsar(p, I); d.Levantar(p, I); };
            en(1200, delegate { d.Anclar(Path.Combine(Environment.SystemDirectory, "charmap.exe"), N, null); });
            en(900, delegate { ver("Anclar"); clic(); });
            en(350, delegate { d.Cuadro(Path.Combine(dir, "rebote.png")); });
            en(2200, delegate { ver("Abrir"); clic(); });
            en(900, delegate { ver("Segundo clic"); clic(); });
            en(900, delegate { ver("Tercer clic"); d.Mover(d.Sitio(N)); });
            en(1300, delegate { log.AppendLine("Vistas: " + d.Vistas()); d.Cuadro(Path.Combine(dir, "panel.png")); Rectangle z = d.Zona; using (Bitmap b = new Bitmap(z.Width, z.Height)) { using (Graphics gr = Graphics.FromImage(b)) gr.CopyFromScreen(z.Location, Point.Empty, z.Size); b.Save(Path.Combine(dir, "minis.png")); } d.Mover(d.EnTarjeta(0, false)); });
            en(300, delegate { d.Cuadro(Path.Combine(dir, "panel2.png")); d.Pulsar(d.EnTarjeta(0, false), I); d.Levantar(d.EnTarjeta(0, false), I); });
            en(700, delegate { log.AppendLine("Elegir tarjeta: " + d.Vistas()); Point p = d.Sitio(N); d.Mover(p); d.Pulsar(p, I); d.Mover(new Point(p.X - 30, p.Y)); d.Mover(new Point(d.CentroDe(0).X - 40, p.Y)); });
            en(400, delegate { d.Cuadro(Path.Combine(dir, "arrastre.png")); Point p = d.CentroDe(0); d.Levantar(new Point(p.X - 40, p.Y), I); });
            en(700, delegate { ver("Mover al principio"); Point p = d.Sitio(N); d.Mover(p); d.Pulsar(p, I); d.Mover(new Point(p.X, p.Y - 60)); d.Mover(new Point(p.X, p.Y - 190)); });
            en(400, delegate { d.Cuadro(Path.Combine(dir, "quitar.png")); Point p = d.Sitio(N); d.Levantar(new Point(p.X, p.Y - 190), I); });
            en(700, delegate { ver("Quitar arrastrando"); d.Mover(d.Sitio(N)); });
            en(1200, delegate { d.Mover(d.EnTarjeta(0, true)); d.Cuadro(Path.Combine(dir, "equis.png")); d.Pulsar(d.EnTarjeta(0, true), I); d.Levantar(d.EnTarjeta(0, true), I); });
            en(1500, delegate { ver("Cerrar ventana"); tapa = new Form(); tapa.FormBorderStyle = FormBorderStyle.None; tapa.ShowInTaskbar = false; tapa.Opacity = .01; tapa.StartPosition = FormStartPosition.Manual; tapa.Bounds = Screen.PrimaryScreen.Bounds; tapa.Show(); tapa.Activate(); Win.SetForegroundWindow(tapa.Handle); });
            en(500, delegate { d.Comprobar(tapa.Handle); log.AppendLine("Pantalla completa: dock escondido " + d.Escondido); tapa.Close(); });
            en(700, delegate { d.Comprobar(Win.GetForegroundWindow()); log.AppendLine("Al salir: dock escondido " + d.Escondido); d.Menu(null); });
            en(900, delegate { Hoja h = d.HojaDe; h.Mover(h.Sitio("linea1")); h.Cuadro(null); h.Cuadro(Path.Combine(dir, "menu.png")); h.Mover(h.Sitio("linea0")); h.Pulsar(); h.Levantar(I); });
            en(900, delegate { d.HojaDe.Cuadro(Path.Combine(dir, "submenu.png")); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            en(180, delegate { d.Cuadro(Path.Combine(dir, "despedida.png")); });
            en(4000, delegate { log.AppendLine("NO SE CERRO"); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); Application.Exit(); });
            Correr(pasos, log, dir);
        }
        static void PruebaBarra(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>();
            Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Action<string> foto = delegate(string n) { Rectangle z = Screen.PrimaryScreen.Bounds; using (Bitmap b = new Bitmap(z.Width / 2, z.Height / 2)) { using (Bitmap c = new Bitmap(z.Width, z.Height)) { using (Graphics gr = Graphics.FromImage(c)) gr.CopyFromScreen(z.Location, Point.Empty, z.Size); using (Graphics gr = Graphics.FromImage(b)) gr.DrawImage(c, 0, 0, b.Width, b.Height); } b.Save(Path.Combine(dir, n + ".png")); } };
            en(2600, delegate { log.AppendLine("Al abrir: " + d.Barras() + "; estado: " + d.Estados()); d.Cuadro(Path.Combine(dir, "dock.png")); d.Mover(d.SitioEstado(2)); });
            en(600, delegate { d.Cuadro(Path.Combine(dir, "volumen.png")); d.Salir(); });
            foreach (string s in new[] { "Buscar", "Notificaciones" })
            {
                string n = s; en(500, delegate { d.Pulsa(n); });
                en(1300, delegate { log.AppendLine(n + ": " + d.Barras()); foto(n); Barra.Teclas(0x1B); });
            }
            en(700, delegate { d.Pulsa("Bandeja"); });
            en(900, delegate { log.AppendLine("Bandeja: " + d.Barras() + ", panel abierto " + d.HojaDe.Abierta); d.HojaDe.Cerrar(); });
            en(900, delegate { log.AppendLine("Despues: " + d.Barras() + ", dock escondido " + d.Escondido); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
        // Barra superior y musica. No pausa ni cambia lo que este sonando.
        static void PruebaArriba(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Process yo = Process.GetCurrentProcess(); TimeSpan cpu = TimeSpan.Zero; int cd = 0, cs = 0; Form f = null; Process propio = null;
            Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Func<string, string> r = delegate(string n) { return Path.Combine(dir, n + ".png"); };
            en(6000, delegate { Win.RECT a = Barra.Area(); d.SuperiorDe.Cuadro(r("barra")); d.Cuadro(r("dock")); log.AppendLine("Zona libre: de " + a.T + " a " + a.B + "; musica: hay " + d.MusicaDe.Hay + ", sonando " + d.MusicaDe.Sonando + ", titulo de " + d.MusicaDe.Titulo.Length + " letras, caratula " + (d.MusicaDe.Caratula.Ver != IntPtr.Zero) + ", fallo <" + d.MusicaDe.Fallo + ">"); yo.Refresh(); cpu = yo.TotalProcessorTime; cd = d.Cuadros; cs = d.SuperiorDe.Cuadros; });
            en(8000, delegate { yo.Refresh(); log.AppendLine("Reposo 8 s: CPU " + ((yo.TotalProcessorTime - cpu).TotalSeconds / 8 * 100).ToString("0.00") + " % de un nucleo, RAM " + yo.PrivateMemorySize64 / 1048576 + " MB, cuadros dock " + (d.Cuadros - cd) + ", barra " + (d.SuperiorDe.Cuadros - cs)); d.PulsaArriba("control", 0); });
            en(1300, delegate { d.HojaDe.Cuadro(r("centro")); log.AppendLine("Centro abierto " + d.HojaDe.Abierta + ", con teclado " + d.HojaDe.TieneFoco); if (d.MusicaDe.Hay) d.PulsaArriba("musica", d.SuperiorDe.CentroDe("musica")); });
            Func<bool> mia = delegate { return d.MusicaDe.Titulo == "Canción de prueba"; }; Action<string> clic = delegate(string id) { Hoja h = d.HojaDe; h.Mover(h.Sitio(id)); h.Pulsar(); h.Levantar(MouseButtons.Left); };
            en(1300, delegate { if (d.MusicaDe.Hay) { d.HojaDe.Cuadro(r("musica")); d.SuperiorDe.Cuadro(r("pildora")); } if (mia()) clic("pausa"); });
            en(1200, delegate { if (mia()) { log.AppendLine("Pausa: sonando " + d.MusicaDe.Sonando); clic("avance"); } });
            en(1200, delegate { if (mia()) { log.AppendLine("Avance a la mitad: segundo " + (int)d.MusicaDe.Segundos); clic("pausa"); } });
            en(1200, delegate { if (mia()) log.AppendLine("Seguir: sonando " + d.MusicaDe.Sonando + ", fallo <" + d.MusicaDe.Fallo + ">"); d.PulsaArriba("logo", d.SuperiorDe.CentroDe("logo")); });
            en(1100, delegate { d.HojaDe.Cuadro(r("logo")); d.HojaDe.Cerrar(); propio = Process.Start("charmap.exe"); });
            en(2000, delegate { log.AppendLine("Nombre activo: " + (d.SuperiorDe.Nombre() == "Escritorio" ? "Escritorio" : "aplicacion")); d.PulsaArriba("ventana", d.SuperiorDe.CentroDe("ventana")); });
            en(1100, delegate { d.HojaDe.Cuadro(r("ventana")); d.HojaDe.Cerrar(); f = new Form(); f.Text = "Prueba de ventana"; f.ShowInTaskbar = false; f.Show(); Win.Acomodar(f.Handle, .5, .5); });
            en(500, delegate { Win.RECT b; Win.GetWindowRect(f.Handle, out b); log.AppendLine("Mitad derecha: " + b.L + "," + b.T + " a " + b.R + "," + b.B); f.WindowState = FormWindowState.Maximized; });
            en(500, delegate { Win.RECT b; Win.GetWindowRect(f.Handle, out b); log.AppendLine("Maximizada: " + b.L + "," + b.T + " a " + b.R + "," + b.B); f.WindowState = FormWindowState.Normal; f.FormBorderStyle = FormBorderStyle.None; f.Bounds = Screen.PrimaryScreen.Bounds; f.Opacity = .01; });
            en(400, delegate { d.Comprobar(f.Handle); log.AppendLine("Pantalla completa: barra visible " + d.SuperiorDe.Visible); f.Close(); });
            en(700, delegate { d.Comprobar(Win.GetForegroundWindow()); log.AppendLine("Al salir: barra visible " + d.SuperiorDe.Visible); propio.CloseMainWindow(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
        // Abre el menu y el centro de control. No cambia Wi-Fi, volumen ni brillo: solo vuelve a escribir su valor actual.
        static void PruebaPaneles(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Process yo = Process.GetCurrentProcess();
            Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Action<string> foto = delegate(string n) { d.HojaDe.Cuadro(Path.Combine(dir, n + ".png")); };
            Action<string> clic = delegate(string id) { Hoja h = d.HojaDe; h.Mover(h.Sitio(id)); h.Pulsar(); h.Levantar(MouseButtons.Left); };
            en(7000, delegate { yo.Refresh(); log.AppendLine("Aplicaciones: " + d.MenuDe.Total + ", con icono " + d.MenuDe.ConIcono + ", RAM " + yo.PrivateMemorySize64 / 1048576 + " MB"); d.Pulsa("Inicio"); });
            foreach (int m in new[] { 130, 80, 120 }) { string n = "a-abre-" + pasos.Count; en(m, delegate { foto(n); }); }
            en(900, delegate { foto("b-menu"); log.AppendLine("Menu abierto " + d.HojaDe.Abierta + ", recibe el teclado " + d.HojaDe.TieneFoco); if (d.HojaDe.TieneFoco) foreach (byte k in new byte[] { 0x4D, 0x41, 0x50, 0x41 }) Barra.Teclas(k); else foreach (char c in "mapa") d.MenuDe.Letra(c); });
            en(600, delegate { foto("c-busca"); log.AppendLine("Buscar <" + d.MenuDe.Busqueda + ">: " + d.MenuDe.Visibles + ", primera " + d.MenuDe.Primera); d.MenuDe.Rueda(0); clic("mas"); });
            en(300, delegate { foto("d-mas"); log.AppendLine("Menú de los tres puntos: " + d.MenuDe.ConMenu); clic("fuera"); }); en(300, delegate { log.AppendLine("Clic fuera lo cierra: " + !d.MenuDe.ConMenu); clic("app0"); });
            en(2500, delegate { log.AppendLine("Lanzar: menu abierto " + d.HojaDe.Abierta + "; Mapa de caracteres " + d.Estado("Mapa de caracteres")); d.CerrarApp("Mapa de caracteres"); d.Pulsa("Inicio"); });
            en(900, delegate { StringBuilder c = new StringBuilder("Categorias:"); foreach (string s in d.MenuDe.Categorias()) { d.MenuDe.Elegir(s); c.Append(" " + s + " " + d.MenuDe.Visibles); } d.MenuDe.Elegir("Todas"); log.AppendLine(c.ToString()); clic("cat-Juegos"); });
            en(700, delegate { foto("h-juegos"); log.AppendLine("Clic en Juegos: " + d.MenuDe.Categoria + ", " + d.MenuDe.Visibles); d.MenuDe.Letra('c'); log.AppendLine("Buscar dentro mira en todas: " + d.MenuDe.Visibles); d.MenuDe.Letra((char)8); d.HojaDe.Cuadro(null); clic("cat-Juegos"); log.AppendLine("Otro clic la quita: " + d.MenuDe.Categoria); });
            en(500, delegate { d.MenuDe.Rueda(-600); });
            en(700, delegate { foto("e-baja"); d.Pulsa("Volumen"); });
            en(110, delegate { foto("f-cambia"); });
            en(1500, delegate { foto("g-centro"); Centro c = d.CentroDe_; log.AppendLine("Centro: volumen " + c.Volumen + ", brillo " + c.Luz + ", Wi-Fi " + (c.Wifi == null ? "no hay" : c.Wifi.State.ToString()) + ", Bluetooth " + (c.Azul == null ? "no hay" : c.Azul.State.ToString()) + ", fallo <" + c.Fallo + ">"); bool m; int v = Sonido.Leer(out m), b; log.AppendLine("Escribir el mismo volumen: " + Sonido.Poner(v) + ", queda " + Sonido.Leer(out m) + "; mismo brillo: " + Brillo.Probar(d.MonitorDe, out b)); });
            en(300, delegate { d.Pulsa("Volumen"); });
            Func<string> como = delegate { return "menu abierto " + d.HojaDe.Abierta + ", con teclado " + d.HojaDe.TieneFoco + ", al frente " + Win.Clase(Win.GetForegroundWindow()); };
            en(900, delegate { TeclaWin.Simular(0x5B); });
            en(900, delegate { log.AppendLine("Tecla Windows: " + como()); if (d.HojaDe.TieneFoco) TeclaWin.Simular(0x43); });
            en(400, delegate { log.AppendLine("Escribir C: <" + d.MenuDe.Busqueda + ">"); TeclaWin.Simular(0x5B); });
            en(900, delegate { log.AppendLine("Otra vez: " + como()); TeclaWin.Simular(0x5B, 0x7C); });
            en(900, delegate { log.AppendLine("Windows + otra tecla: " + como()); });
            en(300, delegate { log.AppendLine("Cerrado: abierta " + d.HojaDe.Abierta + ", terminado " + (d.HojaDe.Actual == null)); yo.Refresh(); log.AppendLine("RAM " + yo.PrivateMemorySize64 / 1048576 + " MB"); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
        static void Correr(List<KeyValuePair<int, Action>> pasos, StringBuilder log, string dir)
        {
            int i = 0; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = pasos[0].Key;
            t.Tick += delegate
            {
                t.Stop();
                try { pasos[i++].Value(); } catch (Exception e) { File.WriteAllText(Path.Combine(dir, "datos.txt"), log + e.ToString()); Application.Exit(); return; }
                if (i < pasos.Count) { t.Interval = pasos[i].Key; t.Start(); }
            };
            t.Start();
        }
    }
}
