using System.Net;

using Alethic.Seq.Operator.Instance;

using k8s;
using k8s.Models;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api;
using Seq.Api.Client;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Seq keeps one session per user, so a login connection is signed out whenever anyone else signs in as the same
    /// user. A connection Seq rejects as unauthorized is evicted so the next reconcile signs in again.
    /// </summary>
    [TestClass]
    public class InstanceConnectionCacheTests
    {

        /// <summary>
        /// Builds an Instance with the given namespace and name.
        /// </summary>
        static V1Instance Instance(string ns = "logging", string name = "seq") => new V1Instance()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = ns, Name = name },
        }.Initialize();

        /// <summary>
        /// Builds an empty memory cache.
        /// </summary>
        static MemoryCache Cache() => new(new MemoryCacheOptions());

        /// <summary>
        /// Evicting the connection cached for an Instance removes it, and reports that it did.
        /// </summary>
        [TestMethod]
        public void EvictsTheRejectedConnection()
        {
            using var cache = Cache();
            using var connection = new SeqConnection("http://seq");
            cache.Set(InstanceConnectionCache.Key(Instance()), connection);

            Assert.IsTrue(InstanceConnectionCache.Evict(cache, Instance(), connection));
            Assert.IsFalse(cache.TryGetValue(InstanceConnectionCache.Key(Instance()), out _));
        }

        /// <summary>
        /// Evicting a rejected connection that is no longer the one cached keeps the newer connection, and reports
        /// nothing evicted.
        /// </summary>
        [TestMethod]
        public void KeepsAConnectionCachedSince()
        {
            using var cache = Cache();
            using var rejected = new SeqConnection("http://seq");
            using var current = new SeqConnection("http://seq");
            cache.Set(InstanceConnectionCache.Key(Instance()), current);

            Assert.IsFalse(InstanceConnectionCache.Evict(cache, Instance(), rejected));
            Assert.AreSame(current, cache.Get<SeqConnection>(InstanceConnectionCache.Key(Instance())));
        }

        /// <summary>
        /// Evicting one Instance's connection keeps those of Instances with another name or namespace.
        /// </summary>
        [TestMethod]
        public void KeepsOtherInstancesConnections()
        {
            using var cache = Cache();
            using var connection = new SeqConnection("http://seq");
            using var other = new SeqConnection("http://seq");
            cache.Set(InstanceConnectionCache.Key(Instance()), connection);
            cache.Set(InstanceConnectionCache.Key(Instance(name: "seq2")), other);
            cache.Set(InstanceConnectionCache.Key(Instance(ns: "other")), other);

            InstanceConnectionCache.Evict(cache, Instance(), connection);

            Assert.AreSame(other, cache.Get<SeqConnection>(InstanceConnectionCache.Key(Instance(name: "seq2"))));
            Assert.AreSame(other, cache.Get<SeqConnection>(InstanceConnectionCache.Key(Instance(ns: "other"))));
        }

        /// <summary>
        /// Two Instances with the same namespace and name share a cache key.
        /// </summary>
        [TestMethod]
        public void TheKeyIsTheSameForEqualInstances()
        {
            Assert.AreEqual(InstanceConnectionCache.Key(Instance()), InstanceConnectionCache.Key(Instance()));
        }

        /// <summary>
        /// Only an Unauthorized response counts as Seq rejecting the connection; Forbidden, Not Found and no status at
        /// all do not.
        /// </summary>
        [TestMethod]
        public void OnlyUnauthorizedIsARejection()
        {
            Assert.IsTrue(InstanceConnectionCache.IsRejected(new SeqApiException("Please log in.", HttpStatusCode.Unauthorized)));
            Assert.IsFalse(InstanceConnectionCache.IsRejected(new SeqApiException("Forbidden.", HttpStatusCode.Forbidden)));
            Assert.IsFalse(InstanceConnectionCache.IsRejected(new SeqApiException("Not found.", HttpStatusCode.NotFound)));
            Assert.IsFalse(InstanceConnectionCache.IsRejected(new SeqApiException("Unreachable.", (HttpStatusCode?)null)));
        }

    }

}
