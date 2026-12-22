using QuestPDF.Fluent;
using Coldwire.QuestPDF.Html.Rendering;
using QuestPDF.Infrastructure;

namespace Coldwire.QuestPDF.Html.Tests;

public class StyleStackTests
{
    [Fact]
    public void Scope_pops_on_dispose_even_when_an_exception_is_thrown()
    {
        var stack = new StyleStack(TextStyle.Default);
        Assert.Equal(0, stack.Depth);

        try
        {
            using (stack.Push(s => s.Bold()))
            {
                Assert.Equal(1, stack.Depth);
                using (stack.Push(s => s.Italic()))
                {
                    Assert.Equal(2, stack.Depth);
                }

                Assert.Equal(1, stack.Depth);
                throw new InvalidOperationException();
            }
        }
        catch (InvalidOperationException)
        {
        }

        Assert.Equal(0, stack.Depth);
    }
}
