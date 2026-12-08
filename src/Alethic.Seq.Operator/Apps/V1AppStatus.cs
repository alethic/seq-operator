using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Apps
{

    /// <summary>
    /// The status of a <see cref="V1App"/>: the ID of the app in Seq, what Seq holds for it, and the conditions of the
    /// resource.
    /// </summary>
    public class V1AppStatus : V1InstanceEntityStatus<V1AppInfo>
    {

        /// <inheritdoc />
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("instanceUid")]
        public string? InstanceUid { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("info")]
        public V1AppInfo? Info { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
