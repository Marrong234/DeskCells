namespace DesktopZones.Tests;

public class SmokeTests
{
    // Placeholder that checks the project wiring; replace with grid and geometry tests in PoC 4 and 5.
    [Fact]
    public void AppAssemblyIsReferenced() =>
        Assert.Equal("DesktopZones", typeof(App).Assembly.GetName().Name);
}
