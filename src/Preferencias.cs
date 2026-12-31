using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace DockPropio
{
    sealed class Interruptor
    {
        public string Seccion, Id, Nombre, Detalle; public bool Fabrica; public Func<bool> Ver; public Action Cambiar; public Muelle M = new Muelle(0, 420, 41);
        public Interruptor(string seccion, string id, string n, string d, bool fabrica, Func<bool> v, Action c) { Seccion = seccion; Id = id; Nombre = n; Detalle = d; Fabrica = fabrica; Ver = v; Cambiar = c; }
    }

    // Ventana flotante de ajustes, por secciones. Cada cambio se aplica y se guarda al momento.
    sealed class Preferencias : Contenido
    {
        sealed class Seccion { public string Id, Nombre, Icono; public float[] Color; public Seccion(string id, string n, string i, float r, float g, float b) { Id = id; Nombre = n; Icono = i; Color = new[] { r, g, b }; } }
        static readonly Seccion[] Secciones =
        {
            new Seccion("aspecto", "Aspecto", "\uE790", .56f, .36f, .95f), new Seccion("vidrio", "Vidrio", "\uEB42", .22f, .62f, .95f), new Seccion("dock", "Dock", "\uE90E", .10f, .48f, .96f), new Seccion("superior", "Barra superior", "\uE7F4", .13f, .60f, .72f), new Seccion("escritorio", "Escritorio", "\uE80A", .80f, .30f, .62f), new Seccion("fondo", "Personalización", "\uE771", .20f, .55f, .60f), new Seccion("avisos", "Avisos", "\uEA8F", .90f, .28f, .30f),
            new Seccion("ventanas", "Ventanas y pantalla", "\uE7C4", .16f, .62f, .38f), new Seccion("teclado", "Teclado", "\uE765", .42f, .45f, .52f), new Seccion("noche", "Luz y descanso", "\uE708", .92f, .52f, .12f), new Seccion("general", "General", "\uE713", .34f, .37f, .44f)
        };
        static readonly float[] Acento = { .04f, .48f, 1f }, Rojo = { .92f, .30f, .28f };
        public const double Carril = 440; const double W = 800, A = 540, Lado = 224, Der = W - Lado - 48, Fila = 56, Renglon = 38;
        readonly double e; readonly Ajustes aj; readonly List<Interruptor> todos; readonly Action<string> vidrio; readonly Action<int> tamano, opaco, aumento, calor; readonly Muelle marca = new Muelle(0, 380, 39), pasa = new Muelle(1, 200, 29), rueda = new Muelle(0, 260, 33); double sobra; string quiere; const double Cabe = A - 68 - 16; int sec; DateTime seguro;
        public Action Vidrio; public Action<int> Radio; readonly Muelle elige = new Muelle(0, 380, 39), habla = new Muelle(0, 380, 39), tono = new Muelle(0, 380, 39), fondoX = new Muelle(0, 380, 39), fondoY = new Muelle(0, 380, 39); // Donde esta el recuadro de lo elegido en cada selector: se desliza, no salta.
        static readonly string[] Lenguas = { "auto", "es", "en" };
        void Apuntar() { tema.Meta = Array.IndexOf(Temas, aj.Tema); elige.Meta = Math.Max(0, Array.IndexOf(Estilo.Todos, aj.Estilo)); habla.Meta = Math.Max(0, Array.IndexOf(Lenguas, aj.Idioma)); tono.Meta = Math.Max(0, Array.FindIndex(Estilo.Colores, delegate(Estilo.Color c) { return c.Id == aj.Tono; })); int f = Math.Max(0, Array.FindIndex(Fondo_, delegate(string[] q) { return q[0] == aj.Fondo; }) + 1); fondoX.Meta = f % 4; fondoY.Meta = f / 4; f = Array.FindIndex(Timbres.Todas, delegate(Timbres.Familia q) { return q.Id == aj.Sonidos; }) + 1; sonX.Meta = f % 5; sonY.Meta = f / 5; }
        readonly Muelle sonX = new Muelle(0, 380, 39), sonY = new Muelle(0, 380, 39); public Action<string> Sonar, Oir; bool alFinal;
        static readonly string[][] Oye = { new[] { "aviso", "\uEA8F" }, new[] { "conectar", "\uE710" }, new[] { "desconectar", "\uE738" }, new[] { "error", "\uE7BA" } };
        // Diez opciones en dos filas; el recuadro de color se desliza hasta la elegida, y al elegir suena.
        double Sones(double x, double y, double op)
        {
            double w = Der * e, m = 12 * e, hueco = 6 * e, bw = (w - 2 * m - 4 * hueco) / 5, bh = 36 * e, ty = y + 58 * e, h = 58 * e + 2 * bh + hueco + m; H.Fondo(x, y, w, h, 20 * e, .08 * op, null);
            double k = 34 * e, ox = x + w - m; for (int i = Oye.Length - 1; i >= 0; i--) { string q = Oye[i][0]; ox -= k; H.Boton("oir-" + q, ox, y + 12 * e, k, k, k / 2, .12, op, delegate { Oir(q); }); H.Simbolo(Oye[i][1], 14, ox + k / 2, y + 12 * e + k / 2, op); ox -= hueco; }
            H.Texto("Sonidos", 13.5, ox - x - 20 * e, x + 16 * e, y + 20 * e, 0, op); H.Texto("Notificaciones y USB, todo a la vez", 11.5, ox - x - 20 * e, x + 16 * e, y + 39 * e, 0, .6 * op);
            H.Fondo(x + m + sonX.X * (bw + hueco), ty + sonY.X * (bh + hueco), bw, bh, 13 * e, op, Acento);
            for (int i = 0; i <= Timbres.Todas.Length; i++) { string id = i == 0 ? "" : Timbres.Todas[i - 1].Id; double bx = x + m + i % 5 * (bw + hueco), by = ty + i / 5 * (bh + hueco); H.Boton("son-" + (id == "" ? "no" : id), bx, by, bw, bh, 13 * e, .09 * (1 - Cerca(sonX, i % 5) * Cerca(sonY, i / 5)), op, delegate { Sonar(id); }); H.Texto(i == 0 ? "Windows" : Timbres.Todas[i - 1].Nombre, 12.5, bw - 8 * e, bx + bw / 2, by + bh / 2, .5, op); }
            return y + h + 14 * e;
        }
        static double Cerca(Muelle m, int i) { return Math.Max(0, 1 - Math.Abs(m.X - i)); }
        public Actualiza Vias; public Action Mira, Carpeta, Salir, Ciudad, Bienvenida; public Action<string> Fondo, Lengua; public Func<string, Textura> Muestra; public Action<string> Tema; readonly Muelle tema = new Muelle(0, 380, 39); static readonly string[] Temas = { "oscuro", "claro", "auto" }, NombresTema = { "Oscuro", "Claro", "Automático" };
        // Tres opciones en una pastilla; el fondo de color se desliza hasta la elegida.
        double Aspectos(double x, double y, double op)
        {
            double w = Der * e, h = 52 * e, pw = 94 * e, ph = 32 * e, px = x + w - 3 * pw - 10 * e, py = y + (h - ph) / 2; H.Fondo(x, y, w, h, 20 * e, .08 * op, null); H.Texto("Tema", 13.5, 150 * e, x + 16 * e, y + h / 2, 0, op);
            H.Fondo(px, py, 3 * pw, ph, ph / 2, .10 * op, null); H.Fondo(px + tema.X * pw, py, pw, ph, ph / 2, op, Acento);
            for (int i = 0; i < 3; i++) { string q = Temas[i]; H.Boton("tema-" + q, px + i * pw, py, pw, ph, ph / 2, 0, op, delegate { Tema(q); }); H.Texto(NombresTema[i], 12.5, pw - 8 * e, px + (i + .5) * pw, y + h / 2, .5, op); }
            return y + h + 14 * e;
        }
        public Preferencias(double escala, Ajustes aj, List<Interruptor> todos, Action<string> vidrio, Action<int> tamano, Action<int> opaco, Action<int> aumento, Action<int> calor) { e = escala; this.aj = aj; this.todos = todos; this.vidrio = vidrio; this.tamano = tamano; this.opaco = opaco; this.aumento = aumento; this.calor = calor; }
        public override double Ancho { get { return W * e; } }
        public override double Alto { get { return A * e; } }
        public override bool Flota { get { return true; } } public override bool SinOnda { get { return true; } }
        public override void AlAbrir() { seguro = DateTime.MinValue; marca.Fijar(sec); pasa.Fijar(1); Apuntar(); foreach (Muelle m in new[] { tema, elige, habla, tono, fondoX, fondoY, sonX, sonY }) m.Fijar(m.Meta); foreach (Interruptor i in todos) i.M.Fijar(i.Ver() ? 1 : 0); }
        public override bool Paso(double dt) { Apuntar(); bool v = marca.Paso(dt) | pasa.Paso(dt) | rueda.Paso(dt); foreach (Muelle m in new[] { tema, elige, habla, tono, fondoX, fondoY, sonX, sonY }) v |= m.Paso(dt); foreach (Interruptor i in todos) { i.M.Meta = i.Ver() ? 1 : 0; v |= i.M.Paso(dt); } return v; }
        void Poner(int i) { if (i == sec) return; sec = i; rueda.Fijar(0); marca.Meta = i; pasa.Fijar(.7); pasa.Meta = 1; seguro = DateTime.MinValue; if (H != null) H.Despertar(); }
        public override void Rueda(int d) { rueda.Meta = Math.Max(0, Math.Min(sobra, rueda.Meta - d * .7 * e)); }
        public override void Tecla(Keys k) { if (k == Keys.Down || k == Keys.Tab) Poner((sec + 1) % Secciones.Length); else if (k == Keys.Up || k == (Keys.Tab | Keys.Shift)) Poner((sec + Secciones.Length - 1) % Secciones.Length); }
        // Va a la seccion con ese nombre, o a la que tiene ese ajuste.
        public void Ir(string id) { string pide = id; foreach (Interruptor i in todos) if (i.Id == id) id = i.Seccion; quiere = pide == id ? null : pide; if (quiere == null || id == "dock" && (pide == "tamano" || pide == "aumento")) rueda.Fijar(0); if (id.StartsWith("tema-")) id = "aspecto"; if (id.StartsWith("vidrio-") || id.StartsWith("tono-") || id == "opaco" || id == "vidrio-nuevo" || Array.IndexOf(new[] { "desenfoque", "refraccion", "grosor", "brillo", "arcoiris", "fuerza" }, id) >= 0) id = "vidrio"; if (id == "tamano" || id == "aumento") id = "dock"; if (id == "radio") { id = "ventanas"; alFinal = true; } if (id == "calor") id = "noche"; if (id == "restablecer") id = "general"; if (id.StartsWith("idioma")) id = "general"; if (id.StartsWith("fondo-")) id = "fondo"; if (id == "sonidos" || id.StartsWith("son-") || id.StartsWith("oir-")) { id = "fondo"; alFinal = true; } for (int i = 0; i < Secciones.Length; i++) if (Secciones[i].Id == id) Poner(i); }
        public void Alternar(string id) { foreach (Interruptor i in todos) if (i.Id == id) i.Cambiar(); if (H != null) H.Despertar(); }
        public Action<int> TamanoDe { get { return tamano; } }
        public List<Interruptor> Todos { get { return todos; } }
        public string EnSeccion { get { return Secciones[sec].Id; } }
        // Como recien instalado. Las aplicaciones del dock y el inicio con Windows no se tocan.
        public void Restablecer()
        {
            foreach (Interruptor i in todos) if (i.Id != "inicio" && i.Ver() != i.Fabrica) i.Cambiar();
            if (aj.Fondo != "") Fondo(""); if (aj.Sonidos != "") Sonar(""); DeFabrica(); Tema("oscuro"); tamano(52); aumento(42); calor(50); if (Radio != null) Radio(18);
        }
        double Filas(double x, double y, double op)
        {
            List<Interruptor> l = todos.FindAll(delegate(Interruptor i) { return i.Seccion == Secciones[sec].Id; }); if (l.Count == 0) return y; double w = Der * e; H.Fondo(x, y, w, l.Count * Fila * e, 20 * e, .08 * op, null);
            for (int n = 0; n < l.Count; n++)
            {
                Interruptor i = l[n]; double a = Fila * e, lw = 42 * e, lh = 25 * e, lx = x + w - lw - 16 * e, ly = y + (a - lh) / 2, k = Math.Max(0, Math.Min(1, i.M.X)), b = lh - 6 * e;
                if (n > 0) H.Fondo(x + 16 * e, y, w - 32 * e, Math.Max(1, e), 1.01, .12 * op, null);
                H.Boton(i.Id, x + 4 * e, y + 4 * e, w - 8 * e, a - 8 * e, 16 * e, 0, op, delegate { i.Cambiar(); if (H != null) H.Despertar(); });
                H.Texto(i.Nombre, 13.5, w - 100 * e, x + 16 * e, y + 19 * e, 0, op); H.Texto(i.Detalle, 11.5, w - 100 * e, x + 16 * e, y + 38 * e, 0, .6 * op);
                H.Fondo(lx, ly, lw, lh, lh / 2, .20 * op, null); H.Fondo(lx, ly, lw, lh, lh / 2, k * op, Acento); H.Fondo(lx + 3 * e + (lw - lh) * k, ly + 3 * e, b, b, b / 2, op, Grafico.Blanco); y += a;
            }
            return y + 14 * e;
        }
        void Regla(string id, string titulo, string menos, string mas, int v, double x, ref double y, double op, Action<int> poner, string valor = null) { Centro.Mando(H, e, id, titulo, menos, mas, v, x, y, Der * e, op, poner, null, valor); y += 78 * e; }
        // El vidrio de siempre.
        void DeFabrica() { vidrio("Cristal"); aj.Desenfoque = aj.Refraccion = aj.Grosor = aj.Brillo = aj.Arcoiris = aj.Fuerza = 50; aj.Tono = ""; opaco(35); }
        // Dos mandos en la misma fila.
        void Media(int lado, string id, string titulo, string menos, string mas, int v, double x, double y, double op, Action<int> poner) { double w = (Der - 12) / 2 * e; Centro.Mando(H, e, id, titulo, menos, mas, v, x + lado * (w + 12 * e), y, w, op, delegate(int q) { if (q > 46 && q < 54) q = 50; poner(q); Vidrio(); }, null, v == 50 ? "Normal" : null); }
        double Tonos(double x, double y, double op)
        {
            double w = Der * e, h = 62 * e, c = 30 * e, paso = 40 * e, x0 = x + w - 16 * e - 8 * paso + 5 * e, cy = y + h / 2; H.Fondo(x, y, w, h, 20 * e, .08 * op, null); H.Texto("Color", 13.5, 150 * e, x + 16 * e, y + 22 * e, 0, op); H.Texto(Estilo.Colores[(int)tono.Meta].Nombre, 11.5, 150 * e, x + 16 * e, y + 41 * e, 0, .6 * op);
            H.Fondo(x0 + tono.X * paso - 4 * e, cy - c / 2 - 4 * e, c + 8 * e, c + 8 * e, c / 2 + 4 * e, .95 * op, Acento);
            for (int i = 0; i < Estilo.Colores.Length; i++) { Estilo.Color q = Estilo.Colores[i]; double cx = x0 + i * paso; if (i == 0) { H.Fondo(cx, cy - c / 2, c, c, c / 2, op, new float[] { .30f, .32f, .36f }); H.Simbolo("\uE711", 11, cx + c / 2, cy, .9 * op, 1); } else H.Fondo(cx, cy - c / 2, c, c, c / 2, op, q.Rgb); H.Boton("tono-" + (q.Id == "" ? "no" : q.Id), cx, cy - c / 2, c, c, c / 2, 0, op, delegate { aj.Tono = q.Id; Vidrio(); }); }
            return y + h + 14 * e;
        }
        double DeVidrio(double x, double t, double op)
        {
            t = Muestras(x, t, op); Regla("opaco", "De transparente a opaco", "\uEB42", "\uE91F", aj.Opaco, x, ref t, op, opaco); t = Tonos(x, t + 2 * e, op);
            Media(0, "desenfoque", "Desenfoque", "\uE890", "\uE753", aj.Desenfoque, x, t, op, delegate(int v) { aj.Desenfoque = v; }); Media(1, "refraccion", "Refracción", "\uE738", "\uE81E", aj.Refraccion, x, t, op, delegate(int v) { aj.Refraccion = v; }); t += 78 * e;
            Media(0, "grosor", "Grosor del borde", "\uE71F", "\uE8A3", aj.Grosor, x, t, op, delegate(int v) { aj.Grosor = v; }); Media(1, "brillo", "Brillo del borde", "\uE708", "\uE706", aj.Brillo, x, t, op, delegate(int v) { aj.Brillo = v; }); t += 78 * e;
            Media(0, "arcoiris", "Arcoíris del borde", "\uE71F", "\uE8A3", aj.Arcoiris, x, t, op, delegate(int v) { aj.Arcoiris = v; }); Media(1, "fuerza", "Fuerza del color", "\uE71F", "\uE8A3", aj.Fuerza, x, t, op * (aj.Tono == "" ? .5 : 1), delegate(int v) { aj.Fuerza = v; }); t += 80 * e;
            Accion("vidrio-nuevo", "Dejar el vidrio como venía", x, t, Der * e, op, false, DeFabrica); return t + 52 * e;
        }
        // Una muestra de cada vidrio.
        double Muestras(double x, double y, double op)
        {
            string[] n = Estilo.Todos; double hueco = 10 * e, w = (Der * e - 4 * hueco) / 5, h = 92 * e, ex = x + elige.X * (w + hueco); H.Fondo(ex - 2 * e, y - 2 * e, w + 4 * e, h + 4 * e, 20 * e, op, Acento); H.Fondo(ex, y, w, h, 18 * e, .55 * op, Grafico.Pozo);
            for (int i = 0; i < 5; i++)
            {
                string q = n[i]; double mx = x + w / 2 - 32 * e, my = y + 14 * e, mw = 64 * e, mh = 38 * e, r = 12 * e;
                H.Boton("vidrio-" + q, x, y, w, h, 18 * e, .08 * (1 - Cerca(elige, i)), op, delegate { vidrio(q); });
                H.Fondo(mx, my, mw, mh, r, .75 * op, Grafico.Blanco); float[] f = i == 4 ? new float[] { .10f, .10f, .13f } : new float[] { .30f, .33f, .40f }; H.Fondo(mx + e, my + e, mw - 2 * e, mh - 2 * e, r - e, (i == 2 ? .55 : i == 4 ? 1 : .88) * op, f);
                if (i == 1) H.Fondo(mx + 8 * e, my + 5 * e, mw - 16 * e, 9 * e, 5 * e, .45 * op, Grafico.Blanco);
                if (i == 3) { H.Fondo(mx + 8 * e, my + 8 * e, 14 * e, mh - 16 * e, 7 * e, .75 * op, new float[] { .95f, .35f, .45f }); H.Fondo(mx + 25 * e, my + 8 * e, 14 * e, mh - 16 * e, 7 * e, .75 * op, new float[] { .35f, .85f, .55f }); H.Fondo(mx + 42 * e, my + 8 * e, 14 * e, mh - 16 * e, 7 * e, .75 * op, new float[] { .35f, .55f, 1f }); }
                H.Texto(q, 12, w - 6 * e, x + w / 2, y + 71 * e, .5, op); x += w + hueco;
            }
            return y + h + 14 * e;
        }
        void Accion(string id, string t, double x, double y, double w, double op, bool rojo, Action f) { double h = 40 * e; if (rojo) H.Fondo(x, y, w, h, 14 * e, .8 * op, Rojo); H.Boton(id, x, y, w, h, 14 * e, rojo ? 0 : .10, op, f); H.Texto(t, 13, w - 16 * e, x + w / 2, y + h / 2, .5, op); }
        static string Numero { get { Version v = Assembly.GetExecutingAssembly().GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; } }
        public override void Pintar(double x, double y, double op)
        {
            H.Texto("Ajustes", 19, 200 * e, x + 26 * e, y + 36 * e, 0, op); double lx = x + 16 * e, ly = y + 66 * e, lw = (Lado - 24) * e, a = (Renglon - 4) * e;
            H.Fondo(lx, ly + marca.X * Renglon * e, lw, a, 12 * e, .16 * op, null);
            for (int i = 0; i < Secciones.Length; i++)
            {
                int q = i; Seccion s = Secciones[i]; double c = 25 * e, cy = ly + a / 2; H.Boton("sec-" + s.Id, lx, ly, lw, a, 12 * e, 0, op, delegate { Poner(q); });
                H.Fondo(lx + 8 * e, cy - c / 2, c, c, 8 * e, op, s.Color); H.Simbolo(s.Icono, 13.5, lx + 8 * e + c / 2, cy, op); H.Texto(s.Nombre, 13, lw - 48 * e, lx + 43 * e, cy, 0, op * (i == sec ? 1 : .85)); ly += Renglon * e;
            }
            H.Texto(Programa.Nombre + " " + Numero, 11.5, lw, x + 26 * e, y + (A - 28) * e, 0, .5 * op); H.Fondo(x + Lado * e, y + 20 * e, Math.Max(1, e), (A - 40) * e, 1.01, .14 * op, null);
            double cb = 30 * e, cx = x + (W - 18) * e - cb; H.Boton("cerrar", cx, y + 20 * e, cb, cb, cb / 2, .10, op, H.Cerrar); H.Simbolo("\uE711", 11, cx + cb / 2, y + 35 * e, op);
            double p = Math.Max(0, Math.Min(1, pasa.X)), rx = x + (Lado + 24) * e, t = y + 68 * e; op *= p; string id = Secciones[sec].Id; H.Texto(Secciones[sec].Nombre, 17, 400 * e, rx + 2 * e, y + 36 * e, 0, op);
            // Lo que no cabe se ve con la rueda. Los botones que quedan fuera no se pueden pulsar.
            if (quiere != null) { int n = todos.FindAll(delegate(Interruptor q) { return q.Seccion == id; }).FindIndex(delegate(Interruptor q) { return q.Id == quiere; }); if (n >= 0) { double ini = (id == "dock" ? 156 : 0) + n * Fila; rueda.Fijar(Math.Max(0, Math.Min(ini, ini + Fila + 8 - Cabe)) * e); } quiere = null; }
            double arriba = y + 60 * e, abajo = y + (A - 14) * e; int antes = H.Zonas.Count; t -= rueda.X; H.G.Recortar(Rectangle.FromLTRB((int)(rx - 8 * e), (int)arriba, (int)(rx + (Der + 8) * e), (int)abajo)); double fin = Cuerpo(id, rx, t, op); H.G.Recortar(Rectangle.Empty); sobra = Math.Max(0, fin - t - Cabe * e); if (sobra < 6 * e) sobra = 0; if (rueda.Meta > sobra) rueda.Meta = sobra; if (alFinal) { alFinal = false; rueda.Fijar(sobra); H.Despertar(); }
            for (int i = H.Zonas.Count - 1; i >= antes; i--) { RectangleF r = H.Zonas[i].R; float a0 = Math.Max(r.Top, (float)arriba), b0 = Math.Min(r.Bottom, (float)abajo); if (b0 - a0 < Math.Min(r.Height, 12 * e)) H.Zonas.RemoveAt(i); else H.Zonas[i].R = RectangleF.FromLTRB(r.Left, a0, r.Right, b0); }
            if (sobra > 0) { double via = Cabe * e, largo = via * via / (via + sobra); H.Fondo(x + (W - 12) * e, y + 66 * e + (via - largo) * rueda.X / sobra, 4 * e, largo, 2 * e, .28 * op, null); }
        }
        static readonly string[][] Fondo_ = DockPropio.Fondo.Todos; public Action<int> ColorFondo;
        double TonosFondo(double x, double y, double op)
        {
            int n = DockPropio.Fondo.Colores.Length; double w = Der * e, h = 62 * e, c = 30 * e, paso = 40 * e, x0 = x + w - 16 * e - n * paso + 5 * e, cy = y + h / 2; if (aj.Fondo != "" && !DockPropio.Fondo.ConColor(aj.Fondo)) op *= .5; H.Fondo(x, y, w, h, 20 * e, .08 * op, null); H.Texto("Color de Ondas y Seda", 13.5, 220 * e, x + 16 * e, y + 22 * e, 0, op); H.Texto(DockPropio.Fondo.Colores[aj.FondoColor], 11.5, 150 * e, x + 16 * e, y + 41 * e, 0, .6 * op);
            H.Fondo(x0 + aj.FondoColor * paso - 4 * e, cy - c / 2 - 4 * e, c + 8 * e, c + 8 * e, c / 2 + 4 * e, .95 * op, Acento);
            for (int i = 0; i < n; i++) { int k = i; double cx = x0 + i * paso; H.Fondo(cx, cy - c / 2, c, c, c / 2, op, DockPropio.Fondo.Muestras[i]); H.Boton("fondo-color" + i, cx, cy - c / 2, c, c, c / 2, 0, op, delegate { ColorFondo(k); }); }
            return y + h + 14 * e;
        }
        // Dibuja la seccion y devuelve donde acaba.
        double Cuerpo(string id, double rx, double t, double op)
        {
            if (id == "aspecto") { t = Aspectos(rx, t, op); }
            if (id == "vidrio") return DeVidrio(rx, t, op);
            if (id == "dock")
            {
                Regla("tamano", "Tamaño", "\uE71F", "\uE8A3", (int)Math.Round((aj.Icono - Ajustes.Menor) * 100.0 / (Ajustes.Mayor - Ajustes.Menor)), rx, ref t, op, delegate(int v) { tamano((int)Math.Round(Ajustes.Menor + v * (Ajustes.Mayor - Ajustes.Menor) / 100.0)); }, aj.Icono + " px");
                Regla("aumento", "Aumento al pasar el ratón", "\uE71F", "\uE8A3", (int)Math.Round(aj.Aumento * 100.0 / Ajustes.MasAumento), rx, ref t, op, delegate(int v) { aumento((int)Math.Round(v * Ajustes.MasAumento / 100.0)); }, aj.Aumento == 0 ? "Sin aumento" : "+" + aj.Aumento + " %");
            }
            if (id == "fondo")
            {
                double hueco = 12 * e, fw = (Der * e - 3 * hueco) / 4, fh = fw * 190 / 336, alto = fh + 34 * e, ex = rx + fondoX.X * (fw + hueco), ey = t + fondoY.X * (alto + hueco); H.Fondo(ex - 2 * e, ey - 2 * e, fw + 4 * e, alto + 4 * e, 18 * e, op, Acento); H.Fondo(ex, ey, fw, alto, 16 * e, .55 * op, Grafico.Pozo); for (int i = 0; i <= Fondo_.Length; i++)
                {
                    string q = i == 0 ? "" : Fondo_[i - 1][0]; double fx = rx + i % 4 * (fw + hueco), fy = t + i / 4 * (alto + hueco);
                    H.Boton("fondo-" + (q == "" ? "no" : q), fx, fy, fw, alto, 16 * e, .08 * (1 - Cerca(fondoX, i % 4) * Cerca(fondoY, i / 4)), op, delegate { Fondo(q); }); if (q == "") H.Simbolo("\uE711", 18, fx + fw / 2, fy + fh / 2 + 4 * e, .6 * op); else if (Muestra(q).Ver != IntPtr.Zero) H.G.Pieza(Muestra(q), fx + 7 * e, fy + 7 * e, fw - 14 * e, fh - 8 * e, 0, op, 1); H.Texto(q == "" ? "El de Windows" : Fondo_[i - 1][1], 12, fw - 10 * e, fx + fw / 2, fy + fh + 16 * e, .5, op);
                }
                t += (Fondo_.Length / 4 + 1) * (alto + hueco) + 2 * e; t = Filas(rx, TonosFondo(rx, t, op), op); t = Sones(rx, t, op); H.Texto("El fondo se queda quieto a pantalla completa, donde no se ve, y con la batería.", 11.5, Der * e, rx + 2 * e, t + 8 * e, 0, .55 * op); H.Texto("Tu fondo de Windows no se cambia: vuelve al elegir «El de Windows» o al cerrar el dock.", 11.5, Der * e, rx + 2 * e, t + 27 * e, 0, .55 * op); H.Texto("Las aplicaciones con sonido propio siguen usando el suyo. Con «Windows» vuelven los que tenías.", 11.5, Der * e, rx + 2 * e, t + 46 * e, 0, .55 * op); return t + 60 * e;
            }
            if (id == "noche") { t = Filas(rx, t, op); Regla("calor", "Calidez de la luz nocturna", "\uE706", "\uE708", aj.Calor, rx, ref t, op * (aj.Noche ? 1 : .5), calor); return t; }
            t = Filas(rx, t, op); if (id == "ventanas") Regla("radio", "Redondeo de las ventanas", "\uE71F", "\uE8A3", (int)Math.Round((aj.Radio - Ajustes.RadioMenor) * 100.0 / (Ajustes.RadioMayor - Ajustes.RadioMenor)), rx, ref t, op * (aj.Redondas ? 1 : .5), delegate(int v) { Radio((int)Math.Round(Ajustes.RadioMenor + v * (Ajustes.RadioMayor - Ajustes.RadioMenor) / 100.0)); }, aj.Radio == Ajustes.RadioMenor ? "Como Windows" : aj.Radio + " px"); if (id == "escritorio") { Accion("ciudad", aj.Ciudad == "" ? "Elegir la ciudad del tiempo…" : "Tiempo en " + aj.Ciudad.Split(',')[0] + ". Cambiar…", rx, t, Der * e, op, false, Ciudad); H.Texto("Se mueven arrastrándolos por el escritorio. El tiempo viene de open-meteo.com.", 11.5, Der * e, rx + 2 * e, t + 58 * e, 0, .55 * op); t += 72 * e; } if (id != "general") return t;
            { double lw = 94 * e, lh = 32 * e, h = 52 * e, px = rx + Der * e - 3 * lw - 10 * e, py = t + (h - lh) / 2; string[] li = Lenguas, ln = { "Automático", "Español", "English" }; H.Fondo(rx, t, Der * e, h, 20 * e, .08 * op, null); H.Texto("Idioma", 13.5, 150 * e, rx + 16 * e, t + h / 2, 0, op); H.Fondo(px, py, 3 * lw, lh, lh / 2, .10 * op, null); H.Fondo(px + habla.X * lw, py, lw, lh, lh / 2, op, Acento); for (int i = 0; i < 3; i++) { string q = li[i]; H.Boton("idioma-" + q, px + i * lw, py, lw, lh, lh / 2, 0, op, delegate { Lengua(q); }); H.Texto(ln[i], 12.5, lw - 8 * e, px + (i + .5) * lw, t + h / 2, .5, op); } t += h + 14 * e; }
            if (Vias.Hay) { bool nu = Vias.Nueva != null && !Vias.Ocupado; if (nu) H.Fondo(rx, t, Der * e, 40 * e, 14 * e, op, Acento); H.Boton("mira", rx, t, Der * e, 40 * e, 14 * e, nu ? 0 : .10, op, delegate { if (!Vias.Ocupado) Mira(); }); H.Texto(Vias.Ocupado ? Vias.Estado : nu ? "Actualizar a la versión " + Vias.Nueva : "Buscar ahora", 13, Der * e - 16 * e, rx + Der * e / 2, t + 20 * e, .5, op); t += 50 * e; H.Texto(Vias.Ocupado || Vias.Estado == "" ? "Tienes la " + Numero : Vias.Estado, 11.5, Der * e, rx + 2 * e, t + 4 * e, 0, .55 * op); t += 24 * e; }
            double m = (Der - 10) / 2 * e; Accion("carpeta", "Abrir la carpeta de ajustes", rx, t, m, op, false, delegate { H.Cerrar(); Carpeta(); }); Accion("salir", "Cerrar " + Programa.Nombre, rx + m + 10 * e, t, m, op, false, Salir); t += 50 * e; Accion("bienvenida", "Ver la bienvenida", rx, t, Der * e, op, false, Bienvenida); t += 50 * e; bool pide = DateTime.UtcNow < seguro;
            Accion("restablecer", pide ? "Pulsa otra vez para restablecer" : "Restablecer los ajustes", rx, t, Der * e, op, pide, delegate { if (DateTime.UtcNow < seguro) { seguro = DateTime.MinValue; Restablecer(); } else seguro = DateTime.UtcNow.AddSeconds(5); });
            H.Texto("Tus aplicaciones del dock no se tocan. Al cerrar, vuelve la barra de tareas de Windows.", 11.5, Der * e, rx + 2 * e, t + 58 * e, 0, .55 * op); H.Texto("Gratuito y con licencia MIT.", 11.5, Der * e, rx + 2 * e, t + 78 * e, 0, .55 * op); return t + 92 * e;
        }
    }
}