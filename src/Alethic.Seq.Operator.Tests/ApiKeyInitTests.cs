using Alethic.Seq.Operator.ApiKey;
using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the validation of the values an ApiKey applies only on creation against those its conf keeps applied.
    /// </summary>
    [TestClass]
    public class ApiKeyInitTests
    {

        /// <summary>
        /// Builds an init that sets the minimum level of the input settings.
        /// </summary>
        static V1ApiKeyInit InitWithLevel() => new() { InputSettings = new() { MinimumLevel = V1LogEventLevel.Information } };

        /// <summary>
        /// An init setting the minimum level passes validation with no conf, and with a conf whose input settings leave
        /// the minimum level unset.
        /// </summary>
        [TestMethod]
        public void InitAloneIsValid()
        {
            Assert.IsNull(InitWithLevel().Validate(null));
            Assert.IsNull(InitWithLevel().Validate(new V1ApiKeyConf { Title = "a", InputSettings = new() { UseServerTimestamps = true } }));
        }

        /// <summary>
        /// Setting the minimum level in both the init and the conf is rejected.
        /// </summary>
        [TestMethod]
        public void MinimumLevelInBothIsRejected()
        {
            var conf = new V1ApiKeyConf { InputSettings = new() { MinimumLevel = V1LogEventLevel.Debug } };
            Assert.IsNotNull(InitWithLevel().Validate(conf));
        }

        /// <summary>
        /// An init with no input settings, or with empty ones, passes validation alongside a conf that sets the minimum
        /// level.
        /// </summary>
        [TestMethod]
        public void EmptyInitIsValidAlongsideConf()
        {
            var conf = new V1ApiKeyConf { InputSettings = new() { MinimumLevel = V1LogEventLevel.Debug } };
            Assert.IsNull(new V1ApiKeyInit().Validate(conf));
            Assert.IsNull(new V1ApiKeyInit { InputSettings = new() }.Validate(conf));
        }

    }

}
