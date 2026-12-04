using System.Collections.Generic;

using Alethic.Seq.Operator.ApiKey;
using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    [TestClass]
    public class ConfMergeTests
    {

        [TestMethod]
        public void NoInitReturnsConf()
        {
            var conf = new ApiKeyConf { Title = "a" };
            Assert.AreSame(conf, ConfMerge.Merge<ApiKeyConf>(null, conf));
        }

        [TestMethod]
        public void InitOnlyIsUsed()
        {
            var init = new ApiKeyConf { InputSettings = new ApiKeyInputSettings { MinimumLevel = LogEventLevel.Information } };
            var merged = ConfMerge.Merge(init, null);
            Assert.AreEqual(LogEventLevel.Information, merged!.InputSettings!.MinimumLevel);
        }

        [TestMethod]
        public void ConfWinsAndNestedObjectsMerge()
        {
            var init = new ApiKeyConf
            {
                Title = "init",
                Permissions = [ApiKeyPermission.Ingest, ApiKeyPermission.Read],
                InputSettings = new ApiKeyInputSettings
                {
                    MinimumLevel = LogEventLevel.Information,
                    UseServerTimestamps = true,
                    AppliedProperties = new Dictionary<string, string?> { ["a"] = "1", ["b"] = "2" },
                },
            };

            var conf = new ApiKeyConf
            {
                Title = "conf",
                Permissions = [ApiKeyPermission.Ingest],
                InputSettings = new ApiKeyInputSettings
                {
                    UseServerTimestamps = false,
                    AppliedProperties = new Dictionary<string, string?> { ["b"] = "3" },
                },
            };

            var merged = ConfMerge.Merge(init, conf)!;
            Assert.AreEqual("conf", merged.Title);
            CollectionAssert.AreEqual(new[] { ApiKeyPermission.Ingest }, merged.Permissions);
            Assert.AreEqual(LogEventLevel.Information, merged.InputSettings!.MinimumLevel);
            Assert.AreEqual(false, merged.InputSettings.UseServerTimestamps);
            Assert.AreEqual("1", merged.InputSettings.AppliedProperties!["a"]);
            Assert.AreEqual("3", merged.InputSettings.AppliedProperties["b"]);

            // inputs untouched
            Assert.AreEqual("init", init.Title);
            Assert.AreEqual(true, init.InputSettings.UseServerTimestamps);
            Assert.IsFalse(conf.InputSettings.AppliedProperties.ContainsKey("a"));
        }

    }

}
