// Fondos animados propios. Movimiento lento y colores suaves, para que el vidrio luzca sin distraer.
cbuffer Pieza : register(b1) { float4 uCosa; float4 uNada; float4 uNada2; }; // ancho, alto, segundos
struct Punto { float4 pos : SV_Position; float2 uv : TEXCOORD0; };
// Las gotas se mueven igual en toda la pantalla: su sitio se calcula una vez por cuadro y no en cada punto.
struct PuntoGotas { float4 pos : SV_Position; float2 uv : TEXCOORD0; nointerpolation float3 g[9] : TEXCOORD1; };
PuntoGotas VsFondo(uint id : SV_VertexID) {
  PuntoGotas o; o.uv = float2(id == 1 ? 2 : 0, id == 2 ? 2 : 0); o.pos = float4(o.uv.x * 2 - 1, 1 - o.uv.y * 2, 0, 1); float t = uCosa.z * .11;
  [unroll] for (int k = 0; k < 9; k++) { float a = k * 2.4, r = .085 + .05 * frac(k * .618); o.g[k] = float3(sin(t * (.6 + .07 * k) + a) * .82, cos(t * (.5 + .05 * k) + a * 1.7) * .42, r * r); } return o; }
float Azar(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float Ruido(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * f * (f * (f * 6 - 15) + 10); return lerp(lerp(Azar(i), Azar(i + float2(1, 0)), f.x), lerp(Azar(i + float2(0, 1)), Azar(i + 1), f.x), f.y); }
float Nube(float2 p) { float s = 0, a = .5; [unroll] for (int i = 0; i < 4; i++) { s += a * Ruido(p); p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p); a *= .5; } return s; }
float2 Plano(Punto i) { return float2((i.uv.x - .5) * uCosa.x / uCosa.y, i.uv.y - .5); }
float4 Fin(float3 c, float2 p) { c = saturate(c); return float4(c + (frac(52.9829189 * frac(dot(p, float2(.06711056, .00583715)))) - .5) / 255, 1); }

// Aurora y Noche: lo difuso se pinta a la mitad (…Lejos) y se estira; las estrellas van a los puntos de la pantalla (…Cerca).
Texture2D tLejos : register(t0); SamplerState sLejos : register(s0);
float3 AuroraLejos(Punto i) {
  float2 p = Plano(i); float t = uCosa.z * .05; float3 c = lerp(float3(.012, .03, .075), float3(.02, .10, .14), i.uv.y);
  [unroll] for (int k = 0; k < 3; k++) {
    float x = p.x * (1.1 + k * .35) + k * 3.1, onda = Ruido(float2(x * 1.3 + t * 1.6, t + k * 7)) * .42 - .30 + k * .10, y = p.y - onda;
    float velo = exp(-abs(y) * (y > 0 ? 9 : 3.2)) * (.45 + .55 * Ruido(float2(x * 7 + t * 5, k * 5 + t * 2)));
    float3 tono = k == 0 ? float3(.10, .85, .58) : k == 1 ? float3(.12, .55, .90) : float3(.52, .30, .88); c += tono * velo * (.50 - k * .08);
  }
  return c;
}
float4 AuroraCerca(Punto i, float3 c) {
  float2 q = i.pos.xy / uCosa.y * 260, celda = floor(q); float h = Azar(celda); if (h > .985) { float2 o = frac(q) - .5; c += smoothstep(.22, 0, length(o)) * (.35 + .35 * sin(uCosa.z * .8 + h * 900)) * saturate(1 - i.uv.y * 1.3); }
  return Fin(c, i.pos.xy);
}
float4 PsAuroraLejos(Punto i) : SV_Target { return float4(AuroraLejos(i), 1); }
float4 PsAuroraCerca(Punto i) : SV_Target { return AuroraCerca(i, tLejos.SampleLevel(sLejos, i.uv, 0).rgb); }
float4 PsAurora(Punto i) : SV_Target { return AuroraCerca(i, AuroraLejos(i)); }
// Cuatro tonos por color, del mas hondo al mas claro. El orden es el de Fondo.Colores.
static const float3 Tonos[32] = {
  float3(.13,.20,.52), float3(.42,.36,.80), float3(.88,.50,.66), float3(.98,.76,.62),
  float3(.01,.09,.24), float3(.02,.32,.58), float3(.10,.64,.80), float3(.66,.94,.92),
  float3(.20,.06,.26), float3(.66,.16,.34), float3(.98,.46,.28), float3(1.,.82,.52),
  float3(.02,.16,.18), float3(.04,.42,.40), float3(.28,.76,.60), float3(.80,.96,.78),
  float3(.22,.02,.14), float3(.62,.06,.30), float3(.95,.36,.50), float3(1.,.78,.80),
  float3(.18,.09,.04), float3(.56,.32,.10), float3(.90,.64,.26), float3(1.,.92,.70),
  float3(.05,.02,.20), float3(.36,.05,.74), float3(.94,.12,.70), float3(.24,.90,.98),
  float3(.05,.06,.08), float3(.20,.22,.27), float3(.48,.52,.58), float3(.88,.90,.93) };
float3 Tira(int k, float x) { x = saturate(x) * 3; int a = min((int)x, 2); return lerp(Tonos[k * 4 + a], Tonos[k * 4 + a + 1], smoothstep(0, 1, x - a)); }
float3 Tinta(float x) { float3 c = Tira((int)(uCosa.w + .5), x); [branch] if (uNada.y < 1) c = lerp(Tira((int)(uNada.x + .5), x), c, uNada.y); return c; }
// Cintas anchas que se cruzan despacio; cada una deja sombra sobre la de detras. De delante hacia atras: lo que queda tapado no se calcula.
float4 PsOndas(Punto i) : SV_Target {
  float2 p = Plano(i); float t = uCosa.z * .13, queda = 1; p = mul(float2x2(.94, -.34, .34, .94), p); float3 c = 0;
  [loop] for (int k = 7; k >= 0 && queda > .001; k--) {
    float x = p.x + k * .37, s1, c1, s2, c2; sincos(x * (1.7 + .23 * k) + t * (1 + .13 * k) + k * 1.7, s1, c1); sincos(x * 3.9 - t * 1.4 + k * 2.6, s2, c2);
    float d = p.y - (-.78 + k * .215 + .115 * s1 + .05 * s2), cae = .115 * (1.7 + .23 * k) * c1 + .195 * c2, w = (abs(.34 - .94 * cae) + abs(.94 + .34 * cae)) * 1.1 / uCosa.y, s = smoothstep(-w, w, d);
    [branch] if (s > 0) { float3 m = Tinta(.5 + .42 * sin(x * 1.15 + t * .7 + k * 2.2) - d * .75); m += (m * .5 + .10) * exp(-max(d, 0) * 34) + m * .22 * exp(-max(d, 0) * 6); m *= 1 - .30 * smoothstep(.10, .42, d); c += m * s * queda; }
    queda *= (1 - s) * (1 - .42 * exp(-max(-d, 0) * 13) * step(d, 0));
  }
  [branch] if (queda > .001) c += Tinta(.10 + .18 * (p.y + .6)) * queda; return Fin(c, i.pos.xy);
}float4 PsSeda(Punto i) : SV_Target {
  float2 p = Plano(i), q = p * 1.7; float t = uCosa.z * .11; [unroll] for (int k = 1; k < 6; k++) { q.x += .62 / k * sin(k * q.y * 1.25 + t + k * 1.3); q.y += .50 / k * cos(k * q.x * 1.15 - t * .8 + k * 2.1); }
  float a = .5 + .5 * sin(q.x * 1.3 + q.y), b = .5 + .5 * cos(q.x - q.y * 1.4 + t * .4), f = .5 + .5 * sin((q.x + q.y) * 2.4);
  float3 c = lerp(lerp(float3(.13, .20, .52), float3(.42, .36, .80), a), lerp(float3(.88, .50, .66), float3(.98, .76, .62), a), b * b); c = lerp(Tinta(a * .333), Tinta(.667 + a * .333), b * b); c *= .78 + .28 * f; c += pow(f, 6) * .13; return Fin(c, i.pos.xy);
}
float4 PsOlas(Punto i) : SV_Target {
  float2 p = Plano(i); float t = uCosa.z * .16; float3 c = lerp(float3(.98, .72, .52), float3(.42, .52, .78), smoothstep(-.02, .20, -p.y)); c = lerp(c, float3(.17, .28, .56), smoothstep(.05, .55, -p.y));
  float sol = length(p - float2(.38, -.10)); c += float3(1, .72, .42) * exp(-sol * sol * 26) * .55 + smoothstep(.062, .058, sol) * float3(.35, .30, .20);
  [unroll] for (int k = 0; k < 6; k++) {
    float x = p.x * (1.5 - k * .12), y = -.03 + k * .088 + .030 * sin(x * 4.1 + t * (1 + k * .22) + k * 1.9) + .016 * sin(x * 9.3 - t * 1.3 + k * 4.2); float d = p.y - y; float w = max(fwidth(d) * 1.1, .0011), s = smoothstep(-w, w, d);
    float3 agua = lerp(float3(.60, .60, .74), float3(.03, .14, .30), (k + .4) / 6.0); agua += .16 * exp(-max(d, 0) * 42) * float3(1, .86, .74); c = lerp(c, agua, s * .94);
  }
  return Fin(c, i.pos.xy);
}
float4 PsGotas(PuntoGotas i) : SV_Target {
  float2 p = float2((i.uv.x - .5) * uCosa.x / uCosa.y, i.uv.y - .5); float t = uCosa.z * .11, suma = 0; float2 g = 0;
  [unroll] for (int k = 0; k < 9; k++) { float2 v = p - i.g[k].xy; float l = 1 / (dot(v, v) + 1e-4), q0 = i.g[k].z * l; suma += q0; g -= 2 * q0 * l * v; }
  float dentro = smoothstep(1 - max(.04, fwidth(suma)), 1 + max(.04, fwidth(suma)), suma); float alto = saturate((suma - 1) / 2.2), borde = 1 - alto; float2 n = -g / (length(g) + 9); float2 q = p - n * borde * borde * .16 * dentro;
  float3 c = lerp(float3(.10, .42, .55), float3(.05, .10, .28), saturate(q.y + .5 + .25 * sin(q.x * 2.2 + t))); c = lerp(c, float3(.95, .56, .50), .7 * exp(-3.2 * dot(q - float2(-.5, .28), q - float2(-.5, .28)))); c = lerp(c, float3(.50, .38, .88), .6 * exp(-3 * dot(q - float2(.6, -.22), q - float2(.6, -.22))));
  float luz = pow(saturate(dot(n, normalize(float2(-.5, -.85)))), 3); c += dentro * (borde * borde * (.10 + .55 * luz) + .04); c *= 1 - .22 * smoothstep(.55, .98, suma) * (1 - dentro); return Fin(c, i.pos.xy);
}
float3 NocheLejos(Punto i) {
  float2 p = Plano(i); float t = uCosa.z * .012; float2 q = p * 1.5 + float2(t, t * .4); float n = Nube(q + 1.6 * Nube(q * 1.3 + 4)), m = Nube(q * 1.7 + 9);
  float3 c = lerp(float3(.008, .012, .035), float3(.03, .05, .13), i.uv.y); c += float3(.34, .16, .48) * smoothstep(.34, .78, n) * 1.05 + float3(.08, .34, .60) * smoothstep(.38, .80, m) * .75; c += float3(.95, .55, .42) * smoothstep(.42, .85, n * m * 1.9) * .55;
  return c;
}
float4 NocheCerca(Punto i, float3 c) {
  float2 p = Plano(i); float t = uCosa.z * .012;
  [unroll] for (int k = 0; k < 3; k++) { float z = 38 + k * 34; float2 s = (p + float2(t * (1.4 - k * .4), 0)) * z, h = floor(s); float a = Azar(h + k * 17); if (a > .86) { float2 o = frac(s) - .5 - (float2(Azar(h + 3), Azar(h + 7)) - .5) * .6; float brillo = (a - .86) * 7; c += smoothstep(.10 * brillo + .03, 0, length(o)) * brillo * (.7 + .3 * sin(uCosa.z * (.5 + a) + a * 400)) * lerp(float3(.75, .85, 1), float3(1, .88, .75), Azar(h + 11)); } }
  return Fin(c, i.pos.xy);
}
float4 PsNocheLejos(Punto i) : SV_Target { return float4(NocheLejos(i), 1); }
float4 PsNocheCerca(Punto i) : SV_Target { return NocheCerca(i, tLejos.SampleLevel(sLejos, i.uv, 0).rgb); }
float4 PsNoche(Punto i) : SV_Target { return NocheCerca(i, NocheLejos(i)); }
