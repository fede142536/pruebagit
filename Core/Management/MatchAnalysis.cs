using Football.Core.Common;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Management
{
    /// <summary>Umbrales del análisis posterior al partido (viven en <c>career.json</c>).</summary>
    [Serializable]
    public sealed class AnalysisConfig
    {
        /// <summary>Diferencia de goles esperados (a favor menos en contra) desde la que se habla de mala o buena suerte.</summary>
        public float LuckXgGap = 0.8f;
        /// <summary>Posesión desde la que se considera que dominó el balón.</summary>
        public float DominantPossession = 0.58f;
        /// <summary>Posesión hasta la que se considera que cedió el balón.</summary>
        public float LowPossession = 0.42f;
        /// <summary>Remates mínimos para juzgar la definición.</summary>
        public int MinShotsForFinishing = 8;
        /// <summary>Goles sobre goles esperados por debajo del cual se desperdició.</summary>
        public float WastefulRatio = 0.6f;
        /// <summary>Goles sobre goles esperados desde el cual fue letal.</summary>
        public float ClinicalRatio = 1.5f;
        /// <summary>Precisión de pases por debajo de la cual se pasó mal.</summary>
        public float LoosePassing = 0.78f;
        /// <summary>Faltas desde las que se habla de indisciplina.</summary>
        public int FoulLimit = 16;
        /// <summary>Resistencia con la que un jugador terminó agotado.</summary>
        public float TiredStamina = 0.25f;
        /// <summary>Goles esperados en contra por debajo de los cuales la defensa estuvo sólida.</summary>
        public float SolidDefenceXg = 0.7f;
        /// <summary>Goles esperados en contra desde los cuales el equipo fue superado.</summary>
        public float OverrunXg = 2f;
        /// <summary>Cuántos comentarios se muestran como máximo.</summary>
        public int MaxInsights = 6;
        /// <summary>Pases mínimos para juzgar la precisión.</summary>
        public int MinPassesForAccuracy = 20;
        /// <summary>Nota por debajo de la cual el peor jugador del partido se menciona.</summary>
        public float PoorRating = 5.5f;
        /// <summary>Jugadores agotados desde los que se avisa del desgaste.</summary>
        public int TiredCount = 3;
        /// <summary>Últimos partidos que cuentan para la forma del rival.</summary>
        public int FormGames = 5;
        /// <summary>Partidos mínimos de forma para opinar de ella.</summary>
        public int MinFormGames = 4;
        /// <summary>Victorias de esos partidos desde las que el rival llega en racha.</summary>
        public int GoodFormWins = 4;
        /// <summary>Derrotas desde las que el rival llega mal.</summary>
        public int BadFormLosses = 3;
        /// <summary>Diferencia entre su mejor y su peor línea desde la que se señala el punto débil.</summary>
        public float WeakLineGap = 3f;
        /// <summary>Goles por partido desde los que el rival es temible.</summary>
        public float DangerousGoalsFor = 1.8f;
        /// <summary>Goles recibidos por partido desde los que el rival es frágil.</summary>
        public float LeakyGoalsAgainst = 1.8f;
        /// <summary>Goles de su goleador desde los que conviene marcarlo.</summary>
        public int ScorerGoals = 4;
        /// <summary>Bajas desde las que se avisa de que llega diezmado.</summary>
        public int DepletedCount = 3;
    }

    /// <summary>Un comentario del análisis (clave de texto y datos).</summary>
    public sealed class Insight
    {
        /// <summary>Clave de texto (<c>analysis.*</c>).</summary>
        public string Key = string.Empty;
        /// <summary>Datos que se insertan en el texto.</summary>
        public string[] Args = Array.Empty<string>();
        /// <summary>Importancia (mayor primero).</summary>
        public int Priority;
    }

    /// <summary>Análisis del último partido del usuario: números, comentarios y mapa de calor.</summary>
    public sealed class MatchAnalysis
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Rival.</summary>
        public string Opponent = string.Empty;
        /// <summary>Goles a favor y en contra.</summary>
        public int GoalsFor, GoalsAgainst;
        /// <summary>Goles esperados a favor y en contra.</summary>
        public float XgFor, XgAgainst;
        /// <summary>Posesión (0–1).</summary>
        public float Possession;
        /// <summary>Remates a favor, al arco y en contra.</summary>
        public int Shots, ShotsOnTarget, ShotsAgainst;
        /// <summary>Precisión de pases (0–1).</summary>
        public float PassAccuracy;
        /// <summary>Faltas cometidas.</summary>
        public int Fouls;
        /// <summary>Comentarios, del más importante al menos.</summary>
        public readonly List<Insight> Insights = new List<Insight>();
        /// <summary>Mapa de calor del equipo (<see cref="TeamReport.Heat"/>), o null si el partido se simuló rápido.</summary>
        public int[] Heat;

        /// <summary>Texto para guardar el análisis dentro de la partida.</summary>
        public string Encode()
        {
            string insights = string.Join("~", Insights.Select(i => i.Key + "^" + i.Priority.ToString(Inv) + "^" + string.Join("^", i.Args.Select(Clean))));
            return string.Join("|", Clean(Opponent), GoalsFor.ToString(Inv), GoalsAgainst.ToString(Inv), XgFor.ToString("R", Inv), XgAgainst.ToString("R", Inv),
                Possession.ToString("R", Inv), Shots.ToString(Inv), ShotsOnTarget.ToString(Inv), ShotsAgainst.ToString(Inv), PassAccuracy.ToString("R", Inv),
                Fouls.ToString(Inv), Heat == null ? string.Empty : string.Join(",", Heat), insights);
        }

        private static string Clean(string s) => (s ?? string.Empty).Replace('|', ' ').Replace('~', ' ').Replace('^', ' ');

        /// <summary>Análisis guardado (null si el texto está vacío o dañado).</summary>
        /// <param name="text">Texto de <see cref="Encode"/>.</param>
        public static MatchAnalysis Decode(string text)
        {
            string[] f = (text ?? string.Empty).Split('|');
            if (f.Length < 13)
            {
                return null;
            }

            try
            {
                var a = new MatchAnalysis
                {
                    Opponent = f[0], GoalsFor = int.Parse(f[1], Inv), GoalsAgainst = int.Parse(f[2], Inv), XgFor = float.Parse(f[3], Inv), XgAgainst = float.Parse(f[4], Inv),
                    Possession = float.Parse(f[5], Inv), Shots = int.Parse(f[6], Inv), ShotsOnTarget = int.Parse(f[7], Inv), ShotsAgainst = int.Parse(f[8], Inv),
                    PassAccuracy = float.Parse(f[9], Inv), Fouls = int.Parse(f[10], Inv)
                };
                if (f[11].Length > 0)
                {
                    a.Heat = f[11].Split(',').Select(x => int.Parse(x, Inv)).ToArray();
                }

                foreach (string item in f[12].Split(new[] { '~' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] p = item.Split('^');
                    a.Insights.Add(new Insight { Key = p[0], Priority = int.Parse(p[1], Inv), Args = p.Skip(2).ToArray() });
                }

                return a;
            }
            catch (Exception e) when (e is FormatException || e is OverflowException || e is IndexOutOfRangeException || e is ArgumentException)
            {
                return null;
            }
        }
    }

    /// <summary>Genera el análisis de un partido a partir de su informe, con reglas simples y legibles.</summary>
    public static class MatchAnalyzer
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static string N1(float v) => v.ToString("0.0", NumberText.Format);

        private static string Pct(float v) => Math.Round(v * 100f).ToString(Inv);

        /// <summary>Analiza el partido desde el lado del usuario.</summary>
        /// <param name="report">Informe del partido.</param>
        /// <param name="side">Lado del usuario (0 local, 1 visitante).</param>
        /// <param name="opponent">Nombre del rival.</param>
        /// <param name="c">Umbrales.</param>
        public static MatchAnalysis Analyze(MatchReport report, int side, string opponent, AnalysisConfig c)
        {
            TeamReport mine = report.Teams[side], theirs = report.Teams[1 - side];
            var a = new MatchAnalysis
            {
                Opponent = opponent, GoalsFor = mine.Goals, GoalsAgainst = theirs.Goals, XgFor = mine.Stats.Xg, XgAgainst = theirs.Stats.Xg, Possession = mine.Possession,
                Shots = mine.Stats.Shots, ShotsOnTarget = mine.Stats.ShotsOnTarget, ShotsAgainst = theirs.Stats.Shots, Fouls = mine.Stats.Fouls, Heat = mine.Heat
            };
            int passes = mine.Players.Sum(p => p.Stats.Passes), completed = mine.Players.Sum(p => p.Stats.PassesCompleted);
            a.PassAccuracy = passes > 0 ? (float)completed / passes : 0f;
            int result = a.GoalsFor.CompareTo(a.GoalsAgainst);
            float gap = a.XgFor - a.XgAgainst;
            var list = a.Insights;
            void Add(string key, int priority, params string[] args) => list.Add(new Insight { Key = key, Priority = priority, Args = args });

            if (result <= 0 && gap >= c.LuckXgGap)
            {
                Add("analysis.unlucky", 90, N1(a.XgFor), N1(a.XgAgainst));
            }
            else if (result >= 0 && gap <= -c.LuckXgGap)
            {
                Add("analysis.lucky", 90, N1(a.XgFor), N1(a.XgAgainst));
            }

            if (a.Possession >= c.DominantPossession && a.XgFor < a.XgAgainst + c.LuckXgGap * 0.5f && a.Shots <= a.ShotsAgainst)
            {
                Add("analysis.sterile", 80, Pct(a.Possession));
            }
            else if (a.Possession <= c.LowPossession && result > 0)
            {
                Add("analysis.counter", 70, Pct(a.Possession));
            }

            if (a.Shots >= c.MinShotsForFinishing && a.XgFor > 0.1f)
            {
                float ratio = a.GoalsFor / a.XgFor;
                if (ratio <= c.WastefulRatio)
                {
                    Add("analysis.wasteful", 85, Num(a.Shots), Num(a.GoalsFor), N1(a.XgFor));
                }
                else if (ratio >= c.ClinicalRatio)
                {
                    Add("analysis.clinical", 60, Num(a.Shots), Num(a.GoalsFor), N1(a.XgFor));
                }
            }

            if (passes >= c.MinPassesForAccuracy && a.PassAccuracy < c.LoosePassing)
            {
                Add("analysis.loose_passing", 65, Pct(a.PassAccuracy));
            }

            if (a.XgAgainst <= c.SolidDefenceXg && a.GoalsAgainst == 0)
            {
                Add("analysis.solid_defence", 55, N1(a.XgAgainst));
            }
            else if (a.XgAgainst >= c.OverrunXg)
            {
                Add("analysis.overrun", 75, N1(a.XgAgainst), Num(a.ShotsAgainst));
            }

            if (a.Fouls >= c.FoulLimit)
            {
                Add("analysis.discipline", 50, Num(a.Fouls), Num(mine.Stats.Yellows + mine.Stats.Reds));
            }

            List<PlayerReport> rated = mine.Players.Where(p => p.Rating > 0f).ToList();
            if (rated.Count > 0)
            {
                PlayerReport best = rated.OrderByDescending(p => p.Rating).ThenBy(p => p.PlayerId).First();
                PlayerReport worst = rated.OrderBy(p => p.Rating).ThenBy(p => p.PlayerId).First();
                Add("analysis.best", 45, best.Name, N1(best.Rating));
                if (worst.PlayerId != best.PlayerId && worst.Rating < c.PoorRating)
                {
                    Add("analysis.worst", 52, worst.Name, N1(worst.Rating));
                }
            }

            int tired = mine.Players.Count(p => p.Started && p.Minutes >= 60f && p.StaminaLeft <= c.TiredStamina);
            if (tired >= c.TiredCount)
            {
                Add("analysis.tired", 58, Num(tired));
            }

            list.Sort((x, y) => y.Priority.CompareTo(x.Priority));
            if (list.Count > c.MaxInsights)
            {
                list.RemoveRange(c.MaxInsights, list.Count - c.MaxInsights);
            }

            return a;
        }

        private static string Num(int v) => v.ToString(Inv);
    }
}
