using System.Net;

using Alethic.Seq.Operator.Instance;

using k8s.Models;

using Microsoft.Extensions.Caching.Memory;

using Seq.Api;
using Seq.Api.Client;

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// Keys and evicts the cached <see cref="SeqConnection"/> for an Instance.
    /// </summary>
    /// <remarks>
    /// Seq keeps one session per user: when anyone else signs in as the user a login connection signed in as, for
    /// example through the Seq UI, the connection's session ends and every request on it fails with 401 until it signs
    /// in again. A connection Seq has rejected is therefore evicted, so the next attempt signs in afresh rather than
    /// reusing it until the cache entry expires.
    /// </remarks>
    static class InstanceConnectionCache
    {

        /// <summary>
        /// Gets the cache key of the connection for <paramref name="instance"/>, shared by every controller.
        /// </summary>
        /// <param name="instance"></param>
        /// <returns></returns>
        public static object Key(V1Instance instance) => (typeof(InstanceConnectionCache), instance.Namespace(), instance.Name());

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

    }

}
