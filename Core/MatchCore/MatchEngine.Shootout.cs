using System;
using System.Collections.Generic;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Tanda de penales jugada en el motor: después de la prórroga empatada, cada disparo es un penal real (pateador designado, arquero, balón físico).
    // Las reglas (cinco por equipo, alternados, muerte súbita desde el sexto) las lleva ShootoutState; el motor solo ejecuta y resuelve cada disparo.
    public sealed partial class MatchEngine
    {
        private ShootoutState _shootout;
        private MatchPlayer _shootoutTaker;
        private bool _shootoutKickLive;
        private float _shootoutKickTimer;

        /// <summary>Hay una tanda de penales en curso o terminada.</summary>
        public bool ShootoutActive => _shootout != null;

        /// <summary>La tanda tiene ganador.</summary>
        public bool ShootoutDecided => _shootout != null && _shootout.Decided;

        /// <summary>Disparos hechos hasta ahora (null si no hay tanda).</summary>
        public ShootoutResult ShootoutResult => _shootout?.Result;

        /// <summary>Penales convertidos por un equipo en la tanda.</summary>
        /// <param name="team">Equipo (0 local, 1 visitante).</param>
        public int ShootoutGoals(int team) => _shootout != null ? _shootout.Goals(team) : 0;

        /// <summary>Penales pateados por un equipo en la tanda.</summary>
        /// <param name="team">Equipo (0 local, 1 visitante).</param>
        public int ShootoutTaken(int team) => _shootout != null ? _shootout.Taken(team) : 0;

        /// <summary>Equipo al que le toca patear (-1 si no hay tanda o ya terminó).</summary>
        public int ShootoutKickingTeam => _shootout != null && !_shootout.Decided ? _shootout.NextTeam : -1;

        /// <summary>Jugador que patea el penal en curso (null fuera de la tanda).</summary>
        public MatchPlayer ShootoutKicker => _shootout != null && !_shootout.Decided ? _shootoutTaker : null;

        /// <summary>El próximo disparo ya es de muerte súbita (después de los cinco de cada equipo).</summary>
        public bool ShootoutSuddenDeath => _shootout != null && _shootout.InSuddenDeath;

        /// <summary>
        /// Empieza la tanda de penales: el partido tiene que haber terminado empatado. Cada equipo patea con los jugadores que seguían en la cancha;
        /// los designados van primero (en el orden recibido) y el resto, por calidad (los arqueros al final).
        /// </summary>
        /// <param name="homeOrder">Identificadores de los pateadores del local en orden (null o vacío = por calidad).</param>
        /// <param name="awayOrder">Identificadores de los pateadores del visitante en orden.</param>
        /// <param name="firstTeam">Equipo que patea primero (0 local, 1 visitante).</param>
        /// <returns>Verdadero si arrancó.</returns>
        public bool BeginShootout(IReadOnlyList<int> homeOrder, IReadOnlyList<int> awayOrder, int firstTeam = 0)
        {
            if (_shootout != null || !EndedTied)
            {
                return false;
            }

            List<ShootoutTaker> home = ShootoutTakers(Teams[0], homeOrder), away = ShootoutTakers(Teams[1], awayOrder);
            if (home.Count == 0 || away.Count == 0)
            {
                return false;
            }

            _shootout = new ShootoutState(home, away, Config.Rules.ShootoutKicks, firstTeam);
            AddEvent(MatchEventType.ShootoutStart, -1, -1, Vec2.Zero);
            StartShootoutKick();
            return true;
        }

        private List<ShootoutTaker> ShootoutTakers(TeamState team, IReadOnlyList<int> order)
        {
            var result = new List<ShootoutTaker>();
            var used = new HashSet<int>();
            var eligible = new List<MatchPlayer>();
            for (int i = 0; i < team.Players.Length; i++)
            {
                if (!team.Players[i].SentOff)
                {
                    eligible.Add(team.Players[i]);
                }
            }

            if (order != null)
            {
                foreach (int id in order)
                {
                    MatchPlayer p = eligible.Find(x => x.PlayerId == id);
                    if (p != null && used.Add(p.Index))
                    {
                        result.Add(new ShootoutTaker(p.PlayerId, ShootoutQuality(p)));
                    }
                }
            }

            eligible.Sort((a, b) =>
            {
                int keeper = a.IsKeeper.CompareTo(b.IsKeeper); // los arqueros patean al final
                return keeper != 0 ? keeper : ShootoutQuality(b).CompareTo(ShootoutQuality(a));
            });
            foreach (MatchPlayer p in eligible)
            {
                if (used.Add(p.Index))
                {
                    result.Add(new ShootoutTaker(p.PlayerId, ShootoutQuality(p)));
                }
            }

            return result;
        }

        private static float ShootoutQuality(MatchPlayer p) => 0.5f * (p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Composure));

        /// <summary>Prepara el próximo penal: todos patean al mismo arco, cada uno en su lugar (pateador en el punto, arquero en la línea, el resto en el círculo central).</summary>
        private void StartShootoutKick()
        {
            int team = _shootout.NextTeam;
            TeamState kicking = Teams[team], defending = Teams[1 - team];
            kicking.AttackDirection = 1f; // la tanda se patea toda en el mismo arco
            defending.AttackDirection = -1f;
            int takerId = _shootout.TakerFor(team).PlayerId;
            _shootoutTaker = null;
            for (int i = 0; i < kicking.Players.Length; i++)
            {
                MatchPlayer p = kicking.Players[i];
                if (!p.SentOff && p.PlayerId == takerId)
                {
                    _shootoutTaker = p;
                    break;
                }
            }

            if (_shootoutTaker == null)
            {
                for (int i = 0; i < kicking.Players.Length && _shootoutTaker == null; i++)
                {
                    _shootoutTaker = kicking.Players[i].SentOff ? null : kicking.Players[i];
                }
            }

            _shootoutKickLive = false;
            StartSetPiece(new Restart(RestartKind.Penalty, team, Pitch.PenaltySpot(1f)));
            PlaceShootoutPlayers(team);
        }

        private void PlaceShootoutPlayers(int kickingTeam)
        {
            Vec2 spot = Pitch.PenaltySpot(1f);
            int row = 0;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                if (p.SentOff)
                {
                    continue;
                }

                TeamState team = Teams[p.Team];
                Vec2 at;
                if (p == _shootoutTaker)
                {
                    at = new Vec2(spot.X - Config.Tuning.TakerOffset, 0f);
                }
                else if (p.Team != kickingTeam && p.IsKeeper && team.HasKeeper)
                {
                    at = new Vec2(Pitch.HalfLength - Config.Tuning.ShootoutKeeperInset, 0f);
                }
                else
                {
                    // El resto espera en el círculo central, cada equipo de su lado.
                    float side = p.Team == 0 ? -1f : 1f;
                    row++;
                    at = new Vec2(side * (Config.Tuning.ShootoutWaitX + (row % 3) * Config.Tuning.ShootoutWaitSpacing),
                        ((row / 3) % 6 - 2.5f) * Config.Tuning.ShootoutWaitSpacing);
                }

                p.Pos = at;
                p.Target = at;
                p.Speed = 0f;
                p.SpeedFactor = 0f;
                p.Heading = p.Team == kickingTeam || p.IsKeeper ? (p.Team == kickingTeam ? 0f : MathF.PI) : (p.Team == 0 ? 0f : MathF.PI);
                p.Action = PlayerAction.Idle;
                p.ActionTimer = 0f;
                p.KickTimer = 0f;
                p.Diving = false;
                p.WantsTackle = false;
                p.DiveHeight = 0f;
            }
        }

        /// <summary>El penal en curso terminó (convertido, atajado, errado o sin resolver): se anota y empieza la pausa hasta el próximo.</summary>
        private void ResolveShootoutKick(bool scored, Vec2 at)
        {
            if (_shootout == null || !_shootoutKickLive)
            {
                return;
            }

            _shootoutKickLive = false;
            int team = _shootout.NextTeam;
            _shootout.Record(scored);
            AddEvent(scored ? MatchEventType.ShootoutGoal : MatchEventType.ShootoutMiss, team, _shootoutTaker != null ? _shootoutTaker.Index : -1, at);
            Owner = null;
            _shotLive = false;
            _passActive = false;
            _offsideActive = false;
            _celebrator = scored ? _shootoutTaker : null;
            Phase = MatchPhase.GoalPause;
            _phaseTimer = scored ? Config.Rules.ShootoutGoalPause : Config.Rules.ShootoutMissPause;
        }

        /// <summary>Al terminar la pausa: si la tanda tiene ganador se termina el partido; si no, sigue el próximo penal.</summary>
        private void AdvanceShootout()
        {
            if (_shootout.Decided)
            {
                Owner = null;
                Phase = MatchPhase.Finished;
                return;
            }

            StartShootoutKick();
        }

        /// <summary>Cuenta el tiempo del penal en curso; si no se resuelve (balón que rebota sin salir ni entrar), se da por errado.</summary>
        private void TickShootoutKick(float dt)
        {
            if (_shootout == null || !_shootoutKickLive || Phase != MatchPhase.Playing)
            {
                return;
            }

            _shootoutKickTimer -= dt;
            if (_shootoutKickTimer <= 0f)
            {
                ResolveShootoutKick(false, Ball.Pos.Horizontal);
            }
        }
    }
}
