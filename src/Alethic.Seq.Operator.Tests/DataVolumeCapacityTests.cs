using System.Collections.Generic;

using Alethic.Seq.Operator.Instance;

using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// A StatefulSet's volume claim template can't change once the set exists, so a capacity raised on the Instance is
    /// applied to the data volume's claim instead, and only ever upwards.
    /// </summary>
    [TestClass]
    public class DataVolumeCapacityTests
    {

        static InstanceDeploymentSpec Deployment(string? capacity) => new()
        {
            Persistence = capacity is null ? null : new InstanceDeploymentPersistenceSpec() { Capacity = capacity },
        };

        static V1PersistentVolumeClaim Claim(string? storage) => new()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq-data-seq-server-0" },
            Spec = new V1PersistentVolumeClaimSpec()
            {
                Resources = new V1VolumeResourceRequirements()
                {
                    Requests = storage is null ? null : new Dictionary<string, ResourceQuantity>() { ["storage"] = new ResourceQuantity(storage) },
                },
            },
        };

        [TestMethod]
        public void DefaultsTo32Gi()
        {
            Assert.AreEqual(new ResourceQuantity("32Gi").ToDecimal(), DataVolumeCapacity.Desired(Deployment(null)).ToDecimal());
            Assert.AreEqual(new ResourceQuantity("100Gi").ToDecimal(), DataVolumeCapacity.Desired(Deployment("100Gi")).ToDecimal());
        }

        [TestMethod]
        public void GrowsAClaimToALargerCapacity()
        {
            var claim = Claim("32Gi");
            Assert.IsTrue(DataVolumeCapacity.Grow(claim, new ResourceQuantity("64Gi")));
            Assert.AreEqual(new ResourceQuantity("64Gi").ToDecimal(), DataVolumeCapacity.Requested(claim)!.ToDecimal());
        }

        [TestMethod]
        public void ComparesQuantitiesNotStrings()
        {
            // 1Ti is larger than 500Gi, though it sorts before it as text; 32768Mi is 32Gi written another way
            Assert.IsTrue(DataVolumeCapacity.Grow(Claim("500Gi"), new ResourceQuantity("1Ti")));
            Assert.IsFalse(DataVolumeCapacity.Grow(Claim("32Gi"), new ResourceQuantity("32768Mi")));
        }

        [TestMethod]
        public void LeavesAClaimAtTheSameCapacity()
        {
            var claim = Claim("32Gi");
            Assert.IsFalse(DataVolumeCapacity.Grow(claim, new ResourceQuantity("32Gi")));
            Assert.IsFalse(DataVolumeCapacity.IsShrink(claim, new ResourceQuantity("32Gi")));
        }

        [TestMethod]
        public void NeverShrinksAClaim()
        {
            var claim = Claim("64Gi");
            Assert.IsFalse(DataVolumeCapacity.Grow(claim, new ResourceQuantity("32Gi")));
            Assert.IsTrue(DataVolumeCapacity.IsShrink(claim, new ResourceQuantity("32Gi")));
            Assert.AreEqual(new ResourceQuantity("64Gi").ToDecimal(), DataVolumeCapacity.Requested(claim)!.ToDecimal());
        }

        [TestMethod]
        public void SetsARequestOnAClaimWithoutOne()
        {
            var claim = Claim(null);
            Assert.IsFalse(DataVolumeCapacity.IsShrink(claim, new ResourceQuantity("32Gi")));
            Assert.IsTrue(DataVolumeCapacity.Grow(claim, new ResourceQuantity("32Gi")));
            Assert.AreEqual(new ResourceQuantity("32Gi").ToDecimal(), DataVolumeCapacity.Requested(claim)!.ToDecimal());
        }

    }

}
