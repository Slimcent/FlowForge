using FlowForge.Models.Pagination;
using Xunit;

namespace FlowForge.UnitTests.Models.Pagination;

public class PagedResponseTests
{
    [Fact]
    public void ResponseContractRetainsSourceMetadataAndProjectedItems()
    {
        PagedList<int> page = new([7], 3, 2, 1);
        PagedResponse<string> response = new()
        {
            MetaData = page.MetaData,
            Items = page.Select(item => $"Item {item}").ToList()
        };

        Assert.Same(page.MetaData, response.MetaData);
        Assert.Equal(3, response.MetaData!.TotalCount);
        Assert.Equal("Item 7", Assert.Single(response.Items!));
    }
}
