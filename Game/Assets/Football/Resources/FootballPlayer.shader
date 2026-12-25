// Material de los jugadores (URP), apto para gama baja. Una sola textura chica y compartida (atlas R8 de 256x256, 64 KB) para el
// dorsal y el escudo; el resto es color por vértice:
//  - color por vértice (las piezas de un jugador van juntas en una malla) y, en el alfa del vértice, el tipo de material:
//    1 piel, 0,75 tela, 0,5 botines, 0,25 pelo (lo pone PlayerModel);
//  - difuso envolvente (wrap) con la luz principal del estadio, para que las sombras no queden negras;
//  - luz de borde sutil para recortar la silueta sobre el césped;
//  - pliegues suaves en la tela (camiseta, pantalón, medias) según la posición en la malla;
//  - brillo especular en botines (fino e intenso) y en el pelo (ancho y suave);
//  - suciedad en la parte baja del cuerpo que crece con los minutos;
//  - piel con calidez subdérmica en la zona de penumbra y brillo de sudor que crece con los minutos (máscara en la UV.x);
//  - tela mate con trama fina y pliegues más marcados donde la máscara lo indica (UV.y: cintura, codos, ingle, tobillos).
// Las máscaras las pone SkinnedBodyGeometry; las mallas sin UV (público) usan los pliegues de siempre y no sudan.
//  - dorsal en la espalda y escudo en el pecho: la camiseta trae una proyección plana (UV2), qué dígitos y escudo (UV3) y el color de la
//    tinta (UV4); el shader lee la cobertura del atlas global _FootballAtlas y la mezcla con el color de la tela (sin geometría extra,
//    sin recorte de píxeles y sin MaterialPropertyBlock). Las mallas sin esos canales leen ceros y no dibujan nada;
//  - segunda pasada «PlanarShadow»: proyecta la silueta sobre el césped según la luz global (calidad MEDIA y ALTA), con stencil para que las
//    piernas y los brazos superpuestos no oscurezcan dos veces. El público usa Football/Crowd, que toma solo la primera pasada (UsePass).
// Todas las propiedades del material están en el CBUFFER UnityPerMaterial (compatible con el agrupado SRP Batcher); los
// valores que cambian en juego son globales (_FootballRim, _FootballDirt, _FootballLightDir, _FootballLightAmount), así no
// hace falta MaterialPropertyBlock ni se crean objetos por fotograma.
// Si el dispositivo no lo admite, Materials.cs usa el material plano de siempre (no aparece la pantalla rosa).
Shader "Football/Player"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _RimColor ("Color del borde", Color) = (1, 0.97, 0.9, 1)
        _RimPower ("Dureza del borde", Range(0.5, 8)) = 3.5
        _RimStrength ("Intensidad del borde", Range(0, 1)) = 0.22
        _DirtColor ("Color de la suciedad", Color) = (0.22, 0.17, 0.1, 1)
        _DirtHeight ("Altura de la suciedad (m)", Range(0, 1.5)) = 0.75
        _Wrap ("Difuso envolvente", Range(0, 1)) = 0.5
        _LightGain ("Ganancia de la luz", Range(0, 2)) = 0.95
        _Ambient ("Luz ambiente", Range(0, 1)) = 0.3
        _FoldStrength ("Pliegues de la tela", Range(0, 0.5)) = 0.08
        _FoldFrequency ("Frecuencia de los pliegues", Range(1, 80)) = 34
        _BootSpecular ("Brillo de los botines", Range(0, 2)) = 0.7
        _BootGloss ("Dureza del brillo de los botines", Range(4, 128)) = 48
        _HairSpecular ("Brillo del pelo", Range(0, 1)) = 0.22
        _HairGloss ("Dureza del brillo del pelo", Range(2, 64)) = 10
        _SubsurfaceColor ("Color subdérmico", Color) = (0.85, 0.25, 0.15, 1)
        _Subsurface ("Intensidad subdérmica", Range(0, 1)) = 0.18
        _SweatSpecular ("Brillo del sudor", Range(0, 1)) = 0.35
        _SweatGloss ("Dureza del brillo del sudor", Range(4, 128)) = 40
        _SkinSmoothness ("Suavidad de la piel (seca)", Range(0, 1)) = 0.3
        _SkinTZoneBoost ("Suavidad extra de la zona T con sudor", Range(0, 1)) = 0.25
        _SkinSpecular ("Brillo de la piel", Range(0, 1)) = 0.45
        _SkinGlossDull ("Dureza del brillo con piel mate", Range(2, 64)) = 6
        _SkinGlossSmooth ("Dureza del brillo con piel suave", Range(8, 128)) = 60
        _SkinRimColor ("Color del borde de la piel", Color) = (1, 0.58, 0.38, 1)
        _SkinRimStrength ("Intensidad del borde de la piel", Range(0, 1)) = 0.3
        _WeaveStrength ("Trama de la tela", Range(0, 0.3)) = 0.05
        _WeaveFrequency ("Frecuencia de la trama", Range(50, 600)) = 260
        _ShadowColor ("Color de la sombra proyectada", Color) = (0.02, 0.08, 0.03, 1)
        _ShadowStrength ("Intensidad de la sombra proyectada", Range(0, 1)) = 0.4
        _ShadowHeight ("Altura del plano de la sombra (m)", Range(0, 0.1)) = 0.015
        _Cull ("Caras", Float) = 0
        _CrowdBounce ("Rebote del público (0 = apagado)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Body"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half4 _DirtColor;
                half _DirtHeight;
                half _Wrap;
                half _LightGain;
                half _Ambient;
                half _FoldStrength;
                half _FoldFrequency;
                half _BootSpecular;
                half _BootGloss;
                half _HairSpecular;
                half _HairGloss;
                half4 _SubsurfaceColor;
                half _Subsurface;
                half _SweatSpecular;
                half _SweatGloss;
                half _SkinSmoothness;
                half _SkinTZoneBoost;
                half _SkinSpecular;
                half _SkinGlossDull;
                half _SkinGlossSmooth;
                half4 _SkinRimColor;
                half _SkinRimStrength;
                half _WeaveStrength;
                half _WeaveFrequency;
                half4 _ShadowColor;
                half _ShadowStrength;
                half _ShadowHeight;
                half _Cull;
                half _CrowdBounce;
            CBUFFER_END

            // Globales (fuera del CBUFFER: no rompen el agrupado SRP).
            half _FootballRim;
            half _FootballDirt;
            half4 _FootballLightDir;   // dirección hacia la luz principal (focos del estadio), normalizada
            half _FootballLightAmount; // 0 = sin sombreado ni brillos (calidad baja), 1 = volumen completo
            half _FootballSweat;       // 0 al empezar, 1 al final del partido
            half _FootballShadow;      // 1 = sombra proyectada encendida (calidad MEDIA y ALTA)
            float4 _FootballCrowd;      // público: x, y, z = agitación de la cabecera izquierda, la derecha y el lateral (0–1); w = cuánto salta festejando un gol (0–1)
            float4 _FootballCrowdPitch; // público: x = medio largo y y = medio ancho de la cancha (m), para saber en qué tribuna está cada vértice; z = distancia de la línea a la primera fila
            float4 _FootballCheer;      // público, gol del local: x, y, z = avalancha de la cabecera izquierda, la derecha y el lateral (0–1); w = brazos en alto (0–1)
            TEXTURE2D(_FootballAtlas);
            SAMPLER(sampler_FootballAtlas);
            TEXTURE2D(_FootballFace);         // cara: R cejas, G ojos y labios, B iris y pupila, A sombras (FaceAtlas.cs)
            SAMPLER(sampler_FootballFace);
            TEXTURE2D(_FootballNames);        // apellidos de la espalda: una fila por jugador (PlayerNames.cs)
            SAMPLER(sampler_FootballNames);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR; // rgb: color de la pieza; a: tipo de material
                float2 masks : TEXCOORD0; // x: sudor (piel), y: pliegues (tela); 0 si la malla no las trae
                float3 rest : TEXCOORD1;  // posición en reposo (malla con huesos): pliegues y trama pegados a la tela
                float3 decalUv : TEXCOORD2;   // proyección plana del decal: x, y = parche; z = −1 dorsal, +1 escudo, 0 nada
                float3 decalData : TEXCOORD3; // x = decena (−1 si no hay), y = unidad (−1 si no hay dorsal), z = variante de escudo (−1 si no hay)
                float3 ink : TEXCOORD4;       // color de la tinta
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : TEXCOORD0;   // rgb color, a tipo de material
                half3 normalWS : TEXCOORD1;
                half3 viewWS : TEXCOORD2;
                half dirt : TEXCOORD3;
                half fold : TEXCOORD4;
                half2 masks : TEXCOORD5;
                half weave : TEXCOORD6;
                float3 decalUv : TEXCOORD7;
                half3 decalData : TEXCOORD8;
                half3 ink : TEXCOORD9;
            };

            // Rebote del público (solo con _CrowdBounce encendido): dos ondas continuas sobre la posición hacen que los vecinos suban y bajen desfasados, sin saltos
            // entre las piezas de una misma figura. Altura (m) y velocidad (rad/s) en reposo y con la hinchada agitada, y el salto de los festejos.
            static const float CrowdIdleHeight = 0.02, CrowdAgitatedHeight = 0.14, CrowdIdleSpeed = 2.6, CrowdAgitatedSpeed = 6.2;
            static const float CrowdJumpHeight = 0.3, CrowdJumpSpeed = 9.0, CrowdEndMargin = 1.0, CrowdLateralDepth = 8.0;
            // Festejo: los brazos cuelgan hasta CrowdArmReach (m) y ese largo viene en la última décima del alfa; la avalancha baja la tribuna una parte de su profundidad por su cuesta.
            static const float CrowdArmReach = 0.8, CrowdArmAlpha = 0.1, CrowdArmLift = 2.9, CrowdArmWave = 0.35, CrowdSurge = 0.3, CrowdSlope = 0.5;

            // Gol del local: brazos en alto y avalancha hacia el alambrado. Igual que cheer() de Web/gl.js.
            float3 CrowdCheer(float3 p, half alpha)
            {
                float2 deep = max(abs(p.xz) - _FootballCrowdPitch.xy - _FootballCrowdPitch.z, 0.0), towards = -sign(p.xz) * deep / (deep.x + deep.y + 0.001);
                float drop = (1.0 - alpha) / CrowdArmAlpha * CrowdArmReach;
                float angle = CrowdArmLift * _FootballCheer.w * (1.0 - CrowdArmWave * (0.5 + 0.5 * sin(_Time.y * CrowdJumpSpeed + 1.3 * p.x + 1.1 * p.z)));
                p.y += drop * (1.0 - cos(angle));
                p.xz += towards * drop * sin(angle);
                float surge = CrowdSurge * (deep.x * (p.x < 0.0 ? _FootballCheer.x : _FootballCheer.y) + deep.y * _FootballCheer.z) / (deep.x + deep.y + 0.001);
                p.xz -= sign(p.xz) * deep * surge;
                p.y -= CrowdSlope * surge * (deep.x + deep.y);
                return p;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_CrowdBounce > 0.5h)
                {
                    bool endStand = abs(positionWS.x) > _FootballCrowdPitch.x + CrowdEndMargin && abs(positionWS.z) < _FootballCrowdPitch.y + CrowdLateralDepth;
                    float agitation = endStand ? (positionWS.x < 0.0 ? _FootballCrowd.x : _FootballCrowd.y) : _FootballCrowd.z;
                    float speed = lerp(CrowdIdleSpeed, CrowdAgitatedSpeed, agitation);
                    float waveA = sin(_Time.y * speed + 1.9 * positionWS.x + 2.7 * positionWS.z);
                    float waveB = sin(_Time.y * speed * 1.37 + 3.1 * positionWS.x - 2.3 * positionWS.z);
                    float bounce = (0.5 + 0.25 * waveA + 0.25 * waveB) * lerp(CrowdIdleHeight, CrowdAgitatedHeight, agitation);
                    float jump = abs(sin(_Time.y * CrowdJumpSpeed + 0.6 * positionWS.x + 0.9 * positionWS.z)) * CrowdJumpHeight * _FootballCrowd.w;
                    positionWS.y += bounce + jump;
                    if (dot(_FootballCheer, _FootballCheer) > 0.0)
                    {
                        positionWS = CrowdCheer(positionWS, input.color.a);
                    }
                }

                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                output.color = half4(input.color.rgb * _BaseColor.rgb, input.color.a);

                // Suciedad: solo cerca de los pies, con un patrón irregular según la posición para que no sea una franja lisa.
                half low = saturate(1.0h - positionWS.y / max(_DirtHeight, 0.01h));
                half noise = frac(sin(dot(floor(positionWS.xz * 7.0), float2(12.9898, 78.233))) * 43758.5453);
                output.dirt = saturate(low * low * _FootballDirt * (0.6h + 0.4h * noise));

                // Pliegues: ondas suaves e inclinadas en el espacio de la pieza. En la malla con huesos se usa la posición de
                // reposo, así acompañan a la tela al moverse en lugar de «nadar»; las mallas sin ese canal usan la suya.
                float hasRest = step(1e-6, dot(input.rest, input.rest));
                float3 p = lerp(input.positionOS.xyz, input.rest, hasRest);
                output.fold = (half)(p.y * _FoldFrequency + p.x * _FoldFrequency * 0.6 + sin(p.z * _FoldFrequency * 0.5) * 1.5);
                output.masks = (half2)input.masks;
                output.decalUv = input.decalUv;
                output.decalData = (half3)input.decalData;
                output.ink = (half3)input.ink;
                // Trama: dos ondas cruzadas finas en el espacio de la pieza (se interpolan; no hace falta textura).
                output.weave = (half)(sin(p.x * _WeaveFrequency + p.y * _WeaveFrequency) * sin(p.y * _WeaveFrequency - p.z * _WeaveFrequency));
                return output;
            }

            // Franja del apellido en coordenadas del parche del dorsal (0–1 = el número): ancho (parches), borde inferior, alto y filas de la textura.
            static const float BraidAxisY = 0.15, BraidRowsPerRadian = 6.3, BraidWeave = 480.0; // eje frente-nuca (altura en la cabeza), filas por radián y frecuencia de la trama
            static const float FaceLipEyeSplit = 0.45;
            static const half3 FaceLipTone = half3(0.8h, 0.56h, 0.54h), FaceEyeWhite = half3(0.93h, 0.92h, 0.88h), FaceIris = half3(0.2h, 0.12h, 0.07h), FacePupil = half3(0.03h, 0.03h, 0.03h);
            static const float NameWidth = 2.25, NameBottom = 1.0, NameHeight = 0.23, NameRows = 32.0;
            static const float NameRingU = 0.9 / 128.0, NameRingV = 0.9 / 320.0, NumberRing = 2.4 / 256.0; // grosor del contorno, en texeles de cada textura

            // Contorno de la tinta del dorsal y el nombre: oscuro si la tinta es clara y claro si es oscura, así se lee sobre cualquier franja, raya o banda.
            half3 InkOutline(half3 ink)
            {
                return (dot(ink, half3(0.299h, 0.587h, 0.114h)) > 0.5h) ? half3(0.05h, 0.05h, 0.05h) : half3(0.97h, 0.97h, 0.97h);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = normalize(input.viewWS);
                half3 l = _FootballLightDir.xyz;
                half id = input.color.a;
                half fabric = step(0.6h, id) * step(id, 0.9h);
                half boots = step(0.4h, id) * step(id, 0.6h);
                half hair = step(id, 0.4h);
                half skin = step(0.9h, id);
                half sweatMask = input.masks.x;
                half foldMask = input.masks.y + step(input.masks.y, 0.0001h); // sin máscara: pliegues de siempre

                // Difuso envolvente: la luz «da la vuelta» un poco, como en la piel y la tela reales.
                half ndl = dot(n, l);
                half wrapped = saturate((ndl + _Wrap) / (1.0h + _Wrap));
                half diffuse = lerp(1.0h, wrapped * _LightGain + _Ambient, _FootballLightAmount);

                half fold = 1.0h - _FoldStrength * fabric * foldMask * (0.5h + 0.5h * sin(input.fold)) * _FootballLightAmount;
                fold *= 1.0h - _WeaveStrength * fabric * (0.5h + 0.5h * input.weave) * _FootballLightAmount;

                // Piel: la luz que atraviesa la piel calienta la penumbra (subdérmica, barata: sin texturas ni pasadas).
                half terminator = saturate(1.0h - abs(ndl)) * skin * _Subsurface * _FootballLightAmount;

                half3 h = normalize(l + v);
                half nh = saturate(dot(n, h));
                // Piel: suavidad baja y pareja (mate) que sube con el sudor, sobre todo en la zona T (frente y nariz, donde la máscara vale más).
                half skinSmooth = saturate(_SkinSmoothness + sweatMask * _FootballSweat * _SkinTZoneBoost);
                half skinGloss = lerp(_SkinGlossDull, _SkinGlossSmooth, skinSmooth);
                half skinSpec = skin * pow(nh, skinGloss) * skinSmooth * _SkinSpecular
                                + skin * sweatMask * _FootballSweat * pow(nh, _SweatGloss) * _SweatSpecular;
                half specular = (boots * pow(nh, _BootGloss) * _BootSpecular + hair * pow(nh, _HairGloss) * _HairSpecular + skinSpec)
                                * _FootballLightAmount * step(0.0h, ndl);

                half edge = pow(1.0h - saturate(abs(dot(n, v))), _RimPower) * _FootballRim;
                half rim = edge * _RimStrength * (1.0h - skin);
                half3 skinRim = _SkinRimColor.rgb * edge * _SkinRimStrength * skin; // borde cálido: la luz atraviesa orejas y bordes de la cara

                // Decales de la camiseta: dorsal en la espalda (z < 0) y escudo en el pecho (z > 0), leídos del atlas por la proyección plana.
                half3 albedo = input.color.rgb;
                half flag = (half)input.decalUv.z;
                // Trenzas pegadas (flag 3): filas de frente a nuca, en x de la cabeza, con una trama que sube y baja; entre filas se ve el cuero cabelludo (el color del vértice).
                if (flag > 2.5h)
                {
                    // Las filas son meridianos alrededor del eje frente-nuca (ángulo de x, y respecto de ese eje): paralelas arriba y bajando hacia las orejas por los costados.
                    float2 around = float2(input.decalUv.x, input.decalUv.y - BraidAxisY);
                    half d = abs(frac(atan2(around.x, around.y) * BraidRowsPerRadian) - 0.5h) * 2.0h;
                    half ridge = 1.0h - smoothstep(0.42h, 0.62h, d);
                    half weave = 0.5h + 0.5h * sin(length(around) * BraidWeave);
                    albedo = lerp(albedo, input.ink * lerp(0.7h, 1.15h, weave), ridge * 0.95h);
                }
                // Cara: se proyecta de frente en la cabeza (flag 2); las máscaras de la textura se tiñen con la piel, el pelo (tinta del vértice) y colores fijos.
                else if (flag > 1.5h)
                {
                    float2 faceUv = input.decalUv.xy;
                    if (faceUv.x > 0.0 && faceUv.x < 1.0 && faceUv.y > 0.0 && faceUv.y < 1.0)
                    {
                        // La textura trae cuatro caras en una grilla de 2 × 2; decalData.z dice cuál lleva este jugador.
                        half variant = floor(input.decalData.z + 0.5h);
                        float2 cell = float2(fmod(variant, 2.0h), floor(variant * 0.5h));
                        half4 f = SAMPLE_TEXTURE2D_LOD(_FootballFace, sampler_FootballFace, (faceUv + cell) * 0.5, 0);
                        half isEye = step(FaceLipEyeSplit, faceUv.y);
                        half3 face = lerp(albedo, albedo * FaceLipTone, f.g * (1.0h - isEye));                    // labios: la piel un poco más rojiza y oscura (se adapta a cada tono)
                        face = lerp(face, FaceEyeWhite, f.g * isEye * 0.95h);                              // esclerótica
                        face = lerp(face, lerp(FaceIris, input.ink, step(2.15h, flag)), saturate(f.b * 1.7h)); // iris (la malla del ojo, flag 2,3, lo tiñe con el color de ojos del vértice)
                        face = lerp(face, FacePupil, smoothstep(0.8h, 1.0h, f.b));                         // pupila
                        face = lerp(face, input.ink * 0.85h, f.r * 0.9h);                                  // cejas
                        face *= 1.0h - (f.a - 0.05h) * 0.6h;                                               // sombras (párpados, boca, fosas) y poros: A vale 0,05 sin sombra
                        albedo = face;
                    }
                }
                else if (abs(flag) > 0.95h) // en el costado, donde la espalda pasa al pecho, la proyección se estira y dejaba motas de tinta
                {
                    float2 patch = input.decalUv.xy;
                    half cell = -1.0h;
                    float local = 0.0;
                    if (flag < 0.0h)
                    {
                        // Con dos dígitos, cada uno ocupa la mitad del parche; con uno, el del medio.
                        if (input.decalData.x >= 0.0h) { cell = patch.x < 0.5 ? input.decalData.x : input.decalData.y; local = frac(patch.x * 2.0); }
                        else if (patch.x >= 0.25 && patch.x <= 0.75) { cell = input.decalData.y; local = (patch.x - 0.25) * 2.0; }
                    }
                    else if (input.decalData.z >= 0.0h)
                    {
                        cell = 10.0h + input.decalData.z;
                        local = patch.x;
                    }

                    // Apellido sobre el dorsal (solo espalda): una franja encima del parche del número; decalData.z trae la fila (−1 = sin nombre).
                    if (flag < 0.0h && input.decalData.z >= 0.0h)
                    {
                        float nameU = (input.decalUv.x - 0.5) / NameWidth + 0.5;
                        float nameV = (input.decalUv.y - NameBottom) / NameHeight;
                        if (nameU >= 0.0 && nameU <= 1.0 && nameV >= 0.0 && nameV <= 1.0)
                        {
                            float2 nameUv = float2(nameU, (input.decalData.z + nameV) / NameRows);
                            half nameCoverage = SAMPLE_TEXTURE2D_LOD(_FootballNames, sampler_FootballNames, nameUv, 0).r;
                            half nameRing = max(max(SAMPLE_TEXTURE2D_LOD(_FootballNames, sampler_FootballNames, nameUv + float2(NameRingU, 0.0), 0).r,
                                                    SAMPLE_TEXTURE2D_LOD(_FootballNames, sampler_FootballNames, nameUv - float2(NameRingU, 0.0), 0).r),
                                                max(SAMPLE_TEXTURE2D_LOD(_FootballNames, sampler_FootballNames, nameUv + float2(0.0, NameRingV), 0).r,
                                                    SAMPLE_TEXTURE2D_LOD(_FootballNames, sampler_FootballNames, nameUv - float2(0.0, NameRingV), 0).r));
                            albedo = lerp(albedo, InkOutline(input.ink), smoothstep(0.2h, 0.5h, nameRing) * 0.94h);
                            albedo = lerp(albedo, input.ink, smoothstep(0.35h, 0.6h, nameCoverage) * 0.94h);
                        }
                    }

                    if (cell >= 0.0h && patch.x >= 0.0 && patch.x <= 1.0 && patch.y >= 0.0 && patch.y <= 1.0)
                    {
                        float2 cellOrigin = float2(fmod(cell, 4.0), floor(cell * 0.25));
                        float2 atlasUv = (cellOrigin + float2(local, patch.y) * 0.875 + 0.0625) * 0.25; // margen de 4 px por celda
                        half coverage = SAMPLE_TEXTURE2D_LOD(_FootballAtlas, sampler_FootballAtlas, atlasUv, 0).r;
                        half ring = max(max(SAMPLE_TEXTURE2D_LOD(_FootballAtlas, sampler_FootballAtlas, atlasUv + float2(NumberRing, 0.0), 0).r,
                                            SAMPLE_TEXTURE2D_LOD(_FootballAtlas, sampler_FootballAtlas, atlasUv - float2(NumberRing, 0.0), 0).r),
                                        max(SAMPLE_TEXTURE2D_LOD(_FootballAtlas, sampler_FootballAtlas, atlasUv + float2(0.0, NumberRing), 0).r,
                                            SAMPLE_TEXTURE2D_LOD(_FootballAtlas, sampler_FootballAtlas, atlasUv - float2(0.0, NumberRing), 0).r));
                        albedo = lerp(albedo, InkOutline(input.ink), smoothstep(0.3h, 0.55h, ring) * 0.94h);
                        albedo = lerp(albedo, input.ink, smoothstep(0.42h, 0.58h, coverage) * 0.94h);
                    }
                }

                half3 color = lerp(albedo, _DirtColor.rgb, input.dirt) * diffuse * fold;
                color += input.color.rgb * _SubsurfaceColor.rgb * terminator;
                color += specular.xxx + _RimColor.rgb * rim + skinRim;
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // Sombra proyectada sobre el césped: aplasta la silueta en el plano y = _ShadowHeight siguiendo la luz global. Se mezcla con el fondo
        // (la cancha se dibuja antes: los jugadores usan una cola de dibujo posterior) y el stencil deja pasar un solo fragmento por píxel.
        Pass
        {
            Name "PlanarShadow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil
            {
                Ref 1
                Comp NotEqual
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half4 _DirtColor;
                half _DirtHeight;
                half _Wrap;
                half _LightGain;
                half _Ambient;
                half _FoldStrength;
                half _FoldFrequency;
                half _BootSpecular;
                half _BootGloss;
                half _HairSpecular;
                half _HairGloss;
                half4 _SubsurfaceColor;
                half _Subsurface;
                half _SweatSpecular;
                half _SweatGloss;
                half _SkinSmoothness;
                half _SkinTZoneBoost;
                half _SkinSpecular;
                half _SkinGlossDull;
                half _SkinGlossSmooth;
                half4 _SkinRimColor;
                half _SkinRimStrength;
                half _WeaveStrength;
                half _WeaveFrequency;
                half4 _ShadowColor;
                half _ShadowStrength;
                half _ShadowHeight;
                half _Cull;
                half _CrowdBounce;
            CBUFFER_END

            half4 _FootballLightDir;
            half _FootballShadow;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings VertShadow(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float3 l = _FootballLightDir.xyz;
                float height = max(p.y - _ShadowHeight, 0.0);
                // Se desplaza el vértice por el rayo de luz hasta el plano del césped (la luz nunca queda casi horizontal).
                float3 onGround = p - l * (height / max(l.y, 0.25));
                onGround.y = _ShadowHeight;
                output.positionCS = TransformWorldToHClip(onGround);
                if (_FootballShadow < 0.5h)
                {
                    output.positionCS = float4(2.0, 2.0, 2.0, 1.0); // apagada: el triángulo queda fuera de la pantalla
                }

                return output;
            }

            half4 FragShadow(ShadowVaryings input) : SV_Target
            {
                return half4(_ShadowColor.rgb, _ShadowStrength);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
