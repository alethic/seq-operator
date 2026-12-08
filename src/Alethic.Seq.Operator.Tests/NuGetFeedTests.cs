using Alethic.Seq.Operator.NuGetFeeds;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Feeds;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how a V1NuGetFeedConf is applied to a feed read from Seq, and how the conf is validated.
    /// </summary>
    [TestClass]
    public class NuGetFeedTests
    {

        /// <summary>
        /// Builds a private feed as Seq might return it.
        /// </summary>
        static NuGetFeedEntity Existing() => new() { Id = "nugetfeed-2", Name = "Private", Location = "https://nuget.example.com/v3/index.json", Username = "seq" };

        /// <summary>
        /// Locations differing only in case or by a trailing slash are the same, while another location, or a missing
        /// one, is not.
        /// </summary>
        [TestMethod]
        public void LocationsCompareWithoutCaseOrTrailingSlash()
        {
            Assert.IsTrue(V1NuGetFeedController.IsSameLocation("https://api.nuget.org/v3/index.json", "HTTPS://api.nuget.org/v3/index.json/"));
            Assert.IsFalse(V1NuGetFeedController.IsSameLocation("https://api.nuget.org/v3/index.json", "https://nuget.example.com/v3/index.json"));
            Assert.IsFalse(V1NuGetFeedController.IsSameLocation(null, "https://api.nuget.org/v3/index.json"));
        }

        /// <summary>
        /// A conf matching the feed Seq has reports no change, as long as the password has not changed since it was
        /// last sent.
        /// </summary>
        [TestMethod]
        public void MatchingConfChangesNothing()
        {
            var conf = new V1NuGetFeedConf { Name = "Private", Location = "https://nuget.example.com/v3/index.json", Username = "seq" };
            Assert.IsFalse(V1NuGetFeedController.ApplyToApi(Existing(), conf, "s3cret", false));
        }

        /// <summary>
        /// A location differing from Seq's only in case or by a trailing slash is not a change and keeps Seq's form,
        /// while another location is applied.
        /// </summary>
        [TestMethod]
        public void EquivalentLocationKeepsSeqsForm()
        {
            var feed = Existing();
            Assert.IsFalse(V1NuGetFeedController.ApplyToApi(feed, new V1NuGetFeedConf { Location = "HTTPS://nuget.example.com/v3/index.json/" }, null, false));
            Assert.AreEqual("https://nuget.example.com/v3/index.json", feed.Location);

            Assert.IsTrue(V1NuGetFeedController.ApplyToApi(feed, new V1NuGetFeedConf { Location = "https://mirror.example.com/v3/index.json" }, null, false));
            Assert.AreEqual("https://mirror.example.com/v3/index.json", feed.Location);
        }

        /// <summary>
        /// A password that has changed since it was last sent is set as the feed's new password, and reported as a
        /// change.
        /// </summary>
        [TestMethod]
        public void PasswordIsSentOnlyWhenChanged()
        {
            var feed = Existing();
            Assert.IsTrue(V1NuGetFeedController.ApplyToApi(feed, new V1NuGetFeedConf(), "n3w", true));
            Assert.AreEqual("n3w", feed.NewPassword);
        }

        /// <summary>
        /// The name and username the conf sets are applied, an empty username included, and the location it leaves out
        /// keeps Seq's value.
        /// </summary>
        [TestMethod]
        public void FieldsAreApplied()
        {
            var feed = Existing();
            Assert.IsTrue(V1NuGetFeedController.ApplyToApi(feed, new V1NuGetFeedConf { Name = "Mirror", Username = "" }, null, false));
            Assert.AreEqual("Mirror", feed.Name);
            Assert.AreEqual("", feed.Username);
            Assert.AreEqual("https://nuget.example.com/v3/index.json", feed.Location);
        }

        /// <summary>
        /// An empty conf passes validation, and one is rejected whose location is not an absolute URL, or whose
        /// password reference has no key.
        /// </summary>
        [TestMethod]
        public void ConfValidation()
        {
            Assert.IsNull(new V1NuGetFeedConf().Validate());
            Assert.IsNotNull(new V1NuGetFeedConf { Location = "nuget" }.Validate());
            Assert.IsNotNull(new V1NuGetFeedConf { PasswordRef = new() { Name = "feed" } }.Validate());
        }

    }

}
