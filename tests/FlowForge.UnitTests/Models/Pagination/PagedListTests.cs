using FlowForge.Models.Pagination;
using Xunit;

namespace FlowForge.UnitTests.Models.Pagination;

public class PagedListTests
{
    [Fact]
    public void InMemoryPaginationRetainsOrderingAndEnumeratesStreamingSourcesOnce()
    {
        int[] source = [10, 20, 30, 40, 50];
        int enumerations = 0;

        IEnumerable<int> Stream()
        {
            enumerations++;
            foreach (int item in source)
            {
                yield return item;
            }
        }

        PagedList<int> materialised = PagedList<int>.ToPagedList(source, 2, 2);
        PagedList<int> streamed = PagedList<int>.ToPagedList(Stream(), 2, 2);
        Assert.Equal([30, 40], materialised);
        Assert.Equal(materialised.ToArray(), streamed.ToArray());
        Assert.Equal(5, streamed.MetaData.TotalCount);
        Assert.Equal(1, enumerations);
    }

    [Fact]
    public void MetadataAndOffsetHandleIntegerBoundaries()
    {
        Assert.Equal(long.MaxValue, new PagedList<int>([], long.MaxValue, 1, 1).MetaData.TotalPages);
        Assert.Equal(long.MaxValue / 2 + 1, new PagedList<int>([], long.MaxValue, 1, 2).MetaData.TotalPages);
        Assert.Equal(int.MaxValue - 1, PagedList<int>.GetOffset(int.MaxValue, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PagedList<int>.ToPagedList([1], int.MaxValue, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => PagedList<int>.ToPagedList([1], 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PagedList<int>.ToPagedList([1], 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PagedList<int>([], -1, 1, 1));
    }


    [Fact]
    public void PageBeyondTheEndRetainsTheTotalCountAndPageNumber()
    {
        PagedList<int> page = PagedList<int>.ToPagedList([1, 2, 3], 3, 2);

        Assert.Empty(page);
        Assert.Equal(3, page.MetaData.CurrentPage);
        Assert.Equal(3, page.MetaData.TotalCount);
        Assert.Equal(2, page.MetaData.TotalPages);
        Assert.True(page.MetaData.HasPrevious);
        Assert.False(page.MetaData.HasNext);
    }
}
