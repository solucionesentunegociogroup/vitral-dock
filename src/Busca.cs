using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // Cuentas sencillas: + - * / ^ % y parentesis.
    sealed class Cuenta
    {
        string s; int i;
        public static bool Hacer(string t, out double r)
        {
            r = 0; t = t.Replace(" ", "").Replace('×', '*').Replace('÷', '/').Replace(',', '.'); if (t.Length < 3 || t.IndexOfAny("+-*/^%".ToCharArray(), 1) < 0) return false;
            foreach (char c in t) if ("0123456789.+-*/^%()".IndexOf(c) < 0) return false;
            Cuenta q = new Cuenta(); q.s = t; try { r = q.Suma(); } catch (FormatException) { return false; } return q.i == t.Length && !double.IsNaN(r) && !double.IsInfinity(r);
        }
        bool Es(char c) { if (i < s.Length && s[i] == c) { i++; return true; } return false; }
        double Suma() { double a = Por(); while (true) { if (Es('+')) a += Por(); else if (Es('-')) a -= Por(); else return a; } }
        double Por() { double a = Signo(); while (true) { if (Es('*')) a *= Signo(); else if (Es('/')) a /= Signo(); else return a; } }
        double Signo() { if (Es('-')) return -Signo(); if (Es('+')) return Signo(); double a = Valor(); while (Es('%')) a /= 100; return Es('^') ? Math.Pow(a, Signo()) : a; }
        double Valor()
        {
            if (Es('(')) { double a = Suma(); if (!Es(')')) throw new FormatException(); return a; }
            int j = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++; return double.Parse(s.Substring(j, i - j), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }
    }

    // Busqueda rapida: aplicaciones, ventanas, archivos, cuentas y la web.
    sealed class Busca : Contenido
    {
        sealed class Fila { public string T, Que, Simbolo; public Textura Icono; public Action Abrir, Otra; }
        readonly double e; readonly Grafico g; readonly Control hilo; readonly MenuApps apps; readonly Func<List<IntPtr>> ventanas; readonly Func<IntPtr, Textura> iconoDe;
        readonly Dictionary<string, Textura> tipos = new Dictionary<string, Textura>(); List<Fila> filas = new List<Fila>(), archivos = new List<Fila>(); string texto = ""; int sel, hueco; volatile int vez; // hueco: filas para las que hay sitio.
        public string Fallo = ""; public int Ms; public int Archivos { get { return archivos.Count; } } public int Filas { get { return filas.Count; } } public string Primera { get { return filas.Count == 0 ? "" : filas[0].Que + ": " + filas[0].T; } }
        public Busca(Grafico g, double escala, Control hilo, MenuApps apps, Func<List<IntPtr>> ventanas, Func<IntPtr, Textura> iconoDe) { this.g = g; e = escala; this.hilo = hilo; this.apps = apps; this.ventanas = ventanas; this.iconoDe = iconoDe; }
        public override double Ancho { get { return 640 * e; } }
        public override double Alto { get { return (60 + (hueco == 0 ? 0 : 14 + hueco * 44)) * e; } }
        public override double Esquina { get { return 28; } }
        public override bool Continuo { get { return true; } }
        public override void AlAbrir() { texto = ""; vez++; archivos.Clear(); filas.Clear(); sel = hueco = 0; apps.Cargar(); }
        public override void AlCerrar() { vez++; }
        public override void Letra(char c)
        {
            if (c == 8) { if (texto == "") return; texto = texto.Substring(0, texto.Length - 1); } else if (c == 22) { try { texto += Clipboard.GetText().Replace("\r", "").Replace('\n', ' '); } catch (System.Runtime.InteropServices.ExternalException) { } if (texto.Length > 200) texto = texto.Substring(0, 200); } else if (c < 32 || c == 127 || texto.Length >= 200) return; else texto += c;
            // Mientras se buscan los archivos el panel no encoge: antes bajaba y volvia a crecer con cada letra.
            sel = 0; archivos.Clear(); Armar(); if (!Archivar()) hueco = filas.Count;
        }
        public override void Tecla(Keys k)
        {
            if (filas.Count == 0) return;
            if (k == Keys.Down || k == Keys.Tab) sel = (sel + 1) % filas.Count; else if (k == Keys.Up || k == (Keys.Tab | Keys.Shift)) sel = (sel + filas.Count - 1) % filas.Count;
            else if (k == Keys.Enter) Elegir(filas[sel], false); else if (k == (Keys.Enter | Keys.Control)) Elegir(filas[sel], true);
        }
        void Elegir(Fila f, bool otra)
        {
            H.Cerrar(); try { if (otra && f.Otra != null) f.Otra(); else f.Abrir(); }
            catch (Exception x) { Programa.Avisar("No se pudo abrir " + f.T, x.Message); }
        }
        static Fila Nueva(string t, string que, string simbolo, Textura icono, Action abrir) { Fila f = new Fila(); f.T = t; f.Que = que; f.Simbolo = simbolo; f.Icono = icono; f.Abrir = abrir; return f; }
        void Armar()
        {
            List<Fila> l = new List<Fila>(); string q = texto.Trim();
            if (q != "")
            {
                double r; if (Cuenta.Hacer(q, out r)) { string s = Math.Round(r, 10).ToString("0.##########"); l.Add(Nueva(s, "Intro para copiar", "\uE8EF", new Textura(), delegate { Clipboard.SetText(s); })); }
                foreach (Programita x in apps.Encontrar(q, 4)) { Programita p = x; l.Add(Nueva(p.Nombre, "Aplicación", "\uE8FC", p.Icono, delegate { apps.Lanzar(p); })); }
                string k = MenuApps.Llano(q); int n = 0; foreach (IntPtr x in ventanas()) { IntPtr h = x; string t = Win.Titulo(h); if (n == 3) break; if (MenuApps.Llano(t).IndexOf(k, StringComparison.Ordinal) < 0) continue; n++; l.Add(Nueva(t, "Ventana abierta", "\uE737", iconoDe(h), delegate { Win.Activar(h); })); }
                l.AddRange(archivos); string corto = q.Length > 46 ? q.Substring(0, 44).TrimEnd() + "…" : q; l.Add(Nueva("Buscar «" + corto + "» en la web", "Google", "\uE774", new Textura(), delegate { Process.Start("https://www.google.com/search?q=" + Uri.EscapeDataString(q)); }));
            }
            filas = l; hueco = l.Count == 0 ? 0 : Math.Max(hueco, l.Count); sel = Math.Max(0, Math.Min(sel, l.Count - 1)); if (H != null) H.Despertar();
        }
        // Pregunta al indice de Windows en otro hilo; si se sigue escribiendo, la respuesta vieja se descarta.
        bool Archivar()
        {
            int yo = ++vez; StringBuilder c = new StringBuilder(), limpio = new StringBuilder(); foreach (char q in texto) limpio.Append(char.IsLetterOrDigit(q) ? q : ' ');
            foreach (string p in limpio.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) c.Append(" AND CONTAINS(System.FileName,'\"" + p + "*\"')");
            if (c.Length == 0 || limpio.ToString().Trim().Length < 2) return false;
            HashSet<string> tengo = new HashSet<string>(tipos.Keys);
            Thread t = new Thread(delegate()
            {
                Thread.Sleep(140); if (yo != vez) return; Stopwatch r = Stopwatch.StartNew(); List<string> l = new List<string>(); Dictionary<string, Bitmap> nuevos = new Dictionary<string, Bitmap>(); string mal = "";
                try
                {
                    using (OleDbConnection o = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';"))
                    {
                        o.Open(); using (OleDbCommand m = new OleDbCommand("SELECT TOP 5 System.ItemPathDisplay FROM SystemIndex WHERE SCOPE='file:' AND System.FileExtension<>'.lnk'" + c + " ORDER BY System.DateModified DESC", o)) using (OleDbDataReader d = m.ExecuteReader()) while (d.Read()) { string s = d[0] as string; if (!string.IsNullOrEmpty(s)) l.Add(s); }
                    }
                    foreach (string f in l) { string k = Tipo(f); if (!tengo.Contains(k) && !nuevos.ContainsKey(k)) nuevos[k] = Win.Icono(f); }
                }
                catch (Exception x) { mal = x.Message; }
                try
                {
                    hilo.BeginInvoke((Action)delegate
                    {
                        foreach (KeyValuePair<string, Bitmap> b in nuevos) if (b.Value != null) { if (!tipos.ContainsKey(b.Key)) tipos[b.Key] = g.DesdeImagen(b.Value); b.Value.Dispose(); }
                        if (yo != vez) return; Fallo = mal; Ms = (int)r.ElapsedMilliseconds; archivos = new List<Fila>();
                        foreach (string x in l) { string f = x; Textura ic; tipos.TryGetValue(Tipo(f), out ic); Fila q = Nueva(Path.GetFileName(f), Path.GetFileName(Path.GetDirectoryName(f) ?? ""), "\uE8A5", ic, delegate { Process.Start(f); }); q.Otra = delegate { Process.Start("explorer.exe", "/select,\"" + f + "\""); }; archivos.Add(q); }
                        Armar(); hueco = filas.Count;
                    });
                }
                catch (InvalidOperationException) { }
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start(); return true;
        }
        static string Tipo(string f) { string x = Path.GetExtension(f).ToLowerInvariant(); return x == ".exe" || x == ".ico" ? f : x; }
        public override void Pintar(double x, double y, double op)
        {
            double W = Ancho, cy = y + 30 * e; H.Simbolo("\uE721", 20, x + 35 * e, cy, .85 * op); double tx = x + 58 * e; // El icono y el texto, en la misma columna que los resultados.
            double tw = texto == "" ? 0 : H.Texto(H.Cola(texto, 20, W - 86 * e), 20, W - 82 * e, tx - 2 * e, cy - e, 0, op); if (texto == "") H.Texto("Aplicaciones, ventanas, archivos o un cálculo", 20, W - 86 * e, tx + 4 * e, cy - e, 0, .45 * op);
            H.Fondo(tx + tw, cy - 12 * e, 2 * e, 24 * e, 1.01, .9 * op, null); if (filas.Count == 0) return;
            H.G.Recortar(new Rectangle((int)x, (int)y, (int)W, (int)H.AltoAhora)); H.Fondo(x + 20 * e, y + 60 * e, W - 40 * e, Math.Max(1, e), 1.01, .16 * op, null);
            for (int i = 0; i < filas.Count; i++)
            {
                Fila f = filas[i]; double fy = y + (67 + i * 44) * e, a = 42 * e, k = 26 * e; int n = i;
                if (i == sel) H.Fondo(x + 10 * e, fy, W - 20 * e, a, 18 * e, .20 * op, null);
                Zona z = H.Boton("fila" + i, x + 10 * e, fy, W - 20 * e, a, 18 * e, 0, op, delegate { sel = n; Elegir(f, false); }); if (f.Otra != null) z.Derecho = delegate { Elegir(f, true); };
                if (f.Icono.Ver != IntPtr.Zero) H.G.Pieza(f.Icono, x + 22 * e, fy + a / 2 - k / 2, k, k, 0, op, 1); else H.Simbolo(f.Simbolo, 17, x + 22 * e + k / 2, fy + a / 2, .85 * op);
                double qw = f.Que == "" ? 0 : H.Texto(f.Que, 11.5, 170 * e, x + W - 24 * e, fy + a / 2, 1, .6 * op) + 20 * e; H.Texto(f.T, 14, W - 82 * e - qw, x + 58 * e, fy + a / 2, 0, op);
            }
            H.G.Recortar(Rectangle.Empty);
        }
    }
}