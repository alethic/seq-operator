using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Seq.Api;

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// Creates connections that sign in to Seq with a username and password.
    /// </summary>
    static class LoginConnection
    {

        /// <summary>
        /// Creates a connection to <paramref name="endpoint"/> that keeps its session over plain HTTP. Seq marks its
        /// session cookie Secure when its canonical URI is HTTPS, whatever address it is reached at, and a Secure cookie
        /// isn't sent over HTTP, which is how the operator reaches a Seq it deployed.
        /// </summary>
        /// <param name="endpoint"></param>
        /// <returns></returns>
        public static SeqConnection Create(string endpoint)
        {
            if (new Uri(endpoint).Scheme != Uri.UriSchemeHttp)
                return new SeqConnection(endpoint);

            return new SeqConnection(endpoint, null, cookies => new InsecureCookieHandler(cookies));
        }

        /// <summary>
        /// Clears the Secure attribute of the cookies it receives, so that they are sent back over HTTP.
        /// </summary>
        class InsecureCookieHandler : DelegatingHandler
        {

            readonly CookieContainer _cookies;

            /// <summary>
            /// Initializes a new instance.
            /// </summary>
            /// <param name="cookies"></param>
            public InsecureCookieHandler(CookieContainer cookies) :
                base(new SocketsHttpHandler() { CookieContainer = cookies, UseCookies = true })
            {
                _cookies = cookies;
            }

            /// <inheritdoc />
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var response = await base.SendAsync(request, cancellationToken);

                foreach (Cookie cookie in _cookies.GetAllCookies())
                    cookie.Secure = false;

                return response;
            }

        }

    }

}
