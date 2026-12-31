// Hinchada con foto (D-223): cada persona es un rectángulo de cuatro vértices que muestra su retrato de la textura que arma CrowdAtlas.cs.
// La GPU lo pone de frente a la cámara, elige de qué lado y en qué momento se la retrató, funde un momento con el siguiente y la hace saltar, cantar, callarse
// y bajar en avalancha. Así cada hincha se mueve por su cuenta sin gastar procesador: la malla no cambia nunca. Datos de cada vértice (FanSheet):
//  - posición: los pies de la persona (las cuatro esquinas, el mismo punto);
//  - normal: x = estatura (−1 chico, 1 alto); y = 1 si mira sentada; z = cuánto le cuesta sumarse (−1 la primera, 1 la última);
//  - color: rgb = tono de la ropa y de la luz del lugar; a = desfase propio;
//  - uv: x = 2 × quién es + esquina; y = 2 si va dada vuelta + esquina.
// La cuenta es la misma que la del programa «fans» de Web/gl.js: si cambia en un lado, tiene que cambiar en el otro.
// Si el dispositivo no lo admite, la tribuna usa los muñecos de siempre (Materials.CrowdSpriteAvailable).
Shader "Football/CrowdSprite"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Foto de la hinchada", 2D) = "black" {}
        _CrowdGrid ("Columnas, filas y sus inversas", Vector) = (32, 16, 0.03125, 0.0625)
        _CrowdCell ("Ancho, alto y margen bajo los pies de cada retrato (m)", Vector) = (1.2, 2.4, 0.05, 0)
        _LightGain ("Ganancia de la luz", Range(0, 2)) = 0.95
        _Ambient ("Luz ambiente", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Fans"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            AlphaToMask On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CrowdGrid;
                float4 _CrowdCell;
                half _LightGain;
                half _Ambient;
            CBUFFER_END

            float4 _FootballCrowd;      // x, y, z = agitación de la cabecera izquierda, la derecha y el lateral (0–1); w = cuánto salta festejando un gol (0–1)
            float4 _FootballCrowdPitch; // x = medio largo y y = medio ancho de la cancha (m); z = distancia de la línea a la primera fila
            float4 _FootballCheer;      // gol del local: x, y, z = avalancha de cada tribuna (0–1); w = brazos en alto (0–1)
            float4 _FootballCrowdMood;  // x = silencio tras un gol en contra (0–1); y = compás del canto; z = viento; w = telón
            float4 _FootballCrowdGap;   // lugares que ocupan los hinchas en tres dimensiones (LiveFans.cs): x = profundidad con el signo de la cabecera, y = centro, z = medio ancho
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 data : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 from : TEXCOORD0;
                float2 to : TEXCOORD1;
                half blend : TEXCOORD2;
                half3 tint : TEXCOORD3;
            };

            static const float Turn = 6.2832, HalfTurn = 3.1416;
            // Momentos retratados (FanFrame de FanPoses.cs).
            static const float FrameCount = 12.0, CalmA = 0.0, CalmB = 1.0, ChantA = 2.0, ChantMid = 3.0, ChantB = 4.0, ClapOpen = 5.0, Clap = 6.0, ArmsWide = 7.0, Fists = 8.0, Suffer = 9.0, SeatedA = 10.0, SeatedB = 11.0;
            static const float ChantShare = 0.62, ClapShare = 0.8, SufferShare = 0.6; // cómo se reparten los gestos: cantan, aplauden o abren los brazos; en el silencio, quiénes se agarran la cabeza
            static const float SlideShare = 0.3, SlideDrop = 0.5;                     // avalancha: cuánto bajan hacia la cancha y por qué cuesta
            static const float HopHeight = 0.13, JumpHeight = 0.3;                    // saltito del canto y salto del festejo (m)

            // Lugar en la foto de un punto de un retrato (c: 0–1 en la celda).
            float2 CellUv(float look, float view, float frame, float2 c)
            {
                float index = (look * 2.0 + view) * FrameCount + frame;
                float row = floor((index + 0.5) / _CrowdGrid.x);
                return (float2(index - row * _CrowdGrid.x, row) + c) * _CrowdGrid.zw;
            }

            // Pasa de un par de momentos a otro: x e y = momentos; z = mezcla entre los dos.
            float3 Change(float3 a, float3 b, float k)
            {
                return k <= 0.0 ? a : k >= 1.0 ? b : float3(a.z < 0.5 ? a.x : a.y, b.z < 0.5 ? b.x : b.y, k);
            }

            // Los momentos con los brazos en alto o abiertos ocupan toda la celda; en los demás el rectángulo se recorta para no pintar aire.
            float Wide(float frame)
            {
                return frame > 1.5 && frame < 9.5 ? 1.0 : 0.0;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float look = floor(input.uv.x * 0.5 + 0.01), cornerX = input.uv.x - 2.0 * look, flip = floor(input.uv.y * 0.5 + 0.01), cornerY = input.uv.y - 2.0 * flip;
                float calm = input.data.z * 0.5 + 0.5, phase = input.color.a, seated = step(0.5, input.data.y), time = _Time.y;
                float2 deep = max(abs(p.xz) - _FootballCrowdPitch.xy - _FootballCrowdPitch.z, 0.0), facing = -sign(p.xz) * deep / (length(deep) + 0.001);
                if (_FootballCrowdGap.x * p.x > 0.0 && deep.x < abs(_FootballCrowdGap.x) && abs(p.z - _FootballCrowdGap.y) < _FootballCrowdGap.z)
                {
                    output.positionCS = float4(2.0, 2.0, 2.0, 1.0); // ahí hay una persona en tres dimensiones: fuera de la pantalla
                    return output;
                }

                bool endStand = abs(p.x) > _FootballCrowdPitch.x + 1.0 && abs(p.z) < _FootballCrowdPitch.y + 8.0;
                float agitation = endStand ? (p.x < 0.0 ? _FootballCrowd.x : _FootballCrowd.y) : _FootballCrowd.z, beat = _FootballCrowdMood.y;

                // El canto recorre las filas. El desfase usa el centro de cada
                // asiento para mover juntos los cuatro vértices de la persona.
                float sector = (endStand ? p.z : p.x) * 0.024 + (deep.x + deep.y) * 0.035;
                beat -= sector;
                // Tranquilos: cambian de postura cada tanto, cada uno a su tiempo.
                float turn = frac(time * (0.09 + 0.07 * calm) + phase * 7.0), slow = smoothstep(0.0, 0.06, turn) - smoothstep(0.5, 0.56, turn);
                float3 show = seated > 0.5 ? float3(SeatedA, SeatedB, slow) : float3(CalmA, CalmB, slow);
                // El canto: al mismo compás, con apenas un desfase.
                float kind = frac(phase * 13.7), swing = 0.5 - 0.5 * cos(Turn * (beat + 0.14 * phase));
                float3 chant = kind < ChantShare ? float3(swing < 0.5 ? ChantA : ChantMid, swing < 0.5 ? ChantMid : ChantB, smoothstep(0.15, 0.85, frac(swing * 1.999)))
                             : kind < ClapShare ? float3(ClapOpen, Clap, smoothstep(0.2, 0.8, 0.5 - 0.5 * cos(Turn * (2.0 * beat + 0.1 * phase))))
                             : float3(ArmsWide, Fists, smoothstep(0.1, 0.9, swing));
                show = Change(show, chant, smoothstep(0.0, 0.1, agitation - lerp(0.1, 0.3, seated) - 0.7 * calm));
                show = Change(show, float3(Suffer, CalmB, step(SufferShare, kind)), smoothstep(0.0, 0.1, _FootballCrowdMood.x - 0.7 * calm));
                float party = frac(time * (1.7 + 0.6 * calm) + phase - sector);
                show = Change(show, float3(ArmsWide, Fists, smoothstep(0.1, 0.9, 0.5 - 0.5 * cos(Turn * party))), smoothstep(0.0, 0.1, _FootballCheer.w - 0.55 * calm));

                float up = abs(sin(HalfTurn * (beat * 2.0 + 0.12 * phase))) * HopHeight * smoothstep(0.55, 0.95, agitation) * (1.0 - seated)
                         + max(0.0, sin(Turn * party)) * JumpHeight * _FootballCrowd.w;
                float slide = SlideShare * (deep.x * (p.x < 0.0 ? _FootballCheer.x : _FootballCheer.y) + deep.y * _FootballCheer.z) / (deep.x + deep.y + 0.001);
                p.xz -= sign(p.xz) * deep * slide;
                p.y += up - SlideDrop * slide * (deep.x + deep.y);

                // De frente a la cámara, con el retrato de costado cuando se la ve de costado.
                float2 towards = normalize(_WorldSpaceCameraPos.xz - p.xz + 1e-4), right = float2(-towards.y, towards.x);
                float side = dot(facing, right), view = step(0.5 + 0.24 * (calm - 0.5), abs(atan2(side, dot(facing, towards))));
                float mirror = view > 0.5 ? (side < 0.0 ? -1.0 : 1.0) : 1.0 - 2.0 * flip;
                float big = max(Wide(show.x) * step(show.z, 0.999), Wide(show.y) * step(0.001, show.z)), tall = 0.72 + 0.15 * (input.data.x + 1.0);
                float2 crop = float2(lerp(0.6, 1.0, big), lerp(lerp(0.84, 0.66, seated), 1.0, big));
                float x = (cornerX - 0.5) * crop.x, y = cornerY * crop.y;
                float2 at = float2(0.5 + x * mirror, y);
                output.from = CellUv(look, view, show.x, at);
                output.to = CellUv(look, view, show.y, at);
                output.blend = (half)show.z;

                // Desde arriba, el rectángulo se recuesta a medias para que la persona no se vea aplastada.
                float3 sight = normalize(p + float3(0.0, 1.0, 0.0) - _WorldSpaceCameraPos), lift = normalize(lerp(float3(0.0, 1.0, 0.0), normalize(float3(0.0, 1.0, 0.0) - sight * sight.y), 0.5));
                float high = (y * _CrowdCell.y - _CrowdCell.z) * tall, lean = 0.035 * sin(time * (0.8 + 0.5 * calm) + phase * Turn) * (0.4 + agitation) * high;
                p += float3(right.x, 0.0, right.y) * (x * _CrowdCell.x * tall * (0.95 + 0.13 * frac(phase * 5.3)) + lean) + lift * high;
                output.tint = (half3)(input.color.rgb * 1.2 * _LightGain * lerp(0.46, 1.08, clamp(high * 0.5, 0.0, 1.1)));
                output.positionCS = TransformWorldToHClip(p);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 c = lerp((half4)SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.from), (half4)SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.to), input.blend);
                clip(c.a - 0.35h);
                half edge = saturate((c.a - 0.5h) / max(fwidth(c.a), 0.0001h) + 0.5h); // borde neto: con suavizado de bordes, el contorno sale sin dientes
                return half4(c.rgb / c.a * input.tint, edge);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
