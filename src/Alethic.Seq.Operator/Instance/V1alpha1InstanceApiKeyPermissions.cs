using System.Text.Json.Serialization;

using Alethic.Seq.Operator.ApiKey;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceApiKeyPermissions"/>, frozen as released.
    /// Permissions on ApiKey resources in the namespaces an <see cref="V1InstancePermission"/> applies to, including
    /// which Seq permissions they may assign to the API keys they create.
    /// </summary>
    public class V1alpha1InstanceApiKeyPermissions
    {

        /// <summary>
        /// Allowed to create new API keys.
        /// </summary>
        [JsonPropertyName("create")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Create { get; set; }

        /// <summary>
        /// Allowed to attach to existing API keys.
        /// </summary>
        [JsonPropertyName("attach")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Attach { get; set; }

        /// <summary>
        /// Allowed to set a custom title. If not allowed, only a generated title is permitted.
        /// </summary>
        [JsonPropertyName("setTitle")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SetTitle { get; set; }

        /// <summary>
        /// Allowed to assign the Public permission. Allowed unless set to <c>false</c>, as it only allows sending
        /// events.
        /// </summary>
        [JsonPropertyName("setPublic")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SetPublic { get; set; }

        /// <summary>
        /// Allowed to assign the Ingest permission. Allowed unless set to <c>false</c>, as it only allows sending
        /// events.
        /// </summary>
        [JsonPropertyName("setIngest")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SetIngest { get; set; }

        /// <summary>
        /// Allowed to assign the Read permission. Denied unless set to <c>true</c>.
        /// </summary>
        [JsonPropertyName("setRead")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SetRead { get; set; }

        /// <summary>
        /// Allowed to assign the Write permission. Denied unless set to <c>true</c>.
        /// </summary>
        [JsonPropertyName("setWrite")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SetWrite { get; set; }

        /// <summary>
        /// Allowed to assign the Project permission. Denied unless set to <c>true</c>. The deprecated Setup
        /// permission needs both this and <see cref="SetSystem"/>.
        /// </summary>
        [JsonPropertyName("setProject")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SetProject { get; set; }

        /// <summary>
        /// Allowed to assign the System permission. Denied unless set to <c>true</c>. The deprecated Setup
        /// permission needs both this and <see cref="SetProject"/>.
        /// </summary>
        [JsonPropertyName("setSystem")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SetSystem { get; set; }

        /// <summary>
        /// Allowed to assign the Organization permission. Denied unless set to <c>true</c>.
        /// </summary>
        [JsonPropertyName("setOrganization")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SetOrganization { get; set; }

    }

}
