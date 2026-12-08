using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;

using Alethic.Seq.Operator.Alerts;
using Alethic.Seq.Operator.ApiKey;
using Alethic.Seq.Operator.Instance;
using Alethic.Seq.Operator.RetentionPolicy;
using Alethic.Seq.Operator.Signals;

using k8s;
using k8s.Models;

using KubeOps.Transpiler;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Pins the released v1alpha1 schemas. v1alpha1 is frozen: its types are its own, and the schema generated from
    /// them must stay the one that was released.
    /// </summary>
    [TestClass]
    public class V1alpha1SchemaTests
    {

        /// <summary>
        /// Lists each kind's v1alpha1 type with its v1 type, and whether the two are served without conversion, which
        /// needs their schemas to be the same.
        /// </summary>
        static IEnumerable<(Type V1alpha1, Type V1, bool Unconverted)> Kinds()
        {
            yield return (typeof(V1alpha1Alert), typeof(V1Alert), false);
            yield return (typeof(V1alpha1ApiKey), typeof(V1ApiKey), true);
            yield return (typeof(V1alpha1Instance), typeof(V1Instance), false);
            yield return (typeof(V1alpha1RetentionPolicy), typeof(V1RetentionPolicy), true);
            yield return (typeof(V1alpha1Signal), typeof(V1Signal), true);
        }

        /// <summary>
        /// Generates the CustomResourceDefinition version of an entity type, the way the build does, without the flag
        /// saying which version is stored.
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
        static JsonNode Transpile(Type type)
        {
            var runtime = RuntimeEnvironment.GetRuntimeDirectory();
            var aspnet = runtime.Replace("Microsoft.NETCore.App", "Microsoft.AspNetCore.App");
            var paths = Directory.GetFiles(runtime, "*.dll")
                .Concat(Directory.Exists(aspnet) ? Directory.GetFiles(aspnet, "*.dll") : [])
                .Concat(Directory.GetFiles(AppContext.BaseDirectory, "*.dll"))
                .GroupBy(Path.GetFileName)
                .Select(i => i.Last());

            using var context = new MetadataLoadContext(new PathAssemblyResolver(paths));
            var assembly = context.LoadFromAssemblyPath(type.Assembly.Location);
            var crd = context.Transpile(assembly.GetType(type.FullName!)!);
            var version = JsonNode.Parse(KubernetesJson.Serialize(crd.Spec.Versions.Single()))!.AsObject();
            version.Remove("storage");
            return version;
        }

        /// <summary>
        /// Reads the released schema of a kind's v1alpha1.
        /// </summary>
        /// <param name="kind"></param>
        /// <returns></returns>
        static JsonNode Released(string kind)
        {
            return JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "V1alpha1Schemas", kind + ".json")))!;
        }

        /// <summary>
        /// The schema generated for each kind's v1alpha1 is the released one.
        /// </summary>
        [TestMethod]
        public void V1alpha1SchemasAreTheReleasedOnes()
        {
            foreach (var (v1alpha1, _, _) in Kinds())
            {
                var kind = v1alpha1.GetCustomAttribute<KubernetesEntityAttribute>()!.Kind;
                var actual = Transpile(v1alpha1);
                Assert.IsTrue(JsonNode.DeepEquals(Released(kind), actual), $"The v1alpha1 schema of {kind} has changed:\n{actual.ToJsonString()}");
            }
        }

        /// <summary>
        /// The status fields v1 adds to every kind that lives in a Seq instance. Only the operator writes them, through
        /// v1, so a kind served without conversion needs no webhook for them: the API server prunes them from what it
        /// serves as v1alpha1, as a webhook would, and an object written through v1alpha1 loses them either way.
        /// </summary>
        static readonly string[] OperatorStatusFields = ["instanceUid"];

        /// <summary>
        /// A kind served without conversion has the same schema in v1 as in v1alpha1, apart from
        /// <see cref="OperatorStatusFields"/>; one whose v1 schema has otherwise changed needs a conversion webhook.
        /// </summary>
        [TestMethod]
        public void UnconvertedKindsHaveTheSameSchemaInBothVersions()
        {
            foreach (var (v1alpha1, v1, unconverted) in Kinds())
            {
                if (unconverted == false)
                    continue;

                var a = Transpile(v1alpha1).AsObject();
                var b = Transpile(v1).AsObject();
                a.Remove("name");
                b.Remove("name");

                var status = b["schema"]!["openAPIV3Schema"]!["properties"]!["status"]!["properties"]!.AsObject();
                foreach (var field in OperatorStatusFields)
                    Assert.IsTrue(status.Remove(field), $"{v1.Name} has no status field {field}.");
                Assert.IsTrue(JsonNode.DeepEquals(a, b), $"{v1.Name} no longer has the schema of {v1alpha1.Name}; it needs a conversion webhook.");
            }
        }

        /// <summary>
        /// Every type of the operator's own that a v1alpha1 kind uses, however deep, is a v1alpha1 type, so changing a
        /// v1 type can never change v1alpha1.
        /// </summary>
        [TestMethod]
        public void V1alpha1UsesOnlyItsOwnTypes()
        {
            var assembly = typeof(V1alpha1Alert).Assembly;
            var seen = new HashSet<Type>();
            var queue = new Queue<Type>(Kinds().Select(i => i.V1alpha1));

            while (queue.Count > 0)
            {
                var type = queue.Dequeue();
                if (seen.Add(type) == false)
                    continue;

                if (type.IsGenericType)
                    foreach (var arg in type.GetGenericArguments())
                        queue.Enqueue(arg);

                if (type.IsArray)
                    queue.Enqueue(type.GetElementType()!);

                if (Nullable.GetUnderlyingType(type) is { } underlying)
                    queue.Enqueue(underlying);

                if (type.Assembly != assembly)
                    continue;

                var outer = type;
                while (outer.DeclaringType is not null)
                    outer = outer.DeclaringType;

                Assert.IsTrue(outer.Name.StartsWith("V1alpha1"), $"v1alpha1 uses {type.FullName}, which is not a v1alpha1 type.");

                foreach (var iface in type.GetInterfaces().Where(i => i.Assembly == assembly))
                    Assert.Fail($"{type.FullName} implements {iface.FullName}, which v1 shares.");

                if (type.BaseType is { } baseType)
                    queue.Enqueue(baseType);

                foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    queue.Enqueue(property.PropertyType);
            }
        }

    }

}
