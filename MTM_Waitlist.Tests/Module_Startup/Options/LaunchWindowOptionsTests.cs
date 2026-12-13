using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Startup.Options;

namespace MTM_Waitlist.Tests.Module_Startup;

/// <summary>
/// The launch window's size setting: its defaults, its square shape, and the floor below which a stated figure is
/// treated as unusable rather than applied.
/// </summary>
[TestClass]
public sealed class LaunchWindowOptionsTests
{
    [TestMethod]
    public void Model_LaunchWindowOptionsTests_Defaults_OpenTheSurfaceSquare()
    {
        var options = new LaunchWindowOptions();

        Assert.AreEqual(
            options.Width,
            options.Height,
            "the launch surface opens square, so its two default figures are one figure stated twice.");
        Assert.IsTrue(options.IsUsable, "the defaults are usable without any setting being supplied.");
    }

    [TestMethod]
    public void Model_LaunchWindowOptionsTests_IsUsable_AWidthBelowTheFloorIsNotUsable()
    {
        var options = new LaunchWindowOptions
        {
            Width = LaunchWindowOptions.MinimumUsableWidth - 1,
        };

        Assert.IsFalse(options.IsUsable, "a width below the floor cannot draw the surface, so it is not applied.");
    }

    [TestMethod]
    public void Model_LaunchWindowOptionsTests_IsUsable_AHeightBelowTheFloorIsNotUsable()
    {
        var options = new LaunchWindowOptions
        {
            Height = LaunchWindowOptions.MinimumUsableHeight - 1,
        };

        Assert.IsFalse(options.IsUsable, "a height below the floor cannot draw the surface, so it is not applied.");
    }
}
