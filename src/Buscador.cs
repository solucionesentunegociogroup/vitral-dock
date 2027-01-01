using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    static partial class Programa
    {
        // Textos, faltas de escritura y espacio en el buscador y en el panel de aplicaciones. No busca archivos ni abre la web.
        static void PruebaBuscador(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; Busca b = d.BuscaDe; MenuApps m = d.MenuDe; Action<string, bool> dice = delegate(string n, bool ok) { log.AppendLine((ok ? "Bien, " : "MAL, ") + n); }; Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); };
            Action<string> pon = delegate(string q) { for (int i = 0; i < 210; i++) b.Letra('\b'); foreach (char c in q) b.Letra(c); };
            en(5000, delegate { d.AbrirBuscar(); }); en(900, delegate { foto("vacio"); pon("mapa d"); }); en(700, delegate { foto("uno"); pon("12*(3+4,5)"); }); en(600, delegate { foto("calculo"); dice("el cálculo: " + b.Primera, b.Primera.EndsWith("90")); pon("zq esto es una frase larguísima para ver qué pasa cuando lo que se escribe ya no cabe en el buscador y sigue hasta aquí"); });
            en(700, delegate { foto("largo"); string l = "esto es una frase larguísima para ver qué pasa cuando lo que se escribe no cabe FIN", c = h.Cola(l, 20, 300); dice("lo largo enseña el final: " + c, c.StartsWith("…") && c.EndsWith("FIN") && h.Medida(c, 20, 9999) <= 300); dice("lo corto no cambia", h.Cola("hola", 20, 300) == "hola"); });
            foreach (string[] q in new[] { new[] { "calcualdora", "Calculadora" }, new[] { "claculadora", "Calculadora" }, new[] { "maap", "Mapa de caracteres" }, new[] { "configuracion", "Configuración" }, new[] { "configurasion", "Configuración" }, new[] { "blok de notas", "Bloc de notas" }, new[] { "zzqqxx", "" } })
            { string[] s = q; en(120, delegate { List<Programita> l = m.Encontrar(s[0], 4); dice("<" + s[0] + "> da <" + (l.Count == 0 ? "" : l[0].Nombre) + ">", s[1] == "" ? l.Count == 0 : l.Exists(delegate(Programita p) { return p.Nombre == s[1]; })); }); }
            en(300, delegate { h.Cerrar(); }); en(700, delegate { d.Pulsa("Inicio"); }); en(1200, delegate { foto("panel"); foreach (char c in "de") m.Letra(c); }); en(700, delegate { foto("panel-busca"); for (int i = 0; i < 3; i++) m.Letra('\b'); foreach (char c in "una aplicación con un nombre larguísimo que no cabe") m.Letra(c); }); en(700, delegate { foto("panel-largo"); for (int i = 0; i < 60; i++) m.Letra('\b'); m.Tecla(Keys.Down); m.Tecla(Keys.Down); m.Tecla(Keys.Down); }); en(700, delegate { foto("panel-flechas"); h.Cerrar(); });
            en(700, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}