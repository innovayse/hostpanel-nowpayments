using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure.Webhooks;

/// <summary>The compact text a notification is signed over, by each of the two documented signing schemes.</summary>
public class NowPaymentsCanonicalJsonTests
{
    /// <summary>The body with nested objects and an array used by the scheme tests.</summary>
    private const string Nested = """{ "b" : 5, "fee" : { "zzz" : 2, "a" : 1 }, "a" : [10, { "b" : 1, "a" : 2 }] }""";

    /// <summary>
    /// Key list scheme: the top-level keys are sorted, and that list is a whitelist at every depth, so the nested objects keep
    /// only properties whose names are top-level keys, in sorted order; the array keeps its elements and order.
    /// </summary>
    [Fact]
    public void Canonicalize_TopLevelKeyList_FiltersNestedObjectsAndKeepsArrays()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize(Nested, NowPaymentsSigningScheme.TopLevelKeyList);

        Assert.Equal("""{"a":[10,{"a":2,"b":1}],"b":5,"fee":{"a":1}}""", text);
    }

    /// <summary>Sorted objects scheme: every object is sorted at every depth and an array becomes an object keyed by its indexes.</summary>
    [Fact]
    public void Canonicalize_SortedObjects_SortsEveryDepthAndTurnsArraysIntoIndexedObjects()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize(Nested, NowPaymentsSigningScheme.SortedObjects);

        Assert.Equal("""{"a":{"0":10,"1":{"a":2,"b":1}},"b":5,"fee":{"a":1,"zzz":2}}""", text);
    }

    /// <summary>An array of more than ten elements is listed in index order, as JavaScript lists integer keys, not as text.</summary>
    [Fact]
    public void Canonicalize_SortedObjects_ListsIndexesNumerically()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize("""{"a":[0,1,2,3,4,5,6,7,8,9,10]}""", NowPaymentsSigningScheme.SortedObjects);

        Assert.Equal("""{"a":{"0":0,"1":1,"2":2,"3":3,"4":4,"5":5,"6":6,"7":7,"8":8,"9":9,"10":10}}""", text);
    }

    /// <summary>Integer-like keys come before the others in the sorted objects scheme, and an empty array becomes an empty object.</summary>
    [Fact]
    public void Canonicalize_SortedObjects_PutsIntegerKeysFirstAndEmptiesArrays()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize("""{"b":1,"10":2,"2":3,"a":[]}""", NowPaymentsSigningScheme.SortedObjects);

        Assert.Equal("""{"2":3,"10":2,"a":{},"b":1}""", text);
    }

    /// <summary>Keys sort by UTF-16 code unit, so upper case comes before lower case and a prefix before its extension.</summary>
    [Fact]
    public void Canonicalize_SortsKeysByCodeUnit()
    {
        foreach (var scheme in Enum.GetValues<NowPaymentsSigningScheme>())
        {
            var text = NowPaymentsCanonicalJson.Canonicalize("""{"b":1,"a2":2,"a":3,"B":4}""", scheme);

            Assert.Equal("""{"B":4,"a":3,"a2":2,"b":1}""", text);
        }
    }

    /// <summary>Numbers take their JavaScript form.</summary>
    [Fact]
    public void Canonicalize_WritesNumbersLikeJavaScript()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize(
            """{"n":[5.0,1e-7,100,0.5,1e21,123456789012345680000,-0,1.10]}""", NowPaymentsSigningScheme.TopLevelKeyList);

        Assert.Equal("""{"n":[5,1e-7,100,0.5,1e+21,123456789012345680000,0,1.1]}""", text);
    }

    /// <summary>Strings keep non-ASCII characters and the slash, and escape only the quote, the backslash and control characters.</summary>
    [Fact]
    public void Canonicalize_EscapesStringsLikeJavaScript()
    {
        var text = NowPaymentsCanonicalJson.Canonicalize(
            """{"z":null,"t":true,"s":"a\"b\\c\n\u0001é/","f":false}""", NowPaymentsSigningScheme.TopLevelKeyList);

        Assert.Equal("{\"f\":false,\"s\":\"a\\\"b\\\\c\\n\\u0001é/\",\"t\":true,\"z\":null}", text);
    }

    /// <summary>A repeated key keeps its last value.</summary>
    [Fact]
    public void Canonicalize_RepeatedKey_KeepsTheLastValue()
    {
        Assert.Equal("""{"a":2}""", NowPaymentsCanonicalJson.Canonicalize("""{"a":1,"a":2}""", NowPaymentsSigningScheme.SortedObjects));
    }

    /// <summary>A number JavaScript would read as infinity, or text that is not JSON, is refused with a JSON exception.</summary>
    /// <param name="json">The text.</param>
    [Theory]
    [InlineData("""{"a":1e999}""")]
    [InlineData("""{"a":-1e999}""")]
    [InlineData("""{"a":[1e400]}""")]
    [InlineData("{not json")]
    public void Canonicalize_Unrepresentable_ThrowsJsonException(string json)
    {
        Assert.ThrowsAny<JsonException>(() => NowPaymentsCanonicalJson.Canonicalize(json, NowPaymentsSigningScheme.TopLevelKeyList));
        Assert.ThrowsAny<JsonException>(() => NowPaymentsCanonicalJson.Canonicalize(json, NowPaymentsSigningScheme.SortedObjects));
    }

    /// <summary>An undefined scheme is refused.</summary>
    [Fact]
    public void Canonicalize_UndefinedScheme_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NowPaymentsCanonicalJson.Canonicalize("{}", (NowPaymentsSigningScheme)0));
    }
}
