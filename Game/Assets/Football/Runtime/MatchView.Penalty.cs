using Football.Core.Common;
using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Penales a mano (D-271) y tiros libres cerca del área (D-310): cámara detrás del que patea, con el arco entero, la mira (que al patear llega a los palos y
    /// afuera, D-309) y, en el tiro libre, el recorrido que haría la pelota.
    /// </summary>
    public sealed partial class MatchView
    {
        private bool _penaltyView, _aimedFreeKick, _aimSaving;
        private float _penaltyHold, _penaltyEnd = 1f, _penaltyRun = 1f;
        private Vector3 _penaltyBall, _kickLine = Vector3.right; // hacia dónde se patea: derecho en el penal, al medio del arco en el tiro libre
        private Transform[] _kickDots = new Transform[0];
        private Transform _reticle, _reticleDot;
        private Renderer _reticleRenderer, _reticleDotRenderer;
        private static readonly Color PathColor = new Color(1f, 0.9f, 0.3f);
        private const float ReticleAhead = 2.2f, ReticleDotSize = 0.13f, PenaltyPickMargin = 0.18f;

        /// <summary>La cámara está detrás del que patea un penal o un tiro libre con mira: se guardan el mapa, los nombres y la flecha del césped.</summary>
        public bool PenaltyView => _penaltyView;

        /// <summary>Hacia dónde mira la cámara en el tiro libre (X y Z del campo): el joystick del pase va en ese sentido.</summary>
        public Vector2 KickLine => new Vector2(_kickLine.x, _kickLine.z);

        private void BuildReticle()
        {
            _reticle = Shape("MiraPenal", MeshKit.Ring, Color.white, Vector3.zero, Vector3.one);
            _reticleDot = Shape("PuntoMira", MeshKit.Disc, Color.white, Vector3.zero, Vector3.one);
            _reticleRenderer = _reticle.GetComponent<Renderer>();
            _reticleDotRenderer = _reticleDot.GetComponent<Renderer>();
            _reticle.gameObject.SetActive(false);
            _reticleDot.gameObject.SetActive(false);
            _kickDots = new Transform[Mathf.Max(0, ViewTuning.Current.Camera.FreeKickDots)];
            for (int i = 0; i < _kickDots.Length; i++)
            {
                _kickDots[i] = Shape("Recorrido", MeshKit.Sphere, PathColor, Vector3.zero, Vector3.one);
                _kickDots[i].gameObject.SetActive(false);
            }
        }

        private void UpdatePenaltyView(MatchSnapshot s, float deltaTime)
        {
            if (_review || _replayAngle != NoReplay)
            {
                return; // la repetición tiene sus propias cámaras
            }

            if (s.PenaltyScene || s.FreeKickScene)
            {
                if (!_penaltyView || _aimedFreeKick != s.FreeKickScene)
                {
                    SnapCamera();
                }

                _penaltyView = true;
                _aimedFreeKick = s.FreeKickScene;
                _penaltyHold = ViewTuning.Current.Camera.PenaltyHold;
                if (s.Phase == MatchPhase.SetPiece)
                {
                    _penaltyEnd = s.BallX < 0f ? -1f : 1f;
                    _penaltyBall = ToUnity(s.BallX, s.BallY, 0f);
                    _kickLine = _aimedFreeKick ? (new Vector3(_penaltyEnd * _pitch.HalfLength, 0f, 0f) - _penaltyBall).normalized : new Vector3(_penaltyEnd, 0f, 0f);
                    int taker = s.TakerIndex;
                    float beside = taker < 0 ? 0f : (s.PlayerY[taker] - s.BallY) * _kickLine.x - (s.PlayerX[taker] - s.BallX) * _kickLine.z; // a qué lado de la línea espera
                    if (Mathf.Abs(beside) > 0.3f)
                    {
                        _penaltyRun = Mathf.Sign(beside) * _penaltyEnd;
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
            // La del tiro libre es la misma, puesta sobre la línea de la pelota al arco y más alta, para ver por encima de la barrera.
            float behind = _aimedFreeKick ? c.FreeKickBehind : c.PenaltyBehind, aside = _penaltyRun * _penaltyEnd * (_aimedFreeKick ? c.FreeKickAside : c.PenaltyAside);
            position = _penaltyBall - _kickLine * behind + new Vector3(_kickLine.z * aside, _aimedFreeKick ? c.FreeKickHeight : c.PenaltyHeight, -_kickLine.x * aside);
            lookAt = new Vector3(_penaltyEnd * _pitch.HalfLength, _aimedFreeKick ? c.FreeKickLook : c.PenaltyLook, 0f);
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
            _aimSaving = saving;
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
            var at = new Vector3(_penaltyEnd * _pitch.HalfLength, GoalLow + height * (AimTop - GoalLow), -_penaltyEnd * side * AimReach);
            // Se dibuja más cerca de la cámara, sobre la misma línea de visión, para que el arquero no la tape.
            float near = 1f - ReticleAhead / Mathf.Max(1f, Mathf.Abs(at.x - _camPosition.x));
            if (_aimedFreeKick)
            {
                near = Mathf.Min(near, (c.FreeKickBehind + c.FreeKickReticleAt) / Mathf.Max(1f, (at - _camPosition).magnitude)); // delante de la barrera
                size *= c.FreeKickReticle;
            }

            at = Vector3.Lerp(_camPosition, at, near);
            size *= near;
            Quaternion facing = Quaternion.Euler(0f, 0f, 90f);
            _reticle.localPosition = at;
            _reticle.localRotation = facing;
            _reticle.localScale = new Vector3(size, 1f, size);
            _reticleDot.localPosition = at;
            _reticleDot.localRotation = facing;
            _reticleDot.localScale = new Vector3(ReticleDotSize, 1f, ReticleDotSize) * (_aimedFreeKick ? near * c.FreeKickReticle : 1f);
            Material m = _aimMaterials[saving || charge < 0.34f ? 0 : charge < 0.67f ? 1 : 2];
            _reticleRenderer.sharedMaterial = m;
            _reticleDotRenderer.sharedMaterial = m;
        }

        /// <summary>Recorrido que haría el tiro libre: puntos que van de la pelota a la mira y se doblan con la comba.</summary>
        /// <param name="path">Puntos del campo (los da el motor).</param>
        /// <param name="count">Cuántos mostrar; 0 los guarda.</param>
        public void SetKickPath(Vec3[] path, int count)
        {
            float size = ViewTuning.Current.Camera.FreeKickDotSize;
            for (int i = 0; i < _kickDots.Length; i++)
            {
                bool show = _aimedFreeKick && i < count;
                if (_kickDots[i].gameObject.activeSelf != show)
                {
                    _kickDots[i].gameObject.SetActive(show);
                }

                if (show)
                {
                    Vector3 at = ToUnity(path[i].X, path[i].Y, path[i].Z);
                    _kickDots[i].localPosition = at;
                    _kickDots[i].localScale = Vector3.one * (size * (at - _camPosition).magnitude);
                }
            }
        }

        /// <summary>Cuántos puntos del recorrido se dibujan.</summary>
        public int KickDots => _kickDots.Length;

        /// <summary>Reglas de la mira (las mismas del motor) y tamaño del arco de esta cancha.</summary>
        /// <param name="config">Configuración del partido.</param>
        public void SetPenaltyGoal(MatchConfig config)
        {
            GoalReach = 0.5f * config.Pitch.GoalWidth - config.Penalty.PostMargin;
            GoalLow = config.Penalty.AimLow;
            GoalHigh = config.Pitch.GoalHeight - config.Penalty.BarMargin;
            _penaltyScale = 0.5f * config.Pitch.GoalWidth / config.Penalty.ZoneGoal;
            _shotReach = 0.5f * config.Pitch.GoalWidth * (1f + config.Precision.AimPastPost);
            _shotHigh = config.Pitch.GoalHeight * (1f + config.Precision.AimOverBar);
        }

        private float GoalReach = 3.3f, GoalLow = 0.2f, GoalHigh = 2.1f, _penaltyScale = 1f, _shotReach = 4.5f, _shotHigh = 3f;

        // Al atajar, la mira se queda entre los palos; al patear llega a los palos, al travesaño y afuera.
        private float AimReach => _aimSaving ? GoalReach : _shotReach;
        private float AimTop => _aimSaving ? GoalHigh : _shotHigh;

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

            // Dónde corta el plano del arco la línea de visión del toque: sirve también de costado, que es como se ve en el tiro libre.
            float tall = Mathf.Tan(0.5f * _camera.fieldOfView * Mathf.Deg2Rad), wide = tall * Screen.width / Mathf.Max(1f, Screen.height);
            var ray = new Vector3((2f * canvasPoint.x / UiKit.CanvasWidth - 1f) * wide, (2f * canvasPoint.y / UiKit.CanvasHeight - 1f) * tall, 1f);
            Transform eye = _camera.transform;
            ray = eye.localRotation * ray;
            float gap = _penaltyEnd * _pitch.HalfLength - eye.localPosition.x;
            if (ray.x * gap <= 0f)
            {
                return false;
            }

            Vector3 hit = eye.localPosition + ray * (gap / ray.x);
            float u = 0.5f - 0.5f * _penaltyEnd * hit.z / AimReach, v = (hit.y - GoalLow) / (AimTop - GoalLow);
            if (!anywhere && (u < -PenaltyPickMargin || u > 1f + PenaltyPickMargin || v < -2f * PenaltyPickMargin || v > 1f + 2f * PenaltyPickMargin))
            {
                return false;
            }

            side = Mathf.Clamp01(u) * 2f - 1f;
            height = Mathf.Clamp01(v);
            return true;
        }
    }
}
