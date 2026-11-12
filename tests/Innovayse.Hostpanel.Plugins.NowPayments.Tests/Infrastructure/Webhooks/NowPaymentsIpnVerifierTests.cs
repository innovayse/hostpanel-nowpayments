using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure.Webhooks;

/// <summary>
/// The signature check against HMAC SHA-512 digests computed independently (with Python's <c>hmac</c>) over the
/// key-sorted compact text of each body, so the plugin is not checked against itself.
/// </summary>
public sealed class NowPaymentsIpnVerifierTests
{
    /// <summary>
    /// The secret the fixed digests were made with.
    /// </summary>
    private const string Secret = "secret-1";

    /// <summary>
    /// A body with nested objects and an array, signed over
    /// <c>{"a":[10,{"a":2,"b":1}],"b":5,"fee":{"a":1,"zzz":2}}</c>.
    /// </summary>
    private const string NestedBody =
        """{ "b" : 5, "fee" : { "zzz" : 2, "a" : 1 }, "a" : [10, { "b" : 1, "a" : 2 }] }""";

    /// <summary>
    /// The digest of <see cref="NestedBody"/>.
    /// </summary>
    private const string NestedSignature =
        "af0d321133f4658b3b7c59cde888cd87ea99dce35a71bce0e9507415e69de21a"
        + "84f19a6323af20541829d49e722cff0e3e98d3bcfef9213ccee5faecbf11e57b";

    /// <summary>
    /// A body with unusual numbers, signed over <c>{"n":[5,1e-7,100,0.5,1e+21,123456789012345680000,0,1.1]}</c>.
    /// </summary>
    private const string NumbersBody = """{"n":[5.0,1e-7,100,0.5,1e21,123456789012345680000,-0,1.10]}""";

    /// <summary>
    /// The digest of <see cref="NumbersBody"/>.
    /// </summary>
    private const string NumbersSignature =
        "c634f3738b2c5e1b4b63a06b628d5d4e34063cac1ea0dd186f1d36081fdcadf5"
        + "14ad16f7475a2b57a6d66120a88d67c6e91ca3f3880fc0f26957b091ebe729f1";

    /// <summary>
    /// A flat body with escapes and non-ASCII text.
    /// </summary>
    private const string StringsBody = """{"z":null,"t":true,"s":"a\"b\\c\n\u0001é/","f":false}""";

    /// <summary>
    /// The digest of <see cref="StringsBody"/>.
    /// </summary>
    private const string StringsSignature =
        "84d58fa7cbbc4541bd759a6fe66f7ed2bd4b558aac2fc9b4450a3976a1841a31"
        + "b4ad7662eae7f72d2df97ecdb80db11946469b7ce8a2b42ac2f938ae9c72d8e5";

    /// <summary>
    /// The verifier under test.
    /// </summary>
    private readonly NowPaymentsIpnVerifier _verifier = new();

    /// <summary>
    /// Each body is genuine under the digest made for it.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="signature">The digest.</param>
    [Theory]
    [InlineData(NestedBody, NestedSignature)]
    [InlineData(NumbersBody, NumbersSignature)]
    [InlineData(StringsBody, StringsSignature)]
    public void IsAuthentic_MatchingDigest_IsTrue(string body, string signature)
    {
        Assert.True(_verifier.IsAuthentic(Secret, signature, body));
    }

    /// <summary>
    /// The digest is read without regard to case or surrounding spaces.
    /// </summary>
    [Fact]
    public void IsAuthentic_DigestCaseAndSpaces_DoNotMatter()
    {
        Assert.True(_verifier.IsAuthentic(Secret, " " + NestedSignature.ToUpperInvariant() + " ", NestedBody));
    }

    /// <summary>
    /// A digest made for another body, another secret or a shorter text does not match.
    /// </summary>
    [Fact]
    public void IsAuthentic_WrongDigest_IsFalse()
    {
        Assert.False(_verifier.IsAuthentic(Secret, NumbersSignature, NestedBody));
        Assert.False(_verifier.IsAuthentic("secret-2", NestedSignature, NestedBody));
        Assert.False(_verifier.IsAuthentic(Secret, NestedSignature[..^1], NestedBody));
    }

    /// <summary>
    /// A missing or blank digest, and a body that is not JSON, are never genuine.
    /// </summary>
    [Fact]
    public void IsAuthentic_MissingDigestOrBadBody_IsFalse()
    {
        Assert.False(_verifier.IsAuthentic(Secret, null, NestedBody));
        Assert.False(_verifier.IsAuthentic(Secret, "  ", NestedBody));
        Assert.False(_verifier.IsAuthentic(Secret, NestedSignature, "{broken"));
    }

    /// <summary>
    /// A number outside the range of a double is refused and never throws. The digest is the one a lenient reader would
    /// compute if it wrote the number as <c>null</c>, as JavaScript does, so only the range rule can be what rejects
    /// the body; the same body with an ordinary number is genuine under its own digest.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="lenientText">The text a reader that wrote the number as null would sign.</param>
    [Theory]
    [InlineData("""{"a":1e999}""", """{"a":null}""")]
    [InlineData("""{"a":-1e999}""", """{"a":null}""")]
    [InlineData("""{"a":[1,{"b":1e400}]}""", """{"a":[1,{"b":null}]}""")]
    public void IsAuthentic_NumberOutOfRange_IsRejectedByTheRangeRuleNotByAMismatch(string body, string lenientText)
    {
        var digest = NowPaymentsSamples.HmacHex(lenientText, Secret);

        Assert.False(_verifier.IsAuthentic(Secret, digest, body));
        Assert.True(_verifier.IsAuthentic(Secret, digest, lenientText));
    }

    /// <summary>
    /// A body nested deeper than the JSON reader allows is refused and never throws. The digest is of the very text the
    /// body canonicalises to, so it matches whenever the depth is allowed, as the shallow control shows.
    /// </summary>
    [Fact]
    public void IsAuthentic_TooDeepBody_IsRejectedByTheDepthRuleNotByAMismatch()
    {
        var shallow = new string('[', 10) + new string(']', 10);
        var deep = new string('[', 200) + new string(']', 200);

        Assert.True(_verifier.IsAuthentic(Secret, NowPaymentsSamples.HmacHex(shallow, Secret), shallow));
        Assert.False(_verifier.IsAuthentic(Secret, NowPaymentsSamples.HmacHex(deep, Secret), deep));
    }

    /// <summary>
    /// A blank secret is a programming error, not a quiet rejection.
    /// </summary>
    [Fact]
    public void IsAuthentic_BlankSecret_Throws()
    {
        Assert.Throws<ArgumentException>(() => _verifier.IsAuthentic(" ", NestedSignature, NestedBody));
    }
}
