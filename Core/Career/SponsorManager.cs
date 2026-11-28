using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Competitions;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Avance de un desafío de sponsor.</summary>
    public struct ChallengeProgress
    {
        /// <summary>Desafío.</summary>
        public SponsorChallenge Challenge;
        /// <summary>Valor actual de lo que se mide.</summary>
        public float Value;
        /// <summary>0 pendiente, 1 cumplido, 2 fallado.</summary>
        public int State;
        /// <summary>Si ahora mismo cumpliría el objetivo.</summary>
        public bool OnTrack;
    }

    /// <summary>
    /// Sponsors por categoría de club: ofrece los tres de la categoría (barrio, regional o candidato), firma uno por temporada, evalúa sus desafíos en mitad de temporada, al final o al instante
    /// si se rompe un límite, paga el bono y, si un desafío obligatorio falla, rescinde el contrato (se pierde el bono, se resta Manejo del Club y se borra el texto de la camiseta).
    /// </summary>
    public sealed class SponsorManager
    {
        private const float ScoreMax = 100f;
        private const int FirstTier = 1, LastTier = 3;
        private readonly CareerSession _s;

        /// <summary>Crea el administrador de sponsors de una partida.</summary>
        /// <param name="session">Partida.</param>
        public SponsorManager(CareerSession session)
        {
            _s = session;
        }

        private OperationsState Ops => _s.Data.Ops;

        /// <summary>Categoría del club del usuario: 1 barrio, 2 regional, 3 candidato (según la jerarquía del club).</summary>
        public int PrestigeTier
        {
            get
            {
                switch (_s.TierOf(_s.Data.UserClubId))
                {
                    case ClubTier.Big: return LastTier;
                    case ClubTier.Mid: return 2;
                    default: return FirstTier;
                }
            }
        }

        /// <summary>Los sponsors que ofrecen firmar al club del usuario (solo los de su categoría).</summary>
        public List<SponsorData> Offers() => _s.Content.Sponsors.Where(x => x.tier == PrestigeTier).ToList();

        /// <summary>Busca un sponsor por identificador.</summary>
        /// <param name="id">Identificador.</param>
        public SponsorData Find(string id) => _s.Content.Sponsors.FirstOrDefault(x => x.id == id);

        /// <summary>Sponsor del contrato de esta temporada (null si no hay).</summary>
        public SponsorData Current => Ops.Contract != null && Ops.Contract.Season == _s.Data.Season ? Find(Ops.Contract.SponsorId) : null;

        /// <summary>Contrato de esta temporada (null si no hay).</summary>
        public SponsorContract Contract => Ops.Contract != null && Ops.Contract.Season == _s.Data.Season ? Ops.Contract : null;

        /// <summary>Falta elegir sponsor: no hay contrato esta temporada, no se rechazó ofrecerlo y hay sponsors para la categoría.</summary>
        public bool NeedsChoice => !_s.Data.TournamentOnly && Contract == null && Ops.DeclinedSeason != _s.Data.Season && Offers().Count > 0;

        /// <summary>Convierte unidades de los archivos de datos en dinero del juego.</summary>
        /// <param name="units">Unidades (por ejemplo 4000 para «$4.000»).</param>
        public long Money(long units) => units * _s.Config.Career.OpsMoneyScale;

        /// <summary>Firma con un sponsor de la categoría: cobra la firma, se estampa su texto en la camiseta y empiezan a correr sus desafíos.</summary>
        /// <param name="sponsorId">Sponsor elegido.</param>
        /// <returns>Falso si no existe, no es de la categoría del club o ya hay contrato esta temporada.</returns>
        public bool Sign(string sponsorId)
        {
            SponsorData sponsor = Offers().FirstOrDefault(x => x.id == sponsorId);
            if (sponsor == null || Contract != null)
            {
                return false;
            }

            Ops.Contract = new SponsorContract { SponsorId = sponsor.id, Season = _s.Data.Season, Status = ContractStatus.Active, ShirtText = sponsor.shirtText };
            Ops.Contract.ChallengeStates.AddRange(sponsor.challenges.Select(c => 0));
            Ops.SeasonRedCards = 0;
            _s.Data.Finances[_s.Data.UserClubId].Record(_s.Data.Today, FinanceCategory.Sponsors, Money(sponsor.signingFee));
            Ops.Management = Math.Min(ScoreMax, Ops.Management + _s.Config.Career.SponsorSignManagement);
            return true;
        }

        /// <summary>El usuario decide no firmar con nadie esta temporada (no se vuelve a ofrecer hasta la próxima).</summary>
        public void Decline() => Ops.DeclinedSeason = _s.Data.Season;

        /// <summary>Texto de la camiseta ahora mismo (vacío si no hay sponsor vigente).</summary>
        public string ShirtText => Ops.ShirtText;

        /// <summary>Avance de los desafíos del contrato vigente.</summary>
        public List<ChallengeProgress> Progress()
        {
            var list = new List<ChallengeProgress>();
            SponsorData sponsor = Current;
            SponsorContract contract = Contract;
            if (sponsor == null || contract == null)
            {
                return list;
            }

            for (int i = 0; i < sponsor.challenges.Count; i++)
            {
                Measure(sponsor.challenges[i], out float value, out bool pass);
                list.Add(new ChallengeProgress { Challenge = sponsor.challenges[i], Value = value, State = i < contract.ChallengeStates.Count ? contract.ChallengeStates[i] : 0, OnTrack = pass });
            }

            return list;
        }

        /// <summary>Después de un partido del usuario: rompe el contrato en el acto si se pasó un límite (tarjetas rojas, derrotas en clásicos).</summary>
        public void OnUserMatchPlayed()
        {
            Evaluate(ChallengeTiming.ImmediateOnFail);
            CheckMidSeason();
        }

        /// <summary>Evalúa los desafíos de mitad de temporada cuando termina el primer torneo (con su fase final).</summary>
        public void CheckMidSeason()
        {
            SponsorContract contract = Contract;
            if (contract == null || contract.Status != ContractStatus.Active || contract.MidEvaluated || !_s.IsCompetitionFinished(TournamentKind.Apertura))
            {
                return;
            }

            contract.MidEvaluated = true;
            Evaluate(ChallengeTiming.MidSeason);
        }

        /// <summary>Al cerrar la temporada: evalúa todo lo pendiente y, si todo se cumplió, cobra el bono (si no, no hay bono).</summary>
        public void OnSeasonEnd()
        {
            SponsorContract contract = Contract;
            SponsorData sponsor = Current;
            if (contract == null || sponsor == null || contract.Status != ContractStatus.Active)
            {
                return;
            }

            Evaluate(ChallengeTiming.EndOfSeason);
            if (contract.Status != ContractStatus.Active)
            {
                return;
            }

            if (contract.ChallengeStates.All(st => st == 1))
            {
                contract.Status = ContractStatus.Completed;
                _s.Data.Finances[_s.Data.UserClubId].Record(_s.Data.Today, FinanceCategory.Sponsors, Money(sponsor.completionBonus));
                Ops.Management = Math.Min(ScoreMax, Ops.Management + _s.Config.Career.SponsorCompletionManagement);
                _s.Post("news.sponsor_completed", sponsor.name);
            }
            else
            {
                contract.Status = ContractStatus.Expired;
                _s.Post("news.sponsor_expired", sponsor.name);
            }
        }

        private void Evaluate(ChallengeTiming timing)
        {
            SponsorData sponsor = Current;
            SponsorContract contract = Contract;
            if (sponsor == null || contract == null || contract.Status != ContractStatus.Active)
            {
                return;
            }

            for (int i = 0; i < sponsor.challenges.Count && contract.Status == ContractStatus.Active; i++)
            {
                SponsorChallenge c = sponsor.challenges[i];
                if (contract.ChallengeStates[i] != 0)
                {
                    continue;
                }

                Measure(c, out _, out bool pass);
                if (timing == ChallengeTiming.ImmediateOnFail)
                {
                    if (c.TimingEnum == ChallengeTiming.ImmediateOnFail && !pass)
                    {
                        Fail(sponsor, contract, i);
                    }

                    continue;
                }

                if (timing == ChallengeTiming.MidSeason && c.TimingEnum != ChallengeTiming.MidSeason)
                {
                    continue;
                }

                // Al cerrar la temporada se resuelve todo lo que quedó pendiente.
                if (pass)
                {
                    contract.ChallengeStates[i] = 1;
                }
                else
                {
                    Fail(sponsor, contract, i);
                }
            }
        }

        private void Fail(SponsorData sponsor, SponsorContract contract, int index)
        {
            contract.ChallengeStates[index] = 2;
            if (sponsor.challenges[index].mandatory)
            {
                Rescind(sponsor, contract, sponsor.challenges[index]);
            }
        }

        private void Rescind(SponsorData sponsor, SponsorContract contract, SponsorChallenge failed)
        {
            contract.Status = ContractStatus.Rescinded;
            contract.ShirtText = string.Empty; // desaparece el sponsor de la camiseta hasta la próxima temporada
            Ops.Management = Math.Max(0f, Ops.Management - sponsor.rescissionClubManagementPenalty);
            Ops.PendingRescission = new RescissionNotice
            {
                SponsorName = sponsor.name, ChallengeId = failed.id, LostBonus = Money(sponsor.completionBonus), Penalty = sponsor.rescissionClubManagementPenalty
            };
            _s.Post("news.sponsor_rescinded", sponsor.name);
        }

        /// <summary>Aviso de rescisión pendiente de mostrar (se entrega una sola vez).</summary>
        public RescissionNotice TakeRescission()
        {
            RescissionNotice notice = Ops.PendingRescission;
            Ops.PendingRescission = null;
            return notice;
        }

        /// <summary>Mide un desafío: el valor actual y si ahora cumpliría el objetivo.</summary>
        private void Measure(SponsorChallenge c, out float value, out bool pass)
        {
            CareerData d = _s.Data;
            int season = d.Season, user = d.UserClubId;
            List<Fixture> mine = d.Fixtures.Where(f => f.IsPlayed && f.CompetitionId / 10 == season && (f.HomeClubId == user || f.AwayClubId == user)).ToList();
            bool IsLeagueMatch(Fixture f)
            {
                var kind = (TournamentKind)(f.CompetitionId % 10);
                return kind == TournamentKind.Apertura || kind == TournamentKind.Clausura || kind == TournamentKind.NacionalB;
            }

            int Result(Fixture f) => (f.HomeClubId == user ? f.HomeGoals.Value - f.AwayGoals.Value : f.AwayGoals.Value - f.HomeGoals.Value);
            List<Fixture> classics = mine.Where(f => IsLeagueMatch(f) && _s.RivalryBetween(f.HomeClubId, f.AwayClubId) != RivalryLevel.None).ToList();
            switch (c.KindEnum)
            {
                case ChallengeKind.RedCardsMax:
                    value = Ops.SeasonRedCards;
                    pass = value <= c.target;
                    return;
                case ChallengeKind.HomeWinsMin:
                    value = mine.Count(f => IsLeagueMatch(f) && f.HomeClubId == user && Result(f) > 0);
                    pass = value >= c.target;
                    return;
                case ChallengeKind.AvoidBottom:
                {
                    List<Standing> table = _s.AnnualTable();
                    int rank = table.FindIndex(x => x.ClubId == user) + 1;
                    value = rank;
                    pass = rank > 0 && rank <= table.Count - (int)c.target;
                    return;
                }

                case ChallengeKind.AnnualPositionMax:
                {
                    int rank = _s.AnnualTable().FindIndex(x => x.ClubId == user) + 1;
                    value = rank;
                    pass = rank > 0 && rank <= c.target;
                    return;
                }

                case ChallengeKind.YouthMinutesShareMin:
                    value = _s.BoardSnapshot().YouthMinutesShare;
                    pass = value >= c.target;
                    return;
                case ChallengeKind.PlayoffQualified:
                    value = d.Fixtures.Any(f => f.CompetitionId / 10 == season && ((TournamentKind)(f.CompetitionId % 10) == TournamentKind.AperturaPlayoff
                                                                                       || (TournamentKind)(f.CompetitionId % 10) == TournamentKind.ClausuraPlayoff)
                                                && (f.HomeClubId == user || f.AwayClubId == user)) ? 1f : 0f;
                    pass = value >= 1f;
                    return;
                case ChallengeKind.ClassicLossesMax:
                    value = classics.Count(f => Result(f) < 0);
                    pass = value <= c.target;
                    return;
                case ChallengeKind.ClassicWinsMin:
                    value = classics.Count(f => Result(f) > 0);
                    pass = value >= c.target;
                    return;
                case ChallengeKind.TitleWon:
                    value = _s.CompetitionHistory().Count(r => r.Season == season && r.Finished && r.UserChampion);
                    pass = value >= 1f;
                    return;
                case ChallengeKind.CupStageMax:
                {
                    List<Fixture> cup = mine.Where(f => (TournamentKind)(f.CompetitionId % 10) == TournamentKind.Cup).ToList();
                    value = cup.Count == 0 ? float.MaxValue : cup.Min(f => _s.TiesInRound(f));
                    pass = cup.Count > 0 && value <= c.target;
                    return;
                }

                default:
                    value = 0f;
                    pass = true;
                    return;
            }
        }
    }
}
