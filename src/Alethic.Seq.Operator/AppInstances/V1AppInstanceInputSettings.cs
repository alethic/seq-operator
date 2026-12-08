using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using Alethic.Seq.Operator.Shared;

using KubeOps.Abstractions.Entities.Attributes;

namespace Alethic.Seq.Operator.AppInstances
{

    /// <summary>
    /// Settings that control how the events an input app brings into Seq are treated.
    /// </summary>
    public class V1AppInstanceInputSettings
    {

        /// <summary>
        /// Properties added to every event the app brings in, by name. These override any properties with the same
        /// names already on the event. A value may be any JSON value: a string, number, boolean, null, object or array.
        /// </summary>
        [JsonPropertyName("appliedProperties")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        [PreserveUnknownFields]
        public IDictionary<string, JsonNode?>? AppliedProperties { get; set; }

        /// <summary>
        /// A filter that selects the events to keep. If <c>null</c>, every event the app brings in is kept.
        /// </summary>
        [JsonPropertyName("filter")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1DescriptiveFilter? Filter { get; set; }

        /// <summary>
        /// The minimum level at which events the app brings in are kept.
        /// </summary>
        [JsonPropertyName("minimumLevel")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1LogEventLevel? MinimumLevel { get; set; }

        /// <summary>
        /// If <c>true</c>, timestamps already on the events are ignored, and server timestamps used instead. This is
        /// not recommended for most use cases.
        /// </summary>
        [JsonPropertyName("useServerTimestamps")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? UseServerTimestamps { get; set; }

    }

}
