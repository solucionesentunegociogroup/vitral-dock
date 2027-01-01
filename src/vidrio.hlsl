cbuffer Escena : register(b0) {
  float4 uTam;      // ancho, alto, opacidad, dispersion
  float4 uDock;     // x, y, ancho, alto
  float4 uBulto;    // centro x, centro y, radio, fusion
  float4 uEtiqueta; // x, y, ancho, alto
  float4 uForma;    // radio, borde, curvatura, brillo
  float4 uLuz;      // direccion x, y, tinte, contraste
  float4 uOnda;     // centro x, centro y, radio, fuerza
  float4 uExtra;    // radio de la etiqueta, su fuerza, cuanto hay de tema claro (de 0 a 1), degradado desde arriba
  float4 uMas;      // cuanto se ha desvanecido la etiqueta (0 = se ve entera), -, 1 = lo de dentro se recorta con el vidrio, -
  float4 uGota;     // cuanto ondula el borde, por donde va la onda, largo del cuello entre gotas, -
  float4 uFilo;     // ancho del filo brillante (1 = de fabrica), en cuantos puntos se deshace por abajo (0 = no), cuanto se quita de la sombra, -
};
cbuffer Pieza : register(b1) {
  float4 uCaja;     // x, y, ancho, alto
  float4 uModo;     // tipo (0 imagen, 1 sombra, 2 punto), opacidad, brillo, -
  float4 uFiltro;   // direccion x, y, sigma, -
};
Texture2D tNitida : register(t0);
Texture2D tSuave : register(t1);
SamplerState suave : register(s0);

struct Punto { float4 pos : SV_Position; float2 uv : TEXCOORD0; };

Punto VsPantalla(uint id : SV_VertexID) {
  Punto o;
  o.uv = float2(id == 1 ? 2 : 0, id == 2 ? 2 : 0);
  o.pos = float4(o.uv.x * 2 - 1, 1 - o.uv.y * 2, 0, 1);
  return o;
}

Punto VsPieza(uint id : SV_VertexID) {
  Punto o;
  o.uv = float2(id & 1, id >> 1);
  float2 p = (uCaja.xy + o.uv * uCaja.zw) / uTam.xy;
  o.pos = float4(p.x * 2 - 1, 1 - p.y * 2, 0, 1);
  return o;
}

float4 PsDesenfoque(Punto i) : SV_Target {
  float sigma = max(uFiltro.z, .3), peso = 1;
  float3 suma = tNitida.SampleLevel(suave, i.uv, 0).rgb;
  int n = min((int)ceil(sigma * 2.6), 28);
  [loop] for (int k = 1; k <= n; k++) {
    float w = exp(-.5 * k * k / (sigma * sigma));
    float2 d = uFiltro.xy * k;
    suma += w * (tNitida.SampleLevel(suave, i.uv + d, 0).rgb + tNitida.SampleLevel(suave, i.uv - d, 0).rgb);
    peso += 2 * w;
  }
  return float4(suma / peso, 1);
}

// Distancia al borde (x) y direccion hacia fuera (yz), en una sola evaluacion.
float3 Caja(float2 p, float4 c, float radio) {
  float2 mitad = c.zw * .5, q = p - c.xy - mitad;
  float2 s = float2(q.x < 0 ? -1 : 1, q.y < 0 ? -1 : 1);
  radio = min(radio, min(mitad.x, mitad.y));
  q = abs(q) - mitad + radio;
  if (q.x > 0 && q.y > 0) { float l = length(q); return float3(l - radio, s * q / l); }
  return q.x > q.y ? float3(q.x - radio, s.x, 0) : float3(q.y - radio, 0, s.y);
}
float3 Fundir(float3 a, float3 b, float k) {
  if (b.x < a.x) { float3 t = a; a = b; b = t; }
  float h = max(k - (b.x - a.x), 0) / k;
  return float3(a.x - h * h * k * .25, lerp(a.yz, b.yz, h * .5));
}
float3 Forma(float2 p) {
  float3 f = Caja(p, uDock, uForma.x);
  if (uBulto.z > 1) {
    float2 d = p - uBulto.xy; float l = max(length(d), 1e-3);
    f = Fundir(f, float3(l - uBulto.z, d / l), max(uBulto.w, 1));
  }
  if (uEtiqueta.z > 1) f = Fundir(f, Caja(p, uEtiqueta, uExtra.x), max(uGota.z, 14));
  if (uGota.x > 0) f.x += uGota.x * (sin(p.x * .023 + uGota.y) * sin(p.y * .019 - uGota.y * .8) + .5 * sin((p.x - p.y) * .034 + uGota.y * 1.7));
  return f;
}
float Luminancia(float3 c) { return dot(c, float3(.2126, .7152, .0722)); }
float2 Desvio(float3 n, float altura, float indice) {
  float3 r = refract(float3(0, 0, -1), n, 1 / indice);
  return r.xy / -r.z * altura;
}

float4 PsVidrio(Punto i) : SV_Target {
  float2 p = i.pos.xy;
  float3 f = Forma(p);
  float dentro = saturate(.5 - f.x);
  // Donde dos piezas se separan, sus bordes miran uno contra otro y se anulan: ahi no hay filo, ni curva, ni sombra. Si no, quedaba una mancha oscura con rayas blancas.
  float limpio = smoothstep(.05, .75, length(f.yz));

  float3 sombra = Forma(p - float2(0, 6));
  float ds = max(sombra.x, 0);
  float oscuro = (.30 * exp(-ds * ds / 170) + .16 * exp(-ds * ds / 14)) * (1 - uFilo.z) * smoothstep(.05, .75, length(sombra.yz));
  // La luz que atraviesa el vidrio tine un poco la sombra, como en un cristal real.
  float3 tenida = tSuave.SampleLevel(suave, p / uTam.xy, 3).rgb * oscuro * .22 * saturate(sombra.z);
  float4 fuera = float4(tenida, oscuro);
  // La etiqueta aparece y se va cambiando de transparencia, no de tamano. Lo que esta mas cerca del dock no se toca.
  float se = uTam.z; if (uMas.x > 0 && uEtiqueta.z > 1) se *= 1 - uMas.x * saturate((Caja(p, uDock, uForma.x).x - Caja(p, uEtiqueta, uExtra.x).x) / 12 + .5);
  // La barra de arriba no tiene borde ni sombra: se deshace poco a poco por abajo.
  if (uFilo.y > 0) { fuera = 0; dentro *= smoothstep(0, 1, saturate((uDock.y + uDock.w - p.y) / uFilo.y)); }
  if (dentro <= 0) return fuera * se;

  float2 g = normalize(f.yz + 1e-5);
  float t = saturate(-f.x / uForma.y);
  float s = 1 - max(t, .03), s4 = s * s * s * s;
  float altura = pow(1 - s4, .25) * uForma.z;
  float pendiente = s * s * s * pow(1 - s4, -.75) * uForma.z / uForma.y;
  altura *= limpio; pendiente *= limpio; float3 n = normalize(float3(g * pendiente, 1));

  // Onda que recorre el vidrio al pulsar un icono.
  float2 desde = p - uOnda.xy; float lejos = max(length(desde), 1);
  float cresta = (lejos - uOnda.z) / 24, onda = uOnda.w * exp(-cresta * cresta);
  float2 q = p + desde / lejos * onda * 20;

  float3 c;
  c.r = tSuave.SampleLevel(suave, (q + Desvio(n, altura, 1.5 - uTam.w)) / uTam.xy, 0).r;
  c.g = tSuave.SampleLevel(suave, (q + Desvio(n, altura, 1.5)) / uTam.xy, 0).g;
  c.b = tSuave.SampleLevel(suave, (q + Desvio(n, altura, 1.5 + uTam.w)) / uTam.xy, 0).b;
  c = lerp(Luminancia(c).xxx, c, uFilo.w > .5 ? 1.12 : 1.38);

  // El tinte se adapta al brillo medio del fondo para que los iconos se lean.
  // Con letras dentro (uFilo.w), un color muy vivo tapa tanto como uno claro. En un grupo de botones se mira el centro del grupo, para que vayan todos iguales.
  bool grupo = uFilo.w > 1.5; float3 detras = tSuave.SampleLevel(suave, (grupo ? uEtiqueta.xy : uDock.xy + uDock.zw * .5) / uTam.xy, grupo ? 7 : 6).rgb; float media = Luminancia(detras), viva = uFilo.w > .5 ? max(media, .56 * max(detras.r, max(detras.g, detras.b))) : media, z = uExtra.z;
  // Los dos temas a la vez: al cambiar de uno a otro se pasa por en medio sin que el vidrio se quede limpio.
  float3 oscura = lerp(lerp(c, float3(.05, .06, .08), uLuz.w * .7 * smoothstep(.26, .6, viva)), (uLuz.z > 0 ? 1 : .03).xxx, abs(uLuz.z));
  float3 clara = lerp(lerp(c, float3(.95, .96, .98), uLuz.w * .7 * (1 - smoothstep(.40, .74, media))), 1, uLuz.z < 0 ? min(.88, .16 - 1.1 * uLuz.z) : max(.18, uLuz.z));
  c = lerp(oscura, clara, z);
  c = lerp(c, lerp(.02, 1, z).xxx, uExtra.w * (1 - saturate((p.y - uDock.y) / uDock.w)));
  float3 tono = float3(uMas.y, uMas.w, uGota.w); c = max(c + tono * .25 + c * tono, 0); // Color elegido en Ajustes; cero lo deja igual.
  if (uEtiqueta.z > 1) {
    float e = saturate(.5 - Caja(p, uEtiqueta, uExtra.x).x / 5);
    c = lerp(c, lerp(float3(.04, .05, .06), float3(.96, .97, .98), z), uExtra.y * e);
  }

  // Reflejo de Fresnel: el borde inclinado refleja lo que hay alrededor.
  float fresnel = min(.04 + .96 * pow(1 - n.z, 3), .5);
  c = lerp(c, tSuave.SampleLevel(suave, (p + g * 34) / uTam.xy, 2).rgb * 1.1 + .05, fresnel);

  float frente = dot(g, normalize(uLuz.xy));
  float foco = pow(max(frente, 0), 2) + .5 * pow(max(-frente, 0), 3);
  float hilo = smoothstep(uFilo.x + .9, uFilo.x - .8, abs(f.x + uFilo.x)) * limpio;
  c += uForma.w * (hilo * (.14 + .66 * foco) + .13 * foco * exp(f.x / 6));
  // El filo descompone un poco la luz, segun hacia donde mira.
  float giro = atan2(g.y, g.x); c += hilo * (.13 * saturate(uTam.w / .02) + 6 * max(uTam.w - .15, 0)) * uForma.w * (.5 + .5 * cos(giro * 2 + float3(0, 2.1, 4.2)));
  if (uExtra.w > 0) { float2 k = (p - uDock.xy) / uDock.zw; c += .11 * pow(saturate(1 - length(k * float2(.95, 1.25))), 1.6) + .05 * pow(saturate(1 - length((1 - k) * float2(1.1, 1.5))), 2); } // Luz que entra por una esquina y sale por la otra.
  c *= 1 - .10 * uForma.w * exp(f.x / 14) * (1 - foco);

  // Ruido minimo para evitar bandas en los degradados.
  c += (frac(52.9829189 * frac(dot(p, float2(.06711056, .00583715)))) - .5) / 255;
  return lerp(fuera, float4(saturate(c), 1), dentro) * se;
}

float4 Dibujo(Punto i) {
  if (uModo.x > 4.5) {
    float2 p = (i.uv - .5) * uCaja.zw; float d, medio = uCaja.z * .5 - 1;
    if (uModo.x > 5.5) { // Raya que gira alrededor del centro: agujas y marcas del reloj. uModo.w = donde empieza.
      float2 u = float2(sin(uFiltro.w), -cos(uFiltro.w)); float a = dot(p, u); d = length(p - u * clamp(a, uModo.w, medio - uModo.z)) - uModo.z;
    } else { // Arco de un anillo, desde arriba y hacia la derecha. uModo.z = medio grosor.
      float r = medio - uModo.z, giro = uFiltro.w * 6.2831853, a = atan2(p.x, -p.y); if (a < 0) a += 6.2831853;
      d = a <= giro ? abs(length(p) - r) : min(length(p - float2(0, -r)), length(p - r * float2(sin(giro), -cos(giro)))); d -= uModo.z;
    }
    float k = saturate(.5 - d) * uModo.y; return float4(uFiltro.xyz * k, k);
  }
  if (uModo.x > 3.5) { float2 q = (i.uv - .5) * 2; float k = saturate(1 - length(q)); k = k * k * (3 - 2 * k) * uModo.y; return float4(uFiltro.xyz * k, k * uModo.z); } // Resplandor.
  if (uModo.x > 2.5) { float a = tNitida.Sample(suave, i.uv).a; return float4(uFiltro.xyz * a, a) * uModo.y; } // Letra con tinta.
  if (uModo.x > 1.5) {
    float2 m = uCaja.zw * .5, q = abs((i.uv - .5) * uCaja.zw); float r = uModo.z > 1 ? uModo.z : m.y; q += r - m;
    float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - r;
    if (uModo.w > .5) { // Boton o tarjeta de vidrio: mas claro arriba y con un filo de luz.
      float3 tono = any(uFiltro.xyz) ? uFiltro.xyz : 1; float v = i.uv.y, dentro = saturate(.5 - d), a = saturate(uModo.y * (1.2 - .4 * v)) * dentro;
      float r = smoothstep(1.7, .3, abs(d + .9)) * dentro * min(uModo.y * 1.8, .5) * (lerp(1, .25, smoothstep(0, .5, v)) + .4 * smoothstep(.7, 1, v));
      return float4(tono * a * (1 - r) + r, a + r - a * r);
    }
    return float4(any(uFiltro.xyz) ? uFiltro.xyz : 1, 1) * saturate(.5 - d) * uModo.y;
  }
  if (uModo.x > .5) {
    if (uModo.z > 1.5) { // Sombra de un icono con placa: cuadrada y redondeada, sin mirar su dibujo.
      float2 h = uCaja.zw * .39, q = abs((i.uv - .5) * uCaja.zw) - h * .55; float d = length(max(q, 0)) - h.x * .45;
      float s = 1 - saturate(d / (uCaja.z * .11)); return float4(0, 0, 0, s * s * uModo.y);
    }
    // Sombra difusa: se apaga hacia el borde para que no se note el recuadro.
    float2 u = (i.uv - .5) * 1.25 + .5, fuera = max(abs(u - .5) - .5, 0);
    return float4(0, 0, 0, tNitida.SampleLevel(suave, u, 4.5).a * exp(-dot(fuera, fuera) * 420) * uModo.y);
  }
  float4 c = tNitida.Sample(suave, i.uv);
  c.rgb = min(c.rgb * uModo.z, c.a);
  return c * uModo.y;
}
// Mientras el vidrio fluye, lo de dentro solo se ve donde ya hay vidrio, con el borde suave.
float4 PsPieza(Punto i) : SV_Target {
  float4 c = Dibujo(i); return uMas.z > 0 ? c * lerp(1, saturate((-1 - Forma(i.pos.xy).x) / 12), uMas.z) : c;
}
