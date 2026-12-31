using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DockPropio
{
    // Menu del clic derecho, dibujado con el mismo vidrio que el resto. Los submenus se abren en el mismo panel.
    sealed class MenuVidrio : Contenido
    {
        sealed class Linea { public string T, Atajo = "", Icono = ""; public bool Vale = true; public bool Marca, Raya, Hijo, Atras; public ToolStripItem I; }
        readonly double e; readonly ToolStripItemCollection raiz; List<Linea> lineas; public Action AlElegir; public Action<int> AlLado; double ancho, alto; int elegida = -1;
        static readonly float[] Azul = { .04f, .48f, 1f };
        public MenuVidrio(ToolStripItemCollection items, double escala) { raiz = items; e = escala; Poner(items, null); }
        void Poner(ToolStripItemCollection items, string titulo)
        {
            lineas = new List<Linea>(); elegida = -1; ancho = 210 * e; alto = 16 * e;
            if (titulo != null) { Linea a = new Linea(); a.T = titulo; a.Atras = true; lineas.Add(a); a = new Linea(); a.Raya = true; lineas.Add(a); }
            foreach (ToolStripItem i in items)
            {
                Linea l = new Linea(); l.I = i; ToolStripMenuItem m = i as ToolStripMenuItem; l.Raya = i is ToolStripSeparator; l.T = i.Text.Replace("&&", "&");
                if (m != null) { l.Marca = m.Checked; l.Hijo = m.DropDownItems.Count > 0; l.Vale = m.Enabled; l.Atajo = m.ShortcutKeyDisplayString ?? ""; l.Icono = m.Tag as string ?? ""; } lineas.Add(l);
            }
            using (Font f = new Font(DockPropio.Letra.Buena(DockPropio.Letra.Normal, 13), (float)(13 * e), GraphicsUnit.Pixel)) foreach (Linea l in lineas) if (!l.Raya) ancho = Math.Max(ancho, Math.Min(430 * e, TextRenderer.MeasureText(Idioma.De(l.T), f).Width + (l.Atajo == "" ? 0 : TextRenderer.MeasureText(l.Atajo, f).Width + (l.Hijo ? 32 : 14) * e) + 72 * e));
            foreach (Linea l in lineas) alto += Fila(l);
            if (H != null) H.Despertar();
        }
        // La marca fluye de una linea a otra: el borde de delante corre mas y se estira como una gota.
        readonly Muelle ma = new Muelle(0, 700, 53), mb = new Muelle(0, 700, 53), mv = new Muelle(0, 500, 45);
        public override bool Paso(double dt) { return ma.Paso(dt) | mb.Paso(dt) | mv.Paso(dt); }
        void Marcar(double a, double b, bool hay)
        {
            mv.Meta = hay ? 1 : 0; if (!hay) return; if (mv.X < .05) { ma.Fijar(a); mb.Fijar(b); return; } if (ma.Meta == a && mb.Meta == b) return;
            bool baja = b > mb.X; ma.Fuerza = baja ? 420 : 1100; mb.Fuerza = baja ? 1100 : 420; ma.Freno = 2 * Math.Sqrt(ma.Fuerza); mb.Freno = 2 * Math.Sqrt(mb.Fuerza); ma.Meta = a; mb.Meta = b; H.Despertar();
        }
        double Fila(Linea l) { return (l.Raya ? 11 : 32) * e; }
        public override double Ancho { get { return ancho; } }
        public override double Alto { get { return alto; } }
        public override double Esquina { get { return 20; } }
        void Elegir(Linea l)
        {
            if (!l.Vale) return;
            if (l.Atras) Poner(raiz, null);
            else if (l.Hijo) Poner(((ToolStripMenuItem)l.I).DropDownItems, l.T);
            else { if (AlElegir != null) AlElegir(); else H.Cerrar(); l.I.PerformClick(); }
        }
        public override void Tecla(Keys k)
        {
            if (k == Keys.Enter && elegida >= 0) { Elegir(lineas[elegida]); return; }
            if (k == Keys.Left && lineas[0].Atras) { Elegir(lineas[0]); return; }
            if (k == Keys.Right && elegida >= 0 && lineas[elegida].Hijo) { Elegir(lineas[elegida]); return; }
            if (AlLado != null && (k == Keys.Left || k == Keys.Right)) { AlLado(k == Keys.Left ? -1 : 1); return; }
            int p = k == Keys.Down ? 1 : k == Keys.Up ? -1 : 0; if (p == 0) return;
            if (!lineas.Exists(delegate(Linea q) { return !q.Raya && q.Vale; })) return;
            do elegida = elegida < 0 && p < 0 ? lineas.Count - 1 : (elegida + p + lineas.Count) % lineas.Count; while (lineas[elegida].Raya || !lineas[elegida].Vale);
        }
        public override void Pintar(double x, double y, double op)
        {
            y += 8 * e; double arriba = y, va = y; bool hay = false; for (int i = 0; i < lineas.Count; i++) { Linea q = lineas[i]; double fh = Fila(q); if (!q.Raya && (q.Vale && H.Encima("linea" + i) || (i == elegida && !H.ConRaton))) { Marcar(va - arriba, va - arriba + fh, true); hay = true; } va += fh; } if (!hay) Marcar(0, 0, false);
            if (mv.X > .02) H.Fondo(x + 8 * e, arriba + ma.X, ancho - 16 * e, Math.Max(4, mb.X - ma.X), 12 * e, .95 * op * Math.Min(1, mv.X), Azul);
            for (int i = 0; i < lineas.Count; i++)
            {
                Linea l = lineas[i]; double h = Fila(l);
                if (l.Raya) { H.Fondo(x + 18 * e, y + h / 2, ancho - 36 * e, Math.Max(1, e), 1.01, .18 * op, null); y += h; continue; }
                string id = "linea" + i; bool en = l.Vale && H.Encima(id) || (i == elegida && !H.ConRaton);
                H.Boton(id, x + 8 * e, y, ancho - 16 * e, h, 12 * e, 0, 0, delegate { Elegir(l); });
                double o = l.Vale ? op : .38 * op; if (l.Icono != "" && !l.Marca) H.Simbolo(l.Icono, 13.5, x + 26 * e, y + h / 2, .9 * o); if (l.Atajo != "") H.Texto(l.Atajo, 12, 150 * e, x + ancho - (l.Hijo ? 38 : 20) * e, y + h / 2, 1, (en ? .9 : .5) * o); if (l.Marca) H.Simbolo("\uE73E", 12, x + 25 * e, y + h / 2, op); if (l.Atras) H.Simbolo("\uE76B", 11, x + 25 * e, y + h / 2, .8 * op);
                H.Texto(l.T, 13, ancho - 68 * e, x + 38 * e, y + h / 2, 0, o); if (l.Hijo) H.Simbolo("\uE76C", 11, x + ancho - 24 * e, y + h / 2, .7 * op);
                y += h;
            }
        }
    }
}