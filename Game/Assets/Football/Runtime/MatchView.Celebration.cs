using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    // Festejo de un gol: el grito, los brazos en alto y la avalancha de la hinchada, el humo y los papelitos, los carteles y los planos de la cámara.
    public sealed partial class MatchView
    {
        private const float CheerSettleSeconds = 1.6f;     // lo que tarda la hinchada en calmarse cuando se saca del medio
        private const float ArmsPerCheer = 1.7f;          // los brazos ya están arriba del todo antes del grito máximo
        private const float HushRate = 2.5f;               // con un gol visitante la hinchada se queda quieta enseguida
        private const float HugBlendSeconds = 0.8f;        // lo que tarda la cámara en pasar del goleador al abrazo
        private const float WallGap = 0.7f;
        private const float ConfettiMinIntensity = 0.5f, NearPlumeRow = 1.2f, NearPlumeAlong = 0.36f, CrowdShotAlong = 0.45f;
        private static readonly int CheerId = Shader.PropertyToID("_FootballCheer");

        private CrowdEffects _effects;
        private GoalCelebration _party;
        private bool _partyOn, _partyCinematic, _partyHost, _partyHugging, _partyPosing, _partyInward, _marksShown = true;
        private GameObject[] _teamMarks = new GameObject[0];
        private int _partyScorer = -1, _partyCount;
        private float _partyTime, _partyEnd, _partySide = 1f, _partyClose, _partyCutFrom, _cheerLevel, _surge, _hushTimer, _crowdShotAlong;
        private CelebrationShot _partyShot;
        private readonly CelebrationCut[] _cuts = new CelebrationCut[CelebrationCamera.MaxCuts];
        private int _cutCount, _partyTeam, _friendA = -1, _friendB = -1;
        private Vector3 _partyFocus;
        private Color _partyFirst, _partySecond;

        /// <summary>Plano que muestra la cámara en el festejo en curso.</summary>
        public CelebrationShot CurrentCelebrationShot => _partyShot;

        /// <summary>Empieza el festejo de un gol.</summary>
        /// <param name="celebration">Festejo que eligió el motor.</param>
        /// <param name="scorer">Índice del que festeja (−1 si nadie).</param>
        /// <param name="team">Equipo que hizo el gol (0 o 1): la hinchada, que es toda del local, grita o se calla.</param>
        /// <param name="cinematic">Verdadero para cortar a los planos del festejo.</param>
        /// <param name="side">Banda hacia la que se festeja (+1 la del fondo, −1 la de las cámaras).</param>
        /// <param name="inward">Se festeja hacia el medio y no hacia la tribuna.</param>
        /// <param name="friendA">Uno de los dos compañeros que se abrazan lejos del goleador (−1 si no hay).</param>
        /// <param name="friendB">El otro.</param>
        public void BeginCelebration(GoalCelebration celebration, int scorer, int team, bool cinematic, float side, bool inward, int friendA, int friendB)
        {
            CelebrationTuning t = ViewTuning.Current.Celebration;
            _party = celebration;
            _partyScorer = scorer;
            _partyHost = team == (_hostIsSecondTeam ? 1 : 0);
            _partyTime = 0f;
            _partyOn = true;
            _partyCinematic = cinematic && scorer >= 0;
            _partySide = side;
            _partyInward = inward;
            _partyHugging = _partyPosing = false;
            _partyTeam = team;
            _friendA = friendA;
            _friendB = friendB;
            _cutCount = 0;
            _partyClose = 0f;
            _partyShot = CelebrationShot.Broadcast;
            _partyEnd = scorer >= 0 ? Mathf.Sign(_heads[scorer].x) : Mathf.Sign(_cameraBallX);
            KitColors kit = team == 0 ? _homeKit : _awayKit;
            _partyFirst = kit.Shirt;
            _partySecond = kit.Secondary;
            _partyCount++;
            ShowCloseFans(false, 0f);
            _bystanders?.Cheer(team, celebration.Seconds);
            BenchHuddle huddle = _bystanders?.Huddle(team);
            if (huddle != null)
            {
                _officials?.JoinBench(team, huddle, celebration.Seconds);
            }

            if (!_partyHost)
            {
                _hushTimer = celebration.Seconds;
                return;
            }

            _cheerTimer = celebration.Seconds;
            Shake(t.Shake * celebration.Intensity);
            if (_crowd == null)
            {
                return; // en la cancha cerrada no hay tribunas
            }

            // La primera columna de humo, hacia el lado donde corren a festejar: es la que muestra el plano de la hinchada.
            Vector3 near = new Vector3(_partyEnd * (_pitch.HalfLength + BoardDistance + StepOffset(0)), StepTop(0) + NearPlumeRow,
                side * _pitch.HalfWidth * NearPlumeAlong);
            _effects?.Begin(_partyFirst, _partySecond, t.EffectSeconds, celebration.Intensity, (uint)_partyCount * 977u, near);
            if (celebration.Intensity >= ConfettiMinIntensity)
            {
                _confetti?.Burst(new Vector3(_partyEnd * (_pitch.HalfLength + BoardDistance), 0f, 0f), _pitch.HalfWidth, _partyCount);
            }
        }

        /// <summary>Termina el festejo (empieza la repetición o se saca del medio): la cámara vuelve a la de juego y la hinchada se va calmando.</summary>
        public void EndCelebration()
        {
            if (_partyOn && _partyShot != CelebrationShot.Broadcast)
            {
                SnapCamera();
            }

            _partyOn = false;
            _partyShot = CelebrationShot.Broadcast;
            ShowMarks(true);
            ShowCloseFans(false, 0f);
        }

        /// <summary>Muestra u oculta los aros de equipo a los pies: de cerca ensucian el plano.</summary>
        private void ShowMarks(bool show)
        {
            if (show == _marksShown)
            {
                return;
            }

            _marksShown = show;
            for (int i = 0; i < _teamMarks.Length; i++)
            {
                if (_teamMarks[i] != null)
                {
                    _teamMarks[i].SetActive(show);
                }
            }
        }

        /// <summary>Prepara humo, bengalas y destellos según la calidad gráfica (solo con tribunas).</summary>
        private void BuildCrowdEffects()
        {
            if (_pitch.Config.Walls)
            {
                return;
            }

            CelebrationTuning t = ViewTuning.Current.Celebration;
            int steps = Mathf.Max(1, _look.Tiers) * StepsPerTier;
            _effects = new CrowdEffects(_root.transform, _meshes, ByQuality(t.SmokePlumes), ByQuality(t.Flares), ByQuality(t.CameraFlashes), hash =>
            {
                // Un lugar de las tres tribunas que se ven: las dos cabeceras y el lateral.
                int row = (int)(hash % (uint)steps);
                float along = ((hash >> 8) % 1000u) / 999f * 2f - 1f, off = StepOffset(row), top = StepTop(row);
                uint stand = (hash >> 20) % 3u;
                return stand == 2u
                    ? new Vector3(along * _pitch.HalfLength, top, _pitch.HalfWidth + BoardDistance + off)
                    : new Vector3((stand == 0u ? -1f : 1f) * (_pitch.HalfLength + BoardDistance + off), top, along * _pitch.HalfWidth);
            });
        }

        private static int ByQuality(int[] values) => values == null || values.Length == 0 ? 0 : values[Mathf.Clamp(GraphicsQuality.Level, 0, values.Length - 1)];

        /// <summary>Avanza el festejo: el grito que baja de a poco, la avalancha y los efectos.</summary>
        private void UpdateCelebration(float deltaTime)
        {
            CelebrationTuning t = ViewTuning.Current.Celebration;
            PlayerModel.CelebrationBeat = _clock;
            _bystanders?.Update(deltaTime);
            _closeFans?.Update(deltaTime, _surge);
            _partyTime += deltaTime;
            _hushTimer = Mathf.Max(0f, _hushTimer - deltaTime);
            if (_partyOn && _partyHost)
            {
                float wanted = Mathf.Max(t.CheerFloor, _party.Intensity * (1f - t.CheerDecay * Mathf.Max(0f, _partyTime - t.SurgeSeconds)));
                _cheerLevel = Mathf.MoveTowards(_cheerLevel, wanted, deltaTime * 4f);
                float back = Mathf.Clamp01((_partyTime - t.SurgeHold) / Mathf.Max(0.1f, t.SurgeReturn));
                _surge = _party.Intensity * Mathf.SmoothStep(0f, 1f, _partyTime / Mathf.Max(0.1f, t.SurgeSeconds)) * (1f - Mathf.SmoothStep(0f, 1f, back));
            }
            else if (_teamIntro)
            {
                CheerEntrance(deltaTime);
            }
            else if (_champions)
            {
                CheerChampions(deltaTime);
            }
            else if (_ending)
            {
                CheerEnding(deltaTime);
            }
            else
            {
                _cheerLevel = Mathf.MoveTowards(_cheerLevel, 0f, deltaTime / CheerSettleSeconds);
                _surge = Mathf.MoveTowards(_surge, 0f, deltaTime / CheerSettleSeconds);
            }

            if (_gpuBounce || _fans != null)
            {
                float other = _surge * t.SurgeOther;
                Shader.SetGlobalVector(CheerId, new Vector4(_partyEnd < 0f ? _surge : other, _partyEnd < 0f ? other : _surge, other, Mathf.Clamp01(_cheerLevel * ArmsPerCheer)));
            }

            if (_camera != null)
            {
                _effects?.Update(deltaTime, _camera.transform);
            }
        }

        /// <summary>Color de los carteles mientras se festeja: alternan los dos colores del local (con un gol visitante siguen como estaban).</summary>
        private bool CelebrationBoards(out Color color)
        {
            color = default;
            if (_champions)
            {
                color = ((int)(_titleTime * ViewTuning.Current.Celebration.LedFlash) & 1) == 0 ? _titleFirst : _titleSecond;
                return true;
            }

            if (_ending && HostHappy)
            {
                color = ((int)(_endTime * ViewTuning.Current.Celebration.LedFlash) & 1) == 0 ? _endFirst : _endSecond;
                return true;
            }

            if (!_partyOn || !_partyHost)
            {
                return false;
            }

            float beat = _partyTime * ViewTuning.Current.Celebration.LedFlash;
            color = ((int)beat & 1) == 0 ? _partyFirst : _partySecond;
            return true;
        }

        /// <summary>Cámara del festejo; falso si en este instante corresponde la de juego.</summary>
        private bool CelebrationPoseCamera(float deltaTime, out Vector3 position, out Vector3 lookAt)
        {
            position = lookAt = Vector3.zero;
            if (!_partyOn || !_partyCinematic || _review || _replayAngle != NoReplay || _partyScorer >= _players.Length || !_visible[_partyScorer])
            {
                return false;
            }

            CelebrationTuning t = ViewTuning.Current.Celebration;
            if (_cutCount == 0 && _party.Style != CelebrationStyle.Hurry && (_partyHugging || _partyTime > _party.Seconds * t.CutsAtShare))
            {
                // Ya se vio el gesto del goleador: mientras llegan los compañeros, los otros festejos.
                _cutCount = CelebrationCamera.Plan(t, _partyTime, _party.Seconds - CelebrationTail, _partyHost && HasCrowd && _party.Style != CelebrationStyle.Quiet,
                    _bystanders?.Huddle(_partyTeam) != null, _friendA >= 0 && _friendB >= 0, _partyCount - 1, _cuts);
            }

            CelebrationShot shot = CelebrationCamera.Opening(t, _party.Style, _partyTime, _partyPosing);
            for (int i = 0; i < _cutCount && _partyTime >= _cuts[i].From; i++)
            {
                shot = _cuts[i].Shot;
            }

            bool cut = shot != _partyShot && !(shot == CelebrationShot.Hug && _partyShot == CelebrationShot.Scorer); // del goleador al abrazo la cámara se acerca sin cortar

            float along = Mathf.Clamp(_heads[_partyScorer].z, -_pitch.HalfWidth * CrowdShotAlong, _pitch.HalfWidth * CrowdShotAlong);
            if (cut)
            {
                ShowCloseFans(shot == CelebrationShot.Crowd, along);
                _crowdShotAlong = along;
                _partyCutFrom = _partyTime;
            }

            _partyShot = shot;
            ShowMarks(shot == CelebrationShot.Broadcast);
            if (shot == CelebrationShot.Broadcast)
            {
                return false;
            }

            float into = _partyTime - _partyCutFrom;
            if (shot == CelebrationShot.Crowd || shot == CelebrationShot.Bench)
            {
                if (shot == CelebrationShot.Crowd)
                {
                    CelebrationCamera.Crowd(t, _partyEnd, _pitch.HalfLength, _crowdShotAlong, into, out position, out lookAt);
                }
                else
                {
                    CelebrationCamera.Bench(t, _bystanders.Huddle(_partyTeam).Centre, into, out position, out lookAt);
                }

                _camPosition = position;
                _camLook = lookAt;
                return true;
            }

            Vector3 focus = shot == CelebrationShot.Mates ? (_heads[_friendA] + _heads[_friendB]) * 0.5f : _heads[_partyScorer];
            focus.y = 0f;
            _partyFocus = cut ? focus : Vector3.Lerp(_partyFocus, focus, 1f - Mathf.Exp(-t.FollowSpeed * deltaTime));
            if (shot == CelebrationShot.Mates || shot == CelebrationShot.Gesture)
            {
                if (shot == CelebrationShot.Mates)
                {
                    CelebrationCamera.Mates(t, _partyFocus, into, out position, out lookAt);
                }
                else
                {
                    CelebrationCamera.Gesture(t, _partyFocus, GestureFacing, into, out position, out lookAt);
                }

                KeepInsideWalls(ref position);
                _camPosition = position;
                _camLook = lookAt;
                return true;
            }

            _partyClose = Mathf.MoveTowards(_partyClose, shot == CelebrationShot.Hug ? 1f : 0f, cut ? 1f : deltaTime / HugBlendSeconds);
            CelebrationCamera.Close(t, CelebrationShot.Scorer, _partyFocus, _partySide, _partyInward, _partyTime, out Vector3 near, out Vector3 nearLook);
            CelebrationCamera.Close(t, CelebrationShot.Hug, _partyFocus, _partySide, _partyInward, _partyTime, out position, out lookAt);
            float hug = Mathf.SmoothStep(0f, 1f, _partyClose);
            position = Vector3.Lerp(near, position, hug);
            lookAt = Vector3.Lerp(nearLook, lookAt, hug);
            KeepInsideWalls(ref position);
            _camPosition = position;
            _camLook = lookAt;
            return true;
        }

        /// <summary>Los dos compañeros que se buscan lejos del goleador se abrazan de verdad, uno contra el otro. No reserva memoria.</summary>
        private void EmbraceFriend(int player, PlayerModel model, PlayerAction action, float deltaTime)
        {
            bool friend = _partyOn && (player == _friendA || player == _friendB) && action == PlayerAction.Hug;
            if (!friend && model.ActWeight <= 0f)
            {
                return;
            }

            float squeeze = FanPoses.Wave(_clock * FriendRate), hop = FriendHop * FanPoses.Hop(_clock * FriendRate * 2f);
            FigurePose pose = FanPoses.Hugging(player == _friendA ? squeeze : 1f - squeeze);
            FanPoses.Land(ref pose, hop);
            FanPoses.StepIn(ref pose, FriendStep, hop);
            model.ActPose = pose;
            model.ActWeight = Mathf.MoveTowards(model.ActWeight, friend ? 1f : 0f, FriendBlend * deltaTime);
        }

        /// <summary>Alguien que cruza pegado a la cámara baja del goleador taparía su gesto: en ese plano no se lo dibuja.</summary>
        private bool BlocksTheShot(int player, Vector3 at)
        {
            if (!_partyOn || _partyShot != CelebrationShot.Gesture || player == _partyScorer)
            {
                return false;
            }

            float dx = at.x - _camPosition.x, dz = at.z - _camPosition.z, clear = ViewTuning.Current.Celebration.GestureClear;
            return dx * dx + dz * dz < clear * clear;
        }

        private const float FriendRate = 0.9f, FriendHop = 0.06f, FriendBlend = 5f, FriendStep = 0.17f; // el motor los deja a unos 0,6 m: cada uno se arrima un paso

        /// <summary>En la cancha cerrada la cámara nunca queda del otro lado de la pared.</summary>
        private void KeepInsideWalls(ref Vector3 position)
        {
            if (_pitch.Config.Walls)
            {
                position.x = Mathf.Clamp(position.x, WallGap - _pitch.HalfLength, _pitch.HalfLength - WallGap);
                position.z = Mathf.Clamp(position.z, WallGap - _pitch.HalfWidth, _pitch.HalfWidth - WallGap);
            }
        }

        private const float CelebrationTail = 0.4f; // el festejo con cámara termina un poco antes que la pausa (MatchScreen.CelebrationLead)

        /// <summary>Hacia dónde mira el goleador en su gesto (unitario, sobre el piso). Lo informa el partido antes de cada cuadro del festejo.</summary>
        public Vector3 GestureFacing { get; set; } = Vector3.right;

        /// <summary>La cámara está de cerca, al nivel del césped: hace falta la tribuna de este lado, que en el juego no se dibuja.</summary>
        private bool CelebrationCloseUp => _partyOn && _partyShot != CelebrationShot.Broadcast;
    }
}
