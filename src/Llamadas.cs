using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Windows.UI.Notifications;

namespace DockPropio
{
    static partial class Programa
    {
        static volatile string respuesta = "";
        static void EnviarUrgente(string tipo, string titulo, string texto, string acciones)
        {
            Windows.Data.Xml.Dom.XmlDocument x = new Windows.Data.Xml.Dom.XmlDocument(); x.LoadXml("<toast" + (tipo == "" ? "" : " scenario=\"" + tipo + "\"") + "><visual><binding template=\"ToastGeneric\"><text>" + titulo + "</text><text>" + texto + "</text></binding></visual><actions>" + acciones + "</actions><audio silent=\"true\"/></toast>");
            ToastNotification t = new ToastNotification(x); t.Tag = "vitral" + enviados++; t.Group = "vitral"; respuesta = "";
            t.Activated += delegate(ToastNotification s, object o) { ToastActivatedEventArgs a = o as ToastActivatedEventArgs; string r = "activada"; if (a != null) { r += " <" + a.Arguments + ">"; try { object q; if (a.UserInput.TryGetValue("s", out q)) r += " tiempo " + q; } catch (Exception) { } } respuesta = r; };
            t.Dismissed += delegate(ToastNotification s, ToastDismissedEventArgs o) { respuesta = "quitada " + o.Reason; }; ToastNotificationManager.CreateToastNotifier(Remite).Show(t);
        }
        static void Retirar(int n) { ToastNotificationManager.History.Remove("vitral" + n, "vitral", Remite); }
        // Llamadas, alarmas y recordatorios propios, sin sonido. No llama a nadie ni toca las alarmas del Reloj.
        static void PruebaLlamadas(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); };
            const string titulo = "Prueba Vitral", llama = "<action content=\"Rechazar\" arguments=\"no\" activationType=\"background\"/><action content=\"Contestar\" arguments=\"si\" activationType=\"background\"/>", alarma = "<input id=\"s\" type=\"selection\" defaultInput=\"10\"><selection id=\"5\" content=\"5 minutos\"/><selection id=\"10\" content=\"10 minutos\"/><selection id=\"20\" content=\"20 minutos\"/><selection id=\"30\" content=\"30 minutos\"/><selection id=\"60\" content=\"1 hora\"/></input><action content=\"Posponer\" arguments=\"luego\" activationType=\"background\" hint-inputId=\"s\"/><action content=\"Descartar\" arguments=\"dismiss\" activationType=\"system\"/>";
            Ajustes aj = d.AjustesDe; d.AvisosDe.Solo = titulo; Hoja g = d.GloboDe; Emergentes m = d.EmergentesDe; int vistas = 0; Timer ojo = new Timer(); ojo.Interval = 15; ojo.Tick += delegate { if (d.VentanitaSeVe) vistas++; }; Point lejos = new Point(-9999, -9999);
            Action<string> clic = delegate(string id) { List<string> l = g.Botones(id); if (l.Count == 0) { log.AppendLine("  no hay " + id); return; } g.Mover(g.Sitio(l[l.Count - 1])); g.Cuadro(null); g.Pulsar(); g.Levantar(MouseButtons.Left); g.Mover(lejos); };
            Action<string> encima = delegate(string id) { List<string> l = g.Botones(id); if (l.Count == 0) return; g.Mover(g.Sitio(l[0])); g.Cuadro(null); g.Cuadro(null); };
            Func<string> como = delegate { List<Aviso> u = m.Urgentes; return "de vidrio " + (g.Abierta ? m.Cuantos : 0) + (u.Count > 0 ? ", " + Emergentes.Clase(u[0]) + " [" + string.Join(", ", u[0].Botones.ToArray()) + "] tiempos " + u[0].Opciones.Count : "") + ", el de Windows se ve " + d.VentanitaSeVe; };
            Action<string> foto = delegate(string n) { g.Cuadro(Path.Combine(dir, n + ".png")); };
            en(5500, delegate { ojo.Start(); EnviarUrgente("incomingCall", titulo, "Llamada de prueba entrante", llama); });
            en(1700, delegate { log.AppendLine("Llamada: " + como()); foto("llamada"); Enviar("Un mensaje mientras suena."); });
            en(1500, delegate { log.AppendLine("Con un mensaje: " + como() + "; " + m.Resumen); foto("mensaje"); d.PulsaArriba("control", 0); });
            en(1500, delegate { log.AppendLine("Con el centro de control: " + como() + ", sin taparse " + !g.PanelDe.IntersectsWith(d.HojaDe.PanelDe) + ", centro abierto " + d.HojaDe.Abierta); d.HojaDe.Cerrar(); });
            en(8500, delegate { log.AppendLine("A los 13 s: " + como() + "; asomó " + vistas + " veces"); clic("accion"); });
            en(1100, delegate { log.AppendLine("Contestar: " + d.Pulsado + ", la aplicación recibe " + respuesta + "; " + como()); EnviarUrgente("incomingCall", titulo, "La que cuelga antes", llama); });
            en(1600, delegate { log.AppendLine("Otra llamada: " + como()); Retirar(enviados - 1); });
            en(2600, delegate { log.AppendLine("Quien llama cuelga: " + como()); EnviarUrgente("alarm", titulo, "Alarma de prueba", alarma); });
            en(1700, delegate { log.AppendLine("Alarma: " + como() + ", elegido " + (m.Urgentes.Count > 0 && m.Urgentes[0].Elegida >= 0 ? m.Urgentes[0].Opciones[m.Urgentes[0].Elegida] : "nada")); string t = g.Botones("tiempo").Count > 3 ? g.Botones("tiempo")[3] : "tiempo"; clic(t); });
            en(500, delegate { foto("alarma"); Grafico.Claro = true; foto("alarma-clara"); Grafico.Claro = false; clic(g.Botones("accion").Count > 1 ? g.Botones("accion")[0] : "accion"); });
            en(1500, delegate { log.AppendLine("Posponer 30: " + d.Pulsado + ", la aplicación recibe " + respuesta + "; " + como()); d.PulsaArriba("hora", 0); });
            en(900, delegate { EnviarUrgente("reminder", titulo, "Recordatorio con el calendario abierto", "<action content=\"Descartar\" arguments=\"dismiss\" activationType=\"system\"/>"); });
            en(1700, delegate { log.AppendLine("Recordatorio con el calendario abierto: " + como() + ", sin taparse " + !g.PanelDe.IntersectsWith(d.HojaDe.PanelDe)); foto("recordatorio"); clic("accion"); });
            en(1200, delegate { log.AppendLine("Descartar: " + d.Pulsado + ", " + respuesta + "; " + como()); d.HojaDe.Cerrar(); aj.NoMolestar = true; Enviar("Normal con No molestar."); });
            en(1500, delegate { log.AppendLine("No molestar, un mensaje: " + como()); EnviarUrgente("alarm", titulo, "Alarma con No molestar", alarma); });
            en(1800, delegate { log.AppendLine("No molestar, una alarma: " + como()); encima("globo"); clic("cierra"); });
            en(1500, delegate { log.AppendLine("Cerrarla con la x: " + respuesta + "; " + como() + "; en todo este rato asomó " + vistas + " veces"); aj.NoMolestar = false; ojo.Stop(); });
            en(5500, delegate { EnviarUrgente("incomingCall", titulo, "Para ver la original", llama); }); en(1700, delegate { encima("globo"); clic("original"); });
            en(1000, delegate { log.AppendLine("Ver original: " + como()); Retirar(enviados - 1); });
            en(4200, delegate { log.AppendLine("Al terminar: " + como()); Enviar("Uno normal después."); }); en(1600, delegate { log.AppendLine("El siguiente aviso: " + como()); });
            en(200, delegate { for (int i = 0; i < enviados; i++) Retirar(i); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}