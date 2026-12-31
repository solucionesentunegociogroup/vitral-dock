using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Lo que hay conectado sin cable, con su nombre y su bateria. Se abre desde el centro de control.
    sealed class Conectados : Contenido
    {
        readonly double e; readonly Centro centro; readonly Action mirar; readonly System.Windows.Forms.Timer cada = new System.Windows.Forms.Timer(); readonly Muelle baja = new Muelle(0, 260, 33), llena = new Muelle(0, 60, 14); int vistos; const double Fila = 158; const int Caben = 3; // Tarjetas de dos en dos.
        public Conectados(double escala, Centro centro, Action mirar) { e = escala; this.centro = centro; this.mirar = mirar; cada.Interval = 5000; cada.Tick += delegate { if (H == null || !H.Abierta || H.Actual != this) cada.Stop(); else mirar(); }; }
        public List<Aparato> Lista
        {
            get
            {
                List<Aparato> l = centro.Aparatos == null ? new List<Aparato>() : centro.Aparatos.FindAll(delegate(Aparato a) { return a.Unido; });
                l.Sort(delegate(Aparato a, Aparato b) { int c = (b.Nivel >= 0).CompareTo(a.Nivel >= 0); return c != 0 ? c : string.Compare(a.Nombre, b.Nombre, StringComparison.CurrentCultureIgnoreCase); }); return l;
            }
        }
        // Abierto solo puede crecer: si uno se apaga, lo demas no salta.
        int Vistos { get { vistos = Math.Max(vistos, Math.Max(1, Math.Min(Caben, Filas))); return vistos; } }
        int Filas { get { return (Lista.Count + 1) / 2; } }
        public override double Ancho { get { return 372 * e; } }
        public override double Alto { get { return (52 + Vistos * Fila + 44 + 14) * e; } }
        public override void AlAbrir() { vistos = 0; baja.Fijar(0); llena.Fijar(0); llena.Meta = 1; mirar(); cada.Start(); }
        public override bool Paso(double dt) { return baja.Paso(dt) | llena.Paso(dt); }
        public override void Rueda(int d) { baja.Meta = Math.Max(0, Math.Min(Math.Max(0, Filas - vistos) * Fila * e, baja.Meta - d * .6 * e)); }
        public override void Tecla(Keys k) { if (k == Keys.Back || k == Keys.Left) H.Cambiar(centro); }
        public static string Dibujo(Aparato a)
        {
            string n = a.Nombre.ToLowerInvariant(); if (a.Signo != "") return a.Signo; if (a.Suena) return "\uE7F6"; if (n.Contains("mouse") || n.Contains("rat\u00f3n")) return "\uE962"; if (n.Contains("keyboard") || n.Contains("teclado")) return "\uE765";
            if (n.Contains("controller") || n.Contains("gamepad") || n.Contains("mando")) return "\uE7FC"; if (n.Contains("phone") || n.Contains("galaxy") || n.Contains("pixel")) return "\uE8EA"; return "\uE702";
        }
        static readonly float[] Rojo = { 1f, .33f, .28f }, Naranja = { 1f, .62f, .16f };
        // El aro se llena segun la bateria, con el dibujo del aparato dentro.
        void Tarjeta(Aparato q, double x, double y, double w, double op)
        {
            double cx = x + w / 2, cy = y + 47 * e, r = 33 * e, v = Math.Max(0, Math.Min(1, llena.X)), a = (Fila - 10) * e; H.Fondo(x, y, w, a, 24 * e, .11 * op, null); H.Anillo(cx, cy, r, 6 * e, 1, .22 * op, null);
            if (q.Nivel > 0) H.Anillo(cx, cy, r, 6 * e, Math.Max(.02, q.Nivel / 100.0 * v), op, q.Cargando || q.Nivel > 30 ? Tinte.Verde : q.Nivel > 15 ? Naranja : Rojo); H.Simbolo(Dibujo(q), 22, cx, cy, op);
            double cabe = w - 20 * e; if (q.Nivel >= 0) { H.Texto((int)Math.Round(q.Nivel * v) + " %", 17, cabe, cx, y + 95 * e, .5, op, DockPropio.Letra.Negra); if (q.Cargando) H.Simbolo("\uE945", 12, cx - 32 * e, y + 95 * e, op); } else H.Texto("Sin dato", 14, cabe, cx, y + 95 * e, .5, .86 * op, DockPropio.Letra.Negra);
            H.Texto(q.Nombre, 12.5, cabe, cx, y + 115 * e, .5, op); H.Texto(q.Cargando ? "Cargando" : q.Nota != "" && q.Nivel < 0 ? q.Nota : q.Usb ? "Inalámbrico por USB" : "Bluetooth", 11.5, cabe, cx, y + 132 * e, .5, .8 * op);
        }
        public static void Pila(Pincel H, double e, int nivel, bool carga, double der, double cy, double op)
        {
            double w = 25 * e, h = 12.5 * e, x = der - w, m = 2 * e; H.Fondo(x, cy - h / 2, w, h, 4 * e, .30 * op, null); H.Fondo(der + 1.2 * e, cy - 2.2 * e, 2 * e, 4.4 * e, 1.01, .30 * op, null);
            H.Fondo(x + m, cy - h / 2 + m, Math.Max(3 * e, (w - 2 * m) * nivel / 100.0), h - 2 * m, 2.4 * e, op, nivel <= 15 && !carga ? Rojo : Tinte.Verde); if (carga) H.Simbolo("\uE945", 10, x - 9 * e, cy, op);
        }
        public override void Pintar(double x, double y, double op)
        {
            double W = Ancho - 32 * e, b = 30 * e, a = Fila * e, media = (W - 10 * e) / 2; x += 16 * e; H.Boton("volver", x, y + 12 * e, b, b, b / 2, .10, op, delegate { H.Cambiar(centro); }); H.Simbolo("\uE76B", 11, x + b / 2, y + 27 * e, op); H.Texto("Baterías", 15, 270 * e, x + 42 * e, y + 27 * e, 0, op); y += 52 * e;
            List<Aparato> l = Lista; double alto = Vistos * a; if (l.Count == 0) { H.Fondo(x, y, W, a - 10 * e, 24 * e, .11 * op, null); H.Texto("Nada conectado sin cable", 13, W, x + W / 2, y + a / 2 - 5 * e, .5, .8 * op); }
            H.G.Recortar(new Rectangle((int)x, (int)y, (int)W, (int)alto)); double fy = y - baja.X;
            for (int i = 0; i < l.Count; i++) { bool sola = i == l.Count - 1 && i % 2 == 0; double ty = fy + i / 2 * a; if (ty + a > y && ty < y + alto) Tarjeta(l[i], x + (i % 2) * (media + 10 * e), ty, sola ? W : media, op); }
            H.G.Recortar(Rectangle.Empty); y += alto; H.Boton("mas-bluetooth", x, y, W, 40 * e, 16 * e, .10, op, delegate { H.Cerrar(); Process.Start("ms-settings:bluetooth"); }); H.Texto("Opciones de Bluetooth…", 13, W, x + W / 2, y + 20 * e, .5, op);
        }
    }

    static partial class Programa
    {
        // Los aparatos y las entradas de la prueba son inventados; de los de verdad solo se apunta cuantos hay.
        static void PruebaConectados(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            Hoja h = d.HojaDe; Mezclador z = d.MezcladorDe; string pedido = ""; Action<string> clic = delegate(string id) { h.Cuadro(null); h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); h.Mover(new Point(-9999, -9999)); }; Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); };
            en(5500, delegate { List<Aparato> l = d.AparatosDe ?? new List<Aparato>(); foreach (Aparato a in l) if (a.Usb) log.AppendLine("De verdad: " + a.Nombre + ", " + (a.Nivel < 0 ? "sin dato" : a.Nivel + " %") + (a.Cargando ? ", cargando" : "") + (a.Nota != "" ? ", " + a.Nota : "")); Func<string, string> kr = delegate(string t) { string[] p = t.Split(' '); byte[] b = new byte[40]; for (int i = 0; i < p.Length; i++) b[i + 3] = Convert.ToByte(p[i], 16); Aparato a = new Aparato(); return Razer.Kraken.Entender(b, 40, a) ? a.Nivel + (a.Cargando ? "+" : "") : "no"; }; string s1 = kr("04 0e 1c 01 f3 ff 00 02 20 24 01 0e b6 1e"), s2 = kr("04 0e 1c 01 f3 ff 00 02 20 24 05 0f 28 14"), s3 = kr("04 0e 1c 01 f3 ff 00 02 21 27 01 00"); log.AppendLine((s1 == "30" && s2 == "20+" && s3 == "no" ? "Bien" : "MAL") + ", respuestas del Kraken: " + s1 + " " + s2 + " " + s3); log.AppendLine("Conectados " + l.FindAll(delegate(Aparato a) { return a.Unido; }).Count); Stopwatch r = Stopwatch.StartNew(); List<Salida> en_ = Mezcla.Salidas(1); log.AppendLine("Entradas de verdad " + en_.Count + ", puesta la " + en_.FindIndex(delegate(Salida q) { return q.Puesta; }) + ", con aparato " + en_.FindAll(delegate(Salida q) { return q.Aparato != ""; }).Count + ", tarda " + r.ElapsedMilliseconds + " ms"); d.PulsaArriba("control", 0); });
            en(900, delegate { d.SinMirar = true; d.Oidos(new List<Aparato> { new Aparato { Nombre = "Razer Viper Ultimate", Nivel = 88, Unido = true, Usb = true, Signo = "\uE962" }, new Aparato { Nombre = "Razer Kraken V3 Pro", Unido = true, Usb = true, Signo = "\uE7F6", Nota = "Quizá la usa SignalRGB" }, new Aparato { Nombre = "Auriculares de prueba", Nivel = 12, Unido = true, Suena = true }, new Aparato { Nombre = "Teclado de prueba", Nivel = 47, Unido = true, Cargando = true }, new Aparato { Nombre = "Apagado", Nivel = 50 } }); }); en(500, delegate { foto("centro"); clic("aparatos"); });
            en(900, delegate { foto("conectados"); Conectados c = h.Actual as Conectados; log.AppendLine((c != null && c.Lista.Count == 4 ? "Bien" : "MAL") + ", abre desde su botón y solo salen los conectados"); clic("volver"); }); en(700, delegate { log.AppendLine((h.Actual == d.CentroDe_ ? "Bien" : "MAL") + ", vuelve al centro"); clic("sonido-mas"); });
            en(800, delegate { z.Fingido = true; z.Entradas = new List<Salida> { new Salida { Id = "m1", Nombre = "Micrófono (Razer Kraken V3 Pro)", Puesta = true }, new Salida { Id = "m2", Nombre = "Micrófono (Cámara de prueba)" } }; List<Salida> s = new List<Salida> { new Salida { Id = "a", Nombre = "Altavoces (Razer Kraken V3 Pro)", Puesta = true }, new Salida { Id = "b", Nombre = "Auriculares (Auriculares de prueba)" }, new Salida { Id = "c", Nombre = "Monitor de prueba (NVIDIA High Definition Audio)" } }; foreach (Salida q in s) q.Partir(); foreach (Salida q in z.Entradas) q.Partir(); z.Elegir = delegate(string id) { pedido += "salida " + id + "; "; }; z.ElegirEntrada = delegate(string id) { pedido += "entrada " + id + "; "; foreach (Salida q in z.Entradas) q.Puesta = q.Id == id; }; z.Poner = delegate { }; z.Llega(s, new List<Voz> { new Voz { Exe = "sistema", Nombre = "Sonidos del sistema", Nivel = 30 } }); });
            en(900, delegate { foto("sonido"); clic("entrada1"); }); en(500, delegate { foto("sonido2"); log.AppendLine((pedido == "entrada m2; " ? "Bien" : "MAL") + ", elegir otro micrófono: " + pedido); h.Cerrar(); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}
