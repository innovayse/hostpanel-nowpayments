using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure.Webhooks;

/// <summary>
/// The signature check against HMAC SHA-512 digests computed independently (with Python's <c>hmac</c>) over the key-sorted
/// JavaScript text of each body, so the plugin is not checked against itself.
/// </summary>
public class NowPaymentsIpnVerifierTests
{
    /// <summary>The secret the fixed digests were made with.</summary>
    private const string Secret = "secret-1";

    /// <summary>A nested body, signed over <c>{"a":{"c":"x","d":[3,1]},"b":1}</c>.</summary>
    private const string NestedBody = """{ "b": 1, "a": { "d": [3, 1], "c": "x" } }""";

    /// <summary>The digest of <see cref="NestedBody"/>.</summary>
    private const string NestedSignature =
        "d8dec75bcd467576d07e1c7121be5f306450d51c3387e5210242cd801cdab0856c83f6fd35f61ec7739327d47e08cbebf46c54110cc2a74b71253e7f73871489";

    /// <summary>A body with unusual numbers, signed over <c>{"n":[5,1e-7,100,0.5,1e+21,123456789012345680000,0,1.1]}</c>.</summary>
    private const string NumbersBody = """{"n":[5.0,1e-7,100,0.5,1e21,123456789012345680000,-0,1.10]}""";

    /// <summary>The digest of <see cref="NumbersBody"/>.</summary>
    private const string NumbersSignature =
        "c634f3738b2c5e1b4b63a06b628d5d4e34063cac1ea0dd186f1d36081fdcadf514ad16f7475a2b57a6d66120a88d67c6e91ca3f3880fc0f26957b091ebe729f1";

    /// <summary>A body with escapes and non-ASCII text.</summary>
    private const string StringsBody = """{"z":null,"t":true,"s":"a\"b\\c\n\u0001é/","f":false}""";

    /// <summary>The digest of <see cref="StringsBody"/>.</summary>
    private const string StringsSignature =
        "84d58fa7cbbc4541bd759a6fe66f7ed2bd4b558aac2fc9b4450a3976a1841a31b4ad7662eae7f72d2df97ecdb80db11946469b7ce8a2b42ac2f938ae9c72d8e5";

    /// <summary>Each body is genuine under the digest made for it.</summary>
    /// <param name="body">The body.</param>
    /// <param name="signature">The digest.</param>
    [Theory]
    [InlineData(NestedBody, NestedSignature)]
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
        Assert.True(NowPaymentsIpnVerifier.IsAuthentic(Secret, " " + NestedSignature.ToUpperInvariant() + " ", NestedBody));
    }

    /// <summary>A digest made for another body, another secret or a shorter text does not match.</summary>
    [Fact]
    public void IsAuthentic_WrongDigest_IsFalse()
    {
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, NumbersSignature, NestedBody));
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic("secret-2", NestedSignature, NestedBody));
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, NestedSignature[..^1], NestedBody));
    }

    /// <summary>A missing or blank digest, and a body that is not JSON, are never genuine.</summary>
    [Fact]
    public void IsAuthentic_MissingDigestOrBadBody_IsFalse()
    {
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, null, NestedBody));
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, "  ", NestedBody));
        Assert.False(NowPaymentsIpnVerifier.IsAuthentic(Secret, NestedSignature, "{broken"));
    }

    /// <summary>A blank secret is a programming error, not a quiet rejection.</summary>
    [Fact]
    public void IsAuthentic_BlankSecret_Throws()
    {
        Assert.Throws<ArgumentException>(() => NowPaymentsIpnVerifier.IsAuthentic(" ", NestedSignature, NestedBody));
    }
}
