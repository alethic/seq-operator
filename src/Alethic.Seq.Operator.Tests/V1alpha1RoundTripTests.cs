using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json.Nodes;

using Alethic.Seq.Operator.Alerts;
using Alethic.Seq.Operator.Conversion;
using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.RetentionPolicy;

using k8s;
using k8s.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Fills every field of a v1alpha1 Alert, Instance and RetentionPolicy, converts each to v1 and back, and checks nothing was lost,
    /// so the field-by-field mapping misses no field.
    /// </summary>
    [TestClass]
    [RequiresPreviewFeatures]
    public class V1alpha1RoundTripTests
    {

        /// <summary>
        /// Creates an object of <paramref name="type"/> with every field the operator defines set to a value other than
        /// the default. Kubernetes' own types are left out; the conversion passes them through as they are.
        /// </summary>
        /// <param name="type"></param>
        /// <param name="name">The name of the property being filled, for values with a fixed form.</param>
        /// <returns></returns>
        static object? Fill(Type type, string name)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;

            if (type == typeof(string))
                return name is "TimeGrouping" or "SuppressionTime" ? "00:05:00" : $"{name}-value";
            if (type == typeof(bool))
                return true;
            if (type == typeof(int))
                return 7;
            if (type == typeof(long))
                return 7L;
            if (type.IsEnum)
                return Enum.GetValues(type).Cast<object>().Last();
            if (type.IsArray)
            {
                var array = Array.CreateInstance(type.GetElementType()!, 1);
                array.SetValue(Fill(type.GetElementType()!, name), 0);
                return array;
            }
            if (type.IsGenericType && type.GetGenericTypeDefinition() is var definition && (definition == typeof(IDictionary<,>) || definition == typeof(Dictionary<,>)))
            {
                var dictionary = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(type.GetGenericArguments()))!;
                dictionary["key"] = Fill(type.GetGenericArguments()[1], name);
                return dictionary;
            }
            if (type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(IList<>) || type.GetGenericTypeDefinition() == typeof(List<>)))
            {
                var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(type.GetGenericArguments()))!;
                list.Add(Fill(type.GetGenericArguments()[0], name));
                return list;
            }
            if (type.Assembly != typeof(V1alpha1Alert).Assembly)
                return null;

            var result = Activator.CreateInstance(type)!;
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(i => i.CanWrite))
                property.SetValue(result, Fill(property.PropertyType, property.Name));

            return result;
        }

        /// <summary>
        /// Asserts two objects serialize to the same JSON.
        /// </summary>
        static void AssertSameJson(object expected, object actual)
        {
            var a = JsonNode.Parse(KubernetesJson.Serialize(expected));
            var b = JsonNode.Parse(KubernetesJson.Serialize(actual));
            Assert.IsTrue(JsonNode.DeepEquals(a, b), $"Expected\n{a!.ToJsonString()}\nbut got\n{b!.ToJsonString()}");
        }

        /// <summary>
        /// Every field of a v1alpha1 Alert survives a conversion to v1 and back.
        /// </summary>
        [TestMethod]
        public void AlertKeepsEveryField()
        {
            var alert = new V1alpha1Alert
            {
                Metadata = new V1ObjectMeta { Name = "errors" },
                Spec = (V1alpha1AlertSpec)Fill(typeof(V1alpha1AlertSpec), "Spec")!,
                Status = (V1alpha1AlertStatus)Fill(typeof(V1alpha1AlertStatus), "Status")!,
            };

            var converter = new AlertConverter.V1alpha1ToV1();
            AssertSameJson(alert, converter.Revert(converter.Convert(alert)));
        }

        /// <summary>
        /// Every field of a v1alpha1 Instance survives a conversion to v1 and back.
        /// </summary>
        [TestMethod]
        public void InstanceKeepsEveryField()
        {
            var instance = new V1alpha1Instance
            {
                Metadata = new V1ObjectMeta { Name = "seq" },
                Spec = (V1alpha1InstanceSpec)Fill(typeof(V1alpha1InstanceSpec), "Spec")!,
                Status = (V1alpha1InstanceStatus)Fill(typeof(V1alpha1InstanceStatus), "Status")!,
            };

            var converter = new InstanceConverter.V1alpha1ToV1();
            AssertSameJson(instance, converter.Revert(converter.Convert(instance)));
        }

        /// <summary>
        /// Every field of a v1alpha1 RetentionPolicy survives a conversion to v1 and back.
        /// </summary>
        [TestMethod]
        public void RetentionPolicyKeepsEveryField()
        {
            var policy = new V1alpha1RetentionPolicy
            {
                Metadata = new V1ObjectMeta { Name = "thirty-days" },
                Spec = (V1alpha1RetentionPolicySpec)Fill(typeof(V1alpha1RetentionPolicySpec), "Spec")!,
                Status = (V1alpha1RetentionPolicyStatus)Fill(typeof(V1alpha1RetentionPolicyStatus), "Status")!,
            };

            var converter = new RetentionPolicyConverter.V1alpha1ToV1();
            AssertSameJson(policy, converter.Revert(converter.Convert(policy)));
        }

    }

}
