using FufuLauncher.Services;
using Xunit;

namespace LinneaLauncher.Core.Tests;

public class PluginGameVersionTests
{
    [Theory]
    [InlineData("7.3", "7.3.0", PluginGameVersionSupport.Supported)]
    [InlineData("7.3", "7.3.1", PluginGameVersionSupport.Supported)] // "7.3" is a 2-part prefix rule -> matches 7.3.x
    [InlineData("7.3.0", "7.3.0", PluginGameVersionSupport.Supported)]
    [InlineData(">=7.3", "7.3.0", PluginGameVersionSupport.Supported)]
    [InlineData(">=7.3", "7.2.0", PluginGameVersionSupport.Unsupported)]
    [InlineData("7.3", "7.2.0", PluginGameVersionSupport.Unsupported)]
    [InlineData("7.3", "7.4.0", PluginGameVersionSupport.Unsupported)]
    [InlineData("7.3.1", "7.3.0", PluginGameVersionSupport.Unsupported)]
    [InlineData(null, "7.3.0", PluginGameVersionSupport.Unspecified)]
    [InlineData("", "7.3.0", PluginGameVersionSupport.Unspecified)]
    public void Evaluate_matches_7_3_requests_against_7_3_0(string? rule, string gameVersion,
        PluginGameVersionSupport expected)
    {
        var status = PluginGameVersionGuard.Evaluate(rule, gameVersion);
        Assert.Equal(expected, status.Support);
    }

    [Fact]
    public void Unspecified_rule_is_never_blocked()
    {
        var status = PluginGameVersionGuard.Evaluate(null, "7.2.0");
        Assert.False(status.IsBlocked);
    }
}
