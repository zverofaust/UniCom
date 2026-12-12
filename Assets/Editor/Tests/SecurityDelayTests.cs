using NUnit.Framework;

namespace UniCom.Prototype.Tests
{
    // How long UniCom takes to send its first response.
    public sealed class SecurityDelayTests
    {
        [Test]
        public void HigherAuthorityAnswersSooner()
        {
            Assert.AreEqual(30f, WorldTraffic.SecurityDelay(1, 0), .001f);
            Assert.AreEqual(5f, WorldTraffic.SecurityDelay(10, 0), .001f);
            for (int authority = 2; authority <= 10; authority++)
                Assert.Less(WorldTraffic.SecurityDelay(authority, 0), WorldTraffic.SecurityDelay(authority - 1, 0));
        }

        [Test]
        public void EachAlertLevelAfterTheFirstTakesAFifthOff()
        {
            Assert.AreEqual(WorldTraffic.SecurityDelay(1, 0), WorldTraffic.SecurityDelay(1, 1), .001f);
            Assert.AreEqual(24f, WorldTraffic.SecurityDelay(1, 2), .001f);
            Assert.AreEqual(6f, WorldTraffic.SecurityDelay(1, 5), .001f);
            Assert.AreEqual(1f, WorldTraffic.SecurityDelay(10, 5), .001f);
        }
    }
}
