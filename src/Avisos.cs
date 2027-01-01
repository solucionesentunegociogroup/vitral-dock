using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace DockPropio
{
    sealed class Aviso { public uint Id; public string App = "", AppId = "", Titulo = ""; public List<string> Lineas = new List<string>(); public DateTimeOffset Hora; public double Alto; public bool Mostrado, Responde; public List<string> Botones = new List<string>(), Opciones = new List<string>(); public int Elegida = -1, Falta; public bool Urgente; public Action<int> Propio; public string Cuerpo { get { return string.Join(" ", Lineas.ToArray()); } } }

    // Calendario y notificaciones. Las notificaciones se leen de Windows y solo estan en memoria: no se guardan ni se envian.
    sealed class Avisos : Contenido
    {
        public Action<string> Abrir;
        readonly double e; readonly Action cambio; readonly Func<string, Textura> icono; readonly Timer cada = new Timer();
        static readonly float[] Acento = { .04f, .48f, 1f };
        UserNotificationListener oyente; bool leyendo, otraVez; public Action TrasLeer; List<Aviso> avisos = new List<Aviso>(); DateTimeOffset visto = DateTimeOffset.Now; DateTime confirma; double alto, corte;
        DateTime mes, dia; readonly Muelle desliz = new Muelle(0, 260, 33), baja = new Muelle(0, 260, 33);
        public string Solo, Fallo = ""; public bool Permitido; // Solo: en las pruebas se ven unicamente los avisos de prueba.

        public Avisos(double escala, Action cambio, Func<string, Textura> icono)
        {
            e = escala; this.cambio = cambio; this.icono = icono; mes = Primero(DateTime.Today); dia = DateTime.Today;
            try { oyente = UserNotificationListener.Current; } catch (Exception x) { Fallo = x.Message; }
            cada.Interval = 1500; cada.Tick += delegate { if (cada.Interval == 1500) cada.Interval = 5000; else if (cada.Interval == 5000 && Igual()) { if (TrasLeer != null) TrasLeer(); return; } Leer(); }; cada.Start(); // Los que ya habia se leen cuando el dock ha terminado de salir.
        }
        // Releer todos los avisos cuesta. Windows los guarda en un archivo: si su fecha no se ha movido, no hay nada nuevo. Solo se mira la fecha, no lo que tiene dentro. Una vez por minuto se leen de todas formas.
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr CreateFile(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t); [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetFileInformationByHandleEx(IntPtr h, int c, long[] b, int n);
        static readonly string archivo = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications\wpndatabase.db"); long sello; DateTime leidos;
        static long Fecha(string f) { IntPtr h = CreateFile(f, 0x80, 7, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == (IntPtr)(-1)) return 0; long[] b = new long[5]; bool si = GetFileInformationByHandleEx(h, 0, b, 40); CloseHandle(h); return si ? b[2] ^ b[3] * 31 : 0; }
        static long Sello() { long a = Fecha(archivo), b = Fecha(archivo + "-wal"); return b == 0 ? 0 : a * 17 ^ b; }
        bool Igual() { if (!Permitido || sello == 0 || (DateTime.UtcNow - leidos).TotalSeconds > 60) return false; return Sello() == sello; }
        static DateTime Primero(DateTime d) { return new DateTime(d.Year, d.Month, 1); }
        List<Aviso> Vistos { get { return Solo == null ? avisos : avisos.FindAll(delegate(Aviso a) { return a.Titulo == Solo; }); } }
        public List<Aviso> Lista { get { return Vistos; } }
        public int Total { get { return avisos.Count; } }
        public int DePrueba { get { return Vistos.Count; } }
        public int Nuevas { get { int n = 0; foreach (Aviso a in avisos) if (a.Hora > visto) n++; return n; } }

        // Los que acaban de llegar y aun no han salido como aviso emergente.
        public List<Aviso> Recientes() { List<Aviso> l = Vistos.FindAll(delegate(Aviso a) { return !a.Mostrado && (DateTimeOffset.Now - a.Hora).TotalSeconds < 12; }); l.Reverse(); return l; }
        public void Deprisa(bool si) { cada.Interval = si ? 400 : 5000; if (si) Leer(); }
        public Textura IconoDe(Aviso a) { return icono(a.AppId); }
        async void Leer()
        {
            if (oyente == null) return; if (leyendo) { otraVez = true; return; } leyendo = true;
            try
            {
                sello = Sello(); leidos = DateTime.UtcNow; Permitido = oyente.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed; if (!Permitido) return;
                Dictionary<uint, Aviso> antes = new Dictionary<uint, Aviso>(); foreach (Aviso a in avisos) antes[a.Id] = a;
                List<Aviso> l = new List<Aviso>(); bool otra = false;
                foreach (UserNotification n in await Centro.Tarea(oyente.GetNotificationsAsync(NotificationKinds.Toast)))
                {
                    Aviso a; if (antes.TryGetValue(n.Id, out a) && a.Hora == n.CreationTime) { l.Add(a); continue; }
                    if (otra) await System.Threading.Tasks.Task.Delay(1); otra = true; a = new Aviso(); a.Id = n.Id; a.Hora = n.CreationTime;
                    try { a.App = n.AppInfo.DisplayInfo.DisplayName; a.AppId = n.AppInfo.AppUserModelId; } catch (Exception) { }
                    try
                    {
                        NotificationBinding b = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric); StringBuilder s = new StringBuilder();
                        if (b != null) foreach (AdaptiveNotificationText t in b.GetTextElements()) { string q = (t.Text ?? "").Trim(); if (q == "") continue; if (a.Titulo == "") a.Titulo = q; else s.Append(q).Append(' '); }
                        Partir(s.ToString().Replace('\r', ' ').Replace('\n', ' ').Trim(), 12, 288 * e, a.Lineas);
                    }
                    catch (Exception) { }
                    if (a.Titulo == "") a.Titulo = a.App == "" ? "Notificación" : a.App; a.Alto = (58 + 17 * a.Lineas.Count) * e; l.Add(a);
                }
                if (!otra && l.Count == avisos.Count) return;
                l.Sort(delegate(Aviso a, Aviso b) { return b.Hora.CompareTo(a.Hora); }); avisos = l; if (Mirando) visto = DateTimeOffset.Now; cambio(); if (H != null && H.Actual == this) H.Despertar();
            }
            catch (Exception x) { Fallo = x.Message; sello = 0; }
            finally { leyendo = false; if (TrasLeer != null) TrasLeer(); if (otraVez) { otraVez = false; Leer(); } }
        }
        bool Mirando { get { return H != null && H.Abierta && H.Actual == this; } }
        // Reparte el texto en dos lineas como mucho; la segunda se recorta al dibujarla.
        void Partir(string s, double tam, double tope, List<string> l)
        {
            if (s == "") return; if (s.Length > 240) s = s.Substring(0, 240);
            using (Bitmap b = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(b)) using (Font f = new Font(DockPropio.Letra.Buena(DockPropio.Letra.Normal, tam), (float)(tam * e), GraphicsUnit.Pixel))
            {
                string una = ""; string[] p = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); int i = 0;
                for (; i < p.Length; i++) { string q = una == "" ? p[i] : una + " " + p[i]; if (una != "" && g.MeasureString(q, f, 9000, StringFormat.GenericTypographic).Width > tope) break; una = q; }
                l.Add(una); if (i < p.Length) l.Add(string.Join(" ", p, i, p.Length - i));
            }
        }
        public void Renglones(string s, List<string> l) { Partir((s ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim(), 12, 288 * e, l); }
        async void Permitir()
        {
            try { UserNotificationListenerAccessStatus s = await Centro.Tarea(oyente.RequestAccessAsync()); if (s != UserNotificationListenerAccessStatus.Allowed) { H.Cerrar(); Process.Start("ms-settings:privacy-notifications"); } }
            catch (Exception x) { Fallo = x.Message; }
            Leer();
        }
        void Quitar(Aviso a) { try { oyente.RemoveNotification(a.Id); } catch (Exception x) { Fallo = x.Message; } avisos.Remove(a); Mover(0); cambio(); }
        void QuitarTodas()
        {
            if (DateTime.UtcNow > confirma) { confirma = DateTime.UtcNow.AddSeconds(4); return; }
            confirma = DateTime.MinValue; try { oyente.ClearNotifications(); avisos.Clear(); } catch (Exception x) { Fallo = x.Message; } Mover(0); cambio();
        }
        void Pasar(int n) { mes = mes.AddMonths(n); desliz.Fijar(n); desliz.Meta = 0; H.Despertar(); }
        void Hoy() { DateTime m = Primero(DateTime.Today); dia = DateTime.Today; int n = m.CompareTo(mes); if (n != 0) { mes = m; desliz.Fijar(n); desliz.Meta = 0; } }

        public Citas Citas; public Action<DateTime> Apunta; public DateTime Vuelve = DateTime.MinValue; int pagina; DateTime pagDe; const double Cal = 390, Cabeza = 40;
        double Hueco { get { return Math.Max(60 * e, Math.Min(Math.Min(240 * e, H.MaxAlto - (Cal + Cabeza + 14) * e), alto)); } }
        public override double Ancho { get { return 372 * e; } }
        public override double Alto { get { alto = 0; foreach (Aviso a in Vistos) alto += a.Alto + 8 * e; return (Cal + Cabeza + 14) * e + Hueco; } }
        public override void AlAbrir() { Hoy(); if (Vuelve != DateTime.MinValue) { dia = Vuelve; mes = Primero(dia); Vuelve = DateTime.MinValue; } desliz.Fijar(0); baja.Fijar(0); visto = DateTimeOffset.Now; confirma = DateTime.MinValue; Leer(); cambio(); }
        public override bool Paso(double dt) { return baja.Paso(dt) | desliz.Paso(dt); }
        void Mover(double d) { baja.Meta = Math.Max(0, Math.Min(Math.Max(0, alto - Hueco), baja.Meta + d)); }
        public override void Rueda(int d) { if (H.Raton.Y >= 0 && H.Raton.Y < corte) Pasar(d > 0 ? -1 : 1); else Mover(-d * .8 * e); }
        public override void Tecla(Keys k)
        {
            if (k == Keys.Left || k == Keys.PageUp) Pasar(-1); else if (k == Keys.Right || k == Keys.PageDown) Pasar(1); else if (k == Keys.Home) Hoy();
            else if (k == Keys.Down) Mover(70 * e); else if (k == Keys.Up) Mover(-70 * e);
        }
        public string Mes { get { return mes.ToString("yyyy-MM"); } }
        static string Mayuscula(string s) { return s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1); }
        static string Hace(DateTimeOffset h)
        {
            TimeSpan t = DateTimeOffset.Now - h; DateTime d = h.LocalDateTime;
            return t.TotalMinutes < 1 ? "ahora" : t.TotalMinutes < 60 ? "hace " + (int)t.TotalMinutes + " min" : d.Date == DateTime.Today ? d.ToString("t") : d.Date == DateTime.Today.AddDays(-1) ? "ayer" : d.ToString(Idioma.Corto);
        }
        // Siempre ocupan lo mismo, tenga el dia las citas que tenga: asi nada se mueve al ir de un dia a otro.
        void PintarCitas(double x, double y, double W, double op)
        {
            List<Cita> l = Citas.Del(dia); if (pagDe != dia) { pagDe = dia; pagina = 0; } double r = 26 * e; if (l.Count == 0) { H.Texto("Sin citas. Pulsa + para apuntar una", 12, W, x + W / 2, y + 1.5 * r, .5, .45 * op); return; }
            bool muchas = l.Count > 3; int caben = muchas ? 2 : 3; if (pagina * caben >= l.Count) pagina = 0; for (int i = 0; i < caben && pagina * caben + i < l.Count; i++)
            {
                Cita c = l[pagina * caben + i]; double cy = y + r * (i + .5), z = 20 * e, zx = x + W - z - 4 * e; string id = "cita" + i; H.Boton(id, x, cy - r / 2 + e, W, r - 2 * e, 11 * e, .05, op, delegate { }); bool en = H.Encima(id) || H.Encima("quita" + i), pasada = !c.Todo && c.Cuando < DateTime.Now || c.Cuando.Date < DateTime.Today; double o = pasada ? .5 : 1;
                H.Fondo(x + 10 * e, cy - 3 * e, 6 * e, 6 * e, 3 * e, o * op, c.Todo ? Tinte.Verde : Tinte.Naranja); H.Texto(c.Todo ? "Día" : c.Cuando.ToString("t"), 11.5, 66 * e, x + 22 * e, cy, 0, .7 * o * op); H.Texto(c.Texto, 12.5, W - 118 * e, x + 88 * e, cy, 0, o * op);
                if (en) { H.Boton("quita" + i, zx, cy - z / 2, z, z, z / 2, .14, op, delegate { Citas.Quitar(c); }); H.Simbolo("\uE711", 9, zx + z / 2, cy, op); }
            }
            if (muchas) { double cy = y + 2.5 * r; int faltan = l.Count - (pagina + 1) * 2; H.Boton("citas-mas", x, cy - r / 2 + e, W, r - 2 * e, 11 * e, 0, op, delegate { pagina++; }); H.Texto(faltan > 0 ? faltan + " más" : "Volver al principio", 11.5, W, x + W / 2, cy, .5, .7 * op); }
        }
        public override void Pintar(double x, double y, double op)
        {
            double m = 16 * e, W = Ancho - 2 * m, c = W / 7, f = 33 * e, b = 28 * e, cy = y + 30 * e; CultureInfo cu = CultureInfo.CurrentCulture; int primero = (int)cu.DateTimeFormat.FirstDayOfWeek;
            H.Texto(Mayuscula(mes.ToString("MMMM yyyy")), 16.5, 220 * e, x + m + 6 * e, cy, 0, op); double bx = x + m + W - b;
            H.Boton("mas", bx, cy - b / 2, b, b, b / 2, .08, op, delegate { Pasar(1); }); H.Simbolo("\uE76C", 11, bx + b / 2, cy, op); bx -= b + 6 * e;
            H.Boton("menos", bx, cy - b / 2, b, b, b / 2, .08, op, delegate { Pasar(-1); }); H.Simbolo("\uE76B", 11, bx + b / 2, cy, op);
            if (mes != Primero(DateTime.Today)) { bx -= 48 * e; H.Boton("hoy", bx, cy - b / 2, 42 * e, b, b / 2, .08, op, Hoy); H.Texto("Hoy", 12, 60 * e, bx + 21 * e, cy, .5, op); }
            cy = y + 60 * e; for (int i = 0; i < 7; i++) H.Texto(cu.DateTimeFormat.ShortestDayNames[(primero + i) % 7].ToUpper(), 11, c, x + m + c * (i + .5), cy, .5, .55 * op);
            DateTime d0 = mes.AddDays(-(((int)mes.DayOfWeek - primero + 7) % 7)); double paso = desliz.X * 36 * e, ve = op * Math.Max(0, 1 - Math.Abs(desliz.X) * 1.2); cy = y + 74 * e;
            for (int i = 0; i < 42; i++)
            {
                DateTime d = d0.AddDays(i); double dx = x + m + c * (i % 7 + .5) + paso, dy = cy + f * (i / 7 + .5), r = 30 * e; bool es = d == DateTime.Today;
                if (es) H.Fondo(dx - r / 2, dy - r / 2, r, r, r / 2, ve, Acento); else if (d == dia) H.Fondo(dx - r / 2, dy - r / 2, r, r, r / 2, .22 * ve, null);
                H.Boton("dia" + i, dx - r / 2, dy - r / 2, r, r, r / 2, 0, ve, delegate { dia = d; if (d.Month != mes.Month) Pasar(d < mes ? -1 : 1); });
                H.Texto(d.Day.ToString(), 13, c, dx, dy, .5, (d.Month == mes.Month ? 1 : .32) * ve); if (Citas.Hay(d)) H.Fondo(dx - 2 * e, dy + 9.5 * e, 4 * e, 4 * e, 2 * e, (d.Month == mes.Month ? 1 : .4) * ve, es ? Grafico.Blanco : Tinte.Naranja);
            }
            int faltan = (dia - DateTime.Today).Days; cy = y + 288 * e; corte = y + 300 * e;
            H.Texto(Mayuscula(dia.ToString(Idioma.Largo)), 12, 230 * e, x + m + 6 * e, cy, 0, .85 * op);
            H.Texto(faltan == 0 ? "hoy" : faltan == 1 ? "mañana" : faltan == -1 ? "ayer" : faltan > 0 ? "en " + faltan + " días" : "hace " + -faltan + " días", 12, 120 * e, x + m + W - 36 * e, cy, 1, .6 * op); PintarCitas(x + m, y + 304 * e, W, op); bx = x + m + W - 26 * e; H.Boton("cita-mas", bx, cy - 13 * e, 26 * e, 26 * e, 13 * e, .12, op, delegate { Apunta(dia); }); H.Simbolo("\uE710", 11, bx + 13 * e, cy, op);

            H.Fondo(x + m, y + Cal * e, W, Math.Max(1, e), 1.01, .16 * op, null); cy = y + (Cal + 21) * e; List<Aviso> l = Vistos;
            H.Texto("Notificaciones", 13.5, 200 * e, x + m + 6 * e, cy, 0, op); bx = x + m + W - b;
            H.Boton("windows", bx, cy - b / 2, b, b, b / 2, 0, op, delegate { H.Cerrar(); Barra.Teclas(0x5B, 0x4E); }); H.Simbolo("\uE8A7", 13, bx + b / 2, cy, .8 * op);
            if (l.Count > 0) { bool si = DateTime.UtcNow < confirma; string t = si ? "Pulsa otra vez" : "Borrar todas"; double tw = 98 * e; bx -= tw + 2 * e; H.Boton("borrar", bx, cy - b / 2, tw, b, b / 2, si ? .16 : 0, op, QuitarTodas); H.Texto(t, 12, tw, bx + tw / 2, cy, .5, .85 * op); }
            double top = y + (Cal + Cabeza) * e, h = Hueco, fin = top + h;
            if (l.Count == 0)
            {
                if (oyente != null && !Permitido) { H.Texto("Windows no deja leerlas todavía", 12.5, W, x + m + W / 2, top + 14 * e, .5, .7 * op); H.Boton("permitir", x + m + W / 2 - 50 * e, top + 28 * e, 100 * e, 28 * e, 14 * e, .16, op, Permitir); H.Texto("Permitir", 12.5, 100 * e, x + m + W / 2, top + 42 * e, .5, op); }
                else H.Texto("No hay notificaciones", 12.5, W, x + m + W / 2, top + 26 * e, .5, .6 * op);
                return;
            }
            Mover(0); H.G.Recortar(new Rectangle((int)x, (int)top, (int)Ancho, (int)h)); double ay = top - baja.X;
            foreach (Aviso q in l)
            {
                Aviso a = q; double A = a.Alto; if (ay + A < top || ay > fin) { ay += A + 8 * e; continue; }
                string id = "aviso" + a.Id; double zy = Math.Max(ay, top), zh = Math.Min(ay + A, fin) - zy; bool en = H.Encima(id) || H.Encima("x" + a.Id);
                H.Fondo(x + m, ay, W, A, 18 * e, (en ? .17 : .11) * op, null);
                if (zh > 2) H.Boton(id, x + m, zy, W, zh, 18 * e, 0, 0, delegate { if (a.AppId == "") return; H.Cerrar(); Abrir(a.AppId); });
                Textura ic = icono(a.AppId); double k = 18 * e, tx = x + m + 14 * e; if (ic.Ver != IntPtr.Zero) H.G.Pieza(ic, tx, ay + 11 * e, k, k, 0, op, 1); else H.Simbolo("\uEA8F", 13, tx + k / 2, ay + 20 * e, .8 * op);
                H.Texto(a.App == "" ? "Aplicación" : a.App, 11.5, 190 * e, tx + 24 * e, ay + 20 * e, 0, .65 * op);
                if (en) { double z = 24 * e, zx = x + m + W - z - 8 * e; if (ay + 8 * e > top && ay + 8 * e + z < fin) H.Boton("x" + a.Id, zx, ay + 8 * e, z, z, z / 2, .10, op, delegate { Quitar(a); }); H.Simbolo("\uE711", 10, zx + z / 2, ay + 20 * e, op); }
                else H.Texto(Hace(a.Hora), 11, 100 * e, x + m + W - 14 * e, ay + 20 * e, 1, .55 * op);
                H.Texto(a.Titulo, 13, W - 28 * e, tx - 2 * e, ay + 41 * e, 0, op); for (int i = 0; i < a.Lineas.Count; i++) H.Texto(a.Lineas[i], 12, W - 28 * e, tx - 2 * e, ay + (59 + 17 * i) * e, 0, .75 * op);
                ay += A + 8 * e;
            }
            H.G.Recortar(Rectangle.Empty);
            if (alto > h) { double bh = h * h / alto; H.Fondo(x + Ancho - 9 * e, top + (h - bh) * Math.Max(0, Math.Min(1, baja.X / (alto - h))), 4 * e, bh, 2 * e, .3 * op, null); }
        }
    }
}