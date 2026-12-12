using System;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.RetentionPolicy
{

    /// <summary>
    /// The retention policy as Seq holds it, mirrored in the status of a RetentionPolicy resource.
    /// </summary>
    public class V1RetentionPolicyInfo
    {

        /// <summary>
        /// The age at which the policy deletes events, as a .NET <see cref="TimeSpan"/> (<c>d.hh:mm:ss</c>).
        /// </summary>
        [JsonPropertyName("retentionTime")]
        public string? RetentionTime { get; set; }

        /// <summary>
        /// The storage the policy deletes from.
        /// </summary>
        [JsonPropertyName("dataSource")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DataSource? DataSource { get; set; }

        /// <summary>
        /// The signals selecting the events the policy deletes, in Seq's notation, such as <c>signal-1,signal-2</c>; not
        /// set when the policy deletes every event.
        /// </summary>
        [JsonPropertyName("removedSignalExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? RemovedSignalExpression { get; set; }

    }

}
