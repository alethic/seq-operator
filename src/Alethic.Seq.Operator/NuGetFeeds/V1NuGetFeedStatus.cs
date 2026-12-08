using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.NuGetFeeds
{

    /// <summary>
    /// The status of a <see cref="V1NuGetFeed"/>: the ID of the feed in Seq, what Seq holds for it, and the conditions
    /// of the resource.
    /// </summary>
    public class V1NuGetFeedStatus : V1InstanceEntityStatus<V1NuGetFeedInfo>
    {

        /// <inheritdoc />
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("instanceUid")]
        public string? InstanceUid { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("info")]
        public V1NuGetFeedInfo? Info { get; set; }

        /// <summary>
        /// A hash of the password last sent to Seq, which Seq does not return, so that a change to it is noticed.
        /// </summary>
        [JsonPropertyName("lastAppliedHash")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LastAppliedHash { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
