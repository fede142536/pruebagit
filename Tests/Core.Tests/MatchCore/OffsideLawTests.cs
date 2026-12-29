using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>La Regla 11 punto por punto (D-338): posición, intervención, rebotes, excepciones y revisión.</summary>
    [TestFixture]
    public class OffsideLawTests
    {
        private const float Frozen = 1e6f;
        private MatchEngine _e;
        private MatchPlayer _passer, _ahead, _onside, _keeper, _rival;

        // Ataca el equipo 0 hacia +X. El penúltimo rival está en x = 25; «_ahead» queda adelantado y «_onside», habilitado.
        [SetUp]
        public void SetUp() => Build(false);

        private void Build(bool var)
        {
            _e = MatchEngineTests.NewEngine(3);
            _e.Conditions = new MatchConditions { Var = var };
            _e.SetHuman(0, false);
            _e.TestBeginOpenPlay();
            float dir = _e.Teams[0].AttackDirection;
            Assert.That(dir, Is.EqualTo(1f));
            for (int i = 0; i < 22; i++)
            {
                MatchPlayer p = _e.Players[i];
                _e.TestPlace(p, i < 11 ? new Vec2(-40f + 3f * i, -30f) : new Vec2(i == 12 ? 25f : 5f, i % 2 == 0 ? 30f : -30f));
                p.DecisionTimer = p.OwnerTimer = Frozen;
            }

            _passer = _e.Players[8];
            _ahead = _e.Players[9];
            _onside = _e.Players[10];
            _keeper = _e.Players[11];
            _rival = _e.Players[13];
            _e.TestPlace(_keeper, new Vec2(51f, 0f));
        }

        private int Offsides => _e.Events.CountOf(MatchEventType.Offside, 0);

        private void Pass(float ballX, float aheadX, float onsideX = 15f)
        {
            _e.TestPlace(_passer, new Vec2(ballX, 0f));
            _e.TestPlace(_ahead, new Vec2(aheadX, 3f));
            _e.TestPlace(_onside, new Vec2(onsideX, -3f));
            _e.TestKickPass(_passer, new Vec3(15f, 0f, 0f));
        }

        [TestCase(10f, 35f, true, TestName = "Posicion_MasAdelanteQueLaPelotaYElPenultimo")]
        [TestCase(10f, 25f, false, TestName = "Posicion_EnLineaConElPenultimo_Habilitado")]
        [TestCase(38f, 35f, false, TestName = "Posicion_DetrasDeLaPelota_PaseAtras_Habilitado")]
        [TestCase(-20f, -5f, false, TestName = "Posicion_EnCampoPropio_Habilitado")]
        public void ThePosition_IsJudgedWhenTheTeammatePlaysTheBall(float ballX, float aheadX, bool offside)
        {
            if (aheadX < 0f)
            {
                for (int i = 12; i < 22; i++)
                {
                    _e.TestPlace(_e.Players[i], new Vec2(-30f, 20f)); // todos los rivales, salvo el arquero, adelantados
                }
            }

            Pass(ballX, aheadX);
            _e.TestPlace(_ahead, new Vec2(30f, 3f)); // dónde la recibe no importa: vale el instante del pase
            Assert.That(_e.TestTouch(_ahead, true, true), Is.EqualTo(offside));
            Assert.That(Offsides, Is.EqualTo(offside ? 1 : 0));
        }

        [Test]
        public void WithTheKeeperOut_ThePenultimateRivalStillCounts()
        {
            _e.TestPlace(_keeper, new Vec2(20f, 0f)); // salió: el último es el de x = 25 y el penúltimo, el arquero
            Pass(10f, 23f);
            Assert.That(_e.TestTouch(_ahead, true, true), Is.True, "tiene un solo rival por delante");
        }

        [Test]
        public void BeingAhead_IsNotAnOffence_IfAnotherOnePlays()
        {
            Pass(10f, 35f);
            Assert.That(_e.TestTouch(_onside, true, true), Is.False);
            Assert.That(Offsides, Is.Zero);
        }

        [Test]
        public void ReboundsAndSaves_DoNotPutAnyoneOnside_ButADeliberatePlayDoes()
        {
            Pass(10f, 35f);
            Assert.That(_e.TestTouch(_keeper, false, true), Is.False, "la ataja y da rebote");
            Assert.That(_e.TestTouch(_rival, false, false), Is.False, "rebota en un rival lejos del adelantado");
            Assert.That(_e.TestTouch(_ahead, true, true), Is.True, "saca ventaja de su posición");

            Build(false);
            Pass(10f, 35f);
            _e.TestTouch(_rival, true, true);
            Assert.That(_e.TestTouch(_ahead, true, true), Is.False, "el rival la jugó: habilita");
        }

        [Test]
        public void ABounceOffATeammate_IsANewPlay()
        {
            Pass(10f, 20f);                                  // al salir el pase, los dos están habilitados
            _e.TestPlace(_onside, new Vec2(28f, -3f));
            _e.TestPlace(_ahead, new Vec2(40f, 3f));
            _e.Ball.Pos = new Vec3(28f, -3f, 0f);
            Assert.That(_e.TestTouch(_onside, false, false), Is.False); // le rebota
            Assert.That(_e.TestTouch(_ahead, true, true), Is.True, "cuando le rebotó al compañero, ya estaba adelantado");
        }

        [Test]
        public void CornersThrowInsAndGoalKicks_HaveNoOffside_FreeKicksDo([Values(RestartKind.Corner, RestartKind.ThrowIn, RestartKind.GoalKick, RestartKind.FreeKick)] RestartKind kind)
        {
            _e.TestPlace(_passer, new Vec2(10f, 0f));
            _e.TestPlace(_ahead, new Vec2(35f, 3f));
            _e.TestRestartPass(_passer, kind);
            Assert.That(_e.TestTouch(_ahead, true, true), Is.EqualTo(kind == RestartKind.FreeKick));
        }

        [TestCase(45f, 0f, true, TestName = "Remate_TapandoAlArquero_NoEsGol")]
        [TestCase(45f, 12f, false, TestName = "Remate_ConElAdelantadoLejosDeLaVista_EsGol")]
        public void AShotPastAScreenedKeeper_IsNotAGoal(float x, float y, bool offside)
        {
            _e.TestPlace(_passer, new Vec2(30f, 0f));
            _e.TestPlace(_ahead, new Vec2(x, y));
            _e.TestKick(_passer, new Vec3(25f, 0f, 2f), true);
            _e.TestGoal(0);
            Assert.That(_e.Teams[0].Stats.Goals, Is.EqualTo(offside ? 0 : 1));
            Assert.That(Offsides, Is.EqualTo(offside ? 1 : 0));
            if (offside)
            {
                Assert.That(_e.LastOffside, Is.EqualTo(OffsideReason.KeeperView));
                Assert.That(_e.CurrentRestart.Indirect && _e.CurrentRestart.Offside && _e.CurrentRestart.Team == 1, Is.True);
                Assert.That(_e.BallInNet, Is.True, "la pelota no desaparece de la red");
                for (int i = 0; i < 600 && _e.Phase == MatchPhase.SetPiece; i++)
                {
                    _e.Tick();
                }

                Assert.That(_e.Phase, Is.EqualTo(MatchPhase.Playing), "se saca y sigue");
                Assert.That(_e.BallInNet, Is.False);
            }
        }

        [Test]
        public void ARealShotPastAScreenedKeeper_StaysInTheNet_AndIsCalled()
        {
            _e.TestPlace(_passer, new Vec2(34f, 1f));
            _e.TestPlace(_keeper, new Vec2(51f, -2f));
            _e.TestPlace(_ahead, new Vec2(47.5f, -1.4f));
            for (int i = 12; i < 22; i++)
            {
                _e.TestPlace(_e.Players[i], new Vec2(i < 16 ? 40f : 20f, (i % 2 == 0 ? 1f : -1f) * (i - 3f)));
            }

            _e.TestKick(_passer, new Vec3(28f, 3.3f, 2f), true);
            for (int i = 0; i < 120 && _e.Phase == MatchPhase.Playing; i++)
            {
                _e.Tick();
            }

            Assert.That(Offsides, Is.EqualTo(1));
            Assert.That(_e.LastOffside, Is.EqualTo(OffsideReason.KeeperView));
            Assert.That(_e.Ball.Pos.X, Is.GreaterThan(_e.Pitch.HalfLength));
        }

        [Test]
        public void ChallengingARival_IsAnOffence_UnlessHeKeepsTheBall([Values] bool keepsIt)
        {
            _e.TestPlace(_rival, new Vec2(34.5f, 3f));
            _e.TestPlace(_e.Players[14], new Vec2(24f, 20f));
            _e.TestPlace(_passer, new Vec2(10f, 0f));
            _e.TestPlace(_ahead, new Vec2(35.3f, 3f));
            _e.TestPlace(_keeper, new Vec2(51f, 0f));
            _e.TestPlace(_e.Players[12], new Vec2(20f, 20f));
            _e.TestKickPass(_passer, new Vec3(15f, 0f, 0f));
            _e.TestFlagOffside(_ahead);
            _e.TestMarkPass(_passer, _ahead);
            Assert.That(_e.TestTouch(_rival, keepsIt, keepsIt), Is.EqualTo(!keepsIt));
            Assert.That(Offsides, Is.EqualTo(keepsIt ? 0 : 1), "si se queda con la pelota, ventaja");
        }

        [Test]
        public void Var_ReviewsTheLastPass_NotOneFromAnotherPlay([Values("mismo pase", "córner", "la tuvo el rival")] string then)
        {
            Build(true);
            Pass(10f, 25.2f); // 20 cm adelantado: el asistente deja seguir
            Assert.That(_e.TestTouch(_ahead, true, true), Is.False);
            if (then == "córner")
            {
                _e.TestRestartPass(_passer, RestartKind.Corner);
                _e.TestTouch(_ahead, true, true);
            }
            else if (then != "mismo pase")
            {
                _e.TestTouch(_rival, true, true);
            }

            _e.TestGoal(0);
            for (int i = 0; i < 3000 && _e.Phase == MatchPhase.GoalPause; i++)
            {
                _e.Tick();
            }

            Assert.That(_e.Reviews, Is.EqualTo(then == "mismo pase" ? 1 : 0));
        }
    }
}
