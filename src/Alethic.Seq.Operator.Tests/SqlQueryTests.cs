using Alethic.Seq.Operator.SqlQueries;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api.Model.Queries;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers how a V1SqlQueryConf is applied to a query read from Seq, and how the conf is validated.
    /// </summary>
    [TestClass]
    public class SqlQueryTests
    {

        /// <summary>
        /// A shared query as Seq might return it.
        /// </summary>
        static QueryEntity Existing() => new() { Id = "sqlquery-1", Title = "Errors by app", Description = "Daily", Sql = "select count(*) from stream group by Application", IsProtected = false, OwnerId = null };

        /// <summary>
        /// A conf matching the query Seq has reports no change, and one that leaves every field out changes nothing.
        /// </summary>
        [TestMethod]
        public void MatchingConfChangesNothing()
        {
            var conf = new V1SqlQueryConf { Title = "Errors by app", Description = "Daily", Sql = "select count(*) from stream group by Application", Protected = false };
            Assert.IsFalse(V1SqlQueryController.ApplyToApi(Existing(), conf));
            Assert.IsFalse(V1SqlQueryController.ApplyToApi(Existing(), new V1SqlQueryConf()));
        }

        /// <summary>
        /// The fields the conf sets are applied, an empty description clears it, and status shows the query as Seq has
        /// it.
        /// </summary>
        [TestMethod]
        public void FieldsAreApplied()
        {
            var query = Existing();
            Assert.IsTrue(V1SqlQueryController.ApplyToApi(query, new V1SqlQueryConf { Title = "Errors", Description = "", Sql = "select 1", Protected = true }));
            Assert.AreEqual("Errors", query.Title);
            Assert.IsNull(query.Description);
            Assert.AreEqual("select 1", query.Sql);
            Assert.IsTrue(query.IsProtected);

            var info = V1SqlQueryController.ToInfo(query);
            Assert.AreEqual("select 1", info.Sql);
            Assert.AreEqual(true, info.Protected);
            Assert.IsNull(info.OwnerId);
        }

        /// <summary>
        /// An empty title or query is refused.
        /// </summary>
        [TestMethod]
        public void EmptyFieldsAreRefused()
        {
            Assert.IsNull(new V1SqlQueryConf { Title = "Errors", Sql = "select 1" }.Validate());
            Assert.IsNotNull(new V1SqlQueryConf { Title = " " }.Validate());
            Assert.IsNotNull(new V1SqlQueryConf { Sql = "" }.Validate());
        }

    }

}
