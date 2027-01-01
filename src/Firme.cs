using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // Lo que mantiene al dock en pie: guardar sin perder nada, apuntar los fallos y volver a nacer si no queda otra.
    static class Firme
    {
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint c);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Llamar(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        public const uint SinTarjeta = 0xE0000010, SinRespuesta = 0xE0000011, Seguidos = 0xE0000012; const string Cuenta = "VITRAL_CAIDAS";

        // Se escribe aparte y se cambia de golpe: si se va la luz a medias, queda el de antes entero.
        static readonly Dictionary<string, KeyValuePair<string, DateTime>> guardado = new Dictionary<string, KeyValuePair<string, DateTime>>(StringComparer.OrdinalIgnoreCase); // Lo ultimo que se escribio: repetirlo solo cuesta disco.
        public static void Guardar(string archivo, string[] l)
        {
            string todo = string.Join("\n", l); KeyValuePair<string, DateTime> g; lock (guardado) if (guardado.TryGetValue(archivo, out g) && g.Key == todo && File.Exists(archivo) && File.GetLastWriteTimeUtc(archivo) == g.Value) return;
            Escribe(archivo, l); lock (guardado) guardado[archivo] = new KeyValuePair<string, DateTime>(todo, File.GetLastWriteTimeUtc(archivo));
        }
        static void Escribe(string archivo, string[] l)
        {
            string n = archivo + ".nuevo"; byte[] b = new UTF8Encoding(true).GetPreamble(), t = Encoding.UTF8.GetBytes(string.Join("\r\n", l) + (l.Length > 0 ? "\r\n" : ""));
            using (FileStream f = new FileStream(n, FileMode.Create, FileAccess.Write, FileShare.None)) { f.Write(b, 0, b.Length); f.Write(t, 0, t.Length); f.Flush(true); }
            for (int i = 0; ; i++) try { if (File.Exists(archivo)) File.Replace(n, archivo, archivo + ".antes", true); else File.Move(n, archivo); return; }
                catch (IOException) { if (i == 5) throw; Thread.Sleep(20); } // Un antivirus puede tenerlo abierto un instante.
        }
        static bool Sano(string f) { try { byte[] b = File.ReadAllBytes(f); return b.Length > 3 && Array.IndexOf(b, (byte)0) < 0; } catch (IOException) { return false; } }
        // Un apagon puede dejarlo vacio o lleno de ceros: entonces vale la copia anterior.
        public static string[] Leer(string archivo) { string a = archivo + ".antes"; if (Sano(archivo) || !File.Exists(a) || !Sano(a)) return File.ReadAllLines(archivo); try { File.Copy(a, archivo, true); } catch (Exception) { } Escribir("Estaba dañado " + Path.GetFileName(archivo) + ": se recupera la copia anterior."); return File.ReadAllLines(a); }
        public static bool Hay(string archivo) { return Sano(archivo) || Sano(archivo + ".antes"); }

        static readonly Queue<int> fallos = new Queue<int>(); static string ultimo = ""; static int repetido;
        // Un fallo suelto se apunta y se sigue. Muchos seguidos quieren decir que no se va a arreglar solo.
        public static void Apuntar(Exception x)
        {
            lock (fallos)
            {
                string t = x.ToString(); if (t != ultimo) { repetido = 0; ultimo = t; } if (++repetido <= 3) Escribir(t);
                if (Grafico.SeFue()) Renacer(SinTarjeta, "La tarjeta gráfica se reinició.");
                int n = Environment.TickCount; fallos.Enqueue(n); while (fallos.Count > 0 && n - fallos.Peek() > 10000) fallos.Dequeue(); if (fallos.Count > 60) Renacer(Seguidos, "Demasiados fallos seguidos.");
            }
        }
        public static void Escribir(string t)
        {
            try { string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.txt"); FileInfo i = new FileInfo(f); if (i.Exists && i.Length > 200000) { File.Delete(f + ".antes"); File.Move(f, f + ".antes"); } File.AppendAllText(f, DateTime.Now + " " + Actualiza.Actual + " " + t + Environment.NewLine); } catch (Exception) { }
        }
        // Acaba aqui mismo. El vigilante ve el codigo, deja Windows como estaba y lo abre otra vez cuando este ya no existe.
        public static void Renacer(uint codigo, string porque) { Escribir(porque + " Se vuelve a abrir."); TerminateProcess(Process.GetCurrentProcess().Handle, codigo); }

        // Un fallo en un hilo de fondo tiraria el dock entero: se apunta y se sigue.
        public static void Aparte(WaitCallback que) { ThreadPool.QueueUserWorkItem(delegate(object o) { try { que(o); } catch (Exception x) { Apuntar(x); } }); }
        public static Win.EventoProc Oye(Win.EventoProc que) { return delegate(IntPtr g, uint ev, IntPtr h, int obj, int hijo, uint hilo, uint ms) { try { que(g, ev, h, obj, hijo, hilo, ms); } catch (Exception x) { Apuntar(x); } }; }

        // ---- En el vigilante ----
        public static bool FueFallo(uint c) { return c >= 0xC0000000 && c != 0xFFFFFFFF && c != 0xC000013A && c != 0xC000026B || c >> 16 == 0x8013; }
        public static bool Responde(IntPtr v) { IntPtr r; return Llamar(v, 0, IntPtr.Zero, IntPtr.Zero, 2, 4000, out r) != IntPtr.Zero; }
        public static void Cortar(IntPtr h) { Escribir("Llevaba unos 20 segundos sin responder. Se vuelve a abrir."); TerminateProcess(h, SinRespuesta); }
        // Hasta tres veces en diez minutos: si sigue cayendo, mejor quedarse con la barra de Windows.
        public static bool Levantar()
        {
            List<string> l = new List<string>(); foreach (string q in (Environment.GetEnvironmentVariable(Cuenta) ?? "").Split(',')) { long t; if (long.TryParse(q, NumberStyles.None, CultureInfo.InvariantCulture, out t) && (DateTime.UtcNow - new DateTime(t, DateTimeKind.Utc)).TotalMinutes < 10) l.Add(q); }
            if (l.Count >= 3) { Escribir("Se cayó tres veces en diez minutos: no se vuelve a abrir solo."); return false; }
            l.Add(DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture)); ProcessStartInfo i = new ProcessStartInfo(Application.ExecutablePath); i.UseShellExecute = false; i.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory; i.EnvironmentVariables[Cuenta] = string.Join(",", l.ToArray()); Process.Start(i).Dispose(); return true;
        }
    }
}