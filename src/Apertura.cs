using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    sealed partial class Dock
    {
        // Pulsar un aviso abre su aplicacion con el mismo rebote que desde cualquier otro sitio.
        public void AbrirDeAviso(string id)
        {
            Process.Start("explorer.exe", "\"shell:AppsFolder\\" + id + "\""); Programita p = menuApps.PorId(id);
            if (p != null && menuApps.VentanaDe(p) == IntPtr.Zero) Arranca(@"shell:AppsFolder\" + p.Id, p.Ruta, p.Id, p.Nombre);
        }
        // Para las pruebas.
        public App DeExe(string exe) { return apps.Find(delegate(App a) { return !a.Saliendo && a.Exe.EndsWith(exe, StringComparison.OrdinalIgnoreCase); }); }
        public void LanzarRuta(string ruta, string nombre) { App a = new App(); a.Ruta = a.Exe = ruta; a.Nombre = nombre; Lanzar(a); }
    }

    static partial class Programa
    {
        // Abre el Mapa de caracteres por todos los caminos y mide el rebote de su icono: tiene que ser siempre el mismo.
        // De donde sale y a donde vuelve cada panel: con la tecla Windows y con el raton.
        static void PruebaOrigen(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; bool mide = false; PointF nace = PointF.Empty, muere = PointF.Empty;
            h.AlMedir = delegate(Hoja q, double w, double a, double op) { if (!mide) return; if (nace.IsEmpty) nace = q.VidrioEn; muere = q.VidrioEn; };
            Func<string, Point> icono = delegate(string n) { for (int i = 0; i < d.Iconos.Count; i++) if (d.Iconos[i].Nombre == n) return d.CentroDe(i); return Point.Empty; }; Func<PointF, Point, string> lejos = delegate(PointF p, Point q) { double x = Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y)); return x.ToString("0") + " puntos"; };
            Action<string, string, Action> prueba = delegate(string t, string n, Action abre)
            {
                string f = t.Replace(" ", "-"); en(900, delegate { nace = muere = PointF.Empty; mide = true; abre(); }); for (int i = 0; i < 4; i++) { int j = i; en(45, delegate { try { Parpadeo.Foto(h, Path.Combine(dir, f + j + ".png")); } catch (ArgumentException) { } catch (IOException) { } }); }
                en(900, delegate { Point o = icono(n); double x = Math.Abs(nace.X - o.X); log.AppendLine((h.Abierta && x < 25 ? "Bien" : "MAL") + ", " + t + ": icono en " + o + ", nace a " + lejos(nace, o) + ", la gota sale de " + lejos(h.Fuente, o)); h.Cerrar(); d.Salir(); });
                en(900, delegate { Point o = icono(n); log.AppendLine((Math.Abs(h.Fuente.X - o.X) < 3 ? "Bien" : "MAL") + ", al cerrar vuelve a " + lejos(h.Fuente, o) + " de su icono, último cuadro a " + lejos(muere, o)); mide = false; });
            };
            Action tecla = delegate { TeclaWin.Simular1(0x5B, true); TeclaWin.Simular1(0x5B, false); };
            en(6500, delegate { }); prueba("tecla Windows", "Inicio", tecla); prueba("sin raton", "Inicio", delegate { d.Pulsa("Inicio"); }); prueba("con el raton", "Inicio", delegate { d.Mover(icono("Inicio")); d.Pulsar(icono("Inicio"), MouseButtons.Left); d.Levantar(icono("Inicio"), MouseButtons.Left); });/**/
            prueba("otra vez la tecla", "Inicio", tecla); en(600, delegate { d.AbrirAjustes(); }); en(900, delegate { log.AppendLine("Ajustes, que no tiene icono: abierto " + h.Abierta + ", sale de " + h.Fuente); d.Pulsa("Inicio"); }); en(900, delegate { h.Cerrar(); }); en(200, delegate { log.AppendLine((Math.Abs(h.Fuente.X - icono("Inicio").X) < 3 ? "Bien" : "MAL") + ", de Ajustes a aplicaciones y cerrar: vuelve a su icono"); });
            en(900, delegate { h.AlMedir = null; File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString(), Encoding.UTF8); d.Despedir(); }); Correr(pasos, log, dir);
        }
        static void PruebaApertura(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            const string X = "charmap.exe"; string ruta = Path.Combine(Environment.SystemDirectory, X); Stopwatch r = Stopwatch.StartNew(); double pide = 0, sube = -1, alto = 0, sale = -1, fin = 0; bool mide = false; List<double> altos = new List<double>(); List<int> antes = new List<int>(); foreach (Process p in Process.GetProcessesByName("charmap")) antes.Add(p.Id);
            Timer t = new Timer(); t.Interval = 5; t.Tick += delegate { if (!mide) return; App a = d.DeExe(X); if (a == null) return; double x = a.Salto.X, z = r.Elapsed.TotalMilliseconds - pide; if (x > .5) { if (sube < 0) sube = z; fin = z; } alto = Math.Max(alto, x); if (sale < 0 && a.Ventanas.Count > 0) sale = z; }; t.Start();
            Action<string, Action> camino = delegate(string n, Action abre)
            {
                en(600, delegate { pide = r.Elapsed.TotalMilliseconds; sube = sale = -1; alto = fin = 0; mide = true; abre(); }); en(350, delegate { if (altos.Count == 0) d.Cuadro(Path.Combine(dir, "rebote.png")); });
                en(3200, delegate { mide = false; altos.Add(alto); log.AppendLine((sube < 0 || sale < 0 ? "MAL " : "") + n + ": sube " + alto.ToString("0.0") + " puntos, empieza a los " + sube.ToString("0") + " ms, acaba a los " + fin.ToString("0") + ", ventana a los " + sale.ToString("0")); foreach (Process p in Process.GetProcessesByName("charmap")) if (!antes.Contains(p.Id)) p.CloseMainWindow(); }); en(1500, delegate { App a = d.DeExe(X); if (a != null && !a.Anclada) log.AppendLine("MAL sigue en el dock tras cerrarla"); });
            };
            Programita m = null; en(6500, delegate { foreach (Programita p in d.MenuDe.Encontrar("mapa de caracteres", 4)) if (m == null && p.Ruta.EndsWith(X, StringComparison.OrdinalIgnoreCase)) m = p; if (m == null) throw new InvalidOperationException("No se encuentra el Mapa de caracteres"); });
            camino("Desde el dock", delegate { d.LanzarRuta(ruta, "Mapa de caracteres"); }); camino("Desde el panel de aplicaciones y la búsqueda", delegate { d.MenuDe.Lanzar(m); }); camino("Desde un aviso", delegate { d.AbrirDeAviso(m.Id); }); camino("Por su cuenta", delegate { Process.Start(X); });
            // Una que no llega a abrir ventana: rebota, espera y se va sola.
            en(300, delegate { d.Arranca(ruta, ruta, m.Id, "Mapa de caracteres"); }); en(3000, delegate { App a = d.DeExe(X); log.AppendLine((a != null ? "" : "MAL ") + "Sin ventana, a los 3 s: sigue esperando " + (a != null)); }); en(7000, delegate { App a = d.DeExe(X); log.AppendLine((a == null ? "" : "MAL ") + "Sin ventana, a los 10 s: se ha ido " + (a == null)); });
            en(100, delegate { double menos = double.MaxValue, mas = 0; foreach (double x in altos) { menos = Math.Min(menos, x); mas = Math.Max(mas, x); } log.AppendLine((mas - menos < 3 ? "" : "MAL ") + "Todas iguales: entre " + menos.ToString("0.0") + " y " + mas.ToString("0.0") + " puntos"); t.Dispose(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString(), Encoding.UTF8); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}
