using Alethic.Seq.Operator.NuGetFeeds;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Feeds;

namespace Alethic.Seq.Operator.Tests
{

    [TestClass]
    public class NuGetFeedTests
    {

        static NuGetFeedEntity Existing() => new() { Id = "nugetfeed-2", Name = "Private", Location = "https://nuget.example.com/v3/index.json", Username = "seq" };

        [TestMethod]
        public void LocationsCompareWithoutCaseOrTrailingSlash()
        {
            Assert.IsTrue(V1NuGetFeedController.IsSameLocation("https://api.nuget.org/v3/index.json", "HTTPS://api.nuget.org/v3/index.json/"));
            Assert.IsFalse(V1NuGetFeedController.IsSameLocation("https://api.nuget.org/v3/index.json", "https://nuget.example.com/v3/index.json"));
            Assert.IsFalse(V1NuGetFeedController.IsSameLocation(null, "https://api.nuget.org/v3/index.json"));
        }

        [TestMethod]
        public void MatchingConfChangesNothing()
        {
            var conf = new NuGetFeedConf { Name = "Private", Location = "https://nuget.example.com/v3/index.json", Username = "seq" };
            Assert.IsFalse(V1NuGetFeedController.ApplyToApi(Existing(), conf, "s3cret", false));
        }

        [TestMethod]
        public void AdoptedLocationKeepsSeqsForm()
        {
            var feed = Existing();
            Assert.IsFalse(V1NuGetFeedController.ApplyToApi(feed, new NuGetFeedConf { Location = "HTTPS://nuget.example.com/v3/index.json/" }, null, false));
            Assert.AreEqual("https://nuget.example.com/v3/index.json", feed.Location);

            Assert.IsTrue(V1NuGetFeedController.ApplyToApi(feed, new NuGetFeedConf { Location = "https://mirror.example.com/v3/index.json" }, null, false));
            Assert.AreEqual("https://mirror.example.com/v3/index.json", feed.Location);
        }

        [TestMethod]
        public void PasswordIsSentOnlyWhenChanged()
        {
            var feed = Existing();
            Assert.IsTrue(V1NuGetFeedController.ApplyToApi(feed, new NuGetFeedConf(), "n3w", true));
            Assert.AreEqual("n3w", feed.NewPassword);
        }

        [TestMethod]
        public void FieldsAreApplied()
        {
            var feed = Existing();
            Assert.IsTrue(V1NuGetFeedController.ApplyToApi(feed, new NuGetFeedConf { Name = "Mirror", Username = "" }, null, false));
            Assert.AreEqual("Mirror", feed.Name);
            Assert.AreEqual("", feed.Username);
            Assert.AreEqual("https://nuget.example.com/v3/index.json", feed.Location);
        }

        [TestMethod]
        public void ConfValidation()
        {
            Assert.IsNull(new NuGetFeedConf().Validate());
            Assert.IsNotNull(new NuGetFeedConf { Location = "nuget" }.Validate());
            Assert.IsNotNull(new NuGetFeedConf { PasswordRef = new() { Name = "feed" } }.Validate());
        }

    }

}
