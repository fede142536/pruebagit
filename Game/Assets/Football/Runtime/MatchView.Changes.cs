using System.Collections.Generic;
using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Los cambios en la cancha: el que entra tiene su propia figura (cara, dorsal y apellido) y se ve la escena de la banda, con el cartel del cuarto árbitro, el que sale aplaudiendo, el choque de
    /// manos y el que entra corriendo. El guion es de <see cref="ChangeScript"/>. Es solo visual: el partido está detenido y el reloj no corre.
    /// </summary>
    public sealed partial class MatchView
    {
        private const int FirstNewcomer = 22, NewcomerLooks = 9973, HashStep = 31, ApplaudKinds = 3;
        private const float ChangeActRate = 7f;

        private readonly List<PlayerModel> _leaving = new List<PlayerModel>(ChangeCard.MaxRows);
        private readonly List<ChangePair> _changes = new List<ChangePair>(ChangeCard.MaxRows);
        private Mesh[][] _bodyMeshes;
        private ChangeBoard _changeBoard;
        private ChangeScript _change;
        private ChangeShot _changeShot;
        private bool _changing, _changeCut, _ballShown;
        private float _changeTime, _changeInto;
        private int _changeTeam;

        private static ChangeTuning ChangeLook => ViewTuning.Current.Change;

        /// <summary>Se está viendo un cambio.</summary>
        public bool ChangeRunning => _changing;

        /// <summary>Ya pasó todo.</summary>
        public bool ChangeDone => _changing && _changeTime >= _change.Seconds;

        /// <summary>Segundos que lleva.</summary>
        public float ChangeTime => _changeTime;

        /// <summary>El que cambia es el dueño de casa: la gente aplaude al que sale.</summary>
        public bool ChangeAtHome => _changing && _changeTeam == (_hostIsSecondTeam ? 1 : 0);

        /// <summary>Pone en la cancha la figura del que entró, sin mostrar el cambio.</summary>
        /// <param name="pair">El cambio.</param>
        public void Replace(in ChangePair pair)
        {
            Discard(SwapFigure(pair));
            PlayerNames.Publish();
        }

        /// <summary>Empieza la escena de los cambios de un equipo.</summary>
        /// <param name="team">Equipo (0 o 1).</param>
        /// <param name="changes">Los cambios, en orden.</param>
        /// <param name="brief">Sin la toma del cartel (los del rival, para no demorar el juego).</param>
        /// <param name="atBreak">Se hicieron en el descanso: solo se ve a los que entran.</param>
        public void BeginChange(int team, List<ChangePair> changes, bool brief, bool atBreak)
        {
            EndCelebration();
            ShowMarks(false);
            _changes.Clear();
            _leaving.Clear();
            for (int i = 0; i < changes.Count; i++)
            {
                _changes.Add(changes[i]);
                _leaving.Add(SwapFigure(changes[i]));
                _leaving[i]?.SetVisible(false);
            }

            PlayerNames.Publish();
            bool official = _officials != null;
            _changeTeam = team;
            _change = new ChangeScript(ChangeLook, changes.Count, official ? -_pitch.HalfWidth : -_pitch.HalfWidth + ChangeLook.WallInset, team == 0 ? -1f : 1f, PlayerScale, official, brief, atBreak);
            _changeBoard = _changeBoard ?? (official ? new ChangeBoard(_root.transform) : null);
            _officials?.Hide();
            _ballShown = _ball.gameObject.activeSelf;
            _ball.gameObject.SetActive(false);
            _ballShadow.gameObject.SetActive(false);
            _changing = true;
            _changeTime = 0f;
            _changeShot = _change.At(0f, out _changeInto);
            _changeCut = true;
            _camReady = false;
        }

        /// <summary>Termina la escena (o la corta): vuelve el juego donde estaba.</summary>
        public void EndChange()
        {
            if (!_changing)
            {
                return;
            }

            _changing = false;
            ShowMarks(true);
            _changeBoard?.Hide();
            _officials?.EndFourth();
            foreach (PlayerModel model in _leaving)
            {
                Discard(model);
            }

            _leaving.Clear();
            foreach (ChangePair pair in _changes)
            {
                PlayerModel model = _players[pair.Index];
                if (model != null)
                {
                    model.ActWeight = 0f;
                    model.ActUpper = false;
                }
            }

            foreach (PlayerModel model in _players)
            {
                model?.Cut();
            }

            _ball.gameObject.SetActive(_ballShown);
            _ballShadow.gameObject.SetActive(_ballShown);
            SnapCamera();
        }

        /// <summary>Cambia la figura de un lugar por la del que entró y devuelve la del que salió, para despedirla o descartarla.</summary>
        private PlayerModel SwapFigure(in ChangePair pair)
        {
            PlayerModel old = _players[pair.Index];
            int hash = pair.InNumber;
            foreach (char c in pair.In)
            {
                hash = (hash * HashStep + c) % NewcomerLooks;
            }

            _goneMeshes[_goneCount = (_goneCount + 1) % _goneMeshes.Length] = _bodyMeshes[pair.Index];
            _goneOwner[_goneCount] = old;
            BuildPlayer(pair.Index, FirstNewcomer + hash, pair.InNumber, pair.In);
            _teamMarks[pair.Index].SetActive(_marksShown);
            return old;
        }

        private readonly Mesh[][] _goneMeshes = new Mesh[ChangeCard.MaxRows + 1][];
        private readonly PlayerModel[] _goneOwner = new PlayerModel[ChangeCard.MaxRows + 1];
        private int _goneCount;

        /// <summary>Destruye una figura que ya no se usa, con sus mallas.</summary>
        private void Discard(PlayerModel model)
        {
            if (model == null)
            {
                return;
            }

            Object.Destroy(model.Root.gameObject);
            int slot = System.Array.IndexOf(_goneOwner, model);
            if (slot < 0 || _goneMeshes[slot] == null)
            {
                return;
            }

            foreach (Mesh mesh in _goneMeshes[slot])
            {
                _meshes.Remove(mesh);
                Object.Destroy(mesh);
            }

            _goneMeshes[slot] = null;
            _goneOwner[slot] = null;
        }

        private void AdvanceChange(float deltaTime)
        {
            if (!_changing)
            {
                return;
            }

            bool first = _changeTime <= 0f;
            _changeTime += deltaTime;
            ChangeShot shot = _change.At(_changeTime, out _changeInto);
            _changeCut = first || shot != _changeShot;
            _changeShot = shot;
        }

        /// <summary>Lugar y gesto del que entra; falso para todos los demás, que no se ven en estas tomas.</summary>
        private bool ChangePose(int i, PlayerModel model, float deltaTime, out float x, out float y, out float heading, out float speed)
        {
            x = y = heading = speed = 0f;
            int pair = -1;
            for (int k = 0; k < _changes.Count; k++)
            {
                pair = _changes[k].Index == i ? k : pair;
            }

            if (pair < 0)
            {
                return false;
            }

            Vector2 at = _change.In(_changeShot, _changeInto, pair, out heading, out speed, out bool shake);
            x = at.x;
            y = at.y;
            float clock = _clock + pair * 0.43f;
            Act(model, shake ? EndingPoses.Handshake(clock, ChangeLook.Apart) : EntrancePoses.Waiting(pair % 2 == 0 ? 0 : 1, clock, 1f), speed > 0f ? 0f : 1f, false, deltaTime);
            return true;
        }

        private void Act(PlayerModel model, in FigurePose act, float weight, bool upper, float deltaTime)
        {
            model.Attention = false;
            model.ActPose = act;
            model.ActUpper = model.ActSteady = upper;
            model.ActWeight = _changeCut ? weight : Mathf.MoveTowards(model.ActWeight, weight, ChangeActRate * deltaTime);
            if (_changeCut)
            {
                model.Cut();
            }
        }

        /// <summary>Los que salen, el cuarto árbitro con el cartel y los técnicos.</summary>
        private void ChangeExtras(float deltaTime)
        {
            for (int k = 0; k < _leaving.Count; k++)
            {
                PlayerModel model = _leaving[k];
                if (model == null)
                {
                    continue;
                }

                bool seen = _change.Out(_changeShot, _changeInto, k, out Vector2 at, out float heading, out float speed, out bool shake);
                model.SetVisible(seen);
                if (!seen)
                {
                    continue;
                }

                float clock = _clock + k * 0.61f;
                Act(model, shake ? EndingPoses.Handshake(clock, ChangeLook.Apart) : EndingPoses.Thanking((k + 1) % ApplaudKinds, clock, 0f), 1f, !shake, deltaTime);
                Vector3 feet = ToUnity(at.x, at.y, 0f);
                UpdateDetail(model, feet);
                model.OnBall = model.Alert = model.Injured = false;
                model.MoveHeading = null;
                model.Pose(feet, heading, speed, ReferenceTopSpeed, PlayerAction.Idle, 0f, false, deltaTime, 0f, false, false, 0f);
            }

            if (_officials == null)
            {
                return;
            }

            _officials.EntranceManagers(true, deltaTime);
            Vector2 post = _change.Official(out float facing);
            ChangeTuning t = ChangeLook;
            Vector3 hands = _officials.Fourth(post, facing, FanPoses.ArmsUp(t.HoldWide, t.HoldHeight, t.HoldAhead), _changeCut, deltaTime);
            ChangePair shown = _changes[_change.OnBoard(_changeShot, _changeInto)];
            _changeBoard.Show(hands + new Vector3(0f, t.BoardLift * PlayerScale, t.BoardAhead * PlayerScale), Quaternion.identity, PlayerScale, shown.OutNumber, shown.InNumber);
        }

        /// <summary>Cámara del cambio, al hombro.</summary>
        private void ChangeCamera(out Vector3 position, out Vector3 lookAt)
        {
            _change.Camera(_changeShot, _changeInto, out position, out lookAt);
            KeepInsideWalls(ref position);
            _camPosition = position;
            _camLook = lookAt;
            _camReady = true;
            position += new Vector3(Mathf.Sin(_clock * 1.7f), Mathf.Sin(_clock * 2.3f + 1f), 0f) * ChangeLook.Handheld;
        }
    }
}
