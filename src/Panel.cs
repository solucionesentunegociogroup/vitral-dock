using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DockPropio
{
    // Una ventana abierta dentro del panel de vistas previas.
    sealed class Tarjeta { public IntPtr Ventana, Mini; public Textura Titulo; public int TituloW, TituloH; public double AnchoMini, AltoMini; }

    // Panel de vidrio que sustituye a la etiqueta y muestra en vivo las ventanas de una aplicacion.
    sealed partial class Dock
    {
        readonly Lienzo minis = new Lienzo();
        readonly List<Tarjeta> tarjetas = new List<Tarjeta>();
        readonly Muelle vista = new Muelle(0, 250, 32), panelW = new Muelle(0, 300, 35);
        readonly System.Windows.Forms.Timer abre = new System.Windows.Forms.Timer();
        App panelDe, ultimaSenalada; bool enPanel; int apuntada = -1; Point enCarta; RectangleF panel; Textura equis; int equisW, equisH;

        double CartaW { get { return 200 * escala; } }
        double MiniH { get { return 118 * escala; } }
        double PanelH { get { return 166 * escala; } }
        double Aire { get { return 12 * escala; } }

        void Abrir(App a)
        {
            if (arrastrada != null || menuAbierto || cerrando || HojaAbierta) return;
            SoltarTarjetas(); panelDe = a;
            foreach (IntPtr h in a.Ventanas)
            {
                if (tarjetas.Count == 4) break;
                Tarjeta t = new Tarjeta(); t.Ventana = h; t.Titulo = Escribir(Win.Titulo(h), 12, CartaW - 26 * escala, out t.TituloW, out t.TituloH);
                Win.RECT r;
                if (!Win.IsIconic(h) && Win.GetWindowRect(h, out r) && r.R > r.L && r.B > r.T && Win.DwmRegisterThumbnail(minis.Handle, h, out t.Mini) >= 0)
                {
                    double k = Math.Min(CartaW / (r.R - r.L), MiniH / (r.B - r.T));
                    t.AnchoMini = (r.R - r.L) * k; t.AltoMini = (r.B - r.T) * k;
                }
                tarjetas.Add(t);
            }
            panelW.Meta = tarjetas.Count * (CartaW + Aire) + Aire;
            if (vista.X < .05) panelW.Fijar(panelW.Meta);
            vista.Meta = 1; Entradas(); Despertar();
        }
        void CerrarPanel() { abre.Stop(); enPanel = false; apuntada = -1; if (vista.Meta == 0) return; vista.Meta = 0; Entradas(); Despertar(); }
        void SoltarTarjetas()
        {
            foreach (Tarjeta t in tarjetas) { if (t.Mini != IntPtr.Zero) Win.DwmUnregisterThumbnail(t.Mini); Grafico.Soltar(ref t.Titulo); }
            tarjetas.Clear();
        }
        void Vigilar()
        {
            if (vista.Meta != 1) return;
            int n = Math.Min(4, panelDe.Ventanas.Count); bool igual = n == tarjetas.Count;
            for (int i = 0; igual && i < n; i++) igual = tarjetas[i].Ventana == panelDe.Ventanas[i];
            if (panelDe.Ventanas.Count == 0) CerrarPanel(); else if (!igual) Abrir(panelDe);
        }
        void Senalar(App a)
        {
            if (a == ultimaSenalada) return;
            ultimaSenalada = a; abre.Stop();
            if (a == null || a.Ventanas.Count == 0 || arrastrada != null) CerrarPanel();
            else if (vista.Meta == 1) Abrir(a);
            else abre.Start();
        }
        double Techo { get { return zona.Height - (zona.Bottom - Base) - AltoDock - Icono * (Lupa - 1); } }

        // Devuelve si el raton esta en el panel o en el pasillo que lo une con el dock.
        bool SobrePanel(double x, double y)
        {
            enPanel = vista.Meta == 1 && y < Techo && y > panel.Top - 6 && x > panel.Left - 6 && x < panel.Right + 6;
            int antesDe = apuntada; apuntada = -1;
            if (enPanel && y < panel.Bottom)
            {
                int i = (int)((x - panel.Left - Aire / 2) / (CartaW + Aire));
                if (i >= 0 && i < tarjetas.Count) apuntada = i;
            }
            enCarta = new Point((int)(x - panel.Left - Aire - apuntada * (CartaW + Aire)), (int)(y - panel.Top));
            if (antesDe != apuntada) Despertar();
            return enPanel;
        }
        bool EnEquis { get { return apuntada >= 0 && enCarta.X > CartaW - 26 * escala && enCarta.Y > Aire + MiniH; } }
        void ElegirTarjeta()
        {
            IntPtr h = tarjetas[apuntada].Ventana;
            if (EnEquis) { Win.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); return; }
            CerrarPanel(); Win.Activar(h);
        }

        // Primero se apaga la etiqueta y luego se enciende el panel, que tiene su tamano desde el primer momento.
        double PasoPanel { get { return Math.Max(0, Math.Min(1, vista.X * 3.4 - 2.4)); } }
        void MedirPanel(ref Escena e)
        {
            double w = panelW.X, h = PanelH, abajo = e.EtY + e.EtH - pegada; double s = Math.Max(0, Math.Min(1, vista.X)), fw = e.EtW + (w - e.EtW) * s, fh = e.EtH + (h - e.EtH) * s, medio = e.EtX + e.EtW / 2; // La etiqueta se derrama hasta ser el panel; las vistas estan ya en su sitio.
            double x = Math.Max(4, Math.Min(zona.Width - w - 4, e.EtX + e.EtW / 2 - w / 2));
            panel = new RectangleF((float)x, (float)(abajo - h), (float)w, (float)h);
            e.EtX = (float)(medio - fw / 2 + (panel.X + w / 2 - medio) * s); e.EtY = (float)(abajo - fh + pegada * (1 - s)); e.EtW = (float)fw; e.EtH = (float)fh; e.EtRadio = (float)(24 * escala); e.EtFuera = (float)Math.Max(0, 1 - vista.X * 3);
        }
        void PintarPanel(double op)
        {
            double ver = PasoPanel * op;
            for (int i = 0; i < tarjetas.Count; i++)
            {
                Tarjeta t = tarjetas[i]; double x = panel.Left + Aire + i * (CartaW + Aire), y = panel.Top + Aire;
                if (i == apuntada) g.Pieza(t.Titulo, x - Aire / 2, y - Aire / 2, CartaW + Aire, PanelH - Aire, 2, .14 * ver, 11 * escala);
                if (t.Mini != IntPtr.Zero)
                {
                    Win.MINI p = new Win.MINI(); p.Que = 0x1 | 0x4 | 0x8; p.Opacidad = (byte)(255 * ver); p.Visible = ver > .02 ? 1 : 0;
                    p.Donde.L = (int)(x + (CartaW - t.AnchoMini) / 2); p.Donde.T = (int)(y + (MiniH - t.AltoMini) / 2);
                    p.Donde.R = (int)(p.Donde.L + t.AnchoMini); p.Donde.B = (int)(p.Donde.T + t.AltoMini);
                    Win.DwmUpdateThumbnailProperties(t.Mini, ref p);
                }
                else { double l = 64 * escala; g.Pieza(panelDe.Icono, x + (CartaW - l) / 2, y + (MiniH - l) / 2, l, l, 0, ver * .8, 1); }
                double ty = Math.Round(y + MiniH + 7 * escala);
                g.Pieza(t.Titulo, Math.Round(x + 2), ty, t.TituloW, t.TituloH, 3, ver, 1);
                if (i == apuntada)
                {
                    double l = 20 * escala, ex = Math.Round(x + CartaW - l), ey = Math.Round(ty + t.TituloH / 2.0 - l / 2);
                    if (EnEquis) g.Pieza(equis, ex, ey, l, l, 2, .3 * ver, 1);
                    g.Pieza(equis, Math.Round(ex + (l - equisW) / 2), Math.Round(ey + (l - equisH) / 2), equisW, equisH, 3, ver, 1);
                }
            }
        }
        public string Vistas() { int vivas = 0; foreach (Tarjeta t in tarjetas) if (t.Mini != IntPtr.Zero) vivas++; return "panel " + (vista.Meta == 1 ? "abierto" : "cerrado") + ", tarjetas " + tarjetas.Count + ", en vivo " + vivas; }
        public Point EnTarjeta(int i, bool cerrar) { return new Point((int)(zona.X + panel.Left + Aire + i * (CartaW + Aire) + (cerrar ? CartaW - 10 * escala : CartaW / 2)), (int)(zona.Y + panel.Top + Aire + (cerrar ? MiniH + 14 * escala : MiniH / 2))); }
        public Rectangle Zona { get { return zona; } }
    }

}
