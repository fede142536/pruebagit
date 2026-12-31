using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Competitions;

namespace Football.Game
{
    /// <summary>Resultado de la ida en el orden del marcador de la vuelta (primero el local de hoy).</summary>
    internal readonly struct TieScore
    {
        private readonly int _home, _away;
        internal readonly bool Visible;

        private TieScore(int home, int away)
        {
            _home = home;
            _away = away;
            Visible = true;
        }

        internal static TieScore For(CareerSession session)
        {
            if (session == null || !session.PendingIsContinental || !session.PendingKnockout) return default;
            ContinentalCup cup = session.UserCup();
            if (cup == null) return default;
            int mine = cup.TeamOfClub(session.Data.UserClubId);
            ContinentalMatch today = cup.Matches.Find(m => !m.Played && m.Date.Date == session.Data.Today.Date &&
                (m.Home == mine || m.Away == mine));
            return From(cup.Matches, today);
        }

        internal static TieScore From(List<ContinentalMatch> matches, ContinentalMatch today)
        {
            if (today == null || today.Leg != 2 || today.Stage == ContinentalStage.Final || today.Stage == ContinentalStage.Group)
                return default;
            ContinentalMatch first = matches.Find(m => m.Played && m.Stage == today.Stage && m.Tie == today.Tie &&
                m.Leg == 1 && m.Home == today.Away && m.Away == today.Home);
            return first == null ? default : new TieScore(first.AwayGoals, first.HomeGoals);
        }

        // El informe muestra primero al usuario, incluso cuando juega de visitante.
        internal string Format(int home, int away, bool flip = false)
        {
            int a = _home + home, b = _away + away;
            return string.Format(Locale.Get("dt.aggregate"), flip ? b : a, flip ? a : b);
        }
    }
}
