using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace DockPropio
{
    // Lo que suena ahora segun Windows (Spotify, navegador, reproductores...). Es a la vez los datos y el panel grande.
    sealed class Musica : Contenido
    {
        readonly double e; readonly Grafico g; readonly Control hilo; readonly Action cambio; readonly Timer pulso = new Timer();
        GlobalSystemMediaTransportControlsSessionManager gestor; GlobalSystemMediaTransportControlsSession sesion; int vez; double buscar = -1; bool larga;
        TimeSpan posicion, fin; DateTimeOffset leida;
        public Func<bool> ConLetra = delegate { return false; }; public List<Verso> Versos; public string LetraDe = ""; bool letra, fallaLetra; readonly Timer luego = new Timer(); readonly Muelle verso = new Muelle(0, 90, 19); const double AltoLetra = 164; public string Titulo = "", Artista = "", Fallo = ""; public bool Sonando; public Textura Caratula; public float[] Tono; public double Total { get { return fin.TotalSeconds; } }
        public bool Hay { get { return (sesion != null || fingida) && Titulo != ""; } } bool fingida; public void Fingir(string t, string a, double dura, double va) { vez++; sesion = null; fingida = true; Titulo = t; Artista = a; Sonando = true; fin = TimeSpan.FromSeconds(dura); posicion = TimeSpan.FromSeconds(va); leida = DateTimeOffset.UtcNow; Avisar(); }
        public Musica(Grafico g, double escala, Control hilo, Action cambio) { this.g = g; e = escala; this.hilo = hilo; this.cambio = cambio; pulso.Interval = 500; pulso.Tick += delegate { Pulso(); }; luego.Interval = 900; luego.Tick += delegate { luego.Stop(); BuscarLetra(); }; Iniciar(); }
        void En(Action a) { try { hilo.BeginInvoke(a); } catch (InvalidOperationException) { } }
        async void Iniciar()
        {
            try { gestor = await Centro.Tarea(GlobalSystemMediaTransportControlsSessionManager.RequestAsync()); gestor.CurrentSessionChanged += delegate { En(Sesion); }; Sesion(); }
            catch (Exception x) { Fallo = x.Message; }
        }
        void Sesion()
        {
            if (fingida) return; GlobalSystemMediaTransportControlsSession s = gestor.GetCurrentSession(); sesion = s; vez++;
            if (s == null) { Titulo = Artista = ""; Sonando = false; Grafico.Soltar(ref Caratula); Avisar(); return; }
            s.MediaPropertiesChanged += delegate { En(delegate { if (sesion == s) Leer(); }); };
            s.PlaybackInfoChanged += delegate { En(delegate { if (sesion == s) Estado(); }); };
            s.TimelinePropertiesChanged += delegate { En(delegate { if (sesion == s) Tiempo(); }); };
            Leer(); Estado(); Tiempo();
        }
        // La duracion llega un poco despues que el titulo, y al pasar canciones deprisa no hace falta buscarlas todas.
        public void BuscarLetra()
        {
            string de = Titulo + "|" + Artista; if (de == LetraDe) return; if (!ConLetra() || !Hay || Artista == "") { Versos = null; LetraDe = ""; return; }
            LetraDe = de; Versos = null; fallaLetra = false; Letrista.Buscar(Titulo, Artista, fin.TotalSeconds, delegate(List<Verso> l) { En(delegate { if (LetraDe != de) return; Versos = l; fallaLetra = l == null; if (l != null) verso.Fijar(Letrista.Cual(l, Segundos)); if (H != null && H.Actual == this) H.Despertar(); }); });
        }
        public void PonerLetra(List<Verso> l) { LetraDe = Titulo + "|" + Artista; Versos = l; verso.Fijar(Letrista.Cual(l, Segundos)); } // Para las pruebas.
        public override bool Paso(double dt) { return verso.Paso(dt); }
        void Ir(double s) { if (sesion == null) return; TimeSpan t = TimeSpan.FromSeconds(s); Ordenar(sesion.TryChangePlaybackPositionAsync(t.Ticks)); posicion = t; leida = DateTimeOffset.UtcNow; }
        // El renglon que suena, entero; los de al lado, apagados. Todos con el mismo tamano: solo se deslizan.
        void PintarLetra(double x, double y, double op)
        {
            double a = 30 * e, W = Ancho - 32 * e, alto = (AltoLetra - 14) * e, medio = y + alto / 2; x += 16 * e; H.Fondo(x, y, W, alto, 20 * e, .09 * op, null);
            if (Versos == null || Versos.Count == 0) { H.Texto(Artista == "" ? "Sin letra: falta saber el artista" : LetraDe == "" || Versos == null && !fallaLetra ? "Buscando la letra…" : fallaLetra ? "No se pudo buscar la letra" : "Sin letra para esta canción", 12.5, W - 20 * e, x + W / 2, medio, .5, .55 * op); return; }
            int va = Letrista.Cual(Versos, Segundos); verso.Meta = va; if (Math.Abs(verso.X - va) > 6) verso.Fijar(va); H.G.Recortar(new Rectangle((int)x, (int)y, (int)W, (int)alto));
            for (int i = Math.Max(0, (int)verso.X - 3); i < Versos.Count && i < verso.X + 4; i++) { double lejos = Math.Abs(i - verso.X), cy = medio + (i - verso.X) * a; if (cy < y + 2 || cy > y + alto - 2) continue; Verso v = Versos[i]; if (cy - a / 2 >= y && cy + a / 2 <= y + alto && fin.TotalSeconds > 0) H.Boton("verso" + i, x + 6 * e, cy - a / 2 + e, W - 12 * e, a - 2 * e, 12 * e, 0, op, delegate { Ir(v.En); }); double tl = 14; while (tl > 10.5 && H.Medida(v.Texto, tl, 4000) > W - 20 * e) tl--; H.Texto(v.Texto, tl, W - 24 * e, x + W / 2, cy, .5, op * Math.Max(.16, 1 - lejos * .62) * Math.Min(1, Math.Min(cy - y, y + alto - cy) / (20 * e))); }
            H.G.Recortar(Rectangle.Empty);
        }
        void Avisar() { cambio(); if (H != null && H.Actual == this) { if (!Hay) H.Cerrar(); else H.Despertar(); } }
        void Estado() { try { Sonando = sesion.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; } catch (Exception x) { Fallo = x.Message; } Tiempo(); Avisar(); }
        void Tiempo() { if (fingida) return; try { GlobalSystemMediaTransportControlsSessionTimelineProperties t = sesion.GetTimelineProperties(); posicion = t.Position; fin = t.EndTime; leida = t.LastUpdatedTime; } catch (Exception x) { Fallo = x.Message; } }
        async void Leer()
        {
            int yo = ++vez;
            try
            {
                GlobalSystemMediaTransportControlsSessionMediaProperties p = await Centro.Tarea(sesion.TryGetMediaPropertiesAsync()); if (yo != vez) return;
                Titulo = (p.Title ?? "").Trim(); Artista = (p.Artist ?? "").Trim(); luego.Stop(); luego.Start(); Avisar(); byte[] d = null;
                if (p.Thumbnail != null)
                    using (IRandomAccessStreamWithContentType s = await Centro.Tarea(p.Thumbnail.OpenReadAsync()))
                    using (DataReader r = new DataReader(s.GetInputStreamAt(0))) if (s.Size > 0 && s.Size < 20000000) { await Centro.Tarea<uint>(r.LoadAsync((uint)s.Size)); d = new byte[r.UnconsumedBufferLength]; r.ReadBytes(d); }
                if (yo != vez) return;
                Grafico.Soltar(ref Caratula); Tono = null; if (d != null) using (MemoryStream m = new MemoryStream(d)) using (Bitmap b = new Bitmap(m)) { Caratula = Redonda(b); Tono = Placa.Tono(b); } Avisar();
            }
            catch (Exception x) { Fallo = x.Message; }
        }
        Textura Redonda(Bitmap b)
        {
            int l = Math.Min(b.Width, b.Height);
            using (Bitmap c = new Bitmap(192, 192, PixelFormat.Format32bppPArgb)) using (Bitmap r = new Bitmap(192, 192, PixelFormat.Format32bppPArgb))
            {
                using (Graphics q = Graphics.FromImage(c)) { q.InterpolationMode = InterpolationMode.HighQualityBicubic; q.PixelOffsetMode = PixelOffsetMode.HighQuality; q.DrawImage(b, new Rectangle(0, 0, 192, 192), (b.Width - l) / 2, (b.Height - l) / 2, l, l, GraphicsUnit.Pixel); }
                using (Graphics q = Graphics.FromImage(r)) using (GraphicsPath p = new GraphicsPath()) using (TextureBrush t = new TextureBrush(c))
                { q.SmoothingMode = SmoothingMode.AntiAlias; int a = 68; p.AddArc(1, 1, a, a, 180, 90); p.AddArc(190 - a, 1, a, a, 270, 90); p.AddArc(190 - a, 190 - a, a, a, 0, 90); p.AddArc(1, 190 - a, a, a, 90, 90); p.CloseFigure(); q.FillPath(t, p); }
                return g.DesdeImagen(r);
            }
        }
        public double Segundos { get { double s = posicion.TotalSeconds + (Sonando ? (DateTimeOffset.UtcNow - leida).TotalSeconds : 0); return Math.Max(0, Math.Min(fin.TotalSeconds, s)); } }
        void Pulso()
        {
            if (H == null || H.Actual != this || !H.Abierta) { pulso.Stop(); buscar = -1; return; }
            if (buscar >= 0) { Ordenar(sesion.TryChangePlaybackPositionAsync((long)(buscar * fin.Ticks))); posicion = TimeSpan.FromTicks((long)(buscar * fin.Ticks)); leida = DateTimeOffset.UtcNow; buscar = -1; }
            H.Despertar();
        }
        async void Ordenar(Windows.Foundation.IAsyncOperation<bool> o) { try { if (!await Centro.Tarea(o)) Fallo = "La aplicación no admite esa orden"; } catch (Exception x) { Fallo = x.Message; } }
        public void Alternar() { if (sesion != null) Ordenar(sesion.TryTogglePlayPauseAsync()); }
        public void Anterior() { if (sesion != null) Ordenar(sesion.TrySkipPreviousAsync()); }
        public void Siguiente() { if (sesion != null) Ordenar(sesion.TrySkipNextAsync()); }

        public override double Ancho { get { return 380 * e; } }
        // Entre cancion y cancion Windows dice un momento que no hay duracion: con el panel abierto el alto no baja.
        public override double Alto { get { if (fin.TotalSeconds > 0) larga = true; return ((larga ? 156 : 120) + (letra ? AltoLetra : 0)) * e; } }
        public override double Esquina { get { return 30; } }
        public override void AlAbrir() { Tiempo(); larga = false; letra = ConLetra(); BuscarLetra(); pulso.Interval = letra ? 120 : 500; pulso.Start(); }
        public override void Tecla(Keys k) { if (k == Keys.Space || k == Keys.Enter) Alternar(); }
        public static string Reloj(double s) { TimeSpan t = TimeSpan.FromSeconds(s); return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss"); }
        public void Dibujar(Pincel p, double x, double y, double l, double op)
        {
            if (Caratula.Ver != IntPtr.Zero) { p.G.Pieza(Caratula, x, y, l, l, 0, op, 1); return; }
            p.Fondo(x, y, l, l, Math.Max(1.01, l * .18), .16 * op, null); p.Simbolo("\uE8D6", l / e * .45, x + l / 2, y + l / 2, .8 * op);
        }
        public override void Pintar(double x, double y, double op)
        {
            double m = 16 * e, l = 88 * e, tx = x + m + l + 16 * e, tw = Ancho - 2 * m - l - 16 * e; Dibujar(H, x + m, y + m, l, op);
            if (letra) PintarLetra(x, y + (larga ? 154 : 118) * e, op); H.Texto(Titulo, 14.5, tw, tx - 2 * e, y + 28 * e, 0, op); H.Texto(Artista == "" ? "Sonando ahora" : Artista, 12.5, tw, tx - 2 * e, y + 49 * e, 0, .7 * op);
            double b = 38 * e, bx = tx - 8 * e, by = y + 65 * e;
            H.Boton("anterior", bx, by, b, b, b / 2, 0, op, Anterior); H.Simbolo("\uE892", 17, bx + b / 2, by + b / 2, op); bx += b + 10 * e;
            H.Boton("pausa", bx, by, b, b, b / 2, .14, op, Alternar); H.Simbolo(Sonando ? "\uE769" : "\uE768", 18, bx + b / 2, by + b / 2, op); bx += b + 10 * e;
            H.Boton("siguiente", bx, by, b, b, b / 2, 0, op, Siguiente); H.Simbolo("\uE893", 17, bx + b / 2, by + b / 2, op);
            if (fin.TotalSeconds <= 0) return;
            double s = buscar >= 0 ? buscar * fin.TotalSeconds : Segundos, cy = y + 128 * e, px = x + 62 * e, pw = Ancho - 124 * e, lleno = pw * s / fin.TotalSeconds;
            H.Texto(Reloj(s), 11, 60 * e, x + 56 * e, cy, 1, .7 * op); H.Texto(Reloj(fin.TotalSeconds), 11, 60 * e, x + Ancho - 56 * e, cy, 0, .7 * op);
            Zona z = H.Boton("avance", px, cy - 12 * e, pw, 24 * e, 1, 0, 0, null); z.Arrastre = delegate(double t) { buscar = t; };
            double gr = 6 * e; H.Fondo(px, cy - gr / 2, pw, gr, gr / 2, (H.Encima("avance") ? .34 : .22) * op, null); H.Fondo(px, cy - gr / 2, Math.Max(gr, lleno), gr, gr / 2, .92 * op, null);
        }
    }
}