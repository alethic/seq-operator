using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Alethic.Seq.Operator.Instance;

using k8s.Models;

using Microsoft.Extensions.Caching.Memory;

using Seq.Api;
using Seq.Api.Client;

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// Caches, keys and evicts the <see cref="SeqConnection"/> for an Instance.
    /// </summary>
    /// <remarks>
    /// Seq keeps one session per user: when anyone else signs in as the user a login connection signed in as, for
    /// example through the Seq UI, the connection's session ends and every request on it fails with 401 until it signs
    /// in again. So the connection for an Instance is created by one attempt at a time: reconciles of several resources of the
    /// same Instance that find no connection share the first one's attempt to sign in, rather than each signing in and
    /// ending the session of the one before. A connection Seq has rejected is evicted, so the next attempt signs in
    /// afresh rather than reusing it until the cache entry expires.
    /// </remarks>
    static class InstanceConnectionCache
    {

        /// <summary>
        /// How long a connection is cached for.
        /// </summary>
        public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

        /// <summary>
        /// How long after a connection leaves the cache it is disposed. A reconcile that took the connection before it
        /// left may still be using it; none takes anything like this long.
        /// </summary>
        public static readonly TimeSpan DisposeDelay = TimeSpan.FromMinutes(5);

        /// <summary>
        /// The creation in progress for each cache key, shared by every caller that finds no connection meanwhile.
        /// </summary>
        static readonly ConcurrentDictionary<object, Lazy<Task<SeqConnection>>> _creating = new();

        /// <summary>
        /// Gets the cache key of the connection for <paramref name="instance"/>, shared by every controller.
        /// </summary>
        /// <param name="instance"></param>
        /// <returns></returns>
        public static object Key(V1Instance instance) => (typeof(InstanceConnectionCache), instance.Namespace(), instance.Name());

        /// <summary>
        /// Returns the connection cached for <paramref name="instance"/>, or creates one with
        /// <paramref name="create"/> and caches it. At most one creation per Instance runs at a time; callers that
        /// arrive meanwhile share it, and get its connection or its failure, rather than each signing in in turn. A
        /// creation that fails caches nothing, and the next caller tries again.
        /// </summary>
        /// <param name="cache"></param>
        /// <param name="instance"></param>
        /// <param name="create"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public static async Task<SeqConnection> GetOrCreateAsync(IMemoryCache cache, V1Instance instance, Func<Task<SeqConnection>> create, CancellationToken cancellationToken)
        {
            var key = Key(instance);
            if (cache.TryGetValue(key, out SeqConnection? cached) && cached is not null)
                return cached;

            var creating = _creating.GetOrAdd(key, _ => new Lazy<Task<SeqConnection>>(async () =>
            {
                // cached by a creation that finished since this caller looked
                if (cache.TryGetValue(key, out SeqConnection? done) && done is not null)
                    return done;

                var connection = await create();
                Set(cache, key, connection);
                return connection;
            }));

            try
            {
                return await creating.Value.WaitAsync(cancellationToken);
            }
            finally
            {
                // the next caller after this one finishes starts afresh, from the cache or with a new attempt
                if (creating.Value.IsCompleted)
                    _creating.TryRemove(new KeyValuePair<object, Lazy<Task<SeqConnection>>>(key, creating));
            }
        }

        /// <summary>
        /// Caches <paramref name="connection"/> under <paramref name="key"/> for <see cref="Lifetime"/>, to be disposed
        /// <see cref="DisposeDelay"/> after it leaves the cache.
        /// </summary>
        /// <param name="cache"></param>
        /// <param name="key"></param>
        /// <param name="connection"></param>
        static void Set(IMemoryCache cache, object key, SeqConnection connection)
        {
            var options = new MemoryCacheEntryOptions().SetAbsoluteExpiration(Lifetime);
            options.RegisterPostEvictionCallback(static (_, value, _, _) =>
            {
                if (value is SeqConnection evicted)
                    _ = Task.Delay(DisposeDelay).ContinueWith(_ => evicted.Dispose(), TaskScheduler.Default);
            });

            cache.Set(key, connection, options);
        }

        /// <summary>
        /// Returns whether <paramref name="e"/> says Seq no longer accepts the connection's credentials.
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        public static bool IsRejected(SeqApiException e) => e.StatusCode == HttpStatusCode.Unauthorized;

        /// <summary>
        /// Evicts the cached connection for <paramref name="instance"/>, if it is still <paramref name="connection"/>.
        /// A connection cached since, by a concurrent reconcile that already signed in again, is kept.
        /// </summary>
        /// <param name="cache"></param>
        /// <param name="instance"></param>
        /// <param name="connection"></param>
        /// <returns>Whether the connection was evicted.</returns>
        public static bool Evict(IMemoryCache cache, V1Instance instance, SeqConnection connection)
        {
            var key = Key(instance);
            if (cache.TryGetValue(key, out SeqConnection? cached) == false || ReferenceEquals(cached, connection) == false)
                return false;

            cache.Remove(key);
            return true;
        }

        /// <summary>
        /// Evicts whatever connection is cached for <paramref name="instance"/>, such as when the Seq it reaches is no
        /// longer the Instance's.
        /// </summary>
        /// <param name="cache"></param>
        /// <param name="instance"></param>
        public static void Evict(IMemoryCache cache, V1Instance instance)
        {
            cache.Remove(Key(instance));
        }

    }

}
