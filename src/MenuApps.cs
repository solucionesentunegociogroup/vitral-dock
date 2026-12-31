using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    sealed class Programita { public string Nombre, Id, Clave, Ruta = "", Grupo = ""; public bool Papel, DeWindows, Nueva; public int Hecho; public float[] Tono; public Textura Icono; public int Usos; }

    // Reparte las aplicaciones por categorias segun donde estan instaladas y como se llaman. Lo que no se reconoce va a Otras.
    static class Clases
    {
        public static readonly string[] Nombres = { "Todas", "Utilidades", "Productividad", "Internet", "Multimedia", "Juegos", "Otras" };
        static readonly string[] Juegos = { "steam://", "\\steamapps\\", "\\steam\\", "\\games\\", "\\juegos\\", "epic games", "riot games", "ubisoft", "\\gog", "electronic arts", "battle.net", "xbox", "gamingapp", "solitaire", "minecraft", "roblox", "rockstar" };
        static readonly string[] Red = { "chrome", "msedge", "firefox", "\\opera", "brave", "vivaldi", "whatsapp", "telegram", "discord", "slack", "\\zoom", "msteams", "skype", "torrent", "outlook", "thunderbird", "yourphone", "anydesk", "teamviewer" };
        static readonly string[] Medios = { "music", "spotify", "\\vlc", "media player", "zunevideo", "microsoft.windows.photos", "windowscamera", "microsoft.paint", "soundrecorder", "screensketch", "photoshop", "illustrator", "premiere", "after effects", "figma", "canva", "blender", "\\gimp", "obs-studio", "audacity", "clipchamp", "netflix", "itunes", "davinci", "capcut" };
        static readonly string[] Trabajos = { "winword", "excel.exe", "powerpnt", "onenote", "microsoft office", "officehub", "libreoffice", "notepad", "stickynotes", "todos", "calculator", "windowsalarms", "acrobat", "notion", "anthropic", "chatgpt", "opencode", "vs code", "visual studio", "\\git\\", "docker", "windowsterminal", "devhome", "powerautomate", "negocio" };
        static readonly string[] Del = { "microsoft.", "microsoftwindows.", "microsoftcorporationii.", "windows.", "intel", "nvidia", "realtek", "dtsinc", "\\amd\\", "winrar", "7-zip", "signalrgb" };
        static bool Hay(string s, string[] l) { foreach (string q in l) if (s.IndexOf(q, StringComparison.Ordinal) >= 0) return true; return false; }
        public static string De(string id, string ruta, string nombre) { Programita p = new Programita(); p.Id = id; p.Ruta = ruta; p.Clave = MenuApps.Llano(nombre); Poner(p); return p.Grupo; }
        public static void Poner(Programita p)
        {
            string r = p.Ruta.ToLowerInvariant(), id = p.Id.ToLowerInvariant(), s = id + " " + r + " " + p.Clave; int punto = r.LastIndexOf('.'); string fin = punto < 0 ? "" : r.Substring(punto);
            p.Papel = fin == ".txt" || fin == ".chm" || fin == ".htm" || fin == ".html" || fin == ".pdf" || fin == ".url"; // Manuales y enlaces: solo salen al buscar.
            p.DeWindows = r.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant() + "\\") || r.StartsWith("::{"); // Herramientas de Windows: van al final de la lista.
            p.Grupo = r.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant() + "\\") || r.StartsWith("::{") ? "Utilidades" : Hay(s, Juegos) ? "Juegos" : Hay(s, Red) ? "Internet" : Hay(s, Medios) ? "Multimedia" : Hay(s, Trabajos) ? "Productividad" : Hay(s, Del) ? "Utilidades" : "Otras";
        }
    }

    // Buscador en su propia capsula y, debajo, categorias, las que mas usas y todas las demas. Lo que no es una aplicacion vive en el boton de los tres puntos.
    sealed class MenuApps : Contenido
    {
        [DllImport("user32.dll")] static extern bool LockWorkStation();
        const int Columnas = 7; const double AltoBusca = 86, Junto = 11, Cel = 115, CelA = 102, Lado = 61, FilaL = 54;
        readonly double e; readonly Grafico g; readonly Control hilo; readonly string archivo, panel; readonly Action<Programita> anclar;
        List<Programita> todas = new List<Programita>(); readonly Dictionary<string, int> usos = new Dictionary<string, int>(), dia = new Dictionary<string, int>();
        readonly List<string> favoritas = new List<string>(), ocultas = new List<string>(); readonly Dictionary<string, string> puesta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, int> vistas = new Dictionary<string, int>();
        sealed class Celda { public Programita P; public double X, Y, W, A; }
        readonly List<Celda> celdas = new List<Celda>(), con = new List<Celda>(); string busca = "", cat = "Todas"; int elegida, primeras; double alto; bool cargando, lista, senala; DateTime cargada;
        readonly Muelle baja = new Muelle(0, 260, 33), marcaX = new Muelle(0, 380, 39), marcaW = new Muelle(0, 380, 39), chapas = new Muelle(0, 260, 33), selX = new Muelle(0, 420, 41), selY = new Muelle(0, 420, 41), entra = new Muelle(0, 90, 19), abre = new Muelle(0, 420, 41), cerca = new Muelle(0, 200, 29); static readonly float[] Luz = { .80f, .90f, 1f };
        static string Dibujo(string c) { return c == "Utilidades" ? "\uE90F" : c == "Productividad" ? "\uE821" : c == "Internet" ? "\uE774" : c == "Multimedia" ? "\uE8D6" : c == "Juegos" ? "\uE7FC" : c == "Otras" ? "\uE71D" : "\uE8EC"; }
        bool marcada; double altoChapas; MenuVidrio menu; PointF donde; public double Tope = 9999;
        public Func<Programita, bool> Llevar, EnDock; public Func<Programita, IntPtr> VentanaDe; public Action Ajustes; public Action<string> BuscarTodo; public Action<string, Action<string>> Pedir;

        public string Categoria { get { return cat; } } public string Busqueda { get { return busca; } } public bool ConMenu { get { return menu != null; } }
        public int Total { get { return todas.Count; } } public int Visibles { get { return con.Count - primeras; } } public int Primeras { get { return primeras; } } public string Primera { get { return con.Count == 0 ? "" : con[0].P.Nombre; } }
        public string Elegida { get { return senala && elegida < con.Count ? con[elegida].P.Nombre : ""; } }
        public int ConIcono { get { int n = 0; foreach (Programita p in todas) if (p.Icono.Ver != IntPtr.Zero) n++; return n; } }
        public Programita De(string nombre) { return todas.Find(delegate(Programita p) { return p.Nombre == nombre; }); }
        // Solo las categorias que tienen algo; las que crea la persona, delante de Otras.
        public List<string> Categorias()
        {
            List<string> l = new List<string>(Clases.Nombres); foreach (string s in puesta.Values) if (!l.Contains(s)) l.Insert(l.Count - 1, s);
            return l.FindAll(delegate(string c) { return c == "Todas" || todas.Exists(delegate(Programita p) { return Sale(p) && p.Grupo == c; }); });
        }
        bool Sale(Programita p) { return !p.Papel && !ocultas.Contains(p.Id); }
        double AnchoChapa(string s) { return H.Medida(s, 13.5, 260 * e) + 42 * e; }

        public MenuApps(Grafico g, double escala, Control hilo, string dir, Action<Programita> anclar)
        {
            this.g = g; e = escala; this.hilo = hilo; this.anclar = anclar; archivo = Path.Combine(dir, "uso.ini"); panel = Path.Combine(dir, "panel.ini"); int n;
            if (File.Exists(archivo)) foreach (string l in File.ReadAllLines(archivo)) { int i = l.IndexOf('='); if (i > 0 && int.TryParse(l.Substring(0, i), out n)) usos[l.Substring(i + 1)] = n; }
            if (File.Exists(panel)) foreach (string l in File.ReadAllLines(panel))
            {
                int i = l.IndexOf('='); if (i < 1) continue; string k = l.Substring(0, i), v = l.Substring(i + 1), a = "", b = v; int j = v.IndexOf('|'); if (j > 0) { a = v.Substring(0, j); b = v.Substring(j + 1); }
                if (k == "favorita") favoritas.Add(v); else if (k == "oculta") ocultas.Add(v); else if (k == "lista") lista = v == "si"; else if (k == "categoria" && a != "") puesta[b] = a; else if (k == "vista" && int.TryParse(a, out n)) vistas[b] = n; else if (k == "dia" && int.TryParse(a, out n)) dia[b] = n;
            }
        }
        void Guardar()
        {
            List<string> l = new List<string>(); l.Add("lista=" + (lista ? "si" : "no")); foreach (string s in favoritas) l.Add("favorita=" + s); foreach (string s in ocultas) l.Add("oculta=" + s); foreach (KeyValuePair<string, string> k in puesta) l.Add("categoria=" + k.Value + "|" + k.Key);
            foreach (KeyValuePair<string, int> k in vistas) l.Add("vista=" + k.Value + "|" + k.Key); foreach (KeyValuePair<string, int> k in dia) l.Add("dia=" + k.Value + "|" + k.Key);
            try { File.WriteAllLines(panel, l.ToArray(), Encoding.UTF8); } catch (IOException) { }
        }
        static int Hoy { get { return (int)(DateTime.Today - new DateTime(2020, 1, 1)).TotalDays; } }

        public override double Ancho { get { return 843 * e; } }
        public override double Alto { get { return Math.Min((AltoBusca + Junto + 519) * e, Tope); } }
        public override double Esquina { get { return 36; } }
        public override bool Flota { get { return true; } }
        public override double Capsula { get { return AltoBusca * e; } }
        public override double AnchoCapsula { get { return 520 * e; } }
        public override double Separa { get { return Junto * e; } }
        double Arriba { get { return (AltoBusca + Junto + 62) * e; } }
        double Hueco { get { return Alto - Arriba; } }

        public static string Llano(string s)
        {
            StringBuilder b = new StringBuilder(); foreach (char c in s.ToLowerInvariant().Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(c);
            return b.ToString();
        }
        // Lee la lista y los iconos en otro hilo para no frenar el dock.
        public void Cargar()
        {
            if (cargando || (DateTime.UtcNow - cargada).TotalSeconds < 60) return;
            cargando = true; int v = version; Dictionary<string, Programita> antes = new Dictionary<string, Programita>(); foreach (Programita p in todas) antes[p.Id] = p;
            Thread t = new Thread(delegate()
            {
                List<Programita> l = new List<Programita>();
                try
                {
                    dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                    foreach (dynamic i in sh.NameSpace("shell:AppsFolder").Items())
                    {
                        string n = ((string)i.Name).Trim(), id = i.Path, k = Llano(n); Programita p;
                        if (id.StartsWith("http", StringComparison.OrdinalIgnoreCase) || k.StartsWith("uninstall") || k.StartsWith("desinstalar")) continue;
                        if (!antes.TryGetValue(id, out p)) { p = new Programita(); p.Id = id; try { p.Ruta = i.ExtendedProperty("System.Link.TargetParsingPath") as string ?? ""; } catch (COMException) { } p.Clave = k; Clases.Poner(p); }
                        p.Nombre = n; p.Clave = k; l.Add(p);
                    }
                    l.Sort(delegate(Programita a, Programita b) { return string.Compare(a.Nombre, b.Nombre, StringComparison.CurrentCultureIgnoreCase); });
                    hilo.BeginInvoke((Action)delegate { Llegan(l); });
                    foreach (Programita q in l)
                    {
                        if (version != v) break; if (q.Icono.Ver != IntPtr.Zero && q.Hecho == v) continue;
                        Programita p = q; Bitmap grande = Win.Icono(@"shell:AppsFolder\" + p.Id); if (grande == null) continue;
                        Bitmap b = new Bitmap(128, 128, PixelFormat.Format32bppPArgb);
                        using (grande) using (Bitmap placa = Placa.Hacer(grande)) using (Graphics gr = Graphics.FromImage(b)) { p.Tono = Placa.Tono(grande); gr.InterpolationMode = InterpolationMode.HighQualityBicubic; gr.PixelOffsetMode = PixelOffsetMode.HighQuality; gr.DrawImage(placa, new Rectangle(0, 0, 128, 128)); }
                        hilo.BeginInvoke((Action)delegate { using (b) { if (p.Icono.Ver != IntPtr.Zero) viejos.Add(p.Icono); p.Icono = g.DesdeImagen(b); p.Hecho = v; } if (H != null && H.Actual == this) H.Despertar(); });
                    }
                }
                catch (InvalidOperationException) { return; } // El dock se cerro mientras se leia.
                catch (Exception) { }
                try { hilo.BeginInvoke((Action)delegate { cargando = false; cargada = DateTime.UtcNow; if (version != v) { cargada = DateTime.MinValue; Cargar(); } }); } catch (InvalidOperationException) { }
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start();
        }
        void Llegan(List<Programita> l)
        {
            bool primera = vistas.Count == 0, cambio = false; int hoy = Hoy, n; string s;
            foreach (Programita p in l)
            {
                p.Usos = usos.TryGetValue(p.Id, out n) ? n : 0; if (puesta.TryGetValue(p.Id, out s)) p.Grupo = s;
                if (!vistas.TryGetValue(p.Id, out n)) { vistas[p.Id] = n = primera ? 0 : hoy; cambio = true; } p.Nueva = n > 0 && hoy - n < 7 && p.Usos == 0 && !p.Papel;
            }
            todas = l; if (cambio) Guardar(); Filtrar(false);
        }
        // Han cambiado de forma: se rehacen todos, pero cada uno sigue a la vista hasta que llega el nuevo.
        volatile int version; readonly List<Textura> viejos = new List<Textura>();
        public void Olvidar() { foreach (Textura q in viejos) { Textura t = q; Grafico.Soltar(ref t); } viejos.Clear(); version++; cargada = DateTime.MinValue; Cargar(); }
        public int AlDia { get { int n = 0; foreach (Programita p in todas) if (p.Icono.Ver != IntPtr.Zero && p.Hecho == version) n++; return n; } }
        public override void AlAbrir() { cat = "Todas"; marcada = senala = false; busca = ""; menu = null; chapas.Fijar(0); Cargar(); Filtrar(true); entra.Fijar(1); }
        public override void AlCerrar() { menu = null; }

        // Las tuyas primero; luego las recien instaladas, las que mas usas ultimamente y, si falta sitio, las abiertas y las del dock.
        List<Programita> Fila()
        {
            List<Programita> r = new List<Programita>(); foreach (string f in favoritas) { Programita p = todas.Find(delegate(Programita q) { return q.Id == f; }); if (p != null && Sale(p)) r.Add(p); }
            if (r.Count >= Columnas) return r;
            List<Programita> m = todas.FindAll(delegate(Programita p) { return Sale(p) && !r.Contains(p); }); Dictionary<Programita, double> nota = new Dictionary<Programita, double>();
            foreach (Programita p in m) { int n; double v = p.Usos * Math.Pow(.5, dia.TryGetValue(p.Id, out n) ? Math.Max(0, Hoy - n) / 14.0 : 2); nota[p] = p.Nueva ? 1e6 : v > 0 ? 10 + v : VentanaDe(p) != IntPtr.Zero ? 2 : EnDock(p) ? 1 : Conocida(p); }
            m = m.FindAll(delegate(Programita p) { return nota[p] > 0; }); m.Sort(delegate(Programita a, Programita b) { int c = nota[b].CompareTo(nota[a]); return c != 0 ? c : string.Compare(a.Nombre, b.Nombre, StringComparison.CurrentCultureIgnoreCase); });
            foreach (Programita p in m) if (r.Count < Columnas) r.Add(p); return r;
        }
        // Para que la primera fila no empiece vacia: programas que casi todo el mundo usa.
        static double Conocida(Programita p) { string[] l = { "whatsapp", "spotify", "claude", "steam", "discord", "word", "excel", "microsoft edge", "calculadora", "fotos", "configuracion", "bloc de notas" }; int i = Array.IndexOf(l, p.Clave); return i < 0 ? 0 : .5 - i * .01; }
        void Filtrar(bool inicio)
        {
            if (H == null) return; celdas.Clear(); con.Clear(); primeras = 0; double y = 4 * e;
            if (busca.Trim() != "") y = Poner(Encontrar(busca, 999), y);
            else if (cat != "Todas") y = Poner(todas.FindAll(delegate(Programita p) { return Sale(p) && p.Grupo == cat; }), y);
            else
            {
                List<Programita> f = Fila(); if (f.Count > 0) { y = Raya(Poner(f, y)); primeras = f.Count; }
                y = Poner(todas.FindAll(delegate(Programita p) { return Sale(p) && !p.DeWindows; }), y); List<Programita> w = todas.FindAll(delegate(Programita p) { return Sale(p) && p.DeWindows; }); if (w.Count > 0) y = Poner(w, Raya(y));
            }
            alto = y + 10 * e; if (inicio) { elegida = 0; baja.Fijar(0); entra.Fijar(0); entra.Meta = 1; } elegida = Math.Max(0, Math.Min(elegida, con.Count - 1)); baja.Meta = Math.Max(0, Math.Min(baja.Meta, Math.Max(0, alto - Hueco))); Senalar(!senala); H.Despertar();
        }
        double Raya(double y) { Celda c = new Celda(); c.Y = y + 3 * e; celdas.Add(c); return y + 16 * e; }
        double Poner(List<Programita> l, double y)
        {
            int n = lista ? 2 : Columnas; double w = (lista ? 402 : Cel) * e, a = (lista ? FilaL : CelA) * e;
            for (int i = 0; i < l.Count; i++) { Celda c = new Celda(); c.P = l[i]; c.X = 19 * e + i % n * w; c.Y = y + i / n * a; c.W = w; c.A = a; celdas.Add(c); con.Add(c); }
            return y + (l.Count + n - 1) / n * a;
        }
        void Senalar(bool ya) { if (elegida >= con.Count) return; Celda c = con[elegida]; if (ya) { selX.Fijar(c.X); selY.Fijar(c.Y); } selX.Meta = c.X; selY.Meta = c.Y; }
        public void Elegir(string c) { cat = c; busca = ""; senala = false; Filtrar(true); }

        public Programita PorId(string id) { return todas.Find(delegate(Programita p) { return string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase); }); }
        public Textura IconoDe(string id) { foreach (Programita p in todas) if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) return p.Icono; return new Textura(); }
        // Por el principio del nombre, de una palabra, por sus iniciales o por dentro. Si no hay nada, se perdona una letra mal.
        public List<Programita> Encontrar(string que, int tope)
        {
            string[] pal = Llano(que).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); Dictionary<Programita, int> nota = new Dictionary<Programita, int>(); if (pal.Length == 0) return new List<Programita>();
            for (int vuelta = 0; vuelta < 2 && nota.Count == 0; vuelta++) foreach (Programita p in todas)
            {
                int peor = 0; bool vale = true; string[] suyas = p.Clave.Split(new[] { ' ', '-', '.', '(' }, StringSplitOptions.RemoveEmptyEntries); StringBuilder ini = new StringBuilder(); foreach (string s in suyas) ini.Append(s[0]);
                foreach (string s in pal)
                {
                    int i = p.Clave.IndexOf(s, StringComparison.Ordinal), n = i == 0 ? 0 : i > 0 && (" " + p.Clave).IndexOf(" " + s, StringComparison.Ordinal) >= 0 ? 1 : s.Length > 1 && suyas.Length > 1 && ini.ToString().StartsWith(s, StringComparison.Ordinal) ? 2 : i > 0 ? 3 : vuelta == 1 && Array.Exists(suyas, delegate(string q) { return Parecidas(s, q); }) ? 4 : 9;
                    if (n == 9) { vale = false; break; } peor = Math.Max(peor, n);
                }
                if (vale) nota[p] = peor;
            }
            List<Programita> r = new List<Programita>(nota.Keys);
            r.Sort(delegate(Programita a, Programita b) { int c = nota[a].CompareTo(nota[b]); if (c == 0) c = b.Usos.CompareTo(a.Usos); return c != 0 ? c : string.Compare(a.Nombre, b.Nombre, StringComparison.CurrentCultureIgnoreCase); });
            if (r.Count > tope) r.RemoveRange(tope, r.Count - tope); return r;
        }
        // Letras de diferencia entre lo escrito y el principio de una palabra.
        static bool Parecidas(string s, string q)
        {
            if (s.Length < 4 || q.Length < 3) return false; int[] a = new int[q.Length + 1]; for (int j = 0; j <= q.Length; j++) a[j] = j;
            for (int i = 1; i <= s.Length; i++) { int[] b = new int[q.Length + 1]; b[0] = i; for (int j = 1; j <= q.Length; j++) b[j] = Math.Min(Math.Min(b[j - 1], a[j]) + 1, a[j - 1] + (s[i - 1] == q[j - 1] ? 0 : 1)); a = b; }
            int m = 99; foreach (int n in a) m = Math.Min(m, n); return m <= (s.Length > 7 ? 2 : 1);
        }

        public override double Prisa { get { return 2; } }
        public override bool Paso(double dt)
        {
            double cx = 20 * e, largo = Ancho - 40 * e; bool hay = false; foreach (string s in Categorias()) { if (s == "Todas") continue; double w = AnchoChapa(s); if (s == cat) { hay = true; if (!marcada) { marcaX.Fijar(cx); marcaW.Fijar(w); } marcaX.Meta = cx; marcaW.Meta = w; } cx += w + 8 * e; }
            marcada = hay; altoChapas = Math.Max(0, cx - 28 * e - largo); chapas.Meta = Math.Max(0, Math.Min(altoChapas, chapas.Meta)); abre.Meta = menu == null ? 0 : 1; cerca.Meta = H.ConRaton && menu == null ? 1 : 0;
            return baja.Paso(dt) | marcaX.Paso(dt) | marcaW.Paso(dt) | chapas.Paso(dt) | selX.Paso(dt) | selY.Paso(dt) | entra.Paso(dt) | abre.Paso(dt) | cerca.Paso(dt);
        }
        // Encima de las categorias la rueda las pasa de lado.
        public override void Rueda(int d)
        {
            if (menu != null) return; double ry = H.ConRaton ? H.ZonaDe.Y + H.Raton.Y - H.PanelDe.Y : 9999; if (ry > (AltoBusca + Junto) * e && ry < Arriba) { chapas.Meta = Math.Max(0, Math.Min(altoChapas, chapas.Meta - d * .9 * e)); return; }
            baja.Meta = Math.Max(0, Math.Min(Math.Max(0, alto - Hueco), baja.Meta - d * .9 * e));
        }
        public override void Letra(char c)
        {
            menu = null; if (c == 8) { if (busca.Length > 0) busca = busca.Substring(0, busca.Length - 1); else return; }
            else if (c < 32 || c == 127 || busca.Length >= 60) return; else busca += c;
            bool antes = senala; senala = busca.Trim() != ""; Filtrar(true); if (!antes) Senalar(true);
        }
        public override void Tecla(Keys k)
        {
            if (menu != null) { menu.Tecla(k); return; }
            if (k == (Keys.Enter | Keys.Control)) { if (busca.Trim() != "") BuscarTodo(busca); return; }
            if (k == Keys.Enter) { if (senala && elegida < con.Count) Abrir(con[elegida].P); return; }
            if (k == (Keys.Tab | Keys.Control) || k == (Keys.Tab | Keys.Control | Keys.Shift)) { List<string> l = Categorias(); int i = l.IndexOf(cat) + ((k & Keys.Shift) != 0 ? l.Count - 1 : 1); Elegir(l[i % l.Count]); return; }
            if (con.Count == 0) return; if (k == Keys.PageDown || k == Keys.PageUp) { Rueda((int)((k == Keys.PageUp ? 1 : -1) * Hueco / e)); return; }
            int paso = k == Keys.Right || k == Keys.Tab ? 1 : k == Keys.Left || k == (Keys.Tab | Keys.Shift) ? -1 : 0, fila = k == Keys.Down ? 1 : k == Keys.Up ? -1 : 0; if (paso == 0 && fila == 0) return;
            if (!senala) { senala = true; Senalar(true); Ensenar(); return; }
            if (paso != 0) elegida = Math.Max(0, Math.Min(con.Count - 1, elegida + paso));
            else
            {
                // La mas cercana de la fila siguiente, aunque en medio haya una raya.
                Celda a = con[elegida]; int mejor = -1; for (int i = 0; i < con.Count; i++) { double dy = (con[i].Y - a.Y) * fila; if (dy < 1) continue; if (mejor < 0 || dy < (con[mejor].Y - a.Y) * fila - 1 || dy < (con[mejor].Y - a.Y) * fila + 1 && Math.Abs(con[i].X - a.X) < Math.Abs(con[mejor].X - a.X)) mejor = i; } if (mejor >= 0) elegida = mejor;
            }
            Senalar(false); Ensenar();
        }
        void Ensenar() { Celda c = con[elegida]; if (c.Y - 4 * e < baja.Meta) baja.Meta = Math.Max(0, c.Y - 4 * e); else if (c.Y + c.A > baja.Meta + Hueco - 8 * e) baja.Meta = c.Y + c.A + 8 * e - Hueco; }

        // Si ya esta abierta se va a su ventana, como al pulsarla en el dock.
        public void Abrir(Programita p) { H.Cerrar(); IntPtr v = VentanaDe(p); if (v == IntPtr.Zero) { Lanzar(p); return; } Contar(p); Win.Activar(v); }
        public void Lanzar(Programita p)
        {
            try { Process.Start("explorer.exe", "\"shell:AppsFolder\\" + p.Id + "\""); }
            catch (Exception x) { Programa.Avisar("No se pudo abrir " + p.Nombre, x.Message); return; }
            Contar(p); if (AlLanzar != null) AlLanzar(p);
        }
        public Action<Programita> AlLanzar;
        void Contar(Programita p)
        {
            int n; usos[p.Id] = p.Usos = (usos.TryGetValue(p.Id, out n) ? n : 0) + 1; p.Nueva = false; dia[p.Id] = Hoy;
            List<string> l = new List<string>(); foreach (KeyValuePair<string, int> u in usos) l.Add(u.Value + "=" + u.Key);
            try { File.WriteAllLines(archivo, l.ToArray(), Encoding.UTF8); } catch (IOException) { } Guardar();
        }

        // ---------- Menus: una lamina de vidrio encima del panel, que sigue abierto ----------
        static ToolStripMenuItem Op(string t, Action a) { ToolStripMenuItem i = new ToolStripMenuItem(t.Replace("&", "&&")); if (a != null) i.Click += delegate { a(); }; return i; }
        void Desplegar(List<ToolStripItem> l, PointF p) { ContextMenuStrip m = new ContextMenuStrip(); m.Items.AddRange(l.ToArray()); menu = new MenuVidrio(m.Items, e); menu.H = H; menu.AlElegir = delegate { menu = null; }; donde = p; abre.Fijar(0); H.Despertar(); }
        void Cambia() { Guardar(); marcada = false; if (cat != "Todas" && !Categorias().Contains(cat)) cat = "Todas"; Filtrar(false); }
        public void Favorita(Programita p) { if (!favoritas.Remove(p.Id)) favoritas.Add(p.Id); Cambia(); }
        public void Ocultar(Programita p) { if (!ocultas.Remove(p.Id)) ocultas.Add(p.Id); Cambia(); }
        public void Clasificar(Programita p, string c) { puesta.Remove(p.Id); Clases.Poner(p); if (c != null && c != p.Grupo) { puesta[p.Id] = c; p.Grupo = c; } Cambia(); }
        void Adelantar(Programita p, int d) { int i = favoritas.IndexOf(p.Id), j = i + d; if (i < 0 || j < 0 || j >= favoritas.Count) return; favoritas[i] = favoritas[j]; favoritas[j] = p.Id; Cambia(); }
        void Menu(Programita p)
        {
            List<ToolStripItem> l = new List<ToolStripItem>(); bool abierta = VentanaDe(p) != IntPtr.Zero, exe = p.Ruta.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(p.Ruta); int i = favoritas.IndexOf(p.Id);
            l.Add(Op(abierta ? "Ir a su ventana" : "Abrir", delegate { Abrir(p); })); if (abierta) l.Add(Op("Abrir otra ventana", delegate { H.Cerrar(); Lanzar(p); }));
            if (exe) l.Add(Op("Abrir como administrador", delegate { H.Cerrar(); try { ProcessStartInfo s = new ProcessStartInfo(p.Ruta); s.Verb = "runas"; s.UseShellExecute = true; Process.Start(s); Contar(p); if (AlLanzar != null) AlLanzar(p); } catch (System.ComponentModel.Win32Exception) { } })); // Se dijo que no.
            l.Add(new ToolStripSeparator()); l.Add(Op(i >= 0 ? "Quitar de la primera fila" : "Fijar en la primera fila", delegate { Favorita(p); })); if (i > 0) l.Add(Op("Mover a la izquierda", delegate { Adelantar(p, -1); })); if (i >= 0 && i < favoritas.Count - 1) l.Add(Op("Mover a la derecha", delegate { Adelantar(p, 1); }));
            if (!EnDock(p)) l.Add(Op("Dejar en el dock", delegate { anclar(p); }));
            ToolStripMenuItem c = Op("Categoría", null); List<string> n = new List<string>(Clases.Nombres); foreach (string s in puesta.Values) if (!n.Contains(s)) n.Add(s); n.Remove("Todas");
            foreach (string s in n) { string q = s; ToolStripMenuItem o = Op(q, delegate { Clasificar(p, q); }); o.Checked = p.Grupo == q; c.DropDownItems.Add(o); } c.DropDownItems.Add(new ToolStripSeparator()); c.DropDownItems.Add(Op("Nueva categoría…", delegate { Pedir("Nueva categoría para " + p.Nombre, delegate(string s) { Clasificar(p, s.Replace('|', ' ').Trim()); }); })); l.Add(c);
            l.Add(Op(ocultas.Contains(p.Id) ? "Volver a mostrar" : "Ocultar de este panel", delegate { Ocultar(p); })); l.Add(new ToolStripSeparator());
            if (File.Exists(p.Ruta)) l.Add(Op("Ver en su carpeta", delegate { H.Cerrar(); Process.Start("explorer.exe", "/select,\"" + p.Ruta + "\""); })); if (!p.DeWindows) l.Add(Op("Desinstalar…", delegate { H.Cerrar(); Process.Start("ms-settings:appsfeatures"); })); else if (l[l.Count - 1] is ToolStripSeparator) l.RemoveAt(l.Count - 1);
            Desplegar(l, H.Raton);
        }
        void Mas()
        {
            List<ToolStripItem> l = new List<ToolStripItem>(); if (busca.Trim() != "") { l.Add(Op("Buscar «" + busca.Trim() + "» también en archivos y en la web", delegate { BuscarTodo(busca); })); l.Add(new ToolStripSeparator()); }
            ToolStripMenuItem a = Op("Cuadrícula", delegate { VerLista(false); }), b = Op("Lista", delegate { VerLista(true); }); a.Checked = !lista; b.Checked = lista; l.Add(a); l.Add(b);
            List<Programita> o = todas.FindAll(delegate(Programita p) { return ocultas.Contains(p.Id); }); if (o.Count > 0) { ToolStripMenuItem s = Op("Volver a mostrar", null); foreach (Programita x in o) if (s.DropDownItems.Count < 12) { Programita p = x; s.DropDownItems.Add(Op(p.Nombre, delegate { Ocultar(p); })); } l.Add(s); }
            l.Add(new ToolStripSeparator()); l.Add(Op("Ajustes del dock", Ajustes)); l.Add(Op("Configuración de Windows", delegate { H.Cerrar(); Process.Start("ms-settings:"); })); l.Add(new ToolStripSeparator());
            l.Add(Op("Bloquear", delegate { H.Cerrar(); LockWorkStation(); })); l.Add(Op("Suspender", delegate { H.Cerrar(); Application.SetSuspendState(PowerState.Suspend, false, false); }));
            // Apagar y reiniciar piden un segundo clic.
            ToolStripMenuItem r = Op("Reiniciar", null), f = Op("Apagar", null); r.DropDownItems.Add(Op("Sí, reiniciar ahora", delegate { Energia("/r /t 0"); })); f.DropDownItems.Add(Op("Sí, apagar ahora", delegate { Energia("/s /t 0"); })); l.Add(r); l.Add(f);
            Desplegar(l, H.Raton);
        }
        public void VerLista(bool si) { lista = si; Guardar(); Filtrar(true); }
        void Energia(string orden) { H.Cerrar(); ProcessStartInfo i = new ProcessStartInfo("shutdown.exe", orden); i.CreateNoWindow = true; i.UseShellExecute = false; Process.Start(i); }

        public override void Pintar(double x, double y, double op)
        {
            double W = Ancho, A = Alto, bx = x + (W - AnchoCapsula) / 2, by = y + Capsula / 2;
            // Buscador. El cursor lleva un halo de color, como si la luz pasara por el vidrio.
            H.Simbolo("\uE721", 24, bx + 46 * e, by, .75 * op); double tx = bx + 76 * e, tw = busca == "" ? 0 : H.Texto(busca, 22, 350 * e, tx - 2 * e, by, 0, op); if (busca == "") H.Texto("Busca una aplicación", 22, 350 * e, tx + 5 * e, by, 0, .55 * op);
            H.Brillo(tx + tw + e, by - 9 * e, 24 * e, new float[] { .30f, .62f, 1f }, .75 * op); H.Brillo(tx + tw + e, by + 10 * e, 22 * e, new float[] { 1f, .55f, .20f }, .60 * op);
            H.Fondo(tx + tw, by - 13 * e, 2 * e, 26 * e, 1.01, .95 * op, null); H.Boton("mas", bx + AnchoCapsula - 68 * e, by - 20 * e, 44 * e, 40 * e, 20 * e, menu != null ? .10 : 0, op, Mas); H.Simbolo("\uE712", 18, bx + AnchoCapsula - 46 * e, by, .7 * op);

            // El cuerpo aparece segun se derrama el vidrio, y una luz tenue sigue al raton por dentro.
            double fin = y + A - 1.5 * e, rx = H.Raton.X, my_ = H.Raton.Y; izqda = x; dcha = x + W;
            if (cerca.X > .01 && my_ > y + (AltoBusca + Junto) * e) { Recorte(x + 2 * e, y + (AltoBusca + Junto + 2) * e, W - 4 * e, Math.Max(1, fin - y - (AltoBusca + Junto + 2) * e)); H.Brillo(rx, my_, 210 * e, Luz, .13 * op * cerca.X); }
            // Categorias.
            double chy = y + (AltoBusca + Junto + 18) * e, chh = 31 * e, tenue = busca == "" ? 1 : .5, izq = x + 14 * e, der = x + W - 14 * e; Recorte(izq, chy - 2 * e, der - izq, chh + 4 * e); double chx = x + 20 * e - chapas.X;
            if (marcada) H.Fondo(x + marcaX.X - chapas.X, chy, marcaW.X, chh, chh / 2, .34 * op * tenue, null);
            foreach (string s in Categorias()) { if (s == "Todas") continue; string q = s; double w = AnchoChapa(s), z0 = Math.Max(chx, izq), z1 = Math.Min(chx + w, der); if (z1 - z0 > 8) { H.Fondo(chx, chy, w, chh, chh / 2, (H.Encima("cat-" + s) ? .20 : .11) * op * tenue, null); H.Boton("cat-" + s, z0, chy, z1 - z0, chh, chh / 2, 0, 0, delegate { Elegir(q == cat && busca == "" ? "Todas" : q); }); H.Simbolo(Dibujo(s), 14, chx + 20 * e, chy + chh / 2, .85 * op * (.4 + .6 * tenue)); H.Texto(s, 13.5, 260 * e, chx + 31 * e, chy + chh / 2, 0, op * (.4 + .6 * tenue)); } chx += w + 8 * e; }

            double top = y + Arriba; Recorte(x, top, W, Math.Max(1, fin - top)); double lado = lista ? 36 * e : Lado * e;
            if (senala && con.Count > 0) { double sx = x + selX.X, sy = top + selY.X - baja.X, m = 5 * e; if (lista) H.Fondo(sx + 4 * e, sy + 2 * e, con[0].W - 8 * e, con[0].A - 4 * e, 14 * e, .20 * op, null); else H.Fondo(sx + (Cel * e - lado) / 2 - m, sy + 9 * e - m, lado + 2 * m, lado + 2 * m, 20 * e, .42 * op, null); }
            int n = -1; foreach (Celda c in celdas)
            {
                if (c.P != null) n++; double cx = x + c.X, cy = top + c.Y - baja.X; if (cy > fin || cy + c.A < top) continue;
                // Al cambiar de categoria las filas se aclaran una detras de otra. Los iconos nunca cambian de tamano ni de sitio.
                double t = Math.Max(0, Math.Min(1, entra.X * 1.7 - .7 * Math.Max(0, Math.Min(1, (cy - top) / Hueco)))), o = op * t;
                if (c.P == null) { H.Fondo(x + 20 * e, cy + 4 * e, W - 40 * e, Math.Max(1, e), 1.01, .30 * o, null); continue; }
                Programita p = c.P; string id = "app" + n; double ry = Math.Max(cy, top), rh = Math.Min(cy + c.A, fin) - ry; bool aqui = H.Encima(id);
                if (rh > 4) { Zona z = H.Boton(id, cx + 2 * e, ry, c.W - 4 * e, rh, 14 * e, 0, 0, delegate { Abrir(p); }); z.Derecho = delegate { Menu(p); }; z.Saca = delegate { return Llevar(p); }; }
                double dx = rx - cx - (lista ? 34 * e : c.W / 2), dy = my_ - cy - (lista ? c.A / 2 : (9 + Lado / 2) * e), lupa = lista ? 0 : cerca.X * Math.Exp(-(dx * dx + dy * dy) / (2 * 62 * 62 * e * e)), l = lado, mx = lista ? cx + 34 * e : cx + c.W / 2, my = lista ? cy + c.A / 2 : cy + (9 + Lado / 2) * e; if (lupa > .02) H.Brillo(mx, my, 88 * e, p.Tono ?? Luz, .62 * o * lupa * lupa); if (lista && aqui) H.Fondo(cx + 4 * e, cy + 2 * e, c.W - 8 * e, c.A - 4 * e, 14 * e, .10 * o, null);
                if (p.Icono.Ver != IntPtr.Zero) { H.G.Pieza(p.Icono, mx - l * .625, my - l * .58, l * 1.25, l * 1.25, 1, .35 * o, Placa.Activa ? 2 : 1); H.G.Pieza(p.Icono, mx - l / 2, my - l / 2, l, l, 0, o, 1 + .08 * lupa); }
                else H.Fondo(mx - l / 2, my - l / 2, l, l, 14 * e, .12 * o, null);
                if (lista) { H.Texto(p.Nombre, 14, c.W - 84 * e, cx + 62 * e, cy + c.A / 2 - 8 * e, 0, o); H.Texto(p.Nueva ? "Recién instalada" : p.Grupo, 11.5, c.W - 84 * e, cx + 62 * e, cy + c.A / 2 + 10 * e, 0, .6 * o); continue; }
                double ty = cy + 87 * e, an = H.Texto(p.Nombre, 13.5, (p.Nueva ? 94 : 106) * e, mx + (p.Nueva ? 5 * e : 0), ty, .5, o); if (p.Nueva) H.Fondo(mx - an / 2 - 7 * e, ty - 3 * e, 7 * e, 7 * e, 3.5 * e, o, new float[] { .20f, .60f, 1f });
            }
            H.G.Recortar(Rectangle.Empty);
            if (con.Count == 0) { bool sin = todas.Count > 0; H.Texto(!sin ? "Leyendo tus aplicaciones…" : "Ninguna aplicación se llama así", 15, 600 * e, x + W / 2, top + Hueco / 2 - 30 * e, .5, .8 * op); if (sin && busca.Trim() != "") { H.Boton("todo", x + W / 2 - 150 * e, top + Hueco / 2 - 4 * e, 300 * e, 36 * e, 18 * e, .14, op, delegate { BuscarTodo(busca); }); H.Texto("Buscar en archivos y en la web", 13.5, 280 * e, x + W / 2, top + Hueco / 2 + 14 * e, .5, op); } }
            else if (alto > Hueco) { double bh = Hueco * Hueco / alto, sitio = Hueco - bh - 34 * e; H.Fondo(x + W - 9 * e, top + sitio * Math.Max(0, Math.Min(1, baja.X / (alto - Hueco))), 4 * e, bh, 2 * e, .28 * op, null); }

            if (menu != null)
            {
                H.Boton("fuera", x, y, W, A, 1, 0, 0, delegate { menu = null; H.Despertar(); }).Derecho = delegate { menu = null; H.Despertar(); };
                double mw = menu.Ancho, ma = menu.Alto, ux = Math.Max(x + 8 * e, Math.Min(x + W - mw - 8 * e, donde.X)), uy = Math.Max(y + 8 * e, Math.Min(y + A - ma - 8 * e, donde.Y)), v = Math.Max(0, Math.Min(1, abre.X));
                H.Vidrio(ux, uy, mw, ma, 20 * e, -.70f, .30f, op * v); if (v > .3) menu.Pintar(ux, uy, op * (v - .3) / .7);
            }
        }
        double izqda, dcha; // Bordes del vidrio mientras se derrama.
        void Recorte(double x, double y, double w, double h) { double a = Math.Max(x, izqda), b = Math.Min(x + w, dcha); x = a; w = Math.Max(1, b - a); H.G.Recortar(new Rectangle((int)x, (int)y, (int)w, (int)h)); }
    }

    static partial class Programa
    {
        // Recorre el panel de aplicaciones: filas, busqueda, categorias, menus y clic fuera. Solo abre y cierra el Mapa de caracteres.
        static void PruebaApps(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; MenuApps m = d.MenuDe; Hoja h = d.HojaDe; const string M = "Mapa de caracteres";
            Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); }, di = delegate(string s) { log.AppendLine(s); }; Action<string, MouseButtons> pulsa = delegate(string id, MouseButtons q) { h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(q == MouseButtons.Left); h.Levantar(q); }; Action<string> clic = delegate(string id) { pulsa(id, MouseButtons.Left); };
            Action<string> busca = delegate(string s) { while (m.Busqueda != "") m.Letra((char)8); foreach (char c in s) m.Letra(c); }; Action lejos = delegate { h.Mover(new Point(h.PanelDe.Right - 3, h.PanelDe.Bottom - 40)); }; int antes = 0; string nombre = "";
            en(6500, delegate { d.Pulsa("Inicio"); }); foreach (int ms in new[] { 40, 30, 30, 30, 30 }) { string q = "abre" + pasos.Count; en(ms, delegate { foto(q); }); } en(1100, delegate { foto("panel"); h.Mover(h.Sitio("app9")); }); en(700, delegate { foto("raton"); h.Mover(new Point(-9999, -9999)); di("Primera fila: " + m.Primeras + ", debajo " + m.Visibles + ", categorías " + (m.Categorias().Count - 1)); m.Rueda(-420); });
            en(700, delegate { foto("baja"); m.Rueda(9999); m.Tecla(Keys.Down); string a = m.Elegida; m.Tecla(Keys.Right); m.Tecla(Keys.Down); di("Flechas: " + (a != "" && m.Elegida != a)); }); en(500, delegate { foto("flechas"); busca("mapa d"); }); en(600, delegate { foto("busca"); di("Buscar: " + m.Primera + ", marcada " + (m.Elegida == m.Primera)); busca("mdc"); di("Iniciales: " + (m.Primera == M)); busca("calculadara"); di("Con una letra mal: " + m.Primera); busca("zzqqxx"); });
            en(500, delegate { foto("nada"); di("Sin resultados: " + m.Visibles + ", ofrece buscar fuera " + (h.Botones("todo").Count == 1)); busca(""); clic("cat-Juegos"); }); en(700, delegate { foto("juegos"); di("Categoría: " + m.Categoria); h.Cuadro(null); clic("cat-Juegos"); di("Otro clic: " + m.Categoria); });
            en(500, delegate { busca("mapa de"); }); en(500, delegate { pulsa("app0", MouseButtons.Right); }); en(500, delegate { foto("menu"); di("Clic derecho: menú " + m.ConMenu + ", panel abierto " + h.Abierta); clic("linea3"); });
            en(400, delegate { Programita p = m.De(M); busca(""); di("Elegir en el menú, panel abierto " + h.Abierta + ", menú " + m.ConMenu); di("Fijada en la primera fila: " + (m.Primera == M)); m.Clasificar(p, "Mis cosas"); di("Categoría nueva: " + m.Categorias().Contains("Mis cosas")); m.Clasificar(p, null); di("Y de vuelta: " + p.Grupo); antes = m.Visibles; m.Ocultar(p); di("Ocultar: " + (m.Visibles - antes)); m.Ocultar(p); });
            en(400, delegate { clic("mas"); }); en(500, delegate { foto("mas"); clic("linea1"); }); en(700, delegate { foto("lista"); di("Vista de lista, panel abierto " + h.Abierta); m.VerLista(false); Grafico.Claro = true; h.Cuadro(null); }); en(900, delegate { foto("claro"); Grafico.Claro = false; });
            en(500, delegate { Rectangle r = h.PanelDe; h.Mover(new Point(r.X + 20, r.Y + 20)); h.Pulsar(); h.Levantar(MouseButtons.Left); di("Clic junto al buscador lo cierra: " + !h.Abierta); }); en(900, delegate { d.Pulsa("Inicio"); }); en(900, delegate { nombre = m.Primera; clic("app0"); }); en(2200, delegate { di("Abrir " + nombre + ": " + d.Estado(M).Split(';')[0]); d.Pulsa("Inicio"); });
            en(900, delegate { clic("app0"); }); en(1500, delegate { di("Otra vez va a la misma ventana: " + d.Estado(M).Split(';')[0] + ", al frente " + Win.Titulo(Win.GetForegroundWindow())); d.CerrarApp(M); });
            en(1200, delegate { d.Pulsa("Notificaciones"); }); en(900, delegate { h.Cerrar(); di("Recuerda lo fijado: " + File.ReadAllText(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "panel.ini")).Contains("favorita=")); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); });
            Correr(pasos, log, dir);
        }
    }
}
