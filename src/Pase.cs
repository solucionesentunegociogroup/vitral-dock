using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DockPropio
{
    // La presentacion de fondos de Windows. Las versiones con fondos en movimiento (hasta la 0.26.5) la pausaban pidiendo que cambiara cada 24 dias: aqui se le devuelve su tiempo.
    static class Pase
    {
        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFondos { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); void k(); [PreserveSig] int Poner(int azar, uint cada); [PreserveSig] int Leer(out int azar, out uint cada); void l(); [PreserveSig] int Estado(out int e); }
        [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class Fondos { }
        public const uint Quieto = 0x7FFFFFFF; public static bool Ficticio; public static uint Falso = Quieto; // En las pruebas no se toca la de verdad.
        static void Leer(out int azar, out uint cada) { azar = 1; cada = Falso; if (Ficticio) return; IFondos f = (IFondos)new Fondos(); try { f.Leer(out azar, out cada); } finally { Marshal.ReleaseComObject(f); } }
        static void Poner(int azar, uint cada) { if (Ficticio) { Falso = cada; return; } IFondos f = (IFondos)new Fondos(); try { f.Poner(azar, cada); } finally { Marshal.ReleaseComObject(f); } }
        public static void Devolver(Ajustes aj)
        {
            if (aj.PaseAntes == 0) return;
            try { int azar; uint cada; Leer(out azar, out cada); if (cada == Quieto) Poner(azar, aj.PaseAntes); aj.PaseAntes = 0; aj.Guardar(); } // Si la persona puso otro tiempo entretanto, manda el suyo.
            catch (Exception) { }
        }
        public static void Reponer(string dir) { if (File.Exists(Path.Combine(dir, "ajustes.ini"))) Devolver(new Ajustes(dir)); }
    }

    static partial class Programa
    {
        // Quien venga de una version con fondos en movimiento recupera el cambio de fondos de Windows.
        static void PruebaPase(Dock d, string dir)
        {
            Directory.CreateDirectory(dir); StringBuilder log = new StringBuilder(); string aqui = AppDomain.CurrentDomain.BaseDirectory; Action<bool, string> di = delegate(bool b, string s) { log.AppendLine((b ? "Bien" : "MAL") + ", " + s); };
            di(Pase.Ficticio, "no se toca el de verdad"); Ajustes a = new Ajustes(aqui); a.PaseAntes = 600000; a.Guardar(); Pase.Falso = Pase.Quieto; Pase.Devolver(new Ajustes(aqui)); di(Pase.Falso == 600000 && new Ajustes(aqui).PaseAntes == 0, "pausado: vuelve a su tiempo y se olvida");
            a.PaseAntes = 600000; a.Guardar(); Pase.Falso = 1800000; Pase.Devolver(new Ajustes(aqui)); di(Pase.Falso == 1800000 && new Ajustes(aqui).PaseAntes == 0, "si la persona puso otro, manda el suyo");
            Pase.Falso = Pase.Quieto; Pase.Devolver(new Ajustes(aqui)); di(Pase.Falso == Pase.Quieto, "sin nada apuntado no se toca");
            File.WriteAllText(Path.Combine(dir, "datos.txt"), log.ToString()); d.Despedir();
        }
    }
}