using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Cómo viene un objetivo de la directiva a mitad de temporada.</summary>
    public enum ObjectiveStatus
    {
        /// <summary>Ya está cumplido hoy.</summary>
        Met,
        /// <summary>Cerca de cumplirse.</summary>
        Close,
        /// <summary>En riesgo.</summary>
        AtRisk
    }

    /// <summary>Un objetivo con su avance de mitad de temporada.</summary>
    public sealed class ObjectiveCheck
    {
        /// <summary>Objetivo.</summary>
        public BoardObjective Objective;
        /// <summary>Avance 0..1.</summary>
        public float Progress;
        /// <summary>Estado.</summary>
        public ObjectiveStatus Status;
    }

    // Revisión de mitad de temporada: la directiva compara cómo viene cada objetivo (los que ya cobraban premio al cierre) y avisa a tiempo; si peligra un objetivo crítico,
    // la popularidad baja un poco. Se hace una sola vez por temporada ("checkpoint" en OperationsState.Blobs guarda la temporada ya revisada).
    public sealed partial class CareerSession
    {
        private const string CheckpointKey = "checkpoint";

        private CheckpointConfig CheckCfg => _cfg.Career.Checkpoint;

        /// <summary>Cómo viene cada objetivo de la temporada hoy.</summary>
        public List<ObjectiveCheck> ObjectiveChecks()
        {
            BoardSnapshot snap = BoardSnapshot();
            var list = new List<ObjectiveCheck>();
            foreach (BoardObjective o in Objectives())
            {
                float progress = BoardExpectations.Progress(o, snap);
                list.Add(new ObjectiveCheck
                {
                    Objective = o, Progress = progress,
                    Status = progress >= 1f ? ObjectiveStatus.Met : progress >= CheckCfg.CloseShare ? ObjectiveStatus.Close : ObjectiveStatus.AtRisk
                });
            }

            return list;
        }

        /// <summary>El primer día del mes de la revisión, una vez por temporada: la directiva avisa cómo vienen los objetivos.</summary>
        private void MidSeasonCheckpoint()
        {
            CheckpointConfig cc = CheckCfg;
            if (!HasClub || Data.Today.Month != cc.Month || Data.Today.Day != cc.Day)
            {
                return;
            }

            string stamp = Data.Season.ToString(CultureInfo.InvariantCulture);
            if (Data.Ops.Blobs.TryGetValue(CheckpointKey, out string last) && last == stamp)
            {
                return;
            }

            Data.Ops.Blobs[CheckpointKey] = stamp;
            List<ObjectiveCheck> checks = ObjectiveChecks();
            int met = checks.Count(c => c.Status == ObjectiveStatus.Met), risk = checks.Count(c => c.Status == ObjectiveStatus.AtRisk);
            _inbox.Post("news.board_checkpoint", Num(met), Num(checks.Count), Num(risk));
            foreach (ObjectiveCheck c in checks.Where(c => c.Status == ObjectiveStatus.AtRisk && c.Objective.Priority <= ObjectivePriority.High))
            {
                _inbox.Post("news.board_checkpoint_risk", "objective." + (int)c.Objective.Category, Num((int)Math.Round(c.Progress * 100f)));
                if (c.Objective.Priority == ObjectivePriority.Critical)
                {
                    Data.Manager.Popularity = Math.Max(0f, Data.Manager.Popularity - cc.CriticalPenalty);
                }
            }
        }

        internal void TestMidSeasonCheckpoint() => MidSeasonCheckpoint();
    }
}
