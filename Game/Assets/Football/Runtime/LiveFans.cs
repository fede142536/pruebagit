using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Cómo se siente la gente de las primeras filas.</summary>
    public enum CrowdFeeling
    {
        /// <summary>Grita, salta y revolea.</summary>
        Joy,
        /// <summary>Callada: manos en la cabeza, brazos cruzados, alguno que se tapa la cara.</summary>
        Sorrow,
        /// <summary>Aplaude al equipo aunque no haya ganado.</summary>
        Thanks
    }

    /// <summary>
    /// Los hinchas de las primeras filas cuando la cámara corta a la tribuna en un festejo: personas en tres dimensiones, cada una con su forma de gritar el gol
    /// (salta con los puños, señala al cielo, aplaude arriba, se abraza con el de al lado o revolea la bufanda). Ocupan los lugares de los hinchas fotografiados, que mientras
    /// tanto no se dibujan (<see cref="Gap"/>). Fuera de ese plano están apagados y no cuestan nada.
    /// </summary>
    public sealed class LiveFans
    {
        private enum Gesture
        {
            Fists,
            Point,
            ClapHigh,
            Embrace,
            Whirl,
            /// <summary>No festeja: lo decide el ánimo.</summary>
            Quiet
        }

        private struct Fan
        {
            public LiveFigure Figure;
            public Gesture Gesture;
            public Transform Scarf;
            public float Phase, Tempo, Side;
            public Vector3 Seat;
        }

        private const int DistinctBodies = 12;
        private const uint ShirtShare = 55u; // de cada cien, los que seguro llevan una camiseta del club
        private const float PairGap = 0.25f, ScarfLength = 0.86f, ScarfWidth = 0.15f, ScarfDroop = 0.22f, ScarfLag = 0.9f, ScaleFrom = 0.93f, ScaleSpan = 0.09f, FaceSpread = 16f, SurgeForward = 0.10f;
        private static readonly int GapId = Shader.PropertyToID("_FootballCrowdGap");

        private readonly GameObject _group;
        private readonly Fan[] _fans;
        private readonly float _halfWidth;
        private float _clock, _surge;
        private bool _on;

        /// <summary>Lo que se les nota en la cara y en el cuerpo.</summary>
        public CrowdFeeling Mood { get; set; }

        /// <summary>Viste a los hinchas; quedan apagados hasta <see cref="Show"/>.</summary>
        /// <param name="parent">Padre en la escena.</param>
        /// <param name="meshes">Lista donde se anotan las mallas para liberarlas.</param>
        /// <param name="looks">Las personas de la hinchada (<see cref="FanWardrobe"/>).</param>
        /// <param name="count">Cuántos.</param>
        /// <param name="files">Filas de gente en el escalón.</param>
        /// <param name="spacing">Separación a lo largo de la fila (m).</param>
        /// <param name="fileGap">Separación entre filas (m).</param>
        /// <param name="scarfA">Color de las bufandas que revolean.</param>
        /// <param name="scarfB">El otro color.</param>
        public LiveFans(Transform parent, List<Mesh> meshes, FanLook[] looks, int count, int files, float spacing, float fileGap, Color scarfA, Color scarfB)
        {
            files = Mathf.Max(1, files);
            _group = new GameObject("HinchasDeCerca");
            _group.transform.SetParent(parent, false);
            _group.SetActive(false);
            Shader.SetGlobalVector(GapId, Vector4.zero);
            _fans = new Fan[count];
            int perFile = Mathf.Max(1, count / files), bodies = Mathf.Min(DistinctBodies, looks.Length), shirts = 0;
            _halfWidth = perFile * spacing * 0.5f;
            var mesh = new Mesh[bodies];
            Material[] materials = null;
            for (int b = 0; b < bodies; b++)
            {
                FanLook look = looks[b * looks.Length / bodies];
                shirts += look.Style == FanStyle.First || look.Style == FanStyle.Second ? 1 : 0; // van primeros
                mesh[b] = PlayerModel.BuildMesh(SkinnedBodyGeometry.Build(look.Spec, SkinnedBodyGeometry.FarLod), out materials);
                meshes.Add(mesh[b]);
            }

            var baker = new FigureBaker();
            baker.AddCloth(Vector3.zero, new Vector3(0f, 0f, ScarfLength), ScarfWidth, -ScarfDroop * 0.3f, Solid(scarfA), Solid(scarfB), 6);
            Mesh scarf = null;
            for (int i = 0; i < count; i++)
            {
                uint h = FanShapes.Mix(i * 7919 + 31);
                int file = i % files, place = i / files;
                var fan = new Fan { Phase = (h & 1023) / 1023f, Tempo = 0.88f + ((h >> 10) & 255) / 255f * 0.3f };
                // De a cinco lugares: dos abrazados, y los demás cada uno con lo suyo.
                int slot = (place + file * 2) % 5;
                fan.Gesture = slot < 2 ? Gesture.Embrace : slot == 2 ? ((h >> 18) % 3 == 0 ? Gesture.ClapHigh : Gesture.Point) : slot == 3 ? Gesture.Fists : ((h >> 20) & 1) == 0 ? Gesture.Whirl : Gesture.Fists;
                fan.Side = slot == 0 ? 1f : -1f;
                float along = (place + 0.5f - perFile * 0.5f) * spacing, yaw = ((h >> 22) / 1023f - 0.5f) * 2f * FaceSpread;
                if (fan.Gesture == Gesture.Embrace)
                {
                    uint pair = FanShapes.Mix((place - slot) * 104729 + file);
                    along += slot == 0 ? spacing * 0.5f - PairGap : PairGap - spacing * 0.5f;
                    fan.Phase = (pair & 1023) / 1023f; // los abrazados saltan juntos
                    fan.Tempo = 1f;
                    yaw = fan.Side * 9f;
                }

                fan.Seat = new Vector3(along, 0f, (file - (files - 1) * 0.5f) * -Mathf.Min(fileGap, 0.23f));
                int body = (int)((h >> 5) % (uint)(shirts > 0 && (h >> 25) % 100u < ShirtShare ? shirts : bodies));
                fan.Figure = new LiveFigure(_group.transform, "Hincha", mesh[body], materials);
                fan.Figure.Root.localScale = Vector3.one * (ScaleFrom + ((h >> 14) & 255) / 255f * ScaleSpan);
                fan.Figure.Root.localRotation = Quaternion.Euler(0f, yaw, 0f);
                if (fan.Gesture == Gesture.Whirl)
                {
                    if (scarf == null)
                    {
                        SkinnedMeshRenderer first = baker.Attach("Bufanda", _group.transform, meshes, false);
                        scarf = first.sharedMesh;
                        fan.Scarf = first.transform;
                    }
                    else
                    {
                        fan.Scarf = Copy(scarf);
                    }
                }

                _fans[i] = fan;
            }
        }

        private const float StillSway = 0.35f, ApplauseRate = 1.6f, ApplauseOpen = 0.2f;

        private static FigurePose Applauding(in Fan fan, float beat) =>
            fan.Phase < 0.55f ? FanPoses.Clapping(ApplauseOpen * FanPoses.Wave(beat * ApplauseRate)) : FanPoses.ArmsUp(0.06f + ApplauseOpen * FanPoses.Wave(beat * ApplauseRate), 1.9f, 0.16f);

        /// <summary>Cada uno lo sufre a su manera; no cambia mientras se lo ve.</summary>
        private static FigurePose Grieving(int person, in Fan fan)
        {
            switch ((person * 5 + 2) % 7)
            {
                case 0:
                case 3: return FanPoses.Suffering();
                case 1: return EndingPoses.FaceInHands();
                case 2: return FanPoses.Crossed(fan.Side);
                case 4: return FanPoses.Thinking();
                case 5: return EndingPoses.HandsOnHips(fan.Side, 1f);
                default: return FanPoses.Pockets(fan.Side);
            }
        }

        private Transform Copy(Mesh mesh)
        {
            var go = new GameObject("Bufanda");
            go.transform.SetParent(_group.transform, false);
            var skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.sharedMaterials = new[] { Materials.GetPlayer(Color.white) };
            skin.bones = new[] { go.transform };
            skin.rootBone = go.transform;
            skin.localBounds = mesh.bounds;
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            skin.receiveShadows = false;
            return go.transform;
        }

        private static Color Solid(Color c) => new Color(c.r, c.g, c.b, 1f);

        /// <summary>Los muestra en la primera fila de una cabecera.</summary>
        /// <param name="end">Cabecera: −1 o 1.</param>
        /// <param name="x">Distancia al centro de la cancha del medio del escalón (m).</param>
        /// <param name="top">Altura del escalón (m).</param>
        /// <param name="along">Centro del plano a lo ancho de la cancha (m).</param>
        /// <param name="depth">Hasta dónde se dejan de dibujar los hinchas fotografiados, desde el frente de la tribuna (m).</param>
        public void Show(float end, float x, float top, float along, float depth)
        {
            bool first = !_on;
            _on = true;
            _group.transform.localPosition = new Vector3(end * x, top, along);
            _group.transform.localRotation = Quaternion.Euler(0f, end < 0f ? 90f : -90f, 0f); // de cara a la cancha
            _group.SetActive(true);
            Shader.SetGlobalVector(GapId, new Vector4(end * depth, along, _halfWidth, 0f));
            if (first)
            {
                Update(0f, _surge); // ya en su lugar en el mismo cuadro del corte: si no, las primeras filas aparecen vacías un instante
            }
        }

        /// <summary>Los apaga: vuelven los hinchas fotografiados.</summary>
        public void Hide()
        {
            if (!_on)
            {
                return;
            }

            _on = false;
            _group.SetActive(false);
            Shader.SetGlobalVector(GapId, Vector4.zero);
        }

        /// <summary>Los mueve. No reserva memoria.</summary>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        /// <param name="surge">Avalancha (0–1): cuánto empujan hacia la baranda.</param>
        public void Update(float deltaTime, float surge)
        {
            if (!_on)
            {
                return;
            }

            _clock += deltaTime;
            _surge = surge;
            for (int i = 0; i < _fans.Length; i++)
            {
                Fan fan = _fans[i];
                float beat = _clock * fan.Tempo + fan.Phase, hop, swing;
                FigurePose pose;
                switch (Mood == CrowdFeeling.Joy ? fan.Gesture : Gesture.Quiet)
                {
                    case Gesture.Quiet:
                        hop = 0f;
                        pose = Mood == CrowdFeeling.Thanks ? Applauding(fan, beat) : Grieving(i, fan);
                        break;
                    case Gesture.Fists:
                        hop = FanPoses.Hop(beat * 2.1f) * 0.2f;
                        swing = FanPoses.Wave(beat * 1.05f);
                        pose = FigurePose.Lerp(FanPoses.ArmsUp(0.28f, 1.82f, 0.26f), FanPoses.ArmsUp(0.44f, 1.98f, 0.02f), swing);
                        break;
                    case Gesture.Point:
                        hop = FanPoses.Hop(beat * 1.7f) * 0.13f;
                        pose = FanPoses.Chant(0.35f + 0.65f * FanPoses.Wave(beat * 1.7f), 0.6f * (1f - FanPoses.Hop(beat * 1.7f)));
                        break;
                    case Gesture.ClapHigh:
                        hop = FanPoses.Hop(beat * 1.9f) * 0.14f;
                        pose = FanPoses.ArmsUp(Mathf.Lerp(0.075f, 0.34f, FanPoses.Wave(beat * 1.9f)), 1.99f, 0.12f);
                        break;
                    case Gesture.Embrace:
                        hop = FanPoses.Hop(beat * 2f) * 0.19f;
                        pose = FanPoses.Embraced(fan.Side, FanPoses.Wave(beat * 1f));
                        break;
                    default:
                        hop = FanPoses.Hop(beat * 1.8f) * 0.12f;
                        pose = FanPoses.Whirling(beat * 2.2f);
                        break;
                }

                // La primera fila se contagia por sectores. Los abrazados
                // mantienen el mismo pulso y amortiguan las caídas juntos.
                float pulse = 0f;
                if (Mood == CrowdFeeling.Joy)
                {
                    float centre = fan.Seat.x + (fan.Gesture == Gesture.Embrace ? fan.Side * PairGap : 0f);
                    pulse = 0.5f + 0.5f * Mathf.Sin(4.2f * _clock - centre * 0.78f + fan.Seat.z * 0.6f);
                    hop *= Mathf.Lerp(0.48f, 1f, pulse);
                    FanPoses.Land(ref pose, hop);
                    pose.Trunk.x += 8f * (1f - pulse) - 4f * surge;
                    pose.Head.x -= 6f * pulse;
                }

                float lively = Mood == CrowdFeeling.Joy ? 1f : StillSway;
                pose.Trunk.z += 5f * lively * Mathf.Sin(beat * 5.1f * lively);
                pose.Head.y += 14f * lively * Mathf.Sin(beat * 2.3f * lively + fan.Phase * 9f);
                fan.Figure.Show(pose);
                Vector3 at = fan.Seat + new Vector3(0f, hop, SurgeForward * surge * (0.7f + 0.3f * pulse));
                fan.Figure.Root.localPosition = at;
                if (fan.Scarf != null && fan.Scarf.gameObject.activeSelf != (Mood == CrowdFeeling.Joy))
                {
                    fan.Scarf.gameObject.SetActive(Mood == CrowdFeeling.Joy);
                }

                if (fan.Scarf != null && Mood == CrowdFeeling.Joy)
                {
                    // La bufanda sale de la mano hacia afuera del círculo, un poco atrasada y cayendo hacia la punta.
                    float turn = beat * 2.2f * Mathf.PI * 2f - ScarfLag;
                    fan.Scarf.position = fan.Figure.Bone(BodyBone.WristR).TransformPoint(new Vector3(0f, -0.09f, 0f));
                    fan.Scarf.rotation = fan.Figure.Root.rotation * Quaternion.LookRotation(new Vector3(Mathf.Cos(turn), -ScarfDroop + 0.19f * Mathf.Sin(turn * 2f), Mathf.Sin(turn)));
                }
            }
        }
    }
}
