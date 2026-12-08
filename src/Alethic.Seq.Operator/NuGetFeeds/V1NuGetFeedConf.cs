using System.Text.Json.Serialization;

using k8s.Models;

namespace Alethic.Seq.Operator.NuGetFeeds
{

    /// <summary>
    /// The NuGet feed settings the operator writes to Seq. A field left out is not changed in Seq.
    /// </summary>
    public class V1NuGetFeedConf
    {

        /// <summary>
        /// The name of the feed, as Seq shows it.
        /// </summary>
        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }

        /// <summary>
        /// The URL of the feed, such as <c>https://nuget.example.com/v3/index.json</c>.
        /// </summary>
        [JsonPropertyName("location")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Location { get; set; }

        /// <summary>
        /// The user name Seq signs in to the feed with.
        /// </summary>
        [JsonPropertyName("username")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Username { get; set; }

        /// <summary>
        /// A key of a Secret in the namespace of the feed holding the password Seq signs in to the feed with.
        /// </summary>
        [JsonPropertyName("passwordRef")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public V1SecretKeySelector? PasswordRef { get; set; }

        /// <summary>
        /// Returns a description of the first problem with the configuration, or <c>null</c> if there is none. Checks
        /// only what can be checked without Kubernetes or Seq.
        /// </summary>
        /// <returns></returns>
        public string? Validate()
        {
            if (Location is not null && (System.Uri.TryCreate(Location, System.UriKind.Absolute, out var uri) == false || uri.IsFile))
                return $"location '{Location}' is not an absolute URL";

            if (PasswordRef is not null && (string.IsNullOrWhiteSpace(PasswordRef.Name) || string.IsNullOrWhiteSpace(PasswordRef.Key)))
                return "passwordRef must set name and key";

            return null;
        }

    }

}
