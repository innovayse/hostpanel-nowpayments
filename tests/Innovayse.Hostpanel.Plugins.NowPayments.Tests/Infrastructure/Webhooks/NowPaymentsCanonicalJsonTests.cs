using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure.Webhooks;

/// <summary>The key-sorted compact text a notification is signed over.</summary>
public class NowPaymentsCanonicalJsonTests
{
    /// <summary>Keys are sorted at every depth, spacing is dropped and array order is kept.</summary>
    [Fact]
    public void Canonicalize_SortsKeysAtEveryDepth()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize("""{ "b" : 1, "a" : { "d" : [3, 1], "c" : "x" } }""");

        Assert.Equal("""{"a":{"c":"x","d":[3,1]},"b":1}""", text);
    }

    /// <summary>Keys sort by UTF-16 code unit, so upper case comes before lower case and a prefix before its extension.</summary>
    [Fact]
    public void Canonicalize_SortsKeysByCodeUnit()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize("""{"b":1,"a2":2,"a":3,"B":4}""");

        Assert.Equal("""{"B":4,"a":3,"a2":2,"b":1}""", text);
    }

    /// <summary>Numbers take their JavaScript form.</summary>
    [Fact]
    public void Canonicalize_WritesNumbersLikeJavaScript()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize("""{"n":[5.0,1e-7,100,0.5,1e21,123456789012345680000,-0,1.10]}""");

        Assert.Equal("""{"n":[5,1e-7,100,0.5,1e+21,123456789012345680000,0,1.1]}""", text);
    }

    /// <summary>Strings keep non-ASCII characters and the slash, and escape only the quote, the backslash and control characters.</summary>
    [Fact]
    public void Canonicalize_EscapesStringsLikeJavaScript()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize("""{"z":null,"t":true,"s":"a\"b\\c\n\u0001é/","f":false}""");

        Assert.Equal("{\"f\":false,\"s\":\"a\\\"b\\\\c\\n\\u0001é/\",\"t\":true,\"z\":null}", text);
    }

    /// <summary>A repeated key keeps its last value.</summary>
    [Fact]
    public void Canonicalize_RepeatedKey_KeepsTheLastValue()
    {
        Assert.Equal("""{"a":2}""", NowPaymentsCanonicalJson.Canonicalize("""{"a":1,"a":2}"""));
    }

    /// <summary>Text that is not JSON is refused.</summary>
    [Fact]
    public void Canonicalize_NotJson_Throws()
    {
        Assert.ThrowsAny<JsonException>(() => NowPaymentsCanonicalJson.Canonicalize("{not json"));
    }
}
