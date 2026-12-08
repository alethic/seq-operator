using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.RetentionPolicy
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1RetentionPolicyStatus"/>, frozen as released.
    /// The status of a <see cref="V1RetentionPolicy"/>: the ID of the policy in Seq, what Seq holds for it, and the
    /// conditions of the resource.
    /// </summary>
    public class V1alpha1RetentionPolicyStatus
    {

        /// <summary>
        /// The ID Seq gave the object, once it has been created or adopted.
        /// </summary>
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        /// <summary>
        /// The object as Seq last reported it.
        /// </summary>
        [JsonPropertyName("info")]
        public V1alpha1RetentionPolicyInfo? Info { get; set; }

        /// <summary>
        /// The conditions the operator last observed for the resource.
        /// </summary>
        [JsonPropertyName("conditions")]
        public IList<V1alpha1EntityCondition> Conditions { get; set; } = new List<V1alpha1EntityCondition>();

    }

}
