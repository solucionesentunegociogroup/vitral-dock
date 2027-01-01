using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // Codigo QR propio: texto corto, versiones 1 a 5 con correccion L, que van en un solo bloque.
    static class Qr
    {
        static readonly int[] Datos = { 0, 19, 34, 55, 80, 108 }, Ecc = { 0, 7, 10, 15, 20, 26 };
        static int Por(int a, int b) { int r = 0; for (int i = 7; i >= 0; i--) { r = (r << 1) ^ ((r >> 7) * 0x11D); if ((b >> i & 1) != 0) r ^= a; } return r; }
        static byte[] Resto(byte[] d, int n)
        {
            int[] g = new int[n]; g[n - 1] = 1; int raiz = 1; for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) { g[j] = Por(g[j], raiz); if (j + 1 < n) g[j] ^= g[j + 1]; } raiz = Por(raiz, 2); }
            byte[] r = new byte[n]; foreach (byte b in d) { int f = b ^ r[0]; Array.Copy(r, 1, r, 0, n - 1); r[n - 1] = 0; for (int i = 0; i < n; i++) r[i] ^= (byte)Por(g[i], f); } return r;
        }
        // Primero la columna y luego la fila. true: cuadrito negro.
        public static bool[,] Hacer(string s)
        {
            byte[] t = Encoding.UTF8.GetBytes(s); int v = 1; while (v <= 5 && t.Length + 2 > Datos[v]) v++; if (v > 5) throw new ArgumentException("Demasiado largo para el código");
            byte[] d = new byte[Datos[v]]; d[0] = (byte)(0x40 | t.Length >> 4); d[1] = (byte)(t.Length << 4); for (int i = 0; i < t.Length; i++) { d[i + 1] |= (byte)(t[i] >> 4); d[i + 2] = (byte)(t[i] << 4); } for (int i = t.Length + 2, k = 0; i < d.Length; i++, k++) d[i] = (byte)(k % 2 == 0 ? 0xEC : 0x11);
            byte[] ec = Resto(d, Ecc[v]), todo = new byte[d.Length + ec.Length]; d.CopyTo(todo, 0); ec.CopyTo(todo, d.Length);
            int n = 17 + 4 * v; bool[,] m = new bool[n, n], fijo = new bool[n, n]; Action<int, int, bool> pon = delegate(int x, int y, bool b) { if (x < 0 || y < 0 || x >= n || y >= n) return; m[x, y] = b; fijo[x, y] = true; };
            for (int i = 0; i < n; i++) { pon(6, i, i % 2 == 0); pon(i, 6, i % 2 == 0); }
            foreach (Point c in new[] { new Point(3, 3), new Point(n - 4, 3), new Point(3, n - 4) }) for (int x = -4; x <= 4; x++) for (int y = -4; y <= 4; y++) { int l = Math.Max(Math.Abs(x), Math.Abs(y)); pon(c.X + x, c.Y + y, l != 2 && l != 4); }
            if (v > 1) for (int x = -2; x <= 2; x++) for (int y = -2; y <= 2; y++) pon(n - 7 + x, n - 7 + y, Math.Max(Math.Abs(x), Math.Abs(y)) != 1);
            Formato(0, n, pon); int bit = 0; for (int der = n - 1; der >= 1; der -= 2) { if (der == 6) der = 5; for (int k = 0; k < n; k++) for (int j = 0; j < 2; j++) { int x = der - j, y = ((der + 1) & 2) == 0 ? n - 1 - k : k; if (!fijo[x, y] && bit < todo.Length * 8) { m[x, y] = (todo[bit >> 3] >> (7 - (bit & 7)) & 1) != 0; bit++; } } }
            bool[,] mejor = null; int menos = int.MaxValue;
            for (int q = 0; q < 8; q++)
            {
                bool[,] c = (bool[,])m.Clone(); for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) if (!fijo[x, y] && Mascara(q, x, y)) c[x, y] = !c[x, y]; Formato(q, n, delegate(int x, int y, bool b) { c[x, y] = b; }); int p = Pena(c, n); if (p < menos) { menos = p; mejor = c; }
            }
            return mejor;
        }
        static bool Mascara(int q, int x, int y) { switch (q) { case 0: return (x + y) % 2 == 0; case 1: return y % 2 == 0; case 2: return x % 3 == 0; case 3: return (x + y) % 3 == 0; case 4: return (x / 3 + y / 2) % 2 == 0; case 5: return x * y % 2 + x * y % 3 == 0; case 6: return (x * y % 2 + x * y % 3) % 2 == 0; default: return ((x + y) % 2 + x * y % 3) % 2 == 0; } }
        static void Formato(int q, int n, Action<int, int, bool> pon)
        {
            int d = 1 << 3 | q, r = d; for (int i = 0; i < 10; i++) r = (r << 1) ^ ((r >> 9) * 0x537); int f = (d << 10 | r) ^ 0x5412; Func<int, bool> b = delegate(int i) { return (f >> i & 1) != 0; };
            for (int i = 0; i <= 5; i++) pon(8, i, b(i)); pon(8, 7, b(6)); pon(8, 8, b(7)); pon(7, 8, b(8)); for (int i = 9; i < 15; i++) pon(14 - i, 8, b(i)); for (int i = 0; i < 8; i++) pon(n - 1 - i, 8, b(i)); for (int i = 8; i < 15; i++) pon(8, n - 15 + i, b(i)); pon(8, n - 8, true);
        }
        static int Pena(bool[,] m, int n)
        {
            int p = 0, negros = 0; for (int a = 0; a < n; a++) for (int giro = 0; giro < 2; giro++) { int sigue = 0; bool antes = false; for (int b = 0; b < n; b++) { bool v = giro == 0 ? m[a, b] : m[b, a]; if (b > 0 && v == antes) { sigue++; if (sigue == 5) p += 3; else if (sigue > 5) p++; } else { sigue = 1; antes = v; } } }
            for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) { if (m[x, y]) negros++; if (x + 1 < n && y + 1 < n && m[x, y] == m[x + 1, y] && m[x, y] == m[x, y + 1] && m[x, y] == m[x + 1, y + 1]) p += 3; }
            return p + Math.Abs(negros * 20 - n * n * 10) / (n * n) * 10;
        }
        public static Bitmap Imagen(bool[,] m, int lado)
        {
            int n = m.GetLength(0); Bitmap b = new Bitmap(n * lado, n * lado, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(b)) using (SolidBrush t = new SolidBrush(Color.FromArgb(18, 20, 30))) { g.Clear(Color.White); for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) if (m[x, y]) g.FillRectangle(t, x * lado, y * lado, lado, lado); } return b;
        }
    }

    sealed class Traspaso { public string Nombre, Ruta; public long Total, Va; public int Estado, Cual, De; public bool Sale; public byte[] Mini; } // Estado: 0 en camino, 1 hecho, 2 a medias.

    // Servidor pequeno para pasar archivos por la red de casa. Solo escucha mientras el Portal esta abierto, en una sola direccion,
    // y solo responde a quien traiga la clave del codigo QR, que cambia cada vez que se abre.
    sealed class Servidor
    {
        const int Puerto = 52718, Tope = 16; TcpListener oye; volatile bool abierto; int dentro; long ultimo; public string Clave = "", Host = "", Direccion = "", Fallo = ""; public string Carpeta, Texto = ""; public Action Cambio = delegate { }; public Action<Traspaso> Llego = delegate { }, Viaja = delegate { }; public readonly List<Traspaso> Van = new List<Traspaso>(); public readonly HashSet<string> Idos = new HashSet<string>(); readonly Dictionary<string, byte[]> minis = new Dictionary<string, byte[]>();
        public readonly List<Traspaso> Llegan = new List<Traspaso>(); public readonly List<string> Salen = new List<string>(); readonly List<TcpClient> clientes = new List<TcpClient>();
        public bool Abierto { get { return abierto; } }
        public double Quieto { get { lock (Llegan) if (Llegan.Exists(delegate(Traspaso t) { return t.Estado == 0; })) return 0; return (DateTime.UtcNow - new DateTime(Interlocked.Read(ref ultimo))).TotalSeconds; } }
        void Uso() { Interlocked.Exchange(ref ultimo, DateTime.UtcNow.Ticks); }
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id, uint f, IntPtr t, out IntPtr r);
        public static string Descargas() { Guid g = new Guid("374DE290-123F-4565-9164-39C4925E467B"); IntPtr p; string s = null; if (SHGetKnownFolderPath(ref g, 0, IntPtr.Zero, out p) == 0) { s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); } return Path.Combine(s ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Portal"); }
        static bool DeCasa(IPAddress a) { if (a.AddressFamily != AddressFamily.InterNetwork) return false; byte[] b = a.GetAddressBytes(); return b[0] == 10 || b[0] == 127 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32 || b[0] == 169 && b[1] == 254; }
        // La direccion de este equipo en la red de casa: la que tiene salida, antes el cable o el Wi-Fi que una red virtual.
        public static IPAddress MiSitio()
        {
            IPAddress mejor = null; int nota = -1; foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue; IPInterfaceProperties p = n.GetIPProperties(); bool sale = false; foreach (GatewayIPAddressInformation g in p.GatewayAddresses) sale |= g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any);
                int v = (sale ? 4 : 0) + (n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 1 : 0) + (n.Description.IndexOf("virtual", StringComparison.OrdinalIgnoreCase) < 0 ? 1 : 0);
                foreach (UnicastIPAddressInformation u in p.UnicastAddresses) if (sale && DeCasa(u.Address) && v > nota) { nota = v; mejor = u.Address; }
            }
            return mejor;
        }
        public bool Abrir(IPAddress donde)
        {
            if (abierto) return true; Fallo = ""; if (donde == null) { Fallo = "Este equipo no está en una red"; return false; }
            try { oye = new TcpListener(donde, Puerto); oye.ExclusiveAddressUse = true; oye.Start(); } catch (SocketException) { try { oye = new TcpListener(donde, 0); oye.Start(); } catch (SocketException x) { Fallo = x.Message; return false; } }
            byte[] c = new byte[16]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(c); Clave = Convert.ToBase64String(c).TrimEnd('=').Replace('+', '-').Replace('/', '_'); Host = donde + ":" + ((IPEndPoint)oye.LocalEndpoint).Port; Direccion = "http://" + Host + "/" + Clave + "/"; abierto = true; Uso();
            TcpListener o = oye; Thread h = new Thread(delegate() { while (abierto && o == oye) { TcpClient t; try { t = o.AcceptTcpClient(); } catch (SocketException) { break; } catch (ObjectDisposedException) { break; } catch (InvalidOperationException) { break; } try { Atender(t); } catch (Exception x) { Firme.Apuntar(x); t.Close(); } } }); h.IsBackground = true; h.Start(); return true;
        }
        public void Cerrar() { if (!abierto) return; abierto = false; Clave = ""; try { oye.Stop(); } catch (SocketException) { } lock (clientes) { foreach (TcpClient t in clientes) t.Close(); clientes.Clear(); } Cambio(); }
        void Atender(TcpClient t)
        {
            if (!DeCasa(((IPEndPoint)t.Client.RemoteEndPoint).Address) || Interlocked.Increment(ref dentro) > Tope) { if (dentro > Tope) Interlocked.Decrement(ref dentro); t.Close(); return; }
            Thread h = new Thread(delegate() { lock (clientes) clientes.Add(t); try { t.ReceiveTimeout = t.SendTimeout = 30000; t.NoDelay = true; using (NetworkStream s = t.GetStream()) Una(s, t.Client); } catch (IOException) { } catch (SocketException) { } catch (ObjectDisposedException) { } catch (InvalidOperationException) { } catch (UnauthorizedAccessException) { } catch (Exception x) { Firme.Apuntar(x); } finally { t.Close(); lock (clientes) clientes.Remove(t); Interlocked.Decrement(ref dentro); } }); h.IsBackground = true; h.Start(); // Cada visita, en su hilo.
        }
        static void Di(Stream s, string que, string tipo, byte[] d, string mas = "") { byte[] c = Encoding.ASCII.GetBytes("HTTP/1.1 " + que + "\r\nContent-Type: " + tipo + "\r\nContent-Length: " + d.Length + "\r\nConnection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nX-Frame-Options: DENY\r\n" + mas + "\r\n"); s.Write(c, 0, c.Length); s.Write(d, 0, d.Length); }
        static void Di(Stream s, string que, string texto = "") { Di(s, que, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(texto)); }
        static bool Igual(string a, string b) { if (a.Length != b.Length || b.Length == 0) return false; int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i]; return d == 0; }
        static string Dato(string pide, string cual) { foreach (string q in pide.Split('&')) if (q.StartsWith(cual + "=")) return Uri.UnescapeDataString(q.Substring(cual.Length + 1)); return ""; }
        static int Numero(string pide, string cual) { int n; return int.TryParse(Dato(pide, cual), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out n) && n < 10000 ? n : 0; }
        void Una(Stream s, Socket hilo)
        {
            byte[] b = new byte[16384]; int n = 0, fin = -1; while (fin < 0 && n < b.Length) { int k = s.Read(b, n, b.Length - n); if (k <= 0) return; int desde = Math.Max(0, n - 3); n += k; for (int i = desde; i + 3 < n; i++) if (b[i] == 13 && b[i + 1] == 10 && b[i + 2] == 13 && b[i + 3] == 10) { fin = i + 4; break; } } if (fin < 0) { Di(s, "431 Too Large"); return; }
            string[] l = Encoding.ASCII.GetString(b, 0, fin).Split(new[] { "\r\n" }, StringSplitOptions.None), p = l[0].Split(' '); if (p.Length != 3) { Di(s, "400 Bad Request"); return; }
            Dictionary<string, string> c = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); for (int i = 1; i < l.Length; i++) { int q = l[i].IndexOf(':'); if (q > 0) c[l[i].Substring(0, q)] = l[i].Substring(q + 1).Trim(); }
            string host; if (!c.TryGetValue("Host", out host) || host != Host) { Di(s, "403 Forbidden"); return; } // Que ninguna otra pagina se haga pasar por el Portal.
            string ruta = p[1], pide = ""; int pregunta = ruta.IndexOf('?'); if (pregunta >= 0) { pide = ruta.Substring(pregunta + 1); ruta = ruta.Substring(0, pregunta); } string[] x = ruta.Split('/'); string clave = Clave; if (x.Length < 3 || !Igual(x[1], clave)) { Di(s, "404 Not Found"); return; }
            string que = x[2], cual = x.Length > 3 ? x[3] : "";
            if (p[0] == "GET" && que == "" && x.Length == 3) { Uso(); string uno = Guid.NewGuid().ToString("N"); Di(s, "200 OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Pagina.Replace("@UNO@", uno)), "Content-Security-Policy: default-src 'none'; img-src 'self' blob:; connect-src 'self'; form-action 'none'; base-uri 'none'; style-src 'nonce-" + uno + "'; script-src 'nonce-" + uno + "'\r\n"); return; }
            if (p[0] == "GET" && que == "lista") { StringBuilder j = new StringBuilder("["); lock (Salen) for (int i = 0; i < Salen.Count; i++) { FileInfo f = new FileInfo(Salen[i]); if (f.Exists) j.Append(j.Length > 1 ? "," : "").Append("{\"i\":").Append(i).Append(",\"n\":").Append(Cita(f.Name)).Append(",\"t\":").Append(f.Length).Append(",\"f\":").Append(Foto(f.Name) == null ? "false" : "true").Append("}"); } Di(s, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(j.Append("]").ToString())); return; }
            if (p[0] == "GET" && (que == "bajar" || que == "ver")) { Bajar(s, cual, que == "ver", pide, hilo); return; }
            if (p[0] == "GET" && que == "mini") { Pequena(s, cual); return; }
            if (p[0] == "POST" && (que == "subir" || que == "texto" || que == "mini"))
            {
                string largo; long total; if (!c.TryGetValue("Content-Length", out largo) || !long.TryParse(largo, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out total)) { Di(s, "411 Length Required"); return; }
                string espera; Action sigue = delegate { if (c.TryGetValue("Expect", out espera)) { byte[] a = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n"); s.Write(a, 0, a.Length); } }; Uso(); if (que == "subir") Subir(s, pide, total, b, fin, n - fin, sigue); else if (que == "mini") Guardar(s, pide, total, b, fin, n - fin, sigue); else Escrito(s, total, b, fin, n - fin, sigue); return;
            }
            Di(s, "404 Not Found");
        }
        static string Cita(string t) { StringBuilder r = new StringBuilder("\""); foreach (char c in t) if (c < 32 || c == '"' || c == '\\' || c == '<' || c > 126) r.Append("\\u").Append(((int)c).ToString("x4")); else r.Append(c); return r.Append("\"").ToString(); }
        static string Foto(string n) { switch (Path.GetExtension(n).ToLowerInvariant()) { case ".jpg": case ".jpeg": return "image/jpeg"; case ".png": return "image/png"; case ".gif": return "image/gif"; case ".webp": return "image/webp"; case ".heic": return "image/heic"; default: return null; } }
        // Una vista pequena de lo que se va a mandar, para que el movil pueda ensenarla mientras llega lo demas.
        void Pequena(Stream s, string cual)
        {
            int i; string r = null; if (int.TryParse(cual, out i)) lock (Salen) if (i >= 0 && i < Salen.Count) r = Salen[i]; if (r == null || !File.Exists(r)) { Di(s, "404 Not Found"); return; } Uso();
            using (Bitmap b = Vuelo.Vista(r, null, r)) using (Bitmap c = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb)) using (MemoryStream m = new MemoryStream()) { using (Graphics g = Graphics.FromImage(c)) { g.Clear(Color.White); g.DrawImage(b, 0, 0, b.Width, b.Height); } c.Save(m, ImageFormat.Jpeg); Di(s, "200 OK", "image/jpeg", m.ToArray()); }
        }
        // La vista pequena de lo que el movil esta a punto de mandar. Solo se guardan las ultimas, y en memoria.
        void Guardar(Stream s, string pide, long total, byte[] ya, int desde, int hay, Action sigue)
        {
            string k = Dato(pide, "k"); if (total > 400000 || total < 1 || k.Length < 1 || k.Length > 24) { Di(s, "413 Too Large"); return; } sigue(); byte[] b = Cuerpo(s, total, ya, desde, hay); if (b == null) return;
            lock (minis) { if (minis.Count > 7) minis.Clear(); minis[k] = b; } Di(s, "200 OK", "bien");
        }
        static byte[] Cuerpo(Stream s, long total, byte[] ya, int desde, int hay) { byte[] b = new byte[total]; int n = (int)Math.Min(hay, total); Array.Copy(ya, desde, b, 0, n); while (n < total) { int k = s.Read(b, n, (int)total - n); if (k <= 0) return null; n += k; } return b; }
        // Lo mandado llego cuando el otro lado cierra; hasta entonces puede estar a medio camino. Si solo tarda en cerrar, se da por bueno.
        static bool Recibido(Stream s, Socket hilo) { try { hilo.Shutdown(SocketShutdown.Send); hilo.ReceiveTimeout = 8000; byte[] b = new byte[64]; while (s.Read(b, 0, 64) > 0) { } return true; } catch (IOException x) { SocketException q = x.InnerException as SocketException; return q != null && q.SocketErrorCode == SocketError.TimedOut; } }
        void Bajar(Stream s, string cual, bool ver, string pide, Socket hilo)
        {
            int i; string r = null; if (int.TryParse(cual, out i)) lock (Salen) if (i >= 0 && i < Salen.Count) r = Salen[i]; if (r == null || !File.Exists(r)) { Di(s, "404 Not Found"); return; } string n = Path.GetFileName(r), tipo = Foto(n); if (ver && tipo == null) { Di(s, "404 Not Found"); return; } Uso();
            using (FileStream f = new FileStream(r, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long falta = f.Length; byte[] c = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: " + (ver ? tipo : "application/octet-stream") + "\r\nContent-Length: " + falta + "\r\nConnection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nContent-Disposition: " + (ver ? "inline" : "attachment") + "; filename*=UTF-8''" + Uri.EscapeDataString(n) + "\r\n\r\n"); s.Write(c, 0, c.Length);
                Traspaso t = new Traspaso { Nombre = n, Ruta = r, Total = falta, Sale = true, Cual = Numero(pide, "i"), De = Numero(pide, "de") }; bool cuenta; lock (Van) { cuenta = !(ver && Idos.Contains(r)) && !Van.Exists(delegate(Traspaso x) { return x.Ruta == r; }); if (cuenta) Van.Add(t); } if (cuenta) Viaja(t);
                try { byte[] b = new byte[65536]; int k, visto = 0; while (falta > 0 && (k = f.Read(b, 0, (int)Math.Min(b.Length, falta))) > 0) { s.Write(b, 0, k); falta -= k; t.Va += k; int c1 = (int)(t.Va * 100 / t.Total); if (c1 != visto) { visto = c1; Uso(); if (cuenta) Cambio(); } } if (falta == 0 && Recibido(s, hilo)) { t.Estado = 1; lock (Van) Idos.Add(r); } }
                finally { if (t.Estado == 0) t.Estado = 2; lock (Van) Van.Remove(t); Uso(); Cambio(); }
            }
        }
        // El nombre viene de fuera: solo queda la ultima parte, sin nada que pueda sacarlo de la carpeta.
        public static string Limpio(string n)
        {
            int c = n.LastIndexOfAny(new[] { '/', '\\' }); if (c >= 0) n = n.Substring(c + 1); StringBuilder r = new StringBuilder(); foreach (char q in n) r.Append(q < 32 || Array.IndexOf(Path.GetInvalidFileNameChars(), q) >= 0 || q >= '\u202A' && q <= '\u202E' || q >= '\u2066' && q <= '\u2069' ? '_' : q); n = r.ToString().Trim().TrimEnd('.', ' ');
            string solo = Path.GetFileNameWithoutExtension(n), ext = Path.GetExtension(n); if (ext.Length > 20) { solo = n; ext = ""; } if (solo.Length > 100) solo = solo.Substring(0, 100); string raiz = solo.Split('.')[0].Trim().ToUpperInvariant(); if (solo == "" || raiz == "CON" || raiz == "PRN" || raiz == "AUX" || raiz == "NUL" || raiz.Length == 4 && (raiz.StartsWith("COM") || raiz.StartsWith("LPT"))) solo = "archivo " + solo; return solo.Trim() + ext;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint a, uint c, IntPtr s, uint d, uint f, IntPtr t);
        // La misma marca que pone un navegador: Windows avisa antes de abrir un programa que vino de fuera.
        static void Marcar(string r) { using (var h = CreateFile(r + ":Zone.Identifier", 0x40000000, 0, IntPtr.Zero, 2, 0, IntPtr.Zero)) if (!h.IsInvalid) using (FileStream f = new FileStream(h, FileAccess.Write)) { byte[] b = Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n"); f.Write(b, 0, b.Length); } }
        static readonly object nombres = new object();
        void Subir(Stream s, string pide, long total, byte[] ya, int desde, int hay, Action sigue)
        {
            string n = Limpio(Dato(pide, "n")); Directory.CreateDirectory(Carpeta); if (total > new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Carpeta))).AvailableFreeSpace - 1073741824L) { Di(s, "507 Insufficient Storage"); return; }
            byte[] mini; lock (minis) { string clave = Dato(pide, "k"); if (minis.TryGetValue(clave, out mini)) minis.Remove(clave); } Traspaso t = new Traspaso { Nombre = n, Total = total, Mini = mini, Cual = Numero(pide, "i"), De = Numero(pide, "de") }; lock (Llegan) { Llegan.Insert(0, t); if (Llegan.Count > 60) Llegan.RemoveAll(delegate(Traspaso v) { return v.Estado != 0 && Llegan.IndexOf(v) >= 60; }); } string temporal = Path.Combine(Carpeta, Guid.NewGuid().ToString("N") + ".parte"); Viaja(t); Cambio();
            try
            {
                sigue(); using (FileStream f = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    int k = (int)Math.Min(hay, total); f.Write(ya, desde, k); t.Va = k; byte[] b = new byte[131072]; int visto = 0; while (t.Va < total) { k = s.Read(b, 0, (int)Math.Min(b.Length, total - t.Va)); if (k <= 0) throw new IOException("cortado"); f.Write(b, 0, k); t.Va += k; int c = (int)(t.Va * 100 / total); if (c != visto) { visto = c; Uso(); Cambio(); } }
                }
                Marcar(temporal); lock (nombres) { string r = Path.Combine(Carpeta, n); for (int i = 2; File.Exists(r) || Directory.Exists(r); i++) r = Path.Combine(Carpeta, Path.GetFileNameWithoutExtension(n) + " (" + i + ")" + Path.GetExtension(n)); File.Move(temporal, r); t.Ruta = r; t.Nombre = Path.GetFileName(r); }
                t.Estado = 1; Uso(); Di(s, "200 OK", "bien"); Llego(t);
            }
            finally { if (t.Estado == 0) { t.Estado = 2; try { File.Delete(temporal); } catch (IOException) { } } Cambio(); }
        }
        void Escrito(Stream s, long total, byte[] ya, int desde, int hay, Action sigue)
        {
            if (total > 100000 || total < 1) { Di(s, "413 Too Large"); return; } sigue(); byte[] b = Cuerpo(s, total, ya, desde, hay); if (b == null) return;
            Texto = Encoding.UTF8.GetString(b); Di(s, "200 OK", "bien"); Cambio(); Llego(null);
        }

        const string Pagina = @"<!DOCTYPE html><html><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1,viewport-fit=cover'><meta name=robots content=noindex><meta name=theme-color content='#fbf6ef' media='(prefers-color-scheme:light)'><meta name=theme-color content='#14211f' media='(prefers-color-scheme:dark)'><title>Portal · Vitral Dock</title><style nonce='@UNO@'>
:root{color-scheme:light dark;--tinta:#1d2b2a;--suave:#53625f;--fondo:#fbf6ef;--m1:#8fe3d4;--m2:#ffd0a1;--m3:#ffb9b0;--vidrio:#ffffff9e;--filo:#ffffffd9;--linea:#1d2b2a1a;--fuerte:#0b7568;--sobre:#fff;--mal:#b3261e;--sombra:0 14px 34px #7a5b3a26}
@media (prefers-color-scheme:dark){:root{--tinta:#f4f1ea;--suave:#b7c4c0;--fondo:#14211f;--m1:#0f6a5f;--m2:#7a4a1c;--m3:#6d2f33;--vidrio:#ffffff17;--filo:#ffffff30;--linea:#ffffff1f;--fuerte:#6fe0cd;--sobre:#0d2421;--mal:#ffb4ab;--sombra:0 14px 34px #0006}}
*{box-sizing:border-box;-webkit-tap-highlight-color:transparent}[hidden]{display:none!important}html{background:var(--fondo)}
body{margin:0;min-height:100vh;min-height:100dvh;font:17px/1.4 -apple-system,'Segoe UI Variable Text','Segoe UI',sans-serif;color:var(--tinta);-webkit-user-select:none;user-select:none}
body::before{content:'';position:fixed;inset:0;z-index:-1;background:radial-gradient(75vmax 60vmax at -10% -5%,var(--m1),transparent 70%),radial-gradient(70vmax 60vmax at 115% 35%,var(--m2),transparent 70%),radial-gradient(70vmax 55vmax at 20% 112%,var(--m3),transparent 70%),var(--fondo)}
main{max-width:480px;min-height:100vh;min-height:100dvh;margin:auto;display:flex;flex-direction:column;padding:max(18px,env(safe-area-inset-top)) 20px calc(100px + env(safe-area-inset-bottom))}
header{display:flex;align-items:center;justify-content:center;gap:8px;font-weight:600;min-height:44px}header i{width:9px;height:9px;border-radius:50%;background:#18a673}header.no i{background:#d9483b}
button,.b{font:inherit;color:inherit;border:0;background:none;padding:0;cursor:pointer}button:focus-visible,a:focus-visible,textarea:focus-visible,input:focus-visible+*{outline:3px solid var(--fuerte);outline-offset:3px}
.v{background:var(--vidrio);border:1px solid var(--filo);box-shadow:var(--sombra);-webkit-backdrop-filter:blur(22px) saturate(1.5);backdrop-filter:blur(22px) saturate(1.5)}
input[type=file]{position:absolute;width:1px;height:1px;opacity:0;pointer-events:none}
#envia{flex:1;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:22px}
#aro{position:relative;width:min(80vw,40vh,330px);min-width:236px;aspect-ratio:1;border-radius:50%;display:block;transition:transform .35s cubic-bezier(.3,1.5,.5,1)}#aro:active,#aro.encima{transform:scale(.96)}#aro.listo{animation:bota .6s cubic-bezier(.3,1.6,.5,1)}@keyframes bota{40%{transform:scale(1.06)}}
#aro svg.c{position:absolute;inset:0;width:100%;height:100%;overflow:visible;filter:drop-shadow(0 12px 22px #7a5b3a40)}#gira,#gira2{transform-origin:150px 150px;animation:gira 70s linear infinite}#gira2{animation:gira 95s linear infinite reverse}@keyframes gira{to{transform:rotate(360deg)}}.va #gira,.va #gira2{animation-play-state:paused}
.p{transition:opacity .4s}.va .p{opacity:.2}.va .p.si,.listo .p{opacity:1}
#centro{position:absolute;inset:23%;border-radius:50%;display:flex;flex-direction:column;align-items:center;justify-content:center;text-align:center;gap:4px;font-weight:700;font-size:clamp(17px,5vw,20px);line-height:1.2}#centro svg{width:34px;height:34px}#centro b{font-size:34px;letter-spacing:-.02em;font-variant-numeric:tabular-nums}
#aro.llega{animation:abre .9s cubic-bezier(.3,1.5,.5,1)}@keyframes abre{30%{transform:scale(1.1)}60%{transform:scale(.98)}}#centro img{width:100%;height:100%;object-fit:cover;border-radius:50%}#centro.con{overflow:hidden;padding:0}.sale{animation:sale 1s cubic-bezier(.2,1.2,.3,1) both}@keyframes sale{from{transform:scale(.05);opacity:0}}.nuevo{animation:sale .7s cubic-bezier(.2,1.4,.4,1) both}#n.salta{animation:bota .7s 2}
.vuela{position:absolute;left:50%;top:50%;width:74px;height:74px;margin:-37px;border-radius:18px;object-fit:cover;pointer-events:none;box-shadow:0 8px 20px #0003}
#sitio{display:grid;place-items:center;width:100%}#sitio>*{grid-area:1/1}#sitio.v2 #aro{visibility:hidden}#vuelo{position:relative;width:100%;max-width:440px;aspect-ratio:340/222;opacity:0;pointer-events:none;transition:opacity .35s}.v2 #vuelo{opacity:1}#vuelo canvas{position:absolute;inset:0;width:100%;height:100%}
#dice{min-height:92px;text-align:center;color:var(--suave);max-width:100%}#dice strong{display:block;color:var(--tinta);overflow:hidden;text-overflow:ellipsis;white-space:nowrap}#dice button{color:var(--fuerte);font-weight:600;padding:8px 14px;margin-top:2px}
#tres{display:grid;grid-template-columns:repeat(3,1fr);gap:12px;width:100%}#tres .b{border-radius:24px;padding:15px 4px 12px;text-align:center;font-size:15px;font-weight:600;transition:transform .2s;display:block}#tres .b:active{transform:scale(.95)}#tres svg{display:block;width:27px;height:27px;margin:0 auto 6px}#tres>:nth-child(1) svg{color:#0d8f80}#tres>:nth-child(2) svg{color:#d9641f}#tres>:nth-child(3) svg{color:#d6456d}
nav{position:fixed;left:50%;bottom:calc(16px + env(safe-area-inset-bottom));transform:translateX(-50%);width:min(440px,calc(100% - 40px));display:flex;border-radius:30px;padding:5px;z-index:2}nav button{flex:1;min-height:48px;border-radius:25px;font-weight:600;position:relative;z-index:1;transition:color .25s}nav::before{content:'';position:absolute;top:5px;bottom:5px;left:5px;width:calc(50% - 5px);border-radius:25px;background:var(--fuerte);transition:transform .45s cubic-bezier(.3,1.35,.5,1)}nav.d::before{transform:translateX(100%)}nav [aria-selected=true]{color:var(--sobre)}
#n{display:inline-block;min-width:22px;border-radius:11px;padding:0 6px;margin-left:6px;font-size:14px;line-height:22px;background:#c8321f;color:#fff}
#recibe{flex:1;padding-top:12px}h1{font-size:28px;letter-spacing:-.02em;margin:0 0 14px}#fotos{display:grid;grid-template-columns:repeat(3,1fr);gap:8px}#fotos button{aspect-ratio:1;border-radius:20px;overflow:hidden;background:var(--linea)}#fotos img{width:100%;height:100%;object-fit:cover;display:block}
#archivos{list-style:none;margin:14px 0 0;padding:0 16px;border-radius:24px}#archivos:empty{display:none}#archivos li{display:flex;align-items:center;gap:12px;padding:13px 0;border-top:1px solid var(--linea)}#archivos li:first-child{border:0}#archivos div{flex:1;min-width:0}#archivos b{display:block;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-weight:600}small{color:var(--suave);font-size:14px}
.ll{background:var(--fuerte);color:var(--sobre);border-radius:20px;padding:10px 16px;font-weight:600;font-size:15px;text-decoration:none;text-align:center;display:block}
#vacio{text-align:center;color:var(--suave);padding:16vh 16px 0}#vacio svg{width:52px;height:52px;opacity:.7}#vacio strong{display:block;color:var(--tinta);font-size:19px;margin:8px 0 2px}
.hoja{position:fixed;inset:0;z-index:5;background:#0b1514a6;display:flex;flex-direction:column;justify-content:flex-end}.hoja form{background:var(--fondo);border-radius:32px 32px 0 0;padding:22px 20px calc(22px + env(safe-area-inset-bottom));animation:sube .4s cubic-bezier(.2,1,.3,1);max-width:520px;width:100%;margin:0 auto}@keyframes sube{from{transform:translateY(100%)}}.hoja h2{margin:0 0 12px;font-size:21px}textarea{width:100%;height:130px;resize:none;border:1px solid var(--linea);border-radius:20px;padding:14px;font:inherit;color:inherit;background:var(--vidrio);-webkit-user-select:text;user-select:text}textarea::placeholder{color:var(--suave)}.dos{display:flex;gap:10px;margin-top:12px}.dos>*{flex:1;min-height:50px;font-size:17px;border-radius:25px;font-weight:600}.gris{background:var(--linea)}
#foto{background:#0b1514f2;justify-content:center;align-items:center;gap:14px;padding:max(20px,env(safe-area-inset-top)) 16px calc(20px + env(safe-area-inset-bottom));color:#fff}#foto img{max-width:100%;max-height:68vh;border-radius:20px;-webkit-user-select:auto;user-select:auto;-webkit-touch-callout:default}#foto p{margin:0;text-align:center}#foto .dos{width:100%;max-width:420px;margin:0}#foto .gris{background:#ffffff2b}#foto .ll{background:#fff;color:#14211f;line-height:30px}
#fin{position:fixed;inset:0;z-index:9;background:var(--fondo);display:flex;flex-direction:column;align-items:center;justify-content:center;text-align:center;padding:32px;gap:8px}#fin svg{width:76px;height:76px;color:var(--mal)}#fin strong{font-size:24px}#fin p{margin:0;color:var(--suave);max-width:300px}
@media (prefers-reduced-motion:reduce){*,*::before{animation:none!important;transition:none!important}}@media (max-height:640px){#envia{gap:12px}#aro{min-width:200px}}
</style></head><body>
<svg width=0 height=0 aria-hidden=true><defs><g id=i-mas fill=none stroke=currentColor stroke-width=2.6 stroke-linecap=round><path d='M12 5v14M5 12h14'/></g><g id=i-ok fill=none stroke=currentColor stroke-width=2.6 stroke-linecap=round stroke-linejoin=round><path d='M5 12.500l4.500 4.500L19 7.500'/></g><g id=i-cam fill=none stroke=currentColor stroke-width=2 stroke-linejoin=round><path d='M4 8h3.500L9 5.500h6L16.500 8H20a1 1 0 011 1v9a1 1 0 01-1 1H4a1 1 0 01-1-1V9a1 1 0 011-1z'/><circle cx=12 cy=13 r=3.400 /></g><g id=i-arc fill=none stroke=currentColor stroke-width=2 stroke-linejoin=round><path d='M6 3h8l4 4v14H6zM14 3v4h4'/></g><g id=i-tex fill=none stroke=currentColor stroke-width=2 stroke-linecap=round><path d='M5 6h14M12 6v13'/></g><g id=i-pc fill=none stroke=currentColor stroke-width=1.700 stroke-linecap=round stroke-linejoin=round><rect x=3 y=4 width=18 height=12 rx=2 /><path d='M9 20h6M12 16v4'/></g></defs></svg>
<main><header id=con><i></i><span data-t=con role=status></span></header>
<section id=envia><div id=sitio><button id=aro type=button><svg class=c viewBox='0 0 300 300' aria-hidden=true><g id=gira></g><g id=gira2 opacity=.55></g></svg><span id=centro class=v></span></button><div id=vuelo aria-hidden=true><canvas id=c2></canvas><canvas id=c3></canvas></div></div>
<div id=dice aria-live=polite></div>
<div id=tres><button class='b v' type=button id=bcam><svg viewBox='0 0 24 24' aria-hidden=true><use href='#i-cam'/></svg><span data-t=cam></span></button><button class='b v' type=button id=barc><svg viewBox='0 0 24 24' aria-hidden=true><use href='#i-arc'/></svg><span data-t=arc></span></button><button class='b v' type=button id=btex><svg viewBox='0 0 24 24' aria-hidden=true><use href='#i-tex'/></svg><span data-t=tex></span></button></div>
<input type=file id=f multiple accept='image/*,video/*' tabindex=-1 aria-hidden=true><input type=file id=fcam accept='image/*' capture=environment tabindex=-1 aria-hidden=true><input type=file id=farc multiple tabindex=-1 aria-hidden=true></section>
<section id=recibe hidden><h1 data-t=desde></h1><div id=fotos></div><ul id=archivos class=v></ul><div id=vacio><svg viewBox='0 0 24 24' aria-hidden=true><use href='#i-pc'/></svg><strong data-t=nada></strong><span data-t=nada2></span></div></section></main>
<nav id=nav class=v role=tablist><button role=tab id=t1 aria-selected=true data-t=enviar></button><button role=tab id=t2 aria-selected=false><span data-t=recibir></span><span id=n hidden></span></button></nav>
<div class=hoja id=hoja hidden><form><h2 data-t=texto></h2><textarea id=x maxlength=20000></textarea><div class=dos><button type=button class=gris id=xno data-t=cancelar></button><button class=ll id=m data-t=enviar></button></div></form></div>
<div class=hoja id=foto hidden><img id=grande alt=''><p data-t=manten></p><div class=dos><button type=button class=gris id=cierra data-t=cerrar></button><a class=ll id=baja data-t=bajar></a></div></div>
<div id=fin hidden role=alert><svg viewBox='0 0 24 24' aria-hidden=true><use href='#i-pc'/></svg><strong data-t=fin></strong><p data-t=fin2></p></div>
<script nonce='@UNO@'>
var es=/^es/.test(navigator.language),T=es?{con:'Conectado a tu PC',sin:'Sin conexión',toca:'Toca para enviar fotos',ayuda:'Elige una o varias. Llegan al momento a tu PC.',cam:'Cámara',arc:'Archivos',tex:'Texto',enviar:'Enviar',recibir:'Recibir',desde:'Desde tu PC',nada:'Todavía no hay nada',nada2:'Arrastra archivos al Portal de tu PC y saldrán aquí.',texto:'Enviar un texto o enlace',lugar:'Escribe o pega aquí',cancelar:'Cancelar',cerrar:'Cerrar',bajar:'Descargar',manten:'Mantén pulsada la foto para guardarla en Fotos.',fin:'El Portal está cerrado',fin2:'Ábrelo otra vez en tu PC y escanea el código nuevo.',viene:'Viene de tu PC',llego:'Llegó de tu PC',ver:'Ver',mas:' más',listo:'¡Listo!',uno:'Ya está en tu PC',varios:' cosas ya están en tu PC',txt:'El texto ya está en tu PC',de:' de ',fallo:'No se pudo enviar',fallos:' no se pudieron enviar',otra:'Reintentar'}:{con:'Connected to your PC',sin:'No connection',toca:'Tap to send photos',ayuda:'Pick one or more. They reach your PC right away.',cam:'Camera',arc:'Files',tex:'Text',enviar:'Send',recibir:'Receive',desde:'From your PC',nada:'Nothing here yet',nada2:'Drag files into the Portal on your PC and they will show up here.',texto:'Send a text or link',lugar:'Type or paste here',cancelar:'Cancel',cerrar:'Close',bajar:'Download',manten:'Touch and hold the photo to save it to Photos.',fin:'The Portal is closed',fin2:'Open it again on your PC and scan the new code.',viene:'Coming from your PC',llego:'New from your PC',ver:'View',mas:' more',listo:'Done!',uno:'It is on your PC',varios:' items are on your PC',txt:'The text is on your PC',de:' of ',fallo:'Could not send',fallos:' could not be sent',otra:'Try again'};
var $=function(i){return document.getElementById(i)},N='http://www.w3.org/2000/svg';document.documentElement.lang=es?'es':'en';document.querySelectorAll('[data-t]').forEach(function(e){e.textContent=T[e.dataset.t]});$('x').placeholder=T.lugar;$('x').setAttribute('aria-label',T.texto);
function e(t,c,x){var n=document.createElement(t);if(c)n.className=c;if(x!=null)n.textContent=x;return n}function kb(n){return n>=1e9?(n/1e9).toFixed(1)+' GB':n>=1e6?(n/1e6).toFixed(1)+' MB':Math.max(1,Math.round(n/1e3))+' KB'}
// Granos de luz: la foto se deshace en un marco y se arma en el otro. Va siempre detras de lo que ha cruzado de verdad.
var V=(function(){var o={si:false,vivo:function(){return false},cierra:function(){}};if(!window.Promise||matchMedia('(prefers-reduced-motion:reduce)').matches)return o;
var c2=$('c2'),c3=$('c3'),g=c2.getContext('2d'),G=null,u={},tex,X=130,Y=92,M=[],k=0,q=0,an=.36,rit=0,fin=-1,ida=true,t=0,lleva=0,espera=0,bien=0,anda=0,reloj=0,vez=0,puesta=null,dicho=-1;
var VS=`#version 300 es
precision highp float;uniform vec4 A,B,m,v;uniform vec2 f;uniform sampler2D foto;out vec4 col;out float jun;
float az(float n){return fract(sin(n*127.1+311.7)*43758.5453);}
vec2 cubre(vec2 u,vec2 t){float q=t.x/t.y;return (u-.5)*(q>f.x?vec2(1.,f.x/q):vec2(q/f.x,1.))+.5;}
float caja(vec2 p,vec2 h,float r){vec2 d=abs(p)-h+r;return length(max(d,0.))+min(max(d.x,d.y),0.)-r;}
void main(){float id=float(gl_VertexID);vec2 u=(vec2(mod(id,130.),floor(id/130.))+.5)/vec2(130.,92.);float r1=az(id),r2=az(id+.37),r3=az(id+.71),t=m.x;
float turno=((1.-u.x)*.34+.16*(.5+.5*sin(u.y*9.+u.x*4.))+r1*.10)/.6,sale=.02+turno*(.97-m.w);
float x=clamp((m.y-sale)/m.w,0.,1.),e=x*x*x*(x*(x*6.-15.)+10.),s=max(sin(3.14159*e),0.),j=pow(s,.8);
float gi=e*9.5+(r2<.5?0.:3.14159)+u.y*1.6-t*.6,rad=(16.+22.*r3)*pow(s,1.2);vec2 p=mix(A.xy+(u-.5)*A.zw,B.xy+(u-.5)*B.zw,e);p.y=mix(p.y,A.y+7.*sin(e*6.28+t),j*.86);
p+=vec2(cos(gi)*rad*.35,sin(gi)*rad)+(vec2(az(id+2.),az(id+3.))-.5)*7.*j;vec2 l=e<.5?A.zw:B.zw;float z=cos(gi)*j;vec3 c=textureLod(foto,cubre(u,l),1.).rgb;
c=mix(min(c*mix(1.,1.12,clamp(j*6.,0.,1.)),1.),vec3(1.),j*(.16+.34*pow(.5+.5*sin(t*7.+r2*40.),6.))*v.z);float op=mix(1.,.55+.45*z,j);if(j<.02&&caja((u-.5)*l,l*.5,10.)>0.)op=0.;
vec2 w=mix(A.zw,B.zw,e)/vec2(130.,92.)*1.5;float tam=mix(max(w.x,w.y),1.5+1.5*max(z,0.)+.6*r3,clamp(j*1.2,0.,1.));
if(m.z>=0.){float h=clamp(m.z*1.3-r1*.35,0.,1.),a=r2*6.283,rr=25.+(8.+66.*r3)*(1.-pow(1.-h,3.));op=mod(id,9.)<1.&&h>0.?1.-h:0.;p=B.xy+vec2(cos(a),sin(a))*rr;tam=2.4;j=1.;}
col=vec4(c,1.)*op*v.x;jun=j;gl_PointSize=tam*v.y;gl_Position=op<=.002?vec4(2.,2.,0.,1.):vec4(p.x/170.-1.,1.-p.y/111.,0.,1.);}`,
FS=`#version 300 es
precision mediump float;in vec4 col;in float jun;out vec4 o;void main(){float r=length(gl_PointCoord-.5)*2.;o=col*mix(1.,1.-smoothstep(.55,1.,r),smoothstep(0.,.12,jun));}`;
try{G=c3.getContext('webgl2',{alpha:true,premultipliedAlpha:true,antialias:false});if(!G||!G.getParameter(G.MAX_VERTEX_TEXTURE_IMAGE_UNITS))return o;var pr=G.createProgram();[[G.VERTEX_SHADER,VS],[G.FRAGMENT_SHADER,FS]].forEach(function(a){var s=G.createShader(a[0]);G.shaderSource(s,a[1]);G.compileShader(s);if(!G.getShaderParameter(s,G.COMPILE_STATUS))throw 0;G.attachShader(pr,s)});G.linkProgram(pr);if(!G.getProgramParameter(pr,G.LINK_STATUS))throw 0;G.useProgram(pr);['A','B','m','v','f','foto'].forEach(function(n){u[n]=G.getUniformLocation(pr,n)});G.enable(G.BLEND);G.blendFunc(G.ONE,G.ONE_MINUS_SRC_ALPHA);tex=G.createTexture()}catch(x){return o}
c3.addEventListener('webglcontextlost',function(){o.si=false;var f=o.alfin;o.cierra();if(f)f()});
function su(x){x=Math.max(0,Math.min(1,x));return x*x*(3-2*x)}
function marcos(){var a=[62,92,84,124],b=[278,92,84,124];return ida?[a,[256,92,124,84]]:[[84,92,124,84],b]}
function sube(c){if(puesta==c)return;puesta=c;G.bindTexture(G.TEXTURE_2D,tex);G.texImage2D(G.TEXTURE_2D,0,G.RGBA,G.RGBA,G.UNSIGNED_BYTE,c);G.generateMipmap(G.TEXTURE_2D);G.texParameteri(G.TEXTURE_2D,G.TEXTURE_MIN_FILTER,G.LINEAR_MIPMAP_LINEAR);G.texParameteri(G.TEXTURE_2D,G.TEXTURE_WRAP_S,G.CLAMP_TO_EDGE);G.texParameteri(G.TEXTURE_2D,G.TEXTURE_WRAP_T,G.CLAMP_TO_EDGE)}
function caja(x,y,w,h,r){g.beginPath();g.moveTo(x+r,y);g.arcTo(x+w,y,x+w,y+h,r);g.arcTo(x+w,y+h,x,y+h,r);g.arcTo(x,y+h,x,y,r);g.arcTo(x,y,x+w,y,r);g.closePath()}
function foto(c,m,op){if(op<=0)return;var e=Math.max(m[2]/c.width,m[3]/c.height),a=c.width*e,b=c.height*e;g.save();g.globalAlpha=op;caja(m[0]-m[2]/2,m[1]-m[3]/2,m[2],m[3],10);g.clip();g.drawImage(c,m[0]-a/2,m[1]-b/2,a,b);g.restore()}
function aparato(x,pc){g.lineWidth=1.8;g.lineCap='round';if(pc){caja(x-12,187,24,15.5,3);g.stroke();g.beginPath();g.moveTo(x-5,206.5);g.lineTo(x+5,206.5);g.stroke()}else{caja(x-6.5,185,13,22,3.8);g.stroke();g.beginPath();g.moveTo(x-1.6,203);g.lineTo(x+1.6,203);g.stroke()}}
function color(n){return getComputedStyle(document.documentElement).getPropertyValue(n).trim()}
function dibuja(){var w=c2.clientWidth;if(!w||!M.length)return;var E=Math.min(3,devicePixelRatio||1)*w/340,W=Math.round(340*E),H=Math.round(222*E),tinta=color('--tinta');[c2,c3].forEach(function(c){if(c.width!=W||c.height!=H){c.width=W;c.height=H}});G.viewport(0,0,W,H);G.clearColor(0,0,0,0);G.clear(G.COLOR_BUFFER_BIT);g.setTransform(E,0,0,E,0,0);g.clearRect(0,0,340,222);
var a=marcos(),A=a[0],B=a[1],c=M[k];g.strokeStyle=tinta;[A,B].forEach(function(m){caja(m[0]-m[2]/2-6,m[1]-m[3]/2-6,m[2]+12,m[3]+12,16);g.fillStyle=color('--vidrio');g.fill();g.globalAlpha=.32;g.lineWidth=1.3;g.stroke();g.globalAlpha=1});
aparato(A[0],!ida);aparato(B[0],ida);if(fin>=0){var z=c;for(var i=k;i>=0;i--)if(!M[i].mal){z=M[i];break}foto(z.f,B,1);sube(z.f)}else{if(k&&!M[k-1].mal)foto(M[k-1].f,B,1-su((q-.28)*3.2));foto(c.f,A,(k?su(espera*5):1)*(1-su((q-.008)*90)));foto(c.f,B,su((q-.975)*44));sube(c.f);if(!c.mal){g.font='700 17px -apple-system,Segoe UI,sans-serif';g.textAlign='center';g.textBaseline='middle';g.fillStyle=tinta;g.fillText(Math.floor(o.parte()*100)+' %',(A[0]+A[2]/2+B[0]-B[2]/2)/2,196)}}
if(q>0||fin>=0){G.uniform4f(u.A,A[0],A[1],A[2],A[3]);G.uniform4f(u.B,B[0],B[1],B[2],B[3]);G.uniform4f(u.m,t,fin>=0?1:q,fin,an);G.uniform4f(u.v,1,E,matchMedia('(prefers-color-scheme:dark)').matches?1:.35,0);G.uniform2f(u.f,puesta.width/puesta.height,0);G.uniform1i(u.foto,0);G.drawArrays(G.POINTS,0,X*Y)}
if(fin>.2&&bien){var h=fin-.2,s=1-Math.exp(-7*h)*Math.cos(9*h);g.save();g.translate(B[0],B[1]);for(i=0;i<2;i++){var r=(h-i*.16)/.9;if(r>0&&r<1){g.strokeStyle=color('--fuerte');g.globalAlpha=.7*(1-r);g.lineWidth=2*(1-r)+.4;g.beginPath();g.arc(0,0,23+48*su(r),0,7);g.stroke()}}g.globalAlpha=1;g.scale(s,s);g.fillStyle=color('--fuerte');g.beginPath();g.arc(0,0,23,0,7);g.fill();g.strokeStyle=color('--sobre');g.lineWidth=4;g.lineJoin=g.lineCap='round';g.beginPath();g.moveTo(-9.6,1);g.lineTo(-2.3,8.3);g.lineTo(10.6,-7.4);g.stroke();g.restore()}}
function paso(ya){if(!anda)return;requestAnimationFrame(paso);var dt=Math.min(.05,Math.max(0,(ya-reloj)/1000));reloj=ya;t+=dt;if(!M.length)return;lleva+=dt;espera+=dt;if(k!=dicho){dicho=k;if(o.cambia)o.cambia(M[k],k+1)}var c=M[k],a=q,f=M.length-1-k;
if(fin>=0)fin+=dt;else if(c.mal){q=Math.max(0,q-dt/.6);if(!q){if(f){k++;espera=0}else if(o.alfin)acaba()}}
else{q+=Math.max(0,Math.min((c.ya?1:Math.min(.985,c.va))-q,dt/Math.max(.28,1.9/(1+.6*f))));rit+=((q-a)/Math.max(dt,.001)-rit)*(1-Math.exp(-dt*3));var w=lleva<.5?.36:Math.max(.02,Math.min(.36,rit*1.1));if(c.ya)w=Math.max(w,an);an+=(w-an)*(1-Math.exp(-dt*1.6));if(q>=1&&c.ya){if(f){bien++;k++;q=espera=0}else if(o.alfin){bien++;acaba()}}}dibuja()}
function acaba(){var f=o.alfin;o.alfin=null;if(bien)fin=0;f()}
o.si=true;o.de=1;o.alfin=null;o.vivo=function(){return anda&&fin<0};o.parte=function(){return Math.min(1,(k+q)/Math.max(o.de,M.length))};
o.empieza=function(s){M=[];k=q=rit=lleva=espera=bien=0;an=.36;fin=-1;ida=s;puesta=null;dicho=-1;o.cambia=null;o.alfin=null;o.de=1;$('sitio').className='v2';if(!anda){anda=1;reloj=performance.now();requestAnimationFrame(paso)}return ++vez};
o.pon=function(c,n){var i={f:c,va:0,n:n};M.push(i);return i};o.es=function(n){return n==vez};o.cierra=function(){anda=0;M=[];o.alfin=null;$('sitio').className=''};return o})();
// Una vista pequena de lo elegido: la foto encogida o una tarjeta con su tipo.
function lienzo(w,h){var c=document.createElement('canvas');c.width=w;c.height=h;return c}
function tarjeta(n){var x=/\.([^.]{1,5})$/.exec(n),c=lienzo(480,480),g=c.getContext('2d'),l=g.createLinearGradient(0,0,480,480),s=x?x[1].toUpperCase():'',h=0;for(var i=0;i<s.length;i++)h+=s.charCodeAt(i);var a=C[h%C.length];l.addColorStop(0,'#fff');l.addColorStop(.01,a);l.addColorStop(1,C[(h+3)%C.length]);g.fillStyle=l;g.fillRect(0,0,480,480);g.strokeStyle=g.fillStyle='#fff';g.lineWidth=13;g.lineJoin='round';g.beginPath();g.moveTo(180,150);g.lineTo(258,150);g.lineTo(300,192);g.lineTo(300,310);g.lineTo(180,310);g.closePath();g.moveTo(256,152);g.lineTo(256,194);g.lineTo(298,194);g.stroke();g.font='700 38px -apple-system,Segoe UI,sans-serif';g.textAlign='center';g.fillText(s,240,276);return c}
function encoge(url,n,suelta){return new Promise(function(si){var hecho=false,m=new Image(),f=function(c){if(hecho)return;hecho=true;if(suelta)URL.revokeObjectURL(url);si({c:c||tarjeta(n),foto:!!c})};setTimeout(f,4000);m.onerror=function(){f()};m.onload=function(){try{var k=Math.min(1,480/Math.max(m.naturalWidth,m.naturalHeight)),c=lienzo(Math.max(1,Math.round(m.naturalWidth*k)),Math.max(1,Math.round(m.naturalHeight*k))),g=c.getContext('2d');g.fillStyle='#fff';g.fillRect(0,0,c.width,c.height);g.drawImage(m,0,0,c.width,c.height);f(c)}catch(x){f()}};m.src=url})}
function prepara(a){if(!a.vista_)a.vista_=/^image\//.test(a.type)&&a.size<4e7?encoge(URL.createObjectURL(a),a.name,true):Promise.resolve({c:tarjeta(a.name),foto:false});return a.vista_}
// Antes de cada foto va su vista pequena, para que la PC tambien la ensene.
function manda(v,clave){return new Promise(function(si){if(!v.foto||!v.c.toBlob)return si();setTimeout(si,2500);v.c.toBlob(function(b){if(!b||b.size>4e5)return si();fetch('mini?k='+clave,{method:'POST',body:b}).then(si,si)},'image/jpeg',.8)})}
// El aro: doce cristales por fuera y doce por dentro. Al enviar se encienden uno a uno.
var C=['#12a594','#1fb8c9','#3d9be9','#5b7be0','#a06ad0','#e0568f','#ef5f52','#f5813a','#f9a825','#e3c02f','#8fbf45','#3fae6b'],P=[];
function cristal(g,r1,r2,k,col,op){var a0=(k*30-90+1.5)*Math.PI/180,a1=(k*30-90+28.5)*Math.PI/180,q=function(r,a){return (150+r*Math.cos(a)).toFixed(2)+' '+(150+r*Math.sin(a)).toFixed(2)},p=document.createElementNS(N,'path');p.setAttribute('d','M'+q(r2,a0)+'A'+r2+' '+r2+' 0 0 1 '+q(r2,a1)+'L'+q(r1,a1)+'A'+r1+' '+r1+' 0 0 0 '+q(r1,a0)+'Z');p.setAttribute('fill',col);p.setAttribute('stroke',col);p.setAttribute('stroke-width','5');p.setAttribute('stroke-linejoin','round');p.setAttribute('fill-opacity',op);p.setAttribute('stroke-opacity',op);p.setAttribute('class','p');g.append(p);return p}
for(var k=0;k<12;k++)P.push([cristal($('gira'),120,144,k,C[k],1)]);for(k=0;k<12;k++)P[k].push(cristal($('gira2'),97,107,k+.5,C[(k+3)%12],1));
function nivel(v){P.forEach(function(p,i){p.forEach(function(q){q.classList.toggle('si',v*12>i+.02)})})}
function icono(n){var s=document.createElementNS(N,'svg'),u=document.createElementNS(N,'use');s.setAttribute('viewBox','0 0 24 24');s.setAttribute('aria-hidden','true');u.setAttribute('href','#i-'+n);s.append(u);return s}
function centro(){var c=$('centro');c.className='v';c.textContent='';for(var i=0;i<arguments.length;i++)c.append(arguments[i])}
function dice(a,b,bt,f){var d=$('dice');d.textContent='';if(a)d.append(e('strong','',a));if(b)d.append(e('span','',b));if(bt){var x=e('button','',bt);x.type='button';x.onclick=f;d.append(e('br'),x)}}
function reposo(){V.cierra();$('aro').className='';centro(icono('mas'),T.toca);dice('',T.ayuda)}
var para_=null;function para(){if(va&&para_)para_()}
var cola=[],mal=[],total=0,hechos=0,bytes=0,idos=0,va=null,luego;
function mete(l){l=[].slice.call(l);if(!l.length)return;clearTimeout(luego);if(!va){cola=[];mal=[];total=hechos=bytes=idos=0;meta=vista=0;alfin=null;if(V.si){V.empieza(true);V.cambia=function(c,v){var r=va;dice(c.n.name,total>1?v+T.de+total:kb(c.n.size),r&&T.cancelar,para)}}}var v=0;l.forEach(function(a){cola.push(a);total++;bytes+=a.size;if(v<5&&/^image\//.test(a.type)&&a.size<25e6)vuela(a,v++)});ver(1);if(!va)sigue()}
// Las fotos elegidas entran en el portal.
function vuela(a,i){if(V.si||!window.URL||matchMedia('(prefers-reduced-motion:reduce)').matches)return;var m=e('img','vuela'),u=URL.createObjectURL(a),g=(i*72-90)*Math.PI/180;m.alt='';m.onload=function(){$('aro').append(m);var x=Math.cos(g)*170,y=Math.sin(g)*170;if(!m.animate){m.remove();return}m.animate([{transform:'translate('+x+'px,'+y+'px) scale(.6)',opacity:0},{transform:'translate('+x*.8+'px,'+y*.8+'px) scale(1)',opacity:1,offset:.35},{transform:'translate(0,0) scale(.12)',opacity:0}],{duration:1000,delay:i*110,easing:'cubic-bezier(.5,0,.3,1)',fill:'both'}).onfinish=function(){m.remove();URL.revokeObjectURL(u)}};m.onerror=function(){URL.revokeObjectURL(u)};m.src=u}
// Lo que se ve va siempre detras de lo enviado: aunque llegue al instante, los cristales se encienden uno a uno.
var meta=0,vista=0,anda=0,reloj=0,alfin=null;function pinta(x){meta=bytes?Math.min(1,(idos+x)/bytes):1;if(!anda&&!V.si){anda=1;reloj=Date.now();setTimeout(paso,20)}}
function paso(){var h=Date.now();vista+=Math.max(0,Math.min(meta-vista,(h-reloj)/1100));reloj=h;if(meta-vista<.001)vista=meta;nivel(vista);centro(e('b','',Math.floor(vista*100)+'%'));if(vista<meta){setTimeout(paso,20);return}anda=0;if(alfin){var f=alfin;alfin=null;f()}}
function sigue(){if(!cola.length){va=null;if(mal.length||!hechos)acaba();else if(V.vivo())V.alfin=acaba;else{idos=bytes;alfin=acaba;pinta(0)}return}var a=cola.shift(),r=va=new XMLHttpRequest(),voy=total-cola.length,cosa=null,clave=Math.random().toString(36).slice(2,12)+voy;V.de=total;$('aro').className='va';pinta(0);if(!V.si||voy==1&&!V.alfin&&!hechos)dice(a.name,total>1?(total-cola.length)+T.de+total:kb(a.size),T.cancelar,para);para_=function(){total-=cola.length;cola=[];V.de=total;if(r.readyState<1)fin(false,true);else r.abort()};
function fin(ok,quita){if(va!=r)return;if(cosa){if(ok)cosa.ya=1;else cosa.mal=1}else if(V.vivo()&&!ok)(cosa=V.pon(tarjeta(a.name),a)).mal=1;idos+=a.size;if(ok)hechos++;else if(!quita)mal.push(a);sigue()}
function ya(){r.open('POST','subir?n='+encodeURIComponent(a.name)+'&k='+clave+'&i='+voy+'&de='+total);r.upload.onprogress=function(q){if(q.lengthComputable){pinta(q.loaded);if(cosa)cosa.va=q.loaded/Math.max(1,q.total)}};r.onload=function(){fin(r.status==200)};r.onerror=function(){fin(false);mira()};r.onabort=function(){fin(false,true)};r.send(a)}
if(!V.si){ya();return}prepara(a).then(function(v){if(va!=r)return;if(cola[0])prepara(cola[0]);cosa=V.pon(v.c,a);return manda(v,clave)}).then(function(){if(va==r)ya()})}
function acaba(){meta=vista;alfin=null;if(mal.length){V.cierra();var m=mal.slice();$('aro').className='';centro(icono('mas'),T.toca);dice(mal.length==1?T.fallo:mal.length+T.fallos,mal[0].name,T.otra,function(){mete(m)});return}if(!hechos){reposo();return}bien(hechos==1?T.uno:hechos+T.varios)}
function bien(t){$('aro').className='listo';centro(icono('ok'),T.listo);dice(t,'');clearTimeout(luego);luego=setTimeout(reposo,4000)}
[['aro','f'],['bcam','fcam'],['barc','farc']].forEach(function(q){$(q[0]).onclick=function(){$(q[1]).click()};$(q[1]).onchange=function(){mete(this.files);this.value=''}});
addEventListener('dragover',function(v){v.preventDefault();$('aro').classList.add('encima')});addEventListener('dragleave',function(){$('aro').classList.remove('encima')});addEventListener('drop',function(v){v.preventDefault();$('aro').classList.remove('encima');mete(v.dataTransfer.files)});
function hoja(si){$('hoja').hidden=!si;if(si)$('x').focus();else $('btex').focus()}$('btex').onclick=function(){hoja(true)};$('xno').onclick=function(){hoja(false)};$('hoja').onclick=function(v){if(v.target==this)hoja(false)};
document.querySelector('form').onsubmit=function(v){v.preventDefault();var t=$('x').value;if(!t.trim())return;fetch('texto',{method:'POST',body:t}).then(function(r){if(!r.ok)throw 0;$('x').value='';hoja(false);if(!va)bien(T.txt)}).catch(function(){hoja(false);dice(T.fallo,'',T.otra,function(){hoja(true)});mira()})};
// Lo que manda la PC sale del centro del portal.
var tengo={},peso=0;function deCasa(a){return tengo[clave(a)]||'ver/'+a.i}
function trae(l,todas){var n=V.empieza(false),i=0;V.de=l.length;clearTimeout(luego);V.cambia=function(c,v){dice(T.viene,l.length>1?v+T.de+l.length:c.n.n)};dice(T.viene,'');function otra(){if(i==l.length)return;var a=l[i++],voy=i;encoge('mini/'+a.i,a.n).then(function(v){var c=V.es(n)?V.pon(v.c,a):{},x=new XMLHttpRequest(),fin=function(ok){if(ok)c.ya=1;else c.mal=1;if(V.es(n)&&i==l.length)V.alfin=function(){if(!V.es(n))return;clearTimeout(luego);if(c.mal){V.cierra();reposo();return}dice(T.llego,a.n+(todas>1?' +'+(todas-1)+T.mas:''),T.ver,function(){clearTimeout(luego);reposo();ver(2)});luego=setTimeout(reposo,9000)};otra()};
x.open('GET','ver/'+a.i+'?i='+voy+'&de='+l.length);x.responseType='blob';x.onprogress=function(q){if(q.lengthComputable)c.va=q.loaded/Math.max(1,q.total)};x.onerror=function(){fin(false)};x.onload=function(){if(x.status!=200){fin(false);return}var k=clave(a);if(!tengo[k]){tengo[k]=URL.createObjectURL(x.response);peso+=a.t;document.querySelectorAll('#fotos img').forEach(function(m){if(m.dataset.k==k)m.src=tengo[k]})}fin(true)};x.send()})}otra()}
function llega(l){var f=[],p=peso;if(V.si&&!va&&!anda&&!V.vivo()&&$('hoja').hidden&&lado==1){l.forEach(function(a){if(a.f&&a.t<2.5e7&&p+a.t<1.2e8){f.push(a);p+=a.t}});if(f.length){trae(f,l.length);return}}if(va||anda||V.vivo()||!$('hoja').hidden||lado!=1){$('n').className='salta';setTimeout(function(){$('n').className=''},1500);return}
var a=l[0],c=$('centro');clearTimeout(luego);V.cierra();$('aro').className='';void $('aro').offsetWidth;$('aro').className='llega';if(a.f&&a.t<4e7){var m=e('img','sale');m.alt='';m.src='ver/'+a.i;m.onerror=function(){centro(icono('arc'),T.recibir)};centro(m);c.className='v con'}else{var s=icono('arc');s.setAttribute('class','sale');centro(s,kb(a.t))}
dice(T.llego,a.n+(l.length>1?' +'+(l.length-1)+T.mas:''),T.ver,function(){clearTimeout(luego);reposo();ver(2)});luego=setTimeout(reposo,9000)}
var antes=null,guarda='p'+location.pathname;try{antes=JSON.parse(sessionStorage.getItem(guarda)||'[]')}catch(x){}var visto='',falla=0,hay=0,leidos=0,lado=1;function ver(n){lado=n;$('envia').hidden=n!=1;$('recibe').hidden=n!=2;$('nav').className=n==2?'v d':'v';$('t1').setAttribute('aria-selected',n==1);$('t2').setAttribute('aria-selected',n==2);cuenta();scrollTo(0,0)}
function cuenta(){if(lado==2||hay<leidos)leidos=hay;var n=hay-leidos;$('n').hidden=n<1;$('n').textContent=n}$('t1').onclick=function(){ver(1)};$('t2').onclick=function(){ver(2)};
function abre(a){$('grande').src=deCasa(a);$('grande').alt=a.n;$('baja').href='bajar/'+a.i;$('baja').setAttribute('download',a.n);$('foto').hidden=false;$('cierra').focus()}$('cierra').onclick=function(){$('foto').hidden=true;$('grande').removeAttribute('src')};
addEventListener('keydown',function(v){if(v.key=='Escape'){$('foto').hidden=true;$('hoja').hidden=true}});
function clave(a){return a.n+'/'+a.t}function fila(a){var li=e('li',a.x?'nuevo':''),d=e('div'),b=e('a','ll',T.bajar);d.append(e('b','',a.n),e('small','',kb(a.t)));b.href='bajar/'+a.i;b.setAttribute('download',a.n);li.append(d,b);$('archivos').append(li)}
function lista(l){var n=[];l.forEach(function(a){a.x=antes!==null&&antes.indexOf(clave(a))<0;if(a.x)n.push(a)});antes=l.map(clave);try{sessionStorage.setItem(guarda,JSON.stringify(antes))}catch(x){}hay=l.length;$('fotos').textContent='';$('archivos').textContent='';$('vacio').hidden=hay>0;l.forEach(function(a){if(!a.f||a.t>4e7){fila(a);return}var b=e('button',a.x?'nuevo':''),m=e('img');b.type='button';m.alt=a.n;m.loading='lazy';m.dataset.k=clave(a);m.src=deCasa(a);m.onerror=function(){b.remove();fila(a)};b.onclick=function(){abre(a)};b.append(m);$('fotos').append(b)});cuenta();if(n.length)llega(n)}
function mira(){fetch('lista').then(function(r){if(!r.ok)throw 0;return r.text()}).then(function(t){falla=0;$('fin').hidden=true;$('con').className='';$('con').lastChild.textContent=T.con;if(t!=visto){visto=t;lista(JSON.parse(t))}}).catch(function(){if(++falla>1){$('con').className='no';$('con').lastChild.textContent=T.sin;if(!va)$('fin').hidden=false}})}
reposo();mira();setInterval(function(){if(!document.hidden)mira()},3000);document.addEventListener('visibilitychange',function(){if(!document.hidden)mira()});
</script></body></html>";
    }

    // El panel: a la izquierda el codigo, a la derecha lo que sale y lo que ha llegado.
    sealed class Portal : Contenido
    {
        static readonly float[] Acento = { .04f, .48f, 1f }; readonly double e; readonly Control hilo; public readonly Servidor S = new Servidor(); public Func<IPAddress> Donde = Servidor.MiSitio; public Func<List<string>> Guardados = delegate { return new List<string>(); }; public Action<string> Ensena, Copia; public Action Avisa = delegate { };
        Textura codigo; string codigoDe = ""; int pendiente; readonly System.Windows.Forms.Timer cada = new System.Windows.Forms.Timer(); public const int Minutos = 10; const double Izq = 232;
        readonly Vuelo vuelo; public Vuelo VueloDe { get { return vuelo; } } bool ALaVista { get { return H != null && H.Abierta && H.Actual == this; } }
        public Portal(double escala, Control hilo) { e = escala; this.hilo = hilo; vuelo = new Vuelo(escala, hilo); S.Viaja = delegate(Traspaso t) { try { hilo.BeginInvoke((Action)delegate { if (ALaVista) { vuelo.Mete(t); H.Despertar(); } }); } catch (InvalidOperationException) { } }; S.Carpeta = Servidor.Descargas(); S.Cambio = delegate { if (Interlocked.Exchange(ref pendiente, 1) == 0) try { hilo.BeginInvoke((Action)delegate { pendiente = 0; Refrescar(); }); } catch (InvalidOperationException) { } }; cada.Interval = 5000; cada.Tick += delegate { if (S.Abierto && S.Quieto > Minutos * 60) S.Cerrar(); if (!S.Abierto) cada.Stop(); Refrescar(); }; }
        void Refrescar() { Avisa(); if (H != null && H.Actual == this) H.Despertar(); }
        public override double Ancho { get { return 620 * e; } }
        public override double Alto { get { return 428 * e; } }
        public override bool Flota { get { return true; } }
        public override bool SinOnda { get { return true; } }
        public override void AlAbrir() { H.Ocupada = true; H.Entrada.AllowDrop = true; H.G.PrepararGranos(); Encender(); lock (S.Llegan) foreach (Traspaso t in S.Llegan) if (t.Estado == 0) { vuelo.Mete(t); break; } lock (S.Van) foreach (Traspaso t in S.Van) vuelo.Mete(t); } // Se queda a la vista mientras se traen archivos desde otra ventana.
        public override void AlCerrar() { H.Ocupada = false; H.Entrada.AllowDrop = false; vuelo.Vaciar(); }
        public override bool Paso(double dt) { return vuelo.Paso(dt); }
        void Encender() { if (S.Abrir(Donde())) cada.Start(); Refrescar(); }
        public int Poner(IEnumerable<string> l) { int n = 0; lock (S.Salen) foreach (string r in l) if (File.Exists(r) && !S.Salen.Contains(r)) { S.Salen.Add(r); lock (S.Van) S.Idos.Remove(r); n++; } Refrescar(); return n; }
        void Codigo() { if (codigoDe == S.Direccion && codigo.Ver != IntPtr.Zero) return; Grafico.Soltar(ref codigo); codigoDe = S.Direccion; bool[,] m = Qr.Hacer(S.Direccion); using (Bitmap b = Qr.Imagen(m, Math.Max(2, (int)(180 * e / m.GetLength(0))))) codigo = H.G.DesdeImagen(b); }
        public static string Pesa(long n) { return n >= 1000000000 ? (n / 1e9).ToString("0.0") + " GB" : n >= 1000000 ? (n / 1e6).ToString("0.0") + " MB" : Math.Max(1, n / 1000) + " KB"; }
        void Titulo(string t, double x, double y, double op) { H.Texto(t, 12.5, 220 * e, x + 4 * e, y, 0, .75 * op); }
        void Boton(string id, string t, double x, double y, double w, double op, Action f, bool fuerte = false) { double a = 32 * e; if (fuerte) H.Fondo(x, y, w, a, a / 2, op, Acento); H.Boton(id, x, y, w, a, a / 2, fuerte ? 0 : .13, op, f); H.Texto(t, 12.5, w - 16 * e, x + w / 2, y + a / 2, .5, op); }
        public override void Pintar(double x, double y, double op)
        {
            double m = 22 * e, c = 30 * e, cx = x + Ancho - c - 18 * e; H.Simbolo(Signos.Portal, 22, x + m + 12 * e, y + 32 * e, op); H.Texto("Portal", 17, 200 * e, x + m + 32 * e, y + 32 * e, 0, op, DockPropio.Letra.Negra); H.Boton("cerrar", cx, y + 17 * e, c, c, c / 2, .10, op, H.Cerrar); H.Simbolo("\uE711", 11, cx + c / 2, y + 32 * e, op);
            double l = 204 * e, t = y + 66 * e, ix = x + m; H.Fondo(ix, t, l, l, 26 * e, (S.Abierto ? 1 : .14) * op, S.Abierto ? Grafico.Blanco : null);
            if (S.Abierto) { Codigo(); double k = codigo.Ancho; H.G.Pieza(codigo, Math.Round(ix + (l - k) / 2), Math.Round(t + (l - k) / 2), k, k, 0, op, 1); } else H.Simbolo(Signos.Portal, 64, ix + l / 2, t + l / 2, .4 * op);
            H.Texto(S.Abierto ? "Escanéalo con la cámara del móvil" : S.Fallo != "" ? S.Fallo : "El Portal está cerrado", 12.5, l + 10 * e, ix + l / 2, t + l + 18 * e, .5, op); H.Texto(S.Abierto ? "En la misma red que esta PC" : "Nadie puede entrar", 11.5, l + 10 * e, ix + l / 2, t + l + 36 * e, .5, .65 * op, DockPropio.Letra.Fina);
            double by = y + Alto - 32 * e - 20 * e; if (S.Abierto) Boton("apagar", "Cerrar el Portal", ix, by, l, op, S.Cerrar); else Boton("abrir", "Abrir el Portal", ix, by, l, op, Encender, true);
            double dx = x + Izq * e + 22 * e, W = Ancho - Izq * e - 44 * e, a1 = 118 * e, fila = 34 * e;
            Boton("carpeta", "Abrir la carpeta", dx, by, 140 * e, op, delegate { Directory.CreateDirectory(S.Carpeta); Ensena(null); }); H.Texto("Se cierra tras 10 min sin uso", 11.5, W - 156 * e, dx + W, by + 16 * e, 1, .6 * op, DockPropio.Letra.Fina);
            double ve = vuelo.Ve; if (ve > .5) { vuelo.Pintar(H, dx, y + 58 * e, W, op * (2 * ve - 1)); return; } op *= 1 - 2 * ve; // Mientras algo cruza, su sitio es este.
            Titulo("Para enviar", dx, y + 74 * e, op); double y1 = y + 88 * e; H.Fondo(dx, y1, W, a1, 20 * e, .10 * op, null); string[] sale; lock (S.Salen) sale = S.Salen.ToArray();
            if (sale.Length == 0) { H.Simbolo("\uE896", 20, dx + W / 2, y1 + 42 * e, .6 * op); H.Texto("Arrastra aquí tus archivos", 12.5, W, dx + W / 2, y1 + 74 * e, .5, .75 * op); }
            for (int i = 0; i < sale.Length && i < 3; i++)
            {
                double cy = y1 + 8 * e + fila * (i + .5); if (i == 2 && sale.Length > 3) { H.Texto((sale.Length - 2) + " más", 12.5, W - 30 * e, dx + 14 * e, cy, 0, .7 * op); break; }
                string r = sale[i]; bool ido; lock (S.Van) ido = S.Idos.Contains(r); H.Texto(Path.GetFileName(r), 12.5, W - (ido ? 128 : 56) * e, dx + 14 * e, cy, 0, op); if (ido) H.Texto("Ya llegó", 11.5, 70 * e, dx + W - 40 * e, cy, 1, .7 * op, DockPropio.Letra.Fina); H.Boton("quita" + i, dx + W - 34 * e, cy - 13 * e, 26 * e, 26 * e, 13 * e, 0, op, delegate { lock (S.Salen) S.Salen.Remove(r); H.Despertar(); }); H.Simbolo("\uE711", 9, dx + W - 21 * e, cy, .8 * op);
            }
            List<string> g = Guardados(); g.RemoveAll(delegate(string r) { return Array.IndexOf(sale, r) >= 0 || !File.Exists(r); }); if (g.Count > 0) { double bw = 150 * e; H.Boton("guardados", dx + W - bw, y + 61 * e, bw, 24 * e, 12 * e, .13, op, delegate { Poner(g); }); H.Texto("Poner los guardados", 11.5, bw - 10 * e, dx + W - bw / 2, y + 73 * e, .5, op); }
            Titulo("Recibido", dx, y + 224 * e, op); double y2 = y + 238 * e; H.Fondo(dx, y2, W, a1, 20 * e, .10 * op, null); Traspaso[] ll; lock (S.Llegan) ll = S.Llegan.ToArray(); int va = 0; string escrito = S.Texto;
            if (escrito != "") { double cy = y2 + 8 * e + fila * .5; H.Texto(escrito.Replace('\r', ' ').Replace('\n', ' '), 12.5, W - 100 * e, dx + 14 * e, cy, 0, op); H.Boton("copiar", dx + W - 78 * e, cy - 12 * e, 70 * e, 24 * e, 12 * e, .16, op, delegate { Copia(escrito); S.Texto = ""; H.Despertar(); }); H.Texto("Copiar", 11.5, 60 * e, dx + W - 43 * e, cy, .5, op); va = 1; }
            if (ll.Length + va == 0) H.Texto("Lo que llegue se guarda en Descargas", 12.5, W, dx + W / 2, y2 + a1 / 2, .5, .75 * op);
            for (int i = 0; i < ll.Length && va < 3; i++, va++)
            {
                Traspaso q = ll[i]; double cy = y2 + 8 * e + fila * (va + .5); if (q.Estado == 1) H.Boton("llego" + i, dx + 5 * e, cy - 15 * e, W - 10 * e, 30 * e, 13 * e, 0, op, delegate { Ensena(q.Ruta); }); H.Texto(q.Nombre, 12.5, W - 110 * e, dx + 14 * e, cy, 0, (q.Estado == 2 ? .55 : 1) * op);
                H.Texto(q.Estado == 0 ? (q.Total > 0 ? q.Va * 100 / q.Total : 0) + " %" : q.Estado == 2 ? "Se cortó" : Pesa(q.Total), 11.5, 90 * e, dx + W - 14 * e, cy, 1, .7 * op, DockPropio.Letra.Fina); if (q.Estado == 0) { double w = W - 28 * e; H.Fondo(dx + 14 * e, cy + 11 * e, w, 3 * e, 1.5 * e, .2 * op, null); H.Fondo(dx + 14 * e, cy + 11 * e, Math.Max(3 * e, w * q.Va / Math.Max(1, q.Total)), 3 * e, 1.5 * e, op, null); }
            }
        }
    }

    sealed partial class Dock
    {
        Portal portal; public Portal PortalDe { get { return portal; } } readonly List<string> llegados = new List<string>(); readonly System.Windows.Forms.Timer juntos = new System.Windows.Forms.Timer();
        void PrepararPortal()
        {
            portal = new Portal(escala, entrada); if (Environment.GetEnvironmentVariable("VITRAL_SOLOAQUI") == "si") portal.Donde = delegate { return IPAddress.Loopback; }; if (Simulado) { portal.Donde = delegate { return IPAddress.Loopback; }; portal.S.Carpeta = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portal"); } /* Una prueba nunca se abre a la red. */ portal.Guardados = delegate { return new List<string>(estante.Rutas); }; portal.Avisa = delegate { Arribas(); if (HojaAbierta && hoja.Actual == centroControl) hoja.Despertar(); };
            portal.Ensena = delegate(string r) { try { Process.Start("explorer.exe", r == null ? "\"" + portal.S.Carpeta + "\"" : "/select,\"" + r + "\""); } catch (Exception x) { Programa.Avisar("No se pudo abrir la carpeta", x.Message); } }; portal.Copia = delegate(string t) { try { Clipboard.SetText(t); } catch (ExternalException) { } };
            juntos.Interval = 1500; juntos.Tick += delegate { juntos.Stop(); int n = llegados.Count; if (n > 0 && !(HojaAbierta && hoja.Actual == portal)) Decir(n == 1 ? "Llegó un archivo por el Portal" : "Llegaron " + n + " archivos por el Portal", n == 1 ? llegados[0] : "Están en Descargas, en la carpeta Portal."); llegados.Clear(); };
            portal.S.Llego = delegate(Traspaso t) { try { entrada.BeginInvoke((Action)delegate { if (t == null) { if (!(HojaAbierta && hoja.Actual == portal)) Decir("Llegó un texto por el Portal", "Ábrelo para copiarlo."); return; } llegados.Add(t.Nombre); juntos.Stop(); juntos.Start(); }); } catch (InvalidOperationException) { } };
            hoja.Entrada.DragEnter += delegate(object s, DragEventArgs e) { e.Effect = hoja.Actual == portal && Traidos(e).Length > 0 ? DragDropEffects.Copy & e.AllowedEffect : DragDropEffects.None; }; hoja.Entrada.DragDrop += delegate(object s, DragEventArgs e) { if (hoja.Actual == portal) portal.Poner(Traidos(e)); };
            centroControl.Portal = AbrirPortal; centroControl.PortalAbierto = delegate { return portal.S.Abierto; };
        }
        public void AbrirPortal() { if (HojaAbierta && hoja.Actual == portal) return; Flotar(portal); }
    }

    static partial class Programa
    {
        // Todo dentro de este equipo (127.0.0.1): no se abre nada a la red ni se toca la carpeta de Descargas.
        static void PruebaPortal(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Portal p = d.PortalDe; Servidor s = p.S; Hoja h = d.HojaDe;
            string rec = Path.Combine(dir, "recibido"), sale = Path.Combine(dir, "para enviar ñ.bin"), foto = Path.Combine(dir, "foto.png"); if (Directory.Exists(rec)) Directory.Delete(rec, true); s.Carpeta = rec; p.Donde = delegate { return IPAddress.Loopback; }; byte[] gordo = new byte[7000000]; new Random(5).NextBytes(gordo); File.WriteAllBytes(sale, gordo); using (Bitmap b = new Bitmap(300, 200)) { using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.Teal); b.Save(foto, ImageFormat.Png); }
            Action<string, bool> dice = delegate(string n, bool ok) { lock (log) log.AppendLine((ok ? "Bien, " : "MAL, ") + n); }; string dir1 = null; bool hecho = false; TcpClient lento = null;
            Func<string, string, byte[], string, KeyValuePair<int, byte[]>> pide = delegate(string metodo, string url, byte[] manda, string host)
            {
                HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url); r.Proxy = null; r.Method = metodo; r.Timeout = 15000; if (host != null) r.Host = host; if (manda != null) { r.ContentLength = manda.Length; using (Stream o = r.GetRequestStream()) o.Write(manda, 0, manda.Length); }
                HttpWebResponse q; try { q = (HttpWebResponse)r.GetResponse(); } catch (WebException x) { q = x.Response as HttpWebResponse; if (q == null) return new KeyValuePair<int, byte[]>(0, new byte[0]); } using (q) using (MemoryStream m = new MemoryStream()) { q.GetResponseStream().CopyTo(m); return new KeyValuePair<int, byte[]>((int)q.StatusCode, m.ToArray()); }
            };
            // Con VITRAL_ESPERA se queda abierto un rato, solo en este equipo, para usar la pagina con un navegador.
            int espera; using (Bitmap b = Placa.Cesto(true)) b.Save(Path.Combine(dir, "llena.png")); using (Bitmap b = Placa.Cesto(false)) b.Save(Path.Combine(dir, "vacia.png")); if (int.TryParse(Environment.GetEnvironmentVariable("VITRAL_ESPERA"), out espera)) { en(4500, delegate { d.AbrirPortal(); p.Poner(new[] { sale }); }); en(800, delegate { File.WriteAllText(Path.Combine(dir, "sitio.txt"), s.Direccion); }); en(espera * 500, delegate { p.Poner(new[] { foto }); }); en(espera * 500, delegate { h.Cuadro(Path.Combine(dir, "usado.png")); File.WriteAllText(Path.Combine(dir, "datos.txt"), "texto <" + s.Texto + ">, archivos " + (Directory.Exists(rec) ? Directory.GetFiles(rec).Length : 0)); s.Cerrar(); h.Cerrar(); d.Despedir(); }); Correr(pasos, log, dir); return; }
            en(4500, delegate { dice("cerrado al empezar", !s.Abierto); d.AbrirPortal(); }); en(1000, delegate { h.Cuadro(Path.Combine(dir, "vacio.png")); dir1 = s.Direccion; dice("se abre con el panel", s.Abierto && h.Abierta); File.WriteAllText(Path.Combine(dir, "qr.txt"), Dibujo(Qr.Hacer("http://192.168.100.200:52718/ABCDEFGHIJKLMNOPQRSTUV/")) + "\n" + Dibujo(Qr.Hacer("http://10.0.0.7:52718/ab-_cdefghijklmnopqrst/"))); dice("poner dos archivos", p.Poner(new[] { sale, foto }) == 2);
                Thread t = new Thread(delegate() { try
                {
                    var r = pide("GET", dir1, null, null); string html = Encoding.UTF8.GetString(r.Value); File.WriteAllText(Path.Combine(dir, "pagina.html"), html); dice("la página sale, " + r.Value.Length + " bytes", r.Key == 200 && html.Contains("Portal") && !html.Contains("@UNO@"));
                    string raiz = "http://" + s.Host + "/"; dice("sin clave no entra", pide("GET", raiz, null, null).Key == 404); dice("con otra clave no entra", pide("GET", raiz + new string('A', 22) + "/lista", null, null).Key == 404); dice("con otro nombre de servidor no entra", pide("GET", dir1, null, "malo.example:80").Key == 403); dice("subir sin clave no entra", pide("POST", raiz + "x/subir?n=a.txt", new byte[] { 1 }, null).Key != 200 && !Directory.Exists(rec));
                    string lista = Encoding.UTF8.GetString(pide("GET", dir1 + "lista", null, null).Value); dice("la lista trae los dos: " + lista, lista.Contains("foto.png") && lista.Contains("\\u00f1")); var baja = pide("GET", dir1 + "bajar/0", null, null); dice("bajar 7 MB, iguales", baja.Key == 200 && Mismo(baja.Value, gordo)); dice("ver la foto", pide("GET", dir1 + "ver/1", null, null).Key == 200); dice("ver lo que no es foto, no", pide("GET", dir1 + "ver/0", null, null).Key == 404);
                    foreach (string malo in new[] { "bajar/9", "bajar/-1", "bajar/..%5c..%5cajustes.ini", "bajar/", "otra" }) dice("no da " + malo, pide("GET", dir1 + malo, null, null).Key == 404);
                    Stopwatch w = Stopwatch.StartNew(); r = pide("POST", dir1 + "subir?n=" + Uri.EscapeDataString("Vídeo de prueba.mov"), gordo, null); dice("subir 7 MB en " + w.ElapsedMilliseconds + " ms, iguales", r.Key == 200 && Mismo(File.ReadAllBytes(Path.Combine(rec, "Vídeo de prueba.mov")), gordo)); string marca = Leida(Path.Combine(rec, "Vídeo de prueba.mov")); dice("lleva la marca de internet", marca.Contains("ZoneId=3"));
                    pide("POST", dir1 + "subir?n=" + Uri.EscapeDataString("Vídeo de prueba.mov"), new byte[] { 1, 2 }, null); dice("el repetido no pisa al otro", File.Exists(Path.Combine(rec, "Vídeo de prueba (2).mov")) && new FileInfo(Path.Combine(rec, "Vídeo de prueba.mov")).Length == gordo.Length);
                    foreach (string n in new[] { "..\\..\\fuera.txt", "../../fuera.txt", "C:\\Windows\\fuera.txt", "CON", "nul.txt", "a:b.txt", "", "...", "x.exe:oculto", "\\\\servidor\\cosa\\y.txt", new string('z', 400) + ".txt" }) dice("nombre raro <" + (n.Length > 40 ? n.Substring(0, 40) : n) + ">", pide("POST", dir1 + "subir?n=" + Uri.EscapeDataString(n), new byte[] { 65 }, null).Key == 200);
                    string todo = Path.GetFullPath(rec) + "\\"; string[] fs = Directory.GetFiles(rec, "*", SearchOption.AllDirectories); dice("todo queda en su carpeta: " + fs.Length + " archivos", Array.TrueForAll(fs, delegate(string f) { return Path.GetDirectoryName(f) + "\\" == todo; }) && fs.Length == 13 && !File.Exists(Path.Combine(dir, "fuera.txt")) && !File.Exists(Path.Combine(dir, "..", "fuera.txt")));
                    dice("vacío", pide("POST", dir1 + "subir?n=vacio.txt", new byte[0], null).Key == 200 && new FileInfo(Path.Combine(rec, "vacio.txt")).Length == 0); dice("un texto", pide("POST", dir1 + "texto", Encoding.UTF8.GetBytes("https://ejemplo.com/ñandú"), null).Key == 200 && s.Texto.EndsWith("ñandú")); dice("un texto enorme, no", pide("POST", dir1 + "texto", new byte[100001], null).Key != 200);
                    string[] linea = s.Host.Split(':'); int puerto = int.Parse(linea[1]); using (TcpClient c = new TcpClient("127.0.0.1", puerto)) { byte[] q = Encoding.ASCII.GetBytes("POST /" + s.Clave + "/subir?n=enorme.bin HTTP/1.1\r\nHost: " + s.Host + "\r\nContent-Length: 900000000000000\r\n\r\n"); c.GetStream().Write(q, 0, q.Length); byte[] b = new byte[200]; int k = c.GetStream().Read(b, 0, 200); dice("lo que no cabe en el disco, no", Encoding.ASCII.GetString(b, 0, k).Contains("507")); }
                    using (TcpClient c = new TcpClient("127.0.0.1", puerto)) { byte[] q = Encoding.ASCII.GetBytes("POST /" + s.Clave + "/subir?n=cortado.bin HTTP/1.1\r\nHost: " + s.Host + "\r\nContent-Length: 5000\r\n\r\nabc"); c.GetStream().Write(q, 0, q.Length); Thread.Sleep(200); } Thread.Sleep(500); dice("lo cortado no deja restos", !File.Exists(Path.Combine(rec, "cortado.bin")) && Directory.GetFiles(rec, "*.parte").Length == 0);
                    int bien = 0; List<Thread> v = new List<Thread>(); for (int i = 0; i < 6; i++) { int j = i; Thread x = new Thread(delegate() { if (pide("POST", dir1 + "subir?n=igual.bin", gordo, null).Key == 200) Interlocked.Increment(ref bien); }); v.Add(x); x.Start(); } foreach (Thread x in v) x.Join(); dice("seis a la vez con el mismo nombre", bien == 6 && Directory.GetFiles(rec, "igual*.bin").Length == 6);
                    lento = new TcpClient("127.0.0.1", puerto); byte[] a = Encoding.ASCII.GetBytes("POST /" + s.Clave + "/subir?n=a%20medias.bin HTTP/1.1\r\nHost: " + s.Host + "\r\nContent-Length: 1000\r\n\r\n" + new string('x', 600)); lento.GetStream().Write(a, 0, a.Length); Thread.Sleep(300);
                } catch (Exception x) { dice("la prueba: " + x, false); } hecho = true; }); t.IsBackground = true; t.Start(); });
            Action sigue = null; int vueltas = 0; en(9000, delegate { dice("acaba a tiempo", hecho); h.Cuadro(Path.Combine(dir, "lleno.png")); dice("una a medias no cuenta como parada", s.Quieto == 0); d.SuperiorDe.Cuadro(Path.Combine(dir, "barra.png")); h.Cerrar(); });
            en(900, delegate { dice("sigue abierto al cerrar el panel", s.Abierto); d.PulsaArriba("control", 0); }); en(1100, delegate { h.Cuadro(Path.Combine(dir, "centro.png")); h.Mover(h.Sitio("portal")); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); }); en(1000, delegate { dice("se abre desde el centro de control", h.Abierta && h.Actual == p); h.Mover(h.Sitio("apagar")); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); });
            en(700, delegate { h.Cuadro(Path.Combine(dir, "cerrado.png")); dice("cerrado: ya no contesta y corta lo que había", !s.Abierto && pide("GET", dir1, null, null).Key == 0 && Directory.GetFiles(rec, "*.parte").Length == 0); if (lento != null) lento.Close(); string era = dir1; h.Mover(h.Sitio("abrir")); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); dice("al volver a abrir la clave es otra", s.Abierto && s.Direccion != era && pide("GET", era, null, null).Key == 404); });
            en(500, delegate { s.Cerrar(); h.Cerrar(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); if (sigue != null || vueltas > 0) return; Correr(pasos, log, dir);
        }
        static bool Mismo(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        static string Dibujo(bool[,] m) { StringBuilder r = new StringBuilder(); int n = m.GetLength(0); for (int y = 0; y < n; y++) { for (int x = 0; x < n; x++) r.Append(m[x, y] ? '1' : '0'); r.Append(y < n - 1 ? "/" : ""); } return r.ToString(); }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string n, uint a, uint c, IntPtr s, uint d, uint f, IntPtr t);
        static string Leida(string r) { using (var h = CreateFileW(r + ":Zone.Identifier", 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) { if (h.IsInvalid) return ""; using (FileStream f = new FileStream(h, FileAccess.Read)) using (StreamReader l = new StreamReader(f)) return l.ReadToEnd(); } }
    }
}
