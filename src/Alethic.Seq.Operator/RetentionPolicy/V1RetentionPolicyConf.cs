using System;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.RetentionPolicy
{

    /// <summary>
    /// The retention policy settings the operator writes to Seq. A field left out is not changed in Seq.
    /// </summary>
    public class V1RetentionPolicyConf
    {

        /// <summary>
        /// The age at which the policy deletes events, judged by their timestamps against the server's clock, as a .NET
        /// <see cref="System.TimeSpan"/> (<c>d.hh:mm:ss</c>).
        /// </summary>
        [JsonPropertyName("retentionTime")]
        public string? RetentionTime { get; set; }

        /// <summary>
        /// The storage the policy deletes from: <c>Stream</c>, the log events and trace spans, which is Seq's default, or
        /// <c>Series</c>, the metrics.
        /// </summary>
        [JsonPropertyName("dataSource")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DataSource? DataSource { get; set; }

        /// <summary>
        /// The signals selecting the events the policy deletes. <c>{}</c> means no signals: the policy deletes every
        /// event, as it does when Seq has none. Only with the <c>Stream</c> data source.
        /// </summary>
        [JsonPropertyName("removedSignalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SignalExpression? RemovedSignalExpression { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (RetentionTime is not null && (TimeSpan.TryParse(RetentionTime, out var retentionTime) == false || retentionTime <= TimeSpan.Zero))
                return $"retentionTime '{RetentionTime}' is not a positive .NET TimeSpan, such as 30.00:00:00";

            if (RemovedSignalExpression?.Validate("removedSignalExpression") is string signalMessage)
                return signalMessage;

            // Seq refuses a signal expression for any other data source
            if (DataSource is V1DataSource.Series && RemovedSignalExpression?.ToApi(_ => "") is not null)
                return "removedSignalExpression is only allowed with the Stream data source";

            return null;
        }

    }

}
