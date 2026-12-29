using FlowForge.Models.Pagination;
using Xunit;

namespace FlowForge.UnitTests.Models.Pagination;

public class MetaDataTests
{
    [Theory]
    [InlineData(1, 3, false, false)]
    [InlineData(1, 11, false, true)]
    [InlineData(2, 11, true, true)]
    [InlineData(3, 11, true, false)]
    [InlineData(1, 0, false, false)]
    public void MetadataDescribesPagePosition(int page, long totalCount, bool hasPrevious, bool hasNext)
    {
        MetaData metadata = new PagedList<int>([], totalCount, page, 5).MetaData;

        Assert.Equal(page, metadata.CurrentPage);
        Assert.Equal(5, metadata.PageSize);
        Assert.Equal(totalCount, metadata.TotalCount);
        Assert.Equal(totalCount == 11 ? 3 : totalCount == 3 ? 1 : 0, metadata.TotalPages);
        Assert.Equal(hasPrevious, metadata.HasPrevious);
        Assert.Equal(hasNext, metadata.HasNext);
    }
}
