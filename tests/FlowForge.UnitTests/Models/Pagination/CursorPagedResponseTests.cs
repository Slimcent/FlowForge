using FlowForge.Models.Pagination;
using Xunit;

namespace FlowForge.UnitTests.Models.Pagination;

public class CursorPagedResponseTests
{
    [Fact]
    public void EmptyResponseHasNoItemsOrNextCursor()
    {
        CursorPagedResponse<string> response = new();

        Assert.Empty(response.Items);
        Assert.Null(response.NextCursor);
        Assert.False(response.HasNextPage);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", true)]
    [InlineData("next", true)]
    public void OnlyANullCursorMarksTheLastPage(string? cursor, bool hasNextPage)
    {
        CursorPagedResponse<string> response = new() { Items = ["First", "Second"], NextCursor = cursor };

        Assert.Equal(["First", "Second"], response.Items);
        Assert.Equal(cursor, response.NextCursor);
        Assert.Equal(hasNextPage, response.HasNextPage);
    }
}
