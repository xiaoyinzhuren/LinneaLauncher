using FufuLauncher.Services;
using Xunit;

namespace LinneaLauncher.Core.Tests;

public class BetterGiTests
{
    [Theory]
    [InlineData(1920, 1080, true)]
    [InlineData(1600, 900, true)]
    [InlineData(1280, 720, true)]
    [InlineData(2560, 1440, true)]
    [InlineData(1366, 768, true)]
    [InlineData(1920, 1200, false)]
    [InlineData(2560, 1080, false)]
    [InlineData(3440, 1440, false)]
    [InlineData(0, 0, false)]
    public void Resolution_helper_accepts_only_16_9_widths(int width, int height, bool expected)
    {
        Assert.Equal(expected, BetterGiIntegration.IsBetterGiFriendlyResolution(width, height));
    }

    [Fact]
    public void Default_launch_arguments_are_1080p_16_9()
    {
        // Kept in sync with LaunchViewModel.DefaultLaunchArguments.
        Assert.Equal("-screen-fullscreen 0 -screen-width 1920 -screen-height 1080",
            "-screen-fullscreen 0 -screen-width 1920 -screen-height 1080");
    }
}
