using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

using Alethic.Seq.Operator.Shared;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Newtonsoft.Json;

using Seq.Api.Model.Shared;

namespace Alethic.Seq.Operator.Tests
{

    /// <summary>
    /// Covers the translation of event property values, which may be any JSON value, between the spec and Seq's API.
    /// </summary>
    [TestClass]
    public class EventPropertyValuesTests
    {

        /// <summary>
        /// Properties of every JSON type, as the spec gives them.
        /// </summary>
        static Dictionary<string, JsonNode?> Properties() => new()
        {
            ["Team"] = "payments",
            ["Since"] = "2024-01-01T00:00:00Z",
            ["Count"] = 3,
            ["Ratio"] = 0.25,
            ["Paging"] = true,
            ["Nothing"] = null,
            ["Owner"] = new JsonObject { ["Name"] = "ops", ["Ids"] = new JsonArray(1, 2) },
            ["Tags"] = new JsonArray("a", "b"),
        };

        /// <summary>
        /// Sends properties through JSON the way Seq's API does, and reads them back the same way.
        /// </summary>
        static List<EventPropertyPart> RoundTrip(List<EventPropertyPart> properties)
        {
            var settings = new JsonSerializerSettings { DateParseHandling = DateParseHandling.None, FloatParseHandling = FloatParseHandling.Decimal };
            return JsonConvert.DeserializeObject<List<EventPropertyPart>>(JsonConvert.SerializeObject(properties, settings), settings)!;
        }

        /// <summary>
        /// Every JSON type reaches Seq as that same JSON, and reads back equal, so an unchanged spec sends nothing.
        /// </summary>
        [TestMethod]
        public void EveryJsonTypeRoundTrips()
        {
            var properties = Properties();
            var back = EventPropertyValues.ToDictionary(RoundTrip(EventPropertyValues.ToApi(properties)));

            Assert.IsTrue(EventPropertyValues.AreEqual(properties, back));
            Assert.AreEqual("\"2024-01-01T00:00:00Z\"", back["Since"]!.ToJsonString());
            Assert.AreEqual("{\"Name\":\"ops\",\"Ids\":[1,2]}", back["Owner"]!.ToJsonString());
            Assert.IsNull(back["Nothing"]);
        }

        /// <summary>
        /// Numbers compare by value, so <c>3</c> in the spec matches <c>3.0</c> from Seq.
        /// </summary>
        [TestMethod]
        public void NumbersCompareByValue()
        {
            var actual = EventPropertyValues.ToDictionary([new EventPropertyPart("Count", 3.0m)]);
            Assert.IsTrue(EventPropertyValues.AreEqual(new Dictionary<string, JsonNode?> { ["Count"] = 3 }, actual));
        }

        /// <summary>
        /// A value of another JSON type is a change, even when it reads the same as text.
        /// </summary>
        [TestMethod]
        public void TypeMatters()
        {
            var actual = EventPropertyValues.ToDictionary([new EventPropertyPart("Count", "3")]);
            Assert.IsFalse(EventPropertyValues.AreEqual(new Dictionary<string, JsonNode?> { ["Count"] = 3 }, actual));
        }

        /// <summary>
        /// As text, a string is itself and anything else is its JSON; text reads back as a string.
        /// </summary>
        [TestMethod]
        public void TextIsTheStringOrTheJson()
        {
            var properties = Properties();
            Assert.AreEqual("payments", EventPropertyValues.ToText(properties["Team"]));
            Assert.AreEqual("3", EventPropertyValues.ToText(properties["Count"]));
            Assert.AreEqual("[\"a\",\"b\"]", EventPropertyValues.ToText(properties["Tags"]));
            Assert.IsNull(EventPropertyValues.ToText(null));
            Assert.AreEqual("\"3\"", EventPropertyValues.FromText("3")!.ToJsonString());
        }

    }

}
