using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Prensa y rumores: cada lunes los medios comentan al club en el buzón (rachas, el lugar en la tabla, rumores de fichajes sobre las figuras y sobre los objetivos de la lista de
    // ojeo, filtraciones de jugadores descontentos). Los titulares mueven un poco la popularidad y la moral. Para no repetirse, "press" en OperationsState.Blobs guarda la semana
    // en que salió cada titular ("clave|semana;…").
    public sealed partial class CareerSession
    {
        private const string PressKey = "press";

        private PressConfig PressCfg => _cfg.Career.Press;

        private int WeekNumber => (int)(Data.Today - new DateTime(2000, 1, 1)).TotalDays / 7;

        /// <summary>Si el titular no salió en las últimas semanas y lo anota como publicado ahora.</summary>
        private bool PressFresh(string key)
        {
            var map = new Dictionary<string, int>();
            foreach (string[] f in Records(PressKey, 2))
            {
                map[f[0]] = int.Parse(f[1], Inv);
            }

            int week = WeekNumber;
            if (map.TryGetValue(key, out int last) && week - last < PressCfg.CooldownWeeks)
            {
                return false;
            }

            map[key] = week;
            foreach (string old in map.Where(kv => week - kv.Value > PressCfg.CooldownWeeks * 4).Select(kv => kv.Key).ToList())
            {
                map.Remove(old);
            }

            Data.Ops.Blobs[PressKey] = string.Join(";", map.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "|" + kv.Value.ToString(Inv)));
            return true;
        }

        private void Pop(float delta) => Data.Manager.Popularity = Math.Max(0f, Math.Min(100f, Data.Manager.Popularity + delta));

        /// <summary>Cada lunes: hasta <see cref="PressConfig.MaxPerWeek"/> titulares sobre el club.</summary>
        private void PressWeek()
        {
            PressConfig pc = PressCfg;
            int posted = 0;
            bool Room() => posted < pc.MaxPerWeek;
            TeamSeasonSummary t = SeasonSummary();

            if (Room() && t.WinStreak >= pc.WinStreak && PressFresh("win" + t.WinStreak))
            {
                _inbox.Post("news.press_streak_win", Num(t.WinStreak));
                Pop(pc.Praise);
                posted++;
            }
            else if (Room() && t.LossStreak >= pc.LossStreak && PressFresh("loss" + t.LossStreak))
            {
                _inbox.Post("news.press_streak_loss", Num(t.LossStreak));
                Pop(-pc.Criticism);
                posted++;
            }
            else if (Room() && t.UnbeatenStreak >= pc.UnbeatenStreak && t.WinStreak < pc.WinStreak && PressFresh("unbeaten" + t.UnbeatenStreak))
            {
                _inbox.Post("news.press_unbeaten", Num(t.UnbeatenStreak));
                Pop(pc.Praise * pc.UnbeatenPraiseShare);
                posted++;
            }

            if (Room() && t.Played >= pc.MinMatches)
            {
                var snap = BoardSnapshot();
                if (snap.Position == 1 && PressFresh("leader"))
                {
                    _inbox.Post("news.press_leader", Data.Club(Data.UserClubId).Name);
                    Pop(pc.Praise);
                    posted++;
                }
                else if (snap.Position > 0 && snap.Position > snap.Clubs - pc.RelegationPlaces && PressFresh("crisis"))
                {
                    _inbox.Post("news.press_crisis", Data.Club(Data.UserClubId).Name);
                    Pop(-pc.Criticism);
                    posted++;
                }
            }

            // Un jugador figura, descontento y sin minutos, habla con la prensa.
            if (Room())
            {
                Player leaker = FullRoster(Data.UserClubId).Where(p => !IsInReserve(p.Id)).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id)
                    .Take(pc.StarCount).FirstOrDefault(p => Data.Conditions[p.Id].Morale < pc.LeakMorale && PressFresh("leak" + p.Id));
                if (leaker != null)
                {
                    _inbox.Post("news.press_leak", FullName(leaker));
                    Pop(-pc.Criticism * pc.LeakCriticismShare);
                    Moral(leaker.Id, pc.LeakMoraleHit);
                    posted++;
                }
            }

            // Se dice que un club quiere a una de tus figuras.
            if (Room() && _dayRng.NextDouble() < pc.RumorChance)
            {
                List<Player> stars = FullRoster(Data.UserClubId).Where(p => !IsInReserve(p.Id) && p.AgeOn(Data.Today) <= pc.RumorMaxAge)
                    .OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).Take(pc.StarCount).ToList();
                List<Club> suitors = Data.Clubs.Where(c => c.Id != Data.UserClubId).OrderBy(c => c.Id).ToList();
                if (stars.Count > 0 && suitors.Count > 0)
                {
                    Player star = stars[_dayRng.NextInt(0, stars.Count)];
                    Club suitor = suitors[_dayRng.NextInt(0, suitors.Count)];
                    if (PressFresh("rumor" + star.Id))
                    {
                        _inbox.Post("news.press_rumor_in", FullName(star), suitor.Name);
                        Moral(star.Id, pc.RumorMorale); // halagado (o inquieto): la prensa lo mueve
                        posted++;
                    }
                }
            }

            // Te vinculan con uno de tus objetivos de fichaje.
            if (Room() && _dayRng.NextDouble() < pc.RumorChance)
            {
                ShortlistEntry target = Shortlist.FirstOrDefault(e => e.Priority == 1 && PressFresh("link" + e.PlayerId));
                if (target != null && Data.Players.TryGetValue(target.PlayerId, out Player linked))
                {
                    if (linked.ClubId.HasValue)
                    {
                        _inbox.Post("news.press_link", FullName(linked), Data.Club(linked.ClubId.Value).Name);
                    }
                    else
                    {
                        _inbox.Post("news.press_link_free", FullName(linked));
                    }

                    posted++;
                }
            }
        }

        internal void TestPressWeek() => PressWeek();
    }
}
