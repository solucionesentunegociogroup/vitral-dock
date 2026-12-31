using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    sealed class RedW { public string Nombre = "", Perfil = ""; public int Senal, Clave, Cifra; public bool Segura, Conectada, Vista = true; }

    // Redes Wi-Fi con las funciones de Windows. La contrasena solo se le entrega a Windows; aqui no se guarda.
    unsafe static class Wlan
    {
        [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int v, IntPtr r, out int n, out IntPtr h);
        [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h, IntPtr r);
        [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr r, out byte* l);
        [DllImport("wlanapi.dll")] static extern int WlanScan(IntPtr h, ref Guid g, IntPtr s, IntPtr d, IntPtr r);
        [DllImport("wlanapi.dll")] static extern int WlanGetAvailableNetworkList(IntPtr h, ref Guid g, int f, IntPtr r, out byte* l);
        [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(byte* p);
        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanSetProfile(IntPtr h, ref Guid g, int f, string xml, string s, bool encima, IntPtr r, out int por);
        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanDeleteProfile(IntPtr h, ref Guid g, string n, IntPtr r);
        [DllImport("wlanapi.dll")] static extern int WlanConnect(IntPtr h, ref Guid g, long* p, IntPtr r);

        // Error de Windows, 0 si fue bien o -1 si no hay tarjeta Wi-Fi.
        static int Con(Func<IntPtr, Guid, int> f)
        {
            int v; IntPtr h; int r; try { r = WlanOpenHandle(2, IntPtr.Zero, out v, out h); } catch (DllNotFoundException) { return -1; } if (r != 0) return r;
            try { byte* l; r = WlanEnumInterfaces(h, IntPtr.Zero, out l); if (r != 0) return r; Guid g = Guid.Empty; int n = *(int*)l; if (n > 0) g = *(Guid*)(l + 8); WlanFreeMemory(l); return n == 0 ? -1 : f(h, g); }
            finally { WlanCloseHandle(h, IntPtr.Zero); }
        }
        public static void Buscar() { Con(delegate(IntPtr h, Guid g) { return WlanScan(h, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); }); }
        public static int Leer(List<RedW> sale)
        {
            return Con(delegate(IntPtr h, Guid g)
            {
                byte* l; int r = WlanGetAvailableNetworkList(h, ref g, 0, IntPtr.Zero, out l); if (r != 0) return r;
                for (int i = 0, n = *(int*)l; i < n; i++)
                {
                    byte* p = l + 8 + i * 628; int largo = Math.Min(32, *(int*)(p + 512)); if (largo == 0) continue; byte[] s = new byte[largo]; Marshal.Copy((IntPtr)(p + 516), s, 0, largo);
                    RedW q = new RedW(); q.Nombre = Encoding.UTF8.GetString(s); q.Perfil = new string((char*)p); q.Senal = *(int*)(p + 604); q.Segura = *(int*)(p + 608) != 0; q.Clave = *(int*)(p + 612); q.Cifra = *(int*)(p + 616); q.Conectada = (*(int*)(p + 620) & 1) != 0;
                    RedW ya = sale.Find(delegate(RedW z) { return z.Nombre == q.Nombre; }); if (ya == null) sale.Add(q); else { ya.Senal = Math.Max(ya.Senal, q.Senal); ya.Conectada |= q.Conectada; if (ya.Perfil == "") ya.Perfil = q.Perfil; }
                }
                WlanFreeMemory(l); return 0;
            });
        }
        public static bool Sabe(RedW r) { return !r.Segura || r.Clave == 7 || r.Clave == 9 || r.Clave == 4; }
        public static string Ficha(RedW r, string clave)
        {
            string tipo = r.Clave == 9 ? "WPA3SAE" : r.Clave == 4 ? "WPAPSK" : "WPA2PSK", n = SecurityElement.Escape(r.Nombre);
            string seg = !r.Segura ? "<authEncryption><authentication>open</authentication><encryption>none</encryption><useOneX>false</useOneX></authEncryption>" : "<authEncryption><authentication>" + tipo + "</authentication><encryption>" + (r.Cifra == 2 ? "TKIP" : "AES") + "</encryption><useOneX>false</useOneX></authEncryption><sharedKey><keyType>passPhrase</keyType><protected>false</protected><keyMaterial>" + SecurityElement.Escape(clave) + "</keyMaterial></sharedKey>";
            return "<?xml version=\"1.0\"?><WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\"><name>" + n + "</name><SSIDConfig><SSID><name>" + n + "</name></SSID></SSIDConfig><connectionType>ESS</connectionType><connectionMode>auto</connectionMode><MSM><security>" + seg + "</security></MSM></WLANProfile>";
        }
        // Espera a que conecte de verdad. Si la contrasena no valia, no deja rastro de ella.
        public static bool Conectar(RedW r, string clave)
        {
            bool nueva = r.Perfil == ""; string perfil = nueva ? r.Nombre : r.Perfil;
            int e = Con(delegate(IntPtr h, Guid g)
            {
                int por; if (nueva) { string x = Ficha(r, clave); int s = WlanSetProfile(h, ref g, 0, x, null, true, IntPtr.Zero, out por); if (s != 0) s = WlanSetProfile(h, ref g, 2, x, null, true, IntPtr.Zero, out por); if (s != 0) return s; }
                fixed (char* n = perfil) { long* p = stackalloc long[5]; p[0] = 0; p[1] = (long)n; p[2] = p[3] = 0; p[4] = 1; return WlanConnect(h, ref g, p, IntPtr.Zero); }
            });
            if (e == 0) for (int i = 0; i < 24; i++) { Thread.Sleep(500); List<RedW> l = new List<RedW>(); if (Leer(l) == 0 && l.Exists(delegate(RedW q) { return q.Nombre == r.Nombre && q.Conectada; })) return true; }
            if (nueva) Con(delegate(IntPtr h, Guid g) { return WlanDeleteProfile(h, ref g, perfil, IntPtr.Zero); }); return false;
        }
    }

    // Lista de redes, desde el centro de control.
    sealed class Redes : Contenido
    {
        readonly double e; readonly Control hilo; readonly Centro centro; readonly System.Windows.Forms.Timer cada = new System.Windows.Forms.Timer(); readonly Muelle baja = new Muelle(0, 260, 33); const int Caben = 7; const double Fila = 44; int vueltas; bool leyendo, listo; int error;
        public List<RedW> Lista = new List<RedW>(); public string Uniendo = "", Fallo = ""; public bool Fingido; public Action<RedW, string> Conectar; public Action<RedW> PedirClave; static readonly float[] Acento = { .04f, .48f, 1f };
        public Redes(double escala, Control hilo, Centro centro)
        {
            e = escala; this.hilo = hilo; this.centro = centro; cada.Interval = 2500; cada.Tick += delegate { if (H == null || !H.Abierta || H.Actual != this) { cada.Stop(); return; } Leer(++vueltas % 5 == 0); };
            Conectar = delegate(RedW r, string clave) { Uniendo = r.Nombre; Fallo = ""; ThreadPool.QueueUserWorkItem(delegate { bool bien = Wlan.Conectar(r, clave); Volver(delegate { Uniendo = ""; Fallo = bien ? "" : r.Nombre; Leer(false); }); }); };
        }
        void Volver(Action a) { try { hilo.BeginInvoke(a); } catch (InvalidOperationException) { } }
        public string Puesta { get { RedW r = Lista.Find(delegate(RedW q) { return q.Conectada; }); return r == null ? null : r.Nombre; } }
        public void Leer(bool buscar)
        {
            if (leyendo || Fingido) return; leyendo = true; ThreadPool.QueueUserWorkItem(delegate { List<RedW> l = new List<RedW>(); int r = -1; try { if (buscar) Wlan.Buscar(); r = Wlan.Leer(l); } catch (Exception) { } Volver(delegate { leyendo = false; error = r; Llega(l); }); });
        }
        // Con la lista a la vista cada red se queda en su sitio: las nuevas salen al final y las que se pierden se apagan.
        public void Llega(List<RedW> l)
        {
            listo = true; bool viendo = H != null && H.Abierta && H.Actual == this; Comparison<RedW> orden = delegate(RedW a, RedW b) { int x = b.Conectada.CompareTo(a.Conectada); if (x == 0) x = (b.Perfil != "").CompareTo(a.Perfil != ""); return x != 0 ? x : b.Senal.CompareTo(a.Senal); };
            l.Sort(orden); if (!viendo) Lista = l; else { foreach (RedW a in Lista) a.Vista = a.Conectada = false; foreach (RedW n in l) { int i = Lista.FindIndex(delegate(RedW a) { return a.Nombre == n.Nombre; }); if (i < 0) Lista.Add(n); else Lista[i] = n; } } if (H != null) H.Despertar();
        }
        public override double Ancho { get { return 372 * e; } }
        public override double Alto { get { return (52 + Caben * Fila + 12 + 44 + 14) * e; } }
        public override void AlAbrir() { baja.Fijar(0); vueltas = 0; Fallo = ""; Lista.RemoveAll(delegate(RedW r) { return !r.Vista; }); Leer(true); cada.Start(); }
        public override bool Paso(double dt) { return baja.Paso(dt); }
        public override void Rueda(int d) { baja.Meta = Math.Max(0, Math.Min(Math.Max(0, Lista.Count - Caben) * Fila * e, baja.Meta - d * .6 * e)); }
        public override void Tecla(Keys k) { if (k == Keys.Back || k == Keys.Left) H.Cambiar(centro); }
        void Pulsar(RedW r) { if (r.Conectada || !r.Vista || Uniendo != "") return; if (r.Perfil != "" || !r.Segura) Conectar(r, ""); else if (!Wlan.Sabe(r)) { H.Cerrar(); Process.Start("ms-settings:network-wifi"); } else PedirClave(r); }
        public override void Pintar(double x, double y, double op)
        {
            double W = Ancho - 32 * e, b = 30 * e, a = Fila * e, alto = Caben * a; x += 16 * e; H.Boton("volver", x, y + 12 * e, b, b, b / 2, .10, op, delegate { H.Cambiar(centro); }); H.Simbolo("\uE76B", 11, x + b / 2, y + 27 * e, op); H.Texto("Redes Wi-Fi", 15, 250 * e, x + 42 * e, y + 27 * e, 0, op); y += 52 * e;
            H.Fondo(x, y, W, alto, 20 * e, .09 * op, null); string dice = error == 5 ? "Windows pide permiso de ubicación para ver las redes" : error != 0 ? "No hay ninguna tarjeta Wi-Fi encendida" : Lista.Count > 0 ? "" : listo ? "No se ve ninguna red" : "Buscando redes…";
            if (dice != "" && Lista.Count == 0) { H.Texto(dice, 12.5, W - 20 * e, x + W / 2, y + alto / 2 - (error == 5 ? 16 * e : 0), .5, .65 * op); if (error == 5) { double bw = 170 * e; H.Boton("permiso", x + (W - bw) / 2, y + alto / 2 + 4 * e, bw, 36 * e, 14 * e, .14, op, delegate { H.Cerrar(); Process.Start("ms-settings:privacy-location"); }); H.Texto("Abrir ese permiso", 12.5, bw, x + W / 2, y + alto / 2 + 22 * e, .5, op); } }
            H.G.Recortar(new Rectangle((int)x, (int)y, (int)W, (int)alto)); double fy = y - baja.X; int n = 0;
            foreach (RedW q in Lista)
            {
                RedW r = q; int i = n++; if (fy + a <= y + 1 || fy >= y + alto - 1) { fy += a; continue; } double c = 28 * e, cy = fy + a / 2, o = (r.Vista ? 1 : .35) * op; if (fy >= y - 2 && fy + a <= y + alto + 2) H.Boton("red" + i, x + 3 * e, fy + 3 * e, W - 6 * e, a - 6 * e, 17 * e, 0, op, delegate { Pulsar(r); });
                H.Fondo(x + 9 * e, cy - c / 2, c, c, c / 2, (r.Conectada ? 1 : .14) * o, r.Conectada ? Acento : null); H.Simbolo(r.Senal > 75 ? "\uE701" : r.Senal > 50 ? "\uE874" : r.Senal > 25 ? "\uE873" : "\uE872", 13.5, x + 9 * e + c / 2, cy, o);
                string s = r.Conectada ? "Conectado" : Uniendo == r.Nombre ? "Conectando…" : Fallo == r.Nombre ? r.Perfil == "" && r.Segura ? "No conecta. Revisa la contraseña" : "No se pudo conectar" : r.Perfil != "" ? "Guardada" : ""; H.Texto(r.Nombre, 13, W - 90 * e, x + 47 * e, s == "" ? cy : cy - 8 * e, 0, o); if (s != "") H.Texto(s, 11, W - 90 * e, x + 47 * e, cy + 9 * e, 0, .6 * o);
                if (r.Segura) H.Simbolo("\uE72E", 12, x + W - 22 * e, cy, .6 * o); fy += a;
            }
            H.G.Recortar(Rectangle.Empty); y += alto + 12 * e; H.Boton("mas-redes", x, y, W, 40 * e, 16 * e, .10, op, delegate { H.Cerrar(); Process.Start("ms-settings:network-wifi"); }); H.Texto("Más opciones de red…", 13, W, x + W / 2, y + 20 * e, .5, op);
        }
    }

    sealed partial class Dock
    {
        Redes redes; public Redes RedesDe { get { return redes; } }
        void PrepararRedes()
        {
            redes = new Redes(escala, entrada, centroControl); centroControl.Redes = redes;
            redes.PedirClave = delegate(RedW r) { Escribir p = new Escribir(escala, "Contraseña de " + r.Nombre, "Al menos 8 caracteres", "", delegate(string s) { if (s.Length < 8) return; redes.Conectar(r, s); AbrirRedes(); }); p.Oculto = true; p.Tope = 63; Flotar(p); };
        }
        void AbrirRedes() { AbrirCentro(red); hoja.Cambiar(redes); }
    }

    static partial class Programa
    {
        // Lee las redes de verdad, pero solo cuenta; los clics van a una lista inventada y nunca se conecta a nada.
        static void PruebaRedes(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; Redes z = d.RedesDe; string pedido = ""; Rectangle panel = Rectangle.Empty; Action<string> clic = delegate(string id) { h.Cuadro(null); h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Mover(new Point(-9999, -9999)); }; Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); };
            en(4500, delegate { List<RedW> l = new List<RedW>(); Stopwatch r = Stopwatch.StartNew(); int q = Wlan.Leer(l); log.AppendLine("De verdad: error " + q + ", redes " + l.Count + ", guardadas " + l.FindAll(delegate(RedW a) { return a.Perfil != ""; }).Count + ", conectadas " + l.FindAll(delegate(RedW a) { return a.Conectada; }).Count + ", tarda " + r.ElapsedMilliseconds + " ms"); System.Xml.XmlDocument x = new System.Xml.XmlDocument(); x.LoadXml(Wlan.Ficha(new RedW { Nombre = "A & <B>", Segura = true, Clave = 7, Cifra = 4 }, "clave \"rara\" & <8")); log.AppendLine("La ficha se lee bien: " + (x.GetElementsByTagName("keyMaterial")[0].InnerText == "clave \"rara\" & <8"));
                z.Fingido = true; z.Conectar = delegate(RedW w, string c) { pedido += w.Nombre + "/" + c.Length + "; "; z.Uniendo = w.Nombre; }; z.Lista.Clear(); List<RedW> f = new List<RedW>(); for (int i = 0; i < 9; i++) f.Add(new RedW { Nombre = "Red de prueba " + (i + 1), Senal = 95 - i * 11, Conectada = i == 0, Perfil = i < 2 ? "p" : "", Segura = i != 3, Clave = i == 4 ? 6 : 7, Cifra = 4 }); z.Llega(f); d.PulsaArriba("control", 0); });
            en(1200, delegate { foto("centro"); clic("wifi-mas"); }); en(1000, delegate { panel = h.PanelDe; foto("redes"); log.AppendLine("Abre desde el centro: " + (h.Abierta && h.Actual == z) + ", a la vista " + h.Botones("red").Count); clic("red0"); clic("red1"); });
            en(600, delegate { foto("uniendo"); log.AppendLine("La conectada no hace nada y la guardada conecta: " + pedido); z.Uniendo = ""; z.Fallo = "Red de prueba 2"; z.Rueda(-600); }); en(800, delegate { foto("abajo"); log.AppendLine("Mismo panel: " + (h.PanelDe == panel)); z.Rueda(900); }); en(800, delegate { clic("red2"); });
            en(1000, delegate { log.AppendLine("Una nueva pide la clave: " + (h.Actual is Escribir)); foreach (char c in "secreta|99") h.Actual.Letra(c); h.Cuadro(null); foto("clave"); clic("vale"); }); en(1200, delegate { log.AppendLine("Se manda: " + pedido + "y vuelve a la lista " + (h.Actual == z)); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}