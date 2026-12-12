using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;

using k8s.Models;

namespace Alethic.Seq.Operator.MetricsViews
{

    /// <summary>
    /// Keeps whether the value of a dimension filter was written as an integer or a string. Kubernetes'
    /// <see cref="IntOrString"/> holds either as text, so <c>500</c> and <c>"500"</c> would otherwise reach Seq as the
    /// same value, though Seq matches a number only to a number and a string only to a string. Values read through
    /// <see cref="JsonConverter"/> or made by <see cref="Integer"/> are marked as integers.
    /// </summary>
    public static class V1MetricsDimensionValue
    {

        /// <summary>
        /// The values written as integers. Weak, so that it holds nothing alive.
        /// </summary>
        static readonly ConditionalWeakTable<IntOrString, object> integers = new();

        /// <summary>
        /// Makes a value written as an integer.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static IntOrString Integer(long value)
        {
            IntOrString result = value;
            integers.AddOrUpdate(result, integers);
            return result;
        }

        /// <summary>
        /// Returns whether <paramref name="value"/> was written as an integer.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static bool IsInteger(IntOrString? value) => value is not null && integers.TryGetValue(value, out _);

        /// <summary>
        /// Reads and writes a value as the integer or string it is.
        /// </summary>
        public sealed class JsonConverter : System.Text.Json.Serialization.JsonConverter<IntOrString>
        {

            /// <inheritdoc />
            public override IntOrString? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
            {
                JsonTokenType.Null => null,
                JsonTokenType.Number => Integer(reader.GetInt64()),
                JsonTokenType.String => reader.GetString(),
                _ => throw new JsonException($"A dimension filter's value must be an integer or a string, not {reader.TokenType}."),
            };

            /// <inheritdoc />
            public override void Write(Utf8JsonWriter writer, IntOrString value, JsonSerializerOptions options)
            {
                if (IsInteger(value))
                    writer.WriteNumberValue(long.Parse(value.Value, CultureInfo.InvariantCulture));
                else
                    writer.WriteStringValue(value.Value);
            }

        }

    }

}
