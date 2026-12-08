using System;

using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers reading and writing durations the way Kubernetes resources do, following Go's <c>time.Duration</c>.
    /// </summary>
    [TestClass]
    public class DurationsTests
    {

        /// <summary>
        /// Durations in Go's notation parse to the time they give.
        /// </summary>
        /// <param name="value"></param>
        /// <param name="milliseconds"></param>
        [TestMethod]
        [DataRow("0", 0d)]
        [DataRow("0s", 0d)]
        [DataRow("300ms", 300d)]
        [DataRow("5m", 300_000d)]
        [DataRow("1h30m", 5_400_000d)]
        [DataRow("1.5h", 5_400_000d)]
        [DataRow("2h45m10.5s", 9_910_500d)]
        [DataRow(".5s", 500d)]
        [DataRow("1.s", 1_000d)]
        [DataRow("24h", 86_400_000d)]
        [DataRow("-1.5m", -90_000d)]
        [DataRow("1500us", 1.5d)]
        [DataRow("1500\u00b5s", 1.5d)]
        [DataRow("2000000ns", 2d)]
        public void GoDurationsParse(string value, double milliseconds)
        {
            Assert.IsTrue(Durations.TryParse(value, out var result), value);
            Assert.AreEqual(TimeSpan.FromMilliseconds(milliseconds), result, value);
        }

        /// <summary>
        /// Anything else is rejected: a bare number other than 0, a .NET time span, a unit Go does not have such as days,
        /// or a malformed number.
        /// </summary>
        /// <param name="value"></param>
        [TestMethod]
        [DataRow("")]
        [DataRow("60")]
        [DataRow("00:01:00")]
        [DataRow("1.00:00:00")]
        [DataRow("1d")]
        [DataRow("h")]
        [DataRow(".s")]
        [DataRow("1hh")]
        [DataRow("1h 30m")]
        [DataRow("-")]
        public void OtherTextIsRejected(string value)
        {
            Assert.IsFalse(Durations.TryParse(value, out _), value);
        }

        /// <summary>
        /// Durations are written as Go writes them.
        /// </summary>
        /// <param name="ticks"></param>
        /// <param name="expected"></param>
        [TestMethod]
        [DataRow(0L, "0s")]
        [DataRow(1L, "100ns")]
        [DataRow(11L, "1.1\u00b5s")]
        [DataRow(22_000L, "2.2ms")]
        [DataRow(33_000_000L, "3.3s")]
        [DataRow(2_450_000_000L, "4m5s")]
        [DataRow(2_450_010_000L, "4m5.001s")]
        [DataRow(183_670_010_000L, "5h6m7.001s")]
        [DataRow(36_000_000_000L, "1h0m0s")]
        [DataRow(864_000_000_000L, "24h0m0s")]
        [DataRow(-600_000_000L, "-1m0s")]
        public void DurationsAreWrittenAsGoWritesThem(long ticks, string expected)
        {
            Assert.AreEqual(expected, Durations.Format(TimeSpan.FromTicks(ticks)));
        }

        /// <summary>
        /// What is written parses back to the same duration.
        /// </summary>
        [TestMethod]
        public void WrittenDurationsParseBack()
        {
            foreach (var value in new[] { TimeSpan.FromMinutes(5), TimeSpan.FromHours(25.5), TimeSpan.FromMilliseconds(1.5), TimeSpan.FromTicks(123_456_789) })
            {
                Assert.IsTrue(Durations.TryParse(Durations.Format(value), out var back));
                Assert.AreEqual(value, back);
            }
        }

    }

}
