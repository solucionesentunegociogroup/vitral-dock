using System;
using System.Diagnostics;

namespace DockPropio
{
    // Aspecto del vidrio: el elegido, retocado con los mandos de Ajustes. Todas las ventanas lo piden aqui, asi que cambian a la vez,
    // y al tocar algo se pasa poco a poco de un aspecto a otro. Con los mandos a la mitad queda como de fabrica.
    struct Estilo
    {
        public string Nombre; float[] v;
        public float Curvatura { get { return v[0]; } } public float Borde { get { return v[1]; } } public float Dispersion { get { return v[2]; } } public float Brillo { get { return v[3]; } }
        public float Tinte { get { return v[4]; } } public float Contraste { get { return v[5]; } } public float Etiqueta { get { return v[6]; } } // En el dock.
        public float Panel { get { return v[7]; } } public float Widget { get { return v[8]; } } public float Barra { get { return v[9]; } } public float BarraContraste { get { return v[10]; } }
        public float Dobla { get { return v[11]; } } public float Grosor { get { return v[12]; } } public float Luz { get { return v[13]; } } // Los mandos solos, para las piezas con medidas propias.
        // El dock no lleva texto: su cristal es limpio, casi sin velo ni desenfoque, y dobla mas la imagen en el borde.
        public float DockTinte { get { return v[21]; } } public float DockContraste { get { return v[22]; } } public float DockCurvatura { get { return v[23]; } } public float DockBorde { get { return v[24]; } } public float DockBrillo { get { return v[25]; } } public float DockVelo { get { return v[26]; } } public float DockDesenfoque { get { return v[27] * v[15] + v[16]; } }
        // Un panel con texto pide al menos este desenfoque; el mando se aplica despues.
        public float Desenfoque(double minimo) { return (float)(Math.Max(v[14], minimo) * v[15] + v[16]); }

        struct Base { public string Nombre; public float Curvatura, Borde, Desenfoque, Dispersion, Brillo, Tinte; public Base(string n, float c, float b, float d, float s, float l, float t) { Nombre = n; Curvatura = c; Borde = b; Desenfoque = d; Dispersion = s; Brillo = l; Tinte = t; } }
        static readonly Base[] bases = {
            new Base("Líquido", 40, 22, 3, .05f, .8f, .04f), new Base("Esmerilado", 24, 16, 14, .02f, .5f, .14f),
            new Base("Prisma", 58, 26, 1, .15f, 1.1f, 0), new Base("Ahumado", 30, 20, 9, .03f, .6f, -.42f) };
        public static readonly string[] Todos = { "Cristal", "Líquido", "Esmerilado", "Prisma", "Ahumado" };
        // Colores para tenir el vidrio.
        public sealed class Color { public string Id, Nombre; public float[] Rgb; public Color(string id, string n, float r, float g, float b) { Id = id; Nombre = n; Rgb = new[] { r, g, b }; } }
        public static readonly Color[] Colores = { new Color("", "Ninguno", .5f, .5f, .5f), new Color("azul", "Azul", .10f, .45f, 1f), new Color("morado", "Morado", .55f, .30f, .95f), new Color("rosa", "Rosa", .98f, .36f, .66f), new Color("rojo", "Rojo", .95f, .25f, .25f), new Color("naranja", "Naranja", 1f, .55f, .15f), new Color("verde", "Verde", .20f, .75f, .40f), new Color("turquesa", "Turquesa", .10f, .75f, .80f) };

        static float Parte(int m, double menor, double mayor) { return (float)(m < 50 ? menor + (1 - menor) * m / 50 : 1 + (mayor - 1) * (m - 50) / 50); }
        const double Medio = .35; // La transparencia de fabrica.
        static float Velo(double tinte, double o, double resto, double baja) { return (float)(o < Medio ? tinte * (resto + (1 - resto) * o / Medio) : Math.Max(-.95, tinte - (o - Medio) * baja)); }
        static Estilo Hacer(string n, Ajustes a)
        {
            double o = a.Opaco / 100.0; bool cristal = n == "Cristal"; Base b = bases[0]; foreach (Base q in bases) if (q.Nombre == n) b = q;
            if (cristal) b = new Base(n, 20, 13, (float)(1.2 + 17 * o), .03f, .85f, (float)-(.03 + .62 * o));
            Estilo e = new Estilo(); e.Nombre = n; float dobla = a.Refraccion / 50f, grosor = Parte(a.Grosor, .4, 1.8), luz = a.Brillo / 50f, ralo = (float)Math.Min(1, .5 + .5 * o / Medio);
            Color c = Colores[0]; foreach (Color q in Colores) if (q.Id == a.Tono) c = q; double l = .2126 * c.Rgb[0] + .7152 * c.Rgb[1] + .0722 * c.Rgb[2], k = .012 * a.Fuerza;
            e.v = new float[] { b.Curvatura * dobla, b.Borde * grosor, a.Arcoiris < 50 ? b.Dispersion * a.Arcoiris / 50f : b.Dispersion + .18f * (a.Arcoiris - 50) / 50f, b.Brillo * luz,
                cristal ? b.Tinte : Velo(b.Tinte, o, 0, .62), cristal ? .42f + .0058f * a.Opaco : ralo, cristal ? .34f + .0045f * a.Opaco : .62f,
                cristal ? b.Tinte * .6f - .30f : Velo(Math.Min(b.Tinte, -.52), o, .35, .6), cristal ? b.Tinte * .6f - .22f : Velo(Math.Min(b.Tinte, -.45), o, .35, .6), cristal ? b.Tinte * .4f : Velo(Math.Min(b.Tinte, -.25), o, .2, .6), cristal ? .6f + .004f * a.Opaco : ralo,
                dobla, grosor, luz, b.Desenfoque, a.Desenfoque < 50 ? .1f + .9f * a.Desenfoque / 50 : 1, a.Desenfoque > 50 ? 12f * (a.Desenfoque - 50) / 50 : 0,
                (float)((c.Rgb[0] - l) * k), (float)((c.Rgb[1] - l) * k), (float)((c.Rgb[2] - l) * k), Parte(a.Grosor, .35, 2.6),
                cristal ? (float)(o < Medio ? .02 * (1 - o / Medio) : -(o - Medio) * 1.0) : Velo(b.Tinte, o, 0, .62), cristal ? (float)(.62 * Math.Max(0, o - .15)) : ralo, b.Curvatura * dobla * (cristal ? 2.1f : 1), b.Borde * grosor * (cristal ? 1.7f : 1), b.Brillo * luz * (cristal ? 1.25f : 1), cristal ? (float)(.012 + .14 * Math.Max(0, o - Medio)) : .10f, cristal ? (float)(.45 + 26 * Math.Max(0, o - Medio)) : b.Desenfoque };
            return e;
        }

        static Estilo viva, meta; static string de; static readonly Stopwatch reloj = Stopwatch.StartNew(); static double antes;
        public static bool Suave = true, Cambiando;
        public static Estilo De(Ajustes a)
        {
            string s = a.Estilo + a.Opaco + "|" + a.Desenfoque + "|" + a.Refraccion + "|" + a.Grosor + "|" + a.Brillo + "|" + a.Arcoiris + "|" + a.Tono + a.Fuerza; double t = reloj.Elapsed.TotalSeconds;
            if (s != de) { bool primera = de == null; de = s; meta = Hacer(a.Estilo, a); if (primera || !Suave) { viva = meta; Cambiando = false; } else if (!Cambiando) { Cambiando = true; antes = t; } }
            if (Cambiando)
            {
                float k = (float)(1 - Math.Exp(-(t - antes) * 13)); antes = t; bool lejos = false; Estilo n = new Estilo(); n.Nombre = meta.Nombre; n.v = new float[meta.v.Length];
                for (int i = 0; i < n.v.Length; i++) { n.v[i] = viva.v[i] + (meta.v[i] - viva.v[i]) * k; if (Math.Abs(meta.v[i] - n.v[i]) > .002 + .002 * Math.Abs(meta.v[i])) lejos = true; }
                viva = lejos ? n : meta; Cambiando = lejos;
            }
            for (int i = 0; i < 3; i++) Grafico.Tenido[i] = viva.v[17 + i]; Grafico.Ancho_ = viva.v[20]; return viva;
        }
    }
}
