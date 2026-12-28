using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    // El VAR en pantalla (D-334): sigue la fase del motor, así un partido retomado en plena revisión también la muestra.
    public sealed partial class MatchScreen
    {
        private VarPanel _varPanel;
        private bool _varShown, _varSaid;
        private float _varTime;

        private void UpdateVar(float deltaTime)
        {
            bool on = _engine.Phase == MatchPhase.Review;
            if (!on)
            {
                if (_varShown)
                {
                    _varShown = false;
                    _varPanel.Hide();
                    _view.EndVar();
                    _audio.Suspense(false);
                }

                return;
            }

            VarReview review = _engine.Review;
            if (!_varShown)
            {
                _varShown = true;
                _varSaid = false;
                _varTime = 0f;
                _banner.text = string.Empty;
                _plate.Hide();
                _precision.Hide();
                int attack = review.Subject == VarSubject.RedCard ? 1 - review.Team : review.Team;
                KitColors a = attack == 0 ? _homeKit : _awayKit, d = attack == 0 ? _awayKit : _homeKit;
                _varPanel.Begin(review, _engine.Players[review.PlayerIndex].Name, a.Shirt, d.Shirt);
                _view.BeginVar(_current);
                _audio.Suspense(true); // la tribuna se queda esperando
            }

            _varTime += deltaTime;
            if (_engine.VerdictShown && !_varSaid)
            {
                _varSaid = true;
                _varTime = 0f;
                GiveVerdict(review);
            }

            _varPanel.Update(deltaTime);
        }

        private void GiveVerdict(in VarReview review)
        {
            string player = _engine.Players[review.PlayerIndex].Name;
            string key;
            bool good;
            switch (review.Subject)
            {
                case VarSubject.Offside:
                    good = !review.Overturned;
                    key = !good ? "offside.no" : review.Margin >= 0f ? "offside.level" : "offside.yes";
                    break;
                case VarSubject.PenaltyPlace:
                    good = review.Next.Kind == RestartKind.Penalty;
                    key = good ? "place.yes" : "place.no";
                    break;
                case VarSubject.PenaltyFoul:
                    good = !review.Overturned;
                    key = good ? "foul.yes" : "foul.no";
                    break;
                default:
                    good = !review.Overturned;
                    key = good ? "red.no" : "red.yes";
                    break;
            }

            _varPanel.Verdict(Locale.Get("var." + key), CareerText.Format("var." + key + ".why", player, VarPanel.Centimetres(review.Margin)), good);
            bool charged = review.Subject == VarSubject.RedCard ? review.Overturned : good;
            _view.VarVerdict(charged);
            _audio.Suspense(false);
            int host = _hostIsSecondTeam ? 1 : 0, happy = review.Subject == VarSubject.RedCard ? charged ? 1 - review.Team : review.Team : charged ? review.Team : 1 - review.Team;
            _audio.React(ReactStrong, happy != host); // festeja la decisión a favor o la protesta
        }
    }
}
