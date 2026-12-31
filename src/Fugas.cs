using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    static partial class Programa
    {
        // Repite cada accion muchas veces y mira cuanta memoria queda ocupada despues. Lo que crece siempre es una fuga.
        static void PruebaFugas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; Preferencias p = d.PreferenciasDe; Ajustes aj = d.AjustesDe; double antes = 0, ped0 = 0, apa0 = 0; long dib = 0, dib0 = 0; Grafico.AlPresentar += delegate { dib++; }; int asas = 0; d.AvisosDe.Solo = "Prueba Vitral"; Point fuera = new Point(-9999, -9999); Action<string> uno = delegate(string id) { foreach (Interruptor i in p.Todos) if (i.Id == id) i.Cambiar(); };
            Func<int> asa = delegate { using (Process yo = Process.GetCurrentProcess()) return yo.HandleCount; };
            string solo = Environment.GetEnvironmentVariable("VITRAL_SOLO") ?? ""; Action<string, int, int, Action<int>> repite = null; repite = delegate(string n, int veces, int ms, Action<int> a)
            {
                // Con VITRAL_SOLO se repite cuatro veces la misma tanda: una fuga sube igual en todas; lo que se guarda para reutilizar, solo en la primera.
                if (solo != "") { if (Array.IndexOf(solo.Split((char)44), n) < 0 && !(n.StartsWith("I ") && solo.Contains("Todos"))) return; string todo = solo; solo = ""; for (int i = 1; i <= 3; i++) repite(n + " " + i, veces, ms, a); solo = todo; return; }
                for (int i = 0; i < 2; i++) { int j = i; en(ms, delegate { a(j); }); } en(500, delegate { GC.Collect(); GC.WaitForPendingFinalizers(); Memoria.Soltar(); double x; Memoria.Leer(out x, out antes); Memoria.Montones(out ped0, out apa0); dib0 = dib; asas = asa(); });
                for (int i = 0; i < veces; i++) { int j = i; en(ms, delegate { a(j); }); }
                en(500, delegate { double x, r, q; Memoria.Leer(out x, out q); GC.Collect(); GC.WaitForPendingFinalizers(); Memoria.Soltar(); Memoria.Leer(out x, out r); double pe, ap; Memoria.Montones(out pe, out ap); log.AppendLine("[montones: pedida " + (pe - ped0).ToString("+0.00;-0.00") + ", apartada " + (ap - apa0).ToString("+0.0;-0.0") + ", dibujos " + (dib - dib0) + "] " + n + ", " + veces + " veces: " + (r - antes >= 0 ? "+" : "") + (r - antes).ToString("0.0") + " MB (" + ((r - antes) * 1024 / veces).ToString("0") + " KB cada una; antes de soltar " + (q - antes).ToString("0.0") + "), objetos " + (asa() - asas) + ", textos " + h.Textos + ", queda en " + r.ToString("0")); });
            };
            en(7000, delegate { }); repite("Nada", 10, 120, delegate(int i) { });
            repite("Abrir y cerrar Ajustes", 20, 260, delegate(int i) { if (i % 2 == 0) d.AbrirAjustes(); else h.Cerrar(); });
            repite("Abrir y cerrar aplicaciones", 20, 260, delegate(int i) { if (i % 2 == 0) d.Pulsa("Inicio"); else h.Cerrar(); });
            repite("Clic derecho", 20, 200, delegate(int i) { if (i % 2 == 0) d.Menu(d.Iconos[i / 2 % d.Iconos.Count]); else h.Cerrar(); });
            repite("Tamaño", 40, 40, delegate(int i) { p.TamanoDe(i % 2 == 0 ? 40 + i % 9 : 80 - i % 7); });
            repite("Vidrio", 30, 60, delegate(int i) { aj.Estilo = Estilo.Todos[i % 5]; p.Vidrio(); });
            repite("Tema", 20, 200, delegate(int i) { d.PonerTema(i % 2 == 0 ? "claro" : "oscuro"); });
            repite("Idioma, con Ajustes abierto", 20, 260, delegate(int i) { if (!h.Abierta) d.AbrirAjustes(); p.Lengua(i % 2 == 0 ? "en" : "es"); });
            en(200, delegate { h.Cerrar(); });
            foreach (string s in new[] { "uniformes", "ocultar", "sustituir", "barra", "completo", "papelera", "portapapeles", "rincon", "genio", "w-calendario" }) { string id = s; repite("Interruptor " + id, 16, 220, delegate(int i) { uno(id); }); }
            repite("Fondo animado", 8, 500, delegate(int i) { p.Fondo(i % 2 == 0 ? DockPropio.Fondo.Todos[i / 2 % DockPropio.Fondo.Todos.Length][0] : ""); });
            repite("Todas las ventanas", 12, 450, delegate(int i) { d.VerTodas(); });
            repite("Recortar", 8, 600, delegate(int i) { if (i % 2 == 0) d.Recortar(); else for (int j = 0; j < 3 && d.LaminaDe != null; j++) d.LaminaDe.Atras(); });
            repite("Buscar", 24, 120, delegate(int i) { if (i % 12 == 0) d.AbrirBuscar(); else if (i % 12 == 11) h.Cerrar(); else if (h.Actual == d.BuscaDe) d.BuscaDe.Letra(i % 12 < 6 ? (char)('a' + i % 5) : (char)8); });
            Action<Action, string, int> alterna = delegate(Action abre, string n, int ms) { repite(n, 16, ms, delegate(int i) { if (i % 2 == 0) abre(); else h.Cerrar(); }); };
            alterna(delegate { d.PulsaArriba("control", 0); }, "Centro", 250); alterna(delegate { d.PulsaArriba("hora", 0); }, "Calendario", 250); alterna(delegate { d.SuperiorDe.Clic("archivo"); }, "Menú de la barra", 250); alterna(delegate { d.AbrirPorta(); }, "Portapapeles", 250); alterna(delegate { d.Proyectar(); }, "Proyectar", 250);
            repite("Abrir una aplicación", 6, 1300, delegate(int i) { if (i % 2 == 0) { foreach (Programita q in d.MenuDe.Encontrar("mapa de caracteres", 4)) if (q.Ruta.EndsWith("charmap.exe", StringComparison.OrdinalIgnoreCase)) { d.MenuDe.Lanzar(q); break; } } else { App a = d.DeExe("charmap.exe"); if (a != null) foreach (IntPtr v in a.Ventanas) Win.PostMessage(v, 0x10, IntPtr.Zero, IntPtr.Zero); } });
            repite("Vista previa", 10, 700, delegate(int i) { if (i % 2 == 0) d.Mover(d.CentroDe(i / 2 % d.Cuantas)); else d.Salir(); });
            repite("Widget", 10, 500, delegate(int i) { d.PonerWidget("equipo"); });
            repite("Aviso", 8, 600, delegate(int i) { if (i % 2 == 0) Programa.Avisar("Prueba Vitral", "Vez " + i); else { d.EmergentesDe.Vaciar(); d.GloboDe.Cerrar(); } });
            repite("Indicador", 10, 400, delegate(int i) { Rectangle s = Screen.PrimaryScreen.Bounds; if (i % 2 == 0) { d.IndicadorDe.Mostrar(false, 10 + i, false, true); d.IndicaDe.Abrir(d.IndicadorDe, s.X + s.Width / 2, s.Bottom - 150, s, false, false); } else d.IndicaDe.Cerrar(); });
            repite("Quieto", 200, 40, delegate(int i) { });
            repite("Cuadros del dock", 800, 5, delegate(int i) { Point a = d.CentroDe(0), b = d.CentroDe(d.Cuantas - 1); int j = i % 80; d.Mover(new Point(a.X + (b.X - a.X) * (j <= 40 ? j : 80 - j) / 40, a.Y)); if (i == 799) d.Salir(); });
            repite("Cuadros del panel", 800, 5, delegate(int i) { if (!h.Abierta) d.AbrirAjustes(); List<Zona> z = h.Zonas; if (z.Count > 0) { RectangleF r = z[i / 4 % z.Count].R; h.Mover(new Point((int)(h.ZonaDe.X + r.X + r.Width / 2), (int)(h.ZonaDe.Y + r.Y + r.Height / 2))); } if (i == 799) h.Cerrar(); });
            repite("Secciones", 22, 250, delegate(int i) { if (!h.Abierta) d.AbrirAjustes(); string[] c = { "aspecto", "vidrio", "dock", "superior", "escritorio", "fondo", "avisos", "ventanas", "teclado", "noche", "general" }; Point q = h.Sitio("sec-" + c[i % 11]); if (!q.IsEmpty) { h.Mover(q); h.Pulsar(); h.Levantar(MouseButtons.Left); } if (i == 21) h.Cerrar(); });
            if (Array.IndexOf(solo.Split((char)44), "Minimizar") >= 0) { en(100, delegate { foreach (Programita q in d.MenuDe.Encontrar("mapa de caracteres", 4)) if (q.Ruta.EndsWith("charmap.exe", StringComparison.OrdinalIgnoreCase)) { d.MenuDe.Lanzar(q); break; } }); en(2500, delegate { }); }
            repite("Minimizar", 10, 900, delegate(int i) { App a = d.DeExe("charmap.exe"); if (a == null) return; Point q = d.CentroDe(d.Iconos.IndexOf(a)); d.Pulsar(q, MouseButtons.Left); d.Levantar(q, MouseButtons.Left); });
            en(100, delegate { App a = d.DeExe("charmap.exe"); if (a != null) foreach (IntPtr v in a.Ventanas) Win.PostMessage(v, 0x10, IntPtr.Zero, IntPtr.Zero); });
            Action<string> toca = delegate(string id) { Point q = h.Sitio(id); if (!q.IsEmpty) { h.Mover(q); h.Pulsar(); h.Levantar(MouseButtons.Left); } };
            foreach (string s in new[] { "mas", "sonido-mas", "wifi-mas", "reloj" }) { string id = s; repite("Centro " + id, 12, 450, delegate(int i) { if (i % 3 == 0) d.PulsaArriba("control", 0); else if (i % 3 == 1) toca(id); else h.Cerrar(); }); }
            repite("Categorías", 12, 350, delegate(int i) { if (i == 0) d.Pulsa("Inicio"); List<string> c = h.Botones("cat-"); if (c.Count > 0) toca(c[i / 2 % c.Count]); if (i == 11) h.Cerrar(); });
            repite("Buscar aplicaciones", 16, 120, delegate(int i) { if (i == 0) d.Pulsa("Inicio"); if (h.Actual == d.MenuDe) d.MenuDe.Letra(i % 8 < 4 ? "mapa"[i % 4] : (char)8); if (i == 15) h.Cerrar(); });
            repite("Menú de aplicación", 10, 350, delegate(int i) { if (i == 0) d.Pulsa("Inicio"); if (h.Actual != d.MenuDe) return; if (i % 2 == 1) { h.Mover(h.Sitio("app0")); h.Pulsar(false); h.Levantar(MouseButtons.Right); } else d.MenuDe.Tecla(Keys.Escape); if (!h.Abierta) d.Pulsa("Inicio"); if (i == 9) h.Cerrar(); });
            repite("Rueda en aplicaciones", 12, 200, delegate(int i) { if (i == 0) d.Pulsa("Inicio"); d.MenuDe.Rueda(i % 2 == 0 ? -900 : 900); h.Despertar(); if (i == 11) h.Cerrar(); });
            repite("Idioma y centro", 12, 400, delegate(int i) { if (i % 6 == 0) p.Lengua("en"); if (i % 6 == 3) p.Lengua("es"); if (i % 3 == 0) d.PulsaArriba("control", 0); else if (i % 3 == 1) toca("mas"); else h.Cerrar(); });
            if (solo != "") foreach (Interruptor s in p.Todos) { Interruptor q = s; if (Array.IndexOf(new[] { "inicio", "versiones", "solas", "letra" }, q.Id) < 0 && Array.IndexOf(solo.Split((char)44), "Todos") >= 0) { string n = "I " + q.Id, era = solo; repite(n, 6, 260, delegate(int i) { q.Cambiar(); }); } }
            // Cambiar la forma de los iconos dos veces seguidas no puede dejar ninguno vacio.
            if (solo == "" || solo == "iconos") { int menos = 9999; en(100, delegate { uno("uniformes"); }); en(350, delegate { uno("uniformes"); }); for (int i = 0; i < 120; i++) en(80, delegate { menos = Math.Min(menos, d.MenuDe.ConIcono); }); en(10, delegate { log.AppendLine((menos > d.MenuDe.Total * .9 && d.MenuDe.AlDia > d.MenuDe.Total * .9 ? "Bien" : "MAL") + ", iconos: " + d.MenuDe.Total + " aplicaciones, nunca menos de " + menos + " con icono, al día " + d.MenuDe.AlDia); }); }
            if (solo == "" || solo == "iconos") en(100, delegate { DateTime t = new DateTime(2026, 12, 30, 19, 8, 0); p.Lengua("en"); string a = t.ToString("t"); p.Lengua("es"); log.AppendLine("Hora en inglés: " + a + ", en español: " + t.ToString("t")); });
            en(300, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString(), Encoding.UTF8); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}