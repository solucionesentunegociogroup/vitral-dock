using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Lo que un programa pide pintar sobre su boton de la barra de tareas: cuanto lleva hecho y una marca pequena.
    sealed class Senal { public double Parte; public int Estado; public Bitmap Marca; public Textura T; public bool Cambia; } // Estado: 0 nada, 1 sin medida, 2 normal, 4 error, 8 en pausa.

    // Numeros y progreso sobre los iconos del dock.
    sealed partial class Dock
    {
        readonly Dictionary<IntPtr, Senal> senales = new Dictionary<IntPtr, Senal>(); readonly Dictionary<string, DateTimeOffset> vistoEn = new Dictionary<string, DateTimeOffset>(); sealed class Cifra { public Textura T; public int W, H; } readonly Dictionary<string, Cifra> cifras = new Dictionary<string, Cifra>();
        static readonly float[] RojoN = { .93f, .23f, .22f }, Azul = { .04f, .48f, 1f }, Ambar = { 1f, .68f, .16f };
        static bool EsDe(App a, Aviso v)
        {
            if (Igual(a.Aumid, v.AppId) || Igual(a.Nombre, v.App)) return true; if (a.Exe == "" || v.AppId == "") return false; string n = Path.GetFileName(a.Exe); return Igual(Path.GetFileNameWithoutExtension(n), v.AppId) || v.AppId.EndsWith("\\" + n, StringComparison.OrdinalIgnoreCase);
        }
        // Cuenta los avisos que llegaron despues de la ultima vez que se uso la aplicacion.
        void Contar()
        {
            if (avisos == null) return; IntPtr f = Win.GetForegroundWindow(); bool cambia = false; List<Aviso> l = aj.Insignias ? avisos.Lista : new List<Aviso>();
            foreach (App a in apps)
            {
                if (a.Accion != null || a.Grupo != null) continue; if (a.Ventanas.Contains(f)) vistoEn[a.Nombre] = DateTimeOffset.Now; int n = 0;
                foreach (App q in a.Dentro ?? new List<App> { a }) { DateTimeOffset d; bool hay = vistoEn.TryGetValue(q.Nombre, out d); foreach (Aviso v in l) if (EsDe(q, v) && (!hay || v.Hora > d)) n++; } if (a.Numero != n) { a.Numero = n; cambia = true; }
            }
            if (cambia) Despertar();
        }
        void PrepararInsignias() { bandejero.AlSenalar = delegate(IntPtr h, int que, double parte, int estado, Bitmap marca) { try { entrada.BeginInvoke((Action)delegate { Senalado(h, que, parte, estado, marca); }); } catch (InvalidOperationException) { } }; }
        // que: 0 parte, 1 estado, 2 marca.
        void Senalado(IntPtr h, int que, double parte, int estado, Bitmap marca)
        {
            Senal s; if (!senales.TryGetValue(h, out s)) senales[h] = s = new Senal(); if (que == 0) { s.Parte = Math.Max(0, Math.Min(1, parte)); if (s.Estado < 2) s.Estado = 2; } else if (que == 1) { s.Estado = estado; if (estado < 2) s.Parte = 0; } else { if (s.Marca != null) s.Marca.Dispose(); s.Marca = marca; s.Cambia = true; }
            foreach (IntPtr k in new List<IntPtr>(senales.Keys)) if (k != h && Win.GetAncestor(k, 2) == IntPtr.Zero) { Senal q = senales[k]; Grafico.Soltar(ref q.T); if (q.Marca != null) q.Marca.Dispose(); senales.Remove(k); }
            Despertar();
        }
        Senal SenalDe(App a, bool marca) { Senal m = null; foreach (IntPtr h in a.Ventanas) { Senal s; if (senales.TryGetValue(h, out s) && (marca ? s.Marca != null : s.Estado > 0)) { if (m == null || s.Parte > m.Parte) m = s; } } return m; }
        public string InsigniaDe(string n) { int i = Buscar(n); if (i < 0) return "no esta"; Senal p = SenalDe(apps[i], false), m = SenalDe(apps[i], true); return "número " + apps[i].Numero + ", progreso " + (p == null ? "no" : (int)Math.Round(p.Parte * 100) + " % estado " + p.Estado) + ", marca " + (m != null); }
        void PintarInsignias(App a, double cx, double cy, double l, double o)
        {
            if (!aj.Insignias && a.Accion == null || o < .02) return; double k = l / Icono; Senal p = a.Ventanas.Count == 0 ? null : SenalDe(a, false), m = a.Ventanas.Count == 0 ? null : SenalDe(a, true);
            if (p != null)
            {
                double w = l * .70, h = 6 * escala * k, x = cx - w / 2, y = cy + l * .29, q = p.Estado == 1 ? 1 : p.Parte; g.Tono = Grafico.Pozo; g.Pieza(a.Icono, x - 2 * escala, y - 2 * escala, w + 4 * escala, h + 4 * escala, 2, .62 * o, h / 2 + 2 * escala);
                g.Tono = p.Estado == 4 ? RojoN : p.Estado == 8 ? Ambar : Azul; g.Pieza(a.Icono, x, y, Math.Max(h, w * q), h, 2, (p.Estado == 1 ? .55 : 1) * o, Math.Max(1.01, h / 2)); g.Tono = null;
            }
            if (m != null) { if (m.Cambia) { m.Cambia = false; Grafico.Soltar(ref m.T); m.T = g.DesdeImagen(m.Marca); } double t = l * .42; g.Pieza(m.T, cx + l * .56 - t, cy - l * .56, t, t, 0, o, 1); return; }
            if (a.Numero <= 0) return; string s = a.Numero > 99 ? "99+" : a.Numero.ToString(); Cifra c; if (!cifras.TryGetValue(s, out c)) { c = new Cifra(); c.T = Escribir(s, 12, 200, out c.W, out c.H); cifras[s] = c; }
            double z = Math.Min(1.5, Math.Max(.8, k * Icono / (52 * escala))), al = 20 * escala * z, an = Math.Max(al, c.W * z + 9 * escala * z), bx = cx + l * .53 - an, by = cy - l * .55; g.Tono = a == cesta ? Azul : RojoN; g.Pieza(a.Icono, bx, by, an, al, 2, o, al / 2); g.Tono = null; g.Pieza(c.T, bx + (an - c.W * z) / 2, by + (al - c.H * z) / 2, c.W * z, c.H * z, 3, o, 1);
        }
    }

    // La otra mitad: los programas mandan esas ordenes a la ventana que la barra de tareas deja apuntada. Se apunta una propia y lo que no
    // lleva datos ajenos se reenvia al Explorador.
    sealed partial class Bandejero
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);
        const string Cinta = "TaskbandHWND"; IntPtr cinta; Proc procCinta; public Action<IntPtr, int, double, int, Bitmap> AlSenalar; public List<string> Ordenes; // Ordenes: solo en las pruebas.
        void PonerCinta(IntPtr inst)
        {
            procCinta = AtenderCinta; CLASE c = new CLASE(); c.N = Marshal.SizeOf(typeof(CLASE)); c.F = procCinta; c.Inst = inst; c.Nombre = "VitralCinta"; if (RegisterClassEx(ref c) == 0) return; cinta = CreateWindowEx(0x80, "VitralCinta", "", 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            if (cinta != IntPtr.Zero) SetProp(yo, Cinta, cinta);
        }
        void QuitarCinta(IntPtr h) { RemoveProp(h, Cinta); if (cinta != IntPtr.Zero) DestroyWindow(cinta); cinta = IntPtr.Zero; }
        IntPtr AtenderCinta(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            if (m < 0x400 || m >= 0xC000) return DefWindowProc(h, m, w, l); uint n = m - 0x400;
            try
            {
                if (Ordenes != null) lock (Ordenes) Ordenes.Add(n + ":" + (long)l); Action<IntPtr, int, double, int, Bitmap> al = AlSenalar;
                if (al != null) { if (n == 64) al(w, 0, (long)l / 65534.0, 0, null); else if (n == 65) al(w, 1, 0, (int)l, null); else if (n == 79) al(w, 2, 0, 0, l == IntPtr.Zero ? null : Copiar(l)); }
            }
            catch (Exception e) { Fallo = e.Message; }
            if (n != 50 && n != 60 && n != 64 && n != 65 && n != 67 && n != 68 && n != 71 && n != 75) return IntPtr.Zero; IntPtr r = IntPtr.Zero, suya = real == IntPtr.Zero ? IntPtr.Zero : GetProp(real, Cinta); if (suya != IntPtr.Zero) SendMessageTimeout(suya, m, w, l, 2, 1000, out r); return r;
        }
    }

    static partial class Programa
    {
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid c, IntPtr o, uint q, ref Guid i, out IntPtr r);
        // Programa aparte: una ventana que pide progreso y una marca, como hace un navegador al descargar.
        static void VentanaConProgreso(string archivo)
        {
            Form f = new Form(); f.Text = "Progreso de prueba"; f.StartPosition = FormStartPosition.Manual; f.Bounds = new Rectangle(500, 300, 420, 220); int paso = 0; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 1500; IntPtr b = IntPtr.Zero;
            t.Tick += delegate
            {
                paso++; int hr = 0; if (paso == 1) { Guid c = new Guid("56FDF344-FD6D-11D0-958A-006097C9A090"), i = new Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF"); hr = CoCreateInstance(ref c, IntPtr.Zero, 1, ref i, out b); if (hr >= 0) hr = Com.L(b, 3); if (hr >= 0) hr = Com.L(b, 9, (long)f.Handle, 40, 100); }
                else if (paso == 4) hr = Com.L(b, 10, (long)f.Handle, 8); else if (paso == 6) { hr = Com.L(b, 18, (long)f.Handle, (long)SystemIcons.Warning.Handle, 0); Com.L(b, 10, (long)f.Handle, 0); } else if (paso == 9) hr = Com.L(b, 18, (long)f.Handle, 0, 0); else if (paso > 11) { f.Close(); return; } if (hr < 0) File.AppendAllText(archivo, "paso " + paso + ": " + hr.ToString("X") + Environment.NewLine);
            }; t.Start(); Application.Run(f);
        }
        static void PruebaInsignias(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; string mal = Path.Combine(dir, "mal.txt"); Process p = null; d.BandejeroDe.Ordenes = new List<string>(); d.AvisosDe.Solo = "Prueba Vitral";
            Func<string> como = delegate { return d.InsigniaDe(d.NombreDe(p)); }; Action<string> foto = delegate(string s) { d.Cuadro(Path.Combine(dir, s + ".png")); };
            en(5000, delegate { p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--progreso \"" + mal + "\"") { UseShellExecute = false }); }); en(3200, delegate { log.AppendLine("Progreso: " + como()); foto("progreso"); }); en(4400, delegate { log.AppendLine("En pausa: " + como()); foto("pausa"); }); en(3200, delegate { log.AppendLine("Marca: " + como()); foto("marca"); });
            en(4200, delegate { log.AppendLine("Sin nada: " + como()); List<string> l; lock (d.BandejeroDe.Ordenes) l = new List<string>(d.BandejeroDe.Ordenes); log.AppendLine("Órdenes recibidas: " + string.Join(" ", l.GetRange(0, Math.Min(12, l.Count)).ToArray()) + ", fallo <" + d.BandejeroDe.Fallo + ">" + (File.Exists(mal) ? ", " + File.ReadAllText(mal).Trim() : "")); d.Anclar(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), "Windows PowerShell", null); Enviar("Prueba Vitral"); Enviar("Prueba Vitral"); });
            en(7000, delegate { log.AppendLine("Dos avisos de prueba: " + d.InsigniaDe("Windows PowerShell")); foto("avisos"); for (int i = 0; i < enviados; i++) Windows.UI.Notifications.ToastNotificationManager.History.Remove("vitral" + i, "vitral", Remite); }); en(6500, delegate { log.AppendLine("Quitados: " + d.InsigniaDe("Windows PowerShell")); if (!p.HasExited) p.CloseMainWindow(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }

    sealed partial class Dock { public string NombreDe(Process p) { p.Refresh(); foreach (App a in apps) if (a.Ventanas.Contains(p.MainWindowHandle)) return a.Nombre; return ""; } }
}