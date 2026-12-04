using System.Text.Json;
using System.Text.Json.Nodes;

namespace Alethic.Seq.Operator
{

    /// <summary>
    /// Merges configuration objects.
    /// </summary>
    public static class ConfMerge
    {

        /// <summary>
        /// Produces a configuration which consists of <paramref name="init"/> overlaid with <paramref name="conf"/>. Objects are
        /// merged recursively; any other value set in <paramref name="conf"/> (scalars, arrays) replaces the value in <paramref name="init"/>.
        /// Neither input is modified.
        /// </summary>
        /// <typeparam name="TConf"></typeparam>
        /// <param name="init"></param>
        /// <param name="conf"></param>
        /// <returns></returns>
        public static TConf? Merge<TConf>(TConf? init, TConf? conf)
            where TConf : class
        {
            if (init is null)
                return conf;

            var target = JsonSerializer.SerializeToNode(init);
            if (conf is not null)
                target = MergeNode(target, JsonSerializer.SerializeToNode(conf));

            return target?.Deserialize<TConf>();
        }

        static JsonNode? MergeNode(JsonNode? target, JsonNode? source)
        {
            if (source is null)
                return target;

            if (target is JsonObject t && source is JsonObject s)
            {
                foreach (var (key, value) in s)
                {
                    if (value is null)
                        continue;

                    t[key] = MergeNode(t[key]?.DeepClone(), value.DeepClone());
                }

                return t;
            }

            return source.DeepClone();
        }

    }

}
