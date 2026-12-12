using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The settings of the Seq instance as last read from Seq, shown in status. Secret settings are redacted.
    /// </summary>
    public partial class V1InstanceInfo
    {

        /// <summary>
        /// The authentication Seq uses.
        /// </summary>
        [JsonPropertyName("auth")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1InstanceConfAuthenticationSpec? Auth { get; set; }

        /// <summary>
        /// Seq's data age warning threshold, in milliseconds.
        /// </summary>
        [JsonPropertyName("dataAgeWarningThresholdMilliseconds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? DataAgeWarningThresholdMilliseconds { get; set; }

        /// <summary>
        /// Where Seq writes its backups.
        /// </summary>
        [JsonPropertyName("backupLocation")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? BackupLocation { get; set; }

        /// <summary>
        /// The number of backups Seq keeps.
        /// </summary>
        [JsonPropertyName("backupsToKeep")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? BackupsToKeep { get; set; }

        /// <summary>
        /// The time of day, in UTC, at which Seq makes its backups.
        /// </summary>
        [JsonPropertyName("backupUtcTimeOfDay")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? BackupUtcTimeOfDay { get; set; }

        /// <summary>
        /// Whether Seq checks for updates to the packages of its apps.
        /// </summary>
        [JsonPropertyName("checkForPackageUpdates")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? CheckForPackageUpdates { get; set; }

        /// <summary>
        /// Whether Seq checks for new versions of itself.
        /// </summary>
        [JsonPropertyName("checkForUpdates")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? CheckForUpdates { get; set; }

        /// <summary>
        /// The title Seq shows for the instance.
        /// </summary>
        [JsonPropertyName("instanceTitle")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? InstanceTitle { get; set; }

        /// <summary>
        /// Seq's minimum free storage space setting.
        /// </summary>
        [JsonPropertyName("minimumFreeStorageSpace")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? MinimumFreeStorageSpace { get; set; }

        /// <summary>
        /// The preferences Seq gives new users.
        /// </summary>
        [JsonPropertyName("newUserPreferences")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<string, string>? NewUserPreferences { get; set; }

        /// <summary>
        /// The IDs of the roles Seq gives new users.
        /// </summary>
        [JsonPropertyName("newUserRoleIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[]? NewUserRoleIds { get; set; }

        /// <summary>
        /// The IDs of the signals Seq shows new users.
        /// </summary>
        [JsonPropertyName("newUserShowSignalIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[]? NewUserShowSignalIds { get; set; }

        /// <summary>
        /// The IDs of the queries Seq shows new users.
        /// </summary>
        [JsonPropertyName("newUserShowQueryIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[]? NewUserShowQueryIds { get; set; }

        /// <summary>
        /// The IDs of the dashboards Seq shows new users.
        /// </summary>
        [JsonPropertyName("newUserShowDashboardIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[]? NewUserShowDashboardIds { get; set; }

        /// <summary>
        /// The IDs of the shared metrics views in a new user's workspace, from a Seq that has the setting.
        /// </summary>
        [JsonPropertyName("newUserShowViewIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[]? NewUserShowViewIds { get; set; }

        /// <summary>
        /// Whether Seq accepts events only when they are sent with an API key.
        /// </summary>
        [JsonPropertyName("requireApiKeyForWritingEvents")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? RequireApiKeyForWritingEvents { get; set; }

        /// <summary>
        /// The largest single event, in bytes, that Seq accepts.
        /// </summary>
        [JsonPropertyName("rawEventMaximumContentLength")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? RawEventMaximumContentLength { get; set; }

        /// <summary>
        /// The largest payload of events, in bytes, that Seq accepts.
        /// </summary>
        [JsonPropertyName("rawPayloadMaximumContentLength")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? RawPayloadMaximumContentLength { get; set; }

        /// <summary>
        /// How far back, in seconds, a search looks by default, from a Seq that has the setting.
        /// </summary>
        [JsonPropertyName("searchDurationSeconds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? SearchDurationSeconds { get; set; }

        /// <summary>
        /// The expression that names the service an event or span belongs to, from a Seq that has the setting.
        /// </summary>
        [JsonPropertyName("serviceNameExpression")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ServiceNameExpression { get; set; }

        /// <summary>
        /// Seq's target replica count setting.
        /// </summary>
        [JsonPropertyName("targetReplicaCount")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? TargetReplicaCount { get; set; }

        /// <summary>
        /// Additional CSS styles Seq applies to its user interface.
        /// </summary>
        [JsonPropertyName("themeStyles")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ThemeStyles { get; set; }

        /// <summary>
        /// Whether Seq shows users' avatars from Gravatar, from a Seq that has the setting.
        /// </summary>
        [JsonPropertyName("useGravatar")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? UseGravatar { get; set; }

        /// <summary>
        /// The license Seq currently has, or <c>null</c> if it has none.
        /// </summary>
        [JsonPropertyName("license")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1InstanceInfoLicense? License { get; set; }

    }

}
