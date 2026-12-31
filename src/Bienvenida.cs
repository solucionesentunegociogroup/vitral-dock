using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Sale una vez, la primera. Todo lo que ofrece esta tambien en Ajustes.
    sealed class Bienvenida : Contenido
    {
        readonly double e; readonly Ajustes aj; readonly Textura logo; int pag; readonly Muelle pasa = new Muelle(1, 200, 29); static readonly float[] Acento = { .04f, .48f, 1f }; public Action<string> Tema, Vidrio, Lengua; public Func<bool> Inicia; public Action CambiarInicio; public Action<string> Cambiar; const int Paginas = 4;
        public Bienvenida(double escala, Ajustes aj, Textura logo) { e = escala; this.aj = aj; this.logo = logo; }
        public override double Ancho { get { return 620 * e; } } public override double Alto { get { return 430 * e; } } public override bool Flota { get { return true; } } public int Pagina { get { return pag; } }
        public override void AlAbrir() { pag = 0; pasa.Fijar(1); } public override bool Paso(double dt) { return pasa.Paso(dt); }
        void Ir(int n) { if (n < 0) return; if (n >= Paginas) { H.Cerrar(); return; } pag = n; pasa.Fijar(0); pasa.Meta = 1; H.Despertar(); }
        public override void Tecla(Keys k) { if (k == Keys.Right || k == Keys.Enter) Ir(pag + 1); else if (k == Keys.Left) Ir(pag - 1); }
        void Titulo(string t, string s, double x, double y, double op) { H.Texto(t, 21, 540 * e, x + Ancho / 2, y + 48 * e, .5, op); H.Texto(s, 13, 540 * e, x + Ancho / 2, y + 78 * e, .5, .7 * op); }
        void Elegir(string id, string t, bool si, double x, double y, double w, double op, Action f) { double h = 44 * e; if (si) H.Fondo(x, y, w, h, 16 * e, op, Acento); H.Boton(id, x, y, w, h, 16 * e, si ? 0 : .11, op, f); H.Texto(t, 13.5, w - 12 * e, x + w / 2, y + h / 2, .5, op); }
        void Llave(string id, string t, string s, bool si, double x, double y, double op, Action f) { double w = 500 * e, a = 60 * e, lw = 42 * e, lh = 25 * e, lx = x + w - lw - 16 * e, ly = y + (a - lh) / 2, b = lh - 6 * e; H.Boton(id, x, y, w, a, 18 * e, .09, op, f); H.Texto(t, 13.5, w - 100 * e, x + 18 * e, y + 21 * e, 0, op); H.Texto(s, 11.5, w - 100 * e, x + 18 * e, y + 41 * e, 0, .6 * op); H.Fondo(lx, ly, lw, lh, lh / 2, si ? op : .22 * op, si ? Acento : null); H.Fondo(lx + 3 * e + (si ? lw - lh : 0), ly + 3 * e, b, b, b / 2, op, Grafico.Blanco); }
        public override void Pintar(double x, double y, double op)
        {
            double p = op * Math.Max(0, Math.Min(1, pasa.X)), cx = x + Ancho / 2, ix = x + 60 * e;
            if (pag == 0) { double l = 96 * e; H.G.Pieza(logo, cx - l / 2, y + 40 * e, l, l, 0, p, 1); H.Texto("Te damos la bienvenida a " + Programa.Nombre, 23, 560 * e, cx, y + 176 * e, .5, p); H.Texto("Un dock de vidrio que ocupa el sitio de la barra de tareas.", 14, 540 * e, cx, y + 212 * e, .5, .75 * p); H.Texto("Si lo cierras, la barra de Windows vuelve tal como estaba.", 14, 540 * e, cx, y + 236 * e, .5, .75 * p); double iw = 120 * e; Elegir("b-es", "Español", !Idioma.Ingles, cx - iw - 5 * e, y + 304 * e, iw, p, delegate { Lengua("es"); }); Elegir("b-en", "English", Idioma.Ingles, cx + 5 * e, y + 304 * e, iw, p, delegate { Lengua("en"); }); }
            if (pag == 1)
            {
                Titulo("Elige su aspecto", "Cambia al momento. Luego puedes afinarlo en Ajustes.", x, y, p); string[] t = { "oscuro", "claro", "auto" }, n = { "Oscuro", "Claro", "Automático" }, v = { "Cristal", "Líquido", "Esmerilado", "Prisma", "Ahumado" }; double w = (500 - 20) / 3.0 * e; H.Texto("Tema", 12, 200 * e, ix + 4 * e, y + 122 * e, 0, .7 * p);
                for (int i = 0; i < 3; i++) { string q = t[i]; Elegir("b-" + q, n[i], aj.Tema == q, ix + i * (w + 10 * e), y + 138 * e, w, p, delegate { Tema(q); }); } H.Texto("Vidrio", 12, 200 * e, ix + 4 * e, y + 212 * e, 0, .7 * p); for (int i = 0; i < 5; i++) { string q = v[i]; Elegir("b-" + q, q, aj.Estilo == q, ix + i % 3 * (w + 10 * e), y + (228 + i / 3 * 54) * e, w, p, delegate { Vidrio(q); }); }
            }
            if (pag == 2)
            {
                Titulo("Decide qué hace", "Todo esto se puede cambiar después en Ajustes.", x, y, p); Llave("b-inicio", "Iniciar con Windows", "Lo primero que se abre al entrar", Inicia(), ix, y + 112 * e, p, CambiarInicio);
                Llave("b-teclawin", "Tecla Windows", "Abre tus aplicaciones", aj.TeclaWin, ix, y + 180 * e, p, delegate { Cambiar("teclawin"); }); Llave("b-ocultar", "Ocultar el dock", "Aparece al llevar el ratón abajo", aj.Ocultar, ix, y + 248 * e, p, delegate { Cambiar("ocultar"); });
            }
            if (pag == 3)
            {
                Titulo("Para moverte deprisa", "Estos atajos abren las piezas de vidrio.", x, y, p); string[][] f = { new[] { "Windows", "Todas tus aplicaciones" }, new[] { "Alt + Espacio", "Buscar aplicaciones, archivos y cuentas" }, new[] { "Windows + Tab", "Todas las ventanas a la vez" }, new[] { "Windows + V", "Lo que has copiado" }, new[] { "Windows + A", "Centro de control" }, new[] { "Clic derecho en el dock", "Ajustes y todo lo demás" } };
                for (int i = 0; i < f.Length; i++) { double fy = y + (112 + i * 37) * e; H.Fondo(ix, fy, 190 * e, 30 * e, 11 * e, .14 * p, null); H.Texto(f[i][0], 12.5, 178 * e, ix + 95 * e, fy + 15 * e, .5, p); H.Texto(f[i][1], 13, 300 * e, ix + 206 * e, fy + 15 * e, 0, .85 * p); }
            }
            double by = y + Alto - 62 * e, bw = 128 * e, bh = 40 * e; if (pag > 0) { H.Boton("b-atras", x + 24 * e, by, bw, bh, bh / 2, .11, op, delegate { Ir(pag - 1); }); H.Texto("Atrás", 13.5, bw, x + 24 * e + bw / 2, by + bh / 2, .5, op); }
            double sx = x + Ancho - bw - 24 * e; H.Fondo(sx, by, bw, bh, bh / 2, op, Acento); H.Boton("b-sigue", sx, by, bw, bh, bh / 2, 0, op, delegate { Ir(pag + 1); }); H.Texto(pag == Paginas - 1 ? "Empezar" : "Siguiente", 13.5, bw, sx + bw / 2, by + bh / 2, .5, op);
            for (int i = 0; i < Paginas; i++) H.Fondo(cx + (i - (Paginas - 1) / 2.0) * 16 * e - 3.5 * e, by + bh / 2 - 3.5 * e, 7 * e, 7 * e, 3.5 * e, (i == pag ? 1 : .28) * op, null);
        }
    }

    sealed partial class Dock
    {
        Bienvenida bienvenida; public Bienvenida BienvenidaDe { get { return bienvenida; } }
        public void AbrirBienvenida()
        {
            if (bienvenida == null)
            {
                Textura t; using (Stream s = typeof(Dock).Assembly.GetManifestResourceStream("vitral.ico")) { byte[] q = new byte[s.Length]; s.Read(q, 0, q.Length); using (Bitmap b = new Bitmap(new MemoryStream(q, BitConverter.ToInt32(q, 18), BitConverter.ToInt32(q, 14)))) t = g.DesdeImagen(b); }
                bienvenida = new Bienvenida(escala, aj, t); bienvenida.Tema = PonerTema; bienvenida.Lengua = PonerIdioma; bienvenida.Vidrio = PonerVidrio; bienvenida.Inicia = delegate { return ConWindows; }; bienvenida.CambiarInicio = delegate { ConWindows = !ConWindows; }; bienvenida.Cambiar = preferencias.Alternar;
            }
            Flotar(bienvenida);
        }
        void SaludarSiEsNuevo() { if (!aj.Nuevo || Simulado) return; Timer t = new Timer(); t.Interval = 2600; t.Tick += delegate { t.Dispose(); if (!HojaAbierta && !completa) AbrirBienvenida(); }; t.Start(); }
    }

    static partial class Programa
    {
        static void PruebaBienvenida(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; Rectangle p = Rectangle.Empty; Action<string> clic = delegate(string id) { h.Cuadro(null); h.Mover(h.Sitio(id)); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Mover(new Point(-9999, -9999)); };
            en(4500, delegate { log.AppendLine("Primera vez: " + d.AjustesDe.Nuevo); d.AbrirBienvenida(); }); for (int i = 0; i < 4; i++) { int n = i; en(1100, delegate { if (n == 0) p = h.PanelDe; h.Cuadro(Path.Combine(dir, "pagina" + (n + 1) + ".png")); if (n == 1) { clic("b-claro"); h.Cuadro(null); log.AppendLine("Tema claro: " + (d.AjustesDe.Tema == "claro")); clic("b-oscuro"); } if (n == 2) { bool antes = d.AjustesDe.TeclaWin; clic("b-teclawin"); log.AppendLine("Tecla Windows cambia: " + (antes != d.AjustesDe.TeclaWin)); clic("b-teclawin"); } log.AppendLine("Página " + (d.BienvenidaDe.Pagina + 1) + ", mismo panel " + (p == h.PanelDe)); clic("b-sigue"); }); }
            en(900, delegate { log.AppendLine("Al empezar se cierra: " + !h.Abierta); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}