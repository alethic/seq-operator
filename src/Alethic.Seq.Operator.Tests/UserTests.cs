using System;
using System.Collections.Generic;

using Alethic.Seq.Operator.Shared;
using Alethic.Seq.Operator.Users;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Security;
using Seq.Api.Model.Shared;
using Seq.Api.Model.Users;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how a V1UserConf is applied to a user read from Seq, how its roles are found, and how it is validated.
    /// </summary>
    [TestClass]
    public class UserTests
    {

        /// <summary>
        /// The roles Seq 2026.2 has.
        /// </summary>
        static readonly List<RoleEntity> Roles =
        [
            new() { Id = "role-administrator", Title = "Administrator" },
            new() { Id = "role-ro", Title = "User (read-only)" },
            new() { Id = "role-rw", Title = "User (read/write)" },
        ];

        /// <summary>
        /// A user as Seq might return it.
        /// </summary>
        static UserEntity Existing() => new() { Id = "user-1", Username = "alice", DisplayName = "Alice", RoleIds = ["role-ro"], MustChangePassword = false };

        /// <summary>
        /// Roles are found by ID, or by title ignoring case, and each only once; a role Seq does not have is refused,
        /// naming those it has.
        /// </summary>
        [TestMethod]
        public void RolesAreFoundByIdOrTitle()
        {
            CollectionAssert.AreEqual(new[] { "role-administrator", "role-ro" }, UserRoles(["administrator", "role-ro", "User (read-only)"]));
            var e = Assert.ThrowsExactly<InvalidOperationException>(() => V1UserController.ResolveRoles(Roles, ["Owner"]));
            StringAssert.Contains(e.Message, "'User (read/write)' (role-rw)");
        }

        static string[] UserRoles(List<string> roles) => V1UserController.ResolveRoles(Roles, roles).ToArray();

        /// <summary>
        /// A conf matching the user Seq has reports no change, roles in any order included.
        /// </summary>
        [TestMethod]
        public void MatchingConfChangesNothing()
        {
            var user = Existing();
            user.RoleIds = ["role-ro", "role-rw"];
            var conf = new V1UserConf { Username = "alice", DisplayName = "Alice", Roles = ["User (read/write)", "role-ro"], MustChangePassword = false };
            Assert.IsFalse(V1UserController.ApplyToApi(user, conf, ["role-rw", "role-ro"], null, false));
            Assert.IsNull(user.NewPassword);
        }

        /// <summary>
        /// The fields the conf sets are applied, the roles replace Seq's, an empty display name clears it, and the
        /// password is sent only when it has changed.
        /// </summary>
        [TestMethod]
        public void FieldsAreApplied()
        {
            var user = Existing();
            var conf = new V1UserConf
            {
                DisplayName = "",
                EmailAddress = "alice@example.com",
                Roles = ["Administrator"],
                MustChangePassword = true,
                AuthenticationProvider = "Microsoft Entra ID",
                AuthenticationProviderUniqueIdentifier = "0000-1111",
            };
            Assert.IsTrue(V1UserController.ApplyToApi(user, conf, ["role-administrator"], "s3cret", false));
            Assert.IsNull(user.DisplayName);
            Assert.AreEqual("alice@example.com", user.EmailAddress);
            CollectionAssert.AreEquivalent(new[] { "role-administrator" }, new List<string>(user.RoleIds));
            Assert.IsTrue(user.MustChangePassword);
            Assert.AreEqual("Microsoft Entra ID", user.AuthenticationProvider);
            Assert.AreEqual("0000-1111", user.AuthenticationProviderUniqueIdentifier);
            Assert.IsNull(user.NewPassword);

            Assert.IsTrue(V1UserController.ApplyToApi(user, new V1UserConf(), null, "s3cret", true));
            Assert.AreEqual("s3cret", user.NewPassword);
        }

        /// <summary>
        /// A view filter is applied when it has a filter, and removed when its filter is empty.
        /// </summary>
        [TestMethod]
        public void ViewFilterIsAppliedOrRemoved()
        {
            var user = Existing();
            Assert.IsTrue(V1UserController.ApplyToApi(user, new V1UserConf { ViewFilter = new V1DescriptiveFilter { Filter = "Application = 'orders'" } }, null, null, false));
            Assert.AreEqual("Application = 'orders'", user.ViewFilter?.Filter);
            Assert.IsFalse(V1UserController.ApplyToApi(user, new V1UserConf { ViewFilter = new V1DescriptiveFilter { Filter = "Application = 'orders'" } }, null, null, false));
            Assert.IsTrue(V1UserController.ApplyToApi(user, new V1UserConf { ViewFilter = new V1DescriptiveFilter { Filter = "" } }, null, null, false));
            Assert.IsNull(user.ViewFilter);
        }

        /// <summary>
        /// Status shows the user with sorted role IDs and its deactivation.
        /// </summary>
        [TestMethod]
        public void InfoShowsTheUser()
        {
            var user = Existing();
            user.RoleIds = ["role-rw", "role-administrator"];
            user.IsDeactivated = true;
            user.ViewFilter = new DescriptiveFilterPart { Filter = "A = 1" };
            var info = V1UserController.ToInfo(user);
            CollectionAssert.AreEqual(new[] { "role-administrator", "role-rw" }, new List<string>(info.RoleIds!));
            Assert.AreEqual(true, info.Deactivated);
            Assert.AreEqual("A = 1", info.ViewFilter?.Filter);
        }

        /// <summary>
        /// An empty username or role, or a password reference without a name or key, is refused.
        /// </summary>
        [TestMethod]
        public void InvalidConfIsRefused()
        {
            Assert.IsNull(new V1UserConf { Username = "alice", Roles = ["Administrator"], PasswordRef = new() { Name = "alice", Key = "password" } }.Validate());
            Assert.IsNotNull(new V1UserConf { Username = " " }.Validate());
            Assert.IsNotNull(new V1UserConf { Roles = [""] }.Validate());
            Assert.IsNotNull(new V1UserConf { PasswordRef = new() { Name = "alice" } }.Validate());
        }

    }

}
