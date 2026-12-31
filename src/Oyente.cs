using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace DockPropio
{
    // La pieza de Windows que cuenta lo que suena (Windows.Media.MediaControl.dll) a veces estropea la memoria al soltar sus objetos y tiraba el dock entero.
    // Por eso vive en un proceso aparte: si se cae, el dock sigue y lo vuelve a abrir. Se hablan por renglones: del ayudante salen S (cancion), E (sonando), T (tiempo), C (caratula) y N (orden no admitida).
    static class Oyente
    {
        static readonly BlockingCollection<Action> cola = new BlockingCollection<Action>(); static StreamWriter sale; static GlobalSystemMediaTransportControlsSessionManager gestor; static GlobalSystemMediaTransportControlsSession sesion; static string ultimaCara = null;
        static T Ya<T>(Task<T> t) { if (!t.Wait(8000)) throw new TimeoutException(); return t.Result; }
        static void Di(string s) { sale.WriteLine(s); }
        static string A64(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? "")); }
        static void Pon(Action a) { try { cola.Add(a); } catch (InvalidOperationException) { } }
        public static void Correr(int dueno)
        {
            sale = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)); sale.AutoFlush = true;
            Thread fin = new Thread(delegate() { try { using (Process p = Process.GetProcessById(dueno)) p.WaitForExit(); } catch (Exception) { } Environment.Exit(0); }); fin.IsBackground = true; fin.Start();
            Thread oye = new Thread(delegate() { using (StreamReader r = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8)) for (string l; (l = r.ReadLine()) != null; ) { string q = l; Pon(delegate { Orden(q); }); } Environment.Exit(0); }); oye.IsBackground = true; oye.Start();
            gestor = Ya(Centro.Tarea(GlobalSystemMediaTransportControlsSessionManager.RequestAsync())); gestor.CurrentSessionChanged += delegate { Pon(Sesion); }; Pon(Sesion); Memoria.Soltar();
            foreach (Action a in cola.GetConsumingEnumerable()) try { a(); } catch (IOException) { return; } catch (Exception) { }
        }
        static void Sesion()
        {
            GlobalSystemMediaTransportControlsSession s = gestor.GetCurrentSession(); sesion = s; ultimaCara = null; if (s == null) { Di("S|0||"); return; }
            s.MediaPropertiesChanged += delegate { Pon(delegate { if (sesion == s) Leer(); }); }; s.PlaybackInfoChanged += delegate { Pon(delegate { if (sesion == s) { Estado(); Tiempo(); } }); }; s.TimelinePropertiesChanged += delegate { Pon(delegate { if (sesion == s) Tiempo(); }); };
            Pon(delegate { if (sesion == s) { Estado(); Tiempo(); } }); Leer();
        }
        static void Estado() { Di("E|" + (sesion.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? 1 : 0)); }
        static void Tiempo() { GlobalSystemMediaTransportControlsSessionTimelineProperties t = sesion.GetTimelineProperties(); Di("T|" + t.Position.Ticks + "|" + t.EndTime.Ticks + "|" + t.LastUpdatedTime.UtcTicks); }
        static void Leer()
        {
            GlobalSystemMediaTransportControlsSessionMediaProperties p = Ya(Centro.Tarea(sesion.TryGetMediaPropertiesAsync())); Di("S|1|" + A64((p.Title ?? "").Trim()) + "|" + A64((p.Artist ?? "").Trim())); string c = "";
            if (p.Thumbnail != null) using (IRandomAccessStreamWithContentType s = Ya(Centro.Tarea(p.Thumbnail.OpenReadAsync()))) using (DataReader r = new DataReader(s.GetInputStreamAt(0))) if (s.Size > 0 && s.Size < 20000000) { Ya(Centro.Tarea<uint>(r.LoadAsync((uint)s.Size))); byte[] d = new byte[r.UnconsumedBufferLength]; r.ReadBytes(d); c = Convert.ToBase64String(d); }
            if (c != ultimaCara) { ultimaCara = c; Di("C|" + c); }
        }
        static void Orden(string q)
        {
            if (sesion == null) return;
            bool bien = Ya(Centro.Tarea(q == "alternar" ? sesion.TryTogglePlayPauseAsync() : q == "anterior" ? sesion.TrySkipPreviousAsync() : q == "siguiente" ? sesion.TrySkipNextAsync() : sesion.TryChangePlaybackPositionAsync(long.Parse(q.Substring(3))))); if (!bien) Di("N");
        }
    }

    // El lado del dock: abre al ayudante, le pasa las ordenes y lo levanta si se cae.
    sealed class Escucha
    {
        readonly Action<Action> en; readonly Action<string[]> llega; Process p; int caidas; bool fuera; DateTime abierto; public int Veces; public int Pid { get { try { return p == null || p.HasExited ? 0 : p.Id; } catch (InvalidOperationException) { return 0; } } }
        public Escucha(Action<Action> en, Action<string[]> llega) { this.en = en; this.llega = llega; Abrir(); }
        void Abrir()
        {
            if (fuera) return; Veces++; abierto = DateTime.UtcNow; Process q;
            try { ProcessStartInfo i = new ProcessStartInfo(Application.ExecutablePath, "--musica " + Process.GetCurrentProcess().Id) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 }; q = p = Process.Start(i); } catch (Exception) { return; }
            Thread h = new Thread(delegate()
            {
                try { for (string l; (l = q.StandardOutput.ReadLine()) != null; ) { string[] t = l.Split('|'); en(delegate { llega(t); }); } } catch (IOException) { } catch (ObjectDisposedException) { }
                // Si se cae a cada rato, espera cada vez mas; si llevaba rato bien, vuelve enseguida.
                caidas = (DateTime.UtcNow - abierto).TotalSeconds > 60 ? 0 : caidas + 1; Thread.Sleep(Math.Min(60, 1 + caidas * caidas * 2) * 1000); en(Abrir);
            }); h.IsBackground = true; h.Start();
        }
        public void Manda(string s) { try { if (p != null) { p.StandardInput.WriteLine(s); p.StandardInput.Flush(); } } catch (IOException) { } catch (InvalidOperationException) { } }
        public void Cerrar() { fuera = true; try { if (p != null) p.StandardInput.Close(); } catch (IOException) { } catch (InvalidOperationException) { } }
    }
}
