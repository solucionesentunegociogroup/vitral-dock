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
    sealed class Salida
    {
        public string Id, Nombre, Aparato = "", Tipo = ""; public bool Puesta;
        // Windows dice «Altavoces (Razer Kraken V3 Pro)»: lo que distingue a uno de otro es lo de dentro.
        public void Partir() { int i = Nombre.IndexOf(" ("); if (i < 1 || !Nombre.EndsWith(")")) return; Tipo = Nombre.Substring(0, i); Aparato = System.Text.RegularExpressions.Regex.Replace(Nombre.Substring(i + 2, Nombre.Length - i - 3), @"^\d+- ", "").Trim(); }
    }
    sealed class Voz { public string Exe = "", Nombre = ""; public int Nivel; public bool Mudo, Suena; public DateTime Tocada; } // Tocada: cuando se movio aqui, para que la lectura no lo devuelva atras.

    // Por donde suena el equipo y a que volumen va cada aplicacion.
    unsafe static class Mezcla
    {
        delegate int PonerNivel(IntPtr o, float v, IntPtr contexto);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int a, bool h, uint p);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);
        const string Sistema = "sistema"; static readonly Dictionary<string, string> nombres = new Dictionary<string, string>();
        static IntPtr Lista() { object o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); IntPtr u = Marshal.GetIUnknownForObject(o), r = Com.Como(u, "A95664D2-9614-4F35-A746-DE8DB63617E6"); Marshal.Release(u); Marshal.ReleaseComObject(o); return r; }
        static string Texto(IntPtr p) { string s = p == IntPtr.Zero ? "" : Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); return s; }
        static string IdDe(IntPtr d) { IntPtr s = IntPtr.Zero; return Com.L(d, 5, (long)&s) < 0 ? "" : Texto(s); }
        // 14: el nombre entero, «Altavoces (Razer Kraken V3 Pro)». 2: solo «Altavoces».
        static string Propiedad(IntPtr d, int n)
        {
            IntPtr s = IntPtr.Zero; if (Com.L(d, 4, 0, (long)&s) < 0) return ""; byte* k = stackalloc byte[20], v = stackalloc byte[24]; *(Guid*)k = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"); *(int*)(k + 16) = n; for (int i = 0; i < 24; i++) v[i] = 0;
            int hr = Com.L(s, 5, (long)k, (long)v); Com.Soltar(ref s); return hr < 0 || *(short*)v != 31 ? "" : Texto(*(IntPtr*)(v + 8));
        }
        // flujo: 0, por donde suena; 1, por donde escucha.
        public static List<Salida> Salidas(int flujo = 0)
        {
            List<Salida> l = new List<Salida>(); IntPtr en = IntPtr.Zero, c = IntPtr.Zero, x;
            try
            {
                en = Lista(); string puesta = ""; if (Com.L(en, 4, flujo, 1, (long)&x) >= 0) { puesta = IdDe(x); Com.Soltar(ref x); } if (Com.L(en, 3, flujo, 1, (long)&x) < 0) return l; c = x; int n = 0; Com.L(c, 3, (long)&n);
                for (int i = 0; i < n; i++) { if (Com.L(c, 4, i, (long)&x) < 0) continue; Salida s = new Salida(); s.Id = IdDe(x); s.Nombre = Propiedad(x, 14); if (s.Nombre == "") s.Nombre = Propiedad(x, 2); s.Partir(); s.Puesta = s.Id == puesta; Com.Soltar(ref x); l.Add(s); }
                return l;
            }
            catch (COMException) { return l; }
            finally { Com.Soltar(ref c); Com.Soltar(ref en); }
        }
        // Cambia la salida de Windows. Es el mismo camino que usa su propio panel de sonido.
        public static bool Elegir(string id)
        {
            try
            {
                object o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9"))); IntPtr u = Marshal.GetIUnknownForObject(o), p = Com.Como(u, "f8679f50-850a-41cf-9c72-430f290290c8"); Marshal.Release(u); int hr = 0;
                fixed (char* s = id) for (int papel = 0; papel < 3; papel++) hr = Math.Min(hr, Com.L(p, 13, (long)s, papel)); Com.Soltar(ref p); Marshal.ReleaseComObject(o); return hr >= 0;
            }
            catch (Exception) { return false; }
        }
        static string Programa_(uint pid) { if (pid == 0) return Sistema; IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return ""; StringBuilder s = new StringBuilder(1024); int n = 1024; bool si = QueryFullProcessImageName(h, 0, s, ref n); CloseHandle(h); return si ? s.ToString() : ""; }
        static string NombreDe(string exe)
        {
            if (exe == Sistema) return "Sonidos del sistema"; string n; lock (nombres) if (nombres.TryGetValue(exe, out n)) return n; try { n = FileVersionInfo.GetVersionInfo(exe).FileDescription; } catch (Exception) { n = ""; }
            n = string.IsNullOrWhiteSpace(n) ? Path.GetFileNameWithoutExtension(exe) : n.Trim(); lock (nombres) nombres[exe] = n; return n;
        }
        // Recorre las sesiones de la salida puesta. que recibe el programa, el estado y el mando de volumen de cada una.
        static void Recorrer(Action<string, int, IntPtr> que)
        {
            IntPtr en = IntPtr.Zero, d = IntPtr.Zero, g = IntPtr.Zero, l = IntPtr.Zero, x;
            try
            {
                en = Lista(); if (Com.L(en, 4, 0, 1, (long)&x) < 0) return; d = x; Guid q = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"); if (Com.L(d, 3, (long)&q, 23, 0, (long)&x) < 0) return; g = x; if (Com.L(g, 5, (long)&x) < 0) return; l = x; int n = 0; Com.L(l, 3, (long)&n);
                for (int i = 0; i < n; i++)
                {
                    if (Com.L(l, 4, i, (long)&x) < 0) continue; IntPtr s = x, c = IntPtr.Zero, v = IntPtr.Zero;
                    try { int e = 0; Com.L(s, 3, (long)&e); if (e == 2) continue; c = Com.Como(s, "bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"); v = Com.Como(s, "87CE5498-68D6-44E5-9215-6DA47EF883D8"); uint pid = 0; Com.L(c, 14, (long)&pid); string exe = Com.L(c, 15) == 0 ? Sistema : Programa_(pid); if (exe != "") que(exe, e, v); }
                    catch (Exception) { } finally { Com.Soltar(ref v); Com.Soltar(ref c); Com.Soltar(ref s); }
                }
            }
            catch (COMException) { }
            finally { Com.Soltar(ref l); Com.Soltar(ref g); Com.Soltar(ref d); Com.Soltar(ref en); }
        }
        // Una fila por programa, aunque tenga varias sesiones. Primero los que suenan.
        public static List<Voz> Voces()
        {
            List<Voz> l = new List<Voz>(); Recorrer(delegate(string exe, int estado, IntPtr v)
            {
                float f = 0; int m = 0; Com.L(v, 4, (long)&f); Com.L(v, 6, (long)&m); Voz z = l.Find(delegate(Voz q) { return string.Equals(q.Exe, exe, StringComparison.OrdinalIgnoreCase); });
                if (z == null) { z = new Voz(); z.Exe = exe; z.Nombre = NombreDe(exe); z.Nivel = (int)Math.Round(f * 100); z.Mudo = m != 0; l.Add(z); } else if (estado == 1 && !z.Suena) { z.Nivel = (int)Math.Round(f * 100); z.Mudo = m != 0; } z.Suena |= estado == 1;
            });
            l.Sort(delegate(Voz a, Voz b) { int q = (a.Exe == Sistema).CompareTo(b.Exe == Sistema); return q != 0 ? q : string.Compare(a.Nombre, b.Nombre, StringComparison.CurrentCultureIgnoreCase); }); return l;
        }
        // Con menos de cero, esa parte no se toca.
        public static int Poner(string exe, int nivel, int callar)
        {
            int n = 0; Recorrer(delegate(string x, int estado, IntPtr v)
            {
                if (!string.Equals(x, exe, StringComparison.OrdinalIgnoreCase)) return; if (nivel >= 0) ((PonerNivel)Marshal.GetDelegateForFunctionPointer((*(IntPtr**)v)[3], typeof(PonerNivel)))(v, nivel / 100f, IntPtr.Zero); if (callar >= 0) Com.L(v, 5, callar, 0); n++;
            }); return n;
        }
        // Al arrastrar solo importa el ultimo valor de cada programa.
        static readonly Dictionary<string, int> pide = new Dictionary<string, int>(); static bool ocupado;
        public static void Encolar(string exe, int nivel)
        {
            lock (pide) { pide[exe] = nivel; if (ocupado) return; ocupado = true; }
            ThreadPool.QueueUserWorkItem(delegate { while (true) { Dictionary<string, int> l; lock (pide) { if (pide.Count == 0) { ocupado = false; return; } l = new Dictionary<string, int>(pide); pide.Clear(); } foreach (KeyValuePair<string, int> k in l) Poner(k.Key, k.Value, -1); } });
        }
    }

    // Panel de sonido: volumen general, salida y cada aplicacion por separado.
    sealed class Mezclador : Contenido
    {
        readonly double e; readonly Control hilo; readonly Centro centro; public List<Salida> Salidas = new List<Salida>(), Entradas = new List<Salida>(); public Action<string> ElegirEntrada; public List<Voz> Voces = new List<Voz>(); public Func<string, Textura> Icono; public Action<string> Elegir; public Action<string, int, int> Poner; readonly System.Windows.Forms.Timer cada = new System.Windows.Forms.Timer(); bool leyendo; public bool Fingido; readonly Muelle baja = new Muelle(0, 260, 33);
        static readonly float[] Acento = { .04f, .48f, 1f }; readonly int MaxSalidas = 4, MaxEntradas = 3, Caben = 4; const double Fila = 48, Renglon = 54; int altas, entradas, voces;
        public Mezclador(double escala, Control hilo, Centro centro)
        {
            e = escala; if (Screen.PrimaryScreen.WorkingArea.Height < 920 * e) { MaxSalidas = MaxEntradas = 2; Caben = 3; } this.hilo = hilo; this.centro = centro; cada.Interval = 1000; cada.Tick += delegate { if (H == null || !H.Abierta || H.Actual != this) cada.Stop(); else { Leer(); centro.Actualizar(); H.Despertar(); } };
            Elegir = delegate(string id) { foreach (Salida s in Salidas) s.Puesta = s.Id == id; ThreadPool.QueueUserWorkItem(delegate { bool bien = Mezcla.Elegir(id); Volver(delegate { if (!bien) Programa.Avisar("No se pudo cambiar la salida", "Puedes hacerlo en la configuración de sonido de Windows."); Leer(); centro.Actualizar(); }); }); };
            ElegirEntrada = delegate(string id) { foreach (Salida s in Entradas) s.Puesta = s.Id == id; ThreadPool.QueueUserWorkItem(delegate { bool bien = Mezcla.Elegir(id); Volver(delegate { if (!bien) Programa.Avisar("No se pudo cambiar el micrófono", "Puedes hacerlo en la configuración de sonido de Windows."); Leer(); }); }); };
            Poner = delegate(string exe, int nivel, int callar) { if (nivel >= 0) Mezcla.Encolar(exe, nivel); if (callar >= 0) ThreadPool.QueueUserWorkItem(delegate { Mezcla.Poner(exe, -1, callar); }); };
        }
        void Volver(Action a) { try { hilo.BeginInvoke(a); } catch (InvalidOperationException) { } }
        // Se lee en otro hilo. El centro de control ya lo pide al abrirse, asi que al llegar aqui esta listo y el panel nace con su alto.
        public void Leer()
        {
            if (leyendo || Fingido) return; leyendo = true; ThreadPool.QueueUserWorkItem(delegate { List<Salida> s = null; List<Voz> v = null; List<Salida> en = null; try { s = Mezcla.Salidas(); en = Mezcla.Salidas(1); v = Mezcla.Voces(); } catch (Exception) { } Volver(delegate { leyendo = false; if (s != null && v != null) { Entradas = en; Llega(s, v); } }); });
        }
        public void Llega(List<Salida> s, List<Voz> v)
        {
            Salidas = s; foreach (Voz z in v) { Voz a = Voces.Find(delegate(Voz q) { return q.Exe == z.Exe; }); if (a != null && (DateTime.UtcNow - a.Tocada).TotalMilliseconds < 900) { z.Nivel = a.Nivel; z.Mudo = a.Mudo; z.Tocada = a.Tocada; } } Voces = v; if (H != null && H.Actual == this) H.Despertar();
        }
        // Con el panel abierto solo puede crecer: si una aplicacion deja de sonar, lo demas no se mueve.
        int Altas { get { altas = Math.Max(altas, Math.Min(MaxSalidas, Math.Max(1, Salidas.Count))); return altas; } }
        int EntradasVistas { get { entradas = Math.Max(entradas, Math.Min(MaxEntradas, Math.Max(1, Entradas.Count))); return entradas; } }
        int VocesVistas { get { voces = Math.Max(voces, Math.Min(Caben, Math.Max(1, Voces.Count))); return voces; } }
        public override double Ancho { get { return 372 * e; } }
        public override double Alto { get { return (52 + 76 + 28 + Altas * Fila + 12 + 28 + EntradasVistas * Fila + 12 + 28 + VocesVistas * Renglon + 12 + 44 + 14) * e; } }
        public override void AlAbrir() { altas = entradas = voces = 0; baja.Fijar(0); centro.Actualizar(); Leer(); cada.Start(); }
        public override bool Paso(double dt) { return baja.Paso(dt); }
        public override void Rueda(int d) { if (Voces.Count > voces && H.Raton.Y > (52 + 76 + 28 + (altas + entradas) * Fila + 40) * e) baja.Meta = Math.Max(0, Math.Min((Voces.Count - voces) * Renglon * e, baja.Meta - d * .6 * e)); else centro.Rueda(d); }
        public override void Tecla(Keys k) { if (k == Keys.Back || k == Keys.Left) H.Cambiar(centro); }
        static string Dibujo(string n) { n = n.ToLowerInvariant(); return n.Contains("kraken") || n.Contains("auric") || n.Contains("casco") || n.Contains("head") || n.Contains("buds") || n.Contains("pods") ? "\uE7F6" : n.Contains("altav") || n.Contains("speaker") || n.Contains("parlan") ? "\uE7F5" : "\uE7F4"; }
        public override void Pintar(double x, double y, double op)
        {
            double m = 16 * e, W = Ancho - 2 * m, b = 30 * e; x += m; H.Boton("volver", x, y + 12 * e, b, b, b / 2, .10, op, delegate { H.Cambiar(centro); }); H.Simbolo("\uE76B", 11, x + b / 2, y + 27 * e, op); H.Texto("Sonido", 15, 200 * e, x + 42 * e, y + 27 * e, 0, op); y += 52 * e;
            centro.PintarSonido(H, x, y, W, op, false); y += 76 * e;
            H.Texto("Salida", 12, 200 * e, x + 6 * e, y + 13 * e, 0, .7 * op); y += 28 * e; double a = Fila * e; H.Fondo(x, y, W, Altas * a, 20 * e, .09 * op, null);
            if (Salidas.Count == 0) H.Texto("No hay ninguna salida de audio", 12.5, W, x + W / 2, y + a / 2, .5, .6 * op);
            Cada(Salidas, altas, "salida", null, x, y, W, op, Elegir); y += Altas * a + 12 * e;
            H.Texto("Entrada", 12, 200 * e, x + 6 * e, y + 13 * e, 0, .7 * op); y += 28 * e; H.Fondo(x, y, W, EntradasVistas * a, 20 * e, .09 * op, null); if (Entradas.Count == 0) H.Texto("No hay ningún micrófono", 12.5, W, x + W / 2, y + a / 2, .5, .6 * op); Cada(Entradas, entradas, "entrada", "\uE720", x, y, W, op, ElegirEntrada); y += EntradasVistas * a + 12 * e;
            PintarVoces(x, y, W, op);
        }
        // Una fila por aparato: su nombre, que es, la bateria si la dice y la marca en el que se usa. El que se usa siempre sale, aunque no quepan todos.
        void Cada(List<Salida> l, int caben, string id, string signo, double x, double y, double W, double op, Action<string> elegir)
        {
            double a = Fila * e; if (l.FindIndex(delegate(Salida q) { return q.Puesta; }) >= caben) { l = new List<Salida>(l); int k = l.FindIndex(delegate(Salida q) { return q.Puesta; }); Salida u = l[k]; l.RemoveAt(k); l.Insert(caben - 1, u); }
            for (int i = 0; i < l.Count && i < caben; i++)
            {
                Salida s = l[i]; double c = 28 * e, cy = y + i * a + a / 2; H.Boton(id + i, x + 3 * e, y + i * a + 3 * e, W - 6 * e, a - 6 * e, 17 * e, 0, op, delegate { if (!s.Puesta) elegir(s.Id); }); H.Fondo(x + 9 * e, cy - c / 2, c, c, c / 2, (s.Puesta ? 1 : .14) * op, s.Puesta ? Acento : null); H.Simbolo(signo ?? Dibujo(s.Nombre), 14, x + 9 * e + c / 2, cy, op);
                Aparato p = centro.Aparatos == null ? null : centro.Aparatos.Find(delegate(Aparato q) { return q.Unido && q.Nivel >= 0 && s.Nombre.IndexOf(q.Nombre, StringComparison.OrdinalIgnoreCase) >= 0; }); double der = 16 * e; if (s.Puesta) { H.Simbolo("\uE73E", 13, x + W - 22 * e, cy, op); der = 40 * e; } if (p != null) { H.Texto(p.Nivel + " %", 11.5, 60 * e, x + W - der, cy, 1, .7 * op); der += 42 * e; } double cabe = W - 48 * e - der; if (s.Aparato == "") H.Texto(s.Nombre, 13, cabe, x + 46 * e, cy, 0, op); else { H.Texto(s.Aparato, 13, cabe, x + 46 * e, cy - 8 * e, 0, op); H.Texto(s.Tipo, 11.5, cabe, x + 46 * e, cy + 8.5 * e, 0, .6 * op); }
            }
        }
        void PintarVoces(double x, double y, double W, double op)
        {
            H.Texto("Aplicaciones", 12, 200 * e, x + 6 * e, y + 13 * e, 0, .7 * op); y += 28 * e; double R = Renglon * e, alto = VocesVistas * R; H.Fondo(x, y, W, alto, 20 * e, .09 * op, null); if (Voces.Count <= voces) baja.Meta = 0;
            if (Voces.Count == 0) H.Texto("Ninguna aplicación usa el sonido ahora", 12.5, W, x + W / 2, y + R / 2, .5, .6 * op);
            H.G.Recortar(new Rectangle((int)x, (int)y, (int)W, (int)alto)); double fy = y - baja.X;
            foreach (Voz q in Voces)
            {
                Voz v = q; if (fy + R <= y + 1 || fy >= y + alto - 1) { fy += R; continue; } double k = 28 * e, tx = x + 50 * e, tw = W - 50 * e - 60 * e, ty = fy + 37 * e, px = tx + tw * v.Nivel / 100.0, o = v.Mudo ? .5 : 1; bool entera = fy >= y - 2 && fy + R <= y + alto + 2; string id = Path.GetFileNameWithoutExtension(v.Exe);
                if (entera) H.Boton("calla-" + id, x + 7 * e, fy + (R - 36 * e) / 2, 36 * e, 36 * e, 12 * e, 0, op, delegate { v.Mudo = !v.Mudo; v.Tocada = DateTime.UtcNow; Poner(v.Exe, -1, v.Mudo ? 1 : 0); H.Despertar(); });
                Textura t = Icono(v.Exe); if (t.Ver != IntPtr.Zero) H.G.Pieza(t, x + 11 * e, fy + (R - k) / 2, k, k, 0, (v.Mudo ? .4 : 1) * op, 1); else H.Simbolo(v.Exe == "sistema" ? "\uE7F4" : "\uE767", 17, x + 11 * e + k / 2, fy + R / 2, o * op); if (v.Mudo) H.Simbolo("\uE74F", 13, x + 11 * e + k / 2, fy + R / 2, op);
                H.Texto(v.Nombre, 12.5, tw, tx - 2 * e, fy + 17 * e, 0, o * op); if (v.Suena && !v.Mudo) H.Fondo(x + W - 22 * e, fy + 14 * e, 6 * e, 6 * e, 3 * e, op, Tinte.Verde); H.Texto(v.Mudo ? "Mudo" : v.Nivel + " %", 11.5, 50 * e, x + W - 14 * e, ty, 1, .65 * op);
                H.Fondo(tx, ty - 2.5 * e, tw, 5 * e, 2.5 * e, .20 * op, null); H.Fondo(tx, ty - 2.5 * e, Math.Max(5 * e, px - tx), 5 * e, 2.5 * e, .95 * o * op, Acento); H.Fondo(px - 7 * e, ty - 7 * e, 14 * e, 14 * e, 7 * e, op, Grafico.Blanco);
                if (entera) { Zona z = H.Boton("voz-" + id, tx, ty - 11 * e, tw, 22 * e, 1, 0, 0, null); z.Arrastre = delegate(double f) { int n = (int)Math.Round(f * 100); if (n == v.Nivel && !v.Mudo) return; bool mudo = v.Mudo; v.Nivel = n; v.Mudo = false; v.Tocada = DateTime.UtcNow; Poner(v.Exe, n, mudo ? 0 : -1); }; } fy += R;
            }
            H.G.Recortar(Rectangle.Empty); y += alto + 12 * e; H.Boton("mas-sonido", x, y, W, 40 * e, 16 * e, .10, op, delegate { H.Cerrar(); Process.Start("ms-settings:sound"); }); H.Texto("Más opciones de sonido…", 13, W, x + W / 2, y + 20 * e, .5, op);
        }
    }

    sealed partial class Dock
    {
        Mezclador mezclador; public Mezclador MezcladorDe { get { return mezclador; } } readonly Dictionary<string, Textura> caras = new Dictionary<string, Textura>(StringComparer.OrdinalIgnoreCase); readonly HashSet<string> pedidas = new HashSet<string>();
        void PrepararMezclador() { mezclador = new Mezclador(escala, entrada, centroControl); mezclador.Icono = Cara; centroControl.Sonidos = mezclador; }
        // El icono de un programa: el del dock si esta ahi y, si no, se carga aparte sin parar el dibujo.
        Textura Cara(string exe)
        {
            foreach (App a in apps) if (a.Accion == null && a.Dentro == null && a.Grupo == null && Igual(a.Exe, exe)) return a.Icono; Textura t; if (caras.TryGetValue(exe, out t) || !exe.Contains("\\") || !pedidas.Add(exe)) return t;
            Thread h = new Thread(delegate() { Bitmap b = null; try { using (Bitmap i = Win.Icono(exe)) if (i != null) b = Placa.Hacer(i); } catch (Exception) { } if (b != null) AlVolver(delegate { caras[exe] = g.DesdeImagen(b); b.Dispose(); if (HojaAbierta) hoja.Despertar(); }); }); h.SetApartmentState(ApartmentState.STA); h.IsBackground = true; h.Start(); return t;
        }
    }

    static partial class Programa
    {
        // Lee lo que hay de verdad, pero solo toca listas inventadas: ni la salida ni el volumen de la persona cambian.
        static void PruebaMezclador(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; Mezclador z = d.MezcladorDe; string pedido = ""; Rectangle panel = Rectangle.Empty; Action<string> clic = delegate(string id) { h.Cuadro(null); h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Mover(new Point(-9999, -9999)); }; Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); };
            Func<string> real = delegate { bool m; List<Salida> s = Mezcla.Salidas(); List<Voz> v = Mezcla.Voces(); int suma = 0; foreach (Voz q in v) suma += q.Nivel + (q.Mudo ? 1000 : 0); return "volumen " + Sonido.Leer(out m) + ", mudo " + m + ", salidas " + s.Count + ", puesta la " + s.FindIndex(delegate(Salida q) { return q.Puesta; }) + ", aplicaciones " + v.Count + ", suma " + suma; }; string antes = "";
            en(5000, delegate { Stopwatch r = Stopwatch.StartNew(); antes = real(); log.AppendLine("De verdad: " + antes + "; leerlo tarda " + r.ElapsedMilliseconds + " ms"); d.PulsaArriba("control", 0); }); en(1200, delegate { foto("centro"); clic("sonido-mas"); }); en(900, delegate { panel = h.PanelDe; foto("real"); log.AppendLine("Abre desde el centro: " + (h.Abierta && h.Actual == z) + ", salidas " + z.Salidas.Count + ", filas " + z.Voces.Count); });
            en(1500, delegate { log.AppendLine("Al rato, mismo panel: " + (h.PanelDe == panel)); z.Fingido = true; z.Elegir = delegate(string id) { pedido += "salida " + id + "; "; foreach (Salida s in z.Salidas) s.Puesta = s.Id == id; }; z.Poner = delegate(string exe, int n, int c) { pedido += exe + " " + n + "/" + c + "; "; };
                List<Salida> l = new List<Salida>(); l.Add(new Salida { Id = "a", Nombre = "Altavoces", Puesta = true }); l.Add(new Salida { Id = "b", Nombre = "Auriculares de prueba" }); l.Add(new Salida { Id = "c", Nombre = "Monitor HDMI" }); d.Oidos(new List<Aparato> { new Aparato { Nombre = "Auriculares de prueba", Nivel = 80, Unido = true, Suena = true } });
                List<Voz> v = new List<Voz>(); string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows); foreach (string s in new[] { win + @"\System32\charmap.exe|Mapa de caracteres|80", win + @"\System32\mspaint.exe|Paint|45", win + @"\regedit.exe|Registro|100", win + @"\notepad.exe|Bloc de notas|10", win + @"\System32\cmd.exe|Consola|60", "sistema|Sonidos del sistema|30" }) { string[] c = s.Split('|'); v.Add(new Voz { Exe = c[0], Nombre = c[1], Nivel = int.Parse(c[2]), Suena = v.Count < 2 }); } z.Llega(l, v); });
            en(1200, delegate { foto("fingido"); panel = h.PanelDe; clic("salida1"); clic("calla-mspaint"); clic("voz-charmap"); log.AppendLine("Pedidos: " + pedido); }); en(600, delegate { foto("tocado"); log.AppendLine("Mismo panel: " + (h.PanelDe == panel)); h.Mover(h.Sitio("voz-charmap")); h.Cuadro(null); z.Rueda(-1200); }); en(900, delegate { foto("abajo"); log.AppendLine("Con la rueda se ve la última: " + h.Botones("voz-sistema").Count); h.Mover(new Point(-9999, -9999)); clic("volver"); });
            en(900, delegate { log.AppendLine("Volver al centro: " + (h.Abierta && h.Actual == d.CentroDe_)); h.Cerrar(); string ahora = real(); log.AppendLine("Nada real ha cambiado: " + (ahora == antes) + (ahora == antes ? "" : " -> " + ahora)); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }

    static partial class Programa
    {
        // Elegir la entrada de audio. Las de la prueba son inventadas; de las de verdad solo se apunta cuantas hay.
        static void PruebaEntradas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; Mezclador z = d.MezcladorDe; string pedido = ""; Action<string> clic = delegate(string id) { h.Cuadro(null); h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Mover(new Point(-9999, -9999)); }; Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); };
            en(5500, delegate { Stopwatch r = Stopwatch.StartNew(); List<Salida> en_ = Mezcla.Salidas(1); log.AppendLine("Entradas de verdad " + en_.Count + ", con nombre propio " + en_.FindAll(delegate(Salida q) { return q.Aparato != ""; }).Count + ", tarda " + r.ElapsedMilliseconds + " ms"); d.PulsaArriba("control", 0); }); en(900, delegate { foto("centro"); clic("sonido-mas"); });
            en(800, delegate { z.Fingido = true; z.Entradas = new List<Salida> { new Salida { Id = "m1", Nombre = "Micrófono (Razer Kraken V3 Pro)", Puesta = true }, new Salida { Id = "m2", Nombre = "Micrófono (Cámara de prueba)" } }; List<Salida> s = new List<Salida> { new Salida { Id = "a", Nombre = "Altavoces (Razer Kraken V3 Pro)", Puesta = true }, new Salida { Id = "b", Nombre = "Auriculares (Auriculares de prueba)" }, new Salida { Id = "c", Nombre = "Monitor de prueba (NVIDIA High Definition Audio)" } }; foreach (Salida q in s) q.Partir(); foreach (Salida q in z.Entradas) q.Partir(); z.Elegir = delegate(string id) { pedido += "salida " + id + "; "; }; z.ElegirEntrada = delegate(string id) { pedido += "entrada " + id + "; "; foreach (Salida q in z.Entradas) q.Puesta = q.Id == id; }; z.Poner = delegate { }; z.Llega(s, new List<Voz> { new Voz { Exe = "sistema", Nombre = "Sonidos del sistema", Nivel = 30 } }); });
            en(900, delegate { foto("sonido"); clic("entrada1"); }); en(500, delegate { foto("sonido2"); log.AppendLine((pedido == "entrada m2; " ? "Bien" : "MAL") + ", elegir otro micrófono: " + pedido); h.Cerrar(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}
