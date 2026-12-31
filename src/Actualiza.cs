using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DockPropio
{
    // Mira en GitHub si hay una version nueva, la baja y abre su instalador. No manda ningun dato propio. Solo instala un archivo que venga
    // del proyecto, con la huella que publica GitHub y con el numero de version anunciado.
    sealed class Actualiza
    {
        public const string Proyecto = "solucionesentunegociogroup/vitral-dock"; // «cuenta/repositorio» en GitHub. Vacio: no se busca nada.
        public string Api = "https://api.github.com/repos/" + Proyecto + "/releases/latest", Origen = "https://github.com/" + Proyecto + "/releases/download/", Extra = ""; public bool Hay { get { return Proyecto != "" || Prueba; } } public bool Prueba;
        const string Archivo = "VitralDock-Instalar.exe"; const int Tope = 40 * 1048576;
        public string Estado = "", Url, Huella; public Version Nueva; public bool Ocupado; public int Parte; readonly Control hilo; public Action Cambio = delegate { };
        public Actualiza(Control hilo) { this.hilo = hilo; }
        public static Version Actual { get { Version v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, v.Build); } }
        void En(Action a) { try { hilo.BeginInvoke(a); } catch (InvalidOperationException) { } }
        static HttpWebRequest Pedir(string u) { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; HttpWebRequest r = (HttpWebRequest)WebRequest.Create(u); r.UserAgent = "VitralDock"; r.Timeout = r.ReadWriteTimeout = 15000; return r; }
        // Lee la respuesta de GitHub. Devuelve falso si no hay nada que ofrecer; lanza un error si lo que hay no es de fiar.
        public bool Entender(string json)
        {
            Url = Huella = null; Nueva = null; IDictionary<string, object> q = new JavaScriptSerializer { MaxJsonLength = 4000000 }.DeserializeObject(json) as IDictionary<string, object>; object o; if (q == null || !q.TryGetValue("tag_name", out o)) throw new InvalidDataException("Respuesta sin versión");
            Version v; if (!Version.TryParse(((string)o).TrimStart('v', 'V'), out v)) throw new InvalidDataException("Versión sin número"); v = new Version(v.Major, v.Minor, Math.Max(0, v.Build)); if (v <= Actual) return false;
            foreach (object a in (object[])q["assets"])
            {
                IDictionary<string, object> f = (IDictionary<string, object>)a; if ((string)f["name"] != Archivo) continue; string u = (string)f["browser_download_url"]; object h; if (!u.StartsWith(Origen, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("La descarga no es del proyecto");
                if (!f.TryGetValue("digest", out h) || !(h is string) || !((string)h).StartsWith("sha256:")) throw new InvalidDataException("La descarga no trae huella"); Url = u; Huella = ((string)h).Substring(7); Nueva = v; return true;
            }
            throw new InvalidDataException("La versión no trae instalador");
        }
        public void Buscar(Action<bool> fin)
        {
            if (Ocupado || !Hay) return; Ocupado = true; Estado = "Buscando versiones nuevas…"; Cambio(); ThreadPool.QueueUserWorkItem(delegate
            {
                bool hay = false; string s; try { using (WebResponse w = Pedir(Api).GetResponse()) using (StreamReader l = new StreamReader(w.GetResponseStream(), Encoding.UTF8)) hay = Entender(l.ReadToEnd()); s = hay ? "" : "Tienes la última versión"; }
                catch (WebException) { s = "No se pudo buscar. Inténtalo más tarde"; } catch (Exception) { s = "La versión publicada no es válida"; }
                En(delegate { Ocupado = false; Estado = s; Cambio(); if (fin != null) fin(hay); });
            });
        }
        // Baja el instalador, lo comprueba y lo entrega. Si algo no cuadra se borra y no se abre.
        public void Bajar(Action<string> listo)
        {
            if (Ocupado || Nueva == null) return; Ocupado = true; Parte = 0; Estado = "Descargando… 0 %"; Cambio(); string u = Url, huella = Huella; Version v = Nueva; ThreadPool.QueueUserWorkItem(delegate
            {
                string mal = null, c = Path.Combine(Path.GetTempPath(), "VitralDock-" + Guid.NewGuid().ToString("N")), f = Path.Combine(c, Archivo); try
                {
                    Directory.CreateDirectory(c); using (WebResponse w = Pedir(u).GetResponse()) using (Stream s = w.GetResponseStream()) using (FileStream g = File.Create(f))
                    {
                        long total = w.ContentLength, va = 0; if (total > Tope) throw new InvalidDataException(); byte[] b = new byte[65536]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { va += n; if (va > Tope) throw new InvalidDataException(); g.Write(b, 0, n); int p = total > 0 ? (int)(va * 100 / total) : 0; if (p != Parte) { Parte = p; En(delegate { if (Ocupado) { Estado = "Descargando… " + Parte + " %"; Cambio(); } }); } }
                    }
                    string h; using (SHA256 a = SHA256.Create()) using (FileStream g = File.OpenRead(f)) h = BitConverter.ToString(a.ComputeHash(g)).Replace("-", ""); if (!string.Equals(h, huella, StringComparison.OrdinalIgnoreCase)) mal = "La descarga llegó dañada. No se ha instalado";
                    else { FileVersionInfo i = FileVersionInfo.GetVersionInfo(f); if (new Version(i.FileMajorPart, i.FileMinorPart, i.FileBuildPart) != v) mal = "La descarga no es la versión anunciada. No se ha instalado"; }
                }
                catch (Exception) { mal = "No se pudo descargar. Inténtalo más tarde"; }
                if (mal != null) try { if (Directory.Exists(c)) Directory.Delete(c, true); } catch (Exception) { }
                En(delegate { Ocupado = false; Estado = mal ?? "Instalando…"; Cambio(); if (mal == null) listo(f); });
            });
        }
        // Restos de la ultima vez.
        public static void Barrer() { try { foreach (string c in Directory.GetDirectories(Path.GetTempPath(), "VitralDock-*")) if (Path.GetFileName(c).Length == 43 && File.Exists(Path.Combine(c, Archivo)) && Directory.GetLastWriteTimeUtc(c) < DateTime.UtcNow.AddMinutes(-10)) Directory.Delete(c, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    sealed partial class Dock
    {
        Actualiza actualiza; public Actualiza ActualizaDe { get { return actualiza; } } readonly System.Windows.Forms.Timer turno = new System.Windows.Forms.Timer(); Version dicha;
        void PrepararActualiza()
        {
            actualiza = new Actualiza(entrada); actualiza.Cambio = delegate { if (HojaAbierta) hoja.Despertar(); }; if (Simulado) return;
            string v = Actualiza.Actual.ToString(); if (aj.Version != v) { bool antes = aj.Version != ""; aj.Version = v; aj.Guardar(); if (antes) vivo.Decir("\uE73E", "Actualizado a la versión " + v, -1, "", 6); }
            if (!actualiza.Hay) return; ThreadPool.QueueUserWorkItem(delegate { Actualiza.Barrer(); }); turno.Interval = 90000; turno.Tick += delegate { turno.Interval = 3600000; DateTime n = DateTime.UtcNow; if (aj.Versiones && (n - aj.Mirado).TotalHours >= 24) { aj.Mirado = n; aj.Guardar(); BuscarVersion(false); } }; turno.Start();
        }
        // Con el dock instalado, un clic basta. Si se abrio desde otra carpeta, el instalador pondria una copia aparte: se ensena la pagina.
        public void BuscarVersion(bool pedida) { actualiza.Buscar(delegate(bool hay) { if (!hay || pedida) return; if (aj.Solas && !completa) { Actualizar(); return; } if (dicha == actualiza.Nueva) return; dicha = actualiza.Nueva; Recordar("Hay una versión nueva", Programa.Nombre + " " + actualiza.Nueva + " está lista para instalar", delegate(int i) { if (i == 0) Actualizar(); }, "Actualizar", "Ahora no"); }); }
        public void Actualizar()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory; if (!File.Exists(Path.Combine(dir, "Desinstalar.exe"))) { Process.Start("https://github.com/" + Actualiza.Proyecto + "/releases/latest"); return; }
            actualiza.Bajar(delegate(string f) { try { ProcessStartInfo i = new ProcessStartInfo(f, "--silencioso --abrir" + actualiza.Extra); i.UseShellExecute = false; i.WorkingDirectory = Path.GetDirectoryName(f); Process.Start(i); } catch (Exception) { actualiza.Estado = "No se pudo abrir el instalador"; actualiza.Cambio(); } });
        }
    }

    static partial class Programa
    {
        // Un GitHub de mentira dentro del equipo. Con instalador.exe en la carpeta, ademas se actualiza de verdad la copia desde la que se ejecuta.
        static void PruebaActualiza(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; Actualiza z = d.ActualizaDe; Dictionary<string, byte[]> sirve = new Dictionary<string, byte[]>(); string real = Path.Combine(dir, "instalador.exe");
            TcpListener t = new TcpListener(IPAddress.Loopback, 0); t.Start(); string raiz = "http://127.0.0.1:" + ((IPEndPoint)t.LocalEndpoint).Port + "/"; Thread s = new Thread(delegate()
            {
                while (true) try { using (TcpClient c = t.AcceptTcpClient()) using (NetworkStream n = c.GetStream()) { StreamReader l = new StreamReader(n); string una = l.ReadLine() ?? ""; string x; while (!string.IsNullOrEmpty(x = l.ReadLine())) { } byte[] b; string que = una.Split(' ').Length > 1 ? una.Split(' ')[1].Substring(1) : ""; bool hay; lock (sirve) hay = sirve.TryGetValue(que, out b); if (!hay) b = new byte[0]; byte[] ca = Encoding.ASCII.GetBytes("HTTP/1.1 " + (hay ? "200 OK" : "404 No") + "\r\nContent-Length: " + b.Length + "\r\nConnection: close\r\n\r\n"); n.Write(ca, 0, ca.Length); n.Write(b, 0, b.Length); } } catch (IOException) { } catch (SocketException) { return; }
            }); s.IsBackground = true; s.Start(); z.Prueba = true; z.Api = raiz + "ultima"; z.Origen = raiz + "bajar/";
            byte[] exe = File.ReadAllBytes(File.Exists(real) ? real : Application.ExecutablePath); string bien; using (SHA256 a = SHA256.Create()) bien = BitConverter.ToString(a.ComputeHash(exe)).Replace("-", "").ToLowerInvariant(); FileVersionInfo fv = FileVersionInfo.GetVersionInfo(File.Exists(real) ? real : Application.ExecutablePath); string mia = fv.FileMajorPart + "." + fv.FileMinorPart + "." + fv.FileBuildPart;
            Action<string, string, string, bool> pon = delegate(string v, string u, string hu, bool con) { lock (sirve) { sirve["bajar/x.exe"] = exe; sirve["ultima"] = Encoding.UTF8.GetBytes("{\"tag_name\":\"" + v + "\",\"assets\":[" + (con ? "{\"name\":\"VitralDock-Instalar.exe\",\"browser_download_url\":\"" + u + "\"" + (hu == null ? "" : ",\"digest\":\"sha256:" + hu + "\"") + "}" : "") + "]}"); } };
            Action<string, Action> busca = delegate(string n, Action a) { en(200, delegate { a(); d.BuscarVersion(true); }); en(700, delegate { log.AppendLine(n + ": " + (z.Nueva == null ? "nada" : "ofrece " + z.Nueva) + ", <" + z.Estado + ">"); }); }; string ok = raiz + "bajar/x.exe"; string dado = null;
            en(4500, delegate { d.AbrirAjustes(); d.PreferenciasDe.Ir("versiones"); }); busca("La misma", delegate { pon("v" + Actualiza.Actual, ok, bien, true); }); busca("Una vieja", delegate { pon("v0.1.0", ok, bien, true); }); busca("Sin huella", delegate { pon("v99.0.0", ok, null, true); }); busca("De otro sitio", delegate { pon("v99.0.0", "http://127.0.0.1:1/x.exe", bien, true); }); busca("Sin instalador", delegate { pon("v99.0.0", ok, bien, false); }); busca("Respuesta rara", delegate { lock (sirve) sirve["ultima"] = Encoding.UTF8.GetBytes("<html>"); }); busca("Sin nada publicado", delegate { lock (sirve) sirve.Remove("ultima"); });
            busca("Nueva, con huella falsa", delegate { pon("v99.0.0", ok, new string('0', 64), true); }); en(100, delegate { h.Cuadro(Path.Combine(dir, "ajustes.png")); z.Bajar(delegate(string f) { dado = f; }); }); en(900, delegate { log.AppendLine("  se instala " + (dado != null) + ", <" + z.Estado + ">"); });
            busca("Nueva, pero el archivo es de otra", delegate { pon("v99.0.0", ok, bien, true); }); en(100, delegate { z.Bajar(delegate(string f) { dado = f; }); }); en(900, delegate { log.AppendLine("  se instala " + (dado != null) + ", <" + z.Estado + ">"); h.Cerrar(); });
            en(500, delegate { d.BuscarVersion(false); }); en(1300, delegate { log.AppendLine("Avisa sola: " + (d.GloboDe.Abierta ? d.EmergentesDe.Resumen : "no")); d.GloboDe.Cuadro(Path.Combine(dir, "aviso.png")); d.GloboDe.Cerrar(); });
            if (File.Exists(real)) { busca("La buena", delegate { pon("v" + mia, ok, bien, true); }); en(200, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log + "Empieza la de verdad"); z.Extra = " --prueba \"" + Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')).FullName + "\""; d.Actualizar(); }); en(20000, delegate { File.AppendAllText(Path.Combine(dir, "datos.txt"), "\nNO SE CERRO: " + z.Estado); d.Despedir(); }); }
            else en(300, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}