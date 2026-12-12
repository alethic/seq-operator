using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.Options;
using Alethic.Seq.Operator.Signals;

using k8s;
using k8s.Models;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the StatefulSet and Service the operator deploys Seq with.
    /// </summary>
    [TestClass]
    public class InstanceDeploymentTests
    {

        /// <summary>
        /// Builds the <c>logging/seq</c> Instance.
        /// </summary>
        static V1Instance Instance() => new V1Instance()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq", Uid = "6a4c2f9e-0000-4000-8000-000000000001" },
        }.Initialize();

        /// <summary>
        /// Builds a controller that never reaches Kubernetes.
        /// </summary>
        static V1InstanceController Controller(string clusterDomain = "cluster.local")
        {
            var kube = FakeKubernetesClient.Create();
            var cache = new MemoryCache(new MemoryCacheOptions());
            return new V1InstanceController(kube, cache, new LookupService(kube, cache), Microsoft.Extensions.Options.Options.Create(new OperatorOptions() { ClusterDomain = clusterDomain }), NullLogger<V1InstanceController>.Instance);
        }

        /// <summary>
        /// Builds a login Secret holding the given values.
        /// </summary>
        static V1Secret LoginSecret(params (string Key, string Value)[] values) => new V1Secret()
        {
            Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq-operator-login" },
            Data = values.ToDictionary(i => i.Key, i => Encoding.UTF8.GetBytes(i.Value)),
        };

        /// <summary>
        /// Builds the StatefulSet for the given deployment.
        /// </summary>
        static V1Container Container(V1InstanceController controller, V1InstanceDeploymentSpec deployment, V1Secret? secret = null, Action<V1PodSpec>? inspect = null)
        {
            var service = V1InstanceController.ApplyDeploymentService(Instance(), deployment, new V1Service() { Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq" } });
            var set = controller.ApplyDeploymentStatefulSet(
                Instance(),
                deployment,
                new V1StatefulSet() { Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq-server" } },
                secret ?? LoginSecret(("username", "admin"), ("password", "p"), ("firstRun", "f")),
                new V1ServiceAccount() { Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq-server" } },
                service);

            inspect?.Invoke(set.Spec.Template.Spec);
            return set.Spec.Template.Spec.Containers.Single(i => i.Name == "seq");
        }

        /// <summary>
        /// Gets the value of an environment variable of the container.
        /// </summary>
        static string? Env(V1Container container, string name) => container.Env.SingleOrDefault(i => i.Name == name)?.Value;

        /// <summary>
        /// Seq listens on an unprivileged port, so it needs no capability to bind it.
        /// </summary>
        [TestMethod]
        public void ListensOnAnUnprivilegedPort()
        {
            var container = Container(Controller(), new V1InstanceDeploymentSpec());

            Assert.AreEqual(8080, container.Ports.Single(i => i.Name == "ui").ContainerPort);
            Assert.AreEqual(5341, container.Ports.Single(i => i.Name == "ingestion").ContainerPort);
            Assert.AreEqual("http://localhost:8080,http://localhost:5341", Env(container, "SEQ_API_LISTENURIS"));
            Assert.IsNull(container.SecurityContext.Capabilities);
        }

        /// <summary>
        /// Without a security context in the spec, Seq keeps running as root, so volumes created before can still be
        /// written; the pod has no security context.
        /// </summary>
        [TestMethod]
        public void RunsAsRootByDefault()
        {
            V1PodSecurityContext? pod = null;
            var container = Container(Controller(), new V1InstanceDeploymentSpec(), inspect: i => pod = i.SecurityContext);

            Assert.AreEqual(0L, container.SecurityContext.RunAsUser);
            Assert.IsNull(pod);
        }

        /// <summary>
        /// Security contexts in the spec replace the defaults entirely.
        /// </summary>
        [TestMethod]
        public void UsesTheSecurityContextsGiven()
        {
            var deployment = new V1InstanceDeploymentSpec()
            {
                SecurityContext = new V1SecurityContext() { AllowPrivilegeEscalation = false, Capabilities = new V1Capabilities() { Drop = ["ALL"] } },
                PodSecurityContext = new V1PodSecurityContext() { RunAsNonRoot = true, RunAsUser = 1000, FsGroup = 1000 },
            };

            V1PodSecurityContext? pod = null;
            var container = Container(Controller(), deployment, inspect: i => pod = i.SecurityContext);

            Assert.AreSame(deployment.SecurityContext, container.SecurityContext);
            Assert.IsNull(container.SecurityContext.RunAsUser);
            Assert.AreSame(deployment.PodSecurityContext, pod);
        }

        /// <summary>
        /// Seq's canonical address uses the Service's port and the configured cluster domain.
        /// </summary>
        [TestMethod]
        public void CanonicalUriUsesTheServicePortAndClusterDomain()
        {
            var container = Container(Controller("example.internal"), new V1InstanceDeploymentSpec() { Service = new V1InstanceDeploymentServiceSpec() { Port = 5380 } });

            Assert.AreEqual("http://seq.logging.svc.example.internal:5380/", Env(container, "SEQ_API_CANONICALURI"));
        }

        /// <summary>
        /// A canonical URI given on the deployment replaces the Service's address.
        /// </summary>
        [TestMethod]
        public void CanonicalUriIsTheOneGiven()
        {
            var container = Container(Controller(), new V1InstanceDeploymentSpec() { CanonicalUri = "https://seq.example.com/" });

            Assert.AreEqual("https://seq.example.com/", Env(container, "SEQ_API_CANONICALURI"));
            Assert.AreEqual(1, container.Env.Count(i => i.Name == "SEQ_API_CANONICALURI"));
        }

        /// <summary>
        /// Workload identity projects the ServiceAccount's token for Entra ID's audience, for an hour, and names its file
        /// in <c>AZURE_FEDERATED_TOKEN_FILE</c>.
        /// </summary>
        [TestMethod]
        public void WorkloadIdentityProjectsTheToken()
        {
            V1PodSpec? pod = null;
            var container = Container(Controller(), new V1InstanceDeploymentSpec() { WorkloadIdentity = new V1InstanceDeploymentWorkloadIdentitySpec() }, inspect: i => pod = i);

            var volume = pod!.Volumes.Single(i => i.Name == "workload-identity-token");
            var token = volume.Projected.Sources.Single().ServiceAccountToken;
            Assert.AreEqual("api://AzureADTokenExchange", token.Audience);
            Assert.AreEqual(3600, token.ExpirationSeconds);
            Assert.AreEqual("azure-identity-token", token.Path);

            var mount = container.VolumeMounts.Single(i => i.Name == "workload-identity-token");
            Assert.AreEqual("/var/run/secrets/azure/tokens", mount.MountPath);
            Assert.IsTrue(mount.ReadOnlyProperty);

            Assert.AreEqual("/var/run/secrets/azure/tokens/azure-identity-token", Env(container, "AZURE_FEDERATED_TOKEN_FILE"));
        }

        /// <summary>
        /// The audience and lifetime of the token are the ones given.
        /// </summary>
        [TestMethod]
        public void WorkloadIdentityTakesTheAudienceAndLifetimeGiven()
        {
            V1PodSpec? pod = null;
            Container(Controller(), new V1InstanceDeploymentSpec() { WorkloadIdentity = new V1InstanceDeploymentWorkloadIdentitySpec() { Audience = "sts.example.com", ExpirationSeconds = 7200 } }, inspect: i => pod = i);

            var token = pod!.Volumes.Single().Projected.Sources.Single().ServiceAccountToken;
            Assert.AreEqual("sts.example.com", token.Audience);
            Assert.AreEqual(7200, token.ExpirationSeconds);
        }

        /// <summary>
        /// Without workload identity, the pod has no token volume and no <c>AZURE_FEDERATED_TOKEN_FILE</c>.
        /// </summary>
        [TestMethod]
        public void NoWorkloadIdentityNoToken()
        {
            V1PodSpec? pod = null;
            var container = Container(Controller(), new V1InstanceDeploymentSpec(), inspect: i => pod = i);

            Assert.IsNull(pod!.Volumes);
            Assert.IsFalse(container.VolumeMounts.Any(i => i.Name == "workload-identity-token"));
            Assert.IsNull(Env(container, "AZURE_FEDERATED_TOKEN_FILE"));
        }

        /// <summary>
        /// Applying workload identity again keeps one token volume, and taking it away removes the volume, its mount
        /// and the variable.
        /// </summary>
        [TestMethod]
        public void WorkloadIdentityIsReappliedAndRemoved()
        {
            var controller = Controller();
            var instance = Instance();
            var service = V1InstanceController.ApplyDeploymentService(instance, new V1InstanceDeploymentSpec(), new V1Service() { Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq" } });
            var secret = LoginSecret(("username", "admin"), ("password", "p"), ("firstRun", "f"));
            var account = new V1ServiceAccount() { Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq-server" } };
            var set = new V1StatefulSet() { Metadata = new V1ObjectMeta() { NamespaceProperty = "logging", Name = "seq-server" } };
            var withIdentity = new V1InstanceDeploymentSpec() { WorkloadIdentity = new V1InstanceDeploymentWorkloadIdentitySpec() };

            controller.ApplyDeploymentStatefulSet(instance, withIdentity, set, secret, account, service);
            controller.ApplyDeploymentStatefulSet(instance, withIdentity, set, secret, account, service);
            Assert.AreEqual(1, set.Spec.Template.Spec.Volumes.Count(i => i.Name == "workload-identity-token"));

            controller.ApplyDeploymentStatefulSet(instance, new V1InstanceDeploymentSpec(), set, secret, account, service);
            var container = set.Spec.Template.Spec.Containers.Single(i => i.Name == "seq");
            Assert.IsNull(set.Spec.Template.Spec.Volumes);
            Assert.IsFalse(container.VolumeMounts.Any(i => i.Name == "workload-identity-token"));
            Assert.IsNull(Env(container, "AZURE_FEDERATED_TOKEN_FILE"));
        }

        /// <summary>
        /// The Service's port, whatever it is, leads to the container's UI port.
        /// </summary>
        [TestMethod]
        public void ServiceTargetsTheUiPort()
        {
            var service = V1InstanceController.ApplyDeploymentService(Instance(), new V1InstanceDeploymentSpec() { Service = new V1InstanceDeploymentServiceSpec() { Port = 5380 } }, new V1Service());

            var port = service.Spec.Ports.Single();
            Assert.AreEqual(5380, port.Port);
            Assert.AreEqual("ui", port.TargetPort.Value);
        }

        /// <summary>
        /// The first-run password sets Seq's admin password on an empty volume.
        /// </summary>
        [TestMethod]
        public void HashesTheFirstRunPassword()
        {
            var controller = Controller();
            var container = Container(controller, new V1InstanceDeploymentSpec(), LoginSecret(("username", "admin"), ("password", "p"), ("firstRun", "f")));

            Assert.AreEqual(controller.CalculatePasswordHash(Instance(), "f"), Env(container, "SEQ_FIRSTRUN_ADMINPASSWORDHASH"));
        }

        /// <summary>
        /// A Secret the user supplied without a first-run password sets Seq up with its password, rather than leaving
        /// Seq with none, which it refuses to start without.
        /// </summary>
        [TestMethod]
        public void HashesThePasswordWithoutAFirstRunPassword()
        {
            var controller = Controller();
            var container = Container(controller, new V1InstanceDeploymentSpec(), LoginSecret(("username", "admin"), ("password", "p")));

            Assert.AreEqual(controller.CalculatePasswordHash(Instance(), "p"), Env(container, "SEQ_FIRSTRUN_ADMINPASSWORDHASH"));
        }

        /// <summary>
        /// Builds a Signal referencing the given Instance, being deleted or not, held by the given finalizers.
        /// </summary>
        static V1Signal Signal(string ns, V1InstanceReference? instanceRef, bool deleting, params string[] finalizers) => new V1Signal()
        {
            Metadata = new V1ObjectMeta()
            {
                NamespaceProperty = ns,
                Name = "errors",
                DeletionTimestamp = deleting ? DateTime.UtcNow : null,
                Finalizers = finalizers.ToList(),
            },
            Spec = new V1SignalSpec() { InstanceRef = instanceRef },
        };

        /// <summary>
        /// The operator's finalizer of Signals.
        /// </summary>
        const string Finalizer = "seq.k8s.datalust.co/signalfinalizer";

        /// <summary>
        /// A resource being deleted that references the Instance, in its own namespace or by namespace, is waited for.
        /// </summary>
        [TestMethod]
        public void WaitsForReferencesBeingDeleted()
        {
            Assert.IsTrue(V1InstanceController.IsDeletingReference(Signal("logging", new V1InstanceReference() { Name = "seq" }, true, Finalizer), new V1InstanceReference() { Name = "seq" }, Instance()));
            Assert.IsTrue(V1InstanceController.IsDeletingReference(Signal("apps", null, true, Finalizer), new V1InstanceReference() { Name = "seq", Namespace = "logging" }, Instance()));
        }

        /// <summary>
        /// Resources not being deleted, held only by another controller's finalizer, or referencing another Instance
        /// are not waited for.
        /// </summary>
        [TestMethod]
        public void IgnoresOtherResources()
        {
            Assert.IsFalse(V1InstanceController.IsDeletingReference(Signal("logging", null, false, Finalizer), new V1InstanceReference() { Name = "seq" }, Instance()));
            Assert.IsFalse(V1InstanceController.IsDeletingReference(Signal("logging", null, true, "example.com/other"), new V1InstanceReference() { Name = "seq" }, Instance()));
            Assert.IsFalse(V1InstanceController.IsDeletingReference(Signal("apps", null, true, Finalizer), new V1InstanceReference() { Name = "seq" }, Instance()));
            Assert.IsFalse(V1InstanceController.IsDeletingReference(Signal("logging", null, true, Finalizer), new V1InstanceReference() { Name = "other" }, Instance()));
            Assert.IsFalse(V1InstanceController.IsDeletingReference(Signal("logging", null, true, Finalizer), null, Instance()));
        }

    }

}
