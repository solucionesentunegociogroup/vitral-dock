using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // La foto que viaja por el Portal: se deshace en granos de luz por un lado y se arma por el otro. Todo lo mueve la tarjeta grafica.
    unsafe sealed partial class Grafico
    {
        const int Columnas = 130, Renglones = 92;
        const string CodigoGranos = @"
cbuffer Vuelo : register(b2) { float4 A; float4 B; float4 m; float4 v; float4 f; }; // A y B: centro y lados de cada marco. m: reloj, avance, final, ancho del chorro. v: opacidad, puntos por unidad, pantalla. f: proporcion de la foto, esquina.
Texture2D foto : register(t0); SamplerState suave : register(s0);
static const float CX = 130, CY = 92;
struct P { float4 pos : SV_Position; float4 col : COLOR0; float2 uv : TEXCOORD0; float junta : TEXCOORD1; };
float az(uint n, uint k) { n = n * 747796405u + k * 2891336453u; n = ((n >> ((n >> 28) + 4u)) ^ n) * 277803737u; n = (n >> 22) ^ n; return (n & 0xffffffu) / 16777216.0; }
float2 cubre(float2 u, float2 t) { float q = t.x / t.y; return (u - .5) * (q > f.x ? float2(1, f.x / q) : float2(q / f.x, 1)) + .5; }
float4 sitio(float2 p) { return float4(p.x / v.z * 2 - 1, 1 - p.y / v.w * 2, 0, 1); }
float caja(float2 p, float2 h, float r) { float2 d = abs(p) - h + r; return length(max(d, 0)) + min(max(d.x, d.y), 0) - r; }
P Vs(uint n : SV_VertexID) {
  P o; uint id = n / 6, e6 = n % 6; float2 esq = float2(e6 == 1 || e6 == 2 || e6 == 4, e6 == 2 || e6 == 4 || e6 == 5);
  float2 u = (float2(id % 130, id / 130) + .5) / float2(CX, CY); float r1 = az(id, 1), r2 = az(id, 2), r3 = az(id, 3), U = v.y, t = m.x;
  float turno = ((1 - u.x) * .34 + .16 * (.5 + .5 * sin(u.y * 9 + u.x * 4)) + r1 * .10) / .6, sale = .02 + turno * (.97 - m.w);
  float x = saturate((m.y - sale) / m.w), e = x * x * x * (x * (x * 6 - 15) + 10), junta = pow(max(sin(3.14159 * e), 0), .8);
  float giro = e * 9.5 + (r2 < .5 ? 0 : 3.14159) + u.y * 1.6 - t * .6, rad = (16 + 22 * r3) * pow(max(sin(3.14159 * e), 0), 1.2) * U;
  float2 p = lerp(A.xy + (u - .5) * A.zw, B.xy + (u - .5) * B.zw, e); p.y = lerp(p.y, A.y + 7 * U * sin(e * 6.28 + t), junta * .86);
  p += float2(cos(giro) * rad * .35, sin(giro) * rad) + (float2(az(id, 4), az(id, 5)) - .5) * 7 * U * junta;
  float2 lado = e < .5 ? A.zw : B.zw; float z = cos(giro) * junta; float4 c = foto.SampleLevel(suave, cubre(u, lado), 1); float3 col = c.rgb / max(c.a, .02);
  col = lerp(min(col * lerp(1, 1.12, saturate(junta * 6)), 1), 1, junta * (.16 + .34 * pow(.5 + .5 * sin(t * 7 + r2 * 40), 6))); float op = c.a * lerp(1, .55 + .45 * z, junta);
  if (junta < .02 && caja((u - .5) * lado, lado * .5, f.y) > 0) op = 0;
  float2 tam = lerp(lerp(A.zw, B.zw, e) / float2(CX, CY) * 1.5, (1.5 + 1.5 * max(z, 0) + .6 * r3) * U, saturate(junta * 1.2));
  if (m.z >= 0) { // Al llegar, unos pocos saltan alrededor.
    float h = saturate(m.z * 1.3 - r1 * .35), a = r2 * 6.283, rr = (25 + (8 + 66 * r3) * (1 - pow(1 - h, 3))) * U; op = id % 9 == 0 && h > 0 ? (1 - h) * c.a : 0; p = B.xy + float2(cos(a), sin(a)) * rr; tam = 2.4 * U; col = lerp(col, 1, .6); junta = 1;
  }
  if (op <= .002) tam = 0;
  o.uv = esq * 2 - 1; o.junta = junta; o.col = float4(col, 1) * op * v.x; o.pos = sitio(p + (esq - .5) * tam); return o;
}
float4 Ps(P i) : SV_Target { return i.col * lerp(1, 1 - smoothstep(.55, 1, length(i.uv)), smoothstep(0, .12, i.junta)); }
P VsFoto(uint id : SV_VertexID) { P o; float2 u = float2(id & 1, id >> 1); o.uv = u; o.col = 0; o.junta = 0; o.pos = sitio(A.xy + (u - .5) * A.zw); return o; }
float4 PsFoto(P i) : SV_Target { return foto.Sample(suave, cubre(i.uv, A.zw)) * saturate(.5 - caja((i.uv - .5) * A.zw, A.zw * .5, f.y)) * v.x; }";

        IntPtr vsGrano, psGrano, vsFoto, psFoto, cbVuelo;
        public void PrepararGranos()
        {
            if (cbVuelo != IntPtr.Zero) return; byte[] c = Encoding.ASCII.GetBytes(CodigoGranos); vsGrano = Sombreador(c, "Vs", "vs_5_0", 12); psGrano = Sombreador(c, "Ps", "ps_5_0", 15); vsFoto = Sombreador(c, "VsFoto", "vs_5_0", 12); psFoto = Sombreador(c, "PsFoto", "ps_5_0", 15); cbVuelo = Constantes(80);
        }
        void Volar(Textura t, IntPtr vs, IntPtr ps, RectangleF a, RectangleF b, double reloj, double q, double fin, double chorro, double op, double unidad, double esquina, int puntos, int forma)
        {
            PrepararGranos(); float* c = stackalloc float[20]; c[0] = a.X + a.Width / 2; c[1] = a.Y + a.Height / 2; c[2] = a.Width; c[3] = a.Height; c[4] = b.X + b.Width / 2; c[5] = b.Y + b.Height / 2; c[6] = b.Width; c[7] = b.Height;
            c[8] = (float)reloj; c[9] = (float)q; c[10] = (float)fin; c[11] = (float)chorro; c[12] = (float)op; c[13] = (float)unidad; c[14] = Ancho; c[15] = Alto; c[16] = t.Ancho / (float)t.Alto; c[17] = (float)esquina; c[18] = c[19] = 0;
            IntPtr cb = cbVuelo, s = muestreo, r = t.Ver, nada = IntPtr.Zero; Subir(cb, c); Com.L(ctx, 7, 2, 1, (long)&cb); Com.L(ctx, 16, 2, 1, (long)&cb); Com.L(ctx, 25, 0, 1, (long)&r); Com.L(ctx, 26, 0, 1, (long)&s); Texturas(r, IntPtr.Zero);
            Com.L(ctx, 24, forma); Com.L(ctx, 11, (long)vs, 0, 0); Com.L(ctx, 9, (long)ps, 0, 0); Com.L(ctx, 13, puntos, 0);
            Com.L(ctx, 25, 0, 1, (long)&nada); Com.L(ctx, 24, 5); Com.L(ctx, 11, (long)vsPieza, 0, 0); Com.L(ctx, 9, (long)psPieza, 0, 0);
        }
        public void Granos(Textura t, RectangleF a, RectangleF b, double reloj, double q, double fin, double chorro, double op, double unidad, double esquina) { if (op > .003) { PrepararGranos(); Volar(t, vsGrano, psGrano, a, b, reloj, q, fin, chorro, op, unidad, esquina, Columnas * Renglones * 6, 4); } }
        public void Foto(Textura t, RectangleF a, double op, double esquina) { if (op > .003) { PrepararGranos(); Volar(t, vsFoto, psFoto, a, a, 0, 0, -1, 1, op, 1, esquina, 4, 5); } }
    }

    // Lo que se ve mientras algo cruza el Portal. Nunca va por delante de lo que ha cruzado de verdad: si la red se para, los granos se paran.
    sealed class Vuelo
    {
        sealed class Cosa { public Traspaso T; public Bitmap B; public Textura Foto; public double Espera; public bool Mala; }
        readonly double e; readonly Control hilo; readonly List<Cosa> cola = new List<Cosa>(); readonly List<Traspaso> luego = new List<Traspaso>(); int k, bien; double q, chorro = .36, ritmo, fin = -1, ve, reloj, quieto, lleva, corte; bool sale; Textura visto;
        public Vuelo(double escala, Control hilo) { e = escala; this.hilo = hilo; }
        public bool Activo { get { return cola.Count > 0; } } public double Ve { get { return ve; } } public double Avance { get { return cola.Count == 0 ? 0 : fin >= 0 ? 1 : Parte(); } } public bool Llego { get { return fin >= 0; } } public bool Sale { get { return sale; } }
        public string Titulo_ = "", Detalle = "";
        public const int Lado = 480;

        // Una vista pequena de lo que viaja: la foto, la miniatura de Windows o una tarjeta con su tipo.
        public static Bitmap Vista(string ruta, byte[] mini, string nombre)
        {
            Bitmap b = null; try { if (mini != null) using (MemoryStream m = new MemoryStream(mini)) using (Image i = Image.FromStream(m, false, false)) { if (i.Width <= 2000 && i.Height <= 2000) b = Vistazo.Encajar(i, Lado, Lado); } else if (ruta != null) b = Vistazo.Pequena(ruta, Lado); } catch (Exception) { b = null; } // Lo que no se entiende va con su tarjeta.
            return b ?? Tarjeta(Path.GetExtension(nombre));
        }
        static Bitmap Tarjeta(string x)
        {
            x = x.TrimStart('.').ToUpperInvariant(); if (x.Length > 5) x = x.Substring(0, 5); int n = 0; foreach (char c in x) n = n * 31 + c; Color[] l = { Color.FromArgb(10, 122, 255), Color.FromArgb(125, 92, 240), Color.FromArgb(18, 165, 148), Color.FromArgb(240, 110, 60), Color.FromArgb(220, 70, 130) }; Color a = l[(n & 0x7fffffff) % l.Length];
            Bitmap b = new Bitmap(Lado, Lado, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(b)) using (LinearGradientBrush f = new LinearGradientBrush(new Point(0, 0), new Point(Lado, Lado), ControlPaint.Light(a, .55f), ControlPaint.Dark(a, .12f))) using (Pen p = new Pen(Color.White, 13)) using (GraphicsPath h = new GraphicsPath()) using (Font t = new Font("Segoe UI", 40, FontStyle.Bold, GraphicsUnit.Pixel)) using (StringFormat s = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.FillRectangle(f, 0, 0, Lado, Lado); p.LineJoin = LineJoin.Round; h.AddPolygon(new[] { new Point(180, 150), new Point(258, 150), new Point(300, 192), new Point(300, 310), new Point(180, 310) }); g.DrawPath(p, h); g.DrawLines(p, new[] { new Point(256, 152), new Point(256, 194), new Point(298, 194) }); g.DrawString(x == "" ? "" : x, t, Brushes.White, new RectangleF(140, 220, 200, 80), s);
            } return b;
        }
        void Cargar(Cosa c)
        {
            Traspaso t = c.T; ThreadPool.QueueUserWorkItem(delegate { Bitmap b = Vista(t.Sale ? t.Ruta : null, t.Mini, t.Nombre); try { hilo.BeginInvoke((Action)delegate { if (cola.Contains(c)) c.B = b; else b.Dispose(); }); } catch (InvalidOperationException) { b.Dispose(); } });
        }
        public void Mete(Traspaso t)
        {
            if (cola.Count > 0 && (t.Sale != sale || fin >= 0)) { luego.Add(t); return; }
            foreach (Cosa v in cola) if (v.Mala && v.T.Sale && t.Sale && v.T.Ruta == t.Ruta) { v.T = t; v.Mala = false; corte = 0; return; } // El movil lo volvio a pedir.
            if (cola.Count == 0) { k = bien = 0; q = ritmo = quieto = lleva = corte = 0; chorro = .36; fin = -1; sale = t.Sale; } Cosa c = new Cosa(); c.T = t; cola.Add(c); quieto = 0; Cargar(c);
        }
        public void Vaciar() { foreach (Cosa c in cola) { Grafico.Soltar(ref c.Foto); if (c.B != null) c.B.Dispose(); } cola.Clear(); luego.Clear(); ve = 0; fin = -1; }
        int De { get { int n = cola.Count; foreach (Cosa c in cola) n = Math.Max(n, c.T.De); return n; } }
        int Cual { get { return Math.Max(k + 1, cola[k].T.Cual); } }
        double Parte() { return Math.Max(0, Math.Min(1, (Cual - 1 + q) / De)); }
        static bool EsFoto(string n) { return " .jpg .jpeg .png .gif .webp .heic .heif .bmp ".Contains(" " + Path.GetExtension(n).ToLowerInvariant() + " "); }

        public bool Paso(double dt)
        {
            if (cola.Count == 0) { if (luego.Count == 0) return false; List<Traspaso> l = new List<Traspaso>(luego); luego.Clear(); foreach (Traspaso t in l) Mete(t); }
            dt = Math.Min(dt, .05); reloj += dt; lleva += dt; bool acaba = fin > 4.6 || corte > 2.6; ve = Math.Max(0, Math.Min(1, ve + (acaba ? -dt : dt) / .34)); if (acaba && ve == 0) { List<Traspaso> l = new List<Traspaso>(luego); Vaciar(); luego.AddRange(l); return l.Count > 0; }
            if (fin >= 0) { fin += dt; Textos(); return true; } Cosa c = cola[k]; c.Espera += dt; double antes = q; int faltan = cola.Count - 1 - k; bool lista = c.B != null || c.Foto.Ver != IntPtr.Zero;
            if (c.T.Estado == 2) { c.Mala = true; q = Math.Max(0, q - dt / .6); if (q == 0) { if (faltan > 0) { k++; } else { corte += dt; if (bien > 0 && corte > 1.4 && c.T.Cual >= c.T.De) { corte = 0; fin = 0; } } } Textos(); return true; }
            double real = c.T.Estado == 1 ? 1 : c.T.Total > 0 ? Math.Min(.985, c.T.Va / (double)c.T.Total) : 0; if (lista && ve > .9 || c.Espera > 1.2) q += Math.Max(0, Math.Min(real - q, dt / Math.Max(.28, 1.9 / (1 + .6 * faltan))));
            // Un envio lento manda un chorro fino que no deja de correr; uno rapido, la foto casi entera de golpe.
            ritmo += ((q - antes) / Math.Max(dt, .001) - ritmo) * (1 - Math.Exp(-dt * 3)); double quiere = lleva < .5 ? .36 : Math.Max(.02, Math.Min(.36, ritmo * 1.1)); if (c.T.Estado == 1) quiere = Math.Max(quiere, chorro); chorro += (quiere - chorro) * (1 - Math.Exp(-dt * 1.6));
            if (q >= 1 && c.T.Estado == 1) { quieto += dt; if (quieto > .1 && faltan > 0) { bien++; k++; if (cola.Count - k > 7) while (cola.Count - k > 4 && cola[k].T.Estado == 1) { bien++; k++; } q = quieto = 0; } else if (faltan == 0 && (Cual >= De || quieto > 4)) { bien++; fin = 0; } } Textos(); return true;
        }
        void Textos()
        {
            Cosa c = cola[k]; int de = De; bool fotos = cola.TrueForAll(delegate(Cosa x) { return EsFoto(x.T.Nombre); });
            if (fin >= 0) { Titulo_ = (bien == 1 ? "Ya está en " : "Ya están en ") + (sale ? "tu teléfono" : "tu PC"); Detalle = bien < de ? "Llegaron " + bien + " de " + de : !sale ? (bien == 1 ? "Está en Descargas, en la carpeta Portal." : "Están en Descargas, en la carpeta Portal.") : bien == 1 ? c.T.Nombre : bien + (fotos ? " fotos, todas completas" : " archivos, todos completos"); return; }
            if (c.Mala) { Titulo_ = "Se cortó"; Detalle = sale ? "Vuelve a pedirlo desde tu teléfono" : "Vuelve a mandarlo desde tu teléfono"; return; }
            Titulo_ = sale ? "Mandando a tu teléfono" : "Recibiendo de tu teléfono"; double p = Parte(), resta = p > .04 && lleva > 1.5 ? (1 - p) * lleva / p : 0; string s = de == 1 ? c.T.Nombre : (EsFoto(c.T.Nombre) ? "Foto " : "Archivo ") + Cual + " de " + de; if (de == 1 && s.Length > 26) s = s.Substring(0, 24).TrimEnd() + "…";
            Detalle = resta < 3 ? s : resta < 90 ? s + ", faltan " + (int)Math.Ceiling(resta) + " segundos" : s + ", faltan " + (int)Math.Ceiling(resta / 60) + " minutos";
        }
        static double Suave(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
        Textura Visto(Grafico g)
        {
            if (visto.Ver != IntPtr.Zero) return visto; int l = (int)(96 * e); using (Bitmap b = new Bitmap(l, l, PixelFormat.Format32bppPArgb)) { using (Graphics d = Graphics.FromImage(b)) using (SolidBrush a = new SolidBrush(Color.FromArgb(10, 122, 255))) using (Pen p = new Pen(a, l * .085f)) { d.SmoothingMode = SmoothingMode.AntiAlias; d.PixelOffsetMode = PixelOffsetMode.HighQuality; d.FillEllipse(Brushes.White, 1, 1, l - 2, l - 2); p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; d.DrawLines(p, new[] { new PointF(l * .29f, l * .52f), new PointF(l * .45f, l * .68f), new PointF(l * .73f, l * .34f) }); } visto = g.DesdeImagen(b); } return visto;
        }
        // x, y: esquina del escenario; w: su ancho. Va dibujado sobre 340 por 236.
        public void Pintar(Hoja h, double x, double y, double w, double op)
        {
            if (cola.Count == 0) return; double u = w / 340, r = 10 * u; Func<double, double, double, double, RectangleF> marco = delegate(double cx, double cy, double a, double b) { return new RectangleF((float)(x + (cx - a / 2) * u), (float)(y + (cy - b / 2) * u), (float)(a * u), (float)(b * u)); };
            RectangleF A = sale ? marco(84, 102, 124, 84) : marco(62, 102, 84, 124), B = sale ? marco(278, 102, 84, 124) : marco(256, 102, 124, 84); foreach (RectangleF m in new[] { A, B }) h.Fondo(m.X - 6 * u, m.Y - 6 * u, m.Width + 12 * u, m.Height + 12 * u, 16 * u, .13 * op, null);
            foreach (Cosa v in cola) if (v.B != null) { Grafico.Soltar(ref v.Foto); v.Foto = h.G.DesdeImagen(v.B); v.B.Dispose(); v.B = null; }
            Cosa c = cola[k]; Grafico g = h.G; bool hay = c.Foto.Ver != IntPtr.Zero;
            if (fin >= 0) { Cosa z = c; for (int i = k; i >= 0; i--) if (!cola[i].Mala) { z = cola[i]; break; } if (z.Foto.Ver != IntPtr.Zero) { g.Foto(z.Foto, B, op, r); g.Granos(z.Foto, A, B, reloj, 1, fin, .36, op, u, r); } }
            else
            {
                if (k > 0 && !cola[k - 1].Mala && cola[k - 1].Foto.Ver != IntPtr.Zero) g.Foto(cola[k - 1].Foto, B, op * (1 - Suave((q - .28) * 3.2)), r);
                if (hay) { double nace = k > 0 ? Suave(c.Espera * 5) : 1; g.Foto(c.Foto, A, op * nace * (1 - Suave((q - .008) * 90)), r); if (q > 0) g.Granos(c.Foto, A, B, reloj, q, -1, chorro, op, u, r); g.Foto(c.Foto, B, op * Suave((q - .975) * 44), r); }
            }
            double ax = A.X + A.Width / 2, bx = B.X + B.Width / 2, iy = y + 196 * u; h.Simbolo(sale ? "\uE7F4" : "\uE8EA", 19, ax, iy, op); h.Simbolo(sale ? "\uE8EA" : "\uE7F4", 19, bx, iy, op); if (fin < 0 && !c.Mala) h.Texto((int)Math.Floor(Parte() * 100) + " %", 17, 80 * e, (A.Right + B.Left) / 2, iy, .5, op, Letra.Negra);
            if (fin > .2 && bien > 0) { double f = fin - .2, s = 1 - Math.Exp(-7 * f) * Math.Cos(9 * f), l = 46 * u * s, cy = B.Y + B.Height / 2; for (int i = 0; i < 2; i++) { double a = (f - i * .16) / .9; if (a > 0 && a < 1) h.Anillo(bx, cy, (23 + 48 * Suave(a)) * u, (2 * (1 - a) + .5) * u, 1, .6 * (1 - a) * op, Grafico.Blanco); } if (l > 1) g.Pieza(Visto(g), bx - l / 2, cy - l / 2, l, l, 0, op, 1); }
            h.Texto(Titulo_, 15, w, x + w / 2, y + 246 * u, .5, op); h.Texto(Detalle, 12.5, w, x + w / 2, y + 268 * u, .5, .75 * op, Letra.Fina);
        }
    }

    static partial class Programa
    {
        static void Dibujada(string ruta, Color a, Color b) { using (Bitmap f = new Bitmap(1600, 1100, PixelFormat.Format24bppRgb)) { using (Graphics g = Graphics.FromImage(f)) using (LinearGradientBrush l = new LinearGradientBrush(new Point(0, 0), new Point(1600, 1100), a, b)) using (SolidBrush s = new SolidBrush(Color.FromArgb(120, Color.White))) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillRectangle(l, 0, 0, 1600, 1100); for (int i = 0; i < 6; i++) g.FillEllipse(s, 120 + i * 230, 160 + i % 3 * 260, 190, 190); } f.Save(ruta, ImageFormat.Jpeg); } }
        // Envios de verdad, despacio y dentro de este equipo, en los dos sentidos.
        static void PruebaGranos(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Portal p = d.PortalDe; Servidor s = p.S; Hoja h = d.HojaDe; Vuelo v = p.VueloDe; int foto = 0;
            string rec = Path.Combine(dir, "recibido"); if (Directory.Exists(rec)) Directory.Delete(rec, true); s.Carpeta = rec; string f1 = Path.Combine(dir, "Playa.jpg"), f2 = Path.Combine(dir, "Montaña.jpg"), f3 = Path.Combine(dir, "Recibo de la luz.pdf"); Dibujada(f1, Color.OrangeRed, Color.MediumPurple); Dibujada(f2, Color.DeepSkyBlue, Color.MidnightBlue); byte[] gordo = new byte[6000000]; new Random(3).NextBytes(gordo); File.WriteAllBytes(f3, gordo);
            Action<string, bool> dice = delegate(string n, bool ok) { lock (log) log.AppendLine((ok ? "Bien, " : "MAL, ") + n); }; Action saca = delegate { h.Cuadro(Path.Combine(dir, "g" + (foto++).ToString("00") + ".png")); }; Action acaba = delegate { s.Cerrar(); h.Cerrar(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); };
            int espera; if (int.TryParse(Environment.GetEnvironmentVariable("VITRAL_ESPERA"), out espera)) { en(4500, delegate { d.AbrirPortal(); p.Poner(new[] { f1, f2, f3 }); }); en(800, delegate { File.WriteAllText(Path.Combine(dir, "sitio.txt"), s.Direccion); }); for (int i = 0; i < espera; i++) en(1000, delegate { if (v.Activo) lock (log) log.AppendLine(v.Titulo_ + " | " + v.Detalle + " | " + Math.Round(v.Avance * 100)); }); en(100, delegate { saca(); lock (log) log.AppendLine("archivos " + (Directory.Exists(rec) ? Directory.GetFiles(rec).Length : 0) + ", ya llegaron " + s.Idos.Count); acaba(); }); Correr(pasos, log, dir); return; }
            string casa = null, hilo = ""; bool listo = false;
            Action<string, string, byte[], int> sube = delegate(string nombre, string mas, byte[] que, int trozo) { System.Net.HttpWebRequest r = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(casa + nombre + mas); r.Proxy = null; r.Method = "POST"; r.ContentLength = que.Length; r.AllowWriteStreamBuffering = false; r.ServicePoint.Expect100Continue = false; using (Stream o = r.GetRequestStream()) for (int i = 0; i < que.Length; i += trozo) { o.Write(que, i, Math.Min(trozo, que.Length - i)); if (trozo < que.Length) Thread.Sleep(50); } r.GetResponse().Close(); };
            Func<string, int, int> baja = delegate(string cual, int pausa) { System.Net.HttpWebRequest r = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(casa + cual); r.Proxy = null; int n = 0; using (System.Net.WebResponse q = r.GetResponse()) using (Stream i = q.GetResponseStream()) { byte[] b = new byte[60000]; int k; while ((k = i.Read(b, 0, b.Length)) > 0) { n += k; if (pausa > 0) Thread.Sleep(pausa); } } return n; };
            Action<Action> aparte = delegate(Action a) { listo = false; Thread t = new Thread(delegate() { try { a(); } catch (Exception x) { hilo = x.Message; } listo = true; }); t.IsBackground = true; t.Start(); };
            double antes = 0, peor = 0; bool atras = false; Action mide = delegate { double q = v.Avance; if (q < antes - .001 && antes < 1) atras = true; antes = q; long va = 0, todo = 1; lock (s.Llegan) foreach (Traspaso t in s.Llegan) if (t.Estado == 0) { va = t.Va; todo = Math.Max(1, t.Total); peor = Math.Max(peor, q - (Math.Max(1, t.Cual) - 1 + va / (double)todo) / Math.Max(1, t.De)); } };
            en(4500, delegate { d.AbrirPortal(); }); en(1000, delegate { casa = s.Direccion; dice("los guardados y los avisos del Portal, conectados", p.Guardados.Target != null && p.Avisa.Target != null); byte[] a = File.ReadAllBytes(f1), b = File.ReadAllBytes(f2), ma, mb; using (Bitmap x = Vuelo.Vista(f1, null, f1)) using (MemoryStream m = new MemoryStream()) { x.Save(m, ImageFormat.Jpeg); ma = m.ToArray(); } using (Bitmap x = Vuelo.Vista(f2, null, f2)) using (MemoryStream m = new MemoryStream()) { x.Save(m, ImageFormat.Jpeg); mb = m.ToArray(); }
                aparte(delegate { sube("mini", "?k=a1", ma, 999999); sube("subir", "?n=Playa.jpg&k=a1&i=1&de=3", a, a.Length / 25); sube("mini", "?k=a2", mb, 999999); sube("subir", "?n=Monta%C3%B1a.jpg&k=a2&i=2&de=3", b, b.Length / 25); sube("subir", "?n=Recibo.pdf&i=3&de=3", gordo, gordo.Length / 50); }); });
            for (int i = 0; i < 24; i++) { int n = i; en(250, delegate { mide(); if (n % 3 == 2) saca(); }); } int c0 = 0; TimeSpan cpu = TimeSpan.Zero; System.Diagnostics.Stopwatch w = new System.Diagnostics.Stopwatch();
            for (int i = 0; i < 14; i++) en(250, delegate { mide(); if (v.Llego && antes >= 1 && foto < 90) { foto = 90; } }); en(300, delegate { saca(); dice("recibir: " + v.Titulo_ + " / " + v.Detalle + (hilo == "" ? "" : ", " + hilo), listo && hilo == "" && v.Llego && v.Titulo_ == "Ya están en tu PC"); dice("nunca retrocede", !atras); dice("nunca va por delante de lo real: " + Math.Round(peor * 100, 1) + " puntos", peor < .02); foto = 20; });
            en(5200, delegate { dice("al acabar vuelven las listas", !v.Activo); saca(); p.Poner(new[] { f1, f2, f3 }); dice("vista pequeña para el móvil", true); aparte(delegate { int n = baja("mini/0", 0); if (n < 2000 || n > 300000) hilo = "mini " + n; baja("ver/0?i=1&de=2", 60); baja("ver/1?i=2&de=2", 60); }); });
            en(900, delegate { c0 = h.Cuadros; cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime; w.Restart(); }); en(500, delegate { saca(); }); en(700, delegate { saca(); }); en(900, delegate { double seg = w.Elapsed.TotalSeconds; log.AppendLine("Mientras vuela: " + Math.Round((h.Cuadros - c0) / seg) + " cuadros por segundo, CPU " + Math.Round((System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalSeconds / seg * 100, 1) + " % de un núcleo (con dos fotos guardadas en medio)"); saca(); });
            en(2600, delegate { saca(); dice("mandar: " + v.Titulo_ + " / " + v.Detalle + (hilo == "" ? "" : ", " + hilo), listo && hilo == "" && v.Llego && v.Titulo_ == "Ya están en tu teléfono" && s.Idos.Count == 2); }); en(5000, delegate { saca(); dice("volver a ver una que ya llegó no repite la animación", true); aparte(delegate { baja("ver/0", 0); }); }); en(700, delegate { dice("sin repetir", listo && !v.Activo); });
            en(100, delegate { aparte(delegate { using (System.Net.Sockets.TcpClient c = new System.Net.Sockets.TcpClient("127.0.0.1", int.Parse(s.Host.Split(':')[1]))) { byte[] q = Encoding.ASCII.GetBytes("GET /" + s.Clave + "/bajar/2 HTTP/1.1\r\nHost: " + s.Host + "\r\n\r\n"); c.ReceiveBufferSize = 65536; c.GetStream().Write(q, 0, q.Length); byte[] b = new byte[65536]; for (int i = 0; i < 25; i++) { c.GetStream().Read(b, 0, b.Length); Thread.Sleep(40); } c.LingerState = new System.Net.Sockets.LingerOption(true, 0); } }); });
            en(900, delegate { saca(); }); en(1500, delegate { saca(); dice("cortado: " + v.Titulo_ + " / " + v.Detalle, v.Titulo_ == "Se cortó" && !s.Idos.Contains(f3)); }); en(4000, delegate { dice("y vuelve a las listas", !v.Activo); aparte(delegate { baja("bajar/2", 0); }); }); en(200, delegate { h.Cerrar(); }); en(1200, delegate { dice("cerrar el panel a medias no rompe nada", !v.Activo && s.Idos.Contains(f3)); acaba(); }); Correr(pasos, log, dir);
        }
    }
}