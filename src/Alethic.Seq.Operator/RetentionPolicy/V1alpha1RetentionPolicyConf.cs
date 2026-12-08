using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.RetentionPolicy
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1RetentionPolicyConf"/>, frozen as released.
    /// The retention policy settings the operator writes to Seq. A field left out is not changed in Seq.
    /// </summary>
    public class V1alpha1RetentionPolicyConf
    {

        /// <summary>
        /// The age at which the policy deletes events, judged by their timestamps against the server's clock, as a .NET
        /// <see cref="System.TimeSpan"/> (<c>d.hh:mm:ss</c>).
        /// </summary>
        [JsonPropertyName("retentionTime")]
        public string? RetentionTime { get; set; }

    }

}
