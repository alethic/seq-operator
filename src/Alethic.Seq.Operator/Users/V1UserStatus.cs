using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Users
{

    /// <summary>
    /// The status of a User resource.
    /// </summary>
    public class V1UserStatus : V1InstanceEntityStatus<V1UserInfo>
    {

        /// <summary>
        /// The ID of the user in Seq, set once the operator has created it.
        /// </summary>
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <inheritdoc />
        [JsonPropertyName("server")]
        public string? Server { get; set; }

        /// <summary>
        /// The user as Seq last reported it.
        /// </summary>
        [JsonPropertyName("info")]
        public V1UserInfo? Info { get; set; }

        /// <summary>
        /// A hash of the password last sent to Seq, which Seq does not return, so that a change to it is noticed.
        /// </summary>
        [JsonPropertyName("lastAppliedHash")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LastAppliedHash { get; set; }

        /// <summary>
        /// The conditions of the resource: <c>Ready</c> and <c>Healthy</c>.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1EntityCondition> Conditions { get; set; } = new List<V1EntityCondition>();

    }

}
