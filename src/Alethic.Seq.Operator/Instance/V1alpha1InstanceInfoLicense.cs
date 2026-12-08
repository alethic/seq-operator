using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceInfoLicense"/>, frozen as released.
    /// The license of the Seq instance, as read from Seq.
    /// </summary>
    public class V1alpha1InstanceInfoLicense
    {

        /// <summary>
        /// Whether Seq refreshes the license automatically.
        /// </summary>
        [JsonPropertyName("automaticallyRefresh")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AutomaticallyRefresh { get;  set; }

        /// <summary>
        /// Whether the license is for a clustered Seq.
        /// </summary>
        [JsonPropertyName("clustered")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Clustered { get;  set; }

        /// <summary>
        /// Whether the license can be renewed online now.
        /// </summary>
        [JsonPropertyName("canRenewOnlineNow")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? CanRenewOnlineNow { get;  set; }

        /// <summary>
        /// The storage limit of the license, in gigabytes, if it has one.
        /// </summary>
        [JsonPropertyName("storageLimitGigabytes")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? StorageLimitGigabytes { get;  set; }

        /// <summary>
        /// Whether the license is valid.
        /// </summary>
        [JsonPropertyName("isValid")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsValid { get;  set; }

        /// <summary>
        /// Whether Seq warns about the license.
        /// </summary>
        [JsonPropertyName("isWarning")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsWarning { get;  set; }

        /// <summary>
        /// Whether the license is a single-user license.
        /// </summary>
        [JsonPropertyName("isSingleUser")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsSingleUser { get;  set; }

        /// <summary>
        /// The ID of the subscription the license belongs to.
        /// </summary>
        [JsonPropertyName("subscriptionId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SubscriptionId { get;  set; }

        /// <summary>
        /// Seq's description of the status of the license.
        /// </summary>
        [JsonPropertyName("status")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Status { get;  set; }
    }

}
