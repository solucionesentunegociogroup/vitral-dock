using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // Lo que esta pasando ahora y se cuenta en la barra de arriba: temporizador, cronometro y avisos cortos (algo copiado, unos auriculares que se conectan).
    // Es a la vez los datos y el panel del reloj.
    sealed class Vivo : Contenido
    {
        readonly double e; readonly Action cambio; readonly System.Windows.Forms.Timer tic = new System.Windows.Forms.Timer(); readonly Stopwatch crono = new Stopwatch(); readonly Muelle marca = new Muelle(0, 380, 39);
        DateTime fin; double resto = 300; public double Total = 300; public int Marcha; public bool EnCrono; readonly List<double> vueltas = new List<double>(); // Marcha: 0 parado, 1 corre, 2 en pausa.
        public Action Acaba; public string Dicho = "", Icono = "", Abre = ""; public int Nivel = -1; DateTime hasta;
        static readonly float[] Acento = { .04f, .48f, 1f };
        public Vivo(double escala, Action cambio) { e = escala; this.cambio = cambio; tic.Tick += delegate { Tic(); }; }

        public double Queda { get { return Marcha == 1 ? Math.Max(0, (fin - DateTime.UtcNow).TotalSeconds) : resto; } }
        public bool ConCrono { get { return crono.IsRunning; } }
        public bool Cuenta { get { return Marcha > 0 || crono.IsRunning; } }
        public bool Destello { get { return Dicho != ""; } }
        public bool Quieto { get { return Marcha == 2 || Marcha == 0 && !crono.IsRunning; } }
        // El temporizador manda sobre el cronometro si van los dos.
        public string Tiempo { get { return Marcha > 0 ? Musica.Reloj(Math.Ceiling(Queda)) : Musica.Reloj(Math.Floor(crono.Elapsed.TotalSeconds)); } }
        public double Parte { get { return Marcha > 0 ? Queda / Math.Max(1, Total) : crono.Elapsed.TotalSeconds % 60 / 60; } }

        void Tic()
        {
            DateTime n = DateTime.UtcNow; bool acaba = Marcha == 1 && n >= fin; if (acaba) { Marcha = 0; resto = Total; }
            if (Dicho != "" && n >= hasta) Dicho = ""; Programar(); Repintar(); if (acaba && Acaba != null) Acaba();
        }
        bool Mirando { get { return H != null && H.Abierta && H.Actual == this; } }
        void Repintar() { cambio(); if (Mirando) H.Despertar(); }
        // Solo despierta cuando algo va a cambiar en pantalla.
        void Programar()
        {
            tic.Stop(); double ms = double.MaxValue; if (Marcha == 1) ms = (fin - DateTime.UtcNow).TotalMilliseconds % 1000 + 12;
            if (crono.IsRunning) ms = Math.Min(ms, Mirando && EnCrono ? 100 : 1000 - crono.ElapsedMilliseconds % 1000 + 12); if (Dicho != "") ms = Math.Min(ms, (hasta - DateTime.UtcNow).TotalMilliseconds + 5);
            if (ms < 1e8) { tic.Interval = Math.Max(12, (int)ms); tic.Start(); }
        }
        // Un aviso corto en la pildora. abre: el panel al que lleva si se pulsa.
        public void Decir(string icono, string texto, int nivel, string abre, double segundos = 2.6) { Icono = icono; Dicho = texto; Nivel = nivel; Abre = abre; hasta = DateTime.UtcNow.AddSeconds(segundos); Programar(); cambio(); }

        public void Poner(double s) { Total = resto = Math.Max(60, Math.Min(12 * 3600, s)); if (Marcha == 2) Marcha = 0; Repintar(); }
        public void Empezar() { EnCrono = false; if (Marcha == 1) return; if (Marcha == 0) resto = Total; fin = DateTime.UtcNow.AddSeconds(resto); Marcha = 1; Programar(); Repintar(); }
        public void Pausar() { if (Marcha != 1) return; resto = Queda; Marcha = 2; Programar(); Repintar(); }
        public void Cancelar() { Marcha = 0; resto = Total; Programar(); Repintar(); }
        public void Sumar(double s) { if (Marcha == 0) { Poner(Total + s); return; } double q = Queda + s; Total = Math.Max(Total, q); resto = q; if (Marcha == 1) fin = DateTime.UtcNow.AddSeconds(q); Programar(); Repintar(); }
        public void Cronometrar() { if (crono.IsRunning) crono.Stop(); else crono.Start(); Programar(); Repintar(); }
        public void Reiniciar() { crono.Reset(); vueltas.Clear(); Programar(); Repintar(); }
        void Vuelta() { double t = crono.Elapsed.TotalSeconds; foreach (double v in vueltas) t -= v; vueltas.Add(t); Repintar(); }
        void Principal() { if (EnCrono) Cronometrar(); else if (Marcha == 1) Pausar(); else Empezar(); }
        void Paso_(int d) { double m = Math.Round(Total / 60); Poner(60 * (d > 0 ? m < 10 ? m + 1 : (Math.Floor(m / 5) + 1) * 5 : m <= 10 ? m - 1 : (Math.Ceiling(m / 5) - 1) * 5)); }

        public override double Ancho { get { return 332 * e; } }
        public override double Alto { get { return 372 * e; } }
        public override void AlAbrir() { if (Marcha == 0 && crono.IsRunning) EnCrono = true; else if (Marcha > 0) EnCrono = false; marca.Fijar(EnCrono ? 1 : 0); Programar(); }
        public override bool Paso(double dt) { marca.Meta = EnCrono ? 1 : 0; return marca.Paso(dt); }
        public override void Rueda(int d) { if (!EnCrono && Marcha == 0) Paso_(d); }
        public override void Tecla(Keys k)
        {
            if (k == Keys.Space || k == Keys.Enter) Principal(); else if (k == Keys.Left || k == Keys.Right || k == Keys.Tab) { EnCrono = !EnCrono; Programar(); }
            else if (!EnCrono && Marcha == 0 && (k == Keys.Up || k == Keys.Down)) Paso_(k == Keys.Up ? 1 : -1); else if (k == Keys.Back || k == Keys.Delete) { if (EnCrono) Reiniciar(); else Cancelar(); }
        }
        void Pieza(string id, string t, double x, double y, double w, double op, float[] tono, Action f) { double h = 40 * e; if (tono != null) H.Fondo(x, y, w, h, h / 2, op, tono); H.Boton(id, x, y, w, h, h / 2, tono == null ? .13 : 0, op, f); H.Texto(t, 13.5, w - 16 * e, x + w / 2, y + h / 2, .5, op); }
        public override void Pintar(double x, double y, double op)
        {
            double m = 16 * e, W = Ancho - 2 * m, h = 32 * e, cx = x + Ancho / 2, cy = y + 150 * e, r = 78 * e; x += m;
            H.Fondo(x, y + m, W, h, h / 2, .11 * op, null); H.Fondo(x + 3 * e + marca.X * (W / 2 - 3 * e), y + m + 3 * e, W / 2 - 3 * e, h - 6 * e, h / 2 - 3 * e, .20 * op, null);
            H.Boton("pestana-tempo", x, y + m, W / 2, h, h / 2, 0, op, delegate { EnCrono = false; Programar(); }); H.Texto("Temporizador", 12.5, W / 2, x + W / 4, y + m + h / 2, .5, op);
            H.Boton("pestana-crono", x + W / 2, y + m, W / 2, h, h / 2, 0, op, delegate { EnCrono = true; Programar(); }); H.Texto("Cronómetro", 12.5, W / 2, x + W * .75, y + m + h / 2, .5, op);
            H.Anillo(cx, cy, r, 8 * e, 1, .16 * op, null); double by = y + 316 * e, medio = (W - 10 * e) / 2, fy = y + 264 * e, fh = 32 * e; float[] tono = EnCrono ? Tinte.Verde : Tinte.Naranja;
            if (EnCrono)
            {
                double s = crono.Elapsed.TotalSeconds; if (s > 0) H.Anillo(cx, cy, r, 8 * e, Math.Max(.002, s % 60 / 60), op, tono); TimeSpan t = TimeSpan.FromSeconds(s);
                H.Texto(s >= 3600 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss\,f"), 33, 2 * r, cx, cy - 2 * e, .5, op); H.Texto(crono.IsRunning ? "Contando" : s > 0 ? "En pausa" : "Listo", 11.5, 2 * r, cx, cy + 28 * e, .5, .6 * op);
                for (int i = 0; i < 3 && i < vueltas.Count; i++) { int n = vueltas.Count - 1 - i; double w = (W - 12 * e) / 3, vx = x + i * (w + 6 * e); H.Fondo(vx, fy, w, fh, fh / 2, .10 * op, null); H.Texto((n + 1) + "ª  " + TimeSpan.FromSeconds(vueltas[n]).ToString(@"m\:ss\,f"), 11.5, w - 10 * e, vx + w / 2, fy + fh / 2, .5, .9 * op); }
                if (vueltas.Count == 0) H.Texto("Las vueltas se apuntan aquí", 12, W, cx, fy + fh / 2, .5, .5 * op);
                bool va = crono.IsRunning; Pieza("izquierda", va ? "Vuelta" : "Reiniciar", x, by, medio, op * (va || s > 0 ? 1 : .5), null, delegate { if (crono.IsRunning) Vuelta(); else Reiniciar(); }); Pieza("principal", va ? "Parar" : s > 0 ? "Seguir" : "Empezar", x + medio + 10 * e, by, medio, op, va ? Tinte.Rojo : Acento, Principal); return;
            }
            double q = Queda, b = 34 * e; H.Anillo(cx, cy, r, 8 * e, Marcha == 0 ? 1 : Math.Max(.002, q / Math.Max(1, Total)), (Marcha == 2 ? .55 : 1) * op, tono);
            H.Texto(Musica.Reloj(Math.Ceiling(q)), 35, 2 * r, cx, cy - 2 * e, .5, op); H.Texto(Marcha == 2 ? "En pausa" : "Hasta " + DateTime.Now.AddSeconds(q).ToString("t"), 11.5, 2 * r - 24 * e, cx, cy + 28 * e, .5, .6 * op);
            if (Marcha == 0)
            {
                H.Boton("menos", x + 4 * e, cy - b / 2, b, b, b / 2, .12, op, delegate { Paso_(-1); }); H.Simbolo("\uE738", 13, x + 4 * e + b / 2, cy, op); H.Boton("mas", x + W - 4 * e - b, cy - b / 2, b, b, b / 2, .12, op, delegate { Paso_(1); }); H.Simbolo("\uE710", 13, x + W - 4 * e - b / 2, cy, op);
                int[] l = { 1, 5, 10, 15, 25, 45 }; double hueco = 6 * e, w = (W - 5 * hueco) / 6; for (int i = 0; i < 6; i++) { int n = l[i]; bool si = Total == n * 60; double fx = x + i * (w + hueco); if (si) H.Fondo(fx, fy, w, fh, fh / 2, .9 * op, tono); H.Boton("min" + n, fx, fy, w, fh, fh / 2, si ? 0 : .11, op, delegate { Poner(n * 60); }); H.Texto(n.ToString(), 13, w, fx + w / 2, fy + fh / 2, .5, op); }
                Pieza("principal", "Empezar", x, by, W, op, Acento, Principal); return;
            }
            { int[] l = { 1, 5, 10 }; double hueco = 6 * e, w = (W - 2 * hueco) / 3; for (int i = 0; i < 3; i++) { int n = l[i]; double fx = x + i * (w + hueco); H.Boton("suma" + n, fx, fy, w, fh, fh / 2, .11, op, delegate { Sumar(n * 60); }); H.Texto("+" + n + " min", 12.5, w, fx + w / 2, fy + fh / 2, .5, op); } }
            Pieza("izquierda", "Cancelar", x, by, medio, op, null, Cancelar); Pieza("principal", Marcha == 1 ? "Pausar" : "Seguir", x + medio + 10 * e, by, medio, op, Marcha == 1 ? Tinte.Naranja : Acento, Principal);
        }
    }

    // Aparatos Bluetooth y su bateria, tal como los tiene apuntados Windows.
    sealed class Aparato { public string Nombre = "", Signo = "", Nota = ""; /* Nota: por que no se sabe su bateria. */ public int Nivel = -1; public bool Unido, Suena, Usb, Cargando; }
    unsafe static class Aparatos
    {
        [StructLayout(LayoutKind.Sequential)] struct Llave { public Guid G; public uint N; public Llave(string g, uint n) { G = new Guid(g); N = n; } }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int n, string f, uint q);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string f, char[] b, int n, uint q);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint d, string id, uint q);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint d, ref Llave k, out uint tipo, byte[] b, ref int n, uint q);
        static Llave bateria = new Llave("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2), unido = new Llave("83DA6326-97A6-4088-9453-A1923F573B29", 15), caja = new Llave("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C", 2), nombre = new Llave("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
        static byte[] Leer(uint d, ref Llave k) { uint t; int n = 0; CM_Get_DevNode_PropertyW(d, ref k, out t, null, ref n, 0); if (n <= 0 || n > 4096) return null; byte[] b = new byte[n]; return CM_Get_DevNode_PropertyW(d, ref k, out t, b, ref n, 0) == 0 ? b : null; }
        public static List<Aparato> Todos()
        {
            Dictionary<Guid, Aparato> l = new Dictionary<Guid, Aparato>();
            foreach (string f in new[] { "BTHENUM", "BTHLE", "BTHLEDEVICE" })
            {
                int n; if (CM_Get_Device_ID_List_SizeW(out n, f, 0x101) != 0 || n < 2) continue; char[] c = new char[n]; if (CM_Get_Device_ID_ListW(f, c, n, 0x101) != 0) continue;
                foreach (string id in new string(c).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    uint d; if (CM_Locate_DevNodeW(out d, id, 0) != 0) continue; byte[] g = Leer(d, ref caja); if (g == null || g.Length != 16) continue; Guid k = new Guid(g); if (k == Guid.Empty || k == new Guid("00000000-0000-0000-ffff-ffffffffffff")) continue;
                    Aparato a; if (!l.TryGetValue(k, out a)) l[k] = a = new Aparato(); byte[] b = Leer(d, ref bateria); if (b != null && b.Length > 0 && b[0] <= 100) a.Nivel = Math.Max(a.Nivel, b[0]); b = Leer(d, ref unido); if (b != null && b.Length > 0 && b[0] != 0) a.Unido = true;
                    string s = id.ToUpperInvariant(); if (s.Contains("{0000110B") || s.Contains("{0000111E") || s.Contains("{00001108")) a.Suena = true;
                    if (s.Contains("\\DEV_")) { b = Leer(d, ref nombre); if (b != null) a.Nombre = Encoding.Unicode.GetString(b).TrimEnd('\0'); }
                }
            }
            List<Aparato> r = new List<Aparato>(l.Values); r.RemoveAll(delegate(Aparato a) { return a.Nombre == ""; }); return r;
        }
    }

    sealed partial class Dock
    {
        Vivo vivo; readonly System.Windows.Forms.Timer oidos = new System.Windows.Forms.Timer(); List<Aparato> aparatos; readonly HashSet<string> flojos = new HashSet<string>(); System.Media.SoundPlayer timbre; bool mirandoOidos; public bool SinMirar; // En las pruebas.
        public Vivo VivoDe { get { return vivo; } } public List<Aparato> AparatosDe { get { return aparatos; } }
        void PrepararVivo()
        {
            vivo = new Vivo(escala, delegate { Arribas(); }); centroControl.Reloj = vivo; centroControl.Conectados = new Conectados(escala, centroControl, MirarOidos);
            vivo.Acaba = delegate { double s = vivo.Total; Alarma(); Recordar("Se acabó el tiempo", "Temporizador de " + Largo(s), delegate(int i) { Callarse(); if (i == 0) { vivo.Poner(300); vivo.Empezar(); } }, "Repetir en 5 min", "Detener"); };
            porta.Copiado = delegate(Ficha f) { if (aj.Destellos && !cerrando) vivo.Decir(f.Archivos != null ? "\uE8B7" : f.Png != null ? "\uEB9F" : "\uE8C8", f.Archivos != null ? f.Archivos.Length == 1 ? "Archivo copiado" : f.Archivos.Length + " archivos copiados" : f.Png != null ? "Imagen copiada" : "Copiado", -1, "copiado", 1.8); };
            oidos.Interval = 3000; oidos.Tick += delegate { oidos.Interval = 20000; MirarOidos(); }; oidos.Start();
        }
        static string Largo(double s) { int h = (int)s / 3600, m = (int)Math.Round(s % 3600 / 60); return (h > 0 ? h + " h" + (m > 0 ? " " : "") : "") + (m > 0 || h == 0 ? m + " min" : ""); }
        void Alarma() { if (Simulado) return; try { string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Media\Alarm01.wav"); if (timbre == null) timbre = new System.Media.SoundPlayer(f); timbre.PlayLooping(); System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 45000; t.Tick += delegate { t.Dispose(); Callarse(); }; t.Start(); } catch (Exception) { System.Media.SystemSounds.Exclamation.Play(); } }
        void Callarse() { if (timbre != null) timbre.Stop(); }
        // Aviso propio que se queda hasta que se atiende. al recibe el boton pulsado, o -1 si se cierra.
        public Aviso Recordar(string titulo, string texto, Action<int> al, params string[] botones)
        {
            Aviso a = new Aviso(); a.Id = dichos--; a.App = Programa.Nombre; a.Titulo = titulo; avisos.Renglones(texto, a.Lineas); a.Urgente = true; a.Botones.AddRange(botones); a.Propio = al; emergentes.Anadir(a); AbrirGlobo(); return a;
        }
        void MirarOidos()
        {
            if (mirandoOidos || cerrando || SinMirar) return; mirandoOidos = true; ThreadPool.QueueUserWorkItem(delegate { List<Aparato> l = null; try { l = Aparatos.Todos(); } catch (Exception) { } try { if (l != null) l.AddRange(Razer.Todos()); } catch (Exception) { } AlVolver(delegate { mirandoOidos = false; if (l != null && !SinMirar) Oidos(l); }); });
        }
        // Compara con la vez anterior: solo cuenta lo que se acaba de conectar, y una vez cuando le queda poca bateria.
        public void Oidos(List<Aparato> l)
        {
            List<Aparato> antes = aparatos; aparatos = l; centroControl.Aparatos = l; if (HojaAbierta && (hoja.Actual == centroControl || hoja.Actual == mezclador || hoja.Actual is Conectados)) hoja.Despertar(); if (antes == null || !aj.Destellos) return;
            foreach (Aparato a in l)
            {
                if (!a.Unido) { flojos.Remove(a.Nombre); continue; } bool ya = antes.Exists(delegate(Aparato q) { return q.Nombre == a.Nombre && q.Unido; });
                if (!ya) vivo.Decir(a.Suena ? "\uE7F6" : "\uE702", a.Nombre, a.Nivel, a.Suena ? "sonido" : "control", 4); if (a.Nivel < 0 || a.Nivel > 25) flojos.Remove(a.Nombre); else if (a.Nivel <= 15 && !a.Cargando && flojos.Add(a.Nombre)) Decir(a.Nombre, "Le queda un " + a.Nivel + " % de batería.");
            }
        }
    }

    static partial class Programa
    {
        // Temporizador, cronometro y pildora. No suena, no copia nada y los auriculares son inventados.
        static void PruebaVivo(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe, g = d.GloboDe; Superior s = d.SuperiorDe; Vivo v = d.VivoDe; Action<string> clic = delegate(string id) { h.Cuadro(null); h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Mover(new Point(-9999, -9999)); }; Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); }; Action<string> barra = delegate(string n) { s.Cuadro(Path.Combine(dir, n + ".png")); }; Rectangle panel = Rectangle.Empty; int tics = 0;
            en(5000, delegate { d.PulsaArriba("control", 0); }); en(900, delegate { foto("centro"); clic("reloj"); }); en(900, delegate { panel = h.PanelDe; foto("tempo"); log.AppendLine("Desde el centro de control: " + (h.Abierta && h.Actual == v)); clic("min10"); log.AppendLine("Elegir 10: " + v.Queda); clic("mas"); log.AppendLine("Más: " + v.Queda); clic("menos"); clic("menos"); log.AppendLine("Dos menos: " + v.Queda); clic("principal"); });
            en(2150, delegate { log.AppendLine("A los 2 s: " + v.Tiempo + ", mismo panel " + (h.PanelDe == panel)); foto("corre"); barra("barra-corre"); clic("suma1"); log.AppendLine("Uno más: " + v.Tiempo); clic("principal"); }); en(1500, delegate { log.AppendLine("En pausa: " + v.Tiempo + ", marcha " + v.Marcha); foto("pausa"); clic("izquierda"); log.AppendLine("Cancelar: " + v.Marcha + ", en la barra " + v.Cuenta); clic("pestana-crono"); clic("principal"); });
            en(1300, delegate { clic("izquierda"); }); en(700, delegate { foto("crono"); log.AppendLine("Cronómetro: " + v.Tiempo + ", corre " + v.ConCrono + ", mismo panel " + (h.PanelDe == panel)); h.Cerrar(); }); en(900, delegate { barra("barra-crono"); s.Clic("cuenta"); }); en(800, delegate { log.AppendLine("Desde la barra: " + (h.Abierta && h.Actual == v && v.EnCrono)); v.Cronometrar(); v.Reiniciar(); h.Cerrar(); });
            en(600, delegate { v.Decir("\uE8C8", "Copiado", -1, "copiado", 1.8); }); en(500, delegate { barra("copiado"); log.AppendLine("Copiado: en la barra " + s.Tiene("destello")); }); en(2200, delegate { s.Cuadro(null); log.AppendLine("Pasado un rato: " + s.Tiene("destello")); List<Aparato> a = new List<Aparato>(); a.Add(new Aparato { Nombre = "Auriculares de prueba", Nivel = 80, Suena = true }); d.Oidos(a); a = new List<Aparato>(); a.Add(new Aparato { Nombre = "Auriculares de prueba", Nivel = 80, Suena = true, Unido = true }); d.Oidos(a); });
            en(600, delegate { barra("auriculares"); log.AppendLine("Se conectan unos: <" + v.Dicho + "> " + v.Nivel); v.Poner(60); v.Empezar(); }); en(500, delegate { barra("dos"); v.Sumar(-58); }); en(2600, delegate { log.AppendLine("Al acabar: marcha " + v.Marcha + ", aviso " + (g.Abierta ? d.EmergentesDe.Resumen : "ninguno")); g.Cuadro(Path.Combine(dir, "aviso.png")); });
            en(7000, delegate { log.AppendLine("Sigue a la vista: " + (g.Abierta && d.EmergentesDe.Urgentes.Count == 1)); List<string> l = g.Botones("accion"); g.Mover(g.Sitio(l[l.Count - 1])); g.Cuadro(null); g.Pulsar(); g.Levantar(MouseButtons.Left); }); en(900, delegate { log.AppendLine("Detener: aviso abierto " + g.Abierta + ", marcha " + v.Marcha); tics = s.Cuadros; });
            en(4000, delegate { log.AppendLine("Quieta, la barra se redibuja " + (s.Cuadros - tics) + " veces en 4 s"); Stopwatch r = Stopwatch.StartNew(); List<Aparato> l = Aparatos.Todos(); log.AppendLine("Aparatos de este equipo: " + l.Count + ", conectados " + l.FindAll(delegate(Aparato a) { return a.Unido; }).Count + ", con batería " + l.FindAll(delegate(Aparato a) { return a.Nivel >= 0; }).Count + ", tarda " + r.ElapsedMilliseconds + " ms"); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}
