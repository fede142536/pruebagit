using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// El que saca con el pie (del medio, tiro libre, córner, saque de arco) se para detrás de la pelota respecto de hacia dónde la va a jugar. Antes se
    /// quedaba donde llegaba, a dos metros de la pelota y de cualquier lado: en la mitad de los tiros libres rápidos quedaba delante de ella y
    /// le pegaba para atrás suyo.
    /// </summary>
    public sealed partial class MatchEngine
    {
        private float _way;              // hacia dónde va a salir la pelota (rad)
        private bool _wayChosen;         // la máquina ya decidió a quién se la da
        private bool _lining;            // se está decidiendo hacia dónde va el saque, sin patear
        private bool _circling;          // está rodeando la pelota en este paso
        private bool _wayLob;
        private int _wayTurns;           // veces que cambió de idea porque le taparon el pase
        private MatchPlayer _wayMate;    // a quién se la va a dar

        /// <summary>Saques que se patean desde el piso. En el del medio la pelota va para atrás: el que saca queda del lado del rival, de frente a su arco (D-298). Los penales y los tiros libres con mira tienen su propio lugar: toman carrera.</summary>
        private bool GoesBehindTheBall => _restart.Kind == RestartKind.KickOff || (_restart.Kind == RestartKind.FreeKick && !AimedKick) || _restart.Kind == RestartKind.Corner || _restart.Kind == RestartKind.GoalKick;

        /// <summary>Lugar del que patea: detrás de la pelota, en línea con hacia dónde la va a jugar.</summary>
        private Vec2 BehindTheBall => _restart.Position - Vec2.FromAngle(_way) * Config.Tuning.TakerOffset;

        /// <summary>Empieza un saque: hasta que se decida, se patea hacia adelante (en el córner, al punto penal).</summary>
        private void ForgetTheWay()
        {
            _wayChosen = _circling = false;
            _wayMate = null;
            _wayTurns = 0;
            _way = RestartAim(Vec2.Zero).Angle;
        }

        /// <summary>
        /// Mientras espera: la máquina decide un poco antes de llegar a la pelota, para ir derecho al lado correcto; a la persona el que patea le
        /// sigue el joystick, rodeando la pelota.
        /// </summary>
        private void LineUpTheTaker()
        {
            if (_circling)
            {
                _taker.Speed = 0f; // el paso de costado lo mueve SettleBehindTheBall, no su carrera
                _circling = false;
            }

            if (!GoesBehindTheBall || _taker == null || _windStarted || _lingerTimer > 0f || _boxCutPending || _tidyPending)
            {
                return;
            }

            if (HumanTakes(Teams[_taker.Team]))
            {
                if (!_pendingExec && AwaitingHumanRestart)
                {
                    _way = RestartAim(Teams[_taker.Team].Input.Move).Angle;
                }
            }
            else if (!_wayChosen && _phaseTimer <= Config.Rules.TakerDecideAhead)
            {
                ChooseTheWay();
            }

            FollowTheMate();
            if (!_takerArrived)
            {
                _taker.Target = AroundTheBall(_taker.Pos, BehindTheBall);
            }
        }

        /// <summary>El que la va a recibir se queda a esperarla cuando el pateador ya está en la pelota; mientras tanto, el pateador se acomoda para donde vaya.</summary>
        private void FollowTheMate()
        {
            if (_wayMate == null || _restart.Kind == RestartKind.Corner) // el córner corto tiene su lugar
            {
                return;
            }

            if (_takerArrived)
            {
                _wayMate.Target = _wayMate.Pos;
            }

            Vec2 way = PassTargetPoint(_restart.Position, _wayMate) - _restart.Position;
            _way = way.LengthSquared > MathUtil.Epsilon ? way.Angle : _way;
        }

        /// <summary>Decide a quién (o a dónde) va el saque sin patearlo todavía.</summary>
        private void ChooseTheWay()
        {
            bool fromSetPiece = _crossFromSetPiece, exempt = _offsideExempt;
            _wayMate = null;
            _wayChosen = true;
            _lining = true;
            if (_pendingExec && _pendingHuman)
            {
                ExecuteHumanRestart(Teams[_taker.Team], _pendingInput);
            }
            else
            {
                ExecuteRestart();
            }

            _lining = false;
            _crossFromSetPiece = fromSetPiece;
            _offsideExempt = exempt;
        }

        /// <summary>Anota hacia dónde va a salir la pelota (en lugar de patearla).</summary>
        private void KeepTheWay(Vec2 point, MatchPlayer mate = null, bool lob = false)
        {
            Vec2 way = point - _restart.Position;
            if (way.LengthSquared > MathUtil.Epsilon)
            {
                _way = way.Angle;
            }

            _wayMate = mate;
            _wayLob = lob;
        }

        /// <summary>Le taparon al que se la iba a dar mientras se acomodaba: elige a otro y vuelve a ponerse detrás de la pelota.</summary>
        private bool ChangesHisMind()
        {
            if (!GoesBehindTheBall || _pendingHuman || _windStarted || _wayMate == null || _wayTurns >= Config.Rules.TakerSecondThoughts
                || MateStillFree(_restart.Position))
            {
                return false;
            }

            _wayTurns++;
            _faceTimer = 0f;
            ChooseTheWay();
            return true;
        }

        /// <summary>El compañero elegido sigue sirviendo: está en la cancha, no se vino encima de la pelota y nadie se metió en el camino.</summary>
        private bool MateStillFree(Vec2 origin)
        {
            Vec2 point = Pitch.Clamp(PassTargetPoint(origin, _wayMate), -Config.Tuning.SafeMarginToLine);
            return !_wayMate.SentOff && Vec2.Distance(origin, _wayMate.Pos) >= Config.Rules.TakerMateMinDistance && PassLaneSlack(origin, point, Vec2.Distance(origin, _wayMate.Pos), _taker.Team) <= 0f;
        }

        /// <summary>Camino hasta el otro lado de la pelota: si pasa por encima, la rodea por el lado más corto.</summary>
        private Vec2 AroundTheBall(Vec2 from, Vec2 to)
        {
            Vec2 ball = _restart.Position;
            float clear = Config.Rules.TakerBallClearance;
            if (Vec2.Distance(from, to) <= clear || MathUtil.DistancePointSegment(ball, from, to, out _) >= clear)
            {
                return to;
            }

            Vec2 rel = from - ball;
            float radius = MathF.Max(rel.Length, MathUtil.Epsilon), ring = clear * 1.25f;
            float open = MathF.Acos(MathUtil.Clamp(ring / radius, 0.35f, 1f)); // de lejos, a la tangente; al lado de la pelota, un paso de costado
            open = MathF.Max(open, 0.6f);
            float side = MathUtil.AngleDiff((to - ball).Angle, rel.Angle) >= 0f ? 1f : -1f;
            return ball + Vec2.FromAngle(rel.Angle + side * open) * ring;
        }

        /// <summary>Con la pelota ya al alcance: da la vuelta hasta quedar detrás, siempre de frente a ella.</summary>
        /// <param name="dt">Duración del paso (s).</param>
        /// <returns>Verdadero si ya está en su lugar y de frente (o se acabó la espera).</returns>
        private bool SettleBehindTheBall(float dt)
        {
            RulesConfig r = Config.Rules;
            Vec2 ball = _restart.Position, rel = _taker.Pos - ball;
            float radius = MathF.Max(rel.Length, MathUtil.Epsilon), away = Config.Tuning.TakerOffset;
            float missing = MathUtil.AngleDiff(_way + MathF.PI, rel.Angle);
            float step = r.TakerSettleSpeed * dt;
            float turn = MathUtil.Clamp(missing, -step / MathF.Max(radius, away), step / MathF.Max(radius, away));
            float left = MathF.Max(step - MathF.Abs(turn) * radius, step * 0.4f);
            Vec2 before = _taker.Pos;
            _taker.Pos = ball + Vec2.FromAngle(rel.Angle + turn) * MathUtil.MoveTowards(radius, away, left);

            float diff = MathUtil.AngleDiff((ball - _taker.Pos).Angle, _taker.Heading), spin = r.TakerTurnRate * dt;
            _taker.Heading += MathUtil.Clamp(diff, -spin, spin);
            _taker.TurnVelocity = 0f;
            _taker.Speed = Vec2.Distance(before, _taker.Pos) / dt; // para que se vean los pasos
            _circling = true;
            _faceTimer += dt;
            bool placed = Vec2.Distance(_taker.Pos, BehindTheBall) <= r.TakerSettleTolerance && MathF.Abs(MathUtil.AngleDiff(_way, _taker.Heading)) <= r.TakerSettleAngle;
            return placed || _faceTimer >= r.TakerFaceTimeout;
        }
    }
}
