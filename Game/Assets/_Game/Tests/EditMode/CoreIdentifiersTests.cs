using System;
using System.Collections.Generic;
using Arena.Core;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class CoreIdentifiersTests
    {
        [Test]
        public void HappyPath_PlayerIdAndMatchId_RoundTripParseAndEquality()
        {
            PlayerId playerId = PlayerId.NewId();
            MatchId matchId = MatchId.NewId();

            Assert.IsFalse(playerId.IsEmpty);
            Assert.IsFalse(matchId.IsEmpty);

            PlayerId parsedPlayer = PlayerId.Parse(playerId.ToString());
            MatchId parsedMatch = MatchId.Parse(matchId.ToString());

            Assert.AreEqual(playerId, parsedPlayer);
            Assert.AreEqual(matchId, parsedMatch);
            Assert.IsTrue(playerId == parsedPlayer);
            Assert.IsTrue(matchId == parsedMatch);
        }

        [Test]
        public void HappyPath_EntityIdGenerator_StartsAtOneSequentially()
        {
            var generator = new EntityIdGenerator();

            EntityId first = generator.Next();
            EntityId second = generator.Next();

            Assert.IsTrue(first.IsValid);
            Assert.AreEqual(1u, first.Value);
            Assert.AreEqual(2u, second.Value);
            Assert.IsTrue(first < second);
        }

        [Test]
        public void Boundary_EntityIdNone_IsInvalidAndLowest()
        {
            Assert.IsFalse(EntityId.None.IsValid);
            Assert.AreEqual(0u, EntityId.None.Value);
            Assert.Less(EntityId.None.CompareTo(new EntityId(1u)), 0);
        }

        [Test]
        public void Security_InvalidIdentifiers_ThrowErrCoreInvalidIdentifier()
        {
            CoreException emptyPlayer = Assert.Throws<CoreException>(() => PlayerId.Parse(string.Empty));
            Assert.AreEqual("ERR_CORE_INVALID_IDENTIFIER", emptyPlayer.Code);

            CoreException malformedPlayer = Assert.Throws<CoreException>(() => PlayerId.Parse("not-a-guid"));
            Assert.AreEqual("ERR_CORE_INVALID_IDENTIFIER", malformedPlayer.Code);

            CoreException emptyGuidPlayer = Assert.Throws<CoreException>(() => new PlayerId(Guid.Empty));
            Assert.AreEqual("ERR_CORE_INVALID_IDENTIFIER", emptyGuidPlayer.Code);

            CoreException emptyMatch = Assert.Throws<CoreException>(() => MatchId.Parse(" "));
            Assert.AreEqual("ERR_CORE_INVALID_IDENTIFIER", emptyMatch.Code);

            CoreException emptyGuidMatch = Assert.Throws<CoreException>(() => new MatchId(Guid.Empty));
            Assert.AreEqual("ERR_CORE_INVALID_IDENTIFIER", emptyGuidMatch.Code);
        }

        [Test]
        public void Security_EntityIdGeneratorOverflow_ThrowsErrCoreEntityIdOverflow()
        {
            var generator = new EntityIdGenerator(uint.MaxValue - 1u);
            EntityId lastValid = generator.Next();
            Assert.AreEqual(uint.MaxValue, lastValid.Value);

            CoreException ex = Assert.Throws<CoreException>(() => generator.Next());
            Assert.AreEqual("ERR_CORE_ENTITY_ID_OVERFLOW", ex.Code);
        }

        [Test]
        public void DataIntegrity_Generate10000EntityIds_AllUnique()
        {
            const int count = 10000;
            var generator = new EntityIdGenerator();
            var seen = new HashSet<EntityId>();

            for (int i = 0; i < count; i++)
            {
                EntityId id = generator.Next();
                Assert.IsTrue(id.IsValid);
                Assert.IsTrue(seen.Add(id), $"Duplicate EntityId generated: {id}");
            }

            Assert.AreEqual(count, seen.Count);
        }
    }
}
