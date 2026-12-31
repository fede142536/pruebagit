using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// El oscurecido de contacto bajo una persona: una mancha suave entre los pies que apoya, que se achica cuando salta y crece si está de rodillas o tirada. Acompaña a la sombra
    /// proyectada, que sola deja a la figura como flotando. Es un solo cuadrado por persona y solo de cerca: de lejos no se nota.
    /// </summary>
    public sealed class FootShade
    {
        private static Mesh _quad;

        private readonly Transform _spot, _figure, _ankleL, _ankleR, _hips;
        private readonly ShadeTuning _tuning = ViewTuning.Current.Shade;
        private readonly float _rest;

        /// <summary>Prepara la mancha, apagada.</summary>
        /// <param name="figure">Raíz de la persona: el piso está a su altura.</param>
        /// <param name="bones">Su esqueleto (<see cref="BodyBone"/>).</param>
        public FootShade(Transform figure, Transform[] bones)
        {
            _figure = figure;
            _ankleL = bones[(int)BodyBone.AnkleL];
            _ankleR = bones[(int)BodyBone.AnkleR];
            _hips = bones[(int)BodyBone.Pelvis];
            _rest = SkinnedBodyGeometry.BindPositions[(int)BodyBone.AnkleL].y;
            Material material = Materials.GetShade();
            if (material == null)
            {
                return;
            }

            _spot = new GameObject("Contacto").transform;
            _spot.SetParent(figure, false);
            _spot.gameObject.AddComponent<MeshFilter>().sharedMesh = Quad();
            var renderer = _spot.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _spot.gameObject.SetActive(false);
        }

        /// <summary>La acomoda a la pose de este cuadro. No reserva memoria.</summary>
        /// <param name="on">Se ve (la persona está cerca de la cámara).</param>
        /// <param name="airborne">Cuánto está levantada del piso la raíz de la persona (m).</param>
        public void Follow(bool on, float airborne)
        {
            if (_spot == null)
            {
                return;
            }

            Vector3 left = default, right = default, hips = default;
            float low = 0f, onLeft = 0f, onRight = 0f, most = 0f;
            if (on)
            {
                // En el espacio de la figura: cuánto apoya cada pie y cuánto bajó la cadera.
                left = _figure.InverseTransformPoint(_ankleL.position);
                right = _figure.InverseTransformPoint(_ankleR.position);
                hips = _figure.InverseTransformPoint(_hips.position);
                onLeft = Mathf.Clamp01(1f - (left.y + airborne - _rest) / _tuning.Lift);
                onRight = Mathf.Clamp01(1f - (right.y + airborne - _rest) / _tuning.Lift);
                low = Mathf.Clamp01((_tuning.LowHips - hips.y - airborne) / _tuning.LowHips);
                most = Mathf.Max(low, Mathf.Max(onLeft, onRight));
            }

            bool shown = most > 0.05f;
            if (_spot.gameObject.activeSelf != shown)
            {
                _spot.gameObject.SetActive(shown);
            }

            if (!shown)
            {
                return;
            }

            left.y = right.y = hips.y = 0f;
            float feet = Mathf.Max(onLeft + onRight, 0.001f), both = 2f * Mathf.Min(onLeft, onRight) / feet;
            Vector3 centre = Vector3.Lerp((left * onLeft + right * onRight) / feet, hips, onLeft + onRight > 0f ? low * 0.5f : 1f), apart = right - left;
            centre.y = _tuning.Height - airborne;
            float wide = (_tuning.Size + _tuning.LowSize * low) * most;
            _spot.localPosition = centre + Vector3.forward * _tuning.Ahead;
            _spot.localScale = new Vector3(wide + apart.magnitude * both, 1f, wide);
            _spot.localRotation = apart.sqrMagnitude > 1e-4f ? Quaternion.Euler(0f, -Mathf.Atan2(apart.z, apart.x) * Mathf.Rad2Deg, 0f) : Quaternion.identity;
        }

        /// <summary>Un cuadrado de un metro acostado en el piso, el mismo para todos.</summary>
        internal static Mesh Quad()
        {
            if (_quad != null)
            {
                return _quad;
            }

            _quad = new Mesh { name = "Contacto" };
            _quad.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) });
            _quad.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            _quad.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            _quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            _quad.RecalculateBounds();
            return _quad;
        }
    }
}
