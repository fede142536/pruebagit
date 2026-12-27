using UnityEngine;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>
    /// La fiesta de campeón en la cancha: el abrazo, la copa en el atril, la entrega entre papelitos y humo, el DT con la copa, la vuelta olímpica, la popular y la foto. El guion
    /// (tiempos, lugares y cámara) es de <see cref="ChampionScript"/>, los gestos de <see cref="ChampionPoses"/> y la escenografía de <see cref="ChampionStage"/>; acá se los lleva a
    /// la escena. Es solo visual: el partido ya terminó, y un toque la corta.
    /// </summary>
    public sealed partial class MatchView
    {
        private const float ChampionActRate = 5f, GrabReach = 0.6f, CupFly = 0.22f, LiftBlend = 0.16f, LateUnit = 0.02f, RivalClear = 9.5f, SadLook = 7f, ClapRate = 2.2f, ClapOpen = 0.24f;
        private const float PaperHigh = 9f, PaperWide = 13f, PaperDeep = 7f, CannonHeight = 1.1f, LitterAfter = 1.6f, FlashFade = 0.32f, PhotoRaise = 1.5f, PhotoRaiseTime = 0.35f, CupSway = 5f, RunLean = 9f, LapCupTilt = 6f;
        private static readonly float[] PhotoFlashes = { 1.1f, 2.3f, 4.1f };
        private static readonly Color PaperGold = new Color(1f, 0.8f, 0.3f);

        private ChampionScript _title;
        private ChampionStage _stage;
        private PaperRain _titlePapers;
        private ChampionShot _titleShot;
        private int[] _titleRank;
        private bool _champions, _titleCut, _titleHost;
        private float _titleTime, _titleInto;
        private int _titleTeam;
        private Color _titleFirst, _titleSecond;

        private static ChampionTuning Champion => ViewTuning.Current.Champion;

        /// <summary>Hay una fiesta de campeón en curso.</summary>
        public bool ChampionsRunning => _champions;

        /// <summary>La fiesta terminó: ya se vio la foto.</summary>
        public bool ChampionsDone => _champions && _titleTime >= _title.Seconds;

        /// <summary>Segundos que lleva la fiesta.</summary>
        public float ChampionsTime => _titleTime;

        /// <summary>Toma que se está viendo.</summary>
        public ChampionShot ChampionShotNow => _titleShot;

        /// <summary>Segundos que lleva la toma.</summary>
        public float ChampionShotTime => _titleInto;

        /// <summary>Ya se levantó la copa: es el momento del grito.</summary>
        public bool CupLifted => _champions && (_titleShot > ChampionShot.Lift || _titleShot == ChampionShot.Lift && _titleInto >= Champion.LiftAt);

        /// <summary>Destello de las cámaras en la foto (0 a 1).</summary>
        public float PhotoFlash
        {
            get
            {
                float flash = TeamPhotoFlash;
                for (int i = 0; _champions && _titleShot == ChampionShot.Photo && i < PhotoFlashes.Length; i++)
                {
                    float since = _titleInto - PhotoFlashes[i];
                    flash = since < 0f ? flash : Mathf.Max(flash, 1f - since / FlashFade);
                }

                return flash;
            }
        }

        /// <summary>Se puede festejar en esta cancha (en la cerrada no hay lugar para el podio).</summary>
        public bool HoldsCeremony => !_pitch.Config.Walls && Materials.PlayerShaderAvailable;

        /// <summary>Hay una escena preparada en la cancha (entrada, salida o fiesta): a los jugadores los mueve el guion, no el motor.</summary>
        private bool Staged => _teamIntro || _walkOff || Closing;

        /// <summary>Empieza la fiesta de campeón.</summary>
        /// <param name="final">Cómo terminó el partido.</param>
        /// <param name="team">Equipo campeón (índice del motor).</param>
        /// <param name="captain">Su capitán (posición dentro del equipo).</param>
        /// <param name="sign">Lo que dice el cartel del arco.</param>
        /// <param name="title">Título ganado.</param>
        public void BeginChampions(MatchSnapshot final, int team, int captain, string sign, string title)
        {
            EndCelebration();
            ShowMarks(false);
            ChampionTuning t = Champion;
            KitColors kit = team == 0 ? _homeKit : _awayKit;
            _titleTeam = team;
            _titleHost = team == (_hostIsSecondTeam ? 1 : 0);
            _titleFirst = kit.Shirt;
            _titleSecond = ChampionStage.Contrast(kit);
            _titleRank = new int[_players.Length];
            for (int i = 0; i < _titleRank.Length; i++)
            {
                _titleRank[i] = -1;
            }

            int players = RankTeam(final, team, captain, _titleRank);
            bool coach = _officials != null && _officials.HasManager(team);
            _officials?.BeginPodium(team);
            _title = new ChampionScript(t, players, coach, _titleHost, _pitch.HalfLength, _pitch.HalfWidth);
            _stage = new ChampionStage(_root.transform, _meshes, t, kit, sign, title, ByQuality(t.Litter));
            _titlePapers = new PaperRain(_root.transform, new[] { _titleFirst, _titleSecond, PaperGold, Color.white }, ByQuality(t.Papers), t.PaperSize, PaperClear, _meshes);
            _partyEnd = -1f; // la popular del local es la cabecera izquierda
            _ball.gameObject.SetActive(false);
            _ballShadow.gameObject.SetActive(false);
            _champions = true;
            _titleTime = _titleInto = 0f;
            _titleShot = ChampionShot.Embrace;
            _titleCut = true;
            _camReady = false;
        }

        /// <summary>Ordena a un equipo: primero el capitán (o el primero que siga en la cancha) y después los demás, de adelante hacia atrás; −1 los expulsados.</summary>
        /// <returns>Cuántos son.</returns>
        private int RankTeam(MatchSnapshot final, int team, int captain, int[] ranks)
        {
            int first = team * _perTeam, lead = first + Mathf.Clamp(captain, 0, _perTeam - 1), count = 0;
            ranks[lead] = final.SentOff[lead] ? -1 : count++;

            for (int i = first + _perTeam - 1; i >= first; i--)
            {
                if (i != lead)
                {
                    ranks[i] = final.SentOff[i] ? -1 : count++;
                }
            }

            return count;
        }

        /// <summary>Avanza el guion un cuadro y dispara lo que trae cada toma.</summary>
        private void AdvanceChampions(float deltaTime)
        {
            if (!_champions)
            {
                return;
            }

            ChampionTuning t = Champion;
            float before = _titleTime;
            _titleTime = Mathf.Min(_titleTime + deltaTime, _title.Seconds);
            ChampionShot shot = _title.At(_titleTime, out _titleInto);
            _titleCut = shot != _titleShot || before <= 0f;
            if (shot != _titleShot)
            {
                _titleShot = shot;
                _stage.ShowPlinth(shot <= ChampionShot.Cup);
                ShowCloseFans(shot == ChampionShot.Stand, t.StandAlong);
            }

            if (Passed(before, _title.From(ChampionShot.Lift) + t.LiftAt))
            {
                LiftTheCup(t);
            }

            if (Passed(before, _title.From(ChampionShot.Lift) + t.LiftAt + LitterAfter))
            {
                _stage.ShowLitter();
            }

            if (Passed(before, _title.From(ChampionShot.Lap)))
            {
                _titlePapers.Place(new Vector3(0f, 0f, _pitch.HalfWidth - t.LapInset), new Vector3(_pitch.HalfLength * 0.6f, PaperHigh, PaperDeep));
            }

            if (_titleHost && Passed(before, _title.From(ChampionShot.Stand) - TifoLead))
            {
                _tifo = 0f; // la popular baja el telón justo cuando la enfocan
                _tifoStay = 0f;
                _tifoOut = true;
                _titlePapers.Place(new Vector3(-_pitch.HalfLength, 0f, t.StandAlong), new Vector3(PaperDeep, PaperStandTop, PaperWide));
            }

            if (Passed(before, _title.From(ChampionShot.Photo)))
            {
                _titlePapers.Place(PodiumSky(t), new Vector3(PaperWide, PaperHigh, PaperDeep));
            }

            if (!_titleHost)
            {
                _hushTimer = Mathf.Max(_hushTimer, CheerHold); // la gente es toda del local: mira en silencio
            }

            _titlePapers.Update(deltaTime, _camPosition);
        }

        private bool Passed(float before, float moment) => before < moment && _titleTime >= moment;

        private static Vector3 PodiumSky(ChampionTuning t) => new Vector3(0f, 0f, t.PodiumAcross - t.StandAhead);

        /// <summary>El instante en que sube la copa: cañones de papelitos, humo y el sacudón del grito.</summary>
        private void LiftTheCup(ChampionTuning t)
        {
            float back = t.PodiumAcross + t.StepDepth, seconds = _title.Seconds - _titleTime;
            var cannon = new Vector3(t.PodiumHalf + 0.6f, CannonHeight, t.PodiumAcross);
            _titlePapers.Place(PodiumSky(t), new Vector3(PaperWide, PaperHigh, PaperDeep));
            _titlePapers.Burst(new Vector3(-cannon.x, cannon.y, cannon.z), cannon, t.PaperBurst);
            _effects?.BeginPodium(_titleFirst, _titleSecond, seconds, t.SmokeStrength, new Vector3(-t.SmokeSide, 0f, back), new Vector3(t.SmokeSide, 0f, back), _titleHost);
            _shake = Mathf.Max(_shake, t.Roar);
        }

        /// <summary>Lugar, rumbo y gesto de un jugador en este instante; falso si no se lo ve en esta toma.</summary>
        private bool ChampionPose(int i, PlayerModel model, MatchSnapshot final, float deltaTime, out float x, out float y, out float height, out float heading, out float speed)
        {
            Vector2 at;
            FigurePose act;
            bool upper = false;
            float wanted = 1f;
            int rank = _titleRank[i];
            if (rank < 0)
            {
                x = y = height = heading = speed = 0f;
                if (_titleShot != ChampionShot.Embrace)
                {
                    return false;
                }

                at = Dejected(i, final, out heading, out act);
            }
            else
            {
                at = _title.Place(_titleShot, _titleInto, rank, out heading, out speed, out height);
                wanted = ChampionAct(rank, speed, out act, out upper);
            }

            x = at.x;
            y = at.y;
            model.Attention = false;
            model.ActPose = act;
            model.ActUpper = model.ActSteady = upper;
            if (_titleCut)
            {
                model.Cut();
                model.ActWeight = wanted;
            }
            else
            {
                model.ActWeight = Mathf.MoveTowards(model.ActWeight, wanted, ChampionActRate * deltaTime);
            }

            JoinHug(i, _titleShot == ChampionShot.Embrace && rank >= 0 && speed <= 0f ? PileHug : NoHug);
            return true;
        }

        /// <summary>Los rivales se quedan donde los encontró el final, lejos del festejo: unos con las manos en la cabeza, otros en cuclillas o con los brazos en jarra.</summary>
        private static Vector2 Dejected(int i, MatchSnapshot final, out float heading, out FigurePose act)
        {
            var at = new Vector2(final.PlayerX[i], final.PlayerY[i]);
            float far = at.magnitude;
            at = far < 0.5f ? new Vector2(RivalClear, i % 5 - 2f) : at * (Mathf.Max(far, RivalClear) / far);
            heading = final.PlayerHeading[i] * Mathf.Rad2Deg;
            act = i % 3 == 0 ? FanPoses.Suffering() : i % 3 == 1 ? ChampionPoses.Beaten() : FanPoses.Thinking();
            return at;
        }

        /// <summary>Lo que hace cada uno en cada toma; devuelve cuánto pesa el gesto.</summary>
        private float ChampionAct(int rank, float speed, out FigurePose act, out bool upper)
        {
            ChampionTuning t = Champion;
            bool holder = rank == _title.Holder(_titleShot, _titleInto);
            float late = (rank * 7 + 3) % 5 * LateUnit, raised = _title.Raised(_titleShot, _titleInto);
            int kind = (rank * 3 + 1) % ChampionPoses.Cheers;
            upper = false;
            switch (_titleShot)
            {
                case ChampionShot.Embrace:
                    act = ChampionPoses.Pile(rank < t.EmbraceInside, _clock, late);
                    return speed > 0f ? 0f : 1f; // mientras viene, corre con los brazos abiertos
                case ChampionShot.Cup when rank == 0:
                    upper = speed > 0f;
                    float reach = Mathf.SmoothStep(0f, 1f, (_titleInto - t.GrabAt + GrabReach) / GrabReach), take = Mathf.SmoothStep(0f, 1f, (_titleInto - t.GrabAt) / t.GrabSeconds);
                    act = FigurePose.Lerp(ChampionPoses.Reach(reach, t.StandHeight + t.CupSize * ChampionPoses.Grip(0f), t.StandReach), ChampionPoses.WithCup(0f, 0f, _clock, false), take);
                    return reach;
                case ChampionShot.Cup:
                    act = kind % 2 == 0 ? ChampionPoses.Cheer(kind, _clock, late) : FanPoses.Clapping(ClapOpen * FanPoses.Wave((_clock + late * 4f) * ClapRate));
                    return 1f;
                case ChampionShot.Lift:
                    float windup = Mathf.SmoothStep(0f, 1f, _titleInto / t.LiftAt), burst = Mathf.SmoothStep(0f, 1f, (_titleInto - t.LiftAt) / LiftBlend);
                    act = holder ? ChampionPoses.WithCup(raised, windup, _clock, raised >= 1f) : FigurePose.Lerp(ChampionPoses.Ooh(rank, _clock, windup), ChampionPoses.Cheer(kind, _clock, late), burst);
                    return 1f;
                case ChampionShot.Lap:
                case ChampionShot.LapFront:
                    upper = true;
                    act = holder ? ChampionPoses.WithCup(1f, 0f, _clock, false) : ChampionPoses.Cheer(kind, _clock * 0.6f, late * 9f);
                    act.Trunk.x += RunLean;
                    return 1f;
                case ChampionShot.Photo:
                    act = PhotoAct(rank, Mathf.SmoothStep(0f, 1f, (_titleInto - t.PhotoSeconds + PhotoRaise) / PhotoRaiseTime));
                    return 1f;
                default:
                    act = holder ? ChampionPoses.WithCup(1f, 0f, _clock, true) : ChampionPoses.Cheer(kind, _clock, late);
                    return 1f;
            }
        }

        private FigurePose PhotoAct(int rank, float up)
        {
            if (rank == 0)
            {
                return ChampionPoses.KneelWithCup(up);
            }

            // Miran a la cámara: el de menor puesto tiene al compañero a su izquierda.
            return _title.Behind(rank, out int place, out int count) ? ChampionPoses.Shoulders(Champion.RowGap, place < count - 1, place > 0, up) : ChampionPoses.Kneel(rank, up);
        }

        /// <summary>El DT del campeón y la copa, después de colocar a los jugadores.</summary>
        private void ChampionProps(float deltaTime)
        {
            float heading = 0f;
            if (_title.HasCoach)
            {
                int rank = _title.People - 1;
                Vector2 at = _title.Place(_titleShot, _titleInto, rank, out heading, out float speed, out float height);
                float weight = ChampionAct(rank, speed, out FigurePose act, out bool upper);
                _officials.PoseManager(_titleTeam, at, height, heading, speed, act, weight, upper, _titleCut, deltaTime);
            }

            PlaceCup();
        }

        /// <summary>La copa: en el atril hasta que la agarran, y después en las manos de quien la tiene.</summary>
        private void PlaceCup()
        {
            ChampionTuning t = Champion;
            Vector2 plinth = _title.Plinth;
            var rest = new Vector3(plinth.x, t.StandHeight, plinth.y);
            int holder = _title.Holder(_titleShot, _titleInto);
            if (holder < 0)
            {
                _stage.Cup.localPosition = rest;
                _stage.Cup.localRotation = Quaternion.identity;
                return;
            }

            float raised = _titleShot == ChampionShot.Photo ? Mathf.SmoothStep(0f, 1f, (_titleInto - t.PhotoSeconds + PhotoRaise) / PhotoRaiseTime) : _title.Raised(_titleShot, _titleInto);
            _title.Place(_titleShot, _titleInto, holder, out float heading, out _, out _);
            Vector3 hands = _title.HasCoach && holder == _title.People - 1 ? _officials.ManagerHands(_titleTeam) : CaptainHands;
            Quaternion turn = Quaternion.Euler(0f, 90f - heading, 0f) * Quaternion.Euler(raised * (_titleShot == ChampionShot.Lap || _titleShot == ChampionShot.LapFront ? LapCupTilt : 0f), 0f, raised * CupSway * Mathf.Sin(_clock * CupSway));
            Vector3 held = hands - turn * new Vector3(0f, ChampionPoses.Grip(raised) * t.CupSize, 0f);
            _stage.Cup.localPosition = _titleShot == ChampionShot.Cup ? Vector3.Lerp(rest, held, Mathf.SmoothStep(0f, 1f, (_titleInto - t.GrabAt) / CupFly)) : held;
            _stage.Cup.localRotation = turn;
        }

        private Vector3 CaptainHands
        {
            get
            {
                for (int i = 0; i < _titleRank.Length; i++)
                {
                    if (_titleRank[i] == 0)
                    {
                        return _players[i].HandsCentre;
                    }
                }

                return Vector3.zero;
            }
        }

        /// <summary>Sube y baja el grito de la gente con la fiesta (solo si el campeón es el local).</summary>
        private void CheerChampions(float deltaTime)
        {
            ChampionTuning t = Champion;
            bool peak = CupLifted;
            float cheer = !_titleHost ? 0f : peak ? 1f : t.Cheer;
            _cheerLevel = Mathf.MoveTowards(_cheerLevel, cheer, deltaTime / (cheer > _cheerLevel ? CheerRise : CheerSettleSeconds));
            _surge = Mathf.MoveTowards(_surge, _titleHost && _titleShot == ChampionShot.Stand ? t.Surge : 0f, deltaTime / CheerSettleSeconds);
            if (_titleHost)
            {
                _cheerTimer = Mathf.Max(_cheerTimer, CheerHold);
            }
        }

        /// <summary>Tomas en las que la cámara llega a ver la tribuna de este lado.</summary>
        private bool ChampionsNeedNearStand => _champions && (_titleShot == ChampionShot.LapFront || _titleShot == ChampionShot.Stand);

        /// <summary>Cámara de la fiesta según la toma, al hombro.</summary>
        private void ChampionCamera(out Vector3 position, out Vector3 lookAt)
        {
            _title.Camera(_titleShot, _titleInto, out position, out lookAt);
            _camPosition = position;
            _camLook = lookAt;
            _camReady = true;
            position += new Vector3(Mathf.Sin(_clock * 1.9f) + 0.5f * Mathf.Sin(_clock * 4.3f), Mathf.Sin(_clock * 2.6f + 1f) + 0.4f * Mathf.Sin(_clock * 5.9f), 0f) * Champion.Handheld;
        }
    }
}
