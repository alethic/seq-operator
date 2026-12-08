using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Seq.Api.Model.Shared;

namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// Translates event property values, which Seq holds as any JSON value, between the spec and Seq's API. The spec
    /// holds them as <see cref="JsonNode"/>; Seq's API, which serializes with Newtonsoft.Json, as plain values and
    /// <see cref="JToken"/>.
    /// </summary>
    public static class EventPropertyValues
    {

        /// <summary>
        /// Translates event properties to a dictionary of JSON values, keeping the first of any properties with the
        /// same name.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static Dictionary<string, JsonNode?> ToDictionary(IEnumerable<EventPropertyPart> source)
        {
            return source.GroupBy(i => i.Name).ToDictionary(i => i.Key, i => FromApi(i.First().Value));
        }

        /// <summary>
        /// Translates a dictionary of JSON values to event properties.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static List<EventPropertyPart> ToApi(IDictionary<string, JsonNode?> source)
        {
            return source.Select(i => new EventPropertyPart(i.Key, ToApi(i.Value))).ToList();
        }

        /// <summary>
        /// Translates a value from Seq's API, as Newtonsoft.Json read it, to a JSON value.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static JsonNode? FromApi(object? value)
        {
            return JsonNode.Parse(JsonConvert.SerializeObject(value));
        }

        /// <summary>
        /// Translates a JSON value to one Seq's API writes as that same JSON. Strings that look like dates stay strings.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static object? ToApi(JsonNode? value)
        {
            if (value is null)
                return null;

            using var reader = new JsonTextReader(new StringReader(value.ToJsonString())) { DateParseHandling = DateParseHandling.None, FloatParseHandling = FloatParseHandling.Decimal };
            return JToken.ReadFrom(reader);
        }

        /// <summary>
        /// Returns whether two dictionaries hold the same names with equal JSON values.
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        /// <returns></returns>
        public static bool AreEqual(IDictionary<string, JsonNode?> a, IDictionary<string, JsonNode?> b)
        {
            return a.Count == b.Count && a.All(i => b.TryGetValue(i.Key, out var value) && JsonNode.DeepEquals(i.Value, value));
        }

        /// <summary>
        /// Writes a JSON value as text: a string as itself, anything else as its JSON.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static string? ToText(JsonNode? value)
        {
            if (value is null)
                return null;

            if (value.GetValueKind() == JsonValueKind.String)
                return value.GetValue<string>();

            return value.ToJsonString();
        }

        /// <summary>
        /// Reads text as a JSON string value.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static JsonNode? FromText(string? value)
        {
            return value is null ? null : JsonValue.Create(value);
        }

    }

}
