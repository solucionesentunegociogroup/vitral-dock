using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DockPropio
{
    // Alt+Tab: las ventanas abiertas, en vivo, con la mas reciente primero.
    sealed class Cambio : Contenido
    {
        sealed class Ficha { public IntPtr V, Mini; public string Titulo; public double W, A; }
        readonly double e; readonly Func<IntPtr, Textura> icono; readonly Action<IntPtr> elegir; readonly Lienzo minis = new Lienzo(); readonly List<Ficha> fichas = new List<Ficha>(); int sel, fila; bool puesta;
        const int Columnas = 5, Filas = 3; const double CW = 236, CA = 172, Aire = 12;
        public Cambio(double escala, bool prueba, Func<IntPtr, Textura> icono, Action<IntPtr> elegir)
        { e = escala; this.icono = icono; this.elegir = elegir; Win.SetLayeredWindowAttributes(minis.Handle, 0, 255, 2); if (!prueba) Win.SetWindowDisplayAffinity(minis.Handle, 0x11); }
        public int Cuantas { get { return fichas.Count; } }
        public int EnVivo { get { int n = 0; foreach (Ficha f in fichas) if (f.Mini != IntPtr.Zero) n++; return n; } }
        public IntPtr Elegida { get { return sel < fichas.Count ? fichas[sel].V : IntPtr.Zero; } }
        public void Preparar(List<IntPtr> l, int primera) { Soltar(); fichas.Clear(); foreach (IntPtr h in l) { Ficha f = new Ficha(); f.V = h; f.Titulo = Win.Titulo(h); fichas.Add(f); } fila = 0; sel = primera; Ver(); }
        public void Mover(int d) { if (fichas.Count == 0) return; int n = sel + d; if (Math.Abs(d) > 1) { if (n < 0 || n >= fichas.Count) return; sel = n; } else sel = (n + fichas.Count) % fichas.Count; Ver(); if (H != null) H.Despertar(); }
        public int PorFila { get { return Columnas; } }
        void Ver() { int f = sel / Columnas; if (f < fila) fila = f; else if (f >= fila + Filas) fila = f - Filas + 1; }
        int NC { get { return Math.Max(1, Math.Min(Columnas, fichas.Count)); } }
        int NF { get { return Math.Max(1, Math.Min(Filas, (fichas.Count + Columnas - 1) / Columnas)); } }
        public override double Ancho { get { return (NC * (CW + Aire) + Aire) * e; } }
        public override double Alto { get { return (NF * (CA + Aire) + Aire) * e; } }
        public override double Esquina { get { return 28; } } public override bool AlInstante { get { return true; } }
        public override void AlAbrir()
        {
            puesta = false;
            foreach (Ficha f in fichas)
            {
                Win.RECT r; if (Win.IsIconic(f.V) || !Win.GetWindowRect(f.V, out r) || r.R <= r.L || r.B <= r.T || Win.DwmRegisterThumbnail(minis.Handle, f.V, out f.Mini) < 0) { f.Mini = IntPtr.Zero; continue; }
                double k = Math.Min((CW - 20) * e / (r.R - r.L), (CA - 46) * e / (r.B - r.T)); f.W = (r.R - r.L) * k; f.A = (r.B - r.T) * k;
            }
        }
        void Soltar() { foreach (Ficha f in fichas) if (f.Mini != IntPtr.Zero) { Win.DwmUnregisterThumbnail(f.Mini); f.Mini = IntPtr.Zero; } }
        public override void AlCerrar() { Soltar(); Win.ShowWindow(minis.Handle, 0); puesta = false; }
        public override void Tecla(Keys k) { if (k == Keys.Enter) elegir(Elegida); else if (k == Keys.Left) Mover(-1); else if (k == Keys.Right || k == Keys.Tab) Mover(1); }
        public override void Pintar(double x, double y, double op)
        {
            if (!puesta && H.Abierta) { puesta = true; Rectangle z = H.ZonaDe; Win.SetWindowPos(minis.Handle, (IntPtr)(-1), z.X, z.Y, z.Width, z.Height, 0x50); }
            for (int i = 0; i < fichas.Count; i++)
            {
                Ficha f = fichas[i]; int fi = i / Columnas - fila; bool se = fi >= 0 && fi < Filas; double cx = x + (Aire + i % Columnas * (CW + Aire)) * e, cy = y + (Aire + fi * (CA + Aire)) * e;
                if (f.Mini != IntPtr.Zero)
                {
                    Win.MINI p = new Win.MINI(); p.Que = 0x1 | 0x4 | 0x8; p.Visible = se && op > .02 ? 1 : 0; p.Opacidad = (byte)(255 * op);
                    p.Donde.L = (int)(cx + (CW * e - f.W) / 2); p.Donde.T = (int)(cy + 36 * e + ((CA - 46) * e - f.A) / 2); p.Donde.R = (int)(p.Donde.L + f.W); p.Donde.B = (int)(p.Donde.T + f.A); Win.DwmUpdateThumbnailProperties(f.Mini, ref p);
                }
                if (!se) continue;
                if (i == sel) { H.Fondo(cx, cy, CW * e, CA * e, 18 * e, .26 * op, null); }
                H.Boton("v" + i, cx, cy, CW * e, CA * e, 18 * e, 0, op, delegate { elegir(f.V); });
                Textura ic = icono(f.V); double k = 20 * e; if (ic.Ver != IntPtr.Zero) H.G.Pieza(ic, cx + 11 * e, cy + 9 * e, k, k, 0, op, 1);
                H.Texto(f.Titulo, 12.5, (CW - 52) * e, cx + 37 * e, cy + 19 * e, 0, (i == sel ? 1 : .85) * op);
                if (f.Mini == IntPtr.Zero && ic.Ver != IntPtr.Zero) { double l = 60 * e; H.G.Pieza(ic, cx + (CW * e - l) / 2, cy + 36 * e + ((CA - 46) * e - l) / 2, l, l, 0, .85 * op, 1); }
            }
        }
    }
}