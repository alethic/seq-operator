using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;

using k8s;
using k8s.Models;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Seq.Api;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Seq keeps one session per user, so a second sign-in as the same user ends the first. Reconciles that find no
    /// connection for an Instance at the same time must share one sign-in, not race several.
    /// </summary>
    [TestClass]
    public class InstanceConnectionSingleFlightTests
    {

        /// <summary>
        /// Builds an Instance with a name unique to the test, since the gates are shared across caches.
        /// </summary>
        static V1Instance Instance() => new V1Instance()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq-" + Guid.NewGuid().ToString("N") },
        }.Initialize();

        /// <summary>
        /// Concurrent callers create one connection, and all get it.
        /// </summary>
        [TestMethod]
        public async Task CreatesOneConnectionForConcurrentCallers()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var instance = Instance();
            var created = 0;
            var release = new TaskCompletionSource();

            async Task<SeqConnection> Create()
            {
                Interlocked.Increment(ref created);
                await release.Task;
                return new SeqConnection("http://seq");
            }

            var calls = Enumerable.Range(0, 8).Select(_ => InstanceConnectionCache.GetOrCreateAsync(cache, instance, Create, CancellationToken.None)).ToArray();
            await Task.Delay(100);
            release.SetResult();
            var connections = await Task.WhenAll(calls);

            Assert.AreEqual(1, created);
            Assert.IsTrue(connections.All(i => ReferenceEquals(i, connections[0])));
        }

        /// <summary>
        /// Concurrent callers share a failing attempt rather than each making their own in turn, so a Seq that does not
        /// answer holds them up once, not once per caller.
        /// </summary>
        [TestMethod]
        public async Task ConcurrentCallersShareAFailure()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var instance = Instance();
            var created = 0;
            var release = new TaskCompletionSource();

            async Task<SeqConnection> Create()
            {
                Interlocked.Increment(ref created);
                await release.Task;
                throw new RetryException("unreachable");
            }

            var calls = Enumerable.Range(0, 8).Select(_ => InstanceConnectionCache.GetOrCreateAsync(cache, instance, Create, CancellationToken.None)).ToArray();
            await Task.Delay(100);
            release.SetResult();

            foreach (var call in calls)
                await Assert.ThrowsExactlyAsync<RetryException>(() => call);

            Assert.AreEqual(1, created);
        }

        /// <summary>
        /// A creation that fails caches nothing, and the next caller tries again.
        /// </summary>
        [TestMethod]
        public async Task RetriesAfterAFailure()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var instance = Instance();

            await Assert.ThrowsExactlyAsync<RetryException>(() => InstanceConnectionCache.GetOrCreateAsync(cache, instance, () => throw new RetryException("unreachable"), CancellationToken.None));

            using var connection = new SeqConnection("http://seq");
            Assert.AreSame(connection, await InstanceConnectionCache.GetOrCreateAsync(cache, instance, () => Task.FromResult(connection), CancellationToken.None));
        }

        /// <summary>
        /// Evicting an Instance's connection outright makes the next caller create a new one.
        /// </summary>
        [TestMethod]
        public async Task EvictsUnconditionally()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var instance = Instance();
            using var first = new SeqConnection("http://seq");
            using var second = new SeqConnection("http://seq");

            await InstanceConnectionCache.GetOrCreateAsync(cache, instance, () => Task.FromResult(first), CancellationToken.None);
            InstanceConnectionCache.Evict(cache, instance);

            Assert.AreSame(second, await InstanceConnectionCache.GetOrCreateAsync(cache, instance, () => Task.FromResult(second), CancellationToken.None));
        }

    }

}
