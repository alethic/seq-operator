using System;

using Alethic.Seq.Operator.Apps;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Apps;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how an installed app is compared with an AppConf, how it is reported as status info, and how the conf is
    /// validated.
    /// </summary>
    [TestClass]
    public class AppTests
    {

        /// <summary>
        /// Builds an app as Seq might return it once installed from a NuGet feed.
        /// </summary>
        static AppEntity Installed() => new()
        {
            Id = "hostedapp-1",
            Name = "HTML Email",
            Package = new AppPackagePart() { PackageId = "Seq.App.EmailPlus", Version = "4.0.0", NuGetFeedId = "nugetfeed-1" },
            AvailableSettings = [new AppSettingPart() { Name = "Password", Type = "Password", IsOptional = true }],
        };

        /// <summary>
        /// An app at the version the conf asks for needs no update, even when the conf gives the package ID in another
        /// case.
        /// </summary>
        [TestMethod]
        public void SameVersionNeedsNoUpdate()
        {
            Assert.IsNull(V1AppController.GetUpdate(Installed(), new AppConf { PackageId = "seq.app.emailplus", Version = "4.0.0" }, "nugetfeed-1"));
        }

        /// <summary>
        /// A conf asking for another version returns that version as the update.
        /// </summary>
        [TestMethod]
        public void NewVersionIsAnUpdate()
        {
            Assert.AreEqual("4.1.0", V1AppController.GetUpdate(Installed(), new AppConf { Version = "4.1.0" }, "nugetfeed-1"));
        }

        /// <summary>
        /// A conf naming another package throws InvalidOperationException, since an installed app cannot change
        /// package.
        /// </summary>
        [TestMethod]
        public void PackageCannotChange()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => V1AppController.GetUpdate(Installed(), new AppConf { PackageId = "Seq.App.Slack", Version = "4.0.0" }, "nugetfeed-1"));
        }

        /// <summary>
        /// A conf resolving to another feed throws InvalidOperationException, since an installed app cannot change
        /// feed.
        /// </summary>
        [TestMethod]
        public void FeedCannotChange()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => V1AppController.GetUpdate(Installed(), new AppConf { Version = "4.0.0" }, "nugetfeed-2"));
        }

        /// <summary>
        /// Status info gives the app's package ID, its feed ID and the settings it makes available.
        /// </summary>
        [TestMethod]
        public void InfoListsSettings()
        {
            var info = V1AppController.ToInfo(Installed());
            Assert.AreEqual("Seq.App.EmailPlus", info.PackageId);
            Assert.AreEqual("nugetfeed-1", info.FeedId);
            Assert.AreEqual("Password", info.AvailableSettings![0].Type);
        }

        /// <summary>
        /// A conf with a package ID and version passes validation, and one is rejected that leaves out the version,
        /// gives a blank package ID, names the feed by both ID and reference, or gives a feed reference without a name.
        /// </summary>
        [TestMethod]
        public void ConfValidation()
        {
            Assert.IsNull(new AppConf { PackageId = "Seq.App.EmailPlus", Version = "4.0.0" }.Validate());
            Assert.IsNotNull(new AppConf { PackageId = "Seq.App.EmailPlus" }.Validate());
            Assert.IsNotNull(new AppConf { PackageId = " ", Version = "4.0.0" }.Validate());
            Assert.IsNotNull(new AppConf { Version = "4.0.0", FeedId = "nugetfeed-1", FeedRef = new() { Name = "private" } }.Validate());
            Assert.IsNotNull(new AppConf { Version = "4.0.0", FeedRef = new() }.Validate());
        }

    }

}
