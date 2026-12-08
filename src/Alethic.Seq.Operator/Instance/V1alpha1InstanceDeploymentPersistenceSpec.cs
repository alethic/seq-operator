using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.Instance
{

    /// <summary>
    /// The v1alpha1 form of <see cref="V1InstanceDeploymentPersistenceSpec"/>, frozen as released.
    /// Describes the volume holding the data of a deployed instance of Seq.
    /// </summary>
    public class V1alpha1InstanceDeploymentPersistenceSpec
    {

        /// <summary>
        /// Storage class of Seq's data volume. Applied only when the StatefulSet is created.
        /// </summary>
        [JsonPropertyName("storageClassName")]
        public string? StorageClassName { get; set; }

        /// <summary>
        /// Capacity of Seq's data volume, such as <c>32Gi</c>. Defaults to
        /// <see cref="DataVolumeCapacity.DefaultCapacity"/>. A larger capacity given later grows the volume; a smaller
        /// one can't be applied.
        /// </summary>
        [JsonPropertyName("capacity")]
        public string? Capacity { get; set; }

    }

}
