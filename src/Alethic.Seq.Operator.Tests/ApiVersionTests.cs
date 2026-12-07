using System;
using System.Collections.Generic;
using System.Runtime.Versioning;
using System.Linq;
using System.Reflection;

using Alethic.Seq.Operator.Alerts;
using Alethic.Seq.Operator.ApiKey;
using Alethic.Seq.Operator.Conversion;
using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.RetentionPolicy;
using Alethic.Seq.Operator.Signals;

using k8s.Models;

using KubeOps.Abstractions.Entities.Attributes;
using KubeOps.Operator.Web.Webhooks.Conversion;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Pins how each kind is versioned. Both versions are served from one CustomResourceDefinition. Kinds whose schemas
    /// are identical use <c>conversion: None</c>; Alert and Instance, whose v1 has grown past the frozen v1alpha1, convert
    /// through the operator's webhook.
    /// </summary>
    [TestClass]
    [RequiresPreviewFeatures]
    public class ApiVersionTests
    {

        /// <summary>
        /// Lists each kind's v1 type with its v1alpha1 type.
        /// </summary>
        static IEnumerable<(Type V1, Type V1alpha1)> Kinds()
        {
            yield return (typeof(V1Alert), typeof(V1alpha1Alert));
            yield return (typeof(V1ApiKey), typeof(V1alpha1ApiKey));
            yield return (typeof(V1Instance), typeof(V1alpha1Instance));
            yield return (typeof(V1RetentionPolicy), typeof(V1alpha1RetentionPolicy));
            yield return (typeof(V1Signal), typeof(V1alpha1Signal));
        }

        /// <summary>
        /// The kinds whose v1alpha1 is frozen with a schema of its own, and the webhook that converts each.
        /// </summary>
        static IEnumerable<(Type V1, Type V1alpha1, Type Converter)> ConvertedKinds()
        {
            yield return (typeof(V1Alert), typeof(V1alpha1Alert), typeof(AlertConverter));
            yield return (typeof(V1Instance), typeof(V1alpha1Instance), typeof(InstanceConverter));
        }

        /// <summary>
        /// Gets the attribute declaring the group, version, kind and plural name of an entity type.
        /// </summary>
        static KubernetesEntityAttribute Entity(Type type) => type.GetCustomAttribute<KubernetesEntityAttribute>()!;

        /// <summary>
        /// Every kind's v1 type has version v1 and is marked as the storage version, and its v1alpha1 type is not.
        /// </summary>
        [TestMethod]
        public void V1IsTheStorageVersion()
        {
            foreach (var (v1, v1alpha1) in Kinds())
            {
                Assert.AreEqual("v1", Entity(v1).ApiVersion);
                Assert.IsNotNull(v1.GetCustomAttribute<StorageVersionAttribute>(), $"{v1.Name} is not the storage version");
                Assert.IsNull(v1alpha1.GetCustomAttribute<StorageVersionAttribute>(), $"{v1alpha1.Name} is marked as the storage version");
            }
        }

        /// <summary>
        /// Every kind's v1alpha1 type has version v1alpha1, with the same group, kind, plural name and short names as
        /// its v1 type.
        /// </summary>
        [TestMethod]
        public void V1alpha1IsStillServedUnderTheSameKind()
        {
            foreach (var (v1, v1alpha1) in Kinds())
            {
                Assert.AreEqual("v1alpha1", Entity(v1alpha1).ApiVersion);
                Assert.AreEqual(Entity(v1).Group, Entity(v1alpha1).Group);
                Assert.AreEqual(Entity(v1).Kind, Entity(v1alpha1).Kind);
                Assert.AreEqual(Entity(v1).PluralName, Entity(v1alpha1).PluralName);
                CollectionAssert.AreEqual(v1.GetCustomAttribute<KubernetesEntityShortNamesAttribute>()!.ShortNames, v1alpha1.GetCustomAttribute<KubernetesEntityShortNamesAttribute>()!.ShortNames);
            }
        }

        /// <summary>
        /// A kind without a conversion webhook must share v1's spec and status types and add nothing of its own, so that
        /// the generated schemas match and objects round-trip between versions without losing fields.
        /// </summary>
        [TestMethod]
        public void V1alpha1WithoutAWebhookSharesTheV1Schema()
        {
            foreach (var (v1, v1alpha1) in Kinds())
            {
                if (ConvertedKinds().Any(i => i.V1 == v1))
                    continue;

                CollectionAssert.AreEqual(v1.BaseType!.GetGenericArguments(), v1alpha1.BaseType!.GetGenericArguments(), $"{v1alpha1.Name} has different spec or status types from {v1.Name}");
                Assert.AreEqual(0, v1alpha1.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Length, $"{v1alpha1.Name} declares properties of its own");
            }
        }

        /// <summary>
        /// A kind whose v1alpha1 has a schema of its own needs a conversion webhook for v1, with a converter from v1alpha1.
        /// </summary>
        [TestMethod]
        public void V1alpha1WithItsOwnSchemaHasAConversionWebhook()
        {
            foreach (var (v1, v1alpha1, converter) in ConvertedKinds())
            {
                Assert.AreEqual(v1, converter.GetCustomAttributesData().Single(i => i.AttributeType == typeof(ConversionWebhookAttribute)).ConstructorArguments[0].Value, $"{converter.Name} does not convert {v1.Name}");
                Assert.IsTrue(converter.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public).Any(i => i.GetInterfaces().Contains(typeof(IEntityConverter<,>).MakeGenericType(v1alpha1, v1))), $"{converter.Name} has no converter from {v1alpha1.Name}");
            }
        }

    }

}
