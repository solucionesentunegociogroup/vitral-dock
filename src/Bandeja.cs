using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    sealed class IconoBandeja
    {
        public IntPtr H; public uint Id, Mensaje, Pid; public Guid G; public int Version, Cambio; public string Texto = "", Nombre = ""; public bool Oculto; public Bitmap Imagen; public Textura T; public int Pintado = -1; public Rectangle Sitio;
        public string Clave { get { return H + "-" + Id + "-" + G; } }
    }

    // Los programas entregan su icono a la primera ventana llamada Shell_TrayWnd. Esta se pone delante, toma nota y reenvia
    // todo al Explorador, que sigue teniendo sus iconos: si el dock se cierra no se pierde nada.
    sealed partial class Bandejero
    {
        delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct CLASE { public int N; public uint Estilo; public Proc F; public int A, B; public IntPtr Inst, Icono, Cursor, Fondo; public string Menu, Nombre; public IntPtr Mini; }
        [StructLayout(LayoutKind.Sequential)] struct COPIA { public IntPtr Que; public int N; public IntPtr P; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassEx(ref CLASE c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint ex, string c, string t, uint s, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
        [DllImport("user32.dll")] static extern bool SendNotifyMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CopyIcon(IntPtr h);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint m, uint a, IntPtr s);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);

        readonly List<IconoBandeja> lista = new List<IconoBandeja>(); readonly Action cambio; Proc proc; IntPtr yo, real; Thread hilo; int llamada; public string Fallo = ""; public Rectangle Hueco;
        public Bandejero(Action cambio) { this.cambio = cambio; }
        public bool Viva { get { return yo != IntPtr.Zero; } }
        public bool Delante { get { return yo != IntPtr.Zero && FindWindow("Shell_TrayWnd", null) == yo; } }
        // La llamada a los programas tambien la recibe el dock: no debe creer que el Explorador se reinicio.
        public bool Propio { get { return llamada != 0 && Environment.TickCount - llamada < 3000; } }
        // En su propio hilo: los programas esperan la respuesta y nunca deben notar que el dock esta dibujando.
        public void Empezar()
        {
            real = Barra.Ventana; if (real == IntPtr.Zero) { Fallo = "sin Explorador"; return; } ManualResetEvent listo = new ManualResetEvent(false);
            hilo = new Thread(delegate()
            {
                try
                {
                    proc = Atender; CLASE c = new CLASE(); c.N = Marshal.SizeOf(typeof(CLASE)); c.F = proc; c.Inst = GetModuleHandle(null); c.Nombre = "Shell_TrayWnd"; if (RegisterClassEx(ref c) == 0) throw new InvalidOperationException("clase " + Marshal.GetLastWin32Error());
                    yo = CreateWindowEx(0x88, "Shell_TrayWnd", "", 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, c.Inst, IntPtr.Zero); if (yo == IntPtr.Zero) throw new InvalidOperationException("ventana"); ChangeWindowMessageFilterEx(yo, 0x4A, 1, IntPtr.Zero); PonerCinta(c.Inst); Subir();
                }
                catch (Exception e) { Fallo = e.Message; } listo.Set(); if (yo == IntPtr.Zero) return;
                llamada = Environment.TickCount; SendNotifyMessage((IntPtr)0xffff, RegisterWindowMessage("TaskbarCreated"), IntPtr.Zero, IntPtr.Zero);
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 1000; t.Tick += delegate { if (!Delante) Subir(); Limpiar(); }; t.Start(); Application.Run(); t.Dispose();
            });
            hilo.IsBackground = true; hilo.SetApartmentState(ApartmentState.STA); hilo.Start(); listo.WaitOne(3000);
        }
        void Subir() { Win.SetWindowPos(yo, (IntPtr)(-1), 0, 0, 0, 0, 0x13); }
        public void Acabar() { if (yo == IntPtr.Zero) return; Win.PostMessage(yo, 0x10, IntPtr.Zero, IntPtr.Zero); hilo.Join(1000); }
        void Limpiar()
        {
            bool q; lock (lista) q = lista.RemoveAll(delegate(IconoBandeja i) { return !IsWindow(i.H); }) > 0; if (q) cambio();
            if (!IsWindow(real)) real = Barra.Ventana;
        }
        public List<IconoBandeja> Todos() { lock (lista) return lista.FindAll(delegate(IconoBandeja i) { return !i.Oculto && i.Imagen != null && i.Mensaje != 0; }); }

        IntPtr Atender(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            if (m == 0x10) { yo = IntPtr.Zero; QuitarCinta(h); DestroyWindow(h); Application.ExitThread(); return IntPtr.Zero; }
            if (m != 0x4A && m != 0x1C && m != 0x111 && m < 0x400) return DefWindowProc(h, m, w, l);
            if (m == 0x4A)
                try
                {
                    COPIA c = (COPIA)Marshal.PtrToStructure(l, typeof(COPIA)); long que = (long)c.Que;
                    if (que == 3) { IntPtr r; if (Donde(c, out r)) return r; }
                    IntPtr s; if (que == 0 && Propia(c, w, out s)) return s; s = Reenviar(m, w, l); if (que == 1) Apuntar(c); return s;
                }
                catch (Exception e) { Fallo = e.Message; }
            return Reenviar(m, w, l);
        }
        IntPtr Reenviar(uint m, IntPtr w, IntPtr l) { IntPtr r = IntPtr.Zero; if (real != IntPtr.Zero) SendMessageTimeout(real, m, w, l, 2, 3000, out r); return r; }
        [DllImport("shlwapi.dll", EntryPoint = "#7")] static extern IntPtr SHAllocShared(IntPtr d, uint n, uint pid);
        [DllImport("shlwapi.dll", EntryPoint = "#8")] static extern IntPtr SHLockShared(IntPtr h, uint pid);
        [DllImport("shlwapi.dll", EntryPoint = "#9")] static extern bool SHUnlockShared(IntPtr p);
        [DllImport("shlwapi.dll", EntryPoint = "#10")] static extern bool SHFreeShared(IntPtr h, uint pid);
        // Reserva de espacio pedida por el propio dock: como el destino parece ser el mismo programa, Windows deja los datos en
        // memoria privada y el Explorador no puede leerlos. Se le comparte una copia y se trae su respuesta.
        bool Propia(COPIA c, IntPtr w, out IntPtr r)
        {
            r = IntPtr.Zero; if (c.N != 64 || real == IntPtr.Zero) return false; IntPtr suya = Marshal.ReadIntPtr(c.P, 48); uint p, ex, mio = (uint)Num(c.P, 56); Win.GetWindowThreadProcessId((IntPtr)Num(c.P, 4), out p); Win.GetWindowThreadProcessId(yo, out ex);
            if (suya == IntPtr.Zero || p != ex) return false; Win.GetWindowThreadProcessId(real, out ex); const int T = 40; byte[] q = new byte[Math.Max(T, c.N)]; IntPtr a = SHLockShared(suya, mio); if (a == IntPtr.Zero) return false;
            IntPtr otra = IntPtr.Zero, s = Marshal.AllocHGlobal(c.N), k = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(COPIA)));
            try
            {
                otra = SHAllocShared(a, T, ex); if (otra == IntPtr.Zero) return false; Marshal.Copy(c.P, q, 0, c.N); Marshal.Copy(q, 0, s, c.N); Marshal.WriteIntPtr(s, 48, otra); Marshal.WriteInt32(s, 56, (int)ex); c.P = s; Marshal.StructureToPtr(c, k, false);
                r = Reenviar(0x4A, w, k); IntPtr v = SHLockShared(otra, ex); if (v != IntPtr.Zero) { Marshal.Copy(v, q, 0, T); SHUnlockShared(v); Marshal.Copy(q, 0, a, T); } return true;
            }
            finally { if (otra != IntPtr.Zero) SHFreeShared(otra, ex); SHUnlockShared(a); Marshal.FreeHGlobal(s); Marshal.FreeHGlobal(k); }
        }
        static int Num(IntPtr p, int i) { return Marshal.ReadInt32(p, i); }
        static string Cadena(IntPtr p, int i, int tope) { string s = Marshal.PtrToStringUni((IntPtr)((long)p + i), tope); int f = s.IndexOf('\0'); return f < 0 ? s : s.Substring(0, f); }
        static Guid Identidad(IntPtr p, int i) { byte[] q = new byte[16]; Marshal.Copy((IntPtr)((long)p + i), q, 0, 16); return new Guid(q); }
        IconoBandeja Buscar(IntPtr h, uint id, Guid g) { return lista.Find(delegate(IconoBandeja i) { return g != Guid.Empty ? i.G == g : i.H == h && i.Id == id; }); }

        // Los datos llegan siempre en su forma de 32 bits, aunque el programa sea de 64.
        void Apuntar(COPIA c)
        {
            if (c.N < 296 || Num(c.P, 0) != 0x34753423) return; IntPtr p = c.P; int orden = Num(p, 4), bandera = Num(p, 20); IntPtr h = (IntPtr)Num(p, 12); uint id = (uint)Num(p, 16); Guid g = (bandera & 0x20) != 0 && c.N >= 960 ? Identidad(p, 944) : Guid.Empty; IconoBandeja i;
            lock (lista)
            {
                i = Buscar(h, id, g); if (orden == 2) { if (i == null) return; lista.Remove(i); }
                else if (orden == 4) { if (i != null) i.Version = Num(p, 808); return; }
                else if (orden > 1) return;
                else
                {
                    if (i == null) { if (!IsWindow(h)) return; i = new IconoBandeja(); i.G = g; Win.GetWindowThreadProcessId(h, out i.Pid); i.Nombre = NombreDe(h); lista.Add(i); }
                    i.H = h; i.Id = id; if ((bandera & 1) != 0) i.Mensaje = (uint)Num(p, 24); if ((bandera & 4) != 0) i.Texto = Cadena(p, 32, 128); if ((bandera & 8) != 0 && (Num(p, 292) & 1) != 0) i.Oculto = (Num(p, 288) & 1) != 0;
                    if ((bandera & 2) != 0) { Bitmap n = Copiar((IntPtr)Num(p, 28)); if (n != null) { i.Imagen = n; i.Cambio++; } }
                }
            }
            cambio();
        }
        static Bitmap Copiar(IntPtr ic)
        {
            IntPtr k = ic == IntPtr.Zero ? IntPtr.Zero : CopyIcon(ic); if (k == IntPtr.Zero) return null;
            try { using (Icon i = Icon.FromHandle(k)) using (Bitmap b = i.ToBitmap()) return b.Clone(new Rectangle(0, 0, b.Width, b.Height), PixelFormat.Format32bppPArgb); } catch (Exception) { return null; } finally { DestroyIcon(k); }
        }
        static string NombreDe(IntPtr h)
        {
            string e = Win.Exe(h); if (e == "") return "Aplicación"; try { string n = FileVersionInfo.GetVersionInfo(e).FileDescription; if (!string.IsNullOrWhiteSpace(n)) return n.Trim(); } catch (Exception) { } return Path.GetFileNameWithoutExtension(e);
        }
        // Algunos programas preguntan donde esta su icono para abrir su panel al lado.
        bool Donde(COPIA c, out IntPtr r)
        {
            r = IntPtr.Zero; if (c.N < 40) return false; IconoBandeja i; lock (lista) i = Buscar((IntPtr)Num(c.P, 16), (uint)Num(c.P, 20), Identidad(c.P, 24)); if (i == null) return false; Rectangle z = i.Sitio.IsEmpty ? Hueco : i.Sitio; if (z.IsEmpty) return false;
            int m = Num(c.P, 4); if (m == 1) r = Par(z.Left, z.Top); else if (m == 2) r = Par(z.Right, z.Bottom); else return false; return true;
        }
        static IntPtr Par(int a, int b) { return (IntPtr)(int)((uint)(a & 0xffff) | (uint)b << 16); }
        // Lo mismo que enviaria la barra de Windows al pulsar el icono.
        public bool Enviar(IconoBandeja i, Point p, params uint[] ms)
        {
            AllowSetForegroundWindow(i.Pid); bool ok = true;
            foreach (uint m in ms) { if (m == 0x7B && i.Version < 3 || m == 0x400 && i.Version < 3) continue; ok &= i.Version >= 4 ? Win.PostMessage(i.H, i.Mensaje, Par(p.X, p.Y), Par((int)m, (int)i.Id)) : Win.PostMessage(i.H, i.Mensaje, (IntPtr)(long)i.Id, (IntPtr)(int)m); } return ok;
        }
    }

    // Panel con todos los iconos. Clic, doble clic y clic derecho llegan al programa tal cual.
    sealed class Bandeja : Contenido
    {
        readonly double e; readonly Bandejero b; List<IconoBandeja> l = new List<IconoBandeja>(); readonly System.Windows.Forms.Timer doble = new System.Windows.Forms.Timer(); string ultimo = ""; const int Fila = 6, C = 48;
        public Bandeja(double escala, Bandejero b) { e = escala; this.b = b; doble.Interval = SystemInformation.DoubleClickTime; doble.Tick += delegate { doble.Stop(); ultimo = ""; if (H != null && H.Actual == this) H.Cerrar(); }; }
        public int Cuantos { get { return l.Count; } }
        public override void AlAbrir() { ultimo = ""; Poner(); }
        public override void AlCerrar() { doble.Stop(); }
        public void Poner() { l = b.Todos(); if (H != null && H.Actual == this) H.Despertar(); }
        int Columnas { get { return Math.Max(4, Math.Min(Fila, l.Count)); } }
        public override double Ancho { get { return (Columnas * C + 28) * e; } }
        public override double Alto { get { return (Math.Max(1, (l.Count + Columnas - 1) / Columnas) * C + 58) * e; } }
        public override double Esquina { get { return 24; } }
        static string Titulo(IconoBandeja i) { string s = i.Texto.Replace("\r", "").Split('\n')[0].Trim(); return s == "" ? i.Nombre : s; }
        public IconoBandeja De(string texto) { return l.Find(delegate(IconoBandeja i) { return i.Texto == texto; }); }
        void Pulsar(IconoBandeja i, bool derecho)
        {
            Point p = H.Simulado ? new Point(i.Sitio.X + i.Sitio.Width / 2, i.Sitio.Bottom) : Cursor.Position;
            if (derecho) { doble.Stop(); H.Cerrar(); b.Enviar(i, p, 0x200, 0x204, 0x205, 0x7B); return; }
            if (ultimo == i.Clave) { doble.Stop(); ultimo = ""; b.Enviar(i, p, 0x203, 0x202); H.Cerrar(); return; }
            // Se espera un momento por si es un doble clic; si el programa abre algo, el panel se cierra solo.
            ultimo = i.Clave; b.Enviar(i, p, 0x200, 0x201, 0x202, 0x400); doble.Stop(); doble.Start();
        }
        public override void Pintar(double x, double y, double op)
        {
            string pie = l.Count == 0 ? "" : l.Count == 1 ? "1 aplicación" : l.Count + " aplicaciones"; double c = C * e, k = 22 * e, bx = x + 14 * e, by = y + 14 * e;
            if (l.Count == 0) H.Texto("Ninguna aplicación tiene icono", 12.5, Ancho - 20 * e, x + Ancho / 2, y + Alto / 2, .5, .7 * op);
            for (int n = 0; n < l.Count; n++)
            {
                IconoBandeja i = l[n]; double cx = bx + n % Columnas * c, cy = by + n / Columnas * c; string id = "icono" + i.Clave; if (i.Pintado != i.Cambio) { i.Pintado = i.Cambio; Grafico.Soltar(ref i.T); i.T = H.G.DesdeImagen(i.Imagen); }
                Zona z = H.Boton(id, cx + 2 * e, cy + 2 * e, c - 4 * e, c - 4 * e, 13 * e, 0, op, delegate { Pulsar(i, false); }); z.Derecho = delegate { Pulsar(i, true); };
                H.G.Pieza(i.T, Math.Round(cx + (c - k) / 2), Math.Round(cy + (c - k) / 2), k, k, 0, op, 1); if (H.Encima(id)) pie = Titulo(i); i.Sitio = new Rectangle((int)(H.ZonaDe.X + cx), (int)(H.ZonaDe.Y + cy), (int)c, (int)c);
            }
            if (pie != "") H.Texto(pie, 12, Ancho - 32 * e, x + Ancho / 2, y + Alto - 22 * e, .5, .8 * op);
        }
    }

    sealed partial class Dock
    {
        Bandejero bandejero; Bandeja bandeja;
        public Bandejero BandejeroDe { get { return bandejero; } }
        public Bandeja BandejaDe { get { return bandeja; } }
        void PrepararBandeja()
        {
            bandejero = new Bandejero(delegate { try { entrada.BeginInvoke((Action)delegate { bandeja.Poner(); }); } catch (InvalidOperationException) { } }); bandeja = new Bandeja(escala, bandejero);
            bandejero.Hueco = new Rectangle(monitor.Right - (int)(200 * escala), monitor.Top, (int)(32 * escala), (int)(32 * escala)); bandejero.Empezar();
        }
    }

    static partial class Programa
    {
        // Programa aparte con un icono de prueba: clic anade otro, clic derecho le cambia el texto y doble clic quita el segundo.
        static void IconoDePrueba(string archivo)
        {
            Action<string> di = delegate(string s) { File.AppendAllText(archivo, s + Environment.NewLine); }; NotifyIcon a = new NotifyIcon(), b = null; a.Icon = SystemIcons.Information; a.Text = "Prueba Vitral"; a.Visible = true;
            a.MouseClick += delegate(object s, MouseEventArgs e) { di("clic " + e.Button); if (e.Button == MouseButtons.Right) a.Text = "Prueba cambiada"; else if (b == null) { b = new NotifyIcon(); b.Icon = SystemIcons.Warning; b.Text = "Prueba dos"; b.Visible = true; } };
            a.MouseDoubleClick += delegate { di("doble clic"); if (b != null) b.Visible = false; };
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 40000; t.Tick += delegate { a.Visible = false; Application.Exit(); }; t.Start(); Application.Run();
        }
        static void PruebaBandeja(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Bandejero s = d.BandejeroDe; Bandeja p = d.BandejaDe; Hoja h = d.HojaDe; string dice = Path.Combine(dir, "icono.txt");
            Func<string, bool> hay = delegate(string t) { return s.Todos().Exists(delegate(IconoBandeja i) { return i.Texto == t; }); };
            Action<string, MouseButtons> clic = delegate(string t, MouseButtons b) { IconoBandeja i = p.De(t); if (i == null) { log.AppendLine("  no esta " + t); return; } h.Mover(h.Sitio("icono" + i.Clave)); h.Cuadro(null); h.Pulsar(); h.Levantar(b); }; Func<string> como = delegate { return "otro icono " + hay("Prueba dos") + ", texto cambiado " + hay("Prueba cambiada") + ", panel abierto " + h.Abierta; };
            en(5000, delegate { List<string> n = new List<string>(); foreach (IconoBandeja i in s.Todos()) n.Add(i.Nombre + " v" + i.Version); log.AppendLine("Delante " + s.Delante + ", fallo <" + s.Fallo + ">, iconos " + n.Count + ": " + string.Join("; ", n.ToArray())); log.AppendLine("El que ya estaba abierto: " + hay("Prueba Vitral") + "; zona libre " + Barra.Area().T + " a " + Barra.Area().B + ", " + d.Barras()); d.PulsaArriba("bandeja", 0); });
            en(1200, delegate { log.AppendLine("Panel abierto " + h.Abierta + ", iconos " + p.Cuantos + ", barra de Windows visible " + Barra.Visible); h.Cuadro(Path.Combine(dir, "bandeja.png")); clic("Prueba Vitral", MouseButtons.Left); });
            en(1200, delegate { log.AppendLine("Clic: " + como()); d.PulsaArriba("bandeja", 0); });
            en(1000, delegate { h.Cuadro(Path.Combine(dir, "dos.png")); clic("Prueba Vitral", MouseButtons.Left); clic("Prueba Vitral", MouseButtons.Left); });
            en(1200, delegate { log.AppendLine("Doble clic: " + como()); d.PulsaArriba("bandeja", 0); });
            en(1000, delegate { clic("Prueba Vitral", MouseButtons.Right); });
            en(1200, delegate { log.AppendLine("Clic derecho: " + como()); if (File.Exists(dice)) log.AppendLine("Lo que recibio: " + string.Join(", ", File.ReadAllLines(dice))); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}