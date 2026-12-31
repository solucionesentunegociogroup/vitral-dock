using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Vitral
{
    // Abrirse al iniciar sesion. Una tarea de Windows sale en cuanto entra la persona; la lista habitual espera su turno detras.
    // Si no se puede crear la tarea se usa esa lista. Lo comparten el dock y el instalador.
    static class Inicio
    {
        const string Lista = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static dynamic Tareas() { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); s.Connect(); return s.GetFolder("\\"); }
        // El programa que se abre, o vacio si ninguno.
        public static string De(string clave)
        {
            try { dynamic t = Tareas().GetTask(clave); if ((bool)t.Enabled) return (string)t.Definition.Actions.Item(1).Path ?? ""; } catch (Exception) { } // No hay tarea.
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Lista)) return k == null ? "" : (k.GetValue(clave) as string ?? "").Replace("--inicio", "").Trim().Trim('"');
        }
        public static bool EsTarea(string clave) { try { return (bool)Tareas().GetTask(clave).Enabled; } catch (Exception) { return false; } }
        static void DeLista(string clave) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Lista)) k.DeleteValue(clave, false); }
        public static void Poner(string clave, string exe)
        {
            try
            {
                dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); s.Connect(); dynamic d = s.NewTask(0);
                d.RegistrationInfo.Description = "Abre Vitral Dock al iniciar sesion."; d.Settings.Priority = 4; d.Settings.DisallowStartIfOnBatteries = false; d.Settings.StopIfGoingOnBatteries = false; d.Settings.ExecutionTimeLimit = "PT0S"; d.Settings.MultipleInstances = 2;
                dynamic t = d.Triggers.Create(9); t.UserId = System.Security.Principal.WindowsIdentity.GetCurrent().Name; dynamic a = d.Actions.Create(0); a.Path = exe; a.Arguments = "--inicio"; a.WorkingDirectory = System.IO.Path.GetDirectoryName(exe); d.Principal.LogonType = 3; d.Principal.RunLevel = 0;
                s.GetFolder("\\").RegisterTaskDefinition(clave, d, 6, null, null, 3); DeLista(clave);
            }
            catch (Exception) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Lista)) k.SetValue(clave, "\"" + exe + "\" --inicio"); }
        }
        public static void Quitar(string clave) { try { Tareas().DeleteTask(clave, 0); } catch (Exception) { } DeLista(clave); }
    }
}