using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    // Los abrazos: quién abraza a quién con cada brazo. Las poses acercan los cuerpos y acá, con todos ya en su lugar, cada mano se apoya en la espalda del compañero (HugArms).
    public sealed partial class MatchView
    {
        private const int NoHug = HugCircle.Nobody, PartyHug = 1, FriendsHug = 2, PileHug = 3, OtherPileHug = 4, PairHug = 5; // grupos: solo se abrazan los del mismo
        private const float HuddleRate = 1.15f, HuddleHop = 0.075f, HuddleLate = 0.03f; // saltitos por segundo, altura (m) y atraso de cada uno (s)

        private HugCircle _hugs;
        private float[] _gestureTime;            // segundos que lleva cada uno en su gesto de cuerpo entero
        private CelebrationConfig _partyTimes;

        /// <summary>Tiempos de los festejos del partido: los gestos van con ellos.</summary>
        /// <param name="times">Los del motor.</param>
        public void SetPartyTimes(CelebrationConfig times)
        {
            _partyTimes = times;
            _gestureTime = new float[_players.Length];
        }

        /// <summary>Anota con quiénes se abraza un jugador en este cuadro.</summary>
        private void JoinHug(int player, int group)
        {
            if (_hugs == null)
            {
                _hugs = new HugCircle(_players.Length);
            }

            _hugs.Join(player, group, _players[player].Bones, _players[player].ActWeight);
        }

        /// <summary>El gesto del que festeja, y el abrazo del goleador, los que llegan a abrazarlo y los dos amigos que se encuentran más lejos. No reserva memoria.</summary>
        private void EmbraceInParty(int player, PlayerModel model, PlayerAction action, float deltaTime)
        {
            bool hug = _partyOn && action == PlayerAction.Hug, friend = hug && (player == _friendA || player == _friendB), act = _partyOn && PartyPoses.Handles(action);
            _gestureTime[player] = act ? _gestureTime[player] + deltaTime : 0f;
            if (!hug && !act && model.ActWeight <= 0f)
            {
                JoinHug(player, NoHug);
                return;
            }

            if (hug)
            {
                HugTuning t = ViewTuning.Current.Hug;
                FigurePose pose;
                float hop;
                if (friend)
                {
                    float squeeze = FanPoses.Wave(_clock * FriendRate);
                    hop = FriendHop * FanPoses.Hop(_clock * FriendRate * 2f);
                    pose = FanPoses.Hugging(player == _friendA ? squeeze : 1f - squeeze);
                }
                else
                {
                    float clock = _clock - player % HuddleKinds * HuddleLate; // saltan todos juntos, pero no como un solo cuerpo
                    hop = HuddleHop * FanPoses.Hop(clock * HuddleRate * 2f);
                    pose = FanPoses.Huddled(FanPoses.Wave(clock * HuddleRate), player % 2 == 0 ? 1f : -1f);
                }

                int towards = friend ? player == _friendA ? _friendB : _friendA : _partyScorer;
                float apart = towards == player || towards < 0 ? 0f : FlatDistance(_heads[player], _heads[towards]) / PlayerScale;
                float ahead = Mathf.Clamp(friend ? (apart - FanPoses.HugGap) * 0.5f : apart - t.HuddleGap, 0f, t.StepMax);
                FanPoses.Land(ref pose, hop);
                FanPoses.StepIn(ref pose, ahead, hop);
                model.ActPose = pose;
            }
            else if (act)
            {
                model.ActUpper = false;
                model.ActPose = PartyPoses.Get(action, _gestureTime[player], _clock, _partyTimes);
            }

            model.ActWeight = Mathf.MoveTowards(model.ActWeight, hug || act ? 1f : 0f, FriendBlend * deltaTime);
            JoinHug(player, friend ? FriendsHug : hug ? PartyHug : NoHug);
        }

        private const int HuddleKinds = 4;

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        /// <summary>Con todos los cuerpos en su lugar, cierra los brazos de los que se abrazan. No reserva memoria.</summary>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        /// <param name="cut">Hubo un corte de cámara: aparecen ya abrazados.</param>
        private void CloseHugs(float deltaTime, bool cut)
        {
            if (_hugs == null || !_hugs.Close(deltaTime, PlayerScale, cut))
            {
                return;
            }

            for (int i = 0; i < _players.Length; i++)
            {
                if (_players[i] != null && (_hugs.MateOf(i, 0) >= 0 || _hugs.MateOf(i, 1) >= 0))
                {
                    _players[i].SettleArms();
                }
            }
        }
    }
}
