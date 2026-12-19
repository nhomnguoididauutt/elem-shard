using Arena.Core;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class GameClockTests
    {
        [Test]
        public void HappyPath_AdvanceAndFastForward_UpdateElapsedAndTicks()
        {
            var logger = new InMemoryGameLogger();
            var clock = new GameClock(logger);

            float step = clock.Advance(0.05f);
            Assert.AreEqual(0.05f, step, 1e-6f);
            Assert.AreEqual(0.05, clock.ElapsedSeconds, 1e-6);
            Assert.AreEqual(1L, clock.TickCount);

            double advanced = clock.AdvanceFastForward(1.0, 0.05f);
            Assert.AreEqual(1.0, advanced, 1e-5);
            Assert.AreEqual(1.05, clock.ElapsedSeconds, 1e-5);
            Assert.AreEqual(21L, clock.TickCount);
            Assert.AreEqual(0, logger.Entries.Count);
        }

        [Test]
        public void Boundary_ZeroDelta_DoesNotAdvanceOrTick()
        {
            var logger = new InMemoryGameLogger();
            var clock = new GameClock(logger);

            float step = clock.Advance(0f);

            Assert.AreEqual(0f, step);
            Assert.AreEqual(0.0, clock.ElapsedSeconds);
            Assert.AreEqual(0L, clock.TickCount);
            Assert.AreEqual(0, logger.Entries.Count);
        }

        [Test]
        public void Boundary_LargeDelta_ClampsToMaxDeltaStep()
        {
            var logger = new InMemoryGameLogger();
            var clock = new GameClock(logger, maxDeltaStep: 0.1f);

            float step = clock.Advance(0.5f);

            Assert.AreEqual(0.1f, step, 1e-6f);
            Assert.AreEqual(0.1, clock.ElapsedSeconds, 1e-6);
            Assert.AreEqual(1L, clock.TickCount);
        }

        [Test]
        public void Boundary_AdvanceFastForwardStepLargerThanMaxDeltaStep_DoesNotLoseSimulatedTime()
        {
            var logger = new InMemoryGameLogger();
            var clock = new GameClock(logger, maxDeltaStep: 0.1f);

            double advanced = clock.AdvanceFastForward(1.0, stepSeconds: 0.5f);

            Assert.AreEqual(1.0, advanced, 1e-5);
            Assert.AreEqual(1.0, clock.ElapsedSeconds, 1e-5);
            Assert.AreEqual(10L, clock.TickCount);
        }

        [Test]
        public void FastForward_PartialStepWithTimeScale_CountsOneFinalTick()
        {
            var clock = new GameClock(new InMemoryGameLogger(), timeScale: 2f);
            Assert.AreEqual(0.46, clock.AdvanceFastForward(0.23, 0.5f), 1e-10);
            Assert.AreEqual(3L, clock.TickCount);
            Assert.AreEqual(0.46, clock.ElapsedSeconds, 1e-10);
        }

        [Test]
        public void FastForward_UnrepresentableTickCount_RejectsWithoutChangingTime()
        {
            var clock = new GameClock(new InMemoryGameLogger());
            Assert.Throws<CoreException>(() => clock.AdvanceFastForward(1.0, float.Epsilon));
            Assert.AreEqual(0L, clock.TickCount);
            Assert.AreEqual(0.0, clock.ElapsedSeconds);
        }

        [Test]
        public void Boundary_ZeroTimeScale_AdvanceAndFastForwardStopTimeAndTickCount()
        {
            var logger = new InMemoryGameLogger();
            var clock = new GameClock(logger, timeScale: 0f);

            Assert.AreEqual(0f, clock.Advance(0.05f));
            Assert.AreEqual(0.0, clock.AdvanceFastForward(1.2, 0.03f));
            Assert.AreEqual(0.0, clock.ElapsedSeconds);
            Assert.AreEqual(0L, clock.TickCount);
            Assert.AreEqual(0, logger.Entries.Count);

            Assert.AreEqual(0f, clock.Advance(-0.05f));
            Assert.AreEqual(1, logger.Entries.Count);
            Assert.AreEqual("ERR_CORE_NEGATIVE_DELTA", logger.Entries[0].Code);
        }

        [Test]
        public void Boundary_AdvanceFastForward_ExactMultipleWithFloatStep_DoesNotAddExtraTick()
        {
            var clock = new GameClock(new InMemoryGameLogger());
            double advanced = clock.AdvanceFastForward(1.2, 0.03f);
            Assert.AreEqual(1.2, advanced, 1e-9);
            Assert.AreEqual(40L, clock.TickCount);

            var secondClock = new GameClock(new InMemoryGameLogger());
            secondClock.AdvanceFastForward(0.3, 0.1f);
            Assert.AreEqual(3L, secondClock.TickCount);

            var partialClock = new GameClock(new InMemoryGameLogger());
            partialClock.AdvanceFastForward(1.201, 0.03f);
            Assert.AreEqual(41L, partialClock.TickCount);
        }

        [Test]
        public void Boundary_AdvanceFastForward_LargeDurationWithExactPowerOfTwoStep_Returns115201Ticks()
        {
            var clock = new GameClock(new InMemoryGameLogger());

            double advanced = clock.AdvanceFastForward(3600.001, 0.03125f);

            Assert.AreEqual(3600.001, advanced, 1e-9);
            Assert.AreEqual(115201L, clock.TickCount);
        }

        [Test]
        public void Security_NegativeAndInvalidDelta_LogsWarningWithoutMovingBackward()
        {
            var logger = new InMemoryGameLogger();
            var clock = new GameClock(logger);
            clock.Advance(0.05f);

            float negStep = clock.Advance(-0.1f);
            float nanStep = clock.Advance(float.NaN);

            Assert.AreEqual(0f, negStep);
            Assert.AreEqual(0f, nanStep);
            Assert.AreEqual(0.05, clock.ElapsedSeconds, 1e-6);
            Assert.AreEqual(1L, clock.TickCount);
            Assert.AreEqual(2, logger.Entries.Count);
            Assert.AreEqual(LogLevel.Warning, logger.Entries[0].Level);
            Assert.AreEqual("ERR_CORE_NEGATIVE_DELTA", logger.Entries[0].Code);
            Assert.AreEqual("ERR_CORE_NEGATIVE_DELTA", logger.Entries[1].Code);
        }

        [Test]
        public void DataIntegrity_ThousandFixedSteps_MatchesExpectedTotalAndTickCount()
        {
            const int steps = 1000;
            const float dt = 0.05f;
            var logger = new InMemoryGameLogger();
            var clock = new GameClock(logger);

            for (int i = 0; i < steps; i++)
            {
                clock.Advance(dt);
            }

            Assert.AreEqual(steps, clock.TickCount);
            Assert.AreEqual(steps * dt, clock.ElapsedSeconds, 1e-4);
        }
    }
}
