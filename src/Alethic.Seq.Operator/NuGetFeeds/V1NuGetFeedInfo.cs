using System.Text.Json.Serialization;

namespace Alethic.Seq.Operator.NuGetFeeds
{

    /// <summary>
    /// The NuGet feed as Seq holds it, mirrored in the status of a NuGetFeed resource. Seq never returns the password.
    /// </summary>
    public class V1NuGetFeedInfo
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
        /// The user name Seq signs in to the feed with, if it has one.
        /// </summary>
        [JsonPropertyName("username")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Username { get; set; }

    }

}
