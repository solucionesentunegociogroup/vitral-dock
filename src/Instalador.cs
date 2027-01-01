using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalador de Vitral Dock")]
[assembly: AssemblyProduct("Vitral Dock")]
[assembly: AssemblyCompany("Soluciones en tu Negocio")]
[assembly: AssemblyCopyright("Creado por Soluciones en tu Negocio. Licencia MIT.")]
[assembly: AssemblyVersion("0.27.1.0")]

namespace VitralInstalador
{
    // Instala solo para esta persona: sin permisos de administrador y sin descargar nada.
    static class Obra
    {
        public const string Nombre = "Vitral Dock"; public static string Prueba; // Prueba: carpeta aislada que sustituye a las del sistema.
        static string Clave { get { return Prueba == null ? "VitralDock" : "VitralDock-Prueba"; } }
        const string Lista = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";
        static string De(Environment.SpecialFolder f, string prueba) { return Prueba == null ? Environment.GetFolderPath(f) : Path.Combine(Prueba, prueba); }
        public static string Carpeta { get { return Prueba == null ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Nombre) : Path.Combine(Prueba, Nombre); } }
        public static string Exe { get { return Path.Combine(Carpeta, "VitralDock.exe"); } }
        static string EnMenu { get { return Path.Combine(De(Environment.SpecialFolder.Programs, "menu"), Nombre + ".lnk"); } }
        static string EnEscritorio { get { return Path.Combine(De(Environment.SpecialFolder.DesktopDirectory, "escritorio"), Nombre + ".lnk"); } }
        public static bool Instalado { get { return File.Exists(Exe); } }
        public static bool HayEscritorio { get { return File.Exists(EnEscritorio); } }
        public static bool HayInicio { get { return string.Equals(Vitral.Inicio.De(Clave), Exe, StringComparison.OrdinalIgnoreCase); } }
        static readonly string[] Archivos = { "VitralDock.exe", "LEEME.md", "LICENCIA.txt" };

        static void Extraer(string recurso, string destino)
        {
            string nuevo = destino + ".nuevo";
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(recurso)) using (FileStream f = File.Create(nuevo)) s.CopyTo(f);
            if (File.Exists(destino)) File.Delete(destino); File.Move(nuevo, destino);
        }
        static void Acceso(string lnk)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(lnk)); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic l = sh.CreateShortcut(lnk);
            l.TargetPath = Exe; l.WorkingDirectory = Carpeta; l.Description = "Dock de vidrio para Windows"; l.Save();
        }
        // Pide al dock que se cierre. Si no responde lo termina, y su vigilante devuelve la barra de tareas.
        public static bool Abierto { get { return Process.GetProcessesByName("VitralDock").Length > 0; } }
        public static void Cerrar()
        {
            EventWaitHandle o; if (EventWaitHandle.TryOpenExisting("VitralDock-Cerrar", out o)) using (o) o.Set();
            for (int i = 0; i < 60 && Abierto; i++) Thread.Sleep(100); if (!Abierto) return;
            List<Process> l = new List<Process>(Process.GetProcessesByName("VitralDock")); l.Sort(delegate(Process a, Process b) { return a.StartTime.CompareTo(b.StartTime); });
            foreach (Process p in l) try { if (!p.HasExited) { p.Kill(); p.WaitForExit(3000); Thread.Sleep(1200); } } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            if (Abierto) throw new IOException("Vitral Dock sigue abierto. Ciérralo y vuelve a intentarlo.");
        }
        public static void Instalar(bool inicio, bool escritorio)
        {
            Cerrar(); Directory.CreateDirectory(Carpeta);
            foreach (string a in Archivos) Extraer(a, Path.Combine(Carpeta, a));
            string quitar = Path.Combine(Carpeta, "Desinstalar.exe"), yo = Application.ExecutablePath; if (!string.Equals(quitar, yo, StringComparison.OrdinalIgnoreCase)) File.Copy(yo, quitar, true);
            Acceso(EnMenu); if (escritorio) Acceso(EnEscritorio); else File.Delete2(EnEscritorio);
            if (inicio) Vitral.Inicio.Poner(Clave, Exe); else if (HayInicio) Vitral.Inicio.Quitar(Clave);
            string orden = "\"" + quitar + "\" --desinstalar" + (Prueba == null ? "" : " --prueba \"" + Prueba + "\""); long kb = 0; foreach (string f in Directory.GetFiles(Carpeta)) kb += new FileInfo(f).Length / 1024;
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Lista + Clave))
            {
                k.SetValue("DisplayName", Nombre); k.SetValue("DisplayVersion", Version(Exe)); k.SetValue("Publisher", "Soluciones en tu Negocio"); k.SetValue("DisplayIcon", Exe); k.SetValue("InstallLocation", Carpeta);
                k.SetValue("UninstallString", orden); k.SetValue("QuietUninstallString", orden + " --silencioso"); k.SetValue("EstimatedSize", (int)kb, RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }
        public static string Version(string f) { FileVersionInfo v = FileVersionInfo.GetVersionInfo(f); return v.FileMajorPart + "." + v.FileMinorPart + "." + v.FileBuildPart; }
        public static void Abrir() { ProcessStartInfo i = new ProcessStartInfo(Exe); i.WorkingDirectory = Carpeta; i.UseShellExecute = false; Process.Start(i); }

        // Solo borra lo que puso el instalador o creo el dock. Si hay algo mas en la carpeta, se queda.
        public static void Desinstalar(bool ajustes)
        {
            Cerrar(); if (File.Exists(Exe)) { ProcessStartInfo i = new ProcessStartInfo(Exe, "--recuperar"); i.UseShellExecute = false; using (Process p = Process.Start(i)) p.WaitForExit(5000); }
            File.Delete2(EnMenu); File.Delete2(EnEscritorio);
            if (HayInicio) Vitral.Inicio.Quitar(Clave); if (Prueba == null) Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\*\shell\VitralPortal", false);
            foreach (string a in Archivos) File.Delete2(Path.Combine(Carpeta, a)); File.Delete2(Path.Combine(Carpeta, "arranque.perf"));
            if (ajustes)
            {
                foreach (string a in new[] { "ajustes.ini", "uso.ini", "panel.ini", "pendientes.txt", "citas.txt", "portapapeles.dat", "error.txt" }) foreach (string z in new[] { "", ".antes", ".nuevo" }) File.Delete2(Path.Combine(Carpeta, a + z));
                string c = Path.Combine(Carpeta, "anclados"); if (Directory.Exists(c)) { foreach (string f in Directory.GetFiles(c, "*.lnk")) File.Delete2(f); Vaciar(c); }
            }
            // Un programa abierto no se puede borrar, pero si mover: se aparta a la carpeta temporal, que Windows limpia.
            string quitar = Path.Combine(Carpeta, "Desinstalar.exe");
            if (File.Exists(quitar)) try { if (string.Equals(quitar, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) File.Move(quitar, Path.Combine(Path.GetTempPath(), "VitralDock-" + Guid.NewGuid().ToString("N") + ".tmp")); else File.Delete2(quitar); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            Vaciar(Carpeta); Registry.CurrentUser.DeleteSubKeyTree(Lista + Clave, false);
        }
        static void Vaciar(string c) { if (Directory.Exists(c) && Directory.GetFileSystemEntries(c).Length == 0) try { Directory.Delete(c); } catch (IOException) { } }
        static class File
        {
            public static bool Exists(string f) { return System.IO.File.Exists(f); }
            public static FileStream Create(string f) { return System.IO.File.Create(f); }
            public static void Delete(string f) { System.IO.File.Delete(f); }
            public static void Delete2(string f) { if (System.IO.File.Exists(f)) System.IO.File.Delete(f); }
            public static void Move(string a, string b) { System.IO.File.Move(a, b); }
            public static void Copy(string a, string b, bool c) { System.IO.File.Copy(a, b, c); }
        }
    }

    sealed class Ventana : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        readonly float k; readonly bool quitar; readonly Label titulo = new Label(), texto = new Label(), firma = new Label(); readonly CheckBox uno = new CheckBox(), dos = new CheckBox(); readonly Button si = new Button(), no = new Button(); bool hecho; readonly Bitmap logo;
        int E(double v) { return (int)Math.Round(v * k); }
        public Ventana(bool quitar)
        {
            this.quitar = quitar; using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
            Text = quitar ? "Desinstalar Vitral Dock" : "Instalar Vitral Dock"; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); logo = Logo();
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(E(520), E(330)); DoubleBuffered = true; ForeColor = Color.White;
            int t = 1; DwmSetWindowAttribute(Handle, 20, ref t, 4); t = 0x2A1C17; DwmSetWindowAttribute(Handle, 35, ref t, 4);
            bool ya = Obra.Instalado; Poner(firma, 9, 24, 270, 196, 36); firma.Text = "Creado por\nSoluciones en tu Negocio"; firma.ForeColor = Color.FromArgb(190, 196, 214); Poner(titulo, 21, 156, 34, 334, 38); Poner(texto, 10.5, 158, 76, 334, 74); titulo.Text = quitar ? "Desinstalar Vitral Dock" : ya ? "Actualizar Vitral Dock" : "Vitral Dock";
            texto.Text = quitar ? "Se cerrará el dock y volverá la barra de tareas de Windows." : ya ? "Se conservan tus ajustes y tus aplicaciones ancladas." : "Dock de vidrio gratuito para Windows. Se instala solo para ti, sin permisos de administrador.";
            Marca(uno, 168, quitar ? "Borrar también mis ajustes y aplicaciones ancladas" : "Abrirlo lo primero al iniciar Windows", !quitar && (Obra.HayInicio || !ya)); Marca(dos, 202, "Acceso directo en el escritorio", !quitar && Obra.HayEscritorio); dos.Visible = !quitar;
            Boton(si, 370, quitar ? "Desinstalar" : ya ? "Actualizar" : "Instalar", quitar ? Color.FromArgb(200, 60, 60) : Color.FromArgb(10, 122, 255)); Boton(no, 226, "Cancelar", Color.FromArgb(58, 66, 86)); no.Click += delegate { Close(); }; si.Click += delegate { Hacer(); }; AcceptButton = si; CancelButton = no;
        }
        // El primer tamano del icono es un PNG de 256 puntos.
        static Bitmap Logo()
        {
            MemoryStream m = new MemoryStream(); using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("vitral.ico")) s.CopyTo(m);
            byte[] d = m.ToArray(); return new Bitmap(new MemoryStream(d, BitConverter.ToInt32(d, 18), BitConverter.ToInt32(d, 14)));
        }
        void Poner(Label l, double tam, int x, int y, int w, int h) { l.Font = new Font(tam > 15 ? "Segoe UI Semibold" : "Segoe UI", (float)tam); l.SetBounds(E(x), E(y), E(w), E(h)); l.BackColor = Color.Transparent; Controls.Add(l); }
        void Marca(CheckBox c, int y, string t, bool v) { c.Text = t; c.Checked = v; c.Font = new Font("Segoe UI", 10.5f); c.SetBounds(E(160), E(y), E(340), E(28)); c.BackColor = Color.Transparent; Controls.Add(c); }
        void Boton(Button b, int x, string t, Color c) { b.Text = t; b.SetBounds(E(x), E(268), E(126), E(38)); b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.BackColor = c; b.FlatAppearance.BorderColor = c; b.Font = new Font("Segoe UI Semibold", 10.5f); using (GraphicsPath p = Redondo(new Rectangle(0, 0, b.Width, b.Height), E(12))) b.Region = new Region(p); Controls.Add(b); }
        static GraphicsPath Redondo(Rectangle r, int a) { GraphicsPath p = new GraphicsPath(); a *= 2; p.AddArc(r.X, r.Y, a, a, 180, 90); p.AddArc(r.Right - a, r.Y, a, a, 270, 90); p.AddArc(r.Right - a, r.Bottom - a, a, a, 0, 90); p.AddArc(r.X, r.Bottom - a, a, a, 90, 90); p.CloseFigure(); return p; }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics; using (LinearGradientBrush b = new LinearGradientBrush(ClientRectangle, Color.FromArgb(23, 28, 42), Color.FromArgb(38, 30, 58), 35f)) g.FillRectangle(b, ClientRectangle);
            if (logo != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(logo, new Rectangle(E(30), E(34), E(96), E(96))); }
            using (Pen p = new Pen(Color.FromArgb(40, 255, 255, 255))) g.DrawLine(p, E(24), E(248), ClientSize.Width - E(24), E(248));
        }
        void Hacer()
        {
            if (hecho) { try { Obra.Abrir(); } catch (Exception x) { MessageBox.Show(x.Message, Text); } Close(); return; }
            si.Enabled = no.Enabled = uno.Enabled = dos.Enabled = false; texto.Text = quitar ? "Desinstalando…" : "Instalando…"; Refresh(); bool a = uno.Checked, b = dos.Checked;
            Thread h = new Thread(delegate()
            {
                string mal = null; try { if (quitar) Obra.Desinstalar(a); else Obra.Instalar(a, b); } catch (Exception x) { mal = x.Message; }
                BeginInvoke((Action)delegate { Fin(mal); });
            });
            h.SetApartmentState(ApartmentState.STA); h.IsBackground = false; h.Start();
        }
        void Fin(string mal)
        {
            no.Enabled = true; if (mal != null) { titulo.Text = "No se pudo terminar"; texto.Text = mal; si.Text = "Reintentar"; si.Enabled = uno.Enabled = dos.Enabled = true; return; }
            uno.Visible = dos.Visible = false; no.Text = "Cerrar"; hecho = true; titulo.Text = quitar ? "Desinstalado" : "Listo";
            texto.Text = quitar ? "La barra de tareas de Windows vuelve a estar en su sitio." : "Vitral Dock está instalado. Al abrirlo sustituye la barra de tareas; al cerrarlo, la barra vuelve."; si.Visible = !quitar; si.Enabled = true; si.Text = "Abrir";
        }
        public void Foto(string f) { Show(); Refresh(); Application.DoEvents(); using (Bitmap b = new Bitmap(Width, Height)) { DrawToBitmap(b, new Rectangle(0, 0, Width, Height)); b.Save(f); } Close(); }
    }

    static class Programa
    {
        [STAThread]
        static int Main(string[] args)
        {
            List<string> a = new List<string>(args); int i = a.IndexOf("--prueba"); if (i >= 0 && i + 1 < a.Count) Obra.Prueba = Path.GetFullPath(a[i + 1]);
            bool quitar = a.Contains("--desinstalar"); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            if (a.Contains("--silencioso"))
                try { if (quitar) Obra.Desinstalar(a.Contains("--borrar-ajustes")); else { Obra.Instalar(a.Contains("--inicio") || Obra.HayInicio, a.Contains("--escritorio") || Obra.HayEscritorio); if (a.Contains("--abrir")) Obra.Abrir(); } return 0; }
                catch (Exception x) { Console.Error.WriteLine(x.Message); if (!quitar && a.Contains("--abrir") && Obra.Instalado && !Obra.Abierto) try { Obra.Abrir(); } catch (Exception) { } return 1; } // Si falla al actualizar, vuelve la version que habia.
            i = a.IndexOf("--foto"); if (i >= 0) { new Ventana(quitar).Foto(a[i + 1]); return 0; }
            Application.Run(new Ventana(quitar)); return 0;
        }
    }
}