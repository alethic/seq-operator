using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;

using Alethic.Seq.Operator.Alerts;
using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Shared;

namespace Alethic.Seq.Operator.Conversion
{

    /// <summary>
    /// Maps the frozen v1alpha1 types of Alerts, Instances and RetentionPolicies to their v1 types and back, field by
    /// field. Each pair has the same fields; v1 may grow, so a v1 value v1alpha1 has no place for throws.
    /// </summary>
    static class V1alpha1Mapping
    {

        /// <summary>
        /// Maps a <see cref="V1alpha1EntityCondition"/> to a <see cref="V1EntityCondition"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1EntityCondition? ToV1(V1alpha1EntityCondition? source) => source is null ? null : new V1EntityCondition
        {
            Type = source.Type,
            Status = source.Status,
            Error = source.Error,
            Message = source.Message,
        };

        /// <summary>
        /// Maps a <see cref="V1EntityCondition"/> to a <see cref="V1alpha1EntityCondition"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1EntityCondition? ToV1alpha1(V1EntityCondition? source) => source is null ? null : new V1alpha1EntityCondition
        {
            Type = source.Type,
            Status = source.Status,
            Error = source.Error,
            Message = source.Message,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1LogEventLevel"/> to a <see cref="V1LogEventLevel"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1LogEventLevel ToV1(V1alpha1LogEventLevel source) => source switch
        {
            V1alpha1LogEventLevel.Verbose => V1LogEventLevel.Verbose,
            V1alpha1LogEventLevel.Debug => V1LogEventLevel.Debug,
            V1alpha1LogEventLevel.Information => V1LogEventLevel.Information,
            V1alpha1LogEventLevel.Warning => V1LogEventLevel.Warning,
            V1alpha1LogEventLevel.Error => V1LogEventLevel.Error,
            V1alpha1LogEventLevel.Fatal => V1LogEventLevel.Fatal,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1LogEventLevel"/> to a <see cref="V1LogEventLevel"/>, keeping <c>null</c>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1LogEventLevel? ToV1(V1alpha1LogEventLevel? source) => source is { } value ? ToV1(value) : null;

        /// <summary>
        /// Maps a <see cref="V1LogEventLevel"/> to a <see cref="V1alpha1LogEventLevel"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1alpha1LogEventLevel ToV1alpha1(V1LogEventLevel source) => source switch
        {
            V1LogEventLevel.Verbose => V1alpha1LogEventLevel.Verbose,
            V1LogEventLevel.Debug => V1alpha1LogEventLevel.Debug,
            V1LogEventLevel.Information => V1alpha1LogEventLevel.Information,
            V1LogEventLevel.Warning => V1alpha1LogEventLevel.Warning,
            V1LogEventLevel.Error => V1alpha1LogEventLevel.Error,
            V1LogEventLevel.Fatal => V1alpha1LogEventLevel.Fatal,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
        };

        /// <summary>
        /// Maps a <see cref="V1LogEventLevel"/> to a <see cref="V1alpha1LogEventLevel"/>, keeping <c>null</c>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1alpha1LogEventLevel? ToV1alpha1(V1LogEventLevel? source) => source is { } value ? ToV1alpha1(value) : null;

        /// <summary>
        /// Maps a <see cref="V1alpha1AlertSelectColumn"/> to a <see cref="V1AlertSelectColumn"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1AlertSelectColumn? ToV1(V1alpha1AlertSelectColumn? source) => source is null ? null : new V1AlertSelectColumn
        {
            Label = source.Label,
            Value = source.Value,
        };

        /// <summary>
        /// Maps a <see cref="V1AlertSelectColumn"/> to a <see cref="V1alpha1AlertSelectColumn"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1AlertSelectColumn? ToV1alpha1(V1AlertSelectColumn? source) => source is null ? null : new V1alpha1AlertSelectColumn
        {
            Label = source.Label,
            Value = source.Value,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1AlertGroupingColumn"/> to a <see cref="V1AlertGroupingColumn"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1AlertGroupingColumn? ToV1(V1alpha1AlertGroupingColumn? source) => source is null ? null : new V1AlertGroupingColumn
        {
            Label = source.Label,
            Value = source.Value,
            CaseInsensitive = source.CaseInsensitive,
        };

        /// <summary>
        /// Maps a <see cref="V1AlertGroupingColumn"/> to a <see cref="V1alpha1AlertGroupingColumn"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1AlertGroupingColumn? ToV1alpha1(V1AlertGroupingColumn? source) => source is null ? null : new V1alpha1AlertGroupingColumn
        {
            Label = source.Label,
            Value = source.Value,
            CaseInsensitive = source.CaseInsensitive,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceReference"/> to a <see cref="V1InstanceReference"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceReference? ToV1(V1alpha1InstanceReference? source) => source is null ? null : new V1InstanceReference
        {
            Namespace = source.Namespace,
            Name = source.Name,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceReference"/> to a <see cref="V1alpha1InstanceReference"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceReference? ToV1alpha1(V1InstanceReference? source) => source is null ? null : new V1alpha1InstanceReference
        {
            Namespace = source.Namespace,
            Name = source.Name,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceStatus"/> to a <see cref="V1InstanceStatus"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceStatus? ToV1(V1alpha1InstanceStatus? source) => source is null ? null : new V1InstanceStatus
        {
            Deployment = ToV1(source.Deployment),
            Info = ToV1(source.Info),
            Conditions = source.Conditions?.Select(i => ToV1(i)).ToList() ?? [],
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceStatus"/> to a <see cref="V1alpha1InstanceStatus"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceStatus? ToV1alpha1(V1InstanceStatus? source) => source is null ? null : new V1alpha1InstanceStatus
        {
            Deployment = ToV1alpha1(source.Deployment),
            Info = ToV1alpha1(source.Info),
            Conditions = source.Conditions?.Select(i => ToV1alpha1(i)).ToList() ?? [],
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceInfo"/> to a <see cref="V1InstanceInfo"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceInfo? ToV1(V1alpha1InstanceInfo? source) => source is null ? null : new V1InstanceInfo
        {
            Auth = ToV1(source.Auth),
            DataAgeWarningThresholdMilliseconds = source.DataAgeWarningThresholdMilliseconds,
            BackupLocation = source.BackupLocation,
            BackupsToKeep = source.BackupsToKeep,
            BackupUtcTimeOfDay = source.BackupUtcTimeOfDay,
            CheckForPackageUpdates = source.CheckForPackageUpdates,
            CheckForUpdates = source.CheckForUpdates,
            InstanceTitle = source.InstanceTitle,
            MinimumFreeStorageSpace = source.MinimumFreeStorageSpace,
            NewUserPreferences = source.NewUserPreferences,
            NewUserRoleIds = source.NewUserRoleIds,
            NewUserShowSignalIds = source.NewUserShowSignalIds,
            NewUserShowQueryIds = source.NewUserShowQueryIds,
            NewUserShowDashboardIds = source.NewUserShowDashboardIds,
            RequireApiKeyForWritingEvents = source.RequireApiKeyForWritingEvents,
            RawEventMaximumContentLength = source.RawEventMaximumContentLength,
            RawPayloadMaximumContentLength = source.RawPayloadMaximumContentLength,
            TargetReplicaCount = source.TargetReplicaCount,
            ThemeStyles = source.ThemeStyles,
            License = ToV1(source.License),
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceInfo"/> to a <see cref="V1alpha1InstanceInfo"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceInfo? ToV1alpha1(V1InstanceInfo? source) => source is null ? null : new V1alpha1InstanceInfo
        {
            Auth = ToV1alpha1(source.Auth),
            DataAgeWarningThresholdMilliseconds = source.DataAgeWarningThresholdMilliseconds,
            BackupLocation = source.BackupLocation,
            BackupsToKeep = source.BackupsToKeep,
            BackupUtcTimeOfDay = source.BackupUtcTimeOfDay,
            CheckForPackageUpdates = source.CheckForPackageUpdates,
            CheckForUpdates = source.CheckForUpdates,
            InstanceTitle = source.InstanceTitle,
            MinimumFreeStorageSpace = source.MinimumFreeStorageSpace,
            NewUserPreferences = source.NewUserPreferences,
            NewUserRoleIds = source.NewUserRoleIds,
            NewUserShowSignalIds = source.NewUserShowSignalIds,
            NewUserShowQueryIds = source.NewUserShowQueryIds,
            NewUserShowDashboardIds = source.NewUserShowDashboardIds,
            RequireApiKeyForWritingEvents = source.RequireApiKeyForWritingEvents,
            RawEventMaximumContentLength = source.RawEventMaximumContentLength,
            RawPayloadMaximumContentLength = source.RawPayloadMaximumContentLength,
            TargetReplicaCount = source.TargetReplicaCount,
            ThemeStyles = source.ThemeStyles,
            License = ToV1alpha1(source.License),
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceInfoLicense"/> to a <see cref="V1InstanceInfoLicense"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceInfoLicense? ToV1(V1alpha1InstanceInfoLicense? source) => source is null ? null : new V1InstanceInfoLicense
        {
            AutomaticallyRefresh = source.AutomaticallyRefresh,
            Clustered = source.Clustered,
            CanRenewOnlineNow = source.CanRenewOnlineNow,
            StorageLimitGigabytes = source.StorageLimitGigabytes,
            IsValid = source.IsValid,
            IsWarning = source.IsWarning,
            IsSingleUser = source.IsSingleUser,
            SubscriptionId = source.SubscriptionId,
            Status = source.Status,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceInfoLicense"/> to a <see cref="V1alpha1InstanceInfoLicense"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceInfoLicense? ToV1alpha1(V1InstanceInfoLicense? source) => source is null ? null : new V1alpha1InstanceInfoLicense
        {
            AutomaticallyRefresh = source.AutomaticallyRefresh,
            Clustered = source.Clustered,
            CanRenewOnlineNow = source.CanRenewOnlineNow,
            StorageLimitGigabytes = source.StorageLimitGigabytes,
            IsValid = source.IsValid,
            IsWarning = source.IsWarning,
            IsSingleUser = source.IsSingleUser,
            SubscriptionId = source.SubscriptionId,
            Status = source.Status,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceConfAuthenticationSpec"/> to a <see cref="V1InstanceConfAuthenticationSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceConfAuthenticationSpec? ToV1(V1alpha1InstanceConfAuthenticationSpec? source) => source is null ? null : new V1InstanceConfAuthenticationSpec
        {
            Local = ToV1(source.Local),
            ActiveDirectory = ToV1(source.ActiveDirectory),
            Entra = ToV1(source.Entra),
            Oidc = ToV1(source.Oidc),
            AutomaticallyProvisionAuthenticatedUsers = source.AutomaticallyProvisionAuthenticatedUsers,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceConfAuthenticationSpec"/> to a <see cref="V1alpha1InstanceConfAuthenticationSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceConfAuthenticationSpec? ToV1alpha1(V1InstanceConfAuthenticationSpec? source) => source is null ? null : new V1alpha1InstanceConfAuthenticationSpec
        {
            Local = ToV1alpha1(source.Local),
            ActiveDirectory = ToV1alpha1(source.ActiveDirectory),
            Entra = ToV1alpha1(source.Entra),
            Oidc = ToV1alpha1(source.Oidc),
            AutomaticallyProvisionAuthenticatedUsers = source.AutomaticallyProvisionAuthenticatedUsers,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceConfAuthenticationSpec.OidcAuth"/> to a <see cref="V1InstanceConfAuthenticationSpec.OidcAuth"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceConfAuthenticationSpec.OidcAuth? ToV1(V1alpha1InstanceConfAuthenticationSpec.OidcAuth? source) => source is null ? null : new V1InstanceConfAuthenticationSpec.OidcAuth
        {
            Authority = source.Authority,
            ClientId = source.ClientId,
            ClientSecret = source.ClientSecret,
            ClientSecretRef = source.ClientSecretRef,
            Scopes = source.Scopes,
            MetadataAddress = source.MetadataAddress,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceConfAuthenticationSpec.OidcAuth"/> to a <see cref="V1alpha1InstanceConfAuthenticationSpec.OidcAuth"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceConfAuthenticationSpec.OidcAuth? ToV1alpha1(V1InstanceConfAuthenticationSpec.OidcAuth? source) => source is null ? null : new V1alpha1InstanceConfAuthenticationSpec.OidcAuth
        {
            Authority = source.Authority,
            ClientId = source.ClientId,
            ClientSecret = source.ClientSecret,
            ClientSecretRef = source.ClientSecretRef,
            Scopes = source.Scopes,
            MetadataAddress = source.MetadataAddress,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceConfAuthenticationSpec.EntraAuth"/> to a <see cref="V1InstanceConfAuthenticationSpec.EntraAuth"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceConfAuthenticationSpec.EntraAuth? ToV1(V1alpha1InstanceConfAuthenticationSpec.EntraAuth? source) => source is null ? null : new V1InstanceConfAuthenticationSpec.EntraAuth
        {
            Authority = source.Authority,
            ClientId = source.ClientId,
            ClientKey = source.ClientKey,
            ClientKeyRef = source.ClientKeyRef,
            TenantId = source.TenantId,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceConfAuthenticationSpec.EntraAuth"/> to a <see cref="V1alpha1InstanceConfAuthenticationSpec.EntraAuth"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceConfAuthenticationSpec.EntraAuth? ToV1alpha1(V1InstanceConfAuthenticationSpec.EntraAuth? source) => source is null ? null : new V1alpha1InstanceConfAuthenticationSpec.EntraAuth
        {
            Authority = source.Authority,
            ClientId = source.ClientId,
            ClientKey = source.ClientKey,
            ClientKeyRef = source.ClientKeyRef,
            TenantId = source.TenantId,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceConfAuthenticationSpec.ActiveDirectoryAuth"/> to a <see cref="V1InstanceConfAuthenticationSpec.ActiveDirectoryAuth"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceConfAuthenticationSpec.ActiveDirectoryAuth? ToV1(V1alpha1InstanceConfAuthenticationSpec.ActiveDirectoryAuth? source) => source is null ? null : new V1InstanceConfAuthenticationSpec.ActiveDirectoryAuth
        {
            AutomaticAccessADGroup = source.AutomaticAccessADGroup,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceConfAuthenticationSpec.ActiveDirectoryAuth"/> to a <see cref="V1alpha1InstanceConfAuthenticationSpec.ActiveDirectoryAuth"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceConfAuthenticationSpec.ActiveDirectoryAuth? ToV1alpha1(V1InstanceConfAuthenticationSpec.ActiveDirectoryAuth? source) => source is null ? null : new V1alpha1InstanceConfAuthenticationSpec.ActiveDirectoryAuth
        {
            AutomaticAccessADGroup = source.AutomaticAccessADGroup,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceConfAuthenticationSpec.LocalAuth"/> to a <see cref="V1InstanceConfAuthenticationSpec.LocalAuth"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceConfAuthenticationSpec.LocalAuth? ToV1(V1alpha1InstanceConfAuthenticationSpec.LocalAuth? source) => source is null ? null : new V1InstanceConfAuthenticationSpec.LocalAuth
        {

        };

        /// <summary>
        /// Maps a <see cref="V1InstanceConfAuthenticationSpec.LocalAuth"/> to a <see cref="V1alpha1InstanceConfAuthenticationSpec.LocalAuth"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceConfAuthenticationSpec.LocalAuth? ToV1alpha1(V1InstanceConfAuthenticationSpec.LocalAuth? source) => source is null ? null : new V1alpha1InstanceConfAuthenticationSpec.LocalAuth
        {

        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceDeploymentStatus"/> to a <see cref="V1InstanceDeploymentStatus"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceDeploymentStatus? ToV1(V1alpha1InstanceDeploymentStatus? source) => source is null ? null : new V1InstanceDeploymentStatus
        {
            Endpoint = source.Endpoint,
            LoginSecretRef = source.LoginSecretRef,
            TokenSecretRef = source.TokenSecretRef,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceDeploymentStatus"/> to a <see cref="V1alpha1InstanceDeploymentStatus"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceDeploymentStatus? ToV1alpha1(V1InstanceDeploymentStatus? source) => source is null ? null : new V1alpha1InstanceDeploymentStatus
        {
            Endpoint = source.Endpoint,
            LoginSecretRef = source.LoginSecretRef,
            TokenSecretRef = source.TokenSecretRef,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceConf"/> to a <see cref="V1InstanceConf"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceConf? ToV1(V1alpha1InstanceConf? source) => source is null ? null : new V1InstanceConf
        {
            Auth = ToV1(source.Auth),
            DataAgeWarningThresholdMilliseconds = source.DataAgeWarningThresholdMilliseconds,
            BackupLocation = source.BackupLocation,
            BackupsToKeep = source.BackupsToKeep,
            BackupUtcTimeOfDay = source.BackupUtcTimeOfDay,
            CheckForPackageUpdates = source.CheckForPackageUpdates,
            CheckForUpdates = source.CheckForUpdates,
            InstanceTitle = source.InstanceTitle,
            MinimumFreeStorageSpace = source.MinimumFreeStorageSpace,
            RequireApiKeyForWritingEvents = source.RequireApiKeyForWritingEvents,
            RawEventMaximumContentLength = source.RawEventMaximumContentLength,
            RawPayloadMaximumContentLength = source.RawPayloadMaximumContentLength,
            TargetReplicaCount = source.TargetReplicaCount,
            ThemeStyles = source.ThemeStyles,
            License = ToV1(source.License),
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceConf"/> to a <see cref="V1alpha1InstanceConf"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceConf? ToV1alpha1(V1InstanceConf? source) => source is null ? null : new V1alpha1InstanceConf
        {
            Auth = ToV1alpha1(source.Auth),
            DataAgeWarningThresholdMilliseconds = source.DataAgeWarningThresholdMilliseconds,
            BackupLocation = source.BackupLocation,
            BackupsToKeep = source.BackupsToKeep,
            BackupUtcTimeOfDay = source.BackupUtcTimeOfDay,
            CheckForPackageUpdates = source.CheckForPackageUpdates,
            CheckForUpdates = source.CheckForUpdates,
            InstanceTitle = source.InstanceTitle,
            MinimumFreeStorageSpace = source.MinimumFreeStorageSpace,
            RequireApiKeyForWritingEvents = source.RequireApiKeyForWritingEvents,
            RawEventMaximumContentLength = source.RawEventMaximumContentLength,
            RawPayloadMaximumContentLength = source.RawPayloadMaximumContentLength,
            TargetReplicaCount = source.TargetReplicaCount,
            ThemeStyles = source.ThemeStyles,
            License = ToV1alpha1(source.License),
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceConfLicense"/> to a <see cref="V1InstanceConfLicense"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceConfLicense? ToV1(V1alpha1InstanceConfLicense? source) => source is null ? null : new V1InstanceConfLicense
        {
            SecretKeyRef = source.SecretKeyRef,
            AutomaticallyRefresh = source.AutomaticallyRefresh,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceConfLicense"/> to a <see cref="V1alpha1InstanceConfLicense"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceConfLicense? ToV1alpha1(V1InstanceConfLicense? source) => source is null ? null : new V1alpha1InstanceConfLicense
        {
            SecretKeyRef = source.SecretKeyRef,
            AutomaticallyRefresh = source.AutomaticallyRefresh,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceSignalPermissions"/> to a <see cref="V1InstanceSignalPermissions"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceSignalPermissions? ToV1(V1alpha1InstanceSignalPermissions? source) => source is null ? null : new V1InstanceSignalPermissions
        {
            Create = source.Create,
            Attach = source.Attach,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceSignalPermissions"/> to a <see cref="V1alpha1InstanceSignalPermissions"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceSignalPermissions? ToV1alpha1(V1InstanceSignalPermissions? source) => source is null ? null : new V1alpha1InstanceSignalPermissions
        {
            Create = source.Create,
            Attach = source.Attach,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceRetentionPolicyPermissions"/> to a <see cref="V1InstanceRetentionPolicyPermissions"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceRetentionPolicyPermissions? ToV1(V1alpha1InstanceRetentionPolicyPermissions? source) => source is null ? null : new V1InstanceRetentionPolicyPermissions
        {
            Create = source.Create,
            Attach = source.Attach,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceRetentionPolicyPermissions"/> to a <see cref="V1alpha1InstanceRetentionPolicyPermissions"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceRetentionPolicyPermissions? ToV1alpha1(V1InstanceRetentionPolicyPermissions? source) => source is null ? null : new V1alpha1InstanceRetentionPolicyPermissions
        {
            Create = source.Create,
            Attach = source.Attach,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceApiKeyPermissions"/> to a <see cref="V1InstanceApiKeyPermissions"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceApiKeyPermissions? ToV1(V1alpha1InstanceApiKeyPermissions? source) => source is null ? null : new V1InstanceApiKeyPermissions
        {
            Create = source.Create,
            Attach = source.Attach,
            SetTitle = source.SetTitle,
            SetPublic = source.SetPublic,
            SetIngest = source.SetIngest,
            SetRead = source.SetRead,
            SetWrite = source.SetWrite,
            SetProject = source.SetProject,
            SetSystem = source.SetSystem,
            SetOrganization = source.SetOrganization,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceApiKeyPermissions"/> to a <see cref="V1alpha1InstanceApiKeyPermissions"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceApiKeyPermissions? ToV1alpha1(V1InstanceApiKeyPermissions? source) => source is null ? null : new V1alpha1InstanceApiKeyPermissions
        {
            Create = source.Create,
            Attach = source.Attach,
            SetTitle = source.SetTitle,
            SetPublic = source.SetPublic,
            SetIngest = source.SetIngest,
            SetRead = source.SetRead,
            SetWrite = source.SetWrite,
            SetProject = source.SetProject,
            SetSystem = source.SetSystem,
            SetOrganization = source.SetOrganization,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceAlertPermissions"/> to a <see cref="V1InstanceAlertPermissions"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceAlertPermissions? ToV1(V1alpha1InstanceAlertPermissions? source) => source is null ? null : new V1InstanceAlertPermissions
        {
            Create = source.Create,
            Attach = source.Attach,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceAlertPermissions"/> to a <see cref="V1alpha1InstanceAlertPermissions"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceAlertPermissions? ToV1alpha1(V1InstanceAlertPermissions? source) => source is null ? null : new V1alpha1InstanceAlertPermissions
        {
            Create = source.Create,
            Attach = source.Attach,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstancePermissionNamespaces"/> to a <see cref="V1InstancePermissionNamespaces"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstancePermissionNamespaces? ToV1(V1alpha1InstancePermissionNamespaces? source) => source is null ? null : new V1InstancePermissionNamespaces
        {
            From = ToV1(source.From),
            Selector = source.Selector,
        };

        /// <summary>
        /// Maps a <see cref="V1InstancePermissionNamespaces"/> to a <see cref="V1alpha1InstancePermissionNamespaces"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstancePermissionNamespaces? ToV1alpha1(V1InstancePermissionNamespaces? source) => source is null ? null : new V1alpha1InstancePermissionNamespaces
        {
            From = ToV1alpha1(source.From),
            Selector = source.Selector,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstancePermissionNamespaceFrom"/> to a <see cref="V1InstancePermissionNamespaceFrom"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1InstancePermissionNamespaceFrom ToV1(V1alpha1InstancePermissionNamespaceFrom source) => source switch
        {
            V1alpha1InstancePermissionNamespaceFrom.All => V1InstancePermissionNamespaceFrom.All,
            V1alpha1InstancePermissionNamespaceFrom.Selector => V1InstancePermissionNamespaceFrom.Selector,
            V1alpha1InstancePermissionNamespaceFrom.Same => V1InstancePermissionNamespaceFrom.Same,
            V1alpha1InstancePermissionNamespaceFrom.None => V1InstancePermissionNamespaceFrom.None,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstancePermissionNamespaceFrom"/> to a <see cref="V1InstancePermissionNamespaceFrom"/>, keeping <c>null</c>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1InstancePermissionNamespaceFrom? ToV1(V1alpha1InstancePermissionNamespaceFrom? source) => source is { } value ? ToV1(value) : null;

        /// <summary>
        /// Maps a <see cref="V1InstancePermissionNamespaceFrom"/> to a <see cref="V1alpha1InstancePermissionNamespaceFrom"/>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1alpha1InstancePermissionNamespaceFrom ToV1alpha1(V1InstancePermissionNamespaceFrom source) => source switch
        {
            V1InstancePermissionNamespaceFrom.All => V1alpha1InstancePermissionNamespaceFrom.All,
            V1InstancePermissionNamespaceFrom.Selector => V1alpha1InstancePermissionNamespaceFrom.Selector,
            V1InstancePermissionNamespaceFrom.Same => V1alpha1InstancePermissionNamespaceFrom.Same,
            V1InstancePermissionNamespaceFrom.None => V1alpha1InstancePermissionNamespaceFrom.None,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
        };

        /// <summary>
        /// Maps a <see cref="V1InstancePermissionNamespaceFrom"/> to a <see cref="V1alpha1InstancePermissionNamespaceFrom"/>, keeping <c>null</c>.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static V1alpha1InstancePermissionNamespaceFrom? ToV1alpha1(V1InstancePermissionNamespaceFrom? source) => source is { } value ? ToV1alpha1(value) : null;

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceDeploymentSpec"/> to a <see cref="V1InstanceDeploymentSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceDeploymentSpec? ToV1(V1alpha1InstanceDeploymentSpec? source) => source is null ? null : new V1InstanceDeploymentSpec
        {
            Endpoint = source.Endpoint,
            LoginSecretRef = source.LoginSecretRef,
            TokenSecretRef = source.TokenSecretRef,
            Annotations = source.Annotations,
            Labels = source.Labels,
            Affinity = source.Affinity,
            NodeSelector = source.NodeSelector,
            Resources = source.Resources,
            RestartPolicy = source.RestartPolicy,
            ServiceAccountName = source.ServiceAccountName,
            TerminationGracePeriodSeconds = source.TerminationGracePeriodSeconds,
            Tolerations = source.Tolerations,
            TopologySpreadConstraints = source.TopologySpreadConstraints,
            ImagePullSecrets = source.ImagePullSecrets,
            Env = source.Env,
            EnvFrom = source.EnvFrom,
            Image = source.Image,
            ImagePullPolicy = source.ImagePullPolicy,
            LivenessProbe = source.LivenessProbe,
            ReadinessProbe = source.ReadinessProbe,
            StartupProbe = source.StartupProbe,
            Service = ToV1(source.Service),
            Persistence = ToV1(source.Persistence),
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceDeploymentSpec"/> to a <see cref="V1alpha1InstanceDeploymentSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceDeploymentSpec? ToV1alpha1(V1InstanceDeploymentSpec? source) => source is null ? null : new V1alpha1InstanceDeploymentSpec
        {
            Endpoint = source.Endpoint,
            LoginSecretRef = source.LoginSecretRef,
            TokenSecretRef = source.TokenSecretRef,
            Annotations = source.Annotations,
            Labels = source.Labels,
            Affinity = source.Affinity,
            NodeSelector = source.NodeSelector,
            Resources = source.Resources,
            RestartPolicy = source.RestartPolicy,
            ServiceAccountName = source.ServiceAccountName,
            TerminationGracePeriodSeconds = source.TerminationGracePeriodSeconds,
            Tolerations = source.Tolerations,
            TopologySpreadConstraints = source.TopologySpreadConstraints,
            ImagePullSecrets = source.ImagePullSecrets,
            Env = source.Env,
            EnvFrom = source.EnvFrom,
            Image = source.Image,
            ImagePullPolicy = source.ImagePullPolicy,
            LivenessProbe = source.LivenessProbe,
            ReadinessProbe = source.ReadinessProbe,
            StartupProbe = source.StartupProbe,
            Service = ToV1alpha1(source.Service),
            Persistence = ToV1alpha1(source.Persistence),
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceDeploymentPersistenceSpec"/> to a <see cref="V1InstanceDeploymentPersistenceSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceDeploymentPersistenceSpec? ToV1(V1alpha1InstanceDeploymentPersistenceSpec? source) => source is null ? null : new V1InstanceDeploymentPersistenceSpec
        {
            StorageClassName = source.StorageClassName,
            Capacity = source.Capacity,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceDeploymentPersistenceSpec"/> to a <see cref="V1alpha1InstanceDeploymentPersistenceSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceDeploymentPersistenceSpec? ToV1alpha1(V1InstanceDeploymentPersistenceSpec? source) => source is null ? null : new V1alpha1InstanceDeploymentPersistenceSpec
        {
            StorageClassName = source.StorageClassName,
            Capacity = source.Capacity,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceDeploymentServiceSpec"/> to a <see cref="V1InstanceDeploymentServiceSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceDeploymentServiceSpec? ToV1(V1alpha1InstanceDeploymentServiceSpec? source) => source is null ? null : new V1InstanceDeploymentServiceSpec
        {
            Name = source.Name,
            Annotations = source.Annotations,
            Labels = source.Labels,
            Type = source.Type,
            ClusterIP = source.ClusterIP,
            ClusterIPs = source.ClusterIPs,
            ExternalIPs = source.ExternalIPs,
            ExternalName = source.ExternalName,
            ExternalTrafficPolicy = source.ExternalTrafficPolicy,
            InternalTrafficPolicy = source.InternalTrafficPolicy,
            IpFamilies = source.IpFamilies,
            IpFamilyPolicy = source.IpFamilyPolicy,
            LoadBalancerClass = source.LoadBalancerClass,
            LoadBalancerIP = source.LoadBalancerIP,
            LoadBalancerSourceRanges = source.LoadBalancerSourceRanges,
            PublishNotReadyAddresses = source.PublishNotReadyAddresses,
            SessionAffinity = source.SessionAffinity,
            SessionAffinityConfig = source.SessionAffinityConfig,
            TrafficDistribution = source.TrafficDistribution,
            Port = source.Port,
            NodePort = source.NodePort,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceDeploymentServiceSpec"/> to a <see cref="V1alpha1InstanceDeploymentServiceSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceDeploymentServiceSpec? ToV1alpha1(V1InstanceDeploymentServiceSpec? source) => source is null ? null : new V1alpha1InstanceDeploymentServiceSpec
        {
            Name = source.Name,
            Annotations = source.Annotations,
            Labels = source.Labels,
            Type = source.Type,
            ClusterIP = source.ClusterIP,
            ClusterIPs = source.ClusterIPs,
            ExternalIPs = source.ExternalIPs,
            ExternalName = source.ExternalName,
            ExternalTrafficPolicy = source.ExternalTrafficPolicy,
            InternalTrafficPolicy = source.InternalTrafficPolicy,
            IpFamilies = source.IpFamilies,
            IpFamilyPolicy = source.IpFamilyPolicy,
            LoadBalancerClass = source.LoadBalancerClass,
            LoadBalancerIP = source.LoadBalancerIP,
            LoadBalancerSourceRanges = source.LoadBalancerSourceRanges,
            PublishNotReadyAddresses = source.PublishNotReadyAddresses,
            SessionAffinity = source.SessionAffinity,
            SessionAffinityConfig = source.SessionAffinityConfig,
            TrafficDistribution = source.TrafficDistribution,
            Port = source.Port,
            NodePort = source.NodePort,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceRemoteSpec"/> to a <see cref="V1InstanceRemoteSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceRemoteSpec? ToV1(V1alpha1InstanceRemoteSpec? source) => source is null ? null : new V1InstanceRemoteSpec
        {
            Endpoint = source.Endpoint,
            Authentication = source.Authentication?.Select(i => ToV1(i)).ToArray(),
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceRemoteSpec"/> to a <see cref="V1alpha1InstanceRemoteSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceRemoteSpec? ToV1alpha1(V1InstanceRemoteSpec? source) => source is null ? null : new V1alpha1InstanceRemoteSpec
        {
            Endpoint = source.Endpoint,
            Authentication = source.Authentication?.Select(i => ToV1alpha1(i)).ToArray(),
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceRemoteAuthenticationSpec"/> to a <see cref="V1InstanceRemoteAuthenticationSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceRemoteAuthenticationSpec? ToV1(V1alpha1InstanceRemoteAuthenticationSpec? source) => source is null ? null : new V1InstanceRemoteAuthenticationSpec
        {
            Token = ToV1(source.Token),
            Login = ToV1(source.Login),
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceRemoteAuthenticationSpec"/> to a <see cref="V1alpha1InstanceRemoteAuthenticationSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceRemoteAuthenticationSpec? ToV1alpha1(V1InstanceRemoteAuthenticationSpec? source) => source is null ? null : new V1alpha1InstanceRemoteAuthenticationSpec
        {
            Token = ToV1alpha1(source.Token),
            Login = ToV1alpha1(source.Login),
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceLoginRemoteAuthenticationSpec"/> to a <see cref="V1InstanceLoginRemoteAuthenticationSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceLoginRemoteAuthenticationSpec? ToV1(V1alpha1InstanceLoginRemoteAuthenticationSpec? source) => source is null ? null : new V1InstanceLoginRemoteAuthenticationSpec
        {
            SecretRef = source.SecretRef,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceLoginRemoteAuthenticationSpec"/> to a <see cref="V1alpha1InstanceLoginRemoteAuthenticationSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceLoginRemoteAuthenticationSpec? ToV1alpha1(V1InstanceLoginRemoteAuthenticationSpec? source) => source is null ? null : new V1alpha1InstanceLoginRemoteAuthenticationSpec
        {
            SecretRef = source.SecretRef,
        };

        /// <summary>
        /// Maps a <see cref="V1alpha1InstanceTokenRemoteAuthenticationSpec"/> to a <see cref="V1InstanceTokenRemoteAuthenticationSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1InstanceTokenRemoteAuthenticationSpec? ToV1(V1alpha1InstanceTokenRemoteAuthenticationSpec? source) => source is null ? null : new V1InstanceTokenRemoteAuthenticationSpec
        {
            SecretRef = source.SecretRef,
        };

        /// <summary>
        /// Maps a <see cref="V1InstanceTokenRemoteAuthenticationSpec"/> to a <see cref="V1alpha1InstanceTokenRemoteAuthenticationSpec"/>, field by field.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        [return: NotNullIfNotNull(nameof(source))]
        public static V1alpha1InstanceTokenRemoteAuthenticationSpec? ToV1alpha1(V1InstanceTokenRemoteAuthenticationSpec? source) => source is null ? null : new V1alpha1InstanceTokenRemoteAuthenticationSpec
        {
            SecretRef = source.SecretRef,
        };

        /// <summary>
        /// Rewrites a duration from how v1alpha1 status shows it, as a .NET <see cref="TimeSpan"/> such as
        /// <c>00:05:00</c>, to how v1 shows it, such as <c>5m0s</c>. Text that is not a time span is kept as it is.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static string? DurationToV1(string? source)
        {
            return source is not null && TimeSpan.TryParseExact(source, "c", CultureInfo.InvariantCulture, out var value) ? Durations.Format(value) : source;
        }

        /// <summary>
        /// Rewrites a duration from how v1 status shows it, such as <c>5m0s</c>, to how v1alpha1 shows it, as a .NET
        /// <see cref="TimeSpan"/> such as <c>00:05:00</c>. Text that is not a duration is kept as it is.
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static string? DurationToV1alpha1(string? source)
        {
            return source is not null && Durations.TryParse(source, out var value) ? value.ToString("c", CultureInfo.InvariantCulture) : source;
        }

    }

}
