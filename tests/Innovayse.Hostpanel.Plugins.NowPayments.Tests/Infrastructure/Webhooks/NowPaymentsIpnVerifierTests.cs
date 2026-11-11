using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure.Webhooks;

/// <summary>
/// The signature check against HMAC SHA-512 digests computed independently (with Python's <c>hmac</c>) over the text each
/// documented scheme makes of the body, so the plugin is not checked against itself.
/// </summary>
public class NowPaymentsIpnVerifierTests
{
    /// <summary>The secret the fixed digests were made with.</summary>
    private const string Secret = "secret-1";

    /// <summary>A body with nested objects and an array.</summary>
    private const string NestedBody = """{ "b" : 5, "fee" : { "zzz" : 2, "a" : 1 }, "a" : [10, { "b" : 1, "a" : 2 }] }""";

    /// <summary>The digest of the key list text <c>{"a":[10,{"a":2,"b":1}],"b":5,"fee":{"a":1}}</c> of <see cref="NestedBody"/>.</summary>
    private const string NestedKeyListSignature =
        "a99b9130177708bc1e0764fc71f4cbbea64490863d04ad0f28ff3b1942ccb6279b9af04727bce56e0e56d6e28148f544e6b937f95703c42732dbaf4c3cb800fb";

    /// <summary>The digest of the sorted objects text <c>{"a":{"0":10,"1":{"a":2,"b":1}},"b":5,"fee":{"a":1,"zzz":2}}</c> of <see cref="NestedBody"/>.</summary>
    private const string NestedSortedSignature =
        "0bd98494c790613d376b3aac55f5fc0e73f47118d85de5161a7c1818c2040c0617dc818ed26be73b27a18f9cc7e7d1f7bfff7f86ac5141c37717ece6396735b0";

    /// <summary>A body with unusual numbers, signed over <c>{"n":[5,1e-7,100,0.5,1e+21,123456789012345680000,0,1.1]}</c>.</summary>
    private const string NumbersBody = """{"n":[5.0,1e-7,100,0.5,1e21,123456789012345680000,-0,1.10]}""";

    /// <summary>The digest of <see cref="NumbersBody"/>.</summary>
    private const string NumbersSignature =
        "c634f3738b2c5e1b4b63a06b628d5d4e34063cac1ea0dd186f1d36081fdcadf514ad16f7475a2b57a6d66120a88d67c6e91ca3f3880fc0f26957b091ebe729f1";

    /// <summary>A flat body with escapes and non-ASCII text, which both schemes write the same way.</summary>
    private const string StringsBody = """{"z":null,"t":true,"s":"a\"b\\c\n\u0001é/","f":false}""";

    /// <summary>The digest of <see cref="StringsBody"/>.</summary>
    private const string StringsSignature =
        "84d58fa7cbbc4541bd759a6fe66f7ed2bd4b558aac2fc9b4450a3976a1841a31b4ad7662eae7f72d2df97ecdb80db11946469b7ce8a2b42ac2f938ae9c72d8e5";

    /// <summary>Each body is genuine under the digest made for it, by whichever scheme made it.</summary>
    /// <param name="body">The body.</param>
    /// <param name="signature">The digest.</param>
    [Theory]
    [InlineData(NestedBody, NestedKeyListSignature)]
    [InlineData(NestedBody, NestedSortedSignature)]
    [InlineData(NumbersBody, NumbersSignature)]
    [InlineData(StringsBody, StringsSignature)]
    public void IsAuthentic_MatchingDigest_IsTrue(string body, string signature)
    {
        Assert.True(NowPaymentsIpnVerifier.IsAuthentic(Secret, signature, body));
    }

    /// <summary>The digest is read without regard to case or surrounding spaces.</summary>
    [Fact]
    public void IsAuthentic_DigestCaseAndSpaces_DoNotMatter()
    {
        Assert.True(NowPaymentsIpnVerifier.IsAuthentic(Secret, " " + NestedKeyListSignature.ToUpperInvariant() + " ", NestedBody));
    }

    /// <summary>A digest made for another body, another secret or a shorter text does not match.</summary>
    [Fact]
    public void IsAuthentic_WrongDigest_IsFalse()
    {
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, NumbersSignature, NestedBody));
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic("secret-2", NestedKeyListSignature, NestedBody));
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, NestedKeyListSignature[..^1], NestedBody));
    }

    /// <summary>A missing or blank digest, and a body that is not JSON, are never genuine.</summary>
    [Fact]
    public void IsAuthentic_MissingDigestOrBadBody_IsFalse()
    {
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, null, NestedBody));
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, "  ", NestedBody));
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, NestedKeyListSignature, "{broken"));
    }

    /// <summary>A number outside the range of a double, in an unsigned body, is refused and never throws.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("""{"a":1e999}""")]
    [InlineData("""{"a":-1e999}""")]
    [InlineData("""{"a":[1,{"b":1e400}]}""")]
    public void IsAuthentic_NumberOutOfRange_IsFalseNotAnException(string body)
    {
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, NestedKeyListSignature, body));
    }

    /// <summary>A body nested deeper than the JSON reader allows is refused and never throws.</summary>
    [Fact]
    public void IsAuthentic_TooDeepBody_IsFalseNotAnException()
    {
        var body = new string('[', 200) + new string(']', 200);

        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, NestedKeyListSignature, body));
    }

    /// <summary>A blank secret is a programming error, not a quiet rejection.</summary>
    [Fact]
    public void IsAuthentic_BlankSecret_Throws()
    {
        Assert.Throws<ArgumentException>(() => NowPaymentsIpnVerifier.IsAuthentic(" ", NestedKeyListSignature, NestedBody));
    }
}
