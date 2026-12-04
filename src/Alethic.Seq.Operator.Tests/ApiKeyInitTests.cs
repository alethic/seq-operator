using Alethic.Seq.Operator.ApiKey;
using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    [TestClass]
    public class ApiKeyInitTests
    {

        static ApiKeyInit InitWithLevel() => new() { InputSettings = new() { MinimumLevel = LogEventLevel.Information } };

        [TestMethod]
        public void InitAloneIsValid()
        {
            Assert.IsNull(InitWithLevel().Validate(null));
            Assert.IsNull(InitWithLevel().Validate(new ApiKeyConf { Title = "a", InputSettings = new() { UseServerTimestamps = true } }));
        }

        [TestMethod]
        public void MinimumLevelInBothIsRejected()
        {
            var conf = new ApiKeyConf { InputSettings = new() { MinimumLevel = LogEventLevel.Debug } };
            Assert.IsNotNull(InitWithLevel().Validate(conf));
        }

        [TestMethod]
        public void EmptyInitIsValidAlongsideConf()
        {
            var conf = new ApiKeyConf { InputSettings = new() { MinimumLevel = LogEventLevel.Debug } };
            Assert.IsNull(new ApiKeyInit().Validate(conf));
            Assert.IsNull(new ApiKeyInit { InputSettings = new() }.Validate(conf));
        }

    }

}
