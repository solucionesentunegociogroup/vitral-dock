using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DockPropio
{
    // Sonidos propios. No vienen grabados: cada uno se fabrica la primera vez que hace falta y se guarda en la carpeta "sonidos".
    static class Timbres
    {
        public sealed class Familia { public string Id, Nombre; public double Largo, Eco, Cola; public string[] Notas; public Familia(string id, string n, double l, double e, double c, params string[] q) { Id = id; Nombre = n; Largo = l; Eco = e; Cola = c; Notas = q; } }
        public static readonly string[] Cuales = { "aviso", "conectar", "desconectar", "error" };
        // Cada nota: timbre, inicio, frecuencia, fuerza, duracion y lado; las copas llevan ademas cuanto se desliza el tono y su brillo.
        public static readonly Familia[] Todas =
        {
            new Familia("cristal", "Cristal", 1.3, -1, 0, "copa 0 880 1 .30 .5 0 1;copa .10 1318.5 .8 .36 .5 0 1", "copa 0 587.3 .9 .20 .5 -.10 .8;copa .11 880 1 .32 .5 -.06 .8", "copa 0 880 .9 .20 .5 .06 .8;copa .11 587.3 1 .30 .5 .10 .8", "copa 0 392 1 .18 .5 .05 .5;copa .14 369.9 1 .26 .5 .05 .5"),
            new Familia("gota", "Gota", .8, -1, 0, "copa 0 1046.5 1 .09 .5 -.45 .15;copa .13 1396.9 .8 .12 .5 -.45 .15", "copa 0 523.3 1 .08 .5 -.45 .15;copa .09 784 1 .13 .5 -.45 .15", "copa 0 784 1 .08 .5 -.35 .15;copa .09 466.2 1 .13 .5 .30 .15", "copa 0 330 1 .09 .5 -.30 .15;copa .13 294 1 .13 .5 .30 .15"),
            new Familia("suave", "Suave", 1.6, -1, 0, "copa 0 523.3 .9 .45 .5 0 .22;copa .07 659.3 .8 .45 .5 0 .22;copa .14 987.8 .7 .5 .5 0 .22", "copa 0 392 1 .35 .5 0 .22;copa .13 587.3 .9 .45 .5 0 .22", "copa 0 587.3 .9 .35 .5 0 .22;copa .13 392 1 .45 .5 0 .22", "copa 0 293.7 1 .3 .5 0 .22;copa .16 261.6 1 .4 .5 0 .22"),
            new Familia("viento", "Campanas", 1.9, .35, 1.3, "viento 0 1568 .7 .30 .3;viento .07 2093 .6 .32 .7;viento .19 1760 .5 .34 .45;viento .30 2637 .4 .38 .8", "viento 0 1175 .7 .24 .25;viento .08 1568 .7 .28 .5;viento .16 2349 .6 .36 .75", "viento 0 2349 .6 .22 .75;viento .08 1568 .7 .26 .5;viento .16 1175 .7 .34 .25", "viento 0 1109 .8 .2 .4;viento .10 1175 .8 .24 .6;viento .24 1109 .7 .3 .5"),
            new Familia("arpa", "Arpa", 1.7, .30, 1.2, "arpa 0 587.3 .8 .5 .35;arpa .08 740 .8 .5 .5;arpa .16 1174.7 .8 .6 .65", "arpa 0 293.7 .8 .45 .3;arpa .09 440 .8 .5 .5;arpa .18 587.3 .9 .6 .7", "arpa 0 587.3 .8 .4 .7;arpa .09 440 .8 .45 .5;arpa .18 293.7 .9 .6 .3", "arpa 0 220 .9 .35 .45;arpa .02 233.1 .7 .35 .55;arpa .20 185 .9 .45 .5"),
            new Familia("madera", "Madera", 1.0, .14, .5, "madera 0 784 .9 .10 .4;madera .11 1174.7 .9 .13 .6", "madera 0 392 .9 .09 .4;madera .09 523.3 .9 .10 .5;madera .18 784 .9 .13 .6", "madera 0 784 .9 .09 .6;madera .09 523.3 .9 .10 .5;madera .18 392 .9 .13 .4", "madera 0 233 1 .09 .5;madera .13 233 1 .12 .5"),
            new Familia("burbuja", "Burbujas", .9, .18, .6, "burbuja 0 700 .8 .045 .35;burbuja .07 950 .8 .045 .6;burbuja .15 1250 .8 .06 .5", "burbuja 0 340 .9 .05 .35;burbuja .06 480 .8 .045 .6;burbuja .12 660 .8 .045 .4;burbuja .19 900 .8 .06 .6", "burbuja 0 900 .8 .045 .6;burbuja .06 660 .8 .045 .4;burbuja .12 480 .8 .045 .6;burbuja .19 320 .9 .07 .35", "burbuja 0 260 1 .06 .5;burbuja .12 220 1 .08 .5"),
            new Familia("espacio", "Espacio", 2.2, .55, 1.8, "espacio 0 523.3 .6 .30 .3;espacio .05 784 .5 .32 .7;espacio .10 1174.7 .4 .36 .5", "espacio 0 261.6 .7 .28 .3;espacio .08 392 .6 .30 .6;espacio .16 659.3 .5 .36 .7", "espacio 0 659.3 .5 .24 .7;espacio .08 392 .6 .28 .5;espacio .16 261.6 .7 .36 .3", "espacio 0 233 .8 .26 .4;espacio .04 277.2 .6 .28 .6"),
            new Familia("toque", "Toque", .45, .05, .3, "toque 0 880 .8 .030 .45;toque .09 1318.5 .8 .038 .55", "toque 0 440 .9 .026 .45;toque .08 740 .9 .036 .55", "toque 0 740 .9 .026 .55;toque .08 440 .9 .036 .45", "toque 0 220 1 .040 .5;toque .10 208 1 .050 .5")
        };
        public static Familia De(string id) { return Array.Find(Todas, delegate(Familia f) { return f.Id == id; }); }
        static readonly object llave = new object();
        public static string Archivo(string dir, string familia, string cual)
        {
            Familia f = De(familia); string c = Path.Combine(dir, "sonidos"), r = Path.Combine(c, familia + "-" + cual + ".wav");
            lock (llave) { if (File.Exists(r)) return r; Directory.CreateDirectory(c); string n = r + ".nuevo"; new Taller(f).Hacer(n, f.Notas[Array.IndexOf(Cuales, cual)]); File.Move(n, r); return r; }
        }
        sealed class Taller
        {
            const int R = 44100; readonly Familia f; double[] iz, de; Random az; public Taller(Familia f) { this.f = f; }
            void Suma(int s, double v, double lado) { if (s < 0 || s >= iz.Length) return; iz[s] += v * Math.Cos(lado * Math.PI / 2); de[s] += v * Math.Sin(lado * Math.PI / 2); }
            void Copa(int s0, double fr, double v, double dura, double desliza, double brillo)
            {
                double[] razon = { 1, 2.756, 5.404, 8.933 }, peso = { 1, .34 * brillo, .13 * brillo, .05 * brillo };
                for (int k = 0; k < 4; k++) { if (fr * razon[k] > 15000) continue; double caida = dura / (1 + k * 1.5), fase = 0, lado = .5 + .22 * Math.Sin(k * 2.1 + fr); for (int s = s0; s < iz.Length; s++) { double t = (s - s0) / (double)R; fase += 2 * Math.PI * fr * razon[k] * (1 + desliza * Math.Exp(-t * 38)) / R; double x = Math.Sin(fase) * Math.Min(1, t / .004) * Math.Exp(-t / caida) * peso[k] * v; iz[s] += x * (1 - lado); de[s] += x * lado; } }
            }
            // Una cuerda: un golpe de ruido que da vueltas y se va apagando.
            void Cuerda(int s0, int n, double fr, double v, double dura, double lado)
            {
                double largo = R / fr; int N = (int)(largo - .5); double resto = largo - .5 - N, a = 0, m = 0, ant = 0, antes = 0, pierde = Math.Pow(.001, 1 / (fr * dura * 5)); double[] c = new double[N]; for (int i = 0; i < N; i++) { a += (az.NextDouble() * 2 - 1 - a) * .45; c[i] = a; m += a; } for (int i = 0; i < N; i++) c[i] -= m / N;
                for (int s = 0, p = 0; s < n; s++, p = (p + 1) % N) { double x = c[p]; Suma(s0 + s, x * v * 1.7 * Math.Min(1, s / 60.0), lado); double lp = (x + ant) * .5; c[p] = pierde * (lp * (1 - resto) + antes * resto); antes = lp; ant = x; }
            }
            void Nota(string que, double t0, double fr, double v, double dura, double lado)
            {
                int s0 = (int)(t0 * R), n = Math.Min(iz.Length - s0, (int)(R * dura * 7)); if (que == "arpa") { Cuerda(s0, n, fr, v, dura, lado); return; }
                double fase = 0, r1 = 0, r2 = 0; double[] q = { 1, 2.32, 4.25, 6.63 }, w = { 1, .5, .22, .1 };
                for (int s = 0; s < n; s++)
                {
                    double t = s / (double)R, x = 0, g = 2 * Math.PI * fr * t;
                    if (que == "viento") { for (int k = 0; k < 4; k++) if (fr * q[k] < 16000) x += w[k] * Math.Sin(g * q[k] * (1 + .0006 * k)) * Math.Exp(-t / dura * (1 + k)); x *= Math.Min(1, t / .002) * (1 + .18 * Math.Sin(2 * Math.PI * 5.5 * t)); }
                    else if (que == "madera") { x = Math.Sin(g) * Math.Exp(-t / dura) + .32 * Math.Sin(g * 3.93) * Math.Exp(-t / dura * 5) + .10 * Math.Sin(g * 9.2) * Math.Exp(-t / dura * 14); if (t < .012) { r1 += (az.NextDouble() * 2 - 1 - r1) * .3; x += r1 * .5 * (1 - t / .012); } x *= Math.Min(1, t / .0015); }
                    else if (que == "burbuja") { fase += 2 * Math.PI * fr * (1 + .9 * Math.Min(1, t / (dura * 1.6))) / R; x = Math.Sin(fase) * Math.Min(1, t / .005) * Math.Exp(-Math.Pow(t / dura, 1.6)); }
                    else if (que == "espacio") { double e = Math.Min(1, t / .09); e = e * e * (3 - 2 * e) * Math.Exp(-Math.Max(0, t - .09) / dura); x = (Math.Sin(g + Math.Sin(g * 2) * .63 * Math.Exp(-t / dura * 1.5)) + .6 * Math.Sin(g * 1.004) + .22 * Math.Sin(g * 2.003)) * e * .6; }
                    else { fase += 2 * Math.PI * fr * (1 + 1.1 * Math.Exp(-t * 210)) / R; x = Math.Sin(fase) * Math.Exp(-t / dura) * Math.Min(1, t / .001); if (t < .02) { r1 = az.NextDouble() * 2 - 1; r2 += (r1 - r2) * .55; x += (r1 - r2) * .20 * Math.Exp(-t * 420); } }
                    Suma(s0 + s, x * v, lado);
                }
            }
            void EcoCorto() { int[] l = { 1317, 2178, 3397, 5082 }; for (int k = 0; k < 4; k++) for (int s = l[k]; s < iz.Length; s++) { double g = .16 / (1 + k * .4), a = iz[s - l[k]], b = de[s - l[k]]; iz[s] += b * g; de[s] += a * g; } }
            void EcoLargo(double cuanto, double cola)
            {
                int n = iz.Length; double[][] sal = { new double[n], new double[n] }; int[] lp = { 1557, 1617, 1491, 1422 };
                for (int c = 0; c < 2; c++)
                {
                    double[] o = sal[c], uno = c == 0 ? iz : de, otro = c == 0 ? de : iz;
                    foreach (int l0 in lp) { int l = l0 + c * 37; double g = Math.Pow(.001, l / (R * cola)), a = 0; double[] b = new double[l]; for (int s = 0, p = 0; s < n; s++, p = (p + 1) % l) { double y = b[p]; a += (y - a) * .62; b[p] = uno[s] * .5 + otro[s] * .15 + a * g; o[s] += y * .25; } }
                    foreach (int l0 in new[] { 225, 556 }) { int l = l0 + c * 23; double[] b = new double[l]; for (int s = 0, p = 0; s < n; s++, p = (p + 1) % l) { double y = b[p], x = o[s]; o[s] = y - x * .5; b[p] = x + y * .5; } }
                }
                for (int s = 0; s < n; s++) { iz[s] += sal[0][s] * cuanto; de[s] += sal[1][s] * cuanto; }
            }
            public void Hacer(string archivo, string notas)
            {
                int n = (int)(R * f.Largo); iz = new double[n]; de = new double[n]; az = new Random(7);
                foreach (string q in notas.Split(';')) { string[] p = q.Split(' '); double[] v = new double[p.Length]; for (int i = 1; i < p.Length; i++) v[i] = double.Parse(p[i], CultureInfo.InvariantCulture); if (p[0] == "copa") Copa((int)(v[1] * R), v[2], v[3], v[4], v[6], v[7]); else Nota(p[0], v[1], v[2], v[3], v[4], v[5]); }
                if (f.Eco < 0) EcoCorto(); else EcoLargo(f.Eco, f.Cola);
                // Todas suenan igual de fuerte: manda su momento mas fuerte, medido en 60 ms.
                double pico = 1e-9, fuerte = 1e-9, suma = 0; int v60 = R * 6 / 100; double[] e = new double[n]; for (int s = 0; s < n; s++) { pico = Math.Max(pico, Math.Max(Math.Abs(iz[s]), Math.Abs(de[s]))); e[s] = (iz[s] * iz[s] + de[s] * de[s]) / 2; suma += e[s]; if (s >= v60) suma -= e[s - v60]; fuerte = Math.Max(fuerte, suma); }
                double g = Math.Min(.115 / Math.Sqrt(fuerte / v60), .6 / pico), corte = R * .12;
                using (BinaryWriter w = new BinaryWriter(File.Create(archivo)))
                {
                    int b = n * 4; w.Write(0x46464952); w.Write(36 + b); w.Write(0x45564157); w.Write(0x20746d66); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(R); w.Write(R * 4); w.Write((short)4); w.Write((short)16); w.Write(0x61746164); w.Write(b);
                    for (int s = 0; s < n; s++) { double k = g * Math.Min(1, (n - s) / corte) * 32767; w.Write((short)(iz[s] * k)); w.Write((short)(de[s] * k)); }
                }
            }
        }
    }

    // Los sonidos de Windows que cambia Vitral. Antes de tocar uno se apunta el que habia, y al volver a «Los de Windows» o al desinstalar se devuelve.
    static class Esquema
    {
        public static string Raiz = @"AppEvents\Schemes\Apps\.Default\"; // En las pruebas es otra: los de la persona no se tocan.
        static readonly string[][] DeUsb = { new[] { "DeviceConnect", "conectar" }, new[] { "DeviceDisconnect", "desconectar" }, new[] { "DeviceFail", "error" } };
        static readonly string[][] DeAvisos = { new[] { "Notification.Default", "aviso" }, new[] { "Notification.IM", "aviso" }, new[] { "Notification.Mail", "aviso" }, new[] { "Notification.Reminder", "aviso" }, new[] { "Notification.SMS", "aviso" }, new[] { "SystemNotification", "aviso" } };
        public static string[][] Los(bool usb) { return usb ? DeUsb : DeAvisos; }
        static readonly object llave = new object();
        static string Apuntes(string dir) { return Path.Combine(dir, "sonidos", "antes.txt"); }
        static Dictionary<string, string> Leer(string dir) { Dictionary<string, string> d = new Dictionary<string, string>(); string f = Apuntes(dir); if (File.Exists(f)) foreach (string l in File.ReadAllLines(f)) { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); } return d; }
        static void Apuntar(string dir, Dictionary<string, string> d) { Directory.CreateDirectory(Path.Combine(dir, "sonidos")); List<string> l = new List<string>(); foreach (KeyValuePair<string, string> q in d) l.Add(q.Key + "=" + q.Value); File.WriteAllLines(Apuntes(dir), l.ToArray(), Encoding.UTF8); }
        public static string Ahora(string cual) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Raiz + cual + @"\.Current")) return k == null ? null : k.GetValue("", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string; }
        static void Escribir(string cual, string v) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Raiz + cual + @"\.Current")) k.SetValue("", v, v.IndexOf('%') >= 0 ? RegistryValueKind.ExpandString : RegistryValueKind.String); }
        static bool Nuestro(string dir, string v) { return v != null && v.StartsWith(Path.Combine(dir, "sonidos") + "\\", StringComparison.OrdinalIgnoreCase); }
        public static void Poner(string dir, bool usb, string familia)
        {
            if (familia == "") { Devolver(dir, usb); return; }
            lock (llave)
            {
                Dictionary<string, string> antes = Leer(dir); bool nuevo = false; foreach (string[] q in Los(usb)) { string v = Ahora(q[0]); if (!Nuestro(dir, v)) { antes[q[0]] = v ?? "*"; nuevo = true; } } if (nuevo) Apuntar(dir, antes); // Primero queda apuntado y solo entonces se cambia.
                foreach (string[] q in Los(usb)) { string v = Timbres.Archivo(dir, familia, q[1]); if (Ahora(q[0]) != v) Escribir(q[0], v); }
            }
        }
        public static void Devolver(string dir, bool usb)
        {
            lock (llave)
            {
                Dictionary<string, string> antes = Leer(dir); bool habia = false; foreach (string[] q in Los(usb))
                {
                    if (Nuestro(dir, Ahora(q[0]))) // Si la persona lo ha cambiado despues en Windows, manda lo suyo.
                    {
                        string v; if (!antes.TryGetValue(q[0], out v)) using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Raiz + q[0] + @"\.Default")) v = k == null ? "*" : k.GetValue("", "*", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "*";
                        if (v != "*") Escribir(q[0], v); else { Registry.CurrentUser.DeleteSubKeyTree(Raiz + q[0] + @"\.Current", false); using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Raiz + q[0])) if (k != null && k.SubKeyCount == 0 && k.ValueCount == 0) Registry.CurrentUser.DeleteSubKeyTree(Raiz + q[0], false); }
                    }
                    habia |= antes.Remove(q[0]);
                }
                if (habia) if (antes.Count > 0) Apuntar(dir, antes); else File.Delete(Apuntes(dir));
            }
        }
        // Al desinstalar: todo como estaba y sin dejar archivos.
        public static void Quitar(string dir)
        {
            Devolver(dir, true); Devolver(dir, false); string c = Path.Combine(dir, "sonidos"); if (!Directory.Exists(c)) return;
            foreach (string f in Directory.GetFiles(c, "*.wav")) File.Delete(f); if (Directory.GetFileSystemEntries(c).Length == 0) Directory.Delete(c);
        }
    }

    sealed partial class Dock
    {
        static string Casa { get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); } }
        readonly object sonando = new object(); volatile int turnoSonido; public int Sonados; // Sonados: cuantas veces ha tocado sonar, para las pruebas, que van en silencio.
        void PrepararSonidos()
        {
            if (Simulado) Esquema.Raiz = @"Software\VitralDock-Prueba\"; preferencias.Sonar = PonerSonido; preferencias.Oir = Oir;
            string a = aj.Sonidos; if (a != "") ThreadPool.QueueUserWorkItem(delegate { try { Esquema.Poner(Casa, true, a); Esquema.Poner(Casa, false, a); } catch (Exception) { } });
        }
        public void PonerSonido(string id)
        {
            aj.Sonidos = id; aj.Guardar(); if (HojaAbierta) hoja.Despertar();
            int t = ++turnoSonido; ThreadPool.QueueUserWorkItem(delegate { string mal = null; lock (sonando) try { if (t != turnoSonido) return; Esquema.Poner(Casa, true, id); Esquema.Poner(Casa, false, id); } catch (Exception x) { mal = x.Message; } entrada.BeginInvoke((Action)delegate { if (mal != null) Decir("No se pudo cambiar el sonido", mal); else if (t == turnoSonido) Oir("aviso"); }); });
        }
        // Lo que suena ahora de verdad en Windows, sea de Vitral o no.
        public void Oir(string cual)
        {
            Sonados++; string f = null; foreach (bool usb in new[] { true, false }) foreach (string[] q in Esquema.Los(usb)) if (f == null && q[1] == cual) f = Esquema.Ahora(q[0]); if (string.IsNullOrEmpty(f)) return; f = Environment.ExpandEnvironmentVariables(f); if (Simulado || !File.Exists(f)) return;
            try { new System.Media.SoundPlayer(f).Play(); } catch (Exception) { }
        }
        void SonarAviso() { if (aj.Sonidos != "" && !aj.NoMolestar) Oir("aviso"); }
    }

    static partial class Programa
    {
        // Con una copia del registro: ni se oyen ni se cambian los sonidos de la persona.
        static void PruebaSonidos(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; string casa = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); const string P = @"Software\VitralDock-Prueba\", W = @"AppEvents\Schemes\Apps\.Default\"; Func<string, string, string> lee = delegate(string raiz, string n) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(raiz + n + @"\.Current")) return k == null ? "(no hay)" : k.GetValue("", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string; };
            Func<string, string> todo = delegate(string raiz) { string s = ""; foreach (bool u in new[] { true, false }) foreach (string[] q in Esquema.Los(u)) s += q[0] + "=" + lee(raiz, q[0]) + ";"; return s; }; string real = todo(W), copia = null; Action<string> clic = delegate(string id) { h.Cuadro(null); h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Mover(new Point(-9999, -9999)); h.Cuadro(null); };
            en(5000, delegate
            {
                Registry.CurrentUser.DeleteSubKeyTree(P.TrimEnd('\\'), false); foreach (string n in new[] { "DeviceConnect", "DeviceDisconnect", "DeviceFail", "Notification.Default", "Notification.Mail", "SystemNotification" }) using (RegistryKey k = Registry.CurrentUser.CreateSubKey(P + n + @"\.Current")) k.SetValue("", n == "DeviceFail" ? "" : @"%SystemRoot%\media\" + n + ".wav", RegistryValueKind.ExpandString);
                copia = todo(P); log.AppendLine("Prueba aparte: " + (Esquema.Raiz == P)); d.AbrirAjustes(); d.PreferenciasDe.Ir("sonidos");
            });
            en(900, delegate { h.Cuadro(Path.Combine(dir, "sonidos.png")); log.AppendLine("Paquetes " + h.Botones("son-").Count + ", oír " + h.Botones("oir-").Count + ", en " + d.PreferenciasDe.EnSeccion); clic("son-toque"); });
            en(900, delegate { log.AppendLine("Paquete Toque, USB: " + (lee(P, "DeviceConnect") == casa + @"\sonidos\toque-conectar.wav" && lee(P, "DeviceDisconnect").EndsWith("toque-desconectar.wav") && lee(P, "DeviceFail").EndsWith("toque-error.wav")) + ", avisos " + lee(P, "Notification.Default").EndsWith("toque-aviso.wav") + ", suena " + d.Sonados); clic("son-viento"); clic("son-arpa"); });
            en(1200, delegate { Ajustes a = new Ajustes(AppDomain.CurrentDomain.BaseDirectory); log.AppendLine("Dos clics seguidos, queda Arpa: avisos " + (lee(P, "Notification.Default").EndsWith("arpa-aviso.wav") && lee(P, "Notification.IM").EndsWith("arpa-aviso.wav")) + ", USB " + lee(P, "DeviceConnect").EndsWith("arpa-conectar.wav") + ", guardado " + (a.Sonidos == "arpa")); h.Cuadro(Path.Combine(dir, "elegidos.png")); int s = d.Sonados; clic("oir-conectar"); clic("oir-desconectar"); clic("oir-error"); clic("oir-aviso"); log.AppendLine("Los cuatro botones de oír: " + (d.Sonados - s)); clic("son-no"); });
            en(900, delegate { log.AppendLine("Los de Windows: todo como estaba " + (todo(P) == copia) + ", sin apuntes " + !File.Exists(Path.Combine(casa, @"sonidos\antes.txt"))); d.PonerSonido("gota"); });
            en(900, delegate { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(P + @"DeviceConnect\.Current")) k.SetValue("", @"C:\mio.wav"); Esquema.Quitar(casa); log.AppendLine("Al desinstalar: lo cambiado por la persona se queda " + (lee(P, "DeviceConnect") == @"C:\mio.wav") + ", el resto vuelve " + (todo(P).Replace(@"DeviceConnect=C:\mio.wav", @"DeviceConnect=%SystemRoot%\media\DeviceConnect.wav") == copia) + ", sin carpeta " + !Directory.Exists(Path.Combine(casa, "sonidos"))); });
            en(100, delegate { h.Cerrar(); }); en(700, delegate { d.SuperiorDe.Clic("logo"); }); en(500, delegate { Point p = d.SuperiorDe.Sitio("logo"); log.AppendLine("El menú nace del clic: " + (h.Abierta && Math.Abs(h.Fuente.X - p.X) < 2 && Math.Abs(h.Fuente.Y - p.Y) < 2) + " (" + p.X + "," + p.Y + " y " + h.Fuente.X + "," + h.Fuente.Y + ")"); h.Cerrar(); });
            en(100, delegate { System.Diagnostics.Stopwatch r = System.Diagnostics.Stopwatch.StartNew(); double peor = 0; int n = 0; foreach (Timbres.Familia f in Timbres.Todas) foreach (string q in Timbres.Cuales) { double t = r.Elapsed.TotalMilliseconds; string s = Timbres.Archivo(casa, f.Id, q); peor = Math.Max(peor, r.Elapsed.TotalMilliseconds - t); using (System.Media.SoundPlayer p = new System.Media.SoundPlayer(s)) { p.Load(); n++; } } log.AppendLine("Fabricar los " + n + ": " + r.ElapsedMilliseconds + " ms, el que más " + peor.ToString("0") + " ms"); });
            en(100, delegate { Registry.CurrentUser.DeleteSubKeyTree(P.TrimEnd('\\'), false); log.AppendLine("Los de verdad siguen igual: " + (todo(W) == real)); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}
