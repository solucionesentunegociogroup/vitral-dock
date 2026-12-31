using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DockPropio
{
    // Los inalambricos de Razer no le dicen su bateria a Windows: hay que preguntarsela al receptor.
    // Solo se pregunta (orden 07-80, la misma que usa OpenRazer) y solo a los ratones de esta lista. No se cambia nada en el aparato.
    static class Razer
    {
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_Size(out int n, ref Guid g, string d, int f);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List(ref Guid g, string d, char[] b, int n, int f);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string n, uint a, int c, IntPtr s, int m, int f, IntPtr p);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("hid.dll")] static extern bool HidD_SetFeature(IntPtr h, byte[] b, int n);
        [DllImport("hid.dll")] static extern bool HidD_GetFeature(IntPtr h, byte[] b, int n);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(IntPtr h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, byte[] c);

        static readonly string[][] Ratones = { new[] { "007b", "Razer Viper Ultimate" } };
        public static List<string> Caminos(string pid)
        {
            Guid g = new Guid("4d1e55b2-f16f-11cf-88cb-001111000030"); int n; List<string> l = new List<string>(); if (CM_Get_Device_Interface_List_Size(out n, ref g, null, 0) != 0 || n < 2) return l; char[] b = new char[n]; if (CM_Get_Device_Interface_List(ref g, null, b, n, 0) != 0) return l;
            foreach (string s in new string(b).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries)) if (s.ToLowerInvariant().Contains("vid_1532&pid_" + pid)) l.Add(s); return l;
        }
        // Lo que mide su informe de configuracion: el de las ordenes tiene 90 bytes, mas el de cabecera.
        static int Medida(IntPtr h) { IntPtr p; if (!HidD_GetPreparsedData(h, out p)) return 0; byte[] c = new byte[64]; HidP_GetCaps(p, c); HidD_FreePreparsedData(p); return BitConverter.ToUInt16(c, 8); }
        static int Preguntar(IntPtr h, byte orden)
        {
            byte[] m = new byte[91]; m[2] = 0xFF; m[6] = 2; m[7] = 7; m[8] = orden; byte x = 0; for (int i = 3; i < 89; i++) x ^= m[i]; m[89] = x;
            // Los programas de luces le hablan muchas veces por segundo y tapan la respuesta: se mira deprisa y, si no sale, se repite.
            System.Diagnostics.Stopwatch w = new System.Diagnostics.Stopwatch();
            Random azar = new Random(); for (int v = 0; v < 45; v++) // Con esperas desiguales, para no ir al compas de esos programas y chocar siempre.
            {
                if (!HidD_SetFeature(h, m, 91)) { Thread.Sleep(17); continue; } w.Restart(); // Ocupado un instante: se repite.
                while (w.ElapsedMilliseconds < 24) { byte[] r = new byte[91]; if (!HidD_GetFeature(h, r, 91)) break; if (r[7] == 7 && r[8] == orden && r[1] == 2) return r[10]; Thread.Sleep(1); } Thread.Sleep(azar.Next(3, 40));
            }
            return -1;
        }
        // Estos lo dicen por el puerto serie de su receptor.
        static readonly string[][] Otros = { new[] { "052c", "Razer Kraken V3 Pro" } };
        static List<Aparato> ultimos; static DateTime visto; static string habia = "";
        // Se pregunta cada tres minutos, o al enchufar o quitar un receptor. Dormido no contesta: vale lo ultimo que dijo.
        public static List<Aparato> Todos()
        {
            string hay = ""; foreach (string[] q in Ratones) hay += Caminos(q[0]).Count > 0 ? q[0] : "-"; foreach (string[] q in Otros) hay += Caminos(q[0]).Count > 0 ? q[0] : "-";
            if (ultimos != null && hay == habia && (DateTime.UtcNow - visto).TotalSeconds < 180) return ultimos; List<Aparato> l = Leer(), antes = ultimos; bool falta = false;
            foreach (string[] q in Ratones) if (hay.Contains(q[0]) && !l.Exists(delegate(Aparato a) { return a.Nombre == q[1]; })) { falta = true; Aparato v = antes == null ? null : antes.Find(delegate(Aparato a) { return a.Nombre == q[1]; }); l.Add(v ?? new Aparato { Nombre = q[1], Unido = true, Usb = true, Signo = "\uE962" }); }
            foreach (string[] q in Otros) if (hay.Contains(q[0])) { Aparato a = new Aparato { Nombre = q[1], Unido = true, Usb = true, Signo = "\uE7F6" }; Kraken.Leer(a); if (a.Nivel < 0) { falta = true; Aparato v = antes == null ? null : antes.Find(delegate(Aparato o) { return o.Nombre == q[1] && o.Nivel >= 0; }); if (v != null && a.Nota != Kraken.Apagado && (DateTime.UtcNow - Kraken.Dicho).TotalMinutes < 30) a = v; } l.Add(a); }
            habia = hay; visto = falta ? DateTime.UtcNow.AddSeconds(-160) : DateTime.UtcNow; return ultimos = l;
        }
        static List<Aparato> Leer()
        {
            List<Aparato> l = new List<Aparato>();
            foreach (string[] q in Ratones)
                foreach (string s in Caminos(q[0]))
                {
                    IntPtr h = CreateFile(s, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == (IntPtr)(-1)) continue;
                    try { if (Medida(h) != 91) continue; int n = Preguntar(h, 0x80); if (n > 0) { Aparato a = new Aparato(); a.Nombre = q[1]; a.Nivel = (int)Math.Round(n / 2.55); a.Unido = a.Usb = true; a.Signo = "\uE962"; a.Cargando = Preguntar(h, 0x84) == 1; l.Add(a); break; } }
                    finally { CloseHandle(h); }
                }
            return l;
        }
        // Kraken V3 Pro: una sola pregunta de lectura (orden 24), documentada por immortalbob/razer-peripherals-protocol, OmaKraken y battery-hub. Nunca se le manda otra cosa.
        public static class Kraken
        {
            public const string Apagado = "Apagados o fuera de alcance"; public static DateTime Dicho;
            static string Puerto()
            {
                string[] vivos = System.IO.Ports.SerialPort.GetPortNames();
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB"))
                    if (k != null) foreach (string n in k.GetSubKeyNames()) if (n.StartsWith("VID_1532&PID_052C", StringComparison.OrdinalIgnoreCase)) using (Microsoft.Win32.RegistryKey j = k.OpenSubKey(n))
                        foreach (string i in j.GetSubKeyNames()) using (Microsoft.Win32.RegistryKey d = j.OpenSubKey(i + @"\Device Parameters")) { string p = d == null ? null : d.GetValue("PortName") as string; if (p != null && Array.IndexOf(vivos, p) >= 0) return p; }
                return null;
            }
            static bool Hay(string nombre) { System.Diagnostics.Process[] l = System.Diagnostics.Process.GetProcesses(); bool si = false; foreach (System.Diagnostics.Process p in l) { try { si |= p.ProcessName.StartsWith(nombre, StringComparison.OrdinalIgnoreCase); } catch (Exception) { } p.Dispose(); } return si; }
            public static bool Entender(byte[] b, int n, Aparato a)
            {
                for (int i = 0; i + 31 <= n; i++) if (b[i] == 4 && b[i + 1] == 0x0E && b[i + 2] == 0x1C && b[i + 3] == 1 && b[i + 4] == 0xF3 && b[i + 5] == 0xFF && b[i + 6] == 0 && b[i + 7] == 2 && b[i + 9] == 0x24 && b[i + 13] <= 100) { a.Nivel = b[i + 13]; a.Cargando = (b[i + 10] & 4) != 0; return true; } return false;
            }
            public static void Leer(Aparato a)
            {
                string p = Puerto(); if (p == null) return; if (Hay("Razer Synapse")) { a.Nota = "La usa Razer Synapse"; return; } // Si Synapse esta abierto, el puerto es suyo.
                try
                {
                    using (System.IO.Ports.SerialPort s = new System.IO.Ports.SerialPort(p, 9600))
                    {
                        s.DtrEnable = s.RtsEnable = true; s.WriteTimeout = 500; s.Open(); byte[] m = new byte[28], b = new byte[256]; m[0] = 1; m[1] = 0xF3; m[2] = 0xFF; m[3] = 0x18; m[4] = 2; m[5] = 0x20; m[6] = 0x24;
                        for (int v = 0; v < 2 && a.Nivel < 0; v++)
                        {
                            s.DiscardInBuffer(); s.Write(m, 0, 28); int n = 0; System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
                            while (w.ElapsedMilliseconds < 700) { int k = Math.Min(s.BytesToRead, b.Length - n); if (k > 0) { n += s.Read(b, n, k); if (Entender(b, n, a)) { Dicho = DateTime.UtcNow; break; } } Thread.Sleep(15); }
                        }
                    }
                    if (a.Nivel < 0) a.Nota = Apagado;
                }
                catch (UnauthorizedAccessException) { a.Nota = Hay("SignalRgb") ? "Quizá la usa SignalRGB" : "La usa otro programa"; }
                catch (IOException) { } catch (TimeoutException) { } catch (InvalidOperationException) { }
            }
        }
        public static string Prueba() { StringBuilder s = new StringBuilder(); foreach (string p in Caminos("007b")) { IntPtr h = CreateFile(p, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == (IntPtr)(-1)) { s.AppendLine("cerrado"); continue; } int m = Medida(h); s.AppendLine("informe " + m + (m == 91 ? ", batería " + Preguntar(h, 0x80) + " de 255, cargando " + Preguntar(h, 0x84) : "")); CloseHandle(h); } return s.ToString(); }
    }
}
