using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Competitions;
using Football.Core.Domain;
using Football.Core.MatchCore;
using Football.Core.Management;

namespace Football.Core.Career
{
    // Informes: análisis del último partido del usuario (se guarda como texto en OperationsState.Blobs["analysis"]) e informe previo del rival.
    public sealed partial class CareerSession
    {
        private const string AnalysisKey = "analysis";
        private MatchAnalysis _lastAnalysis;

        /// <summary>Análisis del último partido del usuario (null si todavía no jugó ninguno).</summary>
        public MatchAnalysis LastAnalysis => _lastAnalysis;

        private void SyncAnalysis()
        {
            if (_lastAnalysis != null)
            {
                Data.Ops.Blobs[AnalysisKey] = _lastAnalysis.Encode();
            }
        }

        private void RestoreAnalysis() => _lastAnalysis = Data.Ops.Blobs.TryGetValue(AnalysisKey, out string text) ? MatchAnalysis.Decode(text) : null;

        /// <summary>Analiza el partido que acaba de jugar el usuario y guarda el análisis.</summary>
        private void AnalyzeUserMatch(Fixture f, MatchReport report)
        {
            int side = f.HomeClubId == Data.UserClubId ? 0 : 1;
            int opponent = side == 0 ? f.AwayClubId : f.HomeClubId;
            _lastAnalysis = MatchAnalyzer.Analyze(report, side, Data.Club(opponent)?.Name ?? string.Empty, _cfg.Career.Analysis);
            SyncAnalysis();
        }

        /// <summary>Club del próximo rival del usuario (0 si no hay más partidos).</summary>
        public int NextOpponentId()
        {
            Fixture f = NextUserFixture();
            return f == null ? 0 : (f.HomeClubId == Data.UserClubId ? f.AwayClubId : f.HomeClubId);
        }

        /// <summary>Informe previo de un rival: su momento, sus figuras, sus líneas fuerte y débil y qué conviene hacer.</summary>
        /// <param name="clubId">Club rival.</param>
        public RivalReport RivalReportFor(int clubId)
        {
            Club club = Data.Club(clubId);
            var r = new RivalReport { ClubId = clubId, Name = club?.Name ?? string.Empty };
            if (club == null)
            {
                return r;
            }

            List<Standing> table = AnnualTable(Data.Season, club.Division);
            int at = table.FindIndex(s => s.ClubId == clubId);
            if (at >= 0)
            {
                r.Position = at + 1;
                r.Played = table[at].Played;
                r.Points = table[at].Points;
            }

            List<Fixture> played = Data.Fixtures.Where(f => f.IsPlayed && (f.HomeClubId == clubId || f.AwayClubId == clubId)).OrderBy(f => f.Date).ToList();
            int goalsFor = 0, goalsAgainst = 0;
            foreach (Fixture f in played)
            {
                bool home = f.HomeClubId == clubId;
                goalsFor += (home ? f.HomeGoals : f.AwayGoals) ?? 0;
                goalsAgainst += (home ? f.AwayGoals : f.HomeGoals) ?? 0;
            }

            r.GoalsForAverage = played.Count > 0 ? (float)goalsFor / played.Count : 0f;
            r.GoalsAgainstAverage = played.Count > 0 ? (float)goalsAgainst / played.Count : 0f;
            r.Form = string.Concat(played.Skip(Math.Max(0, played.Count - _cfg.Career.Analysis.FormGames)).Select(f =>
            {
                bool home = f.HomeClubId == clubId;
                int mine = (home ? f.HomeGoals : f.AwayGoals) ?? 0, theirs = (home ? f.AwayGoals : f.HomeGoals) ?? 0;
                return mine > theirs ? "G" : mine == theirs ? "E" : "P";
            }));

            List<Player> squad = Squad(clubId);
            RivalPlayer Make(Player p)
            {
                Data.SeasonStats.TryGetValue(p.Id, out CardStats s);
                return new RivalPlayer
                {
                    PlayerId = p.Id, Name = (p.FirstName + " " + p.LastName).Trim(), Position = "pos." + p.Position, Overall = VisibleRating(p),
                    Goals = s?.Goals ?? 0, Assists = s?.Assists ?? 0
                };
            }

            foreach (Player p in squad.OrderByDescending(VisibleRating).ThenBy(p => p.Id).Take(3))
            {
                r.KeyPlayers.Add(Make(p));
            }

            Player scorer = squad.Where(p => Data.SeasonStats.TryGetValue(p.Id, out CardStats s) && s.Goals > 0).OrderByDescending(p => Data.SeasonStats[p.Id].Goals).ThenBy(p => p.Id).FirstOrDefault();
            Player assister = squad.Where(p => Data.SeasonStats.TryGetValue(p.Id, out CardStats s) && s.Assists > 0).OrderByDescending(p => Data.SeasonStats[p.Id].Assists).ThenBy(p => p.Id).FirstOrDefault();
            r.TopScorer = scorer == null ? null : Make(scorer);
            r.TopAssister = assister == null ? null : Make(assister);

            var lines = new Dictionary<PitchLine, float>();
            foreach (PitchLine line in new[] { PitchLine.Defence, PitchLine.Midfield, PitchLine.Attack })
            {
                List<float> values = squad.Where(p => PlayerRatings.LineOf(p.Position) == line).Select(p => PlayerRatings.Overall(p.Attributes, p.Position)).OrderByDescending(v => v).Take(4).ToList();
                if (values.Count > 0)
                {
                    lines[line] = values.Average();
                }
            }

            if (lines.Count > 0)
            {
                KeyValuePair<PitchLine, float> strong = lines.OrderByDescending(k => k.Value).First(), weak = lines.OrderBy(k => k.Value).First();
                r.StrongestLine = "line." + strong.Key.ToString().ToLowerInvariant();
                r.WeakestLine = "line." + weak.Key.ToString().ToLowerInvariant();
                r.StrongestLineValue = strong.Value;
                r.WeakestLineValue = weak.Value;
            }

            r.Unavailable = squad.Count(p => Data.Conditions.TryGetValue(p.Id, out PlayerCondition c) && !c.Available);
            ClubIdentity identity = IdentityOf(clubId);
            r.Style = identity.Style;
            r.Formation = identity.Formation;
            r.SetPieces = identity.SetPieces;
            BuildAdvice(r);
            return r;
        }

        private void BuildAdvice(RivalReport r)
        {
            AnalysisConfig ac = _cfg.Career.Analysis;
            void Add(string key, params string[] args) => r.Advice.Add(new Insight { Key = "rival.advice." + key, Args = args });

            if (r.Style != BalancedStyle && r.Style.Length > 0)
            {
                Add("style_" + r.Style.Replace(" ", string.Empty).ToLowerInvariant());
            }

            if (r.Formation.Length > 0)
            {
                Add("formation_" + r.Formation.Replace("-", string.Empty));
            }

            if (r.SetPieces)
            {
                Add("set_pieces");
            }

            if (r.WeakestLine.Length > 0 && r.StrongestLineValue - r.WeakestLineValue >= ac.WeakLineGap)
            {
                Add("weak_" + r.WeakestLine.Substring("line.".Length));
            }

            if (r.StrongestLine == "line.attack" && r.GoalsForAverage >= ac.DangerousGoalsFor)
            {
                Add("respect_attack", r.TopScorer?.Name ?? string.Empty);
            }
            else if (r.TopScorer != null && r.TopScorer.Goals >= ac.ScorerGoals)
            {
                Add("mark_scorer", r.TopScorer.Name, r.TopScorer.Goals.ToString(CultureInfo.InvariantCulture));
            }

            if (r.GoalsAgainstAverage >= ac.LeakyGoalsAgainst)
            {
                Add("leaks");
            }

            int wins = r.Form.Count(c => c == 'G'), losses = r.Form.Count(c => c == 'P');
            if (r.Form.Length >= ac.MinFormGames && wins >= ac.GoodFormWins)
            {
                Add("in_form");
            }
            else if (r.Form.Length >= ac.MinFormGames && losses >= ac.BadFormLosses)
            {
                Add("out_of_form");
            }

            if (r.Unavailable >= ac.DepletedCount)
            {
                Add("depleted", r.Unavailable.ToString(CultureInfo.InvariantCulture));
            }
        }
    }
}
