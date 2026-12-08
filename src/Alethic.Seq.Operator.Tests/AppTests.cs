using System;

using Alethic.Seq.Operator.Apps;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Apps;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how an installed app is compared with an V1AppConf, how it is reported as status info, and how the conf is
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
            Assert.IsNull(V1AppController.GetUpdate(Installed(), new V1AppConf { PackageId = "seq.app.emailplus", Version = "4.0.0" }, "nugetfeed-1"));
        }

        /// <summary>
        /// A conf asking for another version returns that version as the update.
        /// </summary>
        [TestMethod]
        public void NewVersionIsAnUpdate()
        {
            Assert.AreEqual("4.1.0", V1AppController.GetUpdate(Installed(), new V1AppConf { Version = "4.1.0" }, "nugetfeed-1"));
        }

        /// <summary>
        /// A version written differently from the one Seq reports, but that NuGet treats as the same, is not an update:
        /// Seq reports the normalized form, and asking it to update to the same version on every reconcile would be
        /// wasted at best.
        /// </summary>
        [TestMethod]
        public void SameVersionWrittenDifferentlyNeedsNoUpdate()
        {
            Assert.IsNull(V1AppController.GetUpdate(Installed(), new V1AppConf { Version = "4.0" }, "nugetfeed-1"));
            Assert.IsNull(V1AppController.GetUpdate(Installed(), new V1AppConf { Version = "4.00.0.0+build.7" }, "nugetfeed-1"));
            Assert.IsTrue(V1AppController.IsSameVersion("1.0.0-Beta.1", "1.0-beta.1"));
            Assert.IsFalse(V1AppController.IsSameVersion("1.0.0-beta.1", "1.0.0"));
            Assert.IsFalse(V1AppController.IsSameVersion("1.0.1", "1.0"));
            Assert.IsFalse(V1AppController.IsSameVersion(null, "1.0"));
        }

        /// <summary>
        /// A conf naming another package throws InvalidOperationException, since an installed app cannot change
        /// package.
        /// </summary>
        [TestMethod]
        public void PackageCannotChange()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => V1AppController.GetUpdate(Installed(), new V1AppConf { PackageId = "Seq.App.Slack", Version = "4.0.0" }, "nugetfeed-1"));
        }

        /// <summary>
        /// A conf resolving to another feed throws InvalidOperationException, since an installed app cannot change
        /// feed.
        /// </summary>
        [TestMethod]
        public void FeedCannotChange()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => V1AppController.GetUpdate(Installed(), new V1AppConf { Version = "4.0.0" }, "nugetfeed-2"));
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
            Assert.IsNull(new V1AppConf { PackageId = "Seq.App.EmailPlus", Version = "4.0.0" }.Validate());
            Assert.IsNotNull(new V1AppConf { PackageId = "Seq.App.EmailPlus" }.Validate());
            Assert.IsNotNull(new V1AppConf { PackageId = " ", Version = "4.0.0" }.Validate());
            Assert.IsNotNull(new V1AppConf { Version = "4.0.0", FeedRef = new() { Name = "private", Id = "nugetfeed-1" } }.Validate());
            Assert.IsNotNull(new V1AppConf { Version = "4.0.0", FeedRef = new() }.Validate());
        }

    }

}
