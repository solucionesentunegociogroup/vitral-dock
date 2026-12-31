using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DockPropio
{
    // Los textos estan escritos en espanol. En ingles se cambian al dibujarlos, con la lista de ingles.txt; lo que no este en ella sale tal cual.
    static class Idioma
    {
        sealed class Molde { public Regex Es; public string En; }
        public static bool Ingles; static readonly CultureInfo Suya = CultureInfo.CurrentCulture; static readonly bool WindowsEs = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" || CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "es";
        static Dictionary<string, string> fijos; static List<Molde> moldes; static readonly Dictionary<string, string> vistos = new Dictionary<string, string>(); public static HashSet<string> Faltan;
        public static string Largo { get { return Ingles ? "dddd, MMMM d" : "dddd, d 'de' MMMM"; } } public static string Medio { get { return Ingles ? "ddd MMM d" : "ddd d MMM"; } } public static string Corto { get { return Ingles ? "MMM d" : "d MMM"; } }
        public static void Poner(string id)
        {
            Ingles = id == "en" || id == "auto" && !WindowsEs; CultureInfo c = Suya;
            // El reloj sigue con el formato de hora y el primer dia de la semana de la persona; solo cambian los nombres.
            string dos = Ingles ? "en" : "es"; if (Suya.TwoLetterISOLanguageName != dos) { c = (CultureInfo)new CultureInfo(Ingles ? "en-US" : "es-ES").Clone(); c.DateTimeFormat.ShortTimePattern = Suya.DateTimeFormat.ShortTimePattern; c.DateTimeFormat.AMDesignator = Suya.DateTimeFormat.AMDesignator; c.DateTimeFormat.PMDesignator = Suya.DateTimeFormat.PMDesignator; c.DateTimeFormat.FirstDayOfWeek = Suya.DateTimeFormat.FirstDayOfWeek; }
            Thread.CurrentThread.CurrentCulture = c;
        }
        static void Leer()
        {
            fijos = new Dictionary<string, string>(); moldes = new List<Molde>(); using (StreamReader r = new StreamReader(typeof(Idioma).Assembly.GetManifestResourceStream("ingles.txt"), Encoding.UTF8)) for (string l; (l = r.ReadLine()) != null; )
            {
                int i = l.IndexOf('|'); if (i < 0) continue; string es = l.Substring(0, i), en = l.Substring(i + 1); if (es.IndexOf("{0}") < 0) { fijos[es] = en; continue; }
                Molde m = new Molde(); m.En = en; m.Es = new Regex("^" + Regex.Replace(Regex.Escape(es), @"\\\{\d}", "(.+?)") + "$", RegexOptions.CultureInvariant); moldes.Add(m);
            }
            moldes.Sort(delegate(Molde a, Molde b) { return b.Es.ToString().Length.CompareTo(a.Es.ToString().Length); }); // Primero los mas largos, que son los mas precisos.
        }
        public static string De(string s)
        {
            if (!Ingles || s == null || s.Length < 2) return s; lock (vistos)
            {
                if (fijos == null) Leer(); string r; if (fijos.TryGetValue(s, out r) || vistos.TryGetValue(s, out r)) return r; r = s; bool dio = false;
                if (s.Length < 160) foreach (Molde m in moldes) { Match q = m.Es.Match(s); if (!q.Success) continue; r = Regex.Replace(m.En, @"\{(\d)}", delegate(Match n) { return q.Groups[int.Parse(n.Groups[1].Value) + 1].Value; }); dio = true; break; }
                if (!dio && Faltan != null) Faltan.Add(s); if (vistos.Count > 800) vistos.Clear(); vistos[s] = r; return r;
            }
        }
    }

    sealed partial class Dock
    {
        public void PonerIdioma(string id) { aj.Idioma = id; aj.Guardar(); Idioma.Poner(id); textoDe = null; foreach (Cifra c in cifras.Values) Grafico.Soltar(ref c.T); cifras.Clear(); Hora(); Tenir(); foreach (Widget w in widgets) w.Despertar(); }
    }

    static partial class Programa
    {
        // Pasea por los paneles en ingles y apunta lo que se dibujo sin traducir. El archivo puede llevar nombres de la persona: se mira por partes y se borra.
        static void PruebaIngles(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; Action<string> clic = delegate(string id) { h.Cuadro(null); h.Mover(h.Sitio(id)); h.Pulsar(); h.Levantar(System.Windows.Forms.MouseButtons.Left); h.Mover(new System.Drawing.Point(-9999, -9999)); };
            en(4500, delegate { d.AbrirAjustes(); d.PreferenciasDe.Ir("idioma"); }); en(800, delegate { h.Cuadro(null); d.PreferenciasDe.Rueda(-9999); }); en(500, delegate { clic("idioma-en"); Idioma.Faltan = new HashSet<string>(); }); en(500, delegate { h.Cuadro(Path.Combine(dir, "general.png")); log.AppendLine("Inglés puesto y guardado: " + (Idioma.Ingles && new Ajustes(AppDomain.CurrentDomain.BaseDirectory).Idioma == "en") + ", " + DateTime.Today.ToString(Idioma.Largo)); });
            foreach (string s in new[] { "aspecto", "dock", "superior", "escritorio", "fondo", "avisos", "ventanas", "teclado", "noche" }) { string q = s; en(100, delegate { clic("sec-" + q); }); en(450, delegate { h.Cuadro(Path.Combine(dir, "a-" + q + ".png")); d.PreferenciasDe.Rueda(-9999); }); en(350, delegate { h.Cuadro(null); }); }
            en(100, delegate { h.Cerrar(); }); en(700, delegate { d.AbrirBienvenida(); }); for (int i = 0; i < 4; i++) { int n = i; en(650, delegate { h.Cuadro(Path.Combine(dir, "b" + n + ".png")); clic("b-sigue"); }); }
            foreach (string s in new[] { "Inicio", "Buscar" }) { string q = s; en(600, delegate { d.Pulsa(q); }); en(900, delegate { h.Cuadro(Path.Combine(dir, q + ".png")); h.Cerrar(); }); }
            foreach (string s in new[] { "control", "hora" }) { string q = s; en(600, delegate { d.PulsaArriba(q, 0); }); en(900, delegate { h.Cuadro(Path.Combine(dir, q + ".png")); h.Cerrar(); }); }
            foreach (string s in new[] { "logo", "archivo", "edicion", "ver", "ir", "ventana" }) { string q = s; en(500, delegate { d.PulsaArriba(q, 0); }); en(600, delegate { h.Cuadro(q == "logo" || q == "ventana" ? Path.Combine(dir, q + ".png") : null); h.Cerrar(); }); }
            en(700, delegate { File.WriteAllLines(Path.Combine(dir, "faltan.txt"), new List<string>(Idioma.Faltan).ToArray(), Encoding.UTF8); d.PonerIdioma("es"); log.AppendLine("De vuelta: " + !Idioma.Ingles + ", " + DateTime.Today.ToString(Idioma.Largo)); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}