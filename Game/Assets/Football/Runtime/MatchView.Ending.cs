using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// El final del partido en la cancha, según cómo terminó: la montonera del triunfo sobre la hora, el saludo a la popular, la bronca del clásico perdido, el saludo entre rivales… El guion
    /// (tomas, lugares y cámara, en cuatro versiones que se turnan) es de <see cref="EndingScript"/> y los gestos de <see cref="EndingPoses"/>; acá se los lleva a la escena. Es solo visual: el partido ya terminó.
    /// </summary>
    public sealed partial class MatchView
    {
        private const float EndingActRate = 5f, SaluteUp = 0.2f, SaluteBowFrom = 0.5f, SaluteBowTime = 0.15f, SaluteBowEnd = 0.82f, SaluteDown = 0.18f, DrawGlum = 0.35f;

        private EndingScript _end;
        private EndingFacts _endFacts;
        private EndingMood _hostMood;
        private EndingShot _endShot;
        private int[] _endRank;
        private int _endIndex;
        private bool _ending, _endCut;
        private float _endTime, _endInto;
        private Color _endFirst, _endSecond;

        private static EndingTuning EndingLook => ViewTuning.Current.Ending;

        /// <summary>Se está viendo el final del partido.</summary>
        public bool EndingRunning => _ending;

        /// <summary>Ya pasaron todas las tomas.</summary>
        public bool EndingDone => _ending && _endTime >= _end.Seconds;

        /// <summary>Segundos que lleva.</summary>
        public float EndingTime => _endTime;

        /// <summary>Hay tribunas con gente alrededor de la cancha.</summary>
        public bool HasStands => HasCrowd && !_pitch.Config.Walls;

        /// <summary>Se puede mostrar (hacen falta las figuras de verdad).</summary>
        public bool HoldsEnding => Materials.PlayerShaderAvailable;

        /// <summary>Hay una escena aparte del juego, con los jugadores en primer plano: la fiesta de campeón, el final o un cambio.</summary>
        public bool Closing => _champions || _ending || _changing || IntervalRunning;

        /// <summary>La gente aplaude en esta toma: el equipo va a saludarla, o los rivales se dan la mano.</summary>
        public bool CrowdApplauds => _ending && (_endShot == EndingShot.Thanks || _endShot == EndingShot.Chant && !HostHappy ||
            (_endShot == EndingShot.Respect || _endShot == EndingShot.Captains || _endShot == EndingShot.Coaches) && _hostMood != EndingMood.Bitter);

        /// <summary>El local terminó contento.</summary>
        private bool HostHappy => _hostMood == EndingMood.Epic || _hostMood == EndingMood.Win || _hostMood == EndingMood.Relief;

        /// <summary>Empieza el final del partido.</summary>
        /// <param name="final">Cómo quedaron los jugadores.</param>
        /// <param name="ending">Cómo terminó.</param>
        /// <param name="firstCaptain">Capitán del equipo de la persona (posición dentro del equipo).</param>
        /// <param name="secondCaptain">Capitán del rival.</param>
        /// <param name="variant">Versión del final (0 a <see cref="EndingScript.Variants"/> − 1).</param>
        public void BeginEnding(MatchSnapshot final, MatchEnding ending, int firstCaptain, int secondCaptain, int variant)
        {
            EndCelebration();
            ShowMarks(false);
            int host = _hostIsSecondTeam ? 1 : 0;
            EndingTuning t = EndingLook;
            _endRank = new int[_players.Length];
            variant = EndingScript.VariantFor(variant, HasStands);
            var facts = new EndingFacts
            {
                Referee = _officials != null && _officials.HasReferee, Coach = _officials != null && _officials.HasManager(0), Rival = _officials != null && _officials.HasManager(1),
                Mood = ending.MoodOf(0), Reason = ending.Reason, AtHome = host == 0, Pit = host == 0 ? _pit : null, Stands = HasStands,
                HalfLength = _pitch.HalfLength, HalfWidth = _pitch.HalfWidth,
                First = RankTeam(final, 0, firstCaptain, _endRank), Second = RankTeam(final, 1, secondCaptain, _endRank)
            };
            BenchHuddle huddle = variant == 0 && facts.Mood == EndingMood.Epic ? _bystanders?.Huddle(0) : null;
            facts.Bench = huddle != null;
            _endFacts = facts;
            _end = new EndingScript(t, variant, Champion, facts);
            _hostMood = ending.MoodOf(host);
            KitColors kit = host == 0 ? _homeKit : _awayKit;
            _endFirst = kit.Shirt;
            _endSecond = ChampionStage.Contrast(kit);
            _partyEnd = -1f; // la popular del local es la cabecera izquierda
            _officials?.Hide();
            if (huddle != null)
            {
                float until = t.HugSeconds + t.BenchSeconds;
                _bystanders.Cheer(0, until);
                _officials?.JoinBench(0, huddle, until);
            }

            if (_closeFans != null)
            {
                _closeFans.Mood = HostHappy ? CrowdFeeling.Joy : _hostMood == EndingMood.Bitter ? CrowdFeeling.Sorrow : CrowdFeeling.Thanks;
            }

            if (_hostMood == EndingMood.Epic && HasStands)
            {
                var near = new Vector3(-(_pitch.HalfLength + BoardDistance + StepOffset(0)), StepTop(0) + NearPlumeRow, t.StandAlong - _pitch.HalfWidth * NearPlumeAlong);
                _partyCount++;
                _effects?.Begin(_endFirst, _endSecond, _end.Seconds, t.Smoke, (uint)_partyCount * 977u, near);
                _confetti?.Burst(new Vector3(-(_pitch.HalfLength + BoardDistance), 0f, 0f), _pitch.HalfWidth, _partyCount);
            }

            _ball.gameObject.SetActive(false);
            _ballShadow.gameObject.SetActive(false);
            _ending = true;
            _endTime = _endInto = 0f;
            _endIndex = -1;
            _camReady = false;
            StepEnding(0f);
        }

        /// <summary>Avanza el guion un cuadro y prepara lo que trae cada toma.</summary>
        private void AdvanceEnding(float deltaTime)
        {
            if (_ending)
            {
                StepEnding(deltaTime);
            }
        }

        private void StepEnding(float deltaTime)
        {
            _endTime = Mathf.Min(_endTime + deltaTime, _end.Seconds);
            EndingShot shot = _end.At(_endTime, out _endInto, out int index);
            _endCut = index != _endIndex;
            if (_endCut)
            {
                _endIndex = index;
                _endShot = shot;
                _officials?.Hide();
                bool among = shot == EndingShot.Chant; // la cámara está entre los hinchas: ninguno fotografiado delante
                ShowCloseFans(shot == EndingShot.Salute || shot == EndingShot.Silence || shot == EndingShot.Thanks || among, EndingLook.StandAlong, among ? ChantRows : CloseRows);
            }

            if (_hostMood == EndingMood.Bitter || _hostMood == EndingMood.Defeat && shot != EndingShot.Thanks && shot != EndingShot.Chant)
            {
                _hushTimer = Mathf.Max(_hushTimer, CheerHold);
            }
        }

        /// <summary>Lugar, rumbo y gesto de un jugador en este instante; falso si no se lo ve en esta toma.</summary>
        private bool EndingPose(int i, PlayerModel model, MatchSnapshot final, float deltaTime, out float x, out float y, out float heading, out float speed)
        {
            bool star = i < _perTeam, upper = false;
            int rank = _endRank[i];
            float weight = 1f;
            FigurePose act;
            Vector2 at;
            if (rank < 0)
            {
                x = y = heading = speed = 0f;
                return false;
            }

            if (_endShot == EndingShot.Hug && !star)
            {
                at = Dejected(i, final, out heading, out act);
                act = i % 4 == 1 ? EndingPoses.OnTheGrass(_clock + i) : act;
                speed = 0f;
            }
            else if (_end.Place(_endShot, _endInto, star, rank, out at, out heading, out speed))
            {
                weight = EndingAct(star, rank, speed, out act, out upper);
            }
            else
            {
                x = y = 0f;
                return false;
            }

            x = at.x;
            y = at.y;
            model.Attention = false;
            model.ActPose = act;
            model.ActUpper = model.ActSteady = upper;
            if (_endCut)
            {
                model.Cut();
                model.ActWeight = weight;
            }
            else
            {
                model.ActWeight = Mathf.MoveTowards(model.ActWeight, weight, EndingActRate * deltaTime);
            }

            JoinHug(i, EndingHug(star, rank, speed));
            return true;
        }

        /// <summary>Con quiénes se abraza en esta toma: la montonera del que ganó, la del que sufrió o la pareja de rivales.</summary>
        private int EndingHug(bool star, int rank, float speed)
        {
            switch (_endShot)
            {
                case EndingShot.Hug: return star && speed <= 0f ? PileHug : NoHug;
                case EndingShot.Comfort when star: return !_endFacts.Coach && rank < 2 && _end.Comforted(_endInto) > RespectCloses ? PairHug : NoHug;
                case EndingShot.Beaten:
                case EndingShot.Comfort: return !star && !_end.RivalsSaluting ? OtherPileHug : NoHug;
                case EndingShot.Captains when rank == 0: return NoHug;
                case EndingShot.Above when _endFacts.Mood != EndingMood.Draw: return NoHug;
                case EndingShot.Above:
                case EndingShot.Captains:
                case EndingShot.Respect: return _end.Embracing(rank, _endInto) > RespectCloses ? PairHug + rank : NoHug;
                default: return NoHug;
            }
        }

        private const float RespectCloses = 0.6f; // cuando ya casi están pecho con pecho

        /// <summary>Lo que hace cada uno en cada toma; devuelve cuánto pesa el gesto.</summary>
        private float EndingAct(bool star, int rank, float speed, out FigurePose act, out bool upper)
        {
            EndingTuning t = EndingLook;
            float late = (rank * 7 + 3) % 5 * LateUnit, clock = _clock + rank * 0.37f;
            upper = false;
            switch (_endShot)
            {
                case EndingShot.Hug:
                    act = ChampionPoses.Pile(rank < Champion.EmbraceInside, _clock, late);
                    return speed > 0f ? 0f : 1f; // mientras viene, corre con los brazos abiertos
                case EndingShot.Salute:
                    upper = speed > 0f;
                    act = Salute(t, upper ? -1f : _endInto - t.RunIn);
                    return 1f;
                case EndingShot.Faces when star:
                    _end.Neighbours(true, rank, out bool left, out bool right);
                    act = EndingPoses.Together(t.LinkGap, left, right, _clock, late);
                    return 1f;
                case EndingShot.Faces:
                    upper = true;
                    act = EndingPoses.LeavingSour(rank);
                    return 1f;
                case EndingShot.Ring:
                    act = EndingPoses.Together(t.RingGap, rank > 0, rank < _endFacts.First - 1, _clock, late);
                    return 1f;
                case EndingShot.Whistle:
                    float react = Mathf.SmoothStep(0f, 1f, (_endInto - t.ReactAt - late) / 0.58f);
                    act = FigurePose.Lerp(EndingPoses.HandsOnHips(star ? 1f : -1f, 0.3f),
                        Reaction(MoodOf(star), rank, clock, late), react);
                    return 1f;
                case EndingShot.Above when _endFacts.Mood != EndingMood.Draw:
                    bool party = star == OwnHappy;
                    act = party ? EndingPoses.Together(t.AboveGap, true, true, _clock, late) : rank % 3 == 0 ? EndingPoses.FlatOut(clock) : rank % 3 == 1 ? EndingPoses.OnTheGrass(clock) : Broken(rank, clock);
                    return 1f;
                case EndingShot.Tunnel:
                    upper = true;
                    act = OwnHappy ? rank % 4 == 0 ? EntrancePoses.Greeting(0, clock) : rank % 4 == 3 ? EntrancePoses.Greeting(2, clock) : FanPoses.Clapping(0.2f * FanPoses.Wave(clock * 1.5f))
                        : _endFacts.Mood == EndingMood.Draw && rank % 2 == 0 ? FanPoses.Clapping(0.18f * FanPoses.Wave(clock * 1.4f)) : EndingPoses.LeavingSour(rank);
                    return !OwnHappy && rank % 3 == 1 ? 0f : 1f; // alguno se va con los brazos caídos
                case EndingShot.Slide:
                    act = PartyPoses.BellySlide(_endInto - _end.SlideFrom(rank), _endInto - _end.SlideFrom(rank) - t.SlideRise);
                    return speed > 0f ? 0f : 1f;
                case EndingShot.Chant:
                    act = OwnHappy ? ChampionPoses.Cheer((rank * 3 + 1) % ChampionPoses.Cheers, _clock, late) : EndingPoses.Thanking(rank, clock, _endFacts.Mood == EndingMood.Defeat ? 1f : DrawGlum);
                    return 1f;
                case EndingShot.Throw:
                    float high = _end.ThrowHeight(_endInto, out float push);
                    act = _end.Tossed(rank) ? EndingPoses.Tossed(high, _clock) : _end.Lifts(rank) ? EndingPoses.Tossing(push) : ChampionPoses.Cheer(rank % ChampionPoses.Cheers, _clock, late);
                    return 1f;
                case EndingShot.Alone:
                    act = rank == 0 ? EndingPoses.FlatOut(clock) : Broken(rank + 1, clock);
                    return 1f;
                case EndingShot.Captains when rank == 0:
                    act = EndingPoses.Handshake(_clock, t.PairApart / PlayerScale);
                    return 1f;
                case EndingShot.Comfort when star && rank < 2:
                    act = FigurePose.Lerp(rank == 0 ? EndingPoses.FaceInHands() : FanPoses.Standing(0f), FanPoses.Hugging(rank == 0 ? 0.2f : FanPoses.Wave(clock * 0.7f)), _end.Comforted(_endInto));
                    return speed > 0f ? 0f : 1f;
                case EndingShot.Beaten when star:
                case EndingShot.Comfort when star:
                    act = Broken(rank, clock);
                    return 1f;
                case EndingShot.Beaten:
                case EndingShot.Comfort:
                    if (_end.RivalsSaluting)
                    {
                        _end.Neighbours(false, rank, out bool l, out bool r);
                        act = EndingPoses.Together(t.LinkGap, l, r, _clock, late);
                    }
                    else
                    {
                        act = ChampionPoses.Pile(rank < Champion.EmbraceInside, _clock, late);
                    }

                    return 1f;
                case EndingShot.Protest:
                    act = Furious(rank, clock);
                    return speed > 0f ? 0f : 1f;
                case EndingShot.Respect:
                case EndingShot.Above:
                case EndingShot.Captains:
                    float hug = _end.Embracing(rank, _endInto);
                    act = FigurePose.Lerp(EndingPoses.Handshake(clock, t.PairApart / PlayerScale), FanPoses.Hugging(star ? FanPoses.Wave(clock * 0.8f) : 1f - FanPoses.Wave(clock * 0.8f)), hug);
                    return 1f;
                default:
                    upper = true;
                    act = EndingPoses.Thanking(rank, clock, _endFacts.Mood == EndingMood.Defeat ? 1f : _endFacts.Mood == EndingMood.Draw ? DrawGlum : 0f);
                    return 1f;
            }
        }

        private const float ChantRows = 6f; // escalones sin hinchas fotografiados cuando la cámara está en la tribuna

        private bool OwnHappy => _endFacts.Mood == EndingMood.Epic || _endFacts.Mood == EndingMood.Win || _endFacts.Mood == EndingMood.Relief;

        /// <summary>Cómo se siente un equipo: el rival, al revés que el de la persona.</summary>
        private EndingMood MoodOf(bool star) => star || _endFacts.Mood == EndingMood.Draw ? _endFacts.Mood : OwnHappy ? EndingMood.Defeat : EndingMood.Win;

        /// <summary>La reacción al silbato final: brazos arriba, manos en la cabeza o en la cintura.</summary>
        private static FigurePose Reaction(EndingMood mood, int rank, float clock, float late)
        {
            switch (mood)
            {
                case EndingMood.Epic:
                case EndingMood.Win:
                case EndingMood.Relief: return ChampionPoses.Cheer((rank * 2 + 1) % ChampionPoses.Cheers, clock, late);
                case EndingMood.Draw: return rank % 3 == 1 ? EndingPoses.OnKnees(clock) : EndingPoses.HandsOnHips(rank % 2 == 0 ? 1f : -1f, 0.4f);
                default: return rank % 4 == 0 ? FanPoses.Suffering() : rank % 4 == 1 ? ChampionPoses.Beaten() : rank % 4 == 2 ? EndingPoses.FaceInHands() : EndingPoses.OnKnees(clock);
            }
        }

        /// <summary>De la mano: mientras corren, a media altura; después suben los brazos, los sostienen con el «eeeh» y se inclinan todos juntos.</summary>
        private FigurePose Salute(EndingTuning t, float since)
        {
            float gap = t.LinkGap / PlayerScale; // la pose está en medidas del muñeco
            if (since < 0f)
            {
                return EndingPoses.Linked(gap, 0.3f, 0f);
            }

            float beat = Mathf.Repeat(since / t.SaluteEvery, 1f);
            float raise = Mathf.SmoothStep(0f, 1f, beat / SaluteUp) * (1f - Mathf.SmoothStep(0f, 1f, (beat - 1f + SaluteDown) / SaluteDown));
            float bow = Mathf.SmoothStep(0f, 1f, (beat - SaluteBowFrom) / SaluteBowTime) * (1f - Mathf.SmoothStep(0f, 1f, (beat - SaluteBowEnd) / SaluteDown));
            return EndingPoses.Linked(gap, raise, bow);
        }

        /// <summary>El que perdió, cada uno a su manera.</summary>
        private static FigurePose Broken(int rank, float clock)
        {
            switch (rank)
            {
                case 0: return EndingPoses.OnTheGrass(clock);
                case 1: return EndingPoses.Consoling(clock);
                case 2: return FanPoses.Suffering();
                case 3: return ChampionPoses.Beaten();
                case 4: return EndingPoses.OnKnees(clock);
                case 6: return EndingPoses.FaceInHands();
                case 8: return EndingPoses.OnTheGrass(clock);
                case 10: return FanPoses.Suffering();
                default: return EndingPoses.HandsOnHips(rank % 4 == 1 ? 1f : -1f, 1f);
            }
        }

        /// <summary>Los que rodean al árbitro: el capitán encima, uno que señala, uno que no lo puede creer y el que se lo quiere llevar; los demás, lejos.</summary>
        private static FigurePose Furious(int rank, float clock)
        {
            switch (rank)
            {
                case 0: return EndingPoses.Arguing(clock);
                case 1: return EndingPoses.Pointing(clock);
                case 2: return EndingPoses.Outraged(clock);
                case 3: return EndingPoses.HoldingBack(clock);
                case 4: return FanPoses.Suffering();
                case 5: return EndingPoses.HandsOnHips(1f, 1f);
                default: return EndingPoses.FaceInHands();
            }
        }

        /// <summary>El árbitro en la protesta y los del banco en el suyo.</summary>
        private void EndingOfficials(float deltaTime)
        {
            if (_officials == null)
            {
                return;
            }

            if (_endShot == EndingShot.Protest)
            {
                Vector2 at = _end.Referee(out float heading);
                _officials.Entrance(0, at, heading, 0f, EndingPoses.Enough(_endInto), 1f, false, false, _endCut, deltaTime);
            }
            else if (_endShot == EndingShot.Whistle)
            {
                _officials.Entrance(0, _end.Referee(out _), -90f, 0f, EndingPoses.FinalWhistle(_endInto), 1f, false, false, _endCut, deltaTime);
            }
            else if (_endShot == EndingShot.Captains)
            {
                Vector2 centre = _end.Referee(out _);
                for (int o = 0; o < MatchOfficials.Trio; o++)
                {
                    _officials.Entrance(o, centre + new Vector2(o == 0 ? 0f : o == 1 ? -1.25f : 1.25f, o == 0 ? 0.85f : 1.2f), -90f, 0f, default, 0f, true, false, _endCut, deltaTime);
                }
            }
            else if (_endShot == EndingShot.Throw && _endFacts.Coach)
            {
                _officials.PoseManager(0, _end.ThrowCentre, 0f, 90f, 0f, EndingPoses.Tossed(_end.ThrowHeight(_endInto, out _), _clock), 1f, false, _endCut, deltaTime);
            }
            else if (_endShot == EndingShot.Comfort && _endFacts.Coach)
            {
                Vector2 at = _end.Comforter(_endInto, out float heading, out float speed);
                _officials.PoseManager(0, at, 0f, heading, speed, FigurePose.Lerp(FanPoses.Standing(0f), FanPoses.Hugging(FanPoses.Wave(_clock * 0.7f)), _end.Comforted(_endInto)), speed > 0f ? 0f : 1f, false, _endCut, deltaTime);
                int consoled = System.Array.IndexOf(_endRank, 0, 0, _perTeam);
                if (consoled >= 0)
                {
                    _officials.EmbraceManager(0, _players[consoled], _end.Comforted(_endInto));
                }
            }
            else if (_endShot == EndingShot.Coaches)
            {
                for (int side = 0; side < 2; side++)
                {
                    Vector2 at = _end.Coach(side, out float heading);
                    _officials.PoseManager(side, at, 0f, heading, 0f, EndingPoses.Handshake(_clock, EndingLook.PairApart / PlayerScale), 1f, false, _endCut, deltaTime);
                }
            }
            else if (_endFacts.Bench && _endShot <= EndingShot.Bench)
            {
                _officials.EntranceManagers(true, deltaTime); // mientras los demás se abrazan, el DT corre al banco
            }
        }

        /// <summary>Sube y baja el grito de la gente con el final.</summary>
        private void CheerEnding(float deltaTime)
        {
            EndingTuning t = EndingLook;
            float cheer = _hostMood == EndingMood.Epic ? t.CheerEpic : _hostMood == EndingMood.Win ? t.CheerWin : _hostMood == EndingMood.Relief ? t.CheerRelief : 0f;
            _cheerLevel = Mathf.MoveTowards(_cheerLevel, cheer, deltaTime / (cheer > _cheerLevel ? CheerRise : CheerSettleSeconds));
            _surge = Mathf.MoveTowards(_surge, cheer > 0f && (_endShot == EndingShot.Salute || _endShot == EndingShot.Chant || _endShot == EndingShot.Slide) ? t.Surge : 0f, deltaTime / CheerSettleSeconds);
            if (cheer > 0f)
            {
                _cheerTimer = Mathf.Max(_cheerTimer, CheerHold);
            }
        }

        /// <summary>Tomas en las que la cámara llega a ver la tribuna de este lado.</summary>
        private bool EndingNeedsNearStand => _ending && (_endShot == EndingShot.Bench || _endShot == EndingShot.Faces || _endShot == EndingShot.Tunnel || _endShot == EndingShot.Coaches || _endShot == EndingShot.Slide);

        /// <summary>Cámara del final según la toma, al hombro.</summary>
        private void EndingCamera(out Vector3 position, out Vector3 lookAt)
        {
            CelebrationTuning c = ViewTuning.Current.Celebration;
            if (_endShot == EndingShot.Bench)
            {
                CelebrationCamera.Bench(c, _bystanders.Huddle(0).Centre, _endInto, out position, out lookAt);
            }
            else if (_endShot == EndingShot.Silence && _closeFans != null)
            {
                EndingTuning t = EndingLook;
                float u = Mathf.Clamp01(_endInto / t.SilenceSeconds), rail = _pitch.HalfLength + BoardDistance + StepOffset(0), slide = Mathf.Lerp(-t.SilenceSlide, t.SilenceSlide, u);
                position = new Vector3(-(rail - Mathf.Lerp(t.SilenceDistance, t.SilenceDistanceTo, u)), t.SilenceHeight, t.StandAlong + slide);
                lookAt = new Vector3(-rail, t.SilenceLook, t.StandAlong + slide * 0.5f);
            }
            else if (_endShot == EndingShot.Chant && _closeFans != null)
            {
                // Un hincha más: detrás de la primera fila, mirando a los jugadores por encima de los brazos.
                EndingTuning t = EndingLook;
                float u = Mathf.Clamp01(_endInto / t.ChantSeconds), back = _pitch.HalfLength + BoardDistance + StepOffset(0) + t.ChantBehind;
                position = new Vector3(-back, StepTop(0) + t.ChantHeight, t.StandAlong + Mathf.Lerp(-t.ChantSlide, t.ChantSlide, u));
                lookAt = new Vector3(-_pitch.HalfLength + t.ChantBefore, t.ChantLook, t.StandAlong + Mathf.Lerp(-t.ChantSlide, t.ChantSlide, u) * 0.4f);
            }
            else if (_endShot == EndingShot.Silence) // sin gente de cerca (calidad baja), la tribuna de lejos
            {
                CelebrationCamera.Crowd(c, -1f, _pitch.HalfLength, EndingLook.StandAlong, _endInto, out position, out lookAt);
            }
            else
            {
                _end.Camera(_endShot, _endIndex, _endInto, out position, out lookAt);
                KeepInsideWalls(ref position);
            }

            _camPosition = position;
            _camLook = lookAt;
            _camReady = true;
            position += new Vector3(Mathf.Sin(_clock * 1.9f) + 0.5f * Mathf.Sin(_clock * 4.3f), Mathf.Sin(_clock * 2.6f + 1f) + 0.4f * Mathf.Sin(_clock * 5.9f), 0f) * EndingLook.Handheld;
        }
    }
}
