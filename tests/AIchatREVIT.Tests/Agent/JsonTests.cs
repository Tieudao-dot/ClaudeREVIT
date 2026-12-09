using System.Linq;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    public sealed class JsonTests
    {
        [Fact]
        public void Parse_ReadsNestedObjectsAndArrays()
        {
            JsonValue root = JsonParser.Parse("{\"a\":1,\"b\":[true,false,null,\"x\"],\"c\":{\"d\":-2.5e3}}");

            Assert.Equal(JsonKind.Object, root.Kind);
            Assert.Equal(1L, root["a"].AsInt64);
            Assert.Equal(4, root["b"].Count);
            Assert.True(root["b"][0].AsBoolean);
            Assert.False(root["b"][1].AsBoolean);
            Assert.True(root["b"][2].IsNull);
            Assert.Equal("x", root["b"][3].AsString);
            Assert.Equal(-2500.0, root["c"]["d"].AsDouble);
        }

        [Fact]
        public void MissingMembers_AreMissing_NotErrors()
        {
            JsonValue root = JsonParser.Parse("{\"a\":{}}");

            Assert.True(root["nope"].IsMissing);
            Assert.True(root["a"]["b"]["c"].IsMissing);
            Assert.True(root["a"][5].IsMissing);
            Assert.Null(root["nope"].AsString);
            Assert.Empty(root["nope"].Items);
        }

        [Theory]
        [InlineData("\"\\u0041\\u1EA1\"", "Aạ")]
        [InlineData("\"\\ud83d\\ude00\"", "\U0001F600")]
        [InlineData("\"a\\\"b\\\\c\\/d\\n\\t\"", "a\"b\\c/d\n\t")]
        [InlineData("\"Tường dày 200 mm\"", "Tường dày 200 mm")]
        public void Parse_DecodesStrings(string json, string expected)
        {
            Assert.Equal(expected, JsonParser.Parse(json).AsString);
        }

        [Theory]
        [InlineData("")]
        [InlineData("{")]
        [InlineData("{\"a\":}")]
        [InlineData("{\"a\":1,}")]
        [InlineData("[1,2")]
        [InlineData("\"abc")]
        [InlineData("\"a\u0001b\"")]
        [InlineData("{\"a\":1} x")]
        [InlineData("01")]
        [InlineData("1.")]
        [InlineData("tru")]
        [InlineData("\"\\x\"")]
        [InlineData("\"\\u12\"")]
        [InlineData("{a:1}")]
        [InlineData("NaN")]
        public void TryParse_RejectsBrokenJson(string json)
        {
            Assert.False(JsonParser.TryParse(json, out JsonValue value));
            Assert.True(value.IsMissing);
            Assert.Throws<JsonParseException>(() => JsonParser.Parse(json));
        }

        [Fact]
        public void TryParse_RejectsTooDeepNesting()
        {
            string deep = new string('[', JsonParser.MaxDepth + 5) + new string(']', JsonParser.MaxDepth + 5);
            Assert.False(JsonParser.TryParse(deep, out _));
        }

        [Fact]
        public void Parse_SkipsLeadingByteOrderMark()
        {
            Assert.Equal(3L, JsonParser.Parse("\uFEFF{\"a\":3}")["a"].AsInt64);
        }

        [Fact]
        public void DuplicateKeys_LastWins()
        {
            Assert.Equal(2L, JsonParser.Parse("{\"a\":1,\"a\":2}")["a"].AsInt64);
        }

        [Fact]
        public void Writer_RoundTrips_AndEscapes()
        {
            JsonValue obj = JsonValue.NewObject()
                .Add("text", "dòng 1\n\"dòng 2\"\\\u0001\u2028")
                .Add("flag", true)
                .Add("count", 42L)
                .Add("list", JsonValue.ArrayOf(new[] { "a", "b" }))
                .Add("none", (string?)null);

            string json = obj.ToJson();
            Assert.DoesNotContain("\n", json);
            Assert.DoesNotContain("\u2028", json);
            JsonValue back = JsonParser.Parse(json);
            Assert.Equal("dòng 1\n\"dòng 2\"\\\u0001\u2028", back["text"].AsString);
            Assert.True(back["flag"].AsBoolean);
            Assert.Equal(42L, back["count"].AsInt64);
            Assert.Equal(new[] { "a", "b" }, back["list"].Items.Select(i => i.AsString));
            Assert.True(back["none"].IsNull);
        }

        [Fact]
        public void Numbers_KeepTypeInformation()
        {
            JsonValue root = JsonParser.Parse("{\"big\":12345678901234,\"frac\":0.25,\"neg\":-7}");
            Assert.Equal(12345678901234L, root["big"].AsInt64);
            Assert.Null(root["frac"].AsInt64);
            Assert.Equal(0.25, root["frac"].AsDouble);
            Assert.Equal(-7L, root["neg"].AsInt64);
        }
    }
}
