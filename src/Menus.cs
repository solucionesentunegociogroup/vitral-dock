using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DockPropio
{
    // Los menus de la barra superior. Windows no deja leer los menus de cada aplicacion, asi que Archivo, Edicion y Ver le mandan el atajo de teclado de siempre.
    sealed partial class Dock
    {
        static ToolStripMenuItem Linea(string icono, string t, string atajo, bool vale, Action f) { ToolStripMenuItem i = Op(t, false, f); i.Tag = icono; i.ShortcutKeyDisplayString = atajo; i.Enabled = vale; return i; }
        static ToolStripSeparator Raya() { return new ToolStripSeparator(); }
        // Devuelve el teclado a la ventana y solo entonces pulsa. Si no llega a estar delante, no se pulsa nada.
        void Mandar(IntPtr h, params byte[] teclas)
        {
            Win.AlFrente(h); int n = 0; Timer t = new Timer(); t.Interval = 40; t.Tick += delegate { if (Win.GetForegroundWindow() == h) { t.Dispose(); Barra.Teclas(teclas); } else if (++n > 12) t.Dispose(); else if (n == 5) Win.AlFrente(h); }; t.Start();
        }
        List<string[]> ModosPuestos()
        {
            List<string[]> l = new List<string[]>(); if (portal != null && portal.S.Abierto) l.Add(new[] { "modo-portal", Signos.Portal }); if (aj.NoMolestar) l.Add(new[] { "modo-molestar", "\uE7ED" }); if (aj.Noche) l.Add(new[] { "modo-noche", "\uE708" }); if (despierto) l.Add(new[] { "modo-despierto", "\uEC32" }); return l;
        }
        static string Corto(string t, int n) { return t.Length > n ? t.Substring(0, n) + "…" : t; }
        ToolStripMenuItem Recientes()
        {
            ToolStripMenuItem r = Linea("\uE823", "Elementos recientes", "", true, delegate { }); 
            try
            {
                List<FileInfo> l = new List<FileInfo>(new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent)).GetFiles("*.lnk")); l.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
                for (int i = 0; i < l.Count && i < 10; i++) { string f = l[i].FullName; r.DropDownItems.Add(Linea("\uE8A5", Corto(Path.GetFileNameWithoutExtension(f), 42), "", true, delegate { Abre(f, ""); })); }
            }
            catch (Exception) { }
            if (r.DropDownItems.Count == 0) r.Enabled = false; return r;
        }
        static void Abre(string que, string con) { try { Process.Start(que, con); } catch (Exception x) { Programa.Avisar("No se pudo abrir", x.Message); } }
        void AbrirMenuDe(Superior s, string id)
        {
            if (HojaAbierta && ultimoMenu == id && barraDe == s) { hoja.Cerrar(); return; }
            ContextMenuStrip m = new ContextMenuStrip(); Action<ToolStripItem> pon = delegate(ToolStripItem i) { m.Items.Add(i); }; App a = ActivaApp; IntPtr h = a == null ? IntPtr.Zero : ultima; bool hay = a != null; const byte C = 0x11;
            if (id == "logo")
            {
                pon(Linea("\uE946", "Acerca de este equipo", "", true, delegate { Abre("ms-settings:about", ""); })); pon(Raya());
                pon(Linea("\uE790", "Ajustes de " + Programa.Nombre + "…", "", true, AbrirAjustes)); pon(Linea("\uE713", "Configuración de Windows", "", true, delegate { Abre("ms-settings:", ""); })); pon(Raya());
                pon(Recientes()); pon(Linea("\uE9D9", "Administrador de tareas", "Ctrl Mayús Esc", true, delegate { Barra.Teclas(0x11, 0x10, 0x1B); })); pon(Raya());
                pon(Linea("\uE72E", "Bloquear", "Win L", true, delegate { LockWorkStation(); })); pon(Linea("\uE708", "Suspender", "", true, delegate { Application.SetSuspendState(PowerState.Suspend, false, false); }));
                ToolStripMenuItem r = Linea("\uE777", "Reiniciar…", "", true, delegate { }), p = Linea("\uE7E8", "Apagar…", "", true, delegate { }), q = Linea("\uE748", "Cerrar sesión…", "", true, delegate { }); r.DropDownItems.Add(Op("Reiniciar ahora", false, delegate { Energia("/r /t 0"); })); p.DropDownItems.Add(Op("Apagar ahora", false, delegate { Energia("/s /t 0"); })); q.DropDownItems.Add(Op("Cerrar sesión ahora", false, delegate { Energia("/l"); })); pon(r); pon(p); pon(q);
                pon(Raya()); pon(Linea("\uE70E", "Ocultar esta barra", "", true, delegate { aj.BarraArriba = false; aj.Guardar(); CambiarSuperior(); })); pon(Linea("\uE711", "Cerrar " + Programa.Nombre, "", true, Despedir));
            }
            else if (id == "app")
            {
                if (hay)
                {
                    foreach (IntPtr v in a.Ventanas) { IntPtr q = v; pon(Op(Corto(Win.Titulo(q), 46), q == h, delegate { Win.Activar(q); })); } pon(Raya()); pon(Linea("\uE78B", "Abrir otra ventana", "", true, delegate { Lanzar(a); }));
                    if (a.Anclada) pon(Linea("\uE77A", "Quitar del dock", "", true, delegate { Desanclar(a); })); else pon(Linea("\uE718", "Dejar en el dock", "", true, delegate { Anclar(a.Ruta, a.Nombre, a); })); pon(Raya());
                    pon(Linea("\uE921", "Ocultar " + a.Nombre, "", true, delegate { foreach (IntPtr q in a.Ventanas) Win.ShowWindow(q, 6); }));
                }
                else { pon(Linea("\uE8B7", "Abrir el Explorador", "Win E", true, delegate { Abre("explorer.exe", ""); })); pon(Raya()); }
                pon(Linea("\uE73F", hay ? "Ocultar las demás" : "Ocultar todas", "", true, delegate { foreach (IntPtr q in Win.VentanasDeApps()) if (!hay || !a.Ventanas.Contains(q)) Win.ShowWindow(q, 6); })); if (hay) { pon(Raya()); pon(Linea("\uE711", "Cerrar " + a.Nombre, "", true, delegate { foreach (IntPtr q in a.Ventanas) Win.PostMessage(q, 0x10, IntPtr.Zero, IntPtr.Zero); })); }
            }
            else if (id == "archivo")
            {
                pon(Linea("\uE8A5", "Nuevo", "Ctrl N", hay, delegate { Mandar(h, C, 0x4E); })); pon(Linea("\uE8E5", "Abrir…", "Ctrl O", hay, delegate { Mandar(h, C, 0x4F); })); pon(Raya());
                pon(Linea("\uE74E", "Guardar", "Ctrl S", hay, delegate { Mandar(h, C, 0x53); })); pon(Linea("\uE749", "Imprimir…", "Ctrl P", hay, delegate { Mandar(h, C, 0x50); })); pon(Raya()); pon(Linea("\uE711", "Cerrar ventana", "Alt F4", hay, delegate { Win.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }));
            }
            else if (id == "edicion")
            {
                pon(Linea("\uE7A7", "Deshacer", "Ctrl Z", hay, delegate { Mandar(h, C, 0x5A); })); pon(Linea("\uE7A6", "Rehacer", "Ctrl Y", hay, delegate { Mandar(h, C, 0x59); })); pon(Raya());
                pon(Linea("\uE8C6", "Cortar", "Ctrl X", hay, delegate { Mandar(h, C, 0x58); })); pon(Linea("\uE8C8", "Copiar", "Ctrl C", hay, delegate { Mandar(h, C, 0x43); })); pon(Linea("\uE77F", "Pegar", "Ctrl V", hay, delegate { Mandar(h, C, 0x56); })); pon(Linea("\uE8B3", "Seleccionar todo", "Ctrl A", hay, delegate { Mandar(h, C, 0x41); })); pon(Raya());
                pon(Linea("\uE721", "Buscar en la ventana", "Ctrl F", hay, delegate { Mandar(h, C, 0x46); })); if (aj.Portapapeles) pon(Linea("\uE81C", "Historial del portapapeles", "Win V", true, delegate { if (hay) Win.AlFrente(h); AbrirPorta(); })); pon(Linea("\uE76E", "Emojis y símbolos", "Win .", hay, delegate { Mandar(h, WIN, 0xBE); }));
            }
            else if (id == "ver")
            {
                pon(Linea("\uE8A3", "Acercar", "Ctrl +", hay, delegate { Mandar(h, C, 0xBB); })); pon(Linea("\uE71F", "Alejar", "Ctrl −", hay, delegate { Mandar(h, C, 0xBD); })); pon(Linea("\uE9A6", "Tamaño real", "Ctrl 0", hay, delegate { Mandar(h, C, 0x30); })); pon(Linea("\uE72C", "Recargar", "F5", hay, delegate { Mandar(h, 0x74); })); pon(Linea("\uE740", "Pantalla completa", "F11", hay, delegate { Mandar(h, 0x7A); })); pon(Raya());
                pon(Linea("\uE7C4", "Todas las ventanas", "Win Tab", true, VerTodas)); pon(Linea("\uE80A", "Mostrar el escritorio", "Win D", true, delegate { Barra.Teclas(WIN, 0x44); })); pon(Linea("\uE74E", "Guardar las ventanas como grupo…", "", true, PedirGrupo)); pon(Raya());
                foreach (string[] q in new[] { new[] { "oscuro", "Tema oscuro" }, new[] { "claro", "Tema claro" }, new[] { "auto", "Tema automático" } }) { string n = q[0]; pon(Op(q[1], aj.Tema == n, delegate { PonerTema(n); })); }
            }
            else if (id == "ir")
            {
                string[][] c = { new[] { "\uE80A", "Escritorio", "shell:Desktop" }, new[] { "\uE8A5", "Documentos", "shell:Personal" }, new[] { "\uE896", "Descargas", "shell:Downloads" }, new[] { "\uE8B9", "Imágenes", "shell:My Pictures" }, new[] { "\uE8D6", "Música", "shell:My Music" }, new[] { "\uE714", "Vídeos", "shell:My Video" }, null, new[] { "\uE7F8", "Este equipo", "shell:MyComputerFolder" }, new[] { "\uE774", "Red", "shell:NetworkPlacesFolder" }, new[] { "\uE74D", "Papelera", "shell:RecycleBinFolder" } };
                foreach (string[] q in c) { if (q == null) { pon(Raya()); continue; } string r = q[2]; pon(Linea(q[0], q[1], "", true, delegate { Abre("explorer.exe", "\"" + r + "\""); })); } pon(Raya()); pon(Recientes()); pon(Linea("\uE721", "Buscar…", "Alt Espacio", true, AbrirBuscar));
            }
            else
            {
                pon(Linea("\uE7C4", "Ver todas las ventanas", "Win Tab", true, VerTodas)); pon(Raya()); pon(Linea("\uE921", "Minimizar", "", hay, delegate { Win.ShowWindow(h, 6); })); pon(Linea("\uE922", hay && Win.IsZoomed(h) ? "Restaurar" : "Maximizar", "", hay, delegate { Win.ShowWindow(h, Win.IsZoomed(h) ? 9 : 3); })); pon(Raya());
                pon(Linea("\uE90C", "Mitad izquierda", "", hay, delegate { Win.Acomodar(h, 0, .5); })); pon(Linea("\uE90D", "Mitad derecha", "", hay, delegate { Win.Acomodar(h, .5, .5); })); pon(Linea("\uE8E3", "Centrar", "", hay, delegate { Win.Acomodar(h, .15, .7); }));
                ToolStripMenuItem te = Linea("", "Tercios", "", hay, delegate { }), cu = Linea("", "Cuartos", "", hay, delegate { }); Action<ToolStripMenuItem, string, int, int, int, int, int, int> parte = delegate(ToolStripMenuItem en, string n, int c0, int c1, int cs, int f0, int f1, int fs) { en.DropDownItems.Add(Op(n, false, delegate { Win.Colocar(h, Parte(Screen.FromHandle(h).WorkingArea, c0, c1, cs, f0, f1, fs)); Win.AlFrente(h); })); };
                parte(te, "Izquierdo", 0, 1, 3, 0, 1, 1); parte(te, "Central", 1, 2, 3, 0, 1, 1); parte(te, "Derecho", 2, 3, 3, 0, 1, 1); parte(te, "Dos a la izquierda", 0, 2, 3, 0, 1, 1); parte(te, "Dos a la derecha", 1, 3, 3, 0, 1, 1);
                parte(cu, "Arriba a la izquierda", 0, 1, 2, 0, 1, 2); parte(cu, "Arriba a la derecha", 1, 2, 2, 0, 1, 2); parte(cu, "Abajo a la izquierda", 0, 1, 2, 1, 2, 2); parte(cu, "Abajo a la derecha", 1, 2, 2, 1, 2, 2); pon(te); pon(cu);
                pon(Raya()); pon(Linea("\uE711", "Cerrar ventana", "Alt F4", hay, delegate { Win.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }));
            }
            MenuVidrio c_ = new MenuVidrio(m.Items, escala); c_.AlLado = delegate(int q) { List<string> l = new List<string> { "logo", "app" }; foreach (string[] x in Superior.Menus) if (s.Tiene(x[0])) l.Add(x[0]); string n = l[(l.IndexOf(id) + q + l.Count) % l.Count]; AbrirMenuDe(s, n); };
            Bajar(s, c_, s.IzquierdaDe(id) + c_.Ancho / 2); ultimoMenu = id;
        }
        public string MenuAbierto { get { return HojaAbierta && hoja.Actual == deArriba ? ultimoMenu : ""; } }
    }

    static partial class Programa
    {
        // Ventana de prueba: apunta en un archivo las teclas que recibe. No usa el portapapeles.
        static void VentanaConTeclas(string f)
        {
            Win.SetProcessDpiAwarenessContext((IntPtr)(-4)); Rectangle m = Screen.PrimaryScreen.WorkingArea; Form v = new Form(); v.Text = "Prueba de teclas"; v.KeyPreview = true; v.StartPosition = FormStartPosition.Manual; v.Bounds = new Rectangle(m.X + m.Width / 2 - 300, m.Y + m.Height / 2 - 200, 600, 400);
            v.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode != Keys.ControlKey) File.AppendAllText(f, e.KeyData + ";"); }; Timer t = new Timer(); t.Interval = 60000; t.Tick += delegate { v.Close(); }; t.Start(); Application.Run(v);
        }
        static void PruebaMenus(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; Process p = null; string teclas = Path.Combine(dir, "teclas.txt"); Ajustes a_ = d.AjustesDe;
            Superior s = d.SuperiorDe; Action<string> clic = delegate(string id) { h.Mover(h.Sitio(id)); h.Pulsar(); h.Levantar(MouseButtons.Left); }; Action<string> foto = delegate(string n) { h.Cuadro(Path.Combine(dir, n + ".png")); }; Func<string> van = delegate { return File.Exists(teclas) ? File.ReadAllText(teclas) : "ninguna"; };
            en(5500, delegate { p = Process.Start(Application.ExecutablePath, "--teclado \"" + teclas + "\""); }); en(2200, delegate { Win.AlFrente(p.MainWindowHandle); });
            en(700, delegate { a_.NoMolestar = a_.Noche = true; s.Cuadro(null); s.Clic("archivo"); }); en(600, delegate { s.Cuadro(Path.Combine(dir, "barra.png")); foto("archivo"); log.AppendLine("Clic en Archivo: abierto <" + d.MenuAbierto + ">"); });
            foreach (string q in new[] { "edicion", "ver", "ir", "ventana", "app" }) { string n = q; en(350, delegate { s.Mover(s.Sitio(n)); }); en(450, delegate { foto(n); log.AppendLine("Pasar a " + n + ": abierto <" + d.MenuAbierto + ">"); }); }
            en(300, delegate { h.Actual.Tecla(Keys.Right); }); en(400, delegate { log.AppendLine("Flecha derecha: <" + d.MenuAbierto + ">"); h.Actual.Tecla(Keys.Left); h.Actual.Tecla(Keys.Left); }); en(400, delegate { log.AppendLine("Dos a la izquierda: <" + d.MenuAbierto + ">"); });
            en(300, delegate { h.Cerrar(); }); en(400, delegate { log.AppendLine("Cerrado: <" + d.MenuAbierto + ">"); s.Clic("edicion"); }); en(600, delegate { clic("linea6"); }); en(900, delegate { log.AppendLine("Seleccionar todo: la ventana recibe <" + van() + ">"); s.Clic("ver"); }); en(600, delegate { clic("linea0"); });
            en(900, delegate { log.AppendLine("Acercar: <" + van() + ">"); s.Clic("ventana"); }); en(600, delegate { clic("linea5"); }); en(900, delegate { Win.RECT r; Win.GetWindowRect(p.MainWindowHandle, out r); log.AppendLine("Mitad izquierda: " + r.L + " a " + r.R); s.Clic("modo-noche"); }); en(700, delegate { log.AppendLine("Icono de luz nocturna abre Más: " + (h.Abierta && h.Actual == d.RapidosDe)); h.Cerrar(); });
            en(500, delegate { a_.NoMolestar = a_.Noche = false; s.Clic("buscar"); }); en(600, delegate { log.AppendLine("Lupa abre la búsqueda: " + (h.Abierta && h.Actual == d.BuscaDe)); h.Cerrar(); s.Clic("logo"); }); en(600, delegate { foto("logo"); h.Cerrar(); p.CloseMainWindow(); });
            en(700, delegate { Win.AlFrente(Barra.Ventana); }); en(900, delegate { File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}