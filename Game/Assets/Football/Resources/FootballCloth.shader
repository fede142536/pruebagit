// Telas de la hinchada (D-223): telón, banderones, banderas en su mástil, cintas y trapos, todas con la misma imagen (StandBanners.cs). La malla está quieta y la GPU la hace
// ondear con el viento y el movimiento de la tribuna, despliega el telón de abajo hacia arriba y hace ir y venir las banderas. Datos de cada vértice (ClothSheet.cs):
//  - normal: hacia dónde se infla la tela;
//  - color: r = amplitud de la onda (× 0,5 m); g = lugar en la onda (× 4; en las banderas, metros desde el mástil); b = altura sobre la mano que la lleva (× 5 m; en el telón,
//    el largo × 20 m; 0 = sin mástil); a = en qué momento se despliega (1 = siempre a la vista; 0,996 = se guarda mientras está el telón);
//  - uv: x = u + 2 × número de tela (par o impar: para qué lado flamea la bandera); y = v.
// La cuenta es la misma que la del programa «cloth» de Web/gl.js: si cambia en un lado, tiene que cambiar en el otro.
// Si el dispositivo no lo admite, quedan las tablas de colores de siempre (Materials.ClothAvailable).
Shader "Football/Cloth"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Imagen de las telas", 2D) = "white" {}
        _LightGain ("Ganancia de la luz", Range(0, 2)) = 0.95
        _Ambient ("Luz ambiente", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Cloth"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _LightGain;
                half _Ambient;
            CBUFFER_END

            float4 _FootballCrowd;      // x, y, z = agitación de cada tribuna (0–1)
            float4 _FootballCrowdPitch; // x = medio largo y y = medio ancho de la cancha (m); z = distancia de la línea a la primera fila
            float4 _FootballCheer;      // gol del local: x, y, z = avalancha de cada tribuna (0–1); w = brazos en alto (0–1)
            float4 _FootballCrowdMood;  // z = viento acumulado; w = telón (0–1 se despliega; 1–2 se guarda)
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 outward : NORMAL;
                float4 data : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half shade : TEXCOORD1;
            };

            static const float Turn = 6.2832;
            static const float AmplitudeScale = 0.5, WaveScale = 4.0, LeverScale = 5.0, TifoLength = 20.0, RevealSpan = 0.98;
            static const float AlwaysThere = 0.985, HiddenByTifo = 0.998, NoPole = 0.002;
            static const float SlideShare = 0.3, SlideDrop = 0.5;       // avalancha: igual que en FootballCrowdSprite.shader
            static const float TifoSlope = 0.55, TifoRun = 1.1;         // cuesta de la tribuna por la que sube el telón

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 p = TransformObjectToWorld(input.positionOS.xyz), outward = normalize(input.outward + 1e-6);
                float id = floor(input.uv.x * 0.5 + 0.01), phase = frac(id * 0.618), wind = _FootballCrowdMood.z;
                float amplitude = input.data.r * AmplitudeScale, wave = input.data.g * WaveScale, lever = input.data.b * LeverScale, reveal = input.data.a;
                output.uv = float2(input.uv.x - 2.0 * id, input.uv.y);
                float2 deep = max(abs(p.xz) - _FootballCrowdPitch.xy - _FootballCrowdPitch.z, 0.0);
                bool endStand = abs(p.x) > _FootballCrowdPitch.x + 1.0 && abs(p.z) < _FootballCrowdPitch.y + 8.0;
                float agitation = max(endStand ? (p.x < 0.0 ? _FootballCrowd.x : _FootballCrowd.y) : _FootballCrowd.z, _FootballCheer.w);
                float opened = min(_FootballCrowdMood.w, 1.0) * 1.02, folded = max(_FootballCrowdMood.w - 1.0, 0.0) * 1.02, angle;
                if (reveal < AlwaysThere)
                {
                    // Telón: lo que todavía no se desplegó espera, enrollado, en el borde.
                    float edge = clamp(reveal, folded, opened);
                    float3 down = normalize(endStand ? float3(-sign(p.x) * TifoRun, -TifoSlope, 0.0) : float3(0.0, -TifoSlope, -sign(p.z) * TifoRun));
                    p += down * ((edge - reveal) / RevealSpan * input.data.b * TifoLength);
                    amplitude *= smoothstep(0.0, 0.07, opened - reveal) * smoothstep(0.0, 0.07, reveal - folded + 0.035 * step(folded, 0.001));
                    angle = Turn * (wave - wind * 0.55 + phase);
                }
                else if (input.data.b > NoPole)
                {
                    // Bandera: el mástil va y viene en la mano, y la tela flamea más cuanto más lejos del mástil.
                    float along = wave * (fmod(id, 2.0) * 2.0 - 1.0);
                    float lean = lerp(0.13, 0.5, agitation) * sin(Turn * (wind * 0.33 + phase)) + 0.05 * sin(Turn * (wind * 0.87 + phase * 3.0)) + (phase - 0.5) * 0.24;
                    float out01 = reveal < HiddenByTifo ? 1.0 - smoothstep(0.1, 0.4, opened) * (1.0 - smoothstep(0.6, 0.9, folded)) : 1.0;
                    float c = cos(lean) * out01, s = sin(lean) * out01;
                    p += float3(abs(outward.z), 0.0, abs(outward.x)) * (along * c - lever * s - along);
                    p.y += along * s + lever * c - lever;
                    angle = Turn * (wave / 1.3 - wind * 1.7 + phase);
                    amplitude *= 0.7 + 0.6 * agitation;
                }
                else
                {
                    angle = Turn * (wave - wind * 0.6 + phase);
                }

                float slide = SlideShare * (deep.x * (p.x < 0.0 ? _FootballCheer.x : _FootballCheer.y) + deep.y * _FootballCheer.z) / (deep.x + deep.y + 0.001)
                            * step(NoPole, input.data.b) * step(AlwaysThere, reveal);
                p.xz -= sign(p.xz) * deep * slide;
                p.y -= SlideDrop * slide * (deep.x + deep.y);
                p += outward * (amplitude * (0.75 * sin(angle) + 0.25 * sin(angle * 2.3 + phase * 9.0)));
                float slope = cos(angle);
                output.shade = (half)(1.06 * _LightGain * (1.0 - min(amplitude * 2.6, 0.36) * (slope > 0.0 ? slope : slope * 0.25))); // el lomo de la onda queda a la sombra
                output.positionCS = TransformWorldToHClip(p);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4((half3)SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb * input.shade, 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
