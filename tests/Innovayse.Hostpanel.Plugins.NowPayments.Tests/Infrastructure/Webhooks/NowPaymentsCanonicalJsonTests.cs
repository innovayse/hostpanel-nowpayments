using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure.Webhooks;

/// <summary>
/// The compact, recursively key-sorted text a notification is signed over.
/// </summary>
public sealed class NowPaymentsCanonicalJsonTests
{
    /// <summary>
    /// Keys are sorted at every depth, spacing is dropped and arrays stay arrays in their order, with their objects
    /// sorted.
    /// </summary>
    [Fact]
    public void Canonicalize_SortsKeysAtEveryDepthAndKeepsArrays()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize(
            """{ "b" : 5, "fee" : { "zzz" : 2, "a" : 1 }, "a" : [10, { "b" : 1, "a" : 2 }] }""");

        Assert.Equal("""{"a":[10,{"a":2,"b":1}],"b":5,"fee":{"a":1,"zzz":2}}""", text);
    }

    /// <summary>
    /// Keys sort by UTF-16 code unit, so upper case comes before lower case and a prefix before its extension.
    /// </summary>
    [Fact]
    public void Canonicalize_SortsKeysByCodeUnit()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize("""{"b":1,"a2":2,"a":3,"B":4}""");

        Assert.Equal("""{"B":4,"a":3,"a2":2,"b":1}""", text);
    }

    /// <summary>
    /// Numbers take their JavaScript form.
    /// </summary>
    [Fact]
    public void Canonicalize_WritesNumbersLikeJavaScript()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize(
            """{"n":[5.0,1e-7,100,0.5,1e21,123456789012345680000,-0,1.10]}""");

        Assert.Equal("""{"n":[5,1e-7,100,0.5,1e+21,123456789012345680000,0,1.1]}""", text);
    }

    /// <summary>
    /// Strings keep non-ASCII characters and the slash, and escape only the quote, the backslash and control
    /// characters.
    /// </summary>
    [Fact]
    public void Canonicalize_EscapesStringsLikeJavaScript()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize("""{"z":null,"t":true,"s":"a\"b\\c\n\u0001é/","f":false}""");

        Assert.Equal("{\"f\":false,\"s\":\"a\\\"b\\\\c\\n\\u0001é/\",\"t\":true,\"z\":null}", text);
    }

    /// <summary>
    /// A repeated key keeps its last value.
    /// </summary>
    [Fact]
    public void Canonicalize_RepeatedKey_KeepsTheLastValue()
    {
        Assert.Equal("""{"a":2}""", NowPaymentsCanonicalJson.Canonicalize("""{"a":1,"a":2}"""));
    }

    /// <summary>
    /// A number JavaScript would read as infinity, or text that is not JSON, is refused with a JSON exception.
    /// </summary>
    /// <param name="json">The text.</param>
    [Theory]
    [InlineData("""{"a":1e999}""")]
    [InlineData("""{"a":-1e999}""")]
    [InlineData("""{"a":[1e400]}""")]
    [InlineData("{not json")]
    public void Canonicalize_Unrepresentable_ThrowsJsonException(string json)
    {
        Assert.ThrowsAny<JsonException>(() => NowPaymentsCanonicalJson.Canonicalize(json));
    }
}
