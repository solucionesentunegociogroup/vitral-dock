using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace DockPropio
{
    // Lo que solo tiene la ventanita de Windows: botones, tiempos para posponer y si es una llamada o una alarma. Se lee y se pulsa por accesibilidad, aunque este oculta.
    sealed class Leido { public List<string> Botones = new List<string>(), Opciones = new List<string>(); public int Elegida = -1; public bool Escribe, Urgente; }
    static class BotonesAviso
    {
        static PropertyCondition Id(string s) { return new PropertyCondition(AutomationElement.AutomationIdProperty, s); }
        static PropertyCondition Tipo(ControlType t) { return new PropertyCondition(AutomationElement.ControlTypeProperty, t); }
        // Con dos avisos del mismo titulo, manda el que lleva el mismo texto.
        static AutomationElement De(IntPtr h, string titulo, string cuerpo, bool exacto = false)
        {
            AutomationElement una = null; string q = (cuerpo ?? "").Trim(); if (q.Length > 30) q = q.Substring(0, 30);
            foreach (AutomationElement v in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, Tipo(ControlType.Window)))
            {
                AutomationElement t = v.FindFirst(TreeScope.Descendants, Id("Title")); if (t == null || (t.Current.Name ?? "").Trim() != titulo) continue;
                if (q == "" || (v.Current.Name ?? "").Replace('\r', ' ').Replace('\n', ' ').Contains(q)) return v; if (una == null) una = v;
            }
            return exacto ? null : una;
        }
        static AutomationElementCollection Verbos(AutomationElement v) { return v.FindAll(TreeScope.Descendants, Id("VerbButton")); }
        static void Pulsa(AutomationElement e) { ((InvokePattern)e.GetCurrentPattern(InvokePattern.Pattern)).Invoke(); }
        static List<AutomationElement> Opciones(AutomationElement lista)
        {
            List<AutomationElement> l = new List<AutomationElement>(); ItemContainerPattern p = (ItemContainerPattern)lista.GetCurrentPattern(ItemContainerPattern.Pattern); AutomationElement i = null;
            while (l.Count < 24 && (i = p.FindItemByProperty(i, null, null)) != null) l.Add(i); return l;
        }
        static string Puesta(AutomationElement lista) { AutomationElement[] s = ((SelectionPattern)lista.GetCurrentPattern(SelectionPattern.Pattern)).Current.GetSelection(); return s.Length == 0 ? "" : (s[0].Current.Name ?? "").Trim(); }
        // Devuelve null si no encontro el aviso.
        public static Leido Leer(IntPtr h, string titulo, string cuerpo, bool exacto = false)
        {
            try
            {
                AutomationElement v = De(h, titulo, cuerpo, exacto); if (v == null) return null; Leido r = new Leido(); r.Urgente = v.Current.AutomationId == "PriorityToastView";
                r.Escribe = v.FindFirst(TreeScope.Descendants, Tipo(ControlType.Edit)) != null; foreach (AutomationElement b in Verbos(v)) r.Botones.Add((b.Current.Name ?? "").Trim());
                AutomationElementCollection listas = v.FindAll(TreeScope.Descendants, Tipo(ControlType.ComboBox)); if (listas.Count > 1) r.Escribe = true;
                if (listas.Count == 1) { string si = Puesta(listas[0]); foreach (AutomationElement o in Opciones(listas[0])) { string n = (o.Current.Name ?? "").Trim(); if (n == si) r.Elegida = r.Opciones.Count; r.Opciones.Add(n); } }
                return r;
            }
            catch (Exception) { return null; } // La ventanita se fue mientras se miraba.
        }
        // opcion: el tiempo elegido, o null si no hay lista. Si no se puede poner, no se pulsa nada.
        public static bool Pulsar(IntPtr h, string titulo, string cuerpo, int i, string nombre, string opcion)
        {
            try
            {
                AutomationElement v = De(h, titulo, cuerpo); if (v == null) return false; AutomationElementCollection c = Verbos(v); if (i >= c.Count || (c[i].Current.Name ?? "").Trim() != nombre) return false;
                if (opcion != null && !Elegir(v.FindFirst(TreeScope.Descendants, Tipo(ControlType.ComboBox)), opcion)) return false; Pulsa(c[i]); return true;
            }
            catch (Exception) { return false; }
        }
        static bool Elegir(AutomationElement lista, string opcion)
        {
            if (Puesta(lista) == opcion) return true; ExpandCollapsePattern p = (ExpandCollapsePattern)lista.GetCurrentPattern(ExpandCollapsePattern.Pattern);
            p.Expand(); // Cerrada no deja elegir.
            for (int n = 0; n < 15; n++)
            {
                try { foreach (AutomationElement o in Opciones(lista)) if ((o.Current.Name ?? "").Trim() == opcion) { ((SelectionItemPattern)o.GetCurrentPattern(SelectionItemPattern.Pattern)).Select(); break; } } catch (Exception) { }
                Thread.Sleep(40); if (Puesta(lista) == opcion) break;
            }
            try { p.Collapse(); } catch (Exception) { } for (int n = 0; n < 10 && Puesta(lista) != opcion; n++) Thread.Sleep(30); return Puesta(lista) == opcion;
        }
        // La x: el aviso pasa al centro de notificaciones y deja de sonar.
        public static bool Apartar(IntPtr h, string titulo, string cuerpo) { try { AutomationElement v = De(h, titulo, cuerpo); if (v == null) return false; Pulsa(v.FindFirst(TreeScope.Descendants, Id("DismissButton"))); return true; } catch (Exception) { return false; } }
        public static bool Abrir(IntPtr h, string titulo, string cuerpo) { try { AutomationElement v = De(h, titulo, cuerpo); if (v == null) return false; Pulsa(v); return true; } catch (Exception) { return false; } }
        // Cuantos avisos hay en la ventanita; -1 si no se pudo mirar.
        public static int Cuantos(IntPtr h, out bool urgente)
        {
            urgente = false; try { int n = 0; foreach (AutomationElement v in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, Tipo(ControlType.Window))) { if (v.Current.BoundingRectangle.IsEmpty) continue; string s = v.Current.AutomationId; if (s == "PriorityToastView") { urgente = true; n++; } else if (s == "NormalToastView") n++; } return n; } catch (Exception) { return -1; }
        }
    }

    sealed partial class Dock
    {
        uint dichos = uint.MaxValue; public string Pulsado = "";
        // Mensajes del propio dock, en el mismo sitio que los avisos.
        public void Decir(string titulo, string texto) { Aviso a = new Aviso(); a.Id = dichos--; a.App = Programa.Nombre; a.Titulo = titulo; avisos.Renglones(texto, a.Lineas); emergentes.Anadir(a); AbrirGlobo(); SonarAviso(); }
        void AlVolver(Action a) { try { entrada.BeginInvoke(a); } catch (InvalidOperationException) { } }
        // soloUrgente: con No molestar o el calendario abierto solo salen las llamadas y las alarmas.
        void BuscarBotones(Aviso a, int veces, bool soloUrgente)
        {
            IntPtr h = ventanita; string titulo = a.Titulo, cuerpo = a.Cuerpo;
            Firme.Aparte(delegate
            {
                Leido l = null; for (int i = 0; i < veces && l == null; i++) { if (i > 0) Thread.Sleep(90); l = BotonesAviso.Leer(h, titulo, cuerpo, i < veces - 1); }
                AlVolver(delegate
                {
                    // La tarjeta sale cuando ya se sabe que lleva dentro: asi no cambia de alto despues.
                    bool viva = ventanitaViva && ventanita == h; if (viva && l == null && !sinLeer.Contains(a)) sinLeer.Add(a); // Esta en la cola de Windows: se vuelve a mirar cuando le toque, sin ensenar la ventana de Windows.
                    if (viva && l != null) { a.Urgente = l.Urgente; a.Responde = l.Escribe && !l.Urgente; a.Botones = l.Botones; a.Opciones = l.Opciones; a.Elegida = l.Elegida; }
                    if (cerrando || soloUrgente && !a.Urgente) return; emergentes.Anadir(a); AbrirGlobo(); if (viva) Tapar();
                });
            });
        }
        void PulsarBoton(Aviso a, int i)
        {
            if (a.Propio != null) { a.Propio(i); return; }
            IntPtr h = ventanita; string titulo = a.Titulo, cuerpo = a.Cuerpo, nombre = a.Botones[i], opcion = a.Elegida >= 0 && a.Elegida < a.Opciones.Count ? a.Opciones[a.Elegida] : null; bool urgente = a.Urgente; ocultaDesde = DateTime.UtcNow;
            Firme.Aparte(delegate
            {
                bool bien = BotonesAviso.Pulsar(h, titulo, cuerpo, i, nombre, opcion);
                AlVolver(delegate { Pulsado = nombre + " " + bien; if (bien) return; if (urgente && ventanitaViva && ventanita == h) Devolver(); else Decir("No se pudo pulsar «" + nombre + "»", "El aviso ya no estaba. Lo tienes en el calendario."); });
            });
        }
        void ApartarUrgente(Aviso a) { if (a.Propio != null) { a.Propio(-1); return; } IntPtr h = ventanita; string t = a.Titulo, c = a.Cuerpo; ocultaDesde = DateTime.UtcNow; Firme.Aparte(delegate { BotonesAviso.Apartar(h, t, c); }); }
        void AbrirUrgente(Aviso a) { if (a.Propio != null) { a.Propio(-1); return; } IntPtr h = ventanita; string t = a.Titulo, c = a.Cuerpo; ocultaDesde = DateTime.UtcNow; Firme.Aparte(delegate { bool bien = BotonesAviso.Abrir(h, t, c); if (!bien) AlVolver(Devolver); }); }
        // Windows a veces deja su ventanita abierta y vacia. Se da por cerrada: el siguiente aviso la vuelve a mostrar y se nota.
        void Descansar()
        {
            vacia = 0; sinLeer.Clear(); if (!aj.AvisosVidrio || !aj.OcultarAvisos && !aj.NoMolestar) return; Guardia.Dejar(IntPtr.Zero); Win.ShowWindow(ventanita, 0);
            ventanitaViva = ventanitaOculta = devuelta = false; emergentes.SinBotones(); cuidar.Stop(); avisos.Deprisa(false);
        }
        // Si cuelgan, la contestas en otro sitio o la aplicacion la retira, la de vidrio se va tambien.
        // Lo que se dejo ver en la ventana de Windows. Mientras siga ahi no se toca, por si se esta escribiendo una respuesta.
        List<string[]> dejados = new List<string[]>(); bool mirandoDejados;
        void SiguenDejados()
        {
            if (mirandoDejados || dejados.Count == 0 || avisos.Recientes().Count == 0) return; mirandoDejados = true; IntPtr h = ventanita; List<string[]> q = dejados;
            Firme.Aparte(delegate { bool sigue = q.Exists(delegate(string[] s) { return BotonesAviso.Leer(h, s[0], s[1], true) != null; }); AlVolver(delegate { mirandoDejados = false; if (sigue || !devuelta || h != ventanita) return; dejados = new List<string[]>(); devuelta = false; Guardia.Dejar(IntPtr.Zero); Emerger(); }); });
        }
        bool vigilando; int vacia; readonly List<Aviso> sinLeer = new List<Aviso>();
        // Le llego el turno en la ventana de Windows: ya se sabe si es una llamada o si lleva botones.
        void Completar(Aviso a, Leido l)
        {
            if (!sinLeer.Remove(a)) return; bool esta = emergentes.Ensena(a); if (!l.Urgente && (!esta || l.Botones.Count == 0 && !l.Escribe)) return;
            a.Urgente = l.Urgente; a.Responde = l.Escribe && !l.Urgente; a.Botones = l.Botones; a.Opciones = l.Opciones; a.Elegida = l.Elegida; if (esta && !l.Urgente) { globo.Despertar(); return; } if (esta) emergentes.Sacar(a); emergentes.Anadir(a); AbrirGlobo(); Tapar();
        }
        void VigilarUrgentes()
        {
            if (vigilando || !ventanitaViva) return; vigilando = true; IntPtr h = ventanita; List<Aviso> l = emergentes.Urgentes.FindAll(delegate(Aviso a) { return a.Propio == null; }); List<string[]> q = new List<string[]>(); foreach (Aviso a in l) q.Add(new[] { a.Titulo, a.Cuerpo }); List<Aviso> faltan = new List<Aviso>(sinLeer); List<Leido> leidos = new List<Leido>();
            Firme.Aparte(delegate
            {
                List<bool> esta = new List<bool>(); foreach (string[] s in q) { Leido r = BotonesAviso.Leer(h, s[0], s[1]); esta.Add(r != null && r.Urgente); } foreach (Aviso a in faltan) leidos.Add(BotonesAviso.Leer(h, a.Titulo, a.Cuerpo, true)); bool hay; int n = BotonesAviso.Cuantos(h, out hay); bool otra = l.Count == 0 && hay;
                AlVolver(delegate { vigilando = false; olvidada = otra; for (int i = 0; i < l.Count; i++) if (esta[i]) l[i].Falta = 0; else if (++l[i].Falta > 1) emergentes.Retirar(l[i]); if (!ventanitaViva || ventanita != h) return; for (int i = 0; i < faltan.Count; i++) if (leidos[i] != null) Completar(faltan[i], leidos[i]); vacia = n == 0 ? vacia + 1 : 0; if (vacia > 3) Descansar(); });
            });
        }
    }
    static partial class Programa
    {
        public static Action<string, string> Avisar = delegate { };
        static void EnviarConBotones(string acciones)
        {
            Windows.Data.Xml.Dom.XmlDocument x = new Windows.Data.Xml.Dom.XmlDocument(); x.LoadXml("<toast><visual><binding template=\"ToastGeneric\"><text>Prueba Vitral</text><text>Con botones.</text></binding></visual><actions>" + acciones + "</actions><audio silent=\"true\"/></toast>");
            Windows.UI.Notifications.ToastNotification t = new Windows.UI.Notifications.ToastNotification(x); t.Tag = "vitral" + enviados++; t.Group = "vitral"; Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier(Remite).Show(t);
        }
        // Avisos propios con botones, un mensaje del dock y una ventana flotante arrastrada.
        static void PruebaBotones(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            d.AvisosDe.Solo = "Prueba Vitral"; Hoja g = d.GloboDe, h = d.HojaDe; Action<string> clic = delegate(string id) { List<string> l = g.Botones(id); if (l.Count == 0) { log.AppendLine("  no hay " + id); return; } g.Mover(g.Sitio(l[0])); g.Cuadro(null); g.Pulsar(); g.Levantar(MouseButtons.Left); g.Mover(new Point(-9999, -9999)); };
            Func<string> como = delegate { return "botones " + g.Botones("accion").Count + ", de vidrio " + g.Abierta + ", el de Windows se ve " + d.VentanitaSeVe; }; const string dos = "<action content=\"Aceptar\" arguments=\"a\" activationType=\"background\"/><action content=\"Descartar\" arguments=\"dismiss\" activationType=\"system\"/>"; Rectangle r = Rectangle.Empty;
            en(5500, delegate { EnviarConBotones(dos); }); en(1900, delegate { log.AppendLine("Dos botones: " + como()); g.Cuadro(Path.Combine(dir, "botones.png")); g.Mover(g.Sitio(g.Botones("accion").Count > 1 ? g.Botones("accion")[1] : "")); g.Cuadro(null); g.Pulsar(); g.Levantar(MouseButtons.Left); g.Mover(new Point(-9999, -9999)); });
            en(900, delegate { log.AppendLine("Pulsar el segundo: " + d.Pulsado + "; " + como()); }); en(6500, delegate { EnviarConBotones("<input id=\"r\" type=\"text\" placeHolderContent=\"Escribe\"/>" + dos); }); en(1900, delegate { log.AppendLine("Con respuesta: " + como()); g.Cuadro(Path.Combine(dir, "responder.png")); clic("accion"); });
            en(700, delegate { log.AppendLine("Responder saca el de Windows: " + como()); }); en(7500, delegate { Avisar("No se pudo abrir Prueba", "El sistema no puede encontrar el archivo especificado."); }); en(1000, delegate { log.AppendLine("Mensaje del dock: " + como()); g.Cuadro(Path.Combine(dir, "mensaje.png")); g.Cerrar(); d.AbrirAjustes(); });
            en(1200, delegate { r = h.PanelDe; h.Mover(new Point(r.X + 330, r.Y + 20)); h.Pulsar(); h.Mover(new Point(r.X + 180, r.Y + 120)); h.Mover(new Point(r.X + 30, r.Y + 170)); h.Levantar(MouseButtons.Left); }); en(500, delegate { Rectangle q = h.PanelDe; log.AppendLine("Arrastrar: se movio " + (q.X - r.X) + "," + (q.Y - r.Y) + ", abierta " + h.Abierta); h.Cuadro(Path.Combine(dir, "movida.png")); h.Mover(h.Sitio("sec-dock")); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); });
            en(600, delegate { log.AppendLine("Los botones siguen: " + d.PreferenciasDe.EnSeccion); Rectangle q = h.PanelDe; h.Mover(new Point(q.X + 330, q.Y + 20)); h.Pulsar(); h.Mover(new Point(-3000, 9000)); h.Levantar(MouseButtons.Left); q = h.PanelDe; log.AppendLine("Muy lejos, no se sale: " + Screen.PrimaryScreen.Bounds.Contains(q)); h.Cerrar(); });
            en(900, delegate { d.PulsaArriba("control", 0); }); en(1100, delegate { log.AppendLine("Despues, el centro de control: " + h.Abierta); h.Cuadro(Path.Combine(dir, "centro.png")); for (int i = 0; i < enviados; i++) Windows.UI.Notifications.ToastNotificationManager.History.Remove("vitral" + i, "vitral", Remite); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}