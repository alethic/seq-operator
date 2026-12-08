using System;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.RetentionPolicy
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1RetentionPolicyInfo"/>, frozen as released.
    /// The retention policy as Seq holds it, mirrored in the status of a RetentionPolicy resource.
    /// </summary>
    public class V1alpha1RetentionPolicyInfo
    {

        /// <summary>
        /// The age at which the policy deletes events, as a .NET <see cref="TimeSpan"/> (<c>d.hh:mm:ss</c>).
        /// </summary>
        [JsonPropertyName("retentionTime")]
        public string? RetentionTime { get; set; }

    }

}
