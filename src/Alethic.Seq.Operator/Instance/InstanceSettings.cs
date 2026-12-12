using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Converts Instance settings between the forms the spec gives them in and the forms Seq keeps them in.
    /// </summary>
    static class InstanceSettings
    {

        /// <summary>
        /// Separator of the scopes in Seq's <c>OpenIdConnectScopes</c> setting, which is a single string. Seq splits it
        /// on commas: <c>openid,profile,email</c> is requested from the provider as <c>openid profile email</c>.
        /// </summary>
        const char ScopeSeparator = ',';

        /// <summary>
        /// Converts the value of a setting as Seq.Api read it to <typeparamref name="T"/>. Seq.Api deserializes a value
        /// into whatever type its JSON suggests: a JSON object becomes a <see cref="JObject"/>, and a number a
        /// <see cref="long"/> whatever the setting holds, so a plain cast is not enough.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="value"></param>
        /// <returns></returns>
        public static T? ConvertValue<T>(object? value)
        {
            if (value is null)
                return default;

            if (value is T t)
                return t;

            var type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);

            // a JSON object read into a map of strings: a property that is not itself a string, such as a number or
            // a nested object, is kept as its JSON rather than failing the read of every other setting
            if (value is JObject obj && type == typeof(Dictionary<string, string>))
                return (T)(object)obj.Properties().ToDictionary(i => i.Name, i => i.Value.Type == JTokenType.String ? (string)i.Value! : i.Value.ToString(Formatting.None));

            if (value is JToken token)
                return token.Type == JTokenType.Null ? default : token.ToObject<T>();

            if (type == typeof(string))
                return (T)(object)(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");

            if (value is IConvertible && typeof(IConvertible).IsAssignableFrom(type))
                return (T)Convert.ChangeType(value, type, CultureInfo.InvariantCulture);

            return JToken.FromObject(value).ToObject<T>();
        }

        /// <summary>
        /// Gives the scopes as Seq's <c>OpenIdConnectScopes</c> setting holds them.
        /// </summary>
        /// <param name="scopes"></param>
        /// <returns></returns>
        public static string ScopesToSetting(IEnumerable<string> scopes) => string.Join(ScopeSeparator, scopes.Select(i => i.Trim()).Where(i => i.Length > 0));

        /// <summary>
        /// Reads the scopes from Seq's <c>OpenIdConnectScopes</c> setting, or <c>null</c> if it is not set.
        /// </summary>
        /// <param name="setting"></param>
        /// <returns></returns>
        public static string[]? ScopesFromSetting(string? setting) => setting is null ? null : setting.Split(ScopeSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        /// <summary>
        /// Gives a list of IDs as Seq's settings that hold one keep it: a single comma-separated string, such as
        /// <c>NewUserRoleIds</c>.
        /// </summary>
        /// <param name="ids"></param>
        /// <returns></returns>
        public static string IdsToSetting(IEnumerable<string> ids) => string.Join(',', ids.Select(i => i.Trim()).Where(i => i.Length > 0));

        /// <summary>
        /// Reads a list of IDs from a setting that holds one as a comma-separated string, or <c>null</c> if it is not
        /// set. An empty setting is an empty list, not a list of one empty ID.
        /// </summary>
        /// <param name="setting"></param>
        /// <returns></returns>
        public static string[]? IdsFromSetting(string? setting) => setting is null ? null : setting.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        /// <summary>
        /// Returns <c>true</c> if the maps hold the same keys with the same values.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        public static bool MapEqual(IReadOnlyDictionary<string, string>? a, IReadOnlyDictionary<string, string>? b)
        {
            if (ReferenceEquals(a, b))
                return true;

            if (a is null || b is null || a.Count != b.Count)
                return false;

            foreach (var (key, value) in a)
                if (b.TryGetValue(key, out var other) == false || other != value)
                    return false;

            return true;
        }

        /// <summary>
        /// Returns why <paramref name="auth"/> is invalid, or <c>null</c> if it is valid. At most one provider may be
        /// set: Seq uses one at a time, and picking one of several would silently ignore the rest.
        /// </summary>
        /// <param name="auth"></param>
        /// <returns></returns>
        public static string? ValidateAuth(V1InstanceConfAuthenticationSpec? auth)
        {
            if (auth is null)
                return null;

            var providers = new List<string>();
            if (auth.Local is not null)
                providers.Add("local");
            if (auth.ActiveDirectory is not null)
                providers.Add("activeDirectory");
            if (auth.Entra is not null)
                providers.Add("entra");
            if (auth.Oidc is not null)
                providers.Add("oidc");

            return providers.Count > 1 ? $"conf.auth sets {string.Join(", ", providers)}; set at most one authentication provider." : null;
        }

        /// <summary>
        /// Gives the in-cluster address of a deployed Seq, through its Service.
        /// </summary>
        /// <param name="serviceName"></param>
        /// <param name="serviceNamespace"></param>
        /// <param name="clusterDomain"></param>
        /// <param name="port"></param>
        /// <returns></returns>
        public static string ServiceEndpoint(string serviceName, string serviceNamespace, string? clusterDomain, int port)
        {
            var domain = string.IsNullOrWhiteSpace(clusterDomain) ? "cluster.local" : clusterDomain.Trim().Trim('.');
            return $"http://{serviceName}.{serviceNamespace}.svc.{domain}:{port}/";
        }

    }

}
