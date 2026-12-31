using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;

namespace DockPropio
{
    // Dobla la imagen de una ventana con la tarjeta grafica, de una sola pasada. Con muchas vistas de Windows (una por tira) la
    // pantalla entera bajaba a unos 45 cuadros por segundo. Tiene su propia tarjeta logica: asi no espera a lo que dibuja el dock.
    unsafe sealed class Malla
    {
        const string Codigo = @"
cbuffer Vuelo : register(b0) { float4 de; float4 a; float4 p; }; // de: ventana. a: lados del icono, su altura y el alto del recorrido. p: arriba, abajo, cuanto se dobla y opacidad.
Texture2D foto : register(t0); SamplerState suave : register(s0);
float4 Vs(uint id : SV_VertexID) : SV_Position { float2 q = float2((id << 1) & 2, id & 2); return float4(q * float2(2, -2) + float2(-1, 1), 0, 1); }
float4 Ps(float4 pos : SV_Position) : SV_Target {
  float x = pos.x, y = pos.y, t = saturate((y - de.y) / a.w); t = t * t * (3 - 2 * t) * p.z;
  float l = lerp(de.x, a.x, t), r = lerp(de.z, a.y, t);
  float4 c = foto.Sample(suave, float2((x - l) / max(r - l, 1), (y - p.x) / max(p.y - p.x, 1)));
  return c * saturate(x - l + .5) * saturate(r - x + .5) * saturate(y - p.x + .5) * saturate(p.y - y + .5) * p.w;
}";
        IntPtr dev, ctx, dxgi, cadena, comp, destino, visual, rtv, vs, ps, cb, muestreo, mezcla, recorte; int ancho, alto; IDirect3DDevice rt;
        Direct3D11CaptureFramePool cola; GraphicsCaptureSession sesion; SizeInt32 medida; readonly TypedEventHandler<Direct3D11CaptureFramePool, object> alLlegar;

        // lamina: donde se ve. taller: ventana fuera de la pantalla donde Windows pone la vista para poder leerla.
        public Malla(IntPtr lamina, IntPtr taller, Action llega)
        {
            IntPtr r; Com.Ok(Grafico.D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, IntPtr.Zero, out ctx));
            IntPtr q = Com.Como(ctx, "9B7E4E00-342C-4106-A19F-4F2704F689F0"); Com.L(q, 5, 1); Com.Soltar(ref q);
            dxgi = Com.Como(dev, "54ec77fa-1377-44e6-8c32-88fd5f44c84c"); q = Com.Como(dev, "77db970f-6276-48ba-ba28-070143b4392c"); Com.L(q, 12, 1); Com.Soltar(ref q); // Un cuadro en cola como mucho.
            Com.Ok(Grafico.CreateDirect3D11DeviceFromDXGIDevice(dxgi, out q)); rt = (IDirect3DDevice)Marshal.GetObjectForIUnknown(q); Marshal.Release(q);
            vs = Sombreador("Vs", "vs_5_0", 12); ps = Sombreador("Ps", "ps_5_0", 15);
            int* d = stackalloc int[6]; d[0] = 48; d[1] = 0; d[2] = 4; d[3] = d[4] = d[5] = 0; Com.Ok(Com.L(dev, 3, (long)d, 0, (long)&r)); cb = r;
            int* sm = stackalloc int[13]; for (int i = 0; i < 13; i++) sm[i] = 0; sm[0] = 0x55; sm[1] = sm[2] = sm[3] = 3; sm[5] = 8; sm[6] = 1; ((float*)sm)[12] = float.MaxValue; Com.Ok(Com.L(dev, 23, (long)sm, (long)&r)); muestreo = r;
            int* bl = stackalloc int[66]; for (int i = 0; i < 66; i++) bl[i] = 0; bl[2] = 1; bl[3] = 2; bl[4] = 6; bl[5] = 1; bl[6] = 2; bl[7] = 6; bl[8] = 1; bl[9] = 15; Com.Ok(Com.L(dev, 20, (long)bl, (long)&r)); mezcla = r;
            int* rs = stackalloc int[10]; rs[0] = 3; rs[1] = 1; rs[2] = rs[3] = rs[4] = rs[5] = 0; rs[6] = 1; rs[7] = rs[8] = rs[9] = 0; Com.Ok(Com.L(dev, 22, (long)rs, (long)&r)); recorte = r;
            Guid gf = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"), gd = new Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3"); IntPtr fabrica; Com.Ok(Grafico.CreateDXGIFactory2(0, ref gf, out fabrica)); ancho = alto = 8;
            int* sc = stackalloc int[12]; sc[0] = sc[1] = 8; sc[2] = 87; sc[3] = 0; sc[4] = 1; sc[5] = 0; sc[6] = 0x20; sc[7] = 2; sc[8] = 0; sc[9] = 3; sc[10] = 1; sc[11] = 0; Com.Ok(Com.L(fabrica, 24, (long)dev, (long)sc, 0, (long)&r)); cadena = r; Com.Soltar(ref fabrica);
            Com.Ok(Grafico.DCompositionCreateDevice(dxgi, ref gd, out comp)); Com.Ok(Com.L(comp, 6, (long)lamina, 1, (long)&r)); destino = r; Com.Ok(Com.L(comp, 7, (long)&r)); visual = r; Com.Ok(Com.L(visual, 15, (long)cadena)); Com.Ok(Com.L(destino, 3, (long)visual)); Com.Ok(Com.L(comp, 3)); Lienzo_();

            ICapturaInterop interop = (ICapturaInterop)(object)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem)); Guid iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760"); q = interop.CreateForWindow(taller, ref iid);
            GraphicsCaptureItem item = (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(q); Marshal.Release(q); medida = item.Size;
            cola = Direct3D11CaptureFramePool.CreateFreeThreaded(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, medida); sesion = cola.CreateCaptureSession(item); sesion.IsCursorCaptureEnabled = false; try { SinBorde(); } catch (Exception) { }
            alLlegar = delegate { llega(); }; cola.FrameArrived += alLlegar; sesion.StartCapture();
        }
        void SinBorde() { sesion.IsBorderRequired = false; }
        IntPtr Sombreador(string entrada, string perfil, int ranura)
        {
            byte[] src = Encoding.ASCII.GetBytes(Codigo); IntPtr c, e, s; if (Grafico.D3DCompile(src, (IntPtr)src.Length, "malla", IntPtr.Zero, IntPtr.Zero, entrada, perfil, 1 << 15, 0, out c, out e) < 0) throw new InvalidOperationException("Error en el shader " + entrada + ": " + (e == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(Grafico.Puntero(e))));
            Com.Soltar(ref e); Com.Ok(Com.L(dev, ranura, (long)Grafico.Puntero(c), Grafico.Tamano(c), 0, (long)&s)); Com.Soltar(ref c); return s;
        }
        void Lienzo_() { IntPtr r, buf; Guid g = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); Com.Ok(Com.L(cadena, 9, 0, (long)&g, (long)&buf)); Com.Ok(Com.L(dev, 9, (long)buf, 0, (long)&r)); rtv = r; Com.Soltar(ref buf); }
        public void Medir(int w, int h) { if (w == ancho && h == alto) return; Com.L(ctx, 110); Com.Soltar(ref rtv); Com.L(ctx, 111); ancho = w; alto = h; Com.Ok(Com.L(cadena, 13, 0, w, h, 0, 0)); Lienzo_(); }

        // La ultima imagen del taller; falso si no ha llegado ninguna. Con w = 0 solo se tira.
        public bool Foto(int w, int h, ref Textura t)
        {
            Direct3D11CaptureFrame ultimo = null, c; while ((c = cola.TryGetNextFrame()) != null) { if (ultimo != null) ultimo.Dispose(); ultimo = c; } if (ultimo == null) return false;
            using (ultimo)
            {
                SizeInt32 m = ultimo.ContentSize; if (m.Width != medida.Width || m.Height != medida.Height) { medida = m; cola.Recreate(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, m); return false; }
                if (w == 0) return true; IntPtr r, tx; Guid iid = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); tx = ((IAccesoDxgi)(object)ultimo.Surface).GetInterface(ref iid);
                int* d = stackalloc int[11]; d[0] = w; d[1] = h; d[2] = 0; d[3] = 1; d[4] = 87; d[5] = 1; d[6] = 0; d[7] = 0; d[8] = 0x28; d[9] = 0; d[10] = 1; Com.Ok(Com.L(dev, 5, (long)d, 0, (long)&r)); t.Tex = r; t.Ancho = w; t.Alto = h; Com.Ok(Com.L(dev, 7, (long)t.Tex, 0, (long)&r)); t.Ver = r;
                int* caja = stackalloc int[6]; caja[0] = caja[1] = caja[2] = 0; caja[3] = Math.Min(w, m.Width); caja[4] = Math.Min(h, m.Height); caja[5] = 1; Com.L(ctx, 46, (long)t.Tex, 0, 0, 0, 0, (long)tx, 0, (long)caja); Com.L(ctx, 54, (long)t.Ver); Marshal.Release(tx); return true;
            }
        }
        public void Empezar()
        {
            float* v = stackalloc float[6]; v[0] = v[1] = v[4] = 0; v[2] = ancho; v[3] = alto; v[5] = 1; Com.L(ctx, 44, 1, (long)v); IntPtr c = cb, m = muestreo, r = rtv; Com.L(ctx, 16, 0, 1, (long)&c); Com.L(ctx, 10, 0, 1, (long)&m); Com.L(ctx, 33, 1, (long)&r, 0);
            float* cero = stackalloc float[4]; cero[0] = cero[1] = cero[2] = cero[3] = 0; Com.L(ctx, 50, (long)rtv, (long)cero); Com.L(ctx, 24, 4); Com.L(ctx, 43, (long)recorte); Com.L(ctx, 35, (long)mezcla, 0, 0xffffffffL); Com.L(ctx, 11, (long)vs, 0, 0); Com.L(ctx, 9, (long)ps, 0, 0);
        }
        public void Doblar(Textura t, RectangleF de, PointF a, double lado, double recorrido, double arriba, double abajo, double dobla, double opacidad)
        {
            float* c = stackalloc float[12]; c[0] = de.Left; c[1] = de.Top; c[2] = de.Right; c[3] = de.Bottom; c[4] = (float)(a.X - lado / 2); c[5] = (float)(a.X + lado / 2); c[6] = a.Y; c[7] = (float)recorrido; c[8] = (float)arriba; c[9] = (float)abajo; c[10] = (float)dobla; c[11] = (float)opacidad; Com.L(ctx, 48, (long)cb, 0, 0, (long)c, 0, 0);
            int* q = stackalloc int[4]; q[0] = Math.Max(0, (int)Math.Min(c[0], c[4]) - 1); q[1] = Math.Max(0, (int)arriba - 1); q[2] = Math.Min(ancho, (int)Math.Max(c[2], c[5]) + 2); q[3] = Math.Min(alto, (int)abajo + 2); if (q[2] <= q[0] || q[3] <= q[1]) return; Com.L(ctx, 45, 1, (long)q);
            IntPtr v = t.Ver; Com.L(ctx, 8, 0, 1, (long)&v); Com.L(ctx, 13, 3, 0);
        }
        public bool Presentar() { return Com.L(cadena, 8, 1, 0) >= 0; }
    }
}
