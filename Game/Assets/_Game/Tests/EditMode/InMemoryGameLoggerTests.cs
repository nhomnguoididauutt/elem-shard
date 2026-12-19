using Arena.Core;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class InMemoryGameLoggerTests
    {
        [Test]
        public void Boundary_InMemoryGameLogger_EnforcesMaxCapacityAndTracksDroppedCount()
        {
            var logger = new InMemoryGameLogger(maxCapacity: 3);

            logger.Log(LogLevel.Info, "C1", "m1");
            logger.Log(LogLevel.Info, "C2", "m2");
            logger.Log(LogLevel.Info, "C3", "m3");
            logger.Log(LogLevel.Warning, "C4", "m4");
            logger.Log(LogLevel.Error, "C5", "m5");

            Assert.AreEqual(3, logger.Entries.Count);
            Assert.AreEqual(2, logger.DroppedCount);
            Assert.AreEqual("C3", logger.Entries[0].Code);
            Assert.AreEqual("C4", logger.Entries[1].Code);
            Assert.AreEqual("C5", logger.Entries[2].Code);

            logger.Clear();
            Assert.AreEqual(0, logger.Entries.Count);
            Assert.AreEqual(0, logger.DroppedCount);
        }

        [Test]
        public void Security_InMemoryGameLogger_NonPositiveCapacityThrowsErrCoreInvalidConfig()
        {
            CoreException zeroEx = Assert.Throws<CoreException>(() => new InMemoryGameLogger(0));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", zeroEx.Code);

            CoreException negativeEx = Assert.Throws<CoreException>(() => new InMemoryGameLogger(-5));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", negativeEx.Code);
        }
    }
}
