using System.Collections.Generic;
using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceDeploymentServiceSpec"/>, frozen as released.
    /// Describes the Service through which a deployed instance of Seq is reached.
    /// </summary>
    public class V1alpha1InstanceDeploymentServiceSpec
    {

        /// <summary>
        /// Name of the Service. Defaults to the Instance's name.
        /// </summary>
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        /// <summary>
        /// Annotations added to the Service.
        /// </summary>
        [JsonPropertyName("annotations")]
        public IDictionary<string, string>? Annotations { get; set; }

        /// <summary>
        /// Labels added to the Service.
        /// </summary>
        [JsonPropertyName("labels")]
        public IDictionary<string, string>? Labels { get; set; }

        /// <summary>
        /// Type of the Service. Defaults to <c>ClusterIP</c>.
        /// </summary>
        [JsonPropertyName("type")]
        public string? Type { get; set; }

        /// <summary>
        /// Cluster IP of the Service. Left empty when unset, so Kubernetes assigns one.
        /// </summary>
        [JsonPropertyName("clusterIP")]
        public string? ClusterIP { get; set; }

        /// <summary>
        /// Cluster IPs of the Service.
        /// </summary>
        [JsonPropertyName("clusterIPs")]
        public IList<string>? ClusterIPs { get; set; }

        /// <summary>
        /// External IPs of the Service.
        /// </summary>
        [JsonPropertyName("externalIPs")]
        public IList<string>? ExternalIPs { get; set; }

        /// <summary>
        /// External name of the Service.
        /// </summary>
        [JsonPropertyName("externalName")]
        public string? ExternalName { get; set; }

        /// <summary>
        /// External traffic policy of the Service.
        /// </summary>
        [JsonPropertyName("externalTrafficPolicy")]
        public string? ExternalTrafficPolicy { get; set; }

        /// <summary>
        /// Internal traffic policy of the Service.
        /// </summary>
        [JsonPropertyName("internalTrafficPolicy")]
        public string? InternalTrafficPolicy { get; set; }

        /// <summary>
        /// IP families of the Service.
        /// </summary>
        [JsonPropertyName("ipFamilies")]
        public IList<string>? IpFamilies { get; set; }

        /// <summary>
        /// IP family policy of the Service.
        /// </summary>
        [JsonPropertyName("ipFamilyPolicy")]
        public string? IpFamilyPolicy { get; set; }

        /// <summary>
        /// Load balancer class of the Service.
        /// </summary>
        [JsonPropertyName("loadBalancerClass")]
        public string? LoadBalancerClass { get; set; }

        /// <summary>
        /// Load balancer IP of the Service.
        /// </summary>
        [JsonPropertyName("loadBalancerIP")]
        public string? LoadBalancerIP { get; set; }

        /// <summary>
        /// Source ranges allowed through the load balancer of the Service.
        /// </summary>
        [JsonPropertyName("loadBalancerSourceRanges")]
        public IList<string>? LoadBalancerSourceRanges { get; set; }

        /// <summary>
        /// Whether the Service publishes the address of the Seq pod before it is ready.
        /// </summary>
        [JsonPropertyName("publishNotReadyAddresses")]
        public bool? PublishNotReadyAddresses { get; set; }

        /// <summary>
        /// Session affinity of the Service.
        /// </summary>
        [JsonPropertyName("sessionAffinity")]
        public string? SessionAffinity { get; set; }

        /// <summary>
        /// Session affinity configuration of the Service.
        /// </summary>
        [JsonPropertyName("sessionAffinityConfig")]
        public V1SessionAffinityConfig? SessionAffinityConfig { get; set; }

        /// <summary>
        /// Traffic distribution of the Service.
        /// </summary>
        [JsonPropertyName("trafficDistribution")]
        public string? TrafficDistribution { get; set; }

        /// <summary>
        /// Port of the Service. Defaults to 80.
        /// </summary>
        [JsonPropertyName("port")]
        public int? Port { get; set; }

        /// <summary>
        /// Node port of the Service, for a Service type that has one.
        /// </summary>
        [JsonPropertyName("nodePort")]
        public int? NodePort { get; set; }

    }

}
