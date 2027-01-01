using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    static class Letra
    {
        public const string Normal = "Segoe UI Semibold", Simbolos = "Segoe Fluent Icons", Negra = "Segoe Bold", Fina = "Segoe Regular"; // Las dos ultimas son solo la clave: el nombre de verdad lo da Buena.
        // La letra nueva de Windows 11 si esta; en otro Windows, la de siempre.
        static readonly string Texto = Hay("Segoe UI Variable Text Semibold"), Titulo = Hay("Segoe UI Variable Display Semib"), Lisa = Hay("Segoe UI Variable Text") == Normal ? "Segoe UI" : "Segoe UI Variable Text";
        static string Hay(string f) { using (Font x = new Font(f, 12)) return x.Name == f ? f : Normal; }
        public static string Buena(string f, double tam) { return f == Negra || f == Fina ? Lisa : f != Normal ? f : tam >= 18 ? Titulo : Texto; }
        // Cargar una letra cuesta; con guardarlas, el primer cuadro de un panel no se atasca.
        [ThreadStatic] static Dictionary<string, Font> cargadas; [ThreadStatic] static Graphics regla;
        static Font De(string n, float t, bool negra = false) { if (cargadas == null) cargadas = new Dictionary<string, Font>(); string k = n + t + negra; Font f; if (!cargadas.TryGetValue(k, out f)) cargadas[k] = f = new Font(n, t, negra ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); return f; }
        public static Textura Crear(Grafico g, double escala, string s, double tam, double tope, string fuente, out int w, out int h)
        {
            if (s.Length == 0) s = " ";
            Font f = De(Buena(fuente, tam), (float)(tam * escala), fuente == Negra);
            if (fuente == Simbolos) { int l = (int)Math.Ceiling(tam * escala); w = h = l + 4; using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) { using (Graphics gr = Graphics.FromImage(b)) { float q = (float)(tam * escala); Signos.Pintar(gr, s, f, new RectangleF((w - q) / 2, (h - q) / 2, q, q)); } return g.DesdeImagen(b); } }
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces; sf.Trimming = StringTrimming.EllipsisCharacter;
                if (regla == null) { regla = Graphics.FromImage(new Bitmap(1, 1)); regla.TextRenderingHint = TextRenderingHint.AntiAlias; } float junta = tam >= 18 ? .98f : .985f; SizeF m = regla.MeasureString(s, f, 4000, sf);
                w = (int)Math.Ceiling(Math.Min(m.Width * junta, tope)) + 4; h = (int)Math.Ceiling(m.Height) + 2;
                using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    // Se dibuja cuatro veces mas ancho y se encoge: cada letra cae en su sitio exacto, no en pixeles enteros, y quedan un poco mas juntas.
                    using (Bitmap a = new Bitmap(w * 4, h, PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics gr = Graphics.FromImage(a)) { gr.TextRenderingHint = TextRenderingHint.AntiAlias; gr.ScaleTransform(4 * junta, 1); gr.DrawString(s, f, Brushes.White, new RectangleF(2 / junta, 1, (w - 2) / junta + .5f, h), sf); }
                        using (Graphics gr = Graphics.FromImage(b)) { gr.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy; gr.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; gr.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; gr.DrawImage(a, new Rectangle(0, 0, w, h), 0, 0, w * 4, h, GraphicsUnit.Pixel); }
                    }
                    return g.DesdeImagen(b);
                }
            }
        }
    }

    // Ventana casi invisible que recibe el raton y el teclado del panel.
    sealed class EntradaHoja : Form
    {
        public Action Pide;
        public bool SinFoco; protected override bool ShowWithoutActivation { get { return SinFoco; } }
        // Soltar Alt no debe abrir el menu de sistema de esta ventana, que se comeria la siguiente tecla.
        protected override void WndProc(ref Message m) { if (m.Msg == 0x112 && ((long)m.WParam & 0xfff0) == 0xF100) return; if (m.Msg == 0x21 && SinFoco) { m.Result = (IntPtr)3; return; } base.WndProc(ref m); }
        public EntradaHoja() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; MinimumSize = new Size(1, 1); Opacity = 0.01; Text = Programa.Nombre; }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8 | 0x80; return p; } }
        protected override bool IsInputKey(Keys k) { return true; }
        protected override bool ProcessDialogKey(Keys k) { return false; }
        protected override void OnFormClosing(FormClosingEventArgs e) { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Pide(); } base.OnFormClosing(e); }
    }

    // Lo que se ve dentro del panel. Cada boton se apunta al dibujarse, asi que dibujo y clic nunca se separan.
    abstract class Contenido
    {
        public Hoja H;
        public abstract double Ancho { get; }
        public abstract double Alto { get; }
        public virtual double Esquina { get { return 32; } }
        public abstract void Pintar(double x, double y, double op);
        public virtual bool Continuo { get { return false; } } // El contenido no se oculta mientras el panel cambia de tamano.
        public virtual double Prisa { get { return 1; } } // Cuanto corre al abrirse y al cerrarse.
        public virtual bool AlInstante { get { return false; } } // Sale de una vez, sin cascada ni deslizarse.
        public virtual bool Flota { get { return false; } } // Aparece suelto en su sitio, en vez de nacer del dock o de la barra.
        public virtual bool SinOnda { get { return false; } } // Al pulsar no corre una onda por todo el vidrio.
        public virtual double Capsula { get { return 0; } } // Alto de una pieza de vidrio aparte, encima del panel.
        public virtual double AnchoCapsula { get { return Ancho; } }
        public virtual double Separa { get { return 0; } }
        public virtual RectangleF[] Piezas { get { return null; } } // Laminas de vidrio sueltas en lugar de un panel, contadas desde la esquina de lo de dentro.
        public virtual void AlAbrir() { }
        public virtual void AlCerrar() { }
        public virtual void Rueda(int d) { }
        public virtual void Letra(char c) { }
        public virtual void Tecla(Keys k) { }
        public virtual bool Paso(double dt) { return false; }
    }

    sealed class Zona { public RectangleF R; public string Id; public Action Clic, Derecho; public Action<double> Arrastre; public Func<bool> Saca; } // Saca: empieza a llevarse lo que hay en ese boton fuera del panel.

    // Dibujo y botones que comparten los paneles y la barra superior.
    abstract class Pincel
    {
        public Grafico G; public double E; protected Textura blanco;
        protected readonly List<Zona> zonas = new List<Zona>(); protected Zona pulsada; protected string encima = ""; protected PointF raton = new PointF(-1, -1);
        sealed class Rot { public Textura T; public int W, H, Vez; }
        readonly Dictionary<string, Rot> letras = new Dictionary<string, Rot>();
        protected void Preparar(Grafico g, double e) { G = g; E = e; using (Bitmap b = new Bitmap(4, 4, PixelFormat.Format32bppPArgb)) blanco = G.DesdeImagen(b); }
        // Los textos que llevan un buen rato sin dibujarse se sueltan. Los que se estan viendo, nunca.
        // Por tiempo y no por cuadros: un widget dibuja muy pocos y sus cifras cambian sin parar.
        int limpio; protected virtual int Guardados { get { return 60; } }
        protected void Limpiar()
        {
            int ahora = Environment.TickCount; if (letras.Count <= Guardados || unchecked(ahora - limpio) < 5000) return; limpio = ahora; List<string> viejas = new List<string>(); foreach (KeyValuePair<string, Rot> q in letras) if (unchecked(ahora - q.Value.Vez) > 20000) viejas.Add(q.Key);
            foreach (string k in viejas) { Rot r = letras[k]; Grafico.Soltar(ref r.T); letras.Remove(k); }
        }
        public int Textos { get { return letras.Count; } }
        protected Zona Bajo() { for (int i = zonas.Count - 1; i >= 0; i--) if (zonas[i].R.Contains(raton)) return zonas[i]; return null; }
        public List<Zona> Zonas { get { return zonas; } } public bool ConRaton { get { return raton.X >= 0; } }
        public PointF Raton { get { return raton; } }
        public bool Encima(string id) { return encima == id; }
        // Los realces se encienden y se apagan poco a poco. Cada boton recuerda su luz mientras se siga dibujando.
        sealed class Luz { public double V; public int Vez; }
        readonly Dictionary<string, Luz> luces = new Dictionary<string, Luz>(); int vez; double paso_; protected bool Luciendo;
        protected void Compas(double dt) { vez++; paso_ = dt; Luciendo = false; if (luces.Count > 400) luces.Clear(); }
        double Encender(string id, double meta, double nace)
        {
            Luz l; if (!luces.TryGetValue(id, out l)) luces[id] = l = new Luz { Vez = -9 }; if (l.Vez < vez - 1) l.V = encima == id ? nace : meta; if (l.Vez == vez) return l.V; l.Vez = vez;
            l.V += (meta - l.V) * (1 - Math.Exp(-paso_ * (meta > l.V ? 26 : 13))); if (Math.Abs(meta - l.V) < .004) l.V = meta; else Luciendo = true; return l.V;
        }
        Rot Buscar(string s, double tam, double tope, string fuente)
        {
            if (fuente != Letra.Simbolos) s = Idioma.De(s); string k = fuente[6] + "|" + tam + "|" + (int)tope + "|" + s; Rot r;
            if (!letras.TryGetValue(k, out r)) { r = new Rot(); r.T = Letra.Crear(G, E, s, tam, tope, fuente, out r.W, out r.H); letras[k] = r; }
            r.Vez = Environment.TickCount; return r;
        }
        // Lo que se escribe y no cabe: se ve el final, que es donde se esta escribiendo.
        string colaDe = "", cola = ""; public string Cola(string s, double tam, double tope)
        {
            string k = tam + "|" + (int)tope + "|" + s; if (k == colaDe) return cola; int a = 0, b = s.Length; if (Medida(s, tam, 9999) <= tope) b = 0;
            while (a < b) { int m = (a + b) / 2; if (Medida("…" + s.Substring(m), tam, 9999) <= tope) b = m; else a = m + 1; }
            colaDe = k; return cola = a == 0 ? s : "…" + s.Substring(a).TrimStart();
        }
        public double Medida(string s, double tam, double tope, string fuente = Letra.Normal) { return Buscar(s, tam, tope, fuente).W; }
        // ---------- Piezas de dibujo ----------
        public Zona Boton(string id, double bx, double by, double bw, double bh, double radio, double base_, double op, Action clic, string dentro = null)
        {
            Zona z = new Zona(); z.R = new RectangleF((float)bx, (float)by, (float)bw, (float)bh); z.Id = id; z.Clic = clic; zonas.Add(z);
            double o = base_ + (encima == id || dentro != null && encima != "" && Array.IndexOf(dentro.Split( ), encima) >= 0 ? /* dentro: botones que lleva encima; al pasar a ellos este sigue encendido. */ (pulsada != null && pulsada.Id == id ? .16 : .11) : 0); o = Encender(id, o, base_); Fondo(bx, by, bw, bh, radio, o * op, null); return z;
        }
        // Zona que se pulsa sin dibujarse, para lo que ya ensena por si mismo que esta cogido.
        public Zona Toque(string id, double bx, double by, double bw, double bh, Action clic) { Zona z = new Zona(); z.R = new RectangleF((float)bx, (float)by, (float)bw, (float)bh); z.Id = id; z.Clic = clic; zonas.Add(z); return z; }
        public double Alumbra(string id) { return Encender("*" + id, encima == id ? 1 : 0, 0); }
        public void Fondo(double bx, double by, double bw, double bh, double radio, double op, float[] tono) { G.Tono = tono; G.Filo = bh >= 20 && bw >= 20 && radio >= 7; G.Pieza(blanco, bx, by, bw, bh, 2, op, Math.Max(1.01, radio)); G.Tono = null; G.Filo = false; }
        public void Anillo(double cx, double cy, double radio, double grosor, double parte, double op, float[] tono) { G.Trazo(blanco, cx, cy, radio, 5, grosor, parte, 0, op, tono); }
        public void Raya(double cx, double cy, double radio, double grosor, double angulo, double desde, double op, float[] tono) { G.Trazo(blanco, cx, cy, radio, 6, grosor, angulo, desde, op, tono); }
        // Luz suave y redonda, por ejemplo la que sigue al raton.
        public void Brillo(double cx, double cy, double r, float[] tono, double op) { G.Tono = tono; G.Pieza(blanco, cx - r, cy - r, r * 2, r * 2, 4, op, Grafico.Segun(.15, 1)); G.Tono = null; }
        // lado: 0 izquierda, .5 centro, 1 derecha. Devuelve el ancho dibujado.
        public double Texto(string s, double tam, double tope, double tx, double ty, double lado, double op, string fuente = Letra.Normal, double brillo = 1)
        {
            Rot r = Buscar(s, tam, tope, fuente);
            G.Pieza(r.T, Math.Round(tx - r.W * lado), Math.Round(ty - r.H / 2.0), r.W, r.H, 3, op, brillo); return r.W;
        }
        public void Simbolo(string s, double tam, double tx, double ty, double op, double brillo = 1) { Texto(s, tam, 999, tx, ty, .5, op, Letra.Simbolos, brillo); }
        public void SimboloDe(string s, double tam, double tx, double ty, double op, float[] tono) { G.Tono = tono; Texto(s, tam, 999, tx, ty, .5, op, Letra.Simbolos); G.Tono = null; }
    }

    // Panel de vidrio. Al abrirse aparece ya en su sitio y con su medida; solo crece si crece su contenido, y sin pasarse.
    sealed class Hoja : Pincel
    {
        protected override int Guardados { get { return 260; } } // Los paneles se abren y se cierran: sus textos se guardan para que salgan sin tirones.
        readonly Lienzo lienzo = new Lienzo(); public readonly EntradaHoja Entrada = new EntradaHoja();
        readonly bool animar; public bool Simulado, Ocupada;
        readonly Action despertar; readonly Func<Estilo> estilo; public Action AlCerrar;
        readonly Muelle luz = new Muelle(0, 90, 19), x = new Muelle(0, 300, 35), y = new Muelle(0, 300, 35), w = new Muelle(0, 300, 35), h = new Muelle(0, 300, 35), ver = new Muelle(0, 260, 33), aire = new Muelle(1, 420, 41), bi = new Muelle(0, 300, 35), bt = new Muelle(0, 300, 35), bd = new Muelle(0, 300, 35), bb = new Muelle(0, 300, 35); double lejos0, suelto0, suelto, tiembla, fase, ondaR, ondaF; PointF fuente; public Func<Point> DeDonde; public Point? NaceEn; /* Punto del clic que la abre; vale una vez. */ public Func<Contenido, Point> SuIcono; PointF onda; public PointF Fuente { get { return new PointF(zona.X + fuente.X, zona.Y + fuente.Y); } } public PointF VidrioEn { get { return new PointF((float)(zona.X + (bi.X + bd.X) / 2), (float)(zona.Y + (bt.X + bb.X) / 2)); } }
        // Un panel con icono propio en el dock sale de el y vuelve a el, se abra con el raton o con el teclado.
        bool DeSuIcono(Contenido c) { if (!c.Flota || SuIcono == null) return false; Point o = SuIcono(c); if (o.IsEmpty || !zona.Contains(o)) return false; fuente = new PointF(o.X - zona.X, o.Y - zona.Y); return true; } readonly Ritmo compas = new Ritmo(); Contenido preparado;
        Captura captura; int turno; bool monta; Rectangle zona, monitor; int pendiente; double antes; IntPtr foco;
        readonly System.Diagnostics.Stopwatch reloj = System.Diagnostics.Stopwatch.StartNew();
        double centro, suelo; // bi, bt, bd, bb: los cuatro bordes del vidrio, que fluyen cada uno a su paso. Lo de dentro nunca cambia de medida.
        void Bordes(double l, double t, double r, double b) { Llevar(bi, l, l < bi.X); Llevar(bt, t, t < bt.X); Llevar(bd, r, r > bd.X); Llevar(bb, b, b > bb.X); lejos0 = Math.Max(1, Lejos); }
        // El borde que va delante corre mas que el que se queda atras: asi se estira como una gota.
        static void Llevar(Muelle m, double meta, bool delante) { m.Meta = meta; m.Fuerza = delante ? 430 : 230; m.Freno = 2 * Math.Sqrt(m.Fuerza); }
        double Lejos { get { double q = 0; foreach (Muelle m in new[] { bi, bt, bd, bb }) q = Math.Max(q, Math.Abs(m.Meta - m.X)); return q; } }
        void Asentar() { bi.Fijar(x.Meta); bt.Fijar(y.Meta); bd.Fijar(x.Meta + w.Meta); bb.Fijar(y.Meta + h.Meta); lejos0 = 1; }
        void Gota(bool ya) { double r = 20 * E; if (ya) { bi.Fijar(fuente.X - r); bd.Fijar(fuente.X + r); bt.Fijar(fuente.Y - r); bb.Fijar(fuente.Y + r); } else { Bordes(fuente.X - r, fuente.Y - r, fuente.X + r, fuente.Y + r); foreach (Muelle m in new[] { bi, bt, bd, bb }) { m.Fuerza = 420; m.Freno = 41; } } }
        bool sacando, izquierdo; Point dedo, desde; public Action<Point> AlSacar; public Action<Point, bool> AlSoltar; public bool Sacando { get { return sacando; } }
        public double Suelto { get { return suelto; } } // 0 recien nacido como gota, 1 panel del todo formado.
        // Al arrepentirse a medio cerrar, el vidrio se da la vuelta donde esta: sin inercia y con los cuatro bordes a la vez, no se pasa de su medida.
        void Retomar() { Bordes(x.Meta, y.Meta, x.Meta + w.Meta, y.Meta + h.Meta); foreach (Muelle m in new[] { bi, bt, bd, bb }) { m.V = 0; m.Fuerza = 420; m.Freno = 41; } }
        public Action<Hoja, double, double, double> AlMedir; public bool DesdeArriba; public double ZonaW = 1400, ZonaH = 680;
        public bool Activa, Abierta; public Contenido Actual; public int Cuadros;

        public Hoja(Grafico padre, double escala, bool animar, bool prueba, Func<Estilo> estilo, Action despertar)
        {
            this.animar = animar; Simulado = prueba; this.despertar = despertar; this.estilo = estilo;
            zona = new Rectangle(0, 0, 64, 64); lienzo.Bounds = zona; IntPtr v = lienzo.Handle; Win.SetLayeredWindowAttributes(v, 0, 255, 2);
            Win.SetWindowDisplayAffinity(v, 0x11); Win.SetWindowDisplayAffinity(Entrada.Handle, 0x11);
            Preparar(new Grafico(v, 64, 64, padre), escala);
            Entrada.Pide = Cerrar; Entrada.Cursor = Cursors.Default;
            Entrada.MouseMove += delegate { if (!Simulado) Mover(Cursor.Position); };
            Entrada.MouseDown += delegate(object s, MouseEventArgs e) { if (!Simulado) { Mover(Cursor.Position); Pulsar(e.Button == MouseButtons.Left); } };
            Entrada.MouseUp += delegate(object s, MouseEventArgs e) { if (!Simulado) { Mover(Cursor.Position); Levantar(e.Button); } };
            Entrada.MouseLeave += delegate { if (!Simulado && pulsada == null) { raton = new PointF(-1, -1); Despertar(); } };
            Entrada.MouseWheel += delegate(object s, MouseEventArgs e) { if (Actual != null) { Actual.Rueda(e.Delta); Despertar(); } };
            Entrada.KeyPress += delegate(object s, KeyPressEventArgs e) { if (Actual != null && Abierta) { Actual.Letra(e.KeyChar); Despertar(); } };
            Entrada.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { Cerrar(); Win.SetForegroundWindow(foco); } else if (Actual != null && Abierta) { Actual.Tecla(e.KeyData); Despertar(); } };
            Entrada.Deactivate += delegate { if (!Simulado && !Ocupada) Cerrar(); };
        }
        public double MaxAlto { get { return DesdeArriba ? monitor.Bottom - suelo - 16 * E : suelo - monitor.Top - 16 * E; } }

        // centroX y abajo: punto del dock del que sale el panel, en coordenadas de pantalla.
        public void Abrir(Contenido c, double centroX, double abajo, Rectangle pantalla, bool desdeArriba = false, bool enfocar = true)
        {
            if (Abierta && Actual == c) { Cerrar(); return; }
            if (Actual != null && Actual != c && Abierta) Actual.AlCerrar();
            bool nueva = Actual == null || DesdeArriba != desdeArriba || monitor != pantalla || Math.Abs(suelo - abajo) > 60 * E; DesdeArriba = desdeArriba; monitor = pantalla; compas.En(pantalla); centro = centroX; suelo = abajo; c.H = this;
            int zw = (int)Math.Min(monitor.Width, ZonaW * E) & ~1, zh = (int)Math.Min((desdeArriba ? monitor.Bottom - abajo : abajo - monitor.Top) + 40 * E, ZonaH * E) & ~1;
            Rectangle z = new Rectangle((int)Math.Max(monitor.Left, Math.Min(monitor.Right - zw, centro - zw / 2.0)), desdeArriba ? (int)(abajo - 40 * E) : (int)(abajo + 40 * E) - zh, zw, zh);
            if (c.Flota) { z = monitor; if (zona != z) nueva = true; }
            if (!nueva && (centro - c.Ancho / 2 < zona.Left || centro + c.Ancho / 2 > zona.Right)) nueva = true;
            if (nueva)
            {
                
                if (!TieneFoco) foco = Win.GetForegroundWindow(); zona = z; Apagar(); Encender(); G.Redimensionar(z.Width, z.Height); G.FondoListo = false;
                aire.Fijar(0);
            }
            preparado = null; ondaF = 0; bool media = !nueva && !Abierta, volvia = media && Actual == c; tiembla = c.AlInstante ? 0 : nueva ? 1 : media ? tiembla : .55; suelto = suelto0 = media ? suelto : 0; aire.Fuerza = 1500; aire.Freno = 77.5; // El vidrio cuaja enseguida; lo de dentro, detras.
            Actual = c; Abierta = true; aire.Meta = 1; if (!volvia) ver.Fijar(c.AlInstante ? 1 : 0); ver.Meta = c.AlInstante || volvia && suelto > .72 ? 1 : 0; ver.Fuerza = 420; ver.Freno = 41; pulsada = null; encima = ""; raton = new PointF(-1, -1); c.AlAbrir(); Medir();
            x.Fijar(x.Meta); y.Fijar(y.Meta); w.Fijar(w.Meta); h.Fijar(h.Meta); // Lo de dentro nace ya con su tamano y en su sitio. Solo el vidrio es liquido: sale como una gota de donde se pulso, o fluye desde el panel anterior.
            if (NaceEn != null) { Point o = NaceEn.Value; NaceEn = null; fuente = new PointF((float)Math.Max(4 * E, Math.Min(zona.Width - 4 * E, o.X - zona.X)), (float)Math.Max(4 * E, Math.Min(zona.Height - 4 * E, o.Y - zona.Y))); if (nueva) Gota(true); }
            else if (nueva && DeSuIcono(c)) Gota(true); else if (nueva) { Point o = c.Flota && DeDonde != null ? DeDonde() : new Point((int)centro, (int)suelo); fuente = new PointF((float)Math.Max(24 * E, Math.Min(zona.Width - 24 * E, o.X - zona.X)), (float)Math.Max(24 * E, Math.Min(zona.Height - 24 * E, o.Y - zona.Y))); Gota(true); }
            else if (c.Flota) DeSuIcono(c); else fuente = new PointF((float)(centro - zona.X), (float)(suelo - zona.Y));
            if (c.AlInstante) Asentar(); else if (media) Retomar(); else Bordes(x.Meta, y.Meta, x.Meta + w.Meta, y.Meta + h.Meta);
            Win.SetWindowPos(lienzo.Handle, (IntPtr)(-1), zona.X, zona.Y, zona.Width, zona.Height, 0x50);
            Entrada.SinFoco = !enfocar; Entrada.Show(); ColocarEntrada(); if (enfocar) Win.AlFrente(Entrada.Handle);
            if (captura == null && !monta) Encender();
            Despertar();
        }
        // Pasa a otro contenido sin moverse de sitio.
        public void Cambiar(Contenido c) { Abrir(c, centro, suelo, monitor, DesdeArriba); }
        public Rectangle ZonaDe { get { return zona; } }
        public Rectangle PanelDe { get { Rectangle r = Meta; r.Offset(zona.X, zona.Y); return r; } } // En pantalla, ya desplegado.
        public double AltoAhora { get { return h.X; } }
        Rectangle Meta { get { return new Rectangle((int)x.Meta, (int)y.Meta, (int)w.Meta, (int)h.Meta); } }
        void Medir()
        {
            double a = Actual.Ancho, b = Actual.Alto, m = 12 * E, X = centro - zona.X - a / 2;
            X = Math.Max(m, Math.Min(zona.Width - a - m, X)); bool igual = w.Meta == a && h.Meta == b && x.Meta == X;
            x.Meta = X; y.Meta = suelo - zona.Y - (DesdeArriba ? 0 : b); w.Meta = a; h.Meta = b; if (!igual && Entrada.Visible) ColocarEntrada();
        }
        void ColocarEntrada() { Rectangle r = Meta; Win.SetWindowPos(Entrada.Handle, (IntPtr)(-1), zona.X + r.X, zona.Y + r.Y, r.Width, r.Height, 0x10); }
        public void Cerrar()
        {
            if (!Abierta) return; if (sacando) { sacando = false; AlSoltar(dedo, false); }
            Abierta = moviendo = false; pulsada = null; aire.Meta = 0; aire.Fuerza = 300; aire.Freno = 35; ver.Meta = 0; ver.Fuerza = 1400; ver.Freno = 75; suelto0 = suelto; if (!Actual.AlInstante) { DeSuIcono(Actual); Gota(false); tiembla = Math.Max(tiembla, .4); } // Primero se apaga lo de dentro y el vidrio se recoge en una gota.
            Actual.AlCerrar(); Entrada.Hide(); if (AlCerrar != null) AlCerrar(); Despertar();
        }
        void Llego()
        {
            if (Interlocked.Exchange(ref pendiente, 1) == 0)
                try
                {
                    Entrada.BeginInvoke((Action)delegate
                    {
                        pendiente = 0; if (captura == null) return;
                        Rectangle r = Meta; r.Offset(zona.X - monitor.X, zona.Y - monitor.Y); r.Inflate(40, 40); if (Actual != null && Actual.Flota) r = new Rectangle(0, 0, monitor.Width, monitor.Height);
                        Destino q = new Destino(G, new Rectangle(zona.X - monitor.X, zona.Y - monitor.Y, zona.Width, zona.Height), r, Despertar);
                        captura.Recoger(q);
                    });
                }
                catch (InvalidOperationException) { }
        }
        public void Despertar() { Activa = Actual != null; if (Activa) despertar(); }
        // Las laminas salen juntas de la gota y cada una corre a su sitio; las de mas lejos llegan las ultimas.
        void Repartir(Escena e, RectangleF[] ps, double ox, double oy, double s)
        {
            double lejos = 1, r = 20 * E; double[] d = new double[ps.Length]; for (int i = 0; i < ps.Length; i++) { double dx = ox + ps[i].X + ps[i].Width / 2 - fuente.X, dy = oy + ps[i].Y + ps[i].Height / 2 - fuente.Y; d[i] = Math.Sqrt(dx * dx + dy * dy); lejos = Math.Max(lejos, d[i]); }
            e.F3 = 2; e.EtX = (float)(ox + Actual.Ancho / 2); e.EtY = (float)(oy + Actual.Alto / 2);
            for (int i = 0; i < ps.Length; i++)
            {
                double p = Math.Max(0, Math.Min(1, s * 1.24 - .24 * d[i] / lejos)), cx = fuente.X + (ox + ps[i].X + ps[i].Width / 2 - fuente.X) * p, cy = fuente.Y + (oy + ps[i].Y + ps[i].Height / 2 - fuente.Y) * p, pw = 2 * r + (ps[i].Width - 2 * r) * p, ph = 2 * r + (ps[i].Height - 2 * r) * p, m = 24 * E;
                e.DockX = (float)(cx - pw / 2); e.DockY = (float)(cy - ph / 2); e.DockW = (float)pw; e.DockH = (float)ph; e.Radio = (float)Math.Min(32 * E, Math.Min(pw, ph) / 2); e.SinSombra = (float)(1 - .38 * p);
                G.Otra(e, Rectangle.FromLTRB((int)(cx - pw / 2 - m), (int)(cy - ph / 2 - m), (int)(cx + pw / 2 + m), (int)(cy + ph / 2 + m)));
            }
        }
        // Una lamina suelta sobre el panel, por ejemplo un menu.
        Escena ultima;
        public void Vidrio(double vx, double vy, double vw, double vh, double radio, float tinte, float degradado, double op)
        {
            Escena e = ultima; e.DockX = (float)vx; e.DockY = (float)vy; e.DockW = (float)vw; e.DockH = (float)vh; e.Radio = (float)radio; e.Tinte = Math.Min(e.Tinte, tinte); e.E3 = degradado; e.EtW = 0; e.F3 = 1; e.Opacidad = (float)op;
            G.Otra(e, Rectangle.FromLTRB((int)(vx - 34 * E), (int)(vy - 34 * E), (int)(vx + vw + 34 * E), (int)(vy + vh + 34 * E)));
        }
        // Junto a la capsula no hay vidrio: un clic ahi es un clic fuera.
        bool EnVidrio { get { if (Actual == null || Actual.Capsula == 0) return true; double ry = raton.Y - y.X, rx = raton.X - x.X - w.X / 2; return ry >= Actual.Capsula + Actual.Separa || ry <= Actual.Capsula && Math.Abs(rx) <= Actual.AnchoCapsula / 2; } }

        public void Mover(Point p)
        {
            Point antesDe = dedo; dedo = p; if (moviendo) { Correr(p.X - antesDe.X, p.Y - antesDe.Y); return; } if (sacando) { AlSacar(p); return; }
            if (izquierdo && pulsada != null && pulsada.Saca != null && Math.Abs(p.X - desde.X) + Math.Abs(p.Y - desde.Y) > 9 * E && pulsada.Saca()) { pulsada = null; sacando = true; raton = new PointF(-1, -1); Despertar(); AlSacar(p); return; }
            raton = new PointF(p.X - zona.X, p.Y - zona.Y);
            if (pulsada != null && pulsada.Arrastre != null) pulsada.Arrastre(Math.Max(0, Math.Min(1, (raton.X - pulsada.R.X) / pulsada.R.Width)));
            Despertar();
        }
        // Una ventana flotante se mueve cogiendola por cualquier parte libre.
        bool moviendo;
        void Correr(int dx, int dy)
        {
            double a = Actual.Ancho, b = Actual.Alto, m = 12 * E, c0 = centro, s0 = suelo; centro = Math.Max(monitor.Left + a / 2 + m, Math.Min(monitor.Right - a / 2 - m, centro + dx)); suelo = Math.Max(monitor.Top + 40 * E, Math.Min(Math.Max(monitor.Top + 40 * E, monitor.Bottom - b - m), suelo + dy));
            x.Fijar(x.X + centro - c0); y.Fijar(y.X + suelo - s0); Medir(); x.Fijar(x.Meta); y.Fijar(y.Meta); Asentar(); ColocarEntrada(); Despertar();
        }
        public void Pulsar(bool conIzquierdo = true) { izquierdo = conIzquierdo; desde = dedo; pulsada = Bajo(); if (pulsada == null && Abierta && !EnVidrio) { Cerrar(); return; } if (conIzquierdo && pulsada != null && pulsada.Arrastre == null && pulsada.R.Height < 90 * E && !Actual.SinOnda) { onda = raton; ondaR = 0; ondaF = .62; } moviendo = conIzquierdo && pulsada == null && Abierta && Actual != null && Actual.Flota; if (pulsada != null && pulsada.Arrastre != null) Mover(new Point((int)raton.X + zona.X, (int)raton.Y + zona.Y)); Despertar(); }
        // Al salir de aqui un arrastre de Windows, el boton se suelta en otro programa.
        public void SoltarBoton() { pulsada = null; izquierdo = moviendo = false; raton = new PointF(-1, -1); Despertar(); }
        public void Salir() { raton = new PointF(-1, -1); Despertar(); }
        public void Centrar(double x, double y) { centro = x; suelo = y; Medir(); ColocarEntrada(); Despertar(); }
        public void Levantar(MouseButtons b)
        {
            if (moviendo) { moviendo = false; raton = new PointF(dedo.X - zona.X, dedo.Y - zona.Y); Despertar(); return; }
            if (sacando) { sacando = false; AlSoltar(dedo, true); Despertar(); return; }
            Zona a = pulsada, q = Bajo(); pulsada = null; Despertar();
            if (a == null || q == null || a.Id != q.Id) return;
            if (b == MouseButtons.Left && q.Clic != null) q.Clic(); else if (b == MouseButtons.Right && q.Derecho != null) q.Derecho();
        }

        public void Cuadro(string guardar)
        {
            double t = reloj.Elapsed.TotalSeconds, dt = compas.Paso(t, Activa && t - antes < .1); antes = t;
            if (Abierta && !G.FondoListo && Actual != null && preparado != Actual) { preparado = Actual; Actual.Pintar(x.X, y.X, 0); zonas.Clear(); } // Mientras llega el fondo se preparan las letras.
            if (Actual == null || !G.FondoListo) { Activa = false; if (Actual != null && !Abierta) Terminar(); return; }
            Limpiar(); Compas(animar ? dt : 1); if (Abierta) Medir();
            double dv = dt * Actual.Prisa; bool vivo = x.Paso(dv) | y.Paso(dv) | w.Paso(dv) | h.Paso(dv) | ver.Paso(dv) | aire.Paso(dv) | Actual.Paso(dt);
            // Si lo de dentro crece, el vidrio va con ello.
            if (Abierta) { if (Math.Abs(bi.Meta - x.Meta) + Math.Abs(bt.Meta - y.Meta) + Math.Abs(bd.Meta - x.Meta - w.Meta) + Math.Abs(bb.Meta - y.Meta - h.Meta) > .5) { bool quieto = Lejos < 1; bi.Meta = x.Meta; bt.Meta = y.Meta; bd.Meta = x.Meta + w.Meta; bb.Meta = y.Meta + h.Meta; if (quieto) foreach (Muelle m in new[] { bi, bt, bd, bb }) { m.Fuerza = 300; m.Freno = 35; } } }
            vivo |= bi.Paso(dv) | bt.Paso(dv) | bd.Paso(dv) | bb.Paso(dv); double listo = Math.Max(0, Math.Min(1, 1 - Lejos / Math.Max(1, lejos0))); suelto = suelto0 + ((Abierta ? 1 : 0) - suelto0) * listo; if (Abierta && ver.Meta == 0 && suelto > .72) { ver.Meta = 1; vivo = true; }
            if (tiembla > 0) { tiembla -= dv * (.35 + 2.6 * tiembla); fase += dt * 15; if (tiembla <= .01) tiembla = 0; vivo = true; } if (ondaF > 0) { ondaR += 1000 * E * dt; ondaF = Math.Max(0, ondaF - dt * 1.7); vivo = true; }
            if (!animar) { foreach (Muelle m in new[] { x, y, w, h }) m.Fijar(m.Meta); ver.Fijar(1); aire.Fijar(aire.Meta); if (Abierta) { ver.Fijar(1); Asentar(); } tiembla = ondaF = 0; }
            if (!Abierta && aire.X < .02) { Terminar(); return; }
            double Y = y.X, gx = bi.X, gy = bt.X, suelta = suelto;
            Estilo es = estilo(); vivo |= Estilo.Cambiando; Escena e = new Escena(); double W = Math.Max(8, bd.X - bi.X), A = Math.Max(8, bb.X - bt.X);
            e.Opacidad = (float)Math.Max(0, Math.Min(1, aire.X)); e.Dispersion = es.Dispersion;
            e.DockX = (float)gx; e.DockY = (float)gy; e.DockW = (float)W; e.DockH = (float)A;
            double cap = Actual.Capsula, baja_ = cap + Actual.Separa; if (cap > 0)
            {
                double cw = Math.Min(W, Actual.AnchoCapsula), ch = Math.Min(A, cap), sep = baja_ * suelta; e.DockY = (float)(gy + sep); e.DockH = (float)Math.Max(8, A - sep); e.Cuello = (float)(14 + 70 * E * (1 - suelta)); // Las dos piezas se separan como una gota que se parte.
                e.EtX = (float)(gx + (W - cw) / 2); e.EtY = (float)gy; e.EtW = (float)cw; e.EtH = (float)ch; e.EtRadio = (float)(ch / 2); e.E1 = .46f; e.E3 = .06f; e.Tinte = Math.Min(-.10f, e.Tinte + .34f); e.Contraste = .72f; e.Borde *= 1.25f; e.Curvatura *= 1.25f;
            }
            e.Radio = (float)((Math.Min(Actual.Esquina, 40) + 70 * (1 - suelta)) * E); double cuello = Math.Max(0, 1 - suelta * 1.35); e.BultoX = fuente.X; e.BultoY = fuente.Y; e.BultoR = (float)(24 * E * cuello); e.BultoK = (float)(90 * E); e.Tiembla = (float)(4.5 * E * tiembla); e.Fase = (float)fase; // El hilo que la une a donde nacio se estira y se corta.
            e.Falta = (float)Math.Min(1, Math.Max(Lejos < .5 ? 0 : Lejos / (8 * E), tiembla / .25)); /* Se va apagando al asentarse: de golpe, la ultima fila parpadeaba. */ e.Borde = (float)(es.Borde * E); e.Curvatura = (float)(es.Curvatura * E * (1 + .8 * tiembla)); e.Brillo = es.Brillo; // Al moverse, el borde dobla mas la luz.
            e.OndaX = onda.X; e.OndaY = onda.Y; e.OndaR = (float)ondaR; e.OndaF = (float)(ondaF * ondaF);
            luz.Meta = raton.X >= 0 ? raton.X / zona.Width - .5 : 0; if (!animar) luz.Fijar(luz.Meta); else vivo |= luz.Paso(dt); double lx = luz.X; /* La luz de los bordes sigue al raton sin saltar al entrar ni al salir. */ e.LuzX = (float)(-.45 + lx); e.LuzY = -.86f; e.Tinte = es.Panel; e.Contraste = 1; e.F3 = 1;
            Rectangle uso = Rectangle.FromLTRB((int)(Math.Min(gx, x.X) - 34 * E), (int)(Math.Min(gy, Y) - 34 * E), (int)(Math.Max(gx + W, x.X + w.X) + 34 * E), (int)(Math.Max(gy + A, Y + h.X) + 34 * E)); if (cuello > 0 || !Abierta) uso = Rectangle.Union(uso, Rectangle.FromLTRB((int)(fuente.X - 60 * E), (int)(fuente.Y - 60 * E), (int)(fuente.X + 60 * E), (int)(fuente.Y + 60 * E)));
            RectangleF[] sueltas = Actual.Piezas; float cuaja = e.Opacidad; if (sueltas != null) e.Opacidad = 0; G.Empezar(e, (float)(es.Desenfoque(16) * E), uso); e.Opacidad = cuaja;
            if (sueltas != null) { e.BultoR = 0; e.Falta = 0; e.Tinte *= .42f; e.Contraste = .8f; if (!animar) suelta = 1; Repartir(e, sueltas, x.X + w.X / 2 - Actual.Ancho / 2, DesdeArriba ? Y : Y + h.X - Actual.Alto, suelta); } ultima = e;
            Zona q = Abierta ? Bajo() : null; encima = pulsada != null ? pulsada.Id : q == null ? "" : q.Id; zonas.Clear();
            double op = Math.Max(0, Math.Min(1, ver.X)) * e.Opacidad;
            if (sueltas != null) op *= Math.Max(0, Math.Min(1, (suelta - .84) / .15));
            if (op > .01) {
                // Lo de dentro se queda clavado a su borde: al crecer el panel solo se destapa lo nuevo.
                if (W < Actual.Ancho - 1 || A < Actual.Alto - 1) if (Lejos <= 1 && tiembla <= 0) G.Acotar(new Rectangle((int)gx, (int)gy, (int)Math.Ceiling(W), (int)Math.Ceiling(A)));
                double sigue = cap > 0 ? Math.Sign(gy - Y) * Math.Max(0, Math.Min(90 * E, Math.Abs(gy - Y)) - 5 * E) : 0; /* Los ultimos puntos no: tan despacio, las letras irian a saltos. */ // El buscador y lo de debajo viajan con su vidrio, no lo esperan en su sitio.
                Actual.Pintar(x.X + w.X / 2 - Actual.Ancho / 2, (DesdeArriba ? Y : Y + h.X - Actual.Alto) + sigue, op);
            }
            Zona ahora = Abierta && pulsada == null ? Bajo() : null; if (ahora != null && ahora.Id != encima) vivo = true;
            if (guardar != null) G.Guardar(guardar);
            if (AlMedir != null) AlMedir(this, W, A, op); G.Presentar(); Cuadros++; Activa = vivo || Luciendo || Grafico.Virando;
        }
        // Cerrado y en reposo no hace falta su lienzo; al abrirlo se vuelve a hacer.
        public void Encoger() { if (Abierta || Activa || Actual != null || zona.Width <= 64) return; zona = new Rectangle(0, 0, 64, 64); G.Redimensionar(64, 64); G.FondoListo = false; }
        void Apagar() { turno++; monta = false; if (captura != null) { captura.Fuera(); captura = null; } }
        // Se va montando mientras se coloca la ventana. Lo que llegue antes de tenerla se recoge al apuntarla.
        void Encender() { int mio = ++turno; monta = true; Captura.Aparte(Entrada, G, Win.MonitorFromPoint(new Point(monitor.X + 5, monitor.Y + 5), 1), 33, Llego, delegate(Captura c) { if (mio != turno) { c.Fuera(); return; } monta = false; captura = c; Llego(); }); }
        void Terminar()
        {
            bool entera = Actual != null && Actual.Flota; Actual = null; Activa = false; Apagar();
            Win.ShowWindow(lienzo.Handle, 0); zonas.Clear(); if (entera) { zona = new Rectangle(0, 0, 64, 64); G.Redimensionar(64, 64); G.FondoListo = false; }
        }
        public List<string> Botones(string empieza) { List<string> l = new List<string>(); foreach (Zona z in zonas) if (z.Id.StartsWith(empieza)) l.Add(z.Id); return l; }
        // Para pruebas: centro de un boton en pantalla.
        public Point Sitio(string id) { foreach (Zona z in zonas) if (z.Id == id) return new Point((int)(zona.X + z.R.X + z.R.Width / 2), (int)(zona.Y + z.R.Y + z.R.Height / 2)); return Point.Empty; }
        public bool TieneFoco { get { return Win.GetForegroundWindow() == Entrada.Handle; } }
    }
}