using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // Archivos dejados en el dock para soltarlos luego en otro sitio. Solo se apunta donde estan: no se copian ni se mueven.
    sealed class Estante : Contenido
    {
        readonly double e; readonly Control hilo; public readonly List<string> Rutas = new List<string>(); readonly Dictionary<string, Textura> iconos = new Dictionary<string, Textura>(); readonly HashSet<string> pedidos = new HashSet<string>(); readonly Muelle baja = new Muelle(0, 260, 33); const int Columnas = 4; const double Celda = 104;
        public Action Cambio; public Action<string> Derecho; public Func<string[], bool> Llevar; // Llevar: arrastra de verdad y dice si se soltaron en algun sitio.
        public Estante(double escala, Control hilo) { e = escala; this.hilo = hilo; }
        public int Meter(IEnumerable<string> l) { int n = 0; foreach (string r in l) if ((File.Exists(r) || Directory.Exists(r)) && !Rutas.Exists(delegate(string q) { return string.Equals(q, r, StringComparison.OrdinalIgnoreCase); })) { Rutas.Add(r); n++; } if (n > 0) Cambio(); return n; }
        public void Quitar(string r) { Rutas.Remove(r); Textura t; if (iconos.TryGetValue(r, out t)) { Grafico.Soltar(ref t); iconos.Remove(r); } pedidos.Remove(r); Cambio(); if (H != null && H.Actual == this) { if (Rutas.Count == 0) H.Cerrar(); else H.Despertar(); } }
        public void Repasar() { foreach (string r in Rutas.ToArray()) if (!File.Exists(r) && !Directory.Exists(r)) Quitar(r); }
        bool Sacar(params string[] l) { H.SoltarBoton(); bool fuera = Llevar(l); if (fuera) foreach (string r in l) Quitar(r); else Repasar(); return false; }
        Textura Icono(string r)
        {
            Textura t; if (iconos.TryGetValue(r, out t)) return t; if (!pedidos.Add(r)) return t; Thread h = new Thread(delegate()
            {
                Bitmap b = null; try { Windows.Data.Pdf.PdfDocument no = null; string x = Path.GetExtension(r).ToLowerInvariant(); if (x == ".png" || x == ".jpg" || x == ".jpeg" || x == ".gif" || x == ".bmp") { Previa v = Vistazo.Leer(r, 256, 256, ref no); b = v.Imagen; } else b = Win.Icono(r); } catch (Exception) { } if (b == null) return;
                try { hilo.BeginInvoke((Action)delegate { if (pedidos.Contains(r) && H != null) { iconos[r] = H.G.DesdeImagen(b); H.Despertar(); } b.Dispose(); }); } catch (InvalidOperationException) { }
            });
            h.SetApartmentState(ApartmentState.STA); h.IsBackground = true; h.Start(); return t;
        }
        int Renglones { get { return Math.Max(1, (Rutas.Count + Columnas - 1) / Columnas); } }
        double Hueco { get { return Math.Min(3.4, Renglones) * Celda * e; } }
        public override double Ancho { get { return (Columnas * Celda + 28) * e; } }
        public override double Alto { get { return 72 * e + Hueco; } }
        public override double Esquina { get { return 28; } }
        public override void AlAbrir() { baja.Fijar(0); Repasar(); }
        public override bool Paso(double dt) { return baja.Paso(dt); }
        public override void Rueda(int d) { baja.Meta = Math.Max(0, Math.Min(Renglones * Celda * e - Hueco, baja.Meta - d * .8 * e)); }
        public override void Pintar(double x, double y, double op)
        {
            double W = Ancho, m = 14 * e, cy = y + 30 * e, bh = 30 * e; H.Texto(Rutas.Count == 1 ? "1 archivo" : Rutas.Count + " archivos", 15, 150 * e, x + 22 * e, cy, 0, op); double bw = 74 * e, bx = x + W - m - bw; H.Boton("vaciar", bx, cy - bh / 2, bw, bh, bh / 2, .08, op, delegate { foreach (string r in Rutas.ToArray()) Quitar(r); }); H.Texto("Vaciar", 12.5, bw, bx + bw / 2, cy, .5, op);
            if (Rutas.Count > 1) { bw = 124 * e; bx -= bw + 8 * e; Zona z = H.Boton("todos", bx, cy - bh / 2, bw, bh, bh / 2, .16, op, null); z.Saca = delegate { return Sacar(Rutas.ToArray()); }; H.Simbolo("\uE7C2", 12, bx + 20 * e, cy, op); H.Texto("Llevar todos", 12.5, bw - 34 * e, bx + 32 * e, cy, 0, op); }
            double top = y + 58 * e, h = Hueco, fin = top + h, c = Celda * e; H.G.Recortar(new Rectangle((int)x, (int)top, (int)W, (int)h));
            for (int i = 0; i < Rutas.Count; i++)
            {
                string r = Rutas[i], id = "archivo" + i; double cx = x + m + i % Columnas * c, ay = top + i / Columnas * c - baja.X; if (ay + c < top || ay > fin) continue; double zy = Math.Max(ay, top), zh = Math.Min(ay + c - 4 * e, fin) - zy; if (zh > 2) { Zona z = H.Boton(id, cx + 2 * e, zy, c - 4 * e, zh, 18 * e, 0, op, delegate { H.Cerrar(); try { System.Diagnostics.Process.Start(r); } catch (Exception k) { Programa.Avisar("No se pudo abrir " + Path.GetFileName(r), k.Message); } }); z.Derecho = delegate { Derecho(r); }; z.Saca = delegate { return Sacar(r); }; }
                Textura t = Icono(r); double l = 54 * e, mx = cx + c / 2, my = ay + 40 * e; if (t.Ver != IntPtr.Zero) { double k = l / Math.Max(t.Ancho, t.Alto), w = t.Ancho * k, a = t.Alto * k; H.G.Pieza(t, mx - w / 2, my - a / 2, w, a, 0, op, 1); } else H.Simbolo("\uE8A5", 30, mx, my, .7 * op); H.Texto(Path.GetFileName(r.TrimEnd('\\')), 11.5, c - 14 * e, mx, ay + 84 * e, .5, .92 * op);
            }
            H.G.Recortar(Rectangle.Empty);
        }
    }

    sealed partial class Dock
    {
        Estante estante; App cesta; bool saliendo; public Estante EstanteDe { get { return estante; } }
        void PrepararEstante()
        {
            estante = new Estante(escala, entrada); cesta = Fijo("Archivos guardados", delegate { AbrirHoja(estante, cesta); }); cesta.Aparece.Fijar(0); using (Bitmap b = Placa.Simbolo("\uE8B7", Color.FromArgb(74, 163, 255), Color.FromArgb(28, 98, 220))) cesta.Icono = g.DesdeImagen(b);
            estante.Rutas.AddRange(aj.Estante); estante.Cambio = PonerCesta; estante.Repasar(); PonerCesta();
            estante.Llevar = delegate(string[] l)
            {
                Form f = hoja.Entrada; saliendo = hoja.Ocupada = true; GiveFeedbackEventHandler gira = delegate { Girar(); }; f.GiveFeedback += gira;
                try { return f.DoDragDrop(new DataObject(DataFormats.FileDrop, l), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link) != DragDropEffects.None; } finally { f.GiveFeedback -= gira; saliendo = hoja.Ocupada = false; if (HojaAbierta && !hoja.TieneFoco) hoja.Cerrar(); }
            };
            estante.Derecho = delegate(string r)
            {
                ContextMenuStrip m = new ContextMenuStrip(); m.Items.Add(Op("Abrir", false, delegate { System.Diagnostics.Process.Start(r); })); m.Items.Add(Op("Ver en su carpeta", false, delegate { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + r + "\""); })); if (File.Exists(r)) m.Items.Add(Op("Enviar por el Portal", false, delegate { portal.Poner(new[] { r }); AbrirPortal(); })); m.Items.Add(Op("Quitar de aquí", false, delegate { estante.Quitar(r); })); hoja.Abrir(new MenuVidrio(m.Items, escala), hoja.ZonaDe.X + hoja.Raton.X, hoja.ZonaDe.Y + hoja.Raton.Y, monitor, true);
            };
        }
        // Solo ocupa sitio en el dock cuando tiene algo.
        void PonerCesta()
        {
            bool hay = estante.Rutas.Count > 0, esta = apps.Contains(cesta); cesta.Numero = estante.Rutas.Count; cesta.Nombre = "Archivos guardados: " + cesta.Numero; textoDe = null;
            if (hay && (!esta || cesta.Saliendo)) { cesta.Saliendo = false; if (!esta) { int n = 0; while (n < apps.Count && apps[n].Accion != null) n++; apps.Insert(n, cesta); } } else if (!hay && esta) { apps.Remove(cesta); cesta.Aparece.Fijar(0); }
            if (hay == esta) { } else Recolocar(); if (string.Join("|", aj.Estante.ToArray()) != string.Join("|", estante.Rutas.ToArray())) { aj.Estante = new List<string>(estante.Rutas); aj.Guardar(); } Despertar();
        }
        static bool SeAncla(string f) { return f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".url", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".appref-ms", StringComparison.OrdinalIgnoreCase); }
        // Lo que se queda en el dock entra justo donde se ha soltado.
        public void RecibirEn(string[] fs, double x)
        {
            int n = 0; foreach (App a in apps) if (a.Anclada && (a.Accion != null || a.Centro < x)) n++; List<App> antes = new List<App>(apps); Recibir(fs); if (!antes.Contains(cesta) && apps.Contains(cesta)) n++;
            List<App> nuevas = apps.FindAll(delegate(App a) { return a.Anclada && a.Accion == null && !antes.Contains(a); }); if (nuevas.Count == 0) return; foreach (App a in nuevas) { apps.Remove(a); apps.Insert(Math.Min(n++, apps.Count), a); } GuardarOrden(); Recolocar(); Despertar();
        }
        // Programas y accesos directos se quedan en el dock, como siempre; lo demas va a la cesta.
        public void Recibir(string[] fs)
        {
            List<string> l = new List<string>(); foreach (string f in fs) if (SeAncla(f)) Anclar(f, Path.GetFileNameWithoutExtension(f), null); else l.Add(f); if (l.Count == 0) return; estante.Meter(l); if (estante.Rutas.Count > 0) Impulso(cesta); Despertar();
        }
        static string[] Traidos(DragEventArgs e) { return e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] ?? new string[0] : new string[0]; }
        void PrepararSoltar()
        {
            entrada.DragEnter += delegate(object s, DragEventArgs e) { bool hay = !saliendo && Traidos(e).Length > 0; e.Effect = !hay ? DragDropEffects.None : (e.AllowedEffect & DragDropEffects.Link) != 0 ? DragDropEffects.Link : e.AllowedEffect & DragDropEffects.Copy; if (hay && oculto.Meta == 1 && !completa && !asomada) { sobre = true; lento.Stop(); Mostrar(); } };
            entrada.DragLeave += delegate { Salir(); }; entrada.DragOver += delegate { if (oculto.Meta == 0 && Cursor.Position != raton) Mover(Cursor.Position); }; entrada.DragDrop += delegate(object s, DragEventArgs e) { string[] l = Traidos(e); if (l.Length > 0 && SobrePapelera(Cursor.Position)) AlaPapelera(l); else RecibirEn(l, Cursor.Position.X - zona.X); Salir(); };
        }
    }

    static partial class Programa
    {
        // Con archivos propios. El arrastre de verdad necesita la mano de la persona: aqui se finge a donde van.
        static void PruebaEstante(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; Estante s = d.EstanteDe; string c = Path.Combine(dir, "archivos"); Directory.CreateDirectory(c); List<string> l = new List<string>(); int cuantas = 0; string ini = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ajustes.ini");
            for (int i = 1; i <= 6; i++) { string f = Path.Combine(c, "Archivo " + i + (i % 2 == 0 ? ".txt" : ".png")); if (i % 2 == 0) File.WriteAllText(f, "prueba"); else using (Bitmap b = new Bitmap(300, 200)) { using (Graphics g = Graphics.FromImage(b)) g.Clear(i == 1 ? Color.Tomato : Color.SeaGreen); b.Save(f); } l.Add(f); } string llevo = ""; bool acepta = false; s.Llevar = delegate(string[] q) { llevo = q.Length + " (" + Path.GetFileName(q[0]) + ")"; return acepta; };
            Action<string> tira = delegate(string id) { Point p = h.Sitio(id); h.Mover(p); h.Cuadro(null); h.Pulsar(); h.Mover(new Point(p.X + 30, p.Y - 40)); h.Levantar(MouseButtons.Left); };
            en(5000, delegate { cuantas = d.Cuantas; d.Recibir(l.ToArray()); d.Recibir(new[] { l[0] }); }); en(1200, delegate { log.AppendLine("Soltar seis, y uno repetido: guardados " + s.Rutas.Count + ", iconos en el dock +" + (d.Cuantas - cuantas) + ", apuntados " + File.ReadAllText(ini).Contains("estante=" + l[5])); d.Cuadro(Path.Combine(dir, "dock.png")); d.Pulsa("Archivos guardados: 6"); });
            en(1500, delegate { h.Cuadro(Path.Combine(dir, "panel.png")); tira("archivo0"); log.AppendLine("Arrastrar uno y no soltarlo en nada: llevaba " + llevo + ", quedan " + s.Rutas.Count + ", panel abierto " + h.Abierta); acepta = true; h.Cuadro(null); tira("archivo0"); log.AppendLine("Soltarlo en su sitio: quedan " + s.Rutas.Count); File.Delete(l[1]); s.Repasar(); log.AppendLine("Uno borrado del disco desaparece: quedan " + s.Rutas.Count); });
            en(600, delegate { h.Cuadro(null); tira("todos"); log.AppendLine("Llevar todos: llevaba " + llevo + ", quedan " + s.Rutas.Count); }); en(900, delegate { log.AppendLine("Vacía: panel abierto " + h.Abierta + ", iconos en el dock +" + (d.Cuantas - cuantas) + ", apuntados " + File.ReadAllText(ini).Contains("estante=")); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}