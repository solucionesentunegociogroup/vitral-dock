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
        public override double Ancho { get { return (4 * Salto - Hueco) * e; } }
        public override double Alto { get { return (Filas * Salto - Hueco) * e; } }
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

        public Contenido Reloj; public Redes Redes; public Mezclador Sonidos; public Conectados Conectados; public List<Aparato> Aparatos; public Action Recortar, Proyectar;

        public Musica Musica; public Ajustes Aj; public Action Tema, Ventanas, Molestar, Portal; public Func<bool> PortalAbierto;
        const double Celda = 66, Hueco = 12, Salto = Celda + Hueco;
        int Filas { get { return Luz >= 0 ? 8 : 7; } }
        RectangleF Caja(double c, double f, int cw, int fh) { return new RectangleF((float)(c * Salto * e), (float)(f * Salto * e), (float)((cw * Salto - Hueco) * e), (float)((fh * Salto - Hueco) * e)); }
        // Cada mando es una lamina de vidrio suelta en una rejilla de cuatro columnas.
        public override RectangleF[] Piezas
        {
            get
            {
                List<RectangleF> l = new List<RectangleF> { Caja(0, 0, 2, 1), Caja(2, 0, 2, 2), Caja(0, 1, 2, 1), Caja(0, 2, 2, 1), Caja(2, 2, 1, 1), Caja(3, 2, 1, 1), Caja(0, 3, 1, 1), Caja(1, 3, 1, 1), Caja(2, 3, 2, 1) }; int f = 4;
                if (Luz >= 0) l.Add(Caja(0, f++, 4, 1)); l.Add(Caja(0, f++, 4, 1)); l.Add(Caja(0, f++, 4, 1)); l.Add(Caja(0, f, 2, 1)); l.Add(Caja(2, f, 1, 1)); l.Add(Caja(3, f, 1, 1)); return l.ToArray();
            }
        }
        // Encendido: circulo blanco con el simbolo azul, y al reves con el tema claro.
        void Pastilla(string id, string simbolo, string nombre, string dice, bool si, double c, double f, double x, double y, double op, Action clic, Action derecho = null)
        {
            RectangleF r = Caja(c, f, 2, 1); double k = 36 * e, g = 15 * e, w = r.Width, a = r.Height, tx = x + r.X + 58 * e, cy = y + r.Y + a / 2; x += r.X; y += r.Y;
            Zona z = H.Boton(id, x, y, w, a, a / 2, 0, op, clic); z.Derecho = derecho; bool claro = Grafico.Claro;
            H.Fondo(x + g, y + g, k, k, k / 2, (si ? 1 : .22) * op, si ? claro ? Acento : Grafico.Blanco : null); H.SimboloDe(simbolo, 20, x + g + k / 2, cy, op, si ? claro ? Grafico.Blanco : Acento : null);
            // Un nombre que no cabe se parte en dos renglones o, si lleva algo debajo, encoge un poco.
            double cabe = w - 66 * e, tam = 13; string todo = Idioma.De(nombre); int corte = todo.LastIndexOf(' ');
            if (dice == null) { if (corte > 0 && H.Medida(todo, tam, 400 * e, DockPropio.Letra.Negra) > cabe) { H.Texto(todo.Substring(0, corte), tam, cabe, tx, cy - 8 * e, 0, op, DockPropio.Letra.Negra); H.Texto(todo.Substring(corte + 1), tam, cabe, tx, cy + 8 * e, 0, op, DockPropio.Letra.Negra); } else H.Texto(nombre, tam, cabe, tx, cy, 0, op, DockPropio.Letra.Negra); return; }
            while (tam > 11 && H.Medida(nombre, tam, 400 * e, DockPropio.Letra.Negra) > cabe) tam -= .5; H.Texto(nombre, tam, cabe, tx, cy - 8 * e, 0, op, DockPropio.Letra.Negra); H.Texto(dice, 12, w - 68 * e, tx, cy + 9 * e, 0, .86 * op);
        }
        void DeRadio(string id, string simbolo, string nombre, Radio r, string pagina, double f, double x, double y, double op, string dice)
        {
            bool si = r != null && r.State == RadioState.On;
            Pastilla(id, simbolo, nombre, r == null ? "No disponible" : si && dice != null ? dice : si ? "Activado" : "Desactivado", si, 0, f, x, y, (r == null ? .6 : 1) * op, delegate { if (r != null) Conmutar(r); }, delegate { H.Cerrar(); Process.Start(pagina); });
        }
        void Redondo(string id, string simbolo, bool si, double c, double f, double x, double y, double op, Action clic)
        {
            RectangleF r = Caja(c, f, 1, 1); double a = r.Width; x += r.X; y += r.Y; if (si) H.Fondo(x, y, a, a, a / 2, op, Grafico.Claro ? Acento : Grafico.Blanco); H.Boton(id, x, y, a, a, a / 2, 0, op, clic);
            H.SimboloDe(simbolo, 25, x + a / 2, y + a / 2, op, si ? Grafico.Claro ? Grafico.Blanco : Oscuro : null);
        }
        // Todo lo que va sin cable, sea por Bluetooth o con su receptor USB. A la vista queda el que menos bateria tiene.
        void PintarAparatos(double x, double y, double op)
        {
            RectangleF r = Caja(0, 0, 4, 1); double k = 36 * e, g = 15 * e, w = r.Width, a = r.Height, cy = y + a / 2, tx = x + 58 * e; List<Aparato> l = Conectados.Lista; Aparato m = null; foreach (Aparato q in l) if (q.Nivel >= 0 && (m == null || q.Nivel < m.Nivel)) m = q; if (m == null && l.Count > 0) m = l[0];
            H.Boton("aparatos", x, y, w, a, a / 2, 0, op, delegate { H.Cambiar(Conectados); }); H.Fondo(x + g, y + g, k, k, k / 2, .22 * op, null); H.Simbolo(m == null ? "\uE702" : Conectados.Dibujo(m), 17, x + g + k / 2, cy, op); double der = x + w - 24 * e;
            if (m != null && m.Nivel >= 0) { Conectados.Pila(H, e, m.Nivel, m.Cargando, der, cy, op); der -= (m.Cargando ? 48 : 34) * e; H.Texto(m.Nivel + " %", 12.5, 50 * e, der, cy, 1, .9 * op); der -= 44 * e; }
            H.Texto(m == null ? "Baterías" : m.Nombre, 13, der - tx, tx, cy - 8 * e, 0, op, DockPropio.Letra.Negra); H.Texto(m == null ? "Nada conectado sin cable" : l.Count == 1 ? m.Nota != "" ? m.Nota : m.Usb ? "Inalámbrico por USB" : "Bluetooth" : l.Count == 2 ? "y 1 aparato más" : "y " + (l.Count - 1) + " aparatos más", 12, der - tx, tx, cy + 9 * e, 0, .86 * op);
        }
        static readonly float[] Oscuro = { .05f, .05f, .07f };
        void Suena(double x, double y, double op)
        {
            RectangleF r = Caja(2, 0, 2, 2); x += r.X; y += r.Y; bool hay = Musica != null && Musica.Hay; double m = 14 * e, w = r.Width, cy = y + 113 * e, v = (hay ? 1 : .35) * op; if (hay) H.Boton("musica-panel", x, y, w, r.Height, 32 * e, 0, op, delegate { H.Cambiar(Musica); });
            if (hay) Musica.Dibujar(H, x + m, y + m, 42 * e, op); else { H.Fondo(x + m, y + m, 42 * e, 42 * e, 10 * e, .14 * op, null); H.Simbolo("\uE8D6", 19, x + m + 21 * e, y + m + 21 * e, .55 * op); }
            H.Texto(hay ? Musica.Titulo : "Sin reproducción", 13, w - 2 * m, x + m - 2 * e, y + 71 * e, 0, (hay ? 1 : .6) * op, DockPropio.Letra.Negra); if (hay && Musica.Artista != "") H.Texto(Musica.Artista, 12, w - 2 * m, x + m - 2 * e, y + 88 * e, 0, .84 * op);
            string[] s = { "\uE892", hay && Musica.Sonando ? "\uE769" : "\uE768", "\uE893" }, id = { "anterior", "pausa", "siguiente" }; Action[] f = hay ? new Action[] { Musica.Anterior, Musica.Alternar, Musica.Siguiente } : null;
            for (int i = 0; i < 3; i++) { double cx = x + w / 2 + (i - 1) * 39 * e, k = 34 * e; if (hay) H.Boton(id[i], cx - k / 2, cy - k / 2, k, k, k / 2, 0, op, f[i]); H.Simbolo(s[i], i == 1 ? 21 : 20, cx, cy, v); }
        }
        // Mando fino con titulo y un simbolo a cada lado. La parte llena es blanca y engorda un poco con el raton encima. libre: ya hay una lamina de vidrio debajo.
        static readonly float[] Negro = { .02f, .02f, .04f };
        public static void Mando(Pincel p, double e, string id, string titulo, string menos, string mas, int v, double x, double y, double w, double op, Action<int> poner, Action icono, string valor = null, bool libre = false, double der = 0)
        {
            double a = 66 * e, tx = x + 40 * e, tw = w - 80 * e - der, cy = y + (libre ? 42 : 45) * e;
            if (!libre) p.Fondo(x, y, w, a, 24 * e, .11 * op, null); p.Texto(titulo, 13, 200 * e, x + 14 * e, y + 19 * e, 0, op, DockPropio.Letra.Negra); if (!libre) p.Texto(valor ?? v + " %", 12, 80 * e, x + w - 16 * e, y + 19 * e, 1, .8 * op);
            Zona z = p.Toque(id, tx, cy - 15 * e, tw, 30 * e, null); z.Arrastre = delegate(double t) { poner((int)Math.Round(t * 100)); };
            double g = (5 + 3 * p.Alumbra(id)) * e; p.Fondo(tx, cy - g / 2, tw, g, g / 2, .30 * op, null); if (v > 0) p.Fondo(tx, cy - g / 2, Math.Max(g, tw * v / 100.0), g, g / 2, op, Grafico.Claro ? Acento : null);
            // La bolita marca donde esta el valor; crece un poco al acercar el raton.
            double br = (7 + 1.5 * p.Alumbra(id)) * e, bx = tx + tw * Math.Max(0, Math.Min(100, v)) / 100.0; p.Fondo(bx - br - 1.5 * e, cy - br - .5 * e, 2 * br + 3 * e, 2 * br + 3 * e, br + 1.5 * e, .22 * op, Negro); p.Fondo(bx - br, cy - br, 2 * br, 2 * br, br, op, Grafico.Blanco);
            if (icono != null) p.Boton(id + "-icono", x + 7 * e, cy - 14 * e, 28 * e, 28 * e, 14 * e, 0, op, icono);
            p.Simbolo(menos, 17, x + 21 * e, cy, op); p.Simbolo(mas, 18, tx + tw + 19 * e, cy, op);
        }
        // El mismo mando sale aqui y en el panel de sonido. libre: suelto en el centro de control, con el boton que lleva a ese panel.
        public void PintarSonido(Pincel p, double x, double y, double W, double op, bool libre)
        {
            if (Volumen < 0) { if (!libre) p.Fondo(x, y, W, 66 * e, 24 * e, .11 * op, null); p.Texto("Sin salida de audio", 13, W, x + W / 2, y + 32 * e, .5, .7 * op); return; }
            Mando(p, e, "volumen", Mudo ? "Sonido (silenciado)" : "Sonido", Mudo || Volumen == 0 ? "\uE74F" : "\uE992", "\uE995", Volumen, x, y, W, op, PonerVolumen, delegate { Sonido.Callar(!Mudo); Actualizar(); cambio(); }, null, libre, libre ? 34 * e : 0);
            if (!libre) return; double k = 27 * e, bx = x + W - k - 12 * e, by = y + 42 * e - k / 2; p.Boton("sonido-mas", bx, by, k, k, k / 2, .22, op, delegate { H.Cambiar(Sonidos); }); p.Simbolo(Signos.Salida, 16, bx + k / 2, by + k / 2, op);
        }
        public override void Pintar(double x, double y, double op)
        {
            DeRadio("wifi", "\uE701", "Wi-Fi", Wifi, "ms-settings:network-wifi", 0, x, y, op, Redes.Puesta); RectangleF r = Caja(0, 0, 2, 1);
            if (Wifi != null && Wifi.State == RadioState.On) H.Boton("wifi-mas", x + 54 * e, y + 8 * e, r.Width - 64 * e, r.Height - 16 * e, 20 * e, 0, op, delegate { H.Cambiar(Redes); });
            Aparato ap = Aparatos == null ? null : Aparatos.Find(delegate(Aparato a) { return a.Unido && !a.Usb && a.Nivel >= 0; }); int unidos = Aparatos == null ? 0 : Aparatos.FindAll(delegate(Aparato a) { return a.Unido && !a.Usb; }).Count; DeRadio("bluetooth", "\uE702", "Bluetooth", Azul, "ms-settings:bluetooth", 1, x, y, op, ap != null ? ap.Nivel + " % · " + ap.Nombre : unidos == 1 ? "1 conectado" : unidos > 1 ? unidos + " conectados" : null); Suena(x, y, op);
            Pastilla("portal", Signos.Portal, "Portal", PortalAbierto() ? "Abierto" : "Cerrado", PortalAbierto(), 0, 2, x, y, op, Portal); Redondo("ventanas", Signos.Ventanas, false, 2, 2, x, y, op, Ventanas); Redondo("proyectar", "\uEBC6", false, 3, 2, x, y, op, delegate { H.Cerrar(); Proyectar(); });
            Redondo("tema", Signos.Tema, !Grafico.Claro, 0, 3, x, y, op, Tema); Redondo("recorte", "\uE7A8", false, 1, 3, x, y, op, delegate { H.Cerrar(); Recortar(); }); Pastilla("molestar", "\uE708", "No molestar", null, Aj.NoMolestar, 2, 3, x, y, op, Molestar);
            int f = 4; if (Luz >= 0) Mando(H, e, "brillo", "Pantalla", "\uEC8A", "\uE706", Luz, x, y + Salto * e * f++, Ancho, op, delegate(int v) { if (v == Luz) return; Luz = v; Brillo.Poner(monitor(), v); H.Despertar(); }, null, null, true);
            PintarSonido(H, x, y + Salto * e * f++, Ancho, op, true); PintarAparatos(x, y + Salto * e * f++, op);
            Pastilla("reloj", "\uE916", "Reloj", null, false, 0, f, x, y, op, delegate { H.Cambiar(Reloj); }); Redondo("config", "\uE713", false, 2, f, x, y, op, delegate { H.Cerrar(); Process.Start("ms-settings:"); }); Redondo("mas", "\uE712", false, 3, f, x, y, op, delegate { H.Cambiar(Mas); });
        }
    }
}