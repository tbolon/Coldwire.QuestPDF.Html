using Coldwire.QuestPDF.Html.Conversion;

namespace Coldwire.QuestPDF.Html.Tests;

public class CssColorTests
{
    [Fact]
    public void Named_color_table_matches_the_platform_table()
    {
        int checkedCount = 0;
        foreach (var pair in CssColor.NamedColors)
        {
            // Écarts connus avec System.Drawing de .NET Framework : la valeur CSS fait foi.
            if (pair.Key == "darkseagreen")
            {
                Assert.Equal("#8FBC8F", pair.Value);
                checkedCount++;
                continue;
            }

            if (pair.Key == "rebeccapurple")
            {
                Assert.Equal("#663399", pair.Value);
                continue;
            }

            var color = System.Drawing.Color.FromName(pair.Key.Replace("grey", "gray"));
            Assert.True(color.IsKnownColor, pair.Key);
            Assert.Equal($"#{color.R:X2}{color.G:X2}{color.B:X2}", pair.Value);
            checkedCount++;
        }

        Assert.Equal(147, checkedCount);
    }

    [Theory]
    [InlineData("#abc", "#AABBCC")]
    [InlineData("#AbCdEf", "#ABCDEF")]
    [InlineData("  navy ", "#000080")]
    [InlineData("rgb(1,2,3)", "#010203")]
    [InlineData("rgb( 1 , 2 , 3 )", "#010203")]
    [InlineData("rgb(0%,50%,100%)", "#0080FF")]
    [InlineData("rgb(12.4, 12.6, 0)", "#0C0D00")]
    public void Valid(string input, string expected)
    {
        Assert.True(CssColor.TryParse(input, out string hex, out string? failure));
        Assert.Equal(expected, hex);
        Assert.Null(failure);
    }

    [Theory]
    [InlineData("hsl(0,100%,50%)", "hsl()")]
    [InlineData("hsla(0,100%,50%,1)", "hsl()")]
    [InlineData("rgba(0,0,0,1)", "rgba()")]
    [InlineData("windowtext", "windowtext")]
    [InlineData("transparent", "keyword")]
    [InlineData("", "invalid")]
    [InlineData("#", "invalid")]
    [InlineData("#12345", "invalid")]
    [InlineData("rgb(1,2,3", "invalid")]
    [InlineData("rgb(1;2;3)", "invalid")]
    public void Refused(string input, string expectedFailure)
    {
        Assert.False(CssColor.TryParse(input, out string hex, out string? failure));
        Assert.Equal(string.Empty, hex);
        Assert.Equal(expectedFailure, failure);
    }
}
