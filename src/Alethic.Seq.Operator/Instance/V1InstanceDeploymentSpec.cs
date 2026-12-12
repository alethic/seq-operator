using System.Collections.Generic;
using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// Describes how to deploy a new instance of Seq.
    /// </summary>
    public class V1InstanceDeploymentSpec
    {

        /// <summary>
        /// Alternate endpoint to connect to deployment instance.
        /// </summary>
        [JsonPropertyName("endpoint")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Endpoint { get; set; }

        /// <summary>
        /// The address people reach Seq at, such as its public URL, which Seq uses in the links it builds and for
        /// sign-in redirects. Defaults to the Service's address in the cluster.
        /// </summary>
        [JsonPropertyName("canonicalUri")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? CanonicalUri { get; set; }

        /// <summary>
        /// Secret to use for the 'admin' login.
        /// </summary>
        [JsonPropertyName("loginSecretRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SecretReference? LoginSecretRef { get; set; }

        /// <summary>
        /// Secret to use for the generated management token.
        /// </summary>
        [JsonPropertyName("tokenSecretRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SecretReference? TokenSecretRef { get; set; }

        /// <summary>
        /// Annotations added to each object the operator deploys for the Instance.
        /// </summary>
        [JsonPropertyName("annotations")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string>? Annotations { get; set; }

        /// <summary>
        /// Labels added to each object the operator deploys for the Instance.
        /// </summary>
        [JsonPropertyName("labels")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string>? Labels { get; set; }

        /// <summary>
        /// Affinity of the Seq pod.
        /// </summary>
        [JsonPropertyName("affinity")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1Affinity? Affinity { get; set; }

        /// <summary>
        /// Node selector of the Seq pod.
        /// </summary>
        [JsonPropertyName("nodeSelector")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string>? NodeSelector { get; set; }

        /// <summary>
        /// Compute resources of the Seq container.
        /// </summary>
        [JsonPropertyName("resources")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1ResourceRequirements? Resources { get; set; }

        /// <summary>
        /// Restart policy of the Seq pod. Defaults to <c>Always</c>.
        /// </summary>
        [JsonPropertyName("restartPolicy")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? RestartPolicy { get; set; }

        /// <summary>
        /// Name of the ServiceAccount the operator creates for the Seq pod. Defaults to the Instance's name followed
        /// by <c>-server</c>.
        /// </summary>
        [JsonPropertyName("serviceAccountName")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ServiceAccountName { get; set; }

        /// <summary>
        /// Annotations added to the ServiceAccount the operator creates for the Seq pod, such as those a workload
        /// identity implementation reads to tie the ServiceAccount to an identity.
        /// </summary>
        [JsonPropertyName("serviceAccountAnnotations")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string>? ServiceAccountAnnotations { get; set; }

        /// <summary>
        /// Labels added to the Seq pod only. They can't replace the labels the operator selects the pod by.
        /// </summary>
        [JsonPropertyName("podLabels")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string>? PodLabels { get; set; }

        /// <summary>
        /// Annotations added to the Seq pod only.
        /// </summary>
        [JsonPropertyName("podAnnotations")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IDictionary<string, string>? PodAnnotations { get; set; }

        /// <summary>
        /// Termination grace period of the Seq pod, in seconds.
        /// </summary>
        [JsonPropertyName("terminationGracePeriodSeconds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? TerminationGracePeriodSeconds { get; set; }

        /// <summary>
        /// Tolerations of the Seq pod.
        /// </summary>
        [JsonPropertyName("tolerations")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1Toleration>? Tolerations { get; set; }

        /// <summary>
        /// Topology spread constraints of the Seq pod.
        /// </summary>
        [JsonPropertyName("topologySpreadConstraints")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1TopologySpreadConstraint>? TopologySpreadConstraints { get; set; }

        /// <summary>
        /// Secrets used to pull the Seq image.
        /// </summary>
        [JsonPropertyName("imagePullSecrets")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1LocalObjectReference>? ImagePullSecrets { get; set; }

        /// <summary>
        /// Environment variables of the Seq container, added after those the operator sets.
        /// </summary>
        [JsonPropertyName("env")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1EnvVar>? Env { get; set; }

        /// <summary>
        /// Sources of environment variables of the Seq container.
        /// </summary>
        [JsonPropertyName("envFrom")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<V1EnvFromSource>? EnvFrom { get; set; }

        /// <summary>
        /// The Seq image. Defaults to the operator's default image.
        /// </summary>
        [JsonPropertyName("image")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Image { get; set; }

        /// <summary>
        /// Pull policy of the Seq image. Defaults to <c>IfNotPresent</c>.
        /// </summary>
        [JsonPropertyName("imagePullPolicy")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ImagePullPolicy { get; set; }

        /// <summary>
        /// Liveness probe for the Seq container. Replaces the operator's own probe entirely when set; leave it unset
        /// to keep the default.
        /// </summary>
        /// <remarks>
        /// Seq answers <c>/health</c> from the same thread pool that serves ingestion, so on a busy or CPU-starved
        /// instance the response can take seconds. The default probe is deliberately conservative rather than
        /// generous, and a deployment that knows its own load may need to say so.
        /// </remarks>
        [JsonPropertyName("livenessProbe")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1Probe? LivenessProbe { get; set; }

        /// <summary>
        /// Readiness probe for the Seq container. Replaces the operator's own probe entirely when set; leave it unset
        /// to keep the default.
        /// </summary>
        [JsonPropertyName("readinessProbe")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1Probe? ReadinessProbe { get; set; }

        /// <summary>
        /// Startup probe for the Seq container. Replaces the operator's own probe entirely when set; leave it unset
        /// to keep the default.
        /// </summary>
        /// <remarks>
        /// While a startup probe is running the liveness and readiness probes are held off, so this is the one that
        /// governs how long a cold instance is given — a large store replaying on first boot is the case to size for.
        /// </remarks>
        [JsonPropertyName("startupProbe")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1Probe? StartupProbe { get; set; }

        /// <summary>
        /// Security context of the Seq container. Replaces the operator's default, which runs Seq as root so that it
        /// can use a data volume created by an earlier version, entirely when set.
        /// </summary>
        [JsonPropertyName("securityContext")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SecurityContext? SecurityContext { get; set; }

        /// <summary>
        /// Security context of the Seq pod. Unset by default.
        /// </summary>
        [JsonPropertyName("podSecurityContext")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1PodSecurityContext? PodSecurityContext { get; set; }

        /// <summary>
        /// The Service through which Seq is reached.
        /// </summary>
        [JsonPropertyName("service")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1InstanceDeploymentServiceSpec? Service { get; set; }

        /// <summary>
        /// The volume holding Seq's data.
        /// </summary>
        [JsonPropertyName("persistence")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1InstanceDeploymentPersistenceSpec? Persistence { get; set; }

    }

}
