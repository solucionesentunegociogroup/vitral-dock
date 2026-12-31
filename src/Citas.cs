using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace DockPropio
{
    sealed class Cita { public DateTime Cuando, Avisa; public bool Todo; public string Texto; } // Avisa: cuando toca recordarla; DateTime.MaxValue si ya se dijo.

    // Citas del calendario. Se guardan en un archivo de texto junto al programa y no salen de este equipo.
    sealed class Citas
    {
        readonly string archivo; public readonly List<Cita> Todas = new List<Cita>(); public Action<Cita> Toca; public Action Cambio = delegate { }; readonly Timer reloj = new Timer();
        public Citas(string dir)
        {
            archivo = Path.Combine(dir, "citas.txt"); reloj.Tick += delegate { Mirar(); }; CultureInfo c = CultureInfo.InvariantCulture;
            try { if (File.Exists(archivo)) foreach (string l in File.ReadAllLines(archivo)) { string[] p = l.Split(new[] { '|' }, 4); DateTime a, b; if (p.Length < 4 || !DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm", c, DateTimeStyles.None, out a)) continue; Cita q = new Cita(); q.Cuando = a; q.Todo = p[1] == "1"; q.Avisa = DateTime.TryParseExact(p[2], "yyyy-MM-dd HH:mm", c, DateTimeStyles.None, out b) ? b : DateTime.MaxValue; q.Texto = p[3]; Todas.Add(q); } } catch (IOException) { }
            Ordenar();
        }
        void Ordenar() { Todas.Sort(delegate(Cita a, Cita b) { int q = a.Cuando.Date.CompareTo(b.Cuando.Date); if (q == 0) q = b.Todo.CompareTo(a.Todo); return q != 0 ? q : a.Cuando.CompareTo(b.Cuando); }); }
        void Guardar()
        {
            CultureInfo c = CultureInfo.InvariantCulture; List<string> l = Todas.ConvertAll<string>(delegate(Cita q) { return q.Cuando.ToString("yyyy-MM-dd HH:mm", c) + "|" + (q.Todo ? "1" : "0") + "|" + (q.Avisa == DateTime.MaxValue ? "-" : q.Avisa.ToString("yyyy-MM-dd HH:mm", c)) + "|" + q.Texto.Replace('\r', ' ').Replace('\n', ' '); });
            try { File.WriteAllLines(archivo, l.ToArray(), Encoding.UTF8); } catch (IOException x) { Programa.Avisar("No se pudo guardar la cita", x.Message); }
        }
        public List<Cita> Del(DateTime d) { return Todas.FindAll(delegate(Cita q) { return q.Cuando.Date == d.Date; }); }
        public bool Hay(DateTime d) { return Todas.Exists(delegate(Cita q) { return q.Cuando.Date == d.Date; }); }
        // Entiende «18:30 dentista», «dentista a las 6», «6 pm cena» o solo un texto, que vale para todo el dia. Un numero suelto no es una hora: «3 kilos de naranjas».
        static readonly Regex delante = new Regex(@"^(?:a\s+las?\s+)?(\d{1,2})(?:\s*[:.]\s*(\d{2}))?\s*(am|pm|a\.\s?m\.|p\.\s?m\.|h)?\s*[,-]?\s+(.+)$", RegexOptions.IgnoreCase), detras = new Regex(@"^(.+?)\s+(?:a\s+las?\s+)?(\d{1,2})(?:\s*[:.]\s*(\d{2}))?\s*(am|pm|a\.\s?m\.|p\.\s?m\.|h)?$", RegexOptions.IgnoreCase);
        public static Cita Entender(string s, DateTime dia)
        {
            s = s.Trim(); Cita c = new Cita(); c.Texto = s; c.Todo = true; c.Cuando = dia.Date; foreach (Regex r in new[] { delante, detras })
            {
                Match m = r.Match(s); if (!m.Success) continue; int k = r == delante ? 1 : 2; string que = m.Groups[r == delante ? 4 : 1].Value.Trim(), sol = m.Groups[k + 2].Value.ToLowerInvariant(); bool dicho = m.Groups[k + 1].Success || sol != "" || Regex.IsMatch(s, r == delante ? @"^a\s+las?\s" : @"\sa\s+las?\s+[\d:. ]+\D*$", RegexOptions.IgnoreCase); if (!dicho || que == "") continue;
                int h = int.Parse(m.Groups[k].Value), n = m.Groups[k + 1].Success ? int.Parse(m.Groups[k + 1].Value) : 0; if (h > 23 || n > 59) continue; if (sol.StartsWith("p") && h < 12) h += 12; else if (sol.StartsWith("a") && h == 12) h = 0; else if (sol == "" && !m.Groups[k + 1].Success && h > 0 && h < 8) h += 12; // «a las 6» es por la tarde.
                c.Todo = false; c.Cuando = dia.Date.AddHours(h).AddMinutes(n); c.Texto = que; break;
            }
            c.Texto = Tinte.Mayuscula(c.Texto); return c;
        }
        // Diez minutos antes; las de todo el dia, a las nueve.
        public Cita Anadir(string s, DateTime dia)
        {
            Cita c = Entender(s, dia); DateTime n = DateTime.Now, a = c.Todo ? c.Cuando.Date.AddHours(9) : c.Cuando.AddMinutes(-10); if (a <= n) a = !c.Todo && c.Cuando > n ? c.Cuando : DateTime.MaxValue; c.Avisa = a; Todas.Add(c); Ordenar(); Guardar(); Programar(); Cambio(); return c;
        }
        public void Quitar(Cita c) { Todas.Remove(c); Guardar(); Programar(); Cambio(); }
        public void Posponer(Cita c, double minutos) { c.Avisa = DateTime.Now.AddMinutes(minutos); Guardar(); Programar(); }
        // Como mucho duerme diez minutos: asi tambien acierta tras suspender el equipo.
        public void Programar() { reloj.Stop(); double ms = double.MaxValue; foreach (Cita c in Todas) if (c.Avisa != DateTime.MaxValue) ms = Math.Min(ms, (c.Avisa - DateTime.Now).TotalMilliseconds); if (ms == double.MaxValue) return; reloj.Interval = (int)Math.Max(50, Math.Min(600000, ms + 20)); reloj.Start(); }
        void Mirar()
        {
            DateTime n = DateTime.Now; bool toca = false; foreach (Cita c in Todas.ToArray()) if (c.Avisa <= n) { c.Avisa = DateTime.MaxValue; toca = true; if (c.Cuando.Date >= n.Date && Toca != null) Toca(c); } if (toca) Guardar(); Programar(); // Las de dias pasados ya no se avisan.
        }
        public static string Cuando(Cita c)
        {
            if (c.Todo) return "Hoy, todo el día"; double m = (c.Cuando - DateTime.Now).TotalMinutes; return m > 1.5 ? "Dentro de " + (int)Math.Round(m) + " min, a las " + c.Cuando.ToString("t") : m > -1.5 ? "Ahora, a las " + c.Cuando.ToString("t") : "Era a las " + c.Cuando.ToString("t");
        }
    }

    sealed partial class Dock
    {
        Citas citas; public Citas CitasDe { get { return citas; } }
        void PrepararCitas()
        {
            citas = new Citas(AppDomain.CurrentDomain.BaseDirectory); avisos.Citas = citas; citas.Cambio = delegate { if (HojaAbierta) hoja.Despertar(); };
            citas.Toca = delegate(Cita c) { if (aj.Citas) Recordar(c.Texto, Citas.Cuando(c), delegate(int i) { if (i == 0) citas.Posponer(c, 5); }, "Posponer 5 min", "Descartar"); }; citas.Programar();
            avisos.Apunta = delegate(DateTime d)
            {
                Escribir p = new Escribir(escala, Tinte.Mayuscula(d.ToString(Idioma.Largo)), "18:30 Dentista", "", delegate(string s) { citas.Anadir(s, d); avisos.Vuelve = d; if (ConBarra) PulsaArriba("hora", 0); else AbrirHoja(avisos, reloj); }); p.Tope = 80; Flotar(p);
            };
        }
    }

    static partial class Programa
    {
        // Usa el archivo de citas de su propia copia. No toca las de la persona.
        static void PruebaCitas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe, g = d.GloboDe; Citas c = d.CitasDe; d.AvisosDe.Solo = "Prueba Vitral"; DateTime hoy = DateTime.Today; string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "citas.txt"); Rectangle panel = Rectangle.Empty; Action<Hoja, string> clic = delegate(Hoja q, string id) { q.Cuadro(null); q.Mover(q.Sitio(id)); q.Cuadro(null); q.Pulsar(); q.Levantar(MouseButtons.Left); q.Mover(new Point(-9999, -9999)); }; Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); };
            foreach (string s in new[] { "18:30 dentista", "dentista a las 6", "6 pm cena", "Cena 21:15", "a las 9.30 reunión", "3 kilos de naranjas", "Cumpleaños de Ana", "comprar 2", "10h médico", "12 am brindis", "25:00 rara" }) { Cita q = Citas.Entender(s, hoy); log.AppendLine("«" + s + "» -> " + (q.Todo ? "todo el día" : q.Cuando.ToString("HH:mm")) + ", " + q.Texto); }
            en(5000, delegate { d.PulsaArriba("hora", 0); }); en(900, delegate { panel = h.PanelDe; foto("vacio"); clic(h, "cita-mas"); }); en(800, delegate { log.AppendLine("Más abre la caja: " + (h.Abierta && h.Actual is Escribir)); foreach (char k in "23:59 Prueba de cita") h.Actual.Letra(k); h.Actual.Tecla(Keys.Enter); });
            en(900, delegate { log.AppendLine("Al aceptar vuelve al calendario: " + (h.Abierta && h.Actual == d.AvisosDe) + ", citas de hoy " + c.Del(hoy).Count + ", mismo panel " + (h.PanelDe == panel)); c.Anadir("Todo el día de prueba", hoy); c.Anadir("8:00 Desayuno", hoy); c.Anadir("22:00 Otra más", hoy); c.Anadir("12:00 Comida", hoy.AddDays(1)); });
            en(700, delegate { foto("citas"); log.AppendLine("Con cuatro, mismo panel " + (h.PanelDe == panel) + ", guardadas " + File.ReadAllLines(f).Length); Cita q = c.Del(hoy)[0]; h.Mover(h.Sitio("cita0")); h.Cuadro(null); h.Cuadro(null); foto("equis"); clic(h, "quita0"); log.AppendLine("Quitar la primera: " + c.Del(hoy).Count + ", era la de todo el día " + q.Todo); });
            en(500, delegate { h.Cerrar(); Cita q = c.Todas[0]; q.Cuando = DateTime.Now.AddMinutes(10); c.Posponer(q, 1.0 / 60); }); en(2200, delegate { log.AppendLine("Avisa: " + (g.Abierta ? d.EmergentesDe.Resumen : "no")); g.Cuadro(Path.Combine(dir, "aviso.png")); clic(g, g.Botones("accion")[0]); }); en(800, delegate { log.AppendLine("Posponer: aviso abierto " + g.Abierta + ", vuelve en " + Math.Round((c.Todas[0].Avisa - DateTime.Now).TotalMinutes) + " min"); Citas otra = new Citas(AppDomain.CurrentDomain.BaseDirectory); log.AppendLine("Al volver a abrir: " + otra.Todas.Count + " citas, pendientes de aviso " + otra.Todas.FindAll(delegate(Cita q) { return q.Avisa != DateTime.MaxValue; }).Count); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}
