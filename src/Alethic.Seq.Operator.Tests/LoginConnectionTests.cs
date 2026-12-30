using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Seq marks its session cookie Secure when its canonical URI is HTTPS, even for the operator, which reaches it over
    /// HTTP. The session has to survive that, or a new Instance with an HTTPS canonical URI can never be signed in to.
    /// </summary>
    [TestClass]
    public class LoginConnectionTests
    {

        /// <summary>
        /// A Secure cookie Seq sets over HTTP is sent back with the next request.
        /// </summary>
        [TestMethod]
        public async Task SendsASecureCookieBackOverHttp()
        {
            var endpoint = $"http://localhost:{FreePort()}/";
            using var server = new HttpListener();
            server.Prefixes.Add(endpoint);
            server.Start();

            using var connection = LoginConnection.Create(endpoint);
            var http = connection.Client.HttpClient;

            var login = http.GetAsync("login");
            var context = await server.GetContextAsync();
            context.Response.AddHeader("Set-Cookie", "Seq-Session=abc; path=/; secure; samesite=strict; httponly");
            context.Response.Close();
            (await login).Dispose();

            var next = http.GetAsync("next");
            context = await server.GetContextAsync();
            var session = context.Request.Cookies["Seq-Session"]?.Value;
            context.Response.Close();
            (await next).Dispose();

            Assert.AreEqual("abc", session);
        }

        /// <summary>
        /// Returns a TCP port nothing is listening on.
        /// </summary>
        static int FreePort()
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

    }

}
