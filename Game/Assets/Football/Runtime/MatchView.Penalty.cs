using UnityEngine;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>Penales a mano (D-271): cámara detrás del que patea, con el arco entero, y la mira sobre el arco.</summary>
    public sealed partial class MatchView
    {
        private bool _penaltyView;
        private float _penaltyHold, _penaltyEnd = 1f, _penaltyRun = 1f;
        private Vector3 _penaltyBall;
        private Transform _reticle, _reticleDot;
        private Renderer _reticleRenderer, _reticleDotRenderer;
        private const float ReticleAhead = 2.2f, ReticleDotSize = 0.13f, PenaltyPickMargin = 0.18f;

        /// <summary>La cámara está detrás del que patea un penal: se guardan el mapa, los nombres y la flecha del césped.</summary>
        public bool PenaltyView => _penaltyView;

        private void BuildReticle()
        {
            _reticle = Shape("MiraPenal", MeshKit.Ring, Color.white, Vector3.zero, Vector3.one);
            _reticleDot = Shape("PuntoMira", MeshKit.Disc, Color.white, Vector3.zero, Vector3.one);
            _reticleRenderer = _reticle.GetComponent<Renderer>();
            _reticleDotRenderer = _reticleDot.GetComponent<Renderer>();
            _reticle.gameObject.SetActive(false);
            _reticleDot.gameObject.SetActive(false);
        }

        private void UpdatePenaltyView(MatchSnapshot s, float deltaTime)
        {
            if (_review || _replayAngle != NoReplay)
            {
                return; // la repetición tiene sus propias cámaras
            }

            if (s.PenaltyScene)
            {
                if (!_penaltyView)
                {
                    SnapCamera();
                }

                _penaltyView = true;
                _penaltyHold = ViewTuning.Current.Camera.PenaltyHold;
                if (s.Phase == MatchPhase.SetPiece)
                {
                    _penaltyEnd = s.BallX < 0f ? -1f : 1f;
                    _penaltyBall = ToUnity(s.BallX, s.BallY, 0f);
                    int taker = s.TakerIndex;
                    if (taker >= 0 && Mathf.Abs(s.PlayerY[taker] - s.BallY) > 0.3f)
                    {
                        _penaltyRun = Mathf.Sign(s.PlayerY[taker] - s.BallY);
                        if (_officials != null)
                        {
                            _officials.PenaltySide = _penaltyRun;
                        }
                    }
                }

                return;
            }

            // En la tanda, entre un penal y otro se queda ahí; en el partido, lo justo para ver cómo terminó.
            _penaltyHold -= deltaTime;
            if (_penaltyView && !s.InShootout && _penaltyHold <= 0f)
            {
                _penaltyView = false;
                SnapCamera();
            }
        }

        private void PenaltyCamera(CameraTuning c, float deltaTime, out Vector3 position, out Vector3 lookAt)
        {
            position = _penaltyBall + new Vector3(-_penaltyEnd * c.PenaltyBehind, c.PenaltyHeight, -_penaltyRun * c.PenaltyAside);
            lookAt = new Vector3(_penaltyEnd * _pitch.HalfLength, c.PenaltyLook, 0f);
            float blend = _camReady ? 1f - Mathf.Exp(-c.TransitionSpeed * deltaTime) : 1f;
            _camPosition = Vector3.Lerp(_camPosition, position, blend);
            _camLook = Vector3.Lerp(_camLook, lookAt, blend);
            _camReady = true;
            position = _camPosition;
            lookAt = _camLook;
        }

        /// <summary>Mira sobre el arco del penal.</summary>
        /// <param name="show">Mostrar u ocultar.</param>
        /// <param name="saving">Es a dónde se tira el arquero (más grande: lo que cubre).</param>
        /// <param name="side">A lo ancho, en el sentido de la pantalla (−1 izquierda, 1 derecha).</param>
        /// <param name="height">De 0 (al ras) a 1 (debajo del travesaño).</param>
        /// <param name="charge">Carga del remate: la mira crece porque sale con más error.</param>
        public void SetPenaltyAim(bool show, bool saving, float side, float height, float charge)
        {
            show &= _penaltyView && _reticle != null;
            if (_reticle == null)
            {
                return;
            }

            if (_reticle.gameObject.activeSelf != show)
            {
                _reticle.gameObject.SetActive(show);
                _reticleDot.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            CameraTuning c = ViewTuning.Current.Camera;
            float size = saving ? c.PenaltySaveReticle * _penaltyScale : (c.PenaltyReticle + c.PenaltyReticleGrow * charge * charge) * _penaltyScale;
            var at = new Vector3(_penaltyEnd * _pitch.HalfLength, GoalLow + height * (GoalHigh - GoalLow), -_penaltyEnd * side * GoalReach);
            // Se dibuja más cerca de la cámara, sobre la misma línea de visión, para que el arquero no la tape.
            float near = 1f - ReticleAhead / Mathf.Max(1f, Mathf.Abs(at.x - _camPosition.x));
            at = Vector3.Lerp(_camPosition, at, near);
            size *= near;
            Quaternion facing = Quaternion.Euler(0f, 0f, 90f);
            _reticle.localPosition = at;
            _reticle.localRotation = facing;
            _reticle.localScale = new Vector3(size, 1f, size);
            _reticleDot.localPosition = at;
            _reticleDot.localRotation = facing;
            _reticleDot.localScale = new Vector3(ReticleDotSize, 1f, ReticleDotSize);
            Material m = _aimMaterials[saving || charge < 0.34f ? 0 : charge < 0.67f ? 1 : 2];
            _reticleRenderer.sharedMaterial = m;
            _reticleDotRenderer.sharedMaterial = m;
        }

        /// <summary>Reglas de la mira (las mismas del motor) y tamaño del arco de esta cancha.</summary>
        /// <param name="config">Configuración del partido.</param>
        public void SetPenaltyGoal(MatchConfig config)
        {
            GoalReach = 0.5f * config.Pitch.GoalWidth - config.Penalty.PostMargin;
            GoalLow = config.Penalty.AimLow;
            GoalHigh = config.Pitch.GoalHeight - config.Penalty.BarMargin;
            _penaltyScale = 0.5f * config.Pitch.GoalWidth / config.Penalty.ZoneGoal;
        }

        private float GoalReach = 3.3f, GoalLow = 0.2f, GoalHigh = 2.1f, _penaltyScale = 1f;

        /// <summary>Pasa un toque sobre el arco a la mira del penal.</summary>
        /// <param name="canvasPoint">Punto del lienzo.</param>
        /// <param name="anywhere">Verdadero mientras el dedo se arrastra: fuera del arco vale el borde más cercano.</param>
        /// <param name="side">A lo ancho, en el sentido de la pantalla.</param>
        /// <param name="height">De 0 a 1.</param>
        /// <returns>Falso si no hay penal en pantalla o el toque no cae en el arco.</returns>
        public bool PickGoal(Vector2 canvasPoint, bool anywhere, out float side, out float height)
        {
            side = height = 0f;
            if (!_penaltyView || _camera == null)
            {
                return false;
            }

            // El arco queda de frente: alcanza con proyectar dos esquinas de la zona de la mira.
            float x = _penaltyEnd * _pitch.HalfLength;
            Vector2 low = ToCanvasPoint(new Vector3(x, GoalLow, _penaltyEnd * GoalReach)), high = ToCanvasPoint(new Vector3(x, GoalHigh, -_penaltyEnd * GoalReach));
            if (high.x - low.x < 1f || high.y - low.y < 1f)
            {
                return false;
            }

            float u = (canvasPoint.x - low.x) / (high.x - low.x), v = (canvasPoint.y - low.y) / (high.y - low.y);
            if (!anywhere && (u < -PenaltyPickMargin || u > 1f + PenaltyPickMargin || v < -2f * PenaltyPickMargin || v > 1f + 2f * PenaltyPickMargin))
            {
                return false;
            }

            side = Mathf.Clamp01(u) * 2f - 1f;
            height = Mathf.Clamp01(v);
            return true;
        }

        private Vector2 ToCanvasPoint(Vector3 world)
        {
            Vector3 p = _camera.WorldToScreenPoint(world);
            return UiKit.ToCanvas(new Vector2(p.x, p.y));
        }
    }
}
