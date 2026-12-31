using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DockPropio
{
    // Los widgets del escritorio. Ninguno cambia de tamano: lo que no cabe se recorre con la rueda.
    static class Tinte
    {
        public static readonly float[] Azul = { .04f, .48f, 1f }, Verde = { .20f, .78f, .45f }, Naranja = { 1f, .62f, .16f }, Rojo = { 1f, .29f, .27f }, Violeta = { .62f, .42f, 1f };
        public static string Mayuscula(string s) { return s == "" ? s : char.ToUpper(s[0]) + s.Substring(1); }
    }

    sealed class WReloj : Widget
    {
        int visto = -1; public WReloj(Grafico g, double e) : base("reloj", 150, g, e) { Ancho = 150; }
        public override void Latido() { if (DateTime.Now.Second != visto) Despertar(); }
        protected override void Dibujar(double x, double y, double w, double h, double op)
        {
            DateTime n = DateTime.Now; visto = n.Second; double cx = x + w / 2, cy = y + h / 2, r = 65 * E, v = Math.PI * 2; Fondo(cx - r, cy - r, 2 * r, 2 * r, r, .30 * op, Grafico.Pozo);
            for (int i = 0; i < 60; i++) if (i % 15 != 0) Raya(cx, cy, r - 4 * E, (i % 5 == 0 ? 2.2 : 1) * E, v * i / 60, r - (i % 5 == 0 ? 12 : 8) * E, (i % 5 == 0 ? .8 : .32) * op, null);
            string[] c = { "12", "3", "6", "9" }; for (int i = 0; i < 4; i++) Texto(c[i], 15, 40 * E, cx + Math.Sin(v * i / 4) * 51 * E, cy - Math.Cos(v * i / 4) * 51 * E, .5, op);
            Texto(n.ToString("ddd").TrimEnd('.').ToUpper() + " " + n.Day, 10, 70 * E, cx, cy + 25 * E, .5, op, Letra.Normal); double m = (n.Minute + n.Second / 60.0) / 60;
            Raya(cx, cy, 36 * E, 5 * E, v * ((n.Hour % 12) + m) / 12, 0, op, null); Raya(cx, cy, 55 * E, 3.6 * E, v * m, 0, op, null); Raya(cx, cy, 58 * E, 1.5 * E, v * n.Second / 60, -13 * E, op, Tinte.Naranja);
            Fondo(cx - 4 * E, cy - 4 * E, 8 * E, 8 * E, 4 * E, op, Tinte.Naranja); Fondo(cx - 1.5 * E, cy - 1.5 * E, 3 * E, 3 * E, 1.5 * E, op, Grafico.Pozo);
        }
    }

    sealed class WCalendario : Widget
    {
        DateTime visto; readonly Action abrir; public WCalendario(Grafico g, double e, Action abrir) : base("calendario", 150, g, e) { Ancho = 150; this.abrir = abrir; }
        public override void Latido() { if (DateTime.Today != visto) Despertar(); }
        protected override void Dibujar(double x, double y, double w, double h, double op)
        {
            visto = DateTime.Today; CultureInfo k = CultureInfo.CurrentCulture; int primero = (int)k.DateTimeFormat.FirstDayOfWeek, dias = DateTime.DaysInMonth(visto.Year, visto.Month), salta = ((int)new DateTime(visto.Year, visto.Month, 1).DayOfWeek - primero + 7) % 7; double a = 18.4 * E, x0 = x + (w - 7 * a) / 2 + a / 2, paso = (salta + dias > 35 ? 15.2 : 18) * E;
            Boton("mes", x + 5 * E, y + 5 * E, w - 10 * E, h - 10 * E, 23 * E, 0, op, abrir); Texto(visto.ToString("MMMM").ToUpper(), 11.5, w - 30 * E, x + 14 * E, y + 20 * E, 0, op); Fondo(x + w - 22 * E, y + 16 * E, 8 * E, 8 * E, 4 * E, op, Tinte.Rojo);
            for (int i = 0; i < 7; i++) Texto(k.DateTimeFormat.ShortestDayNames[(primero + i) % 7].Substring(0, 1).ToUpper(), 9.5, a, x0 + i * a, y + 38 * E, .5, .5 * op);
            for (int i = 1; i <= dias; i++)
            {
                int c = salta + i - 1; double cx = x0 + c % 7 * a, cy = y + 55 * E + c / 7 * paso; bool hoy = i == visto.Day, fin = ((primero + c) % 7) % 6 == 0; if (hoy) Fondo(cx - 8.5 * E, cy - 8.5 * E, 17 * E, 17 * E, 8.5 * E, op, Tinte.Rojo);
                Texto(i.ToString(), 10.5, a, cx, cy, .5, (hoy ? 1 : i < visto.Day ? .45 : fin ? .65 : .95) * op);
            }
        }
    }

    sealed class WEquipo : Widget
    {
        [StructLayout(LayoutKind.Sequential)] struct Memoria { public int N, Uso; public long Total, Libre, A, B, C, D, F; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memoria m); [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long quieto, out long nucleo, out long persona);
        readonly Control hilo; long q0, t0, baja0, sube0; int vez; double baja, sube; DateTime de; bool midiendo, primera = true, carga; readonly double[] v = new double[4]; string libre = ""; readonly Muelle[] m_ = new Muelle[4]; List<NetworkInterface> redes; int hayRed;
        static readonly float[][] Colores = { Tinte.Azul, Tinte.Verde, Tinte.Naranja, Tinte.Violeta }; static readonly string[] N = { "Procesador", "Memoria", "Disco", "Batería" };
        int Cuantos { get { return v[3] < 0 ? 3 : 4; } } public double Uso(int i) { return v[i]; }
        public WEquipo(Grafico g, double e, Control hilo) : base("equipo", 142, g, e) { this.hilo = hilo; for (int i = 0; i < 4; i++) m_[i] = new Muelle(0, 160, 26); Medir(); }
        void Medir()
        {
            long q, n, p; if (GetSystemTimes(out q, out n, out p)) { long t = n + p; if (t0 != 0 && t > t0) v[0] = Math.Max(0, Math.Min(1, 1 - (q - q0) / (double)(t - t0))); q0 = q; t0 = t; } Memoria m = new Memoria(); m.N = 64; if (GlobalMemoryStatusEx(ref m)) v[1] = m.Uso / 100.0;
            try { DriveInfo d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)); v[2] = 1 - d.TotalFreeSpace / (double)d.TotalSize; libre = (d.TotalFreeSpace >> 30) + " GB libres"; } catch (IOException) { }
            PowerStatus b = SystemInformation.PowerStatus; v[3] = (b.BatteryChargeStatus & (BatteryChargeStatus.NoSystemBattery | BatteryChargeStatus.Unknown)) != 0 ? -1 : Math.Min(1, b.BatteryLifePercent); carga = b.PowerLineStatus == PowerLineStatus.Online;
        }
        // Las redes se preguntan aparte, porque a veces Windows tarda. Solo cuentan las que salen a otra red: asi una VPN o una red virtual no suma dos veces.
        void Red()
        {
            if (midiendo) return; midiendo = true; ThreadPool.QueueUserWorkItem(delegate
            {
                long b = 0, s = 0; DateTime ahora = DateTime.UtcNow; bool bien = true;
                try
                {
                    if (redes == null || --hayRed <= 0) { hayRed = 15; redes = new List<NetworkInterface>(NetworkInterface.GetAllNetworkInterfaces()).FindAll(delegate(NetworkInterface r) { return r.OperationalStatus == OperationalStatus.Up && r.NetworkInterfaceType != NetworkInterfaceType.Loopback && r.GetIPProperties().GatewayAddresses.Count > 0; }); }
                    foreach (NetworkInterface r in redes) { IPInterfaceStatistics q = r.GetIPStatistics(); b += q.BytesReceived; s += q.BytesSent; }
                }
                catch (Exception) { redes = null; bien = false; }
                try { hilo.BeginInvoke((Action)delegate { midiendo = false; double t = (ahora - de).TotalSeconds; if (bien && baja0 > 0 && t > 0 && t < 20 && b >= baja0 && s >= sube0) { baja = (b - baja0) / t; sube = (s - sube0) / t; } else baja = sube = 0; baja0 = bien ? b : 0; sube0 = s; de = ahora; Despertar(); }); } catch (InvalidOperationException) { }
            });
        }
        public override void Latido() { if (++vez % 2 == 0) { Medir(); Red(); } }
        // Los cambios pequenos se ponen sin animar, para no estar dibujando siempre.
        protected override bool Paso(double dt) { bool r = false; for (int i = 0; i < 4; i++) { double q = Math.Max(0, v[i]); if (!primera && Math.Abs(q - m_[i].Meta) > .12) m_[i].Meta = q; else if (primera) m_[i].Meta = q; else if (Math.Abs(m_[i].X - m_[i].Meta) < .005) m_[i].Fijar(q); else m_[i].Meta = q; r |= m_[i].Paso(dt); } primera = false; return r; }
        static string Rapidez(double b) { return b < 1000 ? "0 KB/s" : b < 1e6 ? (b / 1e3).ToString("0") + " KB/s" : (b / 1e6).ToString(b < 1e7 ? "0.0" : "0") + " MB/s"; }
        protected override void Dibujar(double x, double y, double w, double h, double op)
        {
            int n = Cuantos; double a = (w - 16 * E) / n, r = (n == 4 ? 27 : 29) * E, g = 6.5 * E;
            for (int i = 0; i < n; i++)
            {
                double cx = x + 8 * E + a * (i + .5), cy = y + 46 * E, u = Math.Max(.004, Math.Min(1, m_[i].X)); float[] c = i < 3 && v[i] > .9 || i == 3 && v[i] < .2 && !carga ? Tinte.Rojo : Colores[i];
                Brillo(cx, cy, r * 1.25, c, .16 * op); Anillo(cx, cy, r, g, 1, .15 * op, null); Anillo(cx, cy, r, g, u, op, c); Texto(((int)Math.Round(v[i] * 100)).ToString(), 16, 60 * E, cx, cy, .5, op); Texto(i == 3 && carga ? "Cargando" : N[i], 11.5, a, cx, y + 87 * E, .5, .8 * op);
            }
            Fondo(x + 18 * E, y + 104 * E, w - 36 * E, Math.Max(1, E), 1.01, .13 * op, null); double ly = y + 122 * E; Simbolo("\uE74B", 10, x + 26 * E, ly, op); Texto(Rapidez(baja), 11.5, 80 * E, x + 35 * E, ly, 0, .85 * op); Simbolo("\uE74A", 10, x + 112 * E, ly, op); Texto(Rapidez(sube), 11.5, 80 * E, x + 121 * E, ly, 0, .85 * op); Texto(libre, 11.5, 110 * E, x + w - 20 * E, ly, 1, .6 * op);
        }
    }

    // Lista de cosas por hacer. Se guarda solo en este equipo, en pendientes.txt.
    sealed class WPendientes : Widget
    {
        sealed class Cosa { public string T; public bool Hecha; public Muelle M = new Muelle(0, 380, 39); } const int Caben = 4;
        readonly string archivo; readonly List<Cosa> l = new List<Cosa>(); int desde; public Action Pedir; public string Fallo = "";
        public WPendientes(Grafico g, double e, string dir) : base("pendientes", 178, g, e)
        {
            archivo = Path.Combine(dir, "pendientes.txt"); try { if (File.Exists(archivo)) foreach (string s in File.ReadAllLines(archivo, Encoding.UTF8)) if (s.Length > 2 && s[1] == '|') { Cosa c = new Cosa(); c.Hecha = s[0] == '1'; c.T = s.Substring(2); c.M.Fijar(c.Hecha ? 1 : 0); l.Add(c); } } catch (Exception x) { Fallo = x.Message; }
        }
        public int Total { get { return l.Count; } } public int Hechos { get { return l.FindAll(delegate(Cosa c) { return c.Hecha; }).Count; } }
        void Guardar() { try { File.WriteAllLines(archivo, l.ConvertAll<string>(delegate(Cosa c) { return (c.Hecha ? "1|" : "0|") + c.T; }).ToArray(), Encoding.UTF8); Fallo = ""; } catch (Exception x) { Fallo = x.Message; } Despertar(); }
        public void Apuntar(string s) { Cosa c = new Cosa(); c.T = s.Replace('\r', ' ').Replace('\n', ' '); int i = l.FindIndex(delegate(Cosa q) { return q.Hecha; }); if (i < 0) i = l.Count; l.Insert(i, c); desde = Math.Max(0, i - Caben + 1); Guardar(); }
        public void QuitarHechos() { l.RemoveAll(delegate(Cosa c) { return c.Hecha; }); desde = 0; Guardar(); }
        public override void Rueda(int d) { desde = Math.Max(0, Math.Min(l.Count - Caben, desde - Math.Sign(d))); }
        protected override bool Paso(double dt) { bool v = false; foreach (Cosa c in l) { c.M.Meta = c.Hecha ? 1 : 0; v |= c.M.Paso(dt); } return v; }
        protected override void Dibujar(double x, double y, double w, double h, double op)
        {
            desde = Math.Max(0, Math.Min(desde, l.Count - Caben)); double b = 28 * E, bx = x + w - 14 * E - b; int quedan = l.Count - Hechos; Texto("Pendientes", 14.5, 140 * E, x + 18 * E, y + 27 * E, 0, op); if (l.Count > 0) Texto(quedan == 0 ? "Todo hecho" : quedan.ToString(), 12.5, 90 * E, bx - 10 * E, y + 27 * E, 1, .6 * op);
            Fondo(bx, y + 13 * E, b, b, b / 2, op, Tinte.Azul); Boton("anadir", bx, y + 13 * E, b, b, b / 2, 0, op, delegate { Pedir(); }); Simbolo("\uE710", 11.5, bx + b / 2, y + 13 * E + b / 2, op);
            if (l.Count == 0) { Simbolo("\uE9D5", 26, x + w / 2, y + 86 * E, .5 * op); Texto("Nada pendiente", 13, w, x + w / 2, y + 118 * E, .5, .8 * op); Texto("Pulsa + para apuntar algo", 11.5, w, x + w / 2, y + 138 * E, .5, .55 * op); return; }
            for (int i = 0; i < Caben && desde + i < l.Count; i++)
            {
                Cosa c = l[desde + i]; string id = "cosa" + i, eq = "quitar" + i; double cy = y + (64 + i * 30) * E, k = Math.Max(0, Math.Min(1, c.M.X)), r = 9.5 * E, cx = x + 28 * E, tx = x + 44 * E; bool en = Encima(id) || Encima(eq); double tope = w - (en ? 86 : 72) * E;
                Boton(id, x + 10 * E, cy - 14 * E, w - 20 * E, 28 * E, 11 * E, 0, op, delegate { c.Hecha = !c.Hecha; Guardar(); });
                Anillo(cx, cy, r, 1.6 * E, 1, .55 * (1 - k) * op, null); Fondo(cx - r, cy - r, 2 * r, 2 * r, r, k * op, Tinte.Verde); Simbolo("\uE73E", 10, cx, cy, k * op);
                double tw = Texto(c.T, 13, tope, tx, cy, 0, (1 - .5 * k) * op); Fondo(tx + 2 * E, cy, (tw - 4 * E) * k, Math.Max(1, 1.2 * E), 1.01, .55 * op, null);
                if (en) { double q = 22 * E, qx = x + w - 14 * E - q; Boton(eq, qx, cy - q / 2, q, q, q / 2, .08, op, delegate { l.Remove(c); Guardar(); }); Simbolo("\uE711", 8.5, qx + q / 2, cy, .9 * op); }
            }
            if (l.Count > Caben) { double alto = 112 * E, trozo = alto * Caben / l.Count; Fondo(x + w - 6 * E, y + 52 * E + (alto - trozo) * desde / (l.Count - Caben), 2.5 * E, trozo, 1.2 * E, .35 * op, null); }
        }
    }

    sealed class WMusica : Widget
    {
        readonly Musica m; public WMusica(Grafico g, double e, Musica m) : base("musica", 120, g, e) { this.m = m; }
        public override void Latido() { if (m.Sonando && m.Total > 0) Despertar(); }
        protected override void Dibujar(double x, double y, double w, double h, double op)
        {
            if (m.Tono != null) Fondo(x, y, w, h, 28 * E, .30 * op, m.Tono); double l = 88 * E, tx = x + 16 * E + l + 16 * E, tw = x + w - tx - 16 * E; if (m.Tono != null) Brillo(x + 16 * E + l / 2, y + h / 2, l * .78, m.Tono, .5 * op); m.Dibujar(this, x + 16 * E, y + 16 * E, l, op);
            Texto(m.Titulo, 14, tw, tx - 2 * E, y + 27 * E, 0, op); Texto(m.Artista == "" ? "Sonando ahora" : m.Artista, 12, tw, tx - 2 * E, y + 46 * E, 0, .7 * op); double b = 34 * E, bx = tx - 7 * E, by = y + 57 * E;
            Boton("anterior", bx, by, b, b, b / 2, 0, op, m.Anterior); Simbolo("\uE892", 15, bx + b / 2, by + b / 2, op); bx += b + 8 * E; Boton("pausa", bx, by, b, b, b / 2, .16, op, m.Alternar); Simbolo(m.Sonando ? "\uE769" : "\uE768", 16, bx + b / 2, by + b / 2, op); bx += b + 8 * E; Boton("siguiente", bx, by, b, b, b / 2, 0, op, m.Siguiente); Simbolo("\uE893", 15, bx + b / 2, by + b / 2, op);
            double p = m.Total > 0 ? Math.Max(0, Math.Min(1, m.Segundos / m.Total)) : 0, g = 4 * E, py = y + 101 * E, pw = tw - 36 * E; Fondo(tx, py, pw, g, g / 2, .20 * op, null); if (m.Total <= 0) return; Fondo(tx, py, Math.Max(g, pw * p), g, g / 2, .95 * op, null); Texto(Musica.Reloj(m.Total - m.Segundos), 10.5, 40 * E, x + w - 16 * E, py + g / 2, 1, .65 * op);
        }
    }

    // El tiempo de la ciudad que escriba la persona. Hasta entonces no se conecta a nada.
    sealed class WTiempo : Widget
    {
        sealed class Dia { public string N; public int C; public double Max, Min; } sealed class Hora { public string N; public int C; public double G; public bool Sol; }
        readonly Control hilo; double grados; int codigo; bool dia = true, pidiendo; readonly List<Dia> dias = new List<Dia>(); readonly List<Hora> horas = new List<Hora>(); DateTime toca = DateTime.MinValue; public string Ciudad = "", Fallo = ""; public double Lat, Lon; public Action Pedir;
        public WTiempo(Grafico g, double e, Control hilo) : base("tiempo", 256, g, e) { this.hilo = hilo; Fuerza = .34; Fondo_Tono = De(2, true); }
        public bool Hay { get { return dias.Count > 0; } } public int Horas { get { return horas.Count; } }
        public void Poner(string c, double lat, double lon) { Ciudad = c; Lat = lat; Lon = lon; dias.Clear(); horas.Clear(); toca = DateTime.MinValue; Despertar(); }
        static string Num(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        static IDictionary<string, object> Traer(string url) { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; using (WebClient w = new WebClient()) { w.Encoding = Encoding.UTF8; return (IDictionary<string, object>)new JavaScriptSerializer().DeserializeObject(w.DownloadString(url)); } }
        static double V(object o) { return Convert.ToDouble(o, CultureInfo.InvariantCulture); }
        // Nombre, latitud y longitud de los lugares con ese nombre. Se llama desde otro hilo.
        public static List<KeyValuePair<string, double[]>> Buscar(string s)
        {
            List<KeyValuePair<string, double[]>> l = new List<KeyValuePair<string, double[]>>(); object r; if (!Traer("https://geocoding-api.open-meteo.com/v1/search?count=5&language=es&name=" + Uri.EscapeDataString(s)).TryGetValue("results", out r)) return l;
            foreach (object o in (IEnumerable)r) { IDictionary<string, object> q = (IDictionary<string, object>)o; object a, p; q.TryGetValue("admin1", out a); q.TryGetValue("country", out p); l.Add(new KeyValuePair<string, double[]>(q["name"] + (a == null ? "" : ", " + a) + (p == null ? "" : ", " + p), new[] { V(q["latitude"]), V(q["longitude"]) })); } return l;
        }
        public override void Latido()
        {
            if (Ciudad == "" || pidiendo || DateTime.UtcNow < toca) return; pidiendo = true; toca = DateTime.UtcNow.AddMinutes(30); string c = Ciudad, url = "https://api.open-meteo.com/v1/forecast?latitude=" + Num(Lat) + "&longitude=" + Num(Lon) + "&current=temperature_2m,weather_code,is_day&hourly=temperature_2m,weather_code,is_day&forecast_hours=7&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=4";
            ThreadPool.QueueUserWorkItem(delegate
            {
                IDictionary<string, object> r = null; string mal = ""; try { r = Traer(url); } catch (Exception x) { mal = x.Message; }
                try { hilo.BeginInvoke((Action)delegate { pidiendo = false; Fallo = mal; if (mal != "") toca = DateTime.UtcNow.AddMinutes(3); if (c == Ciudad && r != null) try { Leer(r); } catch (Exception x) { Fallo = x.Message; } Despertar(); }); } catch (InvalidOperationException) { }
            });
        }
        void Leer(IDictionary<string, object> r)
        {
            IDictionary<string, object> a = (IDictionary<string, object>)r["current"], d = (IDictionary<string, object>)r["daily"], o = (IDictionary<string, object>)r["hourly"]; List<Dia> nd = new List<Dia>(); List<Hora> nh = new List<Hora>();
            object[] t = (object[])d["time"], c = (object[])d["weather_code"], x = (object[])d["temperature_2m_max"], n = (object[])d["temperature_2m_min"];
            for (int i = 0; i < t.Length; i++) { Dia q = new Dia(); q.N = i == 0 ? "Hoy" : Tinte.Mayuscula(DateTime.Parse((string)t[i], CultureInfo.InvariantCulture).ToString("dddd")); q.C = (int)V(c[i]); q.Max = V(x[i]); q.Min = V(n[i]); nd.Add(q); }
            t = (object[])o["time"]; c = (object[])o["weather_code"]; x = (object[])o["temperature_2m"]; n = (object[])o["is_day"];
            for (int i = 0; i < t.Length && i < 7; i++) { Hora q = new Hora(); q.N = i == 0 ? "Ahora" : ((string)t[i]).Substring(11, 2) + " h"; q.C = (int)V(c[i]); q.G = V(x[i]); q.Sol = V(n[i]) > 0; nh.Add(q); }
            grados = V(a["temperature_2m"]); codigo = (int)V(a["weather_code"]); dia = V(a["is_day"]) > 0; if (nh.Count > 0) nh[0].G = grados; dias.Clear(); dias.AddRange(nd); horas.Clear(); horas.AddRange(nh); Fondo_Tono = De(codigo, dia);
        }
        // El color del cielo: azul con sol, gris con nubes o lluvia, indigo de noche.
        static float[] De(int c, bool dia) { return !dia ? new[] { .13f, .15f, .42f } : c <= 2 ? new[] { .16f, .50f, .95f } : c <= 48 ? new[] { .42f, .52f, .66f } : c >= 71 && c <= 77 || c == 85 || c == 86 ? new[] { .60f, .72f, .88f } : new[] { .25f, .34f, .50f }; }
        static string Dicho(int c) { return c == 0 ? "Despejado" : c <= 2 ? "Algo nublado" : c == 3 ? "Nublado" : c <= 48 ? "Niebla" : c <= 57 ? "Llovizna" : c <= 67 || c >= 80 && c <= 82 ? "Lluvia" : c <= 77 || c == 85 || c == 86 ? "Nieve" : "Tormenta"; }
        static readonly float[] Sol = { 1f, .78f, .20f }, Luna = { .82f, .85f, .97f }, Nube = { .93f, .95f, .98f }, Gris = { .72f, .77f, .85f }, Agua = { .36f, .68f, 1f };
        // De azul (frio) a rojo (calor), para las barras de cada dia.
        static float[] Calor(double g) { double[] p = { -5, 8, 17, 25, 36 }; float[][] c = { new[] { .35f, .55f, 1f }, new[] { .30f, .80f, .95f }, new[] { .45f, .85f, .45f }, new[] { 1f, .78f, .25f }, new[] { 1f, .38f, .25f } }; if (g <= p[0]) return c[0]; for (int i = 1; i < 5; i++) if (g <= p[i]) { float k = (float)((g - p[i - 1]) / (p[i] - p[i - 1])); return new[] { c[i - 1][0] + (c[i][0] - c[i - 1][0]) * k, c[i - 1][1] + (c[i][1] - c[i - 1][1]) * k, c[i - 1][2] + (c[i][2] - c[i - 1][2]) * k }; } return c[4]; }
        void Cielo(int c, bool dia, double cx, double cy, double l, double op)
        {
            bool nube = c > 0, sol = c <= 2, lluvia = c >= 51 && c <= 67 || c >= 80 && c <= 82, nieve = c >= 71 && c <= 77 || c == 85 || c == 86, rayo = c >= 95; if (sol) { double r = l * (nube ? .5 : .72), sx = cx + (nube ? l * .16 : 0), sy = cy - (nube ? l * .16 : 0); Brillo(sx, sy, r * 1.15, dia ? Sol : Luna, .35 * op); Fondo(sx - r / 2, sy - r / 2, r, r, r / 2, op, dia ? Sol : Luna); } if (!nube) return;
            float[] k = sol ? Nube : Gris; double y = cy + l * .02, a = l * .34, b = l * .46; Fondo(cx - l * .42, y - a * .1, a, a, a / 2, op, k); Fondo(cx - l * .20, y - b * .55, b, b, b / 2, op, k); Fondo(cx + l * .10, y - a * .1, a, a, a / 2, op, k); Fondo(cx - l * .30, y, l * .62, a * .9, a * .45, op, k);
            if (c >= 45 && c <= 48) for (int i = 0; i < 2; i++) Fondo(cx - l * .36, y + a * (1.1 + i * .38), l * .72, l * .07, l * .035, .8 * op, Gris);
            if (lluvia || nieve || rayo) for (int i = 0; i < 3; i++) { double w = l * (nieve ? .11 : .07), h = l * (nieve ? .11 : .20); Fondo(cx - l * .24 + i * l * .21, y + a * 1.05, w, h, w / 2, op, rayo && i == 1 ? Sol : nieve ? Nube : Agua); }
        }
        static string G_(double v) { return (int)Math.Round(v) + "°"; }
        protected override void Dibujar(double x, double y, double w, double h, double op)
        {
            Boton("ciudad", x + 6 * E, y + 6 * E, w - 12 * E, (dias.Count == 0 ? 244 : 84) * E, 22 * E, 0, op, Pedir); if (Ciudad == "") { Cielo(2, true, x + w / 2, y + 92 * E, 70 * E, op); Texto("Elige tu ciudad", 15.5, w, x + w / 2, y + 156 * E, .5, op); Texto("Clic para escribirla", 12.5, w, x + w / 2, y + 180 * E, .5, .7 * op); return; }
            string c = Ciudad.Split(',')[0]; if (dias.Count == 0) { Texto(c, 15.5, w - 40 * E, x + w / 2, y + 116 * E, .5, op); Texto(Fallo == "" ? "Mirando el cielo…" : "Sin conexión; lo reintento en unos minutos", 12, w - 30 * E, x + w / 2, y + 140 * E, .5, .7 * op); return; }
            Texto(c, 14.5, 190 * E, x + 18 * E, y + 26 * E, 0, op); Texto(G_(grados), 42, 130 * E, x + 16 * E, y + 62 * E, 0, op); Cielo(codigo, dia, x + w - 42 * E, y + 32 * E, 40 * E, op); Texto(Dicho(codigo), 12.5, 150 * E, x + w - 18 * E, y + 61 * E, 1, op); Texto("Máx. " + G_(dias[0].Max) + "  Mín. " + G_(dias[0].Min), 11.5, 150 * E, x + w - 18 * E, y + 79 * E, 1, .75 * op);
            Action<double> raya = delegate(double ry) { Fondo(x + 18 * E, ry, w - 36 * E, Math.Max(1, E), 1.01, .16 * op, null); }; raya(y + 97 * E); double a = (w - 20 * E) / Math.Max(1, horas.Count);
            for (int i = 0; i < horas.Count; i++) { Hora q = horas[i]; double cx = x + 10 * E + a * (i + .5); Texto(q.N, 10.5, a, cx, y + 112 * E, .5, .75 * op); Cielo(q.C, q.Sol, cx, y + 132 * E, 22 * E, op); Texto(G_(q.G), 12, a, cx, y + 153 * E, .5, op); }
            raya(y + 168 * E); double lo = 99, hi = -99; foreach (Dia d in dias) { lo = Math.Min(lo, d.Min); hi = Math.Max(hi, d.Max); } hi = Math.Max(hi, lo + 1); double bx = x + 158 * E, bw = 100 * E, g = 5 * E;
            for (int i = 1; i < dias.Count; i++)
            {
                Dia d = dias[i]; double cy = y + (183 + (i - 1) * 24) * E, p0 = (d.Min - lo) / (hi - lo), p1 = (d.Max - lo) / (hi - lo); Texto(d.N, 12.5, 84 * E, x + 18 * E, cy, 0, op); Cielo(d.C, true, x + 110 * E, cy, 20 * E, op); Texto(G_(d.Min), 12, 34 * E, bx - 8 * E, cy, 1, .7 * op); Texto(G_(d.Max), 12, 34 * E, x + w - 18 * E, cy, 1, op);
                Fondo(bx, cy - g / 2, bw, g, g / 2, .16 * op, null); double de = bx + p0 * (bw - g), an = Math.Max(g, (p1 - p0) * (bw - g) + g); int n = Math.Max(1, (int)(an / (4 * E))); Fondo(de, cy - g / 2, g, g, g / 2, op, Calor(d.Min)); Fondo(de + an - g, cy - g / 2, g, g, g / 2, op, Calor(d.Max));
                for (int k = 0; k < n; k++) { double q0 = Math.Round(de + g / 2 + (an - g) * k / n), q1 = Math.Round(de + g / 2 + (an - g) * (k + 1) / n); Fondo(q0, cy - g / 2, q1 - q0, g, 1.01, op, Calor(d.Min + (d.Max - d.Min) * (k + .5) / n)); }
            }
        }
    }
}