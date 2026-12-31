using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Devices.Radios;

namespace DockPropio
{
    // Brillo de la pantalla: primero por el cable del monitor (DDC/CI) y, si no, el del portatil.
    static class Brillo
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Fisico { public IntPtr H; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Nombre; }
        [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
        [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] Fisico[] f);
        [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, Fisico[] f);
        [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint v, out uint max);
        [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint v);
        // Con poner menor que 0 solo lee. Devuelve de 0 a 100, o -1 si la pantalla no lo permite.
        static int Usar(IntPtr monitor, int poner)
        {
            uint n; if (GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out n) && n > 0)
            {
                Fisico[] f = new Fisico[n];
                if (GetPhysicalMonitorsFromHMONITOR(monitor, n, f))
                    try
                    {
                        uint a, v, b; if (GetMonitorBrightness(f[0].H, out a, out v, out b) && b > a)
                        {
                            if (poner < 0) return (int)Math.Round((v - a) * 100.0 / (b - a));
                            return SetMonitorBrightness(f[0].H, a + (uint)Math.Round(poner * (b - a) / 100.0)) ? poner : -1;
                        }
                    }
                    finally { DestroyPhysicalMonitors(n, f); }
            }
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\wmi", poner < 0 ? "SELECT * FROM WmiMonitorBrightness" : "SELECT * FROM WmiMonitorBrightnessMethods"))
                    foreach (ManagementObject o in s.Get()) { if (poner < 0) return Convert.ToInt32(o["CurrentBrightness"]); o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)poner }); return poner; }
            }
            catch (ManagementException) { }
            return -1;
        }
        static int pide = -1; static bool ocupado; static readonly object llave = new object();
        public static void Leer(IntPtr m, Action<int> fin) { ThreadPool.QueueUserWorkItem(delegate { int v; lock (typeof(Brillo)) v = Usar(m, -1); fin(v); }); }
        // El monitor tarda en responder: mientras trabaja solo se guarda el ultimo valor pedido.
        public static void Poner(IntPtr m, int v)
        {
            lock (llave) { pide = v; if (ocupado) return; ocupado = true; }
            ThreadPool.QueueUserWorkItem(delegate { while (true) { int q; lock (llave) { q = pide; pide = -1; if (q < 0) { ocupado = false; return; } } lock (typeof(Brillo)) Usar(m, q); } });
        }
        public static bool Probar(IntPtr m, out int v) { lock (typeof(Brillo)) { v = Usar(m, -1); return v >= 0 && Usar(m, v) == v; } }
    }

    // Wi-Fi, Bluetooth, volumen, brillo y accesos rapidos.
    sealed class Centro : Contenido
    {
        readonly double e; readonly Control hilo; readonly Func<IntPtr> monitor; readonly Action cambio;
        public Radio Wifi, Azul; readonly List<Radio> radios = new List<Radio>(), apagadas = new List<Radio>(); public Contenido Mas; public Action<List<Radio>, RadioState> Mandar; public int Volumen = -1, Luz = -1; public bool Mudo; public string Fallo = "";
        static readonly float[] Acento = { .04f, .48f, 1f };
        public Centro(double escala, Control hilo, Func<IntPtr> monitor, Action cambio) { e = escala; this.hilo = hilo; this.monitor = monitor; this.cambio = cambio; Mandar = Enviar; }
        public override double Ancho { get { return 372 * e; } }
        public override double Alto { get { return (16 + 74 + 84 + 66 + (Luz >= 0 ? 76 : 0) + (Opaco() >= 0 ? 76 : 0) + 16) * e; } }
        public override void AlAbrir()
        {
            Actualizar(); Radios(); Sonidos.Leer(); Redes.Leer(false);
            if (tarda >= 0) { Luz = tarda; tarda = -1; } if (fallos > 2) { Luz = -1; fallos = 0; } LeerLuz();
        }
        // El monitor contesta tarde y a veces no contesta. Se le pregunta ya al arrancar, y con el panel abierto nunca aparece ni desaparece el mando: el panel cambiaria de alto.
        int tarda = -1, fallos;
        public void LeerLuz()
        {
            Brillo.Leer(monitor(), delegate(int v) { try { hilo.BeginInvoke((Action)delegate { if (v < 0) { fallos++; return; } fallos = 0; if (Luz < 0 && H != null && H.Abierta && H.Actual == this) { tarda = v; return; } Luz = v; if (H != null) H.Despertar(); }); } catch (InvalidOperationException) { } });
        }
        public void Actualizar() { bool m; int v = Sonido.Leer(out m); if (v != Volumen || m != Mudo) { Volumen = v; Mudo = m; if (H != null) H.Despertar(); } }
        public static Task<T> Tarea<T>(Windows.Foundation.IAsyncOperation<T> o)
        {
            TaskCompletionSource<T> t = new TaskCompletionSource<T>();
            o.Completed = delegate(Windows.Foundation.IAsyncOperation<T> a, Windows.Foundation.AsyncStatus s) { if (s == Windows.Foundation.AsyncStatus.Completed) t.TrySetResult(a.GetResults()); else t.TrySetException(a.ErrorCode ?? new OperationCanceledException()); };
            return t.Task;
        }
        async void Radios()
        {
            try
            {
                await Tarea(Radio.RequestAccessAsync());
                IReadOnlyList<Radio> l = await Tarea(Radio.GetRadiosAsync()); radios.Clear(); radios.AddRange(l); foreach (Radio r in l) { if (r.Kind == RadioKind.WiFi) Wifi = r; else if (r.Kind == RadioKind.Bluetooth) Azul = r; }
            }
            catch (Exception x) { Fallo = x.Message; }
            if (H != null) H.Despertar();
        }
        async void Conmutar(Radio r)
        {
            try { RadioAccessStatus s = await Tarea(r.SetStateAsync(r.State == RadioState.On ? RadioState.Off : RadioState.On)); Fallo = s == RadioAccessStatus.Allowed ? "" : "Windows no permitió el cambio"; }
            catch (Exception x) { Fallo = x.Message; }
            H.Despertar();
        }
        // Modo avion: apaga las radios encendidas y, al salir, enciende esas mismas.
        public bool HayRadios { get { return radios.Count > 0; } }
        public bool Avion { get { return radios.Count > 0 && radios.TrueForAll(delegate(Radio r) { return r.State != RadioState.On; }); } }
        public void CambiarAvion()
        {
            List<Radio> l; RadioState s = Avion ? RadioState.On : RadioState.Off;
            if (s == RadioState.Off) { apagadas.Clear(); apagadas.AddRange(radios.FindAll(delegate(Radio r) { return r.State == RadioState.On; })); l = new List<Radio>(apagadas); }
            else l = new List<Radio>(apagadas.Count > 0 ? apagadas : radios);
            Mandar(l, s);
        }
        async void Enviar(List<Radio> l, RadioState s)
        {
            Fallo = ""; foreach (Radio r in l) try { if (await Tarea(r.SetStateAsync(s)) != RadioAccessStatus.Allowed) Fallo = "Windows no permitió el cambio"; } catch (Exception x) { Fallo = x.Message; }
            if (H != null) H.Despertar();
        }
        public override void Rueda(int d) { PonerVolumen(Math.Max(0, Math.Min(100, Volumen + Math.Sign(d) * 2))); }
        void PonerVolumen(int v) { if (Volumen < 0 || v == Volumen) return; Sonido.Poner(v); if (Mudo) Sonido.Callar(false); Actualizar(); cambio(); }

        public Contenido Reloj; public Redes Redes; public Mezclador Sonidos; public List<Aparato> Aparatos; public Func<int> Opaco; public Action<int> PonerOpaco; public Action Recortar, Proyectar;

        void Ficha(string id, string simbolo, string nombre, Radio r, string pagina, double x, double y, double w, double op, string dice = null)
        {
            bool si = r != null && r.State == RadioState.On; double a = 62 * e, c = 42 * e, g = 10 * e;
            H.Fondo(x, y, w, a, a / 2, .11 * op, null);
            Zona z = H.Boton(id, x, y, w, a, a / 2, 0, op, delegate { if (r != null) Conmutar(r); }); z.Derecho = delegate { H.Cerrar(); Process.Start(pagina); };
            H.Fondo(x + g, y + g, c, c, c / 2, (si ? 1 : .16) * op, si ? Acento : null);
            H.Simbolo(simbolo, 19, x + g + c / 2, y + a / 2, (r == null ? .45 : 1) * op);
            H.Texto(nombre, 13.5, w - 76 * e, x + 60 * e, y + 22 * e, 0, op); H.Texto(r == null ? "No disponible" : si && dice != null ? dice : si ? "Activado" : "Desactivado", 11.5, w - 76 * e, x + 60 * e, y + 40 * e, 0, .7 * op);
        }
        // Mando fino con titulo, simbolo a cada lado y tirador redondo.
        public static void Mando(Pincel p, double e, string id, string titulo, string menos, string mas, int v, double x, double y, double w, double op, Action<int> poner, Action icono, string valor = null)
        {
            double a = 66 * e, tx = x + 44 * e, tw = w - 88 * e, cy = y + 45 * e, k = 18 * e, px = tx + tw * v / 100.0;
            p.Fondo(x, y, w, a, 24 * e, .11 * op, null); p.Texto(titulo, 12, 200 * e, x + 16 * e, y + 17 * e, 0, .85 * op); p.Texto(valor ?? v + " %", 11.5, 80 * e, x + w - 16 * e, y + 17 * e, 1, .6 * op);
            p.Fondo(tx, cy - 3 * e, tw, 6 * e, 3 * e, .22 * op, null); p.Fondo(tx, cy - 3 * e, Math.Max(6 * e, px - tx), 6 * e, 3 * e, .95 * op, Acento);
            Zona z = p.Boton(id, tx, cy - 15 * e, tw, 30 * e, 1, 0, 0, null); z.Arrastre = delegate(double t) { poner((int)Math.Round(t * 100)); };
            double r = k; p.Fondo(px - r / 2 - e, cy - r / 2, r + 2 * e, r + 2 * e, r / 2 + e, (p.Encima(id) ? .42 : .20) * op, new float[] { .01f, .01f, .01f }); p.Fondo(px - r / 2, cy - r / 2, r, r, r / 2, op, Grafico.Blanco);
            if (icono != null) p.Boton(id + "-icono", x + 8 * e, cy - 14 * e, 28 * e, 28 * e, 14 * e, 0, op, icono);
            p.Simbolo(menos, 14, x + 22 * e, cy, .85 * op); p.Simbolo(mas, 16, x + w - 22 * e, cy, .85 * op);
        }
        // El mismo mando sale aqui y en el panel de sonido. abre: el titulo lleva a ese panel.
        public void PintarSonido(Pincel p, double x, double y, double W, double op, bool abre)
        {
            if (Volumen < 0) { p.Fondo(x, y, W, 66 * e, 24 * e, .11 * op, null); p.Texto("Sin salida de audio", 13, W, x + W / 2, y + 33 * e, .5, .7 * op); return; }
            string t = Mudo ? "Sonido (silenciado)" : "Sonido"; Mando(p, e, "volumen", t, Mudo || Volumen == 0 ? "\uE74F" : "\uE992", "\uE995", Volumen, x, y, W, op, PonerVolumen, delegate { Sonido.Callar(!Mudo); Actualizar(); cambio(); });
            if (!abre) return; double tw = p.Medida(t, 12, 200 * e); p.Boton("sonido-mas", x + 8 * e, y + 5 * e, tw + 30 * e, 24 * e, 12 * e, 0, op, delegate { H.Cambiar(Sonidos); }); p.Simbolo("\uE76C", 9, x + tw + 24 * e, y + 17 * e, .8 * op);
        }
        public override void Pintar(double x, double y, double op)
        {
            double m = 16 * e, W = Ancho - 2 * m, medio = (W - 10 * e) / 2; x += m; y += m;
            Ficha("wifi", "\uE701", "Wi-Fi", Wifi, "ms-settings:network-wifi", x, y, medio, op, Redes.Puesta); if (Wifi != null && Wifi.State == RadioState.On) { H.Boton("wifi-mas", x + 56 * e, y + 6 * e, medio - 64 * e, 50 * e, 20 * e, 0, op, delegate { H.Cambiar(Redes); }); H.Simbolo("\uE76C", 9, x + medio - 20 * e, y + 22 * e, .8 * op); }
            Aparato ap = Aparatos == null ? null : Aparatos.Find(delegate(Aparato a) { return a.Unido && a.Nivel >= 0; }); Ficha("bluetooth", "\uE702", "Bluetooth", Azul, "ms-settings:bluetooth", x + medio + 10 * e, y, medio, op, ap == null ? null : ap.Nivel + " % · " + ap.Nombre); y += 74 * e;
            double c = 54 * e, paso = (W - c) / 4, bx = x;
            foreach (string[] b in new[] { new[] { "recorte", "\uE7A8", "Recortar" }, new[] { "proyectar", "\uEBC6", "Proyectar" }, new[] { "reloj", "\uE916", "Reloj" }, new[] { "config", "\uE713", "Ajustes" }, new[] { "mas", "\uE712", "Más" } })
            {
                string id = b[0]; H.Boton(id, bx, y, c, c, c / 2, .13, op, delegate
                {
                    if (id == "mas") { H.Cambiar(Mas); return; } if (id == "reloj") { H.Cambiar(Reloj); return; } H.Cerrar(); if (id == "config") Process.Start("ms-settings:"); else if (id == "recorte") Recortar(); else Proyectar();
                });
                H.Simbolo(b[1], 19, bx + c / 2, y + c / 2, op); H.Texto(b[2], 11, 90 * e, bx + c / 2, y + c + 11 * e, .5, .75 * op); bx += paso;
            }
            y += 84 * e;
            PintarSonido(H, x, y, W, op, true);
            y += 76 * e;
            if (Luz >= 0) { Mando(H, e, "brillo", "Pantalla", "\uEC8A", "\uE706", Luz, x, y, W, op, delegate(int v) { if (v == Luz) return; Luz = v; Brillo.Poner(monitor(), v); H.Despertar(); }, null); y += 76 * e; }
            int o = Opaco(); if (o >= 0) Mando(H, e, "vidrio", "Vidrio: de transparente a opaco", "\uEB42", "\uE91F", o, x, y, W, op, PonerOpaco, null);
        }
    }
}