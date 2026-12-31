using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    static class Residuos
    {
        [StructLayout(LayoutKind.Sequential)] struct Dato { public int N; public long Peso, Cuantos; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Orden { public IntPtr H; public uint Que; public string De, A; public ushort F; public bool Cortada; public IntPtr M; public string Titulo; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string r, ref Dato d);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr h, string r, uint f);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref Orden o);
        public static bool Leer(out long cuantos, out long peso) { Dato d = new Dato(); d.N = Marshal.SizeOf(typeof(Dato)); int hr = SHQueryRecycleBin(null, ref d); cuantos = d.Cuantos; peso = d.Peso; return hr >= 0; }
        public static bool Vaciar() { return SHEmptyRecycleBin(IntPtr.Zero, null, 7) >= 0; }
        // A la papelera, no borrados. Si algo no cabe en ella o esta en una unidad sin papelera, Windows pregunta antes.
        public static bool Tirar(string[] l) { Orden o = new Orden(); o.Que = 3; o.De = string.Join("\0", l) + "\0\0"; o.F = 0x40 | 0x10 | 0x4 | 0x4000; return SHFileOperation(ref o) == 0 && !o.Cortada; }
        // Una papelera de vidrio; llena, asoman papeles.
        public static Bitmap Dibujo(bool llena)
        {
            using (Bitmap b = new Bitmap(256, 256, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    if (llena) foreach (float[] p in new[] { new float[] { 88, 26, -16, 255, 206, 92 }, new float[] { 168, 30, 20, 112, 208, 178 }, new float[] { 128, 12, 6, 255, 142, 122 } })
                    { GraphicsState s = g.Save(); g.TranslateTransform(p[0], p[1] + 40); g.RotateTransform(p[2]); using (GraphicsPath f = new GraphicsPath()) { f.AddPolygon(new[] { new Point(-34, -34), new Point(-6, -42), new Point(30, -34), new Point(38, 2), new Point(26, 40), new Point(-30, 42), new Point(-40, 6) }); using (LinearGradientBrush q = new LinearGradientBrush(new Point(-40, -44), new Point(40, 44), Color.FromArgb((int)p[3], (int)p[4], (int)p[5]), Color.FromArgb((int)(p[3] * .82f), (int)(p[4] * .82f), (int)(p[5] * .82f)))) g.FillPath(q, f); using (Pen q = new Pen(Color.FromArgb(120, 255, 255, 255), 4)) { g.DrawLine(q, -30, -20, 4, 6); g.DrawLine(q, 4, 6, 30, -16); } } g.Restore(s); }
                    using (GraphicsPath c = new GraphicsPath())
                    {
                        c.AddLine(40, 72, 216, 72); c.AddLine(216, 72, 196, 214); c.AddArc(164, 196, 34, 34, 0, 90); c.AddLine(176, 230, 80, 230); c.AddArc(58, 196, 34, 34, 90, 90); c.CloseFigure();
                        using (LinearGradientBrush q = new LinearGradientBrush(new Point(30, 70), new Point(226, 232), Color.FromArgb(238, 158, 190, 224), Color.FromArgb(246, 72, 104, 152))) g.FillPath(q, c); using (Pen q = new Pen(Color.FromArgb(120, 255, 255, 255), 5)) g.DrawPath(q, c);
                    }
                    using (Pen q = new Pen(Color.FromArgb(150, 255, 255, 255), 9)) { q.StartCap = q.EndCap = LineCap.Round; g.DrawLine(q, 88, 102, 96, 200); g.DrawLine(q, 128, 102, 128, 200); g.DrawLine(q, 168, 102, 160, 200); }
                    using (Pen q = new Pen(Color.FromArgb(255, 206, 222, 242), 17)) { q.StartCap = q.EndCap = LineCap.Round; g.DrawLine(q, 34, 72, 222, 72); }
                }
                return Placa.Hacer(b);
            }
        }
    }

    // Los documentos que Windows recuerda de cada aplicacion: los mismos que salen en su lista de saltos.
    unsafe static class Documentos
    {
        static readonly string[][] raices = { new[] { @"C:\Windows\System32", "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}" }, new[] { @"C:\Windows", "{F38BF404-1D43-42F2-9305-67DE0B28FC23}" }, new[] { "PF86", "{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}" }, new[] { "PF", "{6D809377-6AF0-444B-8957-A3773F02200E}" } };
        // Los programas de siempre no declaran nombre: Windows usa su ruta, con la carpeta cambiada por su identificador.
        public static List<string> Nombres(string aumid, string exe)
        {
            List<string> l = new List<string>(); if (aumid != "") l.Add(aumid); if (exe == "" || exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) return l;
            foreach (string[] r in raices) { string c = r[0] == "PF" ? Environment.GetEnvironmentVariable("ProgramW6432") ?? "" : r[0] == "PF86" ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) : r[0].Replace(@"C:\Windows", Environment.GetFolderPath(Environment.SpecialFolder.Windows)); if (c != "" && exe.StartsWith(c + "\\", StringComparison.OrdinalIgnoreCase)) { l.Add(r[1] + exe.Substring(c.Length)); break; } }
            l.Add(exe); return l;
        }
        public static List<string> De(string id, int max)
        {
            List<string> r = new List<string>(); IntPtr d = IntPtr.Zero, l = IntPtr.Zero, x = IntPtr.Zero;
            try
            {
                object o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("86bec222-30f2-47e0-9f25-60d11cd75c28"))); IntPtr u = Marshal.GetIUnknownForObject(o); d = Com.Como(u, "3c594f9f-9f30-47a1-979a-c9e83d3d0a06"); Marshal.Release(u); Marshal.ReleaseComObject(o);
                fixed (char* s = id) if (Com.L(d, 3, (long)s) < 0) return r; Guid g = new Guid("92CA9DCD-5622-4bba-A805-5E9F541BD8C9"), i = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"); if (Com.L(d, 4, 0, max * 3, (long)&g, (long)&x) < 0) return r; l = x; int n = 0; Com.L(l, 3, (long)&n);
                for (int k = 0; k < n && r.Count < max; k++) { if (Com.L(l, 4, k, (long)&i, (long)&x) < 0) continue; IntPtr p = IntPtr.Zero; if (Com.L(x, 5, unchecked((long)0xFFFFFFFF80058000), (long)&p) >= 0) { string f = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); if (f.Length > 3 && (File.Exists(f) || Directory.Exists(f)) && !r.Contains(f)) r.Add(f); } Com.Soltar(ref x); }
            }
            catch (Exception) { }
            finally { Com.Soltar(ref l); Com.Soltar(ref d); } return r;
        }
        public static List<string> De(string aumid, string exe, int max) { foreach (string s in Nombres(aumid, exe)) { List<string> l = De(s, max); if (l.Count > 0) return l; } return new List<string>(); }
    }

    sealed partial class Dock
    {
        App papelera; long tirados = -1, pesoTirado; bool leyendoP; readonly System.Windows.Forms.Timer ojoP = new System.Windows.Forms.Timer(); public Func<string[], bool> Tirar = Residuos.Tirar; public Func<bool> VaciarP = Residuos.Vaciar; public long Tirados { get { return tirados; } }
        void PrepararPapelera()
        {
            papelera = Fijo("Papelera", delegate { Abre("explorer.exe", "shell:RecycleBinFolder"); }); papelera.Anclada = false; papelera.Aparece.Fijar(0); PintarPapelera(false); ojoP.Interval = 6000; ojoP.Tick += delegate { MirarPapelera(); }; PonerPapelera();
        }
        void PintarPapelera(bool llena) { Grafico.Soltar(ref papelera.Icono); using (Bitmap b = Residuos.Dibujo(llena)) { papelera.Icono = g.DesdeImagen(b); papelera.Tono = Placa.Tono(b); } }
        void PonerPapelera() { bool esta = apps.Contains(papelera); if (aj.Papelera && !esta) { papelera.Saliendo = false; apps.Add(papelera); Recolocar(); } else if (!aj.Papelera && esta) { apps.Remove(papelera); papelera.Aparece.Fijar(0); Recolocar(); } if (aj.Papelera) { ojoP.Start(); MirarPapelera(); } else ojoP.Stop(); Despertar(); }
        // Siempre la ultima, tambien cuando se abre una aplicacion nueva.
        void PapeleraAlFinal() { if (papelera == null) return; int i = apps.IndexOf(papelera); if (i >= 0 && i < apps.Count - 1) { apps.RemoveAt(i); apps.Add(papelera); } }
        void MirarPapelera()
        {
            if (leyendoP || cerrando || oculto.Meta == 1) return; leyendoP = true; ThreadPool.QueueUserWorkItem(delegate { long n, p; bool bien = Residuos.Leer(out n, out p); AlVolver(delegate { leyendoP = false; if (bien) Tirado(n, p); }); });
        }
        public void Tirado(long n, long p)
        {
            bool cambia = (n > 0) != (tirados > 0); pesoTirado = p; if (n == tirados) return; tirados = n; if (cambia) PintarPapelera(n > 0); papelera.Nombre = n == 0 ? "Papelera vacía" : "Papelera: " + n + (n == 1 ? " elemento" : " elementos"); textoDe = null; Despertar();
        }
        static string Peso(long b) { return b < 1048576 ? Math.Max(1, b / 1024) + " KB" : b < 1073741824 ? (b / 1048576.0).ToString("0") + " MB" : (b / 1073741824.0).ToString("0.0") + " GB"; }
        // Vaciar pide un segundo clic, porque no se puede deshacer.
        void MenuPapelera()
        {
            menu.Items.Add(Linea("\uE8B7", "Abrir la papelera", "", true, papelera.Accion)); ToolStripMenuItem v = Linea("\uE74D", "Vaciar…", tirados > 0 ? Peso(pesoTirado) : "", tirados > 0, delegate { });
            v.DropDownItems.Add(Op("Borrar para siempre " + tirados + (tirados == 1 ? " elemento" : " elementos"), false, delegate { ThreadPool.QueueUserWorkItem(delegate { bool bien = VaciarP(); AlVolver(delegate { MirarPapelera(); if (!bien) Decir("No se pudo vaciar la papelera", "Puede que algún archivo esté en uso."); }); }); })); menu.Items.Add(v);
            menu.Items.Add(new ToolStripSeparator()); menu.Items.Add(Op("Quitar del dock", false, delegate { aj.Papelera = false; aj.Guardar(); PonerPapelera(); }));
        }
        bool SobrePapelera(Point p) { return papelera != null && apps.Contains(papelera) && Bajo(p) == papelera; }
        public void AlaPapelera(string[] fs)
        {
            Impulso(papelera); Despertar(); Thread t = new Thread(delegate() { bool bien = false; try { bien = Tirar(fs); } catch (Exception) { } AlVolver(delegate { MirarPapelera(); if (!bien) Decir("No se movió a la papelera", fs.Length == 1 ? Path.GetFileName(fs[0]) : "Se quedaron algunos archivos en su sitio."); }); }); t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
        }
        // Los ultimos documentos de la aplicacion, arriba del todo de su menu.
        void PonerDocumentos(App a)
        {
            if (!aj.Documentos) return; List<string> l = Documentos.De(a.Aumid, a.Exe, 8); if (l.Count == 0) return; ToolStripMenuItem r = Linea("\uE823", "Documentos recientes", "", true, delegate { }); bool ex = a.Exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase);
            foreach (string q in l) { string f = q; r.DropDownItems.Add(Op(Corto(Path.GetFileName(f.TrimEnd('\\')) == "" ? f : Path.GetFileName(f.TrimEnd('\\')), 46), false, delegate { if (Directory.Exists(f)) Abre("explorer.exe", "\"" + f + "\""); else if (a.Exe != "" && !ex && File.Exists(a.Exe) && a.Exe.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) < 0) Abre(a.Exe, "\"" + f + "\""); else Abre(f, ""); })); }
            menu.Items.Add(r); menu.Items.Add(new ToolStripSeparator());
        }
    }

    static partial class Programa
    {
        // Ni vacia ni llena la papelera de la persona: solo la cuenta, y lo demas se finge. Los recientes se cuentan sin apuntar nombres.
        static void PruebaPapelera(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); List<KeyValuePair<int, Action>> pasos = new List<KeyValuePair<int, Action>>(); Action<int, Action> en = delegate(int ms, Action a) { pasos.Add(new KeyValuePair<int, Action>(ms, a)); }; Hoja h = d.HojaDe; string pedido = "nada"; d.Tirar = delegate(string[] l) { pedido = "tirar " + l.Length; return true; }; d.VaciarP = delegate { pedido = "vaciar"; return true; }; long antes = 0, peso; System.Diagnostics.Process p = null;
            Action<string> clic = delegate(string id) { h.Cuadro(null); h.Mover(h.Sitio(id)); h.Cuadro(null); h.Pulsar(); h.Levantar(MouseButtons.Left); }; Func<string> ultima = delegate { return d.Iconos[d.Iconos.Count - 1].Nombre.StartsWith("Papelera") ? "la papelera" : d.Iconos[d.Iconos.Count - 1].Nombre; };
            en(5500, delegate { Residuos.Leer(out antes, out peso); log.AppendLine("Cuenta igual que Windows: " + (d.Tirados == antes) + ", la última del dock es " + ultima()); d.Tirado(0, 0); }); en(900, delegate { d.Cuadro(Path.Combine(dir, "vacia.png")); d.Tirado(3, 5242880); }); en(900, delegate { d.Mover(d.CentroDe(d.Cuantas - 1)); }); en(700, delegate { d.Cuadro(Path.Combine(dir, "llena.png")); d.Menu(d.Iconos[d.Cuantas - 1]); });
            en(800, delegate { h.Cuadro(Path.Combine(dir, "menu.png")); clic("linea1"); }); en(700, delegate { h.Cuadro(Path.Combine(dir, "vaciar.png")); log.AppendLine("Un clic en Vaciar no vacía: " + pedido); clic("linea2"); }); en(800, delegate { log.AppendLine("El segundo: " + pedido); h.Cerrar(); d.Salir(); d.AlaPapelera(new[] { "a", "b" }); }); en(900, delegate { log.AppendLine("Soltar dos: " + pedido); p = System.Diagnostics.Process.Start("charmap.exe"); });
            en(2200, delegate { log.AppendLine("Con otra aplicación abierta, la última es " + ultima()); d.Cuadro(Path.Combine(dir, "con-otra.png")); p.CloseMainWindow(); int con = 0, n = 0; System.Diagnostics.Stopwatch r = System.Diagnostics.Stopwatch.StartNew(); long peor = 0; foreach (App a in d.Iconos) if (a.Accion == null && a.Dentro == null && a.Grupo == null) { long t = r.ElapsedMilliseconds; int k = Documentos.De(a.Aumid, a.Exe, 8).Count; peor = Math.Max(peor, r.ElapsedMilliseconds - t); n++; if (k > 0) con++; } log.AppendLine("Aplicaciones del dock " + n + ", con documentos recientes " + con + ", la que más tarda " + peor + " ms"); });
            en(1200, delegate { App a = d.Iconos.Find(delegate(App q) { return q.Accion == null && q.Dentro == null && q.Grupo == null && Documentos.De(q.Aumid, q.Exe, 8).Count > 0; }); if (a == null) { log.AppendLine("Ninguna tiene recientes, no se prueba su menú"); return; } d.Menu(a); }); en(800, delegate { log.AppendLine("Menú con recientes: abierto " + h.Abierta); h.Cerrar(); long n; Residuos.Leer(out n, out peso); log.AppendLine("La papelera de verdad sigue igual: " + (n == antes)); File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir(); }); Correr(pasos, log, dir);
        }
    }
}
