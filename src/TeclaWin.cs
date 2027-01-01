using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DockPropio
{
    // Pulsar y soltar la tecla Windows sola abre el menu. Solo mira si hubo otra tecla en medio: no guarda ni envia nada.
    static class TeclaWin
    {
        delegate IntPtr Gancho(int n, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct Tecla { public int Vk, Scan, Flags, Hora; public IntPtr Extra; }
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int tipo, Gancho f, IntPtr m, uint hilo);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        [DllImport("user32.dll")] static extern void keybd_event(byte v, byte s, uint f, IntPtr x);
        public static readonly IntPtr Marca = (IntPtr)0x5644; // Distingue las teclas que envia el propio dock.
        static Gancho viva; static bool abajo, sola; static Func<int, bool> permite; static Action<int> orden;
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
        static bool Pulsada(int k) { return (GetAsyncKeyState(k) & 0x8000) != 0; }
        public static bool AltPulsado { get { return Pulsada(0x12); } }
        static volatile bool tab; static bool tragaTab, espacio;
        public static void DejarTab() { tab = false; }

        // En su propio hilo: aunque el dock este ocupado, el teclado nunca espera.
        public static void Escuchar(Func<int, bool> cuando, Action<int> que)
        {
            permite = cuando; orden = que; viva = delegate(int n, IntPtr w, IntPtr l) { try { return Paso(n, w, l); } catch (Exception x) { Firme.Apuntar(x); return CallNextHookEx(IntPtr.Zero, n, w, l); } };
            Thread t = new Thread(delegate() { if (SetWindowsHookEx(13, viva, GetModuleHandle(null), 0) != IntPtr.Zero) Application.Run(); });
            t.IsBackground = true; t.Priority = ThreadPriority.Highest; t.Start();
        }
        static IntPtr Paso(int n, IntPtr w, IntPtr l)
        {
            if (n >= 0)
            {
                Tecla k = (Tecla)Marshal.PtrToStructure(l, typeof(Tecla)); bool baja = (int)w == 0x100 || (int)w == 0x104;
                if (k.Extra != Marca)
                {
                    if (k.Vk >= 0xAD && k.Vk <= 0xAF && Volumen(k.Vk, baja)) { if (baja) sola = false; return (IntPtr)1; }
                    if (Alt(k.Vk, baja, (k.Flags & 0x20) != 0)) return (IntPtr)1;
                    if (Vista(k.Vk, baja)) return (IntPtr)1;
                    if (Recorte(k.Vk, baja)) { if (baja) sola = false; return (IntPtr)1; }
                    if (k.Vk != 0x5B && k.Vk != 0x5C) { if (baja) sola = false; }
                    else if (baja) { if (!abajo) { abajo = true; sola = true; } }
                    else
                    {
                        abajo = false;
                        if (sola && permite(0)) { Tapar(); orden(0); } // Una tecla sin uso evita que tambien salga el Inicio de Windows.
                    }
                }
            }
            return CallNextHookEx(IntPtr.Zero, n, w, l);
        }
        // Si el dock atiende la tecla, Windows no la ve y su indicador no sale. Ordenes: 10 subir, 11 bajar, 12 silenciar; con Ctrl, 13 y 14 el brillo.
        static bool tragaVolumen;
        static bool Volumen(int k, bool baja)
        {
            if (!baja) { bool t = tragaVolumen; tragaVolumen = false; return t; }
            if (!permite(3)) return false; bool repite = tragaVolumen, ctrl = Pulsada(0x11); tragaVolumen = true;
            if (k == 0xAD) { if (!repite) orden(12); } else orden((k == 0xAF ? 10 : 11) + (ctrl ? 3 : 0)); return true;
        }
        // Espacio con un archivo elegido en el Explorador: orden 26. Con la vista abierta, Espacio (26) y Esc (27) la cierran.
        public static volatile bool Mirando; static int tragaVista;
        static bool Vista(int k, bool baja)
        {
            if (k != 0x20 && k != 0x1B) return false; if (!baja) { bool t = tragaVista == k; if (t) tragaVista = 0; return t; } if (tragaVista == k) return true;
            if (k == 0x1B && !Mirando || Pulsada(0x5B) || Pulsada(0x5C) || Pulsada(0x10) || Pulsada(0x11) || AltPulsado || !permite(8) || !Vistazo.EnArchivos()) return false; sola = false; tragaVista = k; orden(k == 0x20 ? 26 : 27); return true;
        }
        public static void Devolver(byte k) { keybd_event(k, 0, 0, Marca); keybd_event(k, 0, 2, Marca); }
        // Windows + V: orden 25. Windows + Tab: orden 24. Windows + Mayusculas + S, o Impr Pant sola: orden 20. Windows + P: 21. Windows + A: 22. Windows + N: 23. Windows + S o Q: 5.
        static int tragaRecorte;
        static bool Recorte(int k, bool baja)
        {
            int o = k == 0x09 ? 24 : k == 0x2C ? 20 : k == 0x50 ? 21 : k == 0x41 ? 22 : k == 0x4E ? 23 : k == 0x56 ? 25 : k == 0x51 || k == 0x53 ? 5 : 0; if (o == 0) return false; if (!baja) { bool t = tragaRecorte == k; if (t) tragaRecorte = 0; return t; } if (tragaRecorte == k) return true;
            bool win = Pulsada(0x5B) || Pulsada(0x5C), may = Pulsada(0x10); if (k == 0x53 && may) o = 20;
            if (win == (k == 0x2C) || may && k != 0x53 || k == 0x2C && may || Pulsada(0x11) || AltPulsado || !permite(o == 25 ? 7 : o == 24 ? 6 : o >= 20 && o <= 21 ? 4 : 5)) return false;
            tragaRecorte = k; if (win) Tapar(); orden(o); return true;
        }
        static void Tapar() { keybd_event(0xE8, 0, 0, Marca); keybd_event(0xE8, 0, 2, Marca); }
        // Alt+Tab y Alt+Espacio. Devuelve si la tecla se queda aqui. Ordenes: 1 y -1 mover, 2 y -2 cambiar de fila, 3 elegir, 4 cancelar, 5 buscar.
        static bool Alt(int k, bool baja, bool alt)
        {
            if (k == 9)
            {
                if (!baja) { bool t = tragaTab; tragaTab = false; return t; }
                if (!alt || Pulsada(0x11) || !(tab || permite(1))) return false;
                if (!tab) { tab = true; Tapar(); } tragaTab = true; orden(Pulsada(0x10) ? -1 : 1); return true;
            }
            if (k == 0x20)
            {
                if (!baja) { bool t = espacio; espacio = false; return t; }
                if (!alt || Pulsada(0x11) || !permite(2)) return false;
                if (!espacio) { espacio = true; Tapar(); orden(5); } return true;
            }
            if (!tab) return false;
            if (k == 0x12 || k == 0xA4 || k == 0xA5) { if (!baja) { tab = false; orden(3); } return false; }
            if (k == 0x1B) { if (baja) { tab = false; orden(4); } return true; }
            if (k >= 0x25 && k <= 0x28) { if (baja) orden(k == 0x25 ? -1 : k == 0x27 ? 1 : k == 0x26 ? -2 : 2); return true; }
            return false;
        }
        public static void Simular1(byte k, bool baja) { keybd_event(k, 0, baja ? 0u : 2u, IntPtr.Zero); }
        // Para pruebas: teclas como si las pulsara la persona.
        public static void Simular(params byte[] t) { foreach (byte b in t) keybd_event(b, 0, 0, IntPtr.Zero); for (int i = t.Length - 1; i >= 0; i--) keybd_event(t[i], 0, 2, IntPtr.Zero); }
    }
}