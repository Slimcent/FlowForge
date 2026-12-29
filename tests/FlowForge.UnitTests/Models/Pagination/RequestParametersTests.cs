using FlowForge.Models.Pagination;
using Xunit;

namespace FlowForge.UnitTests.Models.Pagination;

public class RequestParametersTests
{
    [Fact]
    public void RequestDefaultsToFirstPageAndTenItems()
    {
        TestParameters parameters = new();

        Assert.Equal(1, parameters.PageNumber);
        Assert.Equal(10, parameters.PageSize);
        Assert.Null(parameters.OrderBy);
        Assert.Null(parameters.SearchTerm);
    }

    [Theory]
    [InlineData(-5, 0, 1, 1)]
    [InlineData(0, -5, 1, 1)]
    [InlineData(3, 101, 3, 100)]
    public void RequestNormalisesPageNumberAndCapsPageSize(int page, int size, int expectedPage, int expectedSize)
    {
        TestParameters parameters = new() { PageNumber = page, PageSize = size };

        Assert.Equal(expectedPage, parameters.PageNumber);
        Assert.Equal(expectedSize, parameters.PageSize);
    }

    private sealed class TestParameters : RequestParameters
    {
    }
}
