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

        static V1Instance Instance(string ns = "logging", string name = "seq") => new V1Instance()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = ns, Name = name },
        }.Initialize();

        static MemoryCache Cache() => new(new MemoryCacheOptions());

        [TestMethod]
        public void EvictsTheRejectedConnection()
        {
            using var cache = Cache();
            using var connection = new SeqConnection("http://seq");
            cache.Set(InstanceConnectionCache.Key(Instance()), connection);

            Assert.IsTrue(InstanceConnectionCache.Evict(cache, Instance(), connection));
            Assert.IsFalse(cache.TryGetValue(InstanceConnectionCache.Key(Instance()), out _));
        }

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

        [TestMethod]
        public void TheKeyIsTheSameForEqualInstances()
        {
            Assert.AreEqual(InstanceConnectionCache.Key(Instance()), InstanceConnectionCache.Key(Instance()));
        }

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
