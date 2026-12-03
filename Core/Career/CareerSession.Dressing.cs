using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Fila del informe del vestuario de un jugador.</summary>
    public sealed class DressingRow
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Rasgo de personalidad.</summary>
        public PersonalityTrait Trait;
        /// <summary>Peso en el vestuario.</summary>
        public DressingRoomTier Tier;
        /// <summary>Número de grupito (0 = ninguno; 1 en adelante, del más grande al más chico).</summary>
        public int Clique;
        /// <summary>Moral (0–100).</summary>
        public float Morale;
        /// <summary>Su mentor (0 si no tiene).</summary>
        public int Mentor;
    }

    // Vestuario: relaciones y grupitos, peleas entre titulares y mentoría de los jóvenes. La mentoría se guarda como texto en OperationsState.Blobs["mentors"]
    // ("protegido|mentor|semanas;…"); las relaciones salen de datos fijos de cada jugador y no se guardan.
    public sealed partial class CareerSession
    {
        private const string MentorsKey = "mentors";
        private readonly Dictionary<int, (int Mentor, int Weeks)> _mentors = new Dictionary<int, (int, int)>();

        private void SyncMentors() => Data.Ops.Blobs[MentorsKey] = string.Join(";", _mentors.OrderBy(k => k.Key).Select(k => k.Key.ToString(Inv) + "|" + k.Value.Mentor.ToString(Inv) + "|" + k.Value.Weeks.ToString(Inv)));

        private void RestoreMentors()
        {
            _mentors.Clear();
            foreach (string[] f in Records(MentorsKey, 3))
            {
                int protege = int.Parse(f[0], Inv), mentor = int.Parse(f[1], Inv);
                if (Data.Players.ContainsKey(protege) && Data.Players.ContainsKey(mentor))
                {
                    _mentors[protege] = (mentor, int.Parse(f[2], Inv));
                }
            }
        }

        internal void TestMentoringWeek() => MentoringWeek();

        internal void TestDressingMonth() => DressingMonth();

        /// <summary>Un jugador puede tener mentor (es del plantel y tiene la edad de un protegido).</summary>
        /// <param name="playerId">Jugador.</param>
        public bool CanBeProtege(int playerId) => UserSquadPlayers().Any(p => p.Id == playerId && p.AgeOn(Data.Today) <= _cfg.Career.Relations.MaxProtegeAge);

        /// <summary>Mentor de un jugador (0 si no tiene).</summary>
        /// <param name="protegeId">Protegido.</param>
        public int MentorOf(int protegeId) => _mentors.TryGetValue(protegeId, out (int Mentor, int Weeks) m) ? m.Mentor : 0;

        /// <summary>Protegidos de un jugador.</summary>
        /// <param name="mentorId">Mentor.</param>
        public List<int> ProtegesOf(int mentorId) => _mentors.Where(k => k.Value.Mentor == mentorId).Select(k => k.Key).OrderBy(id => id).ToList();

        private IReadOnlyList<Player> UserSquadPlayers() => FullRoster(Data.UserClubId);

        /// <summary>Jugadores que pueden ser mentores de un joven, del mejor al peor (profesionales y líderes primero, después los de más peso en el vestuario).</summary>
        /// <param name="protegeId">Protegido.</param>
        public List<Player> MentorCandidates(int protegeId)
        {
            RelationshipConfig rc = _cfg.Career.Relations;
            return UserSquadPlayers().Where(m => m.Id != protegeId && m.AgeOn(Data.Today) >= rc.MinMentorAge && ProtegesOf(m.Id).Count(id => id != protegeId) < rc.MaxPerMentor)
                .OrderByDescending(m => m.Personality == PersonalityTrait.Professional || m.Personality == PersonalityTrait.Leader)
                .ThenBy(m => m.Personality == PersonalityTrait.Temperamental)
                .ThenByDescending(m => DressingRoom.Influence(m, Data.Today)).ThenBy(m => m.Id).ToList();
        }

        /// <summary>Elige (o quita, con 0) el mentor de un joven.</summary>
        /// <param name="protegeId">Protegido (hasta la edad máxima).</param>
        /// <param name="mentorId">Mentor, o 0 para quitarlo.</param>
        /// <returns>Falso si no se pudo (no son del plantel, edades incorrectas o el mentor ya tiene el máximo de protegidos).</returns>
        public bool SetMentor(int protegeId, int mentorId)
        {
            RelationshipConfig rc = _cfg.Career.Relations;
            Player protege = UserSquadPlayers().FirstOrDefault(p => p.Id == protegeId);
            if (protege == null)
            {
                return false;
            }

            if (mentorId == 0)
            {
                bool removed = _mentors.Remove(protegeId);
                SyncMentors();
                return removed;
            }

            if (protege.AgeOn(Data.Today) > rc.MaxProtegeAge || !MentorCandidates(protegeId).Any(m => m.Id == mentorId))
            {
                return false;
            }

            if (MentorOf(protegeId) != mentorId)
            {
                _mentors[protegeId] = (mentorId, 0);
            }

            SyncMentors();
            return true;
        }

        /// <summary>Multiplicador del progreso de un jugador por tener mentor (1 si no tiene).</summary>
        /// <param name="playerId">Jugador.</param>
        private float MentoringScale(int playerId)
        {
            if (!_mentors.TryGetValue(playerId, out (int Mentor, int Weeks) m) || !Data.Players.TryGetValue(m.Mentor, out Player mentor))
            {
                return 1f;
            }

            RelationshipConfig rc = _cfg.Career.Relations;
            bool good = mentor.Personality == PersonalityTrait.Professional || mentor.Personality == PersonalityTrait.Leader;
            return rc.MentorGrowth + (good ? rc.MentorTraitBonus : 0f);
        }

        /// <summary>Semana de mentoría: se suman semanas y, al cumplir las necesarias, el protegido puede contagiarse el rasgo del mentor. Se cancela solo si dejan de estar en el club.</summary>
        private void MentoringWeek()
        {
            RelationshipConfig rc = _cfg.Career.Relations;
            Common.IRandom rng = _dayRng.Fork("mentoria" + Data.Today.Ticks);
            var squadIds = new HashSet<int>(UserSquadPlayers().Select(p => p.Id));
            foreach (int protegeId in _mentors.Keys.ToList())
            {
                (int mentorId, int weeks) = _mentors[protegeId];
                Player protege = Data.Players[protegeId], mentor = Data.Players[mentorId];
                if (!squadIds.Contains(protegeId) || !squadIds.Contains(mentorId) || protege.AgeOn(Data.Today) > rc.MaxProtegeAge)
                {
                    _mentors.Remove(protegeId);
                    continue;
                }

                weeks++;
                if (weeks >= rc.ShiftWeeks)
                {
                    weeks = 0;
                    bool good = mentor.Personality == PersonalityTrait.Professional || mentor.Personality == PersonalityTrait.Leader;
                    bool bad = mentor.Personality == PersonalityTrait.Temperamental;
                    PersonalityTrait target = good ? PersonalityTrait.Professional : PersonalityTrait.Temperamental;
                    if ((good || bad) && protege.Personality != target && rng.NextFloat() < (good ? rc.GoodShiftChance : rc.BadShiftChance))
                    {
                        protege.Personality = target;
                        _inbox.Post("news.mentor_shift", protegeId.ToString(Inv), mentorId.ToString(Inv), "personality." + target);
                    }
                }

                _mentors[protegeId] = (mentorId, weeks);
            }

            SyncMentors();
        }

        /// <summary>Informe del vestuario: personalidad, peso, grupito y moral de cada jugador del usuario (los de más peso primero).</summary>
        public List<DressingRow> DressingReport()
        {
            IReadOnlyList<Player> squad = UserSquadPlayers();
            Dictionary<int, DressingRoomTier> tiers = DressingRoom.Hierarchy(squad, Data.Today);
            List<List<int>> cliques = Relationships.Cliques(squad, Data.Today, _cfg.Career.Relations);
            return squad.Select(p => new DressingRow
            {
                PlayerId = p.Id, Trait = p.Personality, Tier = tiers[p.Id], Morale = Data.Conditions[p.Id].Morale, Mentor = MentorOf(p.Id),
                Clique = cliques.FindIndex(g => g.Contains(p.Id)) + 1
            }).OrderByDescending(r => r.Tier).ThenByDescending(r => DressingRoom.Influence(Data.Players[r.PlayerId], Data.Today)).ThenBy(r => r.PlayerId).ToList();
        }

        /// <summary>Con quién mejor y peor se lleva un jugador (hasta <paramref name="count"/> de cada lado).</summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="count">Cuántos de cada lado.</param>
        public (List<Player> Friends, List<Player> Rivals) RelationsOf(int playerId, int count)
        {
            RelationshipConfig rc = _cfg.Career.Relations;
            Player me = Data.Players[playerId];
            var others = UserSquadPlayers().Where(p => p.Id != playerId).Select(p => (p, a: Relationships.Affinity(me, p, Data.Today, rc))).ToList();
            return (others.Where(x => x.a >= rc.FriendFrom).OrderByDescending(x => x.a).ThenBy(x => x.p.Id).Take(count).Select(x => x.p).ToList(),
                    others.Where(x => x.a <= rc.FeudUpTo).OrderBy(x => x.a).ThenBy(x => x.p.Id).Take(count).Select(x => x.p).ToList());
        }

        /// <summary>
        /// Revisión mensual de las relaciones: cada grupito acerca la moral de sus miembros a la del grupo y los peleados que juegan juntos de titulares pierden moral
        /// (el buzón avisa de la pelea).
        /// </summary>
        private void DressingMonth()
        {
            RelationshipConfig rc = _cfg.Career.Relations;
            IReadOnlyList<Player> squad = UserSquadPlayers();
            foreach (List<int> clique in Relationships.Cliques(squad, Data.Today, rc))
            {
                float mean = clique.Average(id => Data.Conditions[id].Morale);
                foreach (int id in clique)
                {
                    PlayerCondition cond = Data.Conditions[id];
                    cond.Morale = Common.MathUtil.Clamp(cond.Morale + rc.CliquePull * (mean - cond.Morale), 0f, 100f);
                }
            }

            List<int> starters = UserLineup().Starters.Select(p => p.Id).ToList();
            bool announced = false;
            for (int i = 0; i < starters.Count; i++)
            {
                for (int j = i + 1; j < starters.Count; j++)
                {
                    Player a = Data.Players[starters[i]], b = Data.Players[starters[j]];
                    if (!Relationships.AreFeuding(a, b, Data.Today, rc))
                    {
                        continue;
                    }

                    foreach (Player p in new[] { a, b })
                    {
                        PlayerCondition cond = Data.Conditions[p.Id];
                        cond.Morale = Math.Max(0f, cond.Morale - rc.FeudMorale);
                    }

                    if (!announced)
                    {
                        announced = true;
                        _inbox.Post("news.feud", a.Id.ToString(Inv), b.Id.ToString(Inv));
                    }
                }
            }
        }
    }
}
