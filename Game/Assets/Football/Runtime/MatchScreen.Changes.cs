using System.Collections.Generic;
using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Los cambios durante el partido: se anotan cuando el motor los hace y, con el juego detenido y después del festejo o la repetición, se muestra la escena de la banda con su placa.
    /// Los de los dos equipos en el mismo parón van uno detrás del otro. Un toque la saltea; el reloj no corre.
    /// </summary>
    public sealed partial class MatchScreen
    {
        private static readonly Color ChangePlate = new Color(0.3f, 0.75f, 1f);

        private readonly List<ChangePair>[] _pendingChanges = { new List<ChangePair>(ChangeCard.MaxRows), new List<ChangePair>(ChangeCard.MaxRows) };
        private readonly int[] _changesSeen = new int[2];
        private readonly bool[] _atBreak = new bool[2];
        private ChangeCard _changeCard;

        /// <summary>Partido nuevo o retomado: los cambios que ya se hicieron no se muestran.</summary>
        private void ResetChanges()
        {
            for (int team = 0; team < _pendingChanges.Length; team++)
            {
                _pendingChanges[team].Clear();
                _changesSeen[team] = _engine.Teams[team].Departed.Count;
            }
        }

        /// <summary>El motor hizo un cambio: nombres y radar al día, y la escena queda pendiente (o, si no se va a ver, la placa).</summary>
        private void NoteChange(MatchEvent e)
        {
            _nameTags.Setup(_engine);
            _radar.Setup(_engine, _engine.PlayersPerTeam == RadarTeamSize);
            TeamState team = _engine.Teams[e.Team];
            if (_changesSeen[e.Team] >= team.Departed.Count)
            {
                return;
            }

            MatchPlayer left = team.Departed[_changesSeen[e.Team]++], entered = _engine.Players[left.Index];
            var pair = new ChangePair { Index = left.Index, Out = left.Name, OutNumber = left.Number, In = entered.Name, InNumber = entered.Number };
            if (_benchmark || IsPractice || !_view.HoldsEnding || _engine.IsFinished || _engine.ShootoutActive)
            {
                _view.Replace(pair);
                _plate.Show(Locale.Get("mx.sub_plate"), ChangePlate, string.Format(Locale.Get("mx.sub_detail"), MinuteLabel(e), pair.In.ToUpperInvariant(), pair.Out.ToUpperInvariant()),
                    e.Team == 0 ? _homeKit.Shirt : _awayKit.Shirt);
                return;
            }

            _atBreak[e.Team] = _engine.InHalfTimeBreak;
            _pendingChanges[e.Team].Add(pair);
        }

        /// <summary>Si hay cambios sin mostrar y el momento se presta, empieza la escena (primero los del equipo de la persona).</summary>
        /// <returns>Verdadero si empezó.</returns>
        private bool BeginChange()
        {
            int team = _pendingChanges[0].Count > 0 ? 0 : _pendingChanges[1].Count > 0 ? 1 : -1;
            if (team < 0 || _replaying || _celebrationTimer > 0f)
            {
                return false;
            }

            List<ChangePair> changes = _pendingChanges[team];
            _view.SetAim(false, 0f, 0f, 0f, 0f, 0f);
            _view.BeginChange(team, changes, team == 1, _atBreak[team]);
            _changeCard.Set(team == 0 ? _homeTeam : _awayTeam, team == 0 ? _homeKit : _awayKit, changes);
            changes.Clear();
            ClearForClosing("ending.skip", ViewTuning.Current.Change.HintSeconds);
            return true;
        }

        /// <summary>Un cuadro de la escena: termina sola, o antes con un toque.</summary>
        private void PlayChange(float deltaTime, MatchInput input)
        {
            ChangeTuning t = ViewTuning.Current.Change;
            if (_view.ChangeDone || _view.ChangeTime > t.TapGrace && (TappedThisFrame() || input.Pass || input.Shoot)) // el último toque de la jugada no se la come
            {
                _view.EndChange();
                _changeCard.Hide();
                _hint.text = string.Empty;
                _hintTimer = 0f;
                _playerHud.SetVisible(!Automatic);
                ApplyControlsVisibility();
                _audio.CrowdApplause = 0f;
            }
            else
            {
                _changeCard.Update(deltaTime);
                UpdateHint(deltaTime, input);
                _audio.CrowdApplause = _view.ChangeAtHome ? t.ApplauseLevel : 0f;
            }

            _audio.UpdateCrowd(IntroCrowdCloseness, deltaTime);
            _view.Render(_previous, _current, 1f, -1, -1, deltaTime);
        }
    }
}
