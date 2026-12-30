using System;
using System.Collections.Generic;

namespace Football.Core.Management
{
    /// <summary>Tema de una noticia del buzón: sirve para filtrar la lista y para elegir qué avisos se quieren recibir.</summary>
    public enum NewsCategory
    {
        /// <summary>Plantel: lesiones, sanciones, ánimos, retiros, cantera y reserva.</summary>
        Squad,
        /// <summary>Fichajes: traspasos, cesiones, ofertas, libres e informes de ojeadores.</summary>
        Transfers,
        /// <summary>Contratos: renovaciones y vencimientos.</summary>
        Contracts,
        /// <summary>Directiva y socios: balances, pedidos de la hinchada y sponsors.</summary>
        Board,
        /// <summary>Club: obras, estadio e instalaciones.</summary>
        Club,
        /// <summary>Competiciones: resultados, campeones, ascensos, descensos, copas y récords.</summary>
        Competition
    }

    /// <summary>Qué tema tiene cada clave de noticia (<c>news.*</c>) y cuáles avisos no se pueden apagar.</summary>
    public static class NewsCategories
    {
        /// <summary>Cantidad de temas.</summary>
        public static readonly int Count = Enum.GetValues(typeof(NewsCategory)).Length;

        private static readonly Dictionary<string, NewsCategory> ByKey = Build();

        // Avisos que siempre llegan, aunque se apague su tema: sin ellos la carrera pierde partes importantes.
        private static readonly HashSet<string> Mandatory = new HashSet<string> { "news.manager_sacked", "news.season_end", "news.job_offers", "news.job_offer", "news.dt_resigned", "news.debt_warning", "news.debt_ban", "news.debt_points", "news.debt_sale", "news.debt_sacked" };

        // Lo que pasa en otros clubes, los datos de color y lo que el usuario acaba de acordar en pantalla: están en el buzón, pero no se anuncian ni cuentan como sin leer.
        private static readonly HashSet<string> Minor = new HashSet<string>
        {
            "news.record", "news.ai_deal", "news.ai_sacked", "news.dt_vacant", "news.dt_hired", "news.press_link", "news.press_link_free", "news.press_rumor_in", "news.agent_paid", "news.training_gain", "news.retired",
            "news.relegated", "news.relegated_annual", "news.league_champion", "news.promoted", "news.qualified", "news.champion", "news.cup_champion", "news.libertadores", "news.sudamericana",
            "news.reserve_champion", "news.reserve_place", "news.cont_champion", "news.cont_runner_up", "news.world_champion", "news.deal_agreed_in", "news.deal_agreed_out"
        };

        private static Dictionary<string, NewsCategory> Build()
        {
            var map = new Dictionary<string, NewsCategory>();
            void Put(NewsCategory c, params string[] keys)
            {
                foreach (string k in keys)
                {
                    map["news." + k] = c;
                }
            }

            Put(NewsCategory.Squad, "pre_start", "pre_mid", "pre_work", "pre_back", "pre_back_short", "pre_end", "injury", "callup", "callup_back", "callup_injury", "relapse", "feud", "mentor_shift", "training_injury", "training_out", "training_gain", "training_week", "suspension", "one_yellow_away", "promise_broken", "player_upset_stays", "retired", "retired_to_staff", "youth_intake", "reserve_ageout", "reserve_asks", "recruit_report", "recruit_lost", "recruit_rival", "recruiter_improved", "staff_course", "leave_transfer", "leave_request", "leave_refused", "leave_gone", "reserve_released", "emergency_signing", "last_season");
            Put(NewsCategory.Transfers, "offer_abroad", "sell_on_in", "sell_on_out", "instalment_paid", "instalment_in", "budget_renewed", "agent_paid", "precontract_joined", "precontract_failed", "deadline_day", "transfer_in", "transfer_out", "scout_report", "ai_deal", "target_sold", "target_free", "target_expiring", "target_price", "offer_received", "offer_fell_quota", "offer_fell_budget", "deal_agreed_in", "deal_agreed_out", "deal_failed", "loan_offer", "loan_offer_obligation", "loan_out", "loan_in", "loan_bought", "loan_returned", "free_agent_signed");
            Put(NewsCategory.Contracts, "renewal_counter", "renewal_refused", "contract_renewed", "contract_expired", "player_released", "contracts_expiring");
            Put(NewsCategory.Board, "press_streak_win", "press_streak_loss", "press_unbeaten", "press_leader", "press_crisis", "press_leak", "press_rumor_in", "press_link", "press_link_free", "debt_warning", "debt_wages", "debt_ban", "debt_points", "debt_sale", "debt_sacked", "debt_cleared", "board_checkpoint", "board_checkpoint_risk", "board_review", "board_reward", "board_warning", "job_offers", "job_offer", "job_offer_gone", "job_refused", "job_accepted", "job_accepted_free", "dt_resigned", "dt_renewed", "dt_renewal", "dt_spared", "dt_contract_over", "dt_failed_0", "dt_failed_5", "dt_failed_6", "dt_not_renewed_0", "dt_not_renewed_5", "dt_not_renewed_6", "dt_demand_0", "dt_demand_5", "dt_demand_6", "dt_severance", "manager_sacked", "supporters_request", "supporters_thanks", "supporters_ignored", "supporters_repudiation", "supporters_demand_exit",
                "invest_board", "invest_fans", "invest_ultimatum", "invest_thanks", "sponsor_completed", "sponsor_expired", "sponsor_rescinded");
            Put(NewsCategory.Club, "facility_upgraded", "stadium_work_done", "stands_built", "stadium_painted", "stadium_faded", "pitch_worn", "pitch_fresh", "project_stage", "project_done", "project_waiting");
            Put(NewsCategory.Competition, "debt_points_other", "pre_offer", "pre_friendly", "pre_cup_result", "pre_final", "pre_third", "pre_champion", "pre_second", "pre_cup_end", "ai_sacked", "dt_vacant", "dt_hired", "derby_won", "derby_lost", "derby_drawn", "derby_week", "trip_long", "trip_altitude", "reserve_champion", "reserve_title", "reserve_place", "result", "record", "relegated", "user_relegated", "relegated_annual", "user_relegated_annual", "league_champion", "user_league_champion", "qualified", "season_end", "champion", "cup_champion", "user_champion", "competition_champion", "promoted", "user_promoted",
                "playoff_qualified", "playoff_missed", "libertadores", "user_libertadores", "sudamericana", "user_sudamericana", "cont_draw", "cont_out", "cont.group", "cont.roundof16", "cont.quarter", "cont.semi", "cont.final", "cont_advance.roundof16", "cont_advance.quarter", "cont_advance.semi", "cont_advance.final", "cont_champion", "user_cont_champion", "cont_runner_up", "world_champion");
            return map;
        }

        /// <summary>Tema de una clave de noticia.</summary>
        /// <param name="key">Clave (<c>news.injury</c>…).</param>
        /// <param name="category">Tema, si la clave se conoce.</param>
        public static bool TryOf(string key, out NewsCategory category) => ByKey.TryGetValue(key ?? string.Empty, out category);

        /// <summary>Tema de una clave de noticia (las que no se conocen cuentan como competición).</summary>
        /// <param name="key">Clave.</param>
        public static NewsCategory Of(string key) => TryOf(key, out NewsCategory c) ? c : NewsCategory.Competition;

        /// <summary>La noticia es menor: de otros clubes, de color o de algo que el usuario acaba de hacer.</summary>
        /// <param name="key">Clave.</param>
        public static bool IsMinor(string key) => Minor.Contains(key ?? string.Empty);

        /// <summary>La noticia llega siempre, aunque se haya apagado su tema.</summary>
        /// <param name="key">Clave.</param>
        public static bool IsMandatory(string key) => Mandatory.Contains(key ?? string.Empty);
    }
}
