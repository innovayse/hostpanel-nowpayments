using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure;

/// <summary>
/// The options of the client: what they require and that they never print the key.
/// </summary>
public sealed class NowPaymentsClientOptionsTests
{
    /// <summary>
    /// The key used to prove it is never printed.
    /// </summary>
    private const string ApiKey = "options-key-TEST-VALUE";

    /// <summary>
    /// The options keep the environment and the key they were given.
    /// </summary>
    [Fact]
    public void Constructor_Values_AreKept()
    {
        var options = new NowPaymentsClientOptions(NowPaymentsMode.Live, ApiKey);

        Assert.Equal(NowPaymentsMode.Live, options.Mode);
        Assert.Equal(ApiKey, options.ApiKey);
    }

    /// <summary>
    /// The description of the options names the environment and hides the key.
    /// </summary>
    [Fact]
    public void ToString_Options_HidesTheKey()
    {
        var options = new NowPaymentsClientOptions(NowPaymentsMode.Sandbox, ApiKey);

        var text = options.ToString();

        Assert.DoesNotContain(ApiKey, text, StringComparison.Ordinal);
        Assert.Contains("Sandbox", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// An empty or blank key is refused.
    /// </summary>
    /// <param name="apiKey">The API key.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_EmptyKey_Throws(string apiKey)
    {
        Assert.ThrowsAny<ArgumentException>(() => new NowPaymentsClientOptions(NowPaymentsMode.Live, apiKey));
    }

    /// <summary>
    /// A missing key is refused.
    /// </summary>
    [Fact]
    public void Constructor_NullKey_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => new NowPaymentsClientOptions(NowPaymentsMode.Live, null!));
    }
}
