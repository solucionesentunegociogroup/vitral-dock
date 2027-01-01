using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Avisos que aparecen unos segundos bajo la barra superior. Con el raton encima no se van.
    sealed class Emergentes : Contenido
    {
        sealed class Uno { public Aviso A; public double Queda; public Muelle Ver = new Muelle(0, 240, 31); }
        readonly double e; readonly Func<Aviso, Textura> icono; readonly Action original; readonly Func<bool> hayOriginal; readonly List<Uno> lista = new List<Uno>(); readonly Timer reloj = new Timer(); public double Segundos = 6;
        public Emergentes(double escala, Func<Aviso, Textura> icono, Func<bool> hayOriginal, Action original)
        {
            e = escala; this.icono = icono; this.hayOriginal = hayOriginal; this.original = original; reloj.Interval = 200;
            reloj.Tick += delegate { if (!H.ConRaton) { foreach (Uno u in lista) if (!u.A.Urgente) u.Queda -= .2; if (lista.RemoveAll(delegate(Uno u) { return u.Queda <= 0; }) > 0) Revisar(); } };
        }
        public int Cuantos { get { return lista.Count; } }
        public string Resumen { get { string s = ""; foreach (Uno u in lista) s += "[" + u.A.Cuerpo + (u.A.Urgente ? ", urgente" : "") + ", quedan " + u.Queda.ToString("0.0") + "]"; return s; } }
        // Las llamadas y las alarmas van arriba y no caducan.
        public void Anadir(Aviso a) { if (lista.Count == 0) dibujados.Clear(); Uno u = new Uno(); u.A = a; u.Queda = Segundos; u.Ver.Meta = 1; Meter(u); int i = lista.Count - 1; if (lista.Count > 3 && !lista[i].A.Urgente) lista.RemoveAt(i); reloj.Start(); }
        void Meter(Uno u) { int i = 0; if (!u.A.Urgente) while (i < lista.Count && lista[i].A.Urgente) i++; lista.Insert(i, u); }
        public List<Aviso> Urgentes { get { List<Aviso> l = new List<Aviso>(); foreach (Uno u in lista) if (u.A.Urgente) l.Add(u.A); return l; } }
        public void Retirar(Aviso a) { if (lista.RemoveAll(delegate(Uno u) { return u.A == a; }) > 0) Revisar(); }
        public void SoloUrgentes() { if (lista.RemoveAll(delegate(Uno u) { return !u.A.Urgente; }) > 0) Revisar(); }
        public List<string[]> Textos { get { return lista.ConvertAll<string[]>(delegate(Uno u) { return new[] { u.A.Titulo, u.A.Cuerpo }; }); } }
        public bool Ensena(Aviso a) { return lista.Exists(delegate(Uno u) { return u.A == a; }); } public void Sacar(Aviso a) { lista.RemoveAll(delegate(Uno u) { return u.A == a; }); }
        public void Vaciar() { lista.Clear(); reloj.Stop(); }
        void Quitar(Uno u) { lista.Remove(u); Revisar(); }
        List<Uno> dibujados = new List<Uno>(); // Lo que se ve: los de la lista y los que se estan yendo.
        void Revisar() { if (lista.Count == 0) { reloj.Stop(); H.Cerrar(); } else H.Despertar(); }
        public Action<string> Abrir; public Action<Aviso, int> Pulsa; public Action<Aviso> Aparta, AbreUrgente; public Action Responder;
        public void SinBotones() { if (lista.RemoveAll(delegate(Uno u) { return u.A.Urgente && u.A.Propio == null; }) > 0) Revisar(); foreach (Uno u in lista) if (u.A.Propio == null) { u.A.Botones.Clear(); u.A.Opciones.Clear(); u.A.Responde = false; } if (H != null && H.Abierta) H.Despertar(); }
        static bool Tiene(Aviso a) { return a.Responde || a.Botones.Count > 0; }
        static double Cuerpo(Aviso a) { return a.Urgente ? Math.Max(80, 64 + 17 * a.Lineas.Count) : Math.Max(66, 56 + 17 * a.Lineas.Count); }
        static double Mide(Aviso a) { return Cuerpo(a) + (Tiempos(a) ? 36 : 0) + (Tiene(a) ? a.Urgente ? 50 : 38 : 0); }
        static bool Tiempos(Aviso a) { return !a.Responde && a.Opciones.Count > 1; }

        // ---------- Llamadas y alarmas ----------
        static readonly float[] Verde = { .18f, .72f, .36f }, Rojo = { .92f, .28f, .27f }, Naranja = { 1f, .58f, .10f }, Azul = { .04f, .48f, 1f }; double late;
        static bool Empieza(string s, string[] l) { s = s.ToLowerInvariant(); foreach (string q in l) if (s.StartsWith(q)) return true; return false; }
        static bool Contesta(string s) { return Empieza(s, new[] { "contestar", "responder", "aceptar", "atender", "unirse", "vídeo", "video", "audio", "answer", "accept", "join" }); }
        static bool Cuelga(string s) { return Empieza(s, new[] { "colgar", "rechazar", "declinar", "ignorar", "decline", "reject", "hang", "ignore" }); }
        static bool Pospone(string s) { return Empieza(s, new[] { "posponer", "aplazar", "repetir", "snooze" }); }
        static bool Apaga(string s) { return Empieza(s, new[] { "descartar", "detener", "parar", "apagar", "cerrar", "dismiss", "stop" }); }
        public static string Clase(Aviso a)
        {
            if (!a.Urgente) return ""; bool c = false, r = false, p = Tiempos(a); foreach (string s in a.Botones) { c |= Contesta(s); r |= Cuelga(s); p |= Pospone(s); }
            return c && r && !p ? "llamada" : p ? "alarma" : "importante";
        }
        static float[] Tono(Aviso a) { string c = Clase(a); return c == "llamada" ? Verde : c == "alarma" ? Naranja : Azul; }
        static string Corto(string s) { return s.Replace(" minutos", " min").Replace(" minuto", " min").Replace(" minutes", " min").Replace(" horas", " h").Replace(" hora", " h").Replace(" hours", " h").Replace(" hour", " h"); }
        // Los tiempos para posponer: seis a la vista como mucho, alrededor del elegido.
        void Chapas(Aviso a, double x, double y, double w, double op)
        {
            int n = Math.Min(6, a.Opciones.Count), d = Math.Max(0, Math.Min(a.Opciones.Count - n, a.Elegida - 2)); double hueco = 5 * e, bw = (w - hueco * (n - 1)) / n, h = 27 * e;
            for (int i = 0; i < n; i++) { int q = d + i; bool si = q == a.Elegida; H.Fondo(x, y, bw, h, h / 2, (si ? .95 : .12) * op, si ? Tono(a) : null); H.Boton("tiempo" + a.Id + "-" + q, x, y, bw, h, h / 2, 0, op, delegate { a.Elegida = q; H.Despertar(); }); H.Texto(Corto(a.Opciones[q]), 11.5, bw - 6 * e, x + bw / 2, y + h / 2, .5, op); x += bw + hueco; }
        }
        void Grandes(Uno u, double x, double y, double w, double op)
        {
            Aviso a = u.A; bool llama = Clase(a) == "llamada"; int n = Math.Min(3, a.Botones.Count); double hueco = 8 * e, bw = (w - hueco * (n - 1)) / n, h = 38 * e;
            for (int i = 0; i < n; i++)
            {
                int q = i; string s = a.Botones[i]; bool cuelga = llama && Cuelga(s), contesta = llama && !cuelga && Contesta(s), para = !llama && Apaga(s); float[] c = cuelga ? Rojo : contesta ? Verde : para ? Tono(a) : null; string dibujo = cuelga ? "\uE778" : contesta ? s.ToLowerInvariant().StartsWith("v") ? "\uE714" : "\uE717" : Pospone(s) ? "\uE823" : "";
                H.Fondo(x, y, bw, h, h / 2, (c == null ? .16 : .95) * op, c); H.Boton("accion" + a.Id + "-" + i, x, y, bw, h, h / 2, 0, op, delegate { Pulsa(a, q); Quitar(u); });
                double tw = H.Medida(s, 13, bw - 50 * e), tx = x + bw / 2; if (dibujo != "") { double t0 = tx - (tw + 21 * e) / 2; H.Simbolo(dibujo, 14, t0 + 7 * e, y + h / 2, op); tx = t0 + 21 * e + tw / 2; } H.Texto(s, 13, bw - 50 * e, tx, y + h / 2, .5, op); x += bw + hueco;
            }
        }
        void Fila(Uno u, double x, double y, double w, double op)
        {
            Aviso a = u.A; int n = a.Responde ? 1 : Math.Min(3, a.Botones.Count); double hueco = 7 * e, bw = (w - hueco * (n - 1)) / n, h = 28 * e;
            for (int i = 0; i < n; i++) { int q = i; H.Boton("accion" + a.Id + "-" + i, x, y, bw, h, h / 2, .15, op, delegate { if (a.Responde) Responder(); else { Pulsa(a, q); Quitar(u); } }); H.Texto(a.Responde ? "Responder" : a.Botones[i], 12, bw - 16 * e, x + bw / 2, y + h / 2, .5, op); x += bw + hueco; }
        }
        public override double Ancho { get { return 372 * e; } }
        public override double Alto { get { double s = 0; foreach (Uno u in lista) s += Mide(u.A); return Math.Max(66, s) * e; } }
        public override double Esquina { get { return 24; } }
        public override bool Continuo { get { return true; } }
        public override void AlCerrar() { Vaciar(); }
        // El icono late mientras suena; pasado un minuto se queda quieto para no gastar.
        public override bool Paso(double dt) { bool v = false, urge = false; foreach (Uno u in lista) { v |= u.Ver.Paso(dt); urge |= u.A.Urgente; } if (lista.Count > 0) foreach (Uno u in dibujados) if (!lista.Contains(u)) { u.Ver.Meta = 0; u.Ver.Paso(dt); v = true; } if (!urge) late = 0; else if (late < 60) { late += dt; v = true; } return v; }
        public override void Pintar(double x, double y, double op)
        {
            H.G.Recortar(new Rectangle((int)x, (int)y, (int)Ancho, (int)Math.Ceiling(H.AltoAhora))); double W = Ancho; int n = 0;
            if (lista.Count > 0) { List<Uno> l = new List<Uno>(lista); for (int i = 0; i < dibujados.Count; i++) if (!lista.Contains(dibujados[i]) && dibujados[i].Ver.X > .02) l.Insert(Math.Min(i, l.Count), dibujados[i]); dibujados = l; } // Al irse el ultimo se sigue viendo mientras el panel se apaga.
            foreach (Uno q in dibujados)
            {
                Uno u = q; Aviso a = u.A; double A = Mide(a) * e, o = op * Math.Max(0, Math.Min(1, u.Ver.X)), k = (a.Urgente ? 48 : 38) * e, tx = x + 28 * e + k, tw = W - 46 * e - k, baja = (a.Urgente ? 4 : 0) * e; string id = "globo" + a.Id; bool en = H.Encima(id) || H.Encima("cierra" + a.Id) || H.Encima("original"); double B = Cuerpo(a) * e; for (int i = 0; i < 3; i++) en |= H.Encima("accion" + a.Id + "-" + i); for (int i = 0; i < a.Opciones.Count; i++) en |= H.Encima("tiempo" + a.Id + "-" + i);
                int antesDe = H.Zonas.Count; double sitio = lista.Count == 0 || dibujados.Count == 1 ? 1 : Math.Max(0, Math.Min(1, u.Ver.X)); // Cuanto hueco ocupa ya: los demas se apartan a la vez.
                if (n++ > 0) H.Fondo(x + 16 * e, y, W - 32 * e, Math.Max(1, e), 1.01, .14 * op, null);
                H.Boton(id, x + 5 * e, y + 5 * e, W - 10 * e, A - 10 * e, 19 * e, 0, .6 * o, delegate { if (a.Urgente) { AbreUrgente(a); Quitar(u); return; } H.Cerrar(); if (a.AppId != "") Abrir(a.AppId); });
                if (a.Urgente) for (int i = 0; i < 2; i++) { double f = (late * .75 + i * .5) % 1, cx = x + 16 * e + k / 2, cy = y + B / 2 + 2 * e; H.Brillo(cx, cy, k * (.62 + .62 * f), Tono(a), .75 * (1 - f) * o); }
                Textura ic = icono(a); if (ic.Ver != IntPtr.Zero) H.G.Pieza(ic, x + 16 * e, y + B / 2 - k / 2, k, k, 0, o, 1); else { H.Fondo(x + 16 * e, y + B / 2 - k / 2, k, k, 11 * e, .16 * o, null); H.Simbolo("\uEA8F", 18, x + 16 * e + k / 2, y + B / 2, .9 * o); } double fy = y + B - 1 * e; if (Tiempos(a)) { Chapas(a, x + 16 * e, fy, W - 32 * e, o); fy += 36 * e; } if (Tiene(a)) { if (a.Urgente) Grandes(u, x + 14 * e, fy, W - 28 * e, o); else Fila(u, tx, fy, tw, o); }
                H.Texto(a.App == "" ? "Aviso" : a.App, 11, 200 * e, tx, y + 17 * e + baja, 0, .62 * o); H.Texto(a.Titulo, a.Urgente ? 15.5 : 13.5, tw, tx, y + 36 * e + baja, 0, o); for (int i = 0; i < a.Lineas.Count; i++) H.Texto(a.Lineas[i], 12, tw, tx, y + (55 + 17 * i) * e + baja * 1.4, 0, .8 * o);
                double z = 24 * e, bx = x + W - z - 9 * e, by = y + 7 * e;
                if (!en) H.Texto(a.Urgente ? Clase(a) : "ahora", 11, 80 * e, x + W - 16 * e, y + 17 * e + baja, 1, .55 * o);
                else
                {
                    H.Boton("cierra" + a.Id, bx, by, z, z, z / 2, .14, o, delegate { if (a.Urgente) Aparta(a); Quitar(u); }); H.Simbolo("\uE711", 10, bx + z / 2, by + z / 2, o);
                    // Algunos avisos traen botones o respuesta: solo los tiene el de Windows.
                    if (n == 1 && hayOriginal()) { bx -= 92 * e; H.Boton("original", bx, by, 86 * e, z, z / 2, .14, o, original); H.Texto("Ver original", 11, 90 * e, bx + 43 * e, by + z / 2, .5, o); }
                }
                if (lista.Count > 0 && !lista.Contains(u)) H.Zonas.RemoveRange(antesDe, H.Zonas.Count - antesDe); // El que se va ya no se puede pulsar.
                y += A * sitio;
            }
            H.G.Recortar(Rectangle.Empty);
        }
    }

    // Oculta el aviso de Windows nada mas anunciarse, en un hilo propio: aunque el dock este ocupado dibujando, llega antes de que se vea (unos 190 ms).
    static class Guardia
    {
        public static bool Activa = true; static Func<bool> toca; static Win.EventoProc oye; static uint suyo; static IntPtr dejada; static double tope; // dejada: la que se ha devuelto a proposito.
        public static void Empezar(Func<bool> cuando, double alto)
        {
            if (toca != null) return; toca = cuando; tope = alto; oye = Firme.Oye(Oir);
            System.Threading.Thread t = new System.Threading.Thread(delegate() { Win.SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, oye, 0, 0, 2); Win.SetWinEventHook(0x8017, 0x8018, IntPtr.Zero, oye, 0, 0, 2); Application.Run(); });
            t.IsBackground = true; t.Priority = System.Threading.ThreadPriority.Highest; t.Start();
        }
        public static void Dejar(IntPtr h) { dejada = h; }
        static void Oir(IntPtr g, uint ev, IntPtr h, int obj, int hijo, uint hilo, uint ms)
        {
            if (obj != 0 || h == IntPtr.Zero) return; if (ev == 0x8017) { if (h == dejada) dejada = IntPtr.Zero; return; }
            if (!Activa || h == dejada || Win.Clase(h) != "Windows.UI.Core.CoreWindow") return; uint pid; Win.GetWindowThreadProcessId(h, out pid);
            if (pid != suyo) { if (!Win.Exe(h).EndsWith("ShellExperienceHost.exe", StringComparison.OrdinalIgnoreCase)) return; suyo = pid; }
            Win.RECT r; if (toca() && Win.GetWindowRect(h, out r) && r.B - r.T < tope) Win.ShowWindow(h, 0);
        }
    }

    sealed partial class Dock
    {
        Hoja globo; Emergentes emergentes; IntPtr ventanita; bool ventanitaViva, ventanitaOculta, conVidrio, dudoso, olvidada, devuelta; DateTime ocultaDesde; uint pidAvisos; int segundosAviso = 5; readonly Timer cuidar = new Timer();
        public Hoja GloboDe { get { return globo; } }
        public Emergentes EmergentesDe { get { return emergentes; } }
        public IntPtr VentanitaDe { get { return ventanita; } } public string ComoVa { get { return " [viva " + ventanitaViva + ", oculta " + ventanitaOculta + ", devuelta " + devuelta + ", dudoso " + dudoso + "]"; } } public bool VentanitaSeVe { get { return ventanitaViva && Win.IsWindowVisible(ventanita); } }
        void PrepararGlobo()
        {
            int s; if (Win.SystemParametersInfo(0x2016, 0, out s, 0) && s > 0) segundosAviso = Math.Min(s, 60);
            globo = new Hoja(g, escala, animar, Simulado, delegate { return Estilo.De(aj); }, Empujar); globo.ZonaW = 860; globo.ZonaH = 560;
            emergentes = new Emergentes(escala, avisos.IconoDe, delegate { return ventanitaOculta && ventanitaViva; }, delegate { Devolver(); globo.Cerrar(); }); emergentes.Segundos = segundosAviso - .3; emergentes.Responder = delegate { Devolver(); globo.Cerrar(); }; emergentes.Pulsa = PulsarBoton; emergentes.Aparta = ApartarUrgente; emergentes.Abrir = avisos.Abrir = AbrirDeAviso; emergentes.AbreUrgente = AbrirUrgente; Programa.Avisar = Decir;
            avisos.TrasLeer = Emerger; Guardia.Empezar(delegate { return !cerrando && (aj.NoMolestar || aj.AvisosVidrio && aj.OcultarAvisos); }, monitor.Height * .45); cuidar.Interval = 500; cuidar.Tick += delegate { Cuidar(); };
        }
        // Windows muestra cada aviso en una ventanita del proceso ShellExperienceHost: verla salir es la senal. Asi se respeta No molestar.
        bool Emergente(uint ev, IntPtr h)
        {
            if (globo == null) return false;
            // Tambien si el dock se acaba de abrir y la ventanita venia oculta de antes: entonces solo se anuncia asi, y el aviso no salia en ningun lado.
            bool vuelve = ev == 0x8002 && !ventanitaViva && (h == ventanita || !Win.IsWindow(ventanita) && !Programa.Tapada(h)); if (h == ventanita && ev != 0x8018 && !vuelve) { if (ev == 0x8017) { ventanitaViva = ventanitaOculta = false; emergentes.SinBotones(); cuidar.Stop(); avisos.Deprisa(false); } else if (ventanitaOculta) Win.ShowWindow(h, 0); return true; }
            if (ev != 0x8018 && !vuelve || Win.Clase(h) != "Windows.UI.Core.CoreWindow") return false;
            uint pid; Win.GetWindowThreadProcessId(h, out pid); if (pid != pidAvisos) { if (!Win.Exe(h).EndsWith("ShellExperienceHost.exe", StringComparison.OrdinalIgnoreCase)) return false; pidAvisos = pid; }
            ventanita = h; ventanitaViva = true; vacia = 0; sinLeer.Clear(); ventanitaOculta = conVidrio = dudoso = olvidada = devuelta = false; if (aj.NoMolestar) { conVidrio = true; Tapar(); avisos.Deprisa(true); cuidar.Start(); return true; } if (aj.AvisosVidrio) { if (PuedeSalir) Tapar(); avisos.Deprisa(true); cuidar.Start(); } return true;
        }
        void Emerger()
        {
            if (!ventanitaViva || cerrando) return; if (devuelta) { SiguenDejados(); return; } if (!aj.AvisosVidrio) { dudoso = true; return; }
            List<Aviso> l = avisos.Recientes(); if (l.Count == 0) return; conVidrio = true; foreach (Aviso a in l) a.Mostrado = true;
            // Con el calendario abierto el aviso ya se ve en su lista. Junto a otro panel, sale a su izquierda.
            if (aj.NoMolestar || HojaAbierta && hoja.Actual == avisos) { Tapar(); foreach (Aviso a in l) BuscarBotones(a, 4, true); return; } Tapar(); foreach (Aviso a in l) BuscarBotones(a, 4, false);
        }
        void AbrirGlobo()
        {
            double cx = CentroGlobo(); if (globo.Abierta) globo.Despertar(); else globo.Abrir(emergentes, cx, TopeGlobo, monitor, true, false);
        }
        double TopeGlobo { get { return monitor.Top + (BarraVisible ? superior.Alto : 0) + 8 * escala; } }
        double CentroGlobo()
        {
            double cx = monitor.Right - emergentes.Ancho / 2 - 12 * escala; if (HojaAbierta && hoja.DesdeArriba && hoja.PanelDe.Right > cx - emergentes.Ancho / 2 && hoja.PanelDe.Left < monitor.Right) cx = Math.Max(monitor.Left + emergentes.Ancho / 2 + 12 * escala, hoja.PanelDe.Left - emergentes.Ancho / 2 - 12 * escala);
            return cx;
        }
        bool PuedeSalir { get { return aj.AvisosVidrio && !aj.NoMolestar && !cerrando; } }
        // Se oculta nada mas aparecer, para que no parpadee. El centro de notificaciones es del mismo proceso, pero mucho mas alto: ese nunca se oculta.
        void Tapar()
        {
            Win.RECT r; if (!devuelta && (aj.OcultarAvisos || aj.NoMolestar) && Win.GetWindowRect(ventanita, out r) && r.B - r.T < monitor.Height * .45) { ventanitaOculta = true; ocultaDesde = DateTime.UtcNow; Win.ShowWindow(ventanita, 0); }
        }
        // Mientras la llamada o la alarma esta en vidrio, la de Windows sigue oculta. Solo vuelve si hay algo que no se pudo leer o que se quedo sin atender.
        void Cuidar() { if (!ventanitaViva) { cuidar.Stop(); return; } VigilarUrgentes(); if (emergentes.Urgentes.Count > 0) { ocultaDesde = DateTime.UtcNow; return; } if (ventanitaOculta && (!conVidrio || dudoso || olvidada) && (DateTime.UtcNow - ocultaDesde).TotalSeconds > (conVidrio ? segundosAviso + 4 : 2.5)) Devolver(); }
        // Al encender el ajuste con uno ya en pantalla, ese tambien se quita.
        public void PonerOcultar(bool si) { aj.OcultarAvisos = si; if (!si) Devolver(); else if (ventanitaViva && aj.AvisosVidrio) Tapar(); }
        void Devolver() { if (ventanitaOculta && ventanitaViva) { devuelta = true; dejados = emergentes.Textos; ventanitaOculta = false; Guardia.Dejar(ventanita); Win.ShowWindow(ventanita, 8); } ventanitaOculta = false; }
        // Abrir un panel quita los avisos, pero nunca una llamada o una alarma: se aparta a su lado.
        void CerrarGlobo() { if (globo == null) return; if (!cerrando && aj.AvisosVidrio && globo.Abierta && emergentes.Urgentes.Count > 0) { emergentes.SoloUrgentes(); AlVolver(delegate { if (globo.Abierta) globo.Centrar(CentroGlobo(), TopeGlobo); }); return; } if (globo.Abierta) globo.Cerrar(); if (cerrando || !aj.AvisosVidrio) Devolver(); }
    }

    static partial class Programa
    {
        const string Remite = @"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe"; static int enviados;
        static void Enviar(string texto)
        {
            Windows.Data.Xml.Dom.XmlDocument x = new Windows.Data.Xml.Dom.XmlDocument(); x.LoadXml("<toast><visual><binding template=\"ToastGeneric\"><text>Prueba Vitral</text><text>" + texto + "</text></binding></visual><audio silent=\"true\"/></toast>");
            Windows.UI.Notifications.ToastNotification t = new Windows.UI.Notifications.ToastNotification(x); t.Tag = "vitral" + enviados++; t.Group = "vitral"; Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier(Remite).Show(t);
        }
        // Mira la esquina de la pantalla donde Windows pone sus avisos y cuenta las veces que algo cambia, tambien con el dock atascado.
        static void PruebaAsomo(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; d.AvisosDe.Solo = "Prueba Vitral";
            object[] r = new object[1]; Action<int, string> mide = delegate(int ms, string foto) { r[0] = null; Rectangle w = Screen.PrimaryScreen.WorkingArea, z = new Rectangle(w.Right - 396, w.Bottom - 150, 386, 146); System.Threading.Thread t = new System.Threading.Thread(delegate() { r[0] = Mirar(ms, z, foto); }); t.IsBackground = true; t.Start(); };
            Action<string, int, bool, int> ronda = delegate(string que, int atasco, bool guardia, int cuantos)
            {
                en(3500, delegate { Guardia.Activa = guardia; mide(2600, Path.Combine(dir, "vista" + enviados + ".png")); });
                en(150, delegate { for (int i = 0; i < cuantos; i++) Enviar("Midiendo " + i); if (atasco > 0) System.Threading.Thread.Sleep(atasco); });
                en(3200, delegate { log.AppendLine(que + ": " + r[0] + "; de vidrio " + (d.GloboDe.Abierta ? d.EmergentesDe.Cuantos : 0)); });
            };
            en(3000, delegate { }); ronda("Sin vigilante y atascado 900 ms (como antes)", 900, false, 1); ronda("Normal", 0, true, 1); ronda("Atascado 900 ms", 900, true, 1); ronda("Atascado 1500 ms", 1500, true, 1); ronda("Tres seguidos y atascado", 900, true, 3); ronda("Detras de ellos", 0, true, 1); ronda("Otro normal", 0, true, 1);
            en(300, delegate { for (int i = 0; i < enviados; i++) Windows.UI.Notifications.ToastNotificationManager.History.Remove("vitral" + i, "vitral", Remite); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
        static string Mirar(int ms, Rectangle z, string foto)
        {
            Stopwatch s = Stopwatch.StartNew(); int n = 0, con = 0; double mayor = 0;
            using (Bitmap a = new Bitmap(z.Width, z.Height), b = new Bitmap(z.Width, z.Height)) using (Graphics ga = Graphics.FromImage(a)) using (Graphics gb = Graphics.FromImage(b))
            {
                ga.CopyFromScreen(z.Location, Point.Empty, z.Size); byte[] x = Bytes(a);
                while (s.ElapsedMilliseconds < ms) { gb.CopyFromScreen(z.Location, Point.Empty, z.Size); n++; byte[] y = Bytes(b); int c = 0, q = 0; for (int i = 0; i < x.Length; i += 16) { q++; if (Math.Abs(x[i] - y[i]) + Math.Abs(x[i + 1] - y[i + 1]) + Math.Abs(x[i + 2] - y[i + 2]) > 36) c++; } double k = 100.0 * c / q; if (k > 1) { con++; if (k > mayor) { mayor = k; b.Save(foto); } } System.Threading.Thread.Sleep(3); }
            }
            return "se ve en " + con + " de " + n + " imagenes, mayor cambio " + mayor.ToString("0.0") + " %";
        }
        static byte[] Bytes(Bitmap b) { System.Drawing.Imaging.BitmapData q = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb); byte[] o = new byte[q.Stride * q.Height]; System.Runtime.InteropServices.Marshal.Copy(q.Scan0, o, 0, o.Length); b.UnlockBits(q); return o; }

        // Envia sus propios avisos silenciosos y al final borra solo esos.
        static void PruebaEmergentes(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Ajustes aj = d.AjustesDe; d.AvisosDe.Solo = "Prueba Vitral"; IntPtr frente = IntPtr.Zero; Hoja g = d.GloboDe; Emergentes m = d.EmergentesDe; Stopwatch s = new Stopwatch(); long tarda = -1;
            int vistas = 0; Timer ojo = new Timer(); ojo.Interval = 15; ojo.Tick += delegate { if (d.VentanitaSeVe) vistas++; }; Timer mira = new Timer(); mira.Interval = 15; mira.Tick += delegate { if (g.Abierta) { tarda = s.ElapsedMilliseconds; mira.Stop(); } };
            Action<string> clic = delegate(string id) { g.Mover(g.Sitio(id)); g.Pulsar(); g.Levantar(MouseButtons.Left); }; Action<string> encima = delegate(string id) { List<string> l = g.Botones(id); if (l.Count > 0) { g.Mover(g.Sitio(l[0])); g.Cuadro(null); g.Cuadro(null); } };
            Func<string> como = delegate { return "de vidrio " + (g.Abierta ? m.Cuantos : 0) + ", el de Windows se ve " + d.VentanitaSeVe + (g.Abierta ? "" : " [permitido " + d.AvisosDe.Permitido + ", leidos " + d.AvisosDe.Total + ", de prueba " + d.AvisosDe.DePrueba + ", fallo <" + d.AvisosDe.Fallo + ">]"); }; Action fuera = delegate { g.Mover(new Point(-5000, -5000)); };
            en(5500, delegate { log.AppendLine("De fabrica oculta los de Windows: " + aj.OcultarAvisos); aj.OcultarAvisos = false; frente = Win.GetForegroundWindow(); s.Start(); mira.Start(); Enviar("Primer aviso, con un texto bastante largo para comprobar que se reparte bien en dos líneas y se recorta al final."); });
            en(1600, delegate { log.AppendLine("Sin ocultar: " + como() + ", tarda " + tarda + " ms, sin robar el teclado " + (Win.GetForegroundWindow() == frente)); g.Cuadro(Path.Combine(dir, "uno.png")); Enviar("Segundo aviso."); });
            en(1500, delegate { log.AppendLine("Segundo: " + como()); g.Cuadro(Path.Combine(dir, "dos.png")); });
            en(9500, delegate { log.AppendLine("Pasado el tiempo: " + como()); d.PonerOcultar(true); vistas = 0; ojo.Start(); Enviar("Tercero, ocultando el de Windows."); });
            en(1500, delegate { ojo.Stop(); log.AppendLine("Ocultando: " + como() + "; mirando cada 15 ms se vio " + vistas + " veces"); encima("globo"); g.Cuadro(Path.Combine(dir, "encima.png")); clic("original"); });
            en(500, delegate { log.AppendLine("Ver original: " + como()); fuera(); });
            en(8000, delegate { Enviar("Cuarto."); });
            en(1500, delegate { log.AppendLine("Otro: " + como()); encima("globo"); clic(g.Botones("cierra")[0]); });
            en(700, delegate { log.AppendLine("Cerrarlo con la x: " + como() + ", sigue en la lista " + (d.AvisosDe.DePrueba > 0)); });
            en(7000, delegate { d.PulsaArriba("control", 0); });
            en(900, delegate { Enviar("Con un panel abierto."); });
            en(1500, delegate { log.AppendLine("Con el centro de control abierto: " + como() + ", sin taparse " + !g.PanelDe.IntersectsWith(d.HojaDe.PanelDe) + ", panel sigue abierto " + d.HojaDe.Abierta); d.HojaDe.Cerrar(); d.PulsaArriba("hora", 0); });
            en(7500, delegate { Enviar("Con el calendario abierto."); });
            en(1500, delegate { log.AppendLine("Con el calendario abierto: " + como() + ", en la lista " + (d.AvisosDe.DePrueba > 0)); d.HojaDe.Cerrar(); });
            en(7000, delegate { aj.NoMolestar = true; Enviar("Con No molestar."); });
            en(1500, delegate { log.AppendLine("No molestar: " + como() + ", en la lista " + (d.AvisosDe.DePrueba > 0)); });
            en(7000, delegate { aj.NoMolestar = false; aj.AvisosVidrio = false; Enviar("Quinto, con los de vidrio apagados."); });
            en(1500, delegate { log.AppendLine("Apagados: " + como()); for (int i = 0; i < enviados; i++) Windows.UI.Notifications.ToastNotificationManager.History.Remove("vitral" + i, "vitral", Remite); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}