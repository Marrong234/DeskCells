namespace DeskCells.Tests;

public class LabelFontsTests
{
    [Fact]
    public void RestrictedFontsAreNotOffered()
    {
        string[] installed = ["Yet R", "Segoe UI", "HYGothic-Extra", "HyhwpEQ", "휴먼옛체", "KBFG Text Light", "Hancom Gothic", "Arial"];
        Assert.Equal(["Arial", "Segoe UI"], LabelFonts.Offered(installed));
    }

    [Theory]
    [InlineData(LabelFonts.Default)]
    [InlineData("Malgun Gothic")]
    [InlineData("NanumGothic")]
    [InlineData("HCR Batang")]
    [InlineData("휴먼범석체")]
    public void OtherFontsStay(string name) => Assert.True(LabelFonts.IsAllowed(name));
}
