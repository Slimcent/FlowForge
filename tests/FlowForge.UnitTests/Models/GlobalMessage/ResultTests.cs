using FlowForge.Models.Results;
using Xunit;

namespace FlowForge.UnitTests.Models.GlobalMessage;

public class ResultTests
{
    [Fact]
    public void SuccessShouldCreateSuccessfulResult()
    {
        Result<string> result = Result<string>.Success("value");

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal("value", result.Value);
        Assert.Null(result.Error);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void CreatedShouldCreateSuccessfulResult()
    {
        Result<string> result = Result<string>.Created("value");

        Assert.Equal(ResultStatus.Created, result.Status);
        Assert.Equal("value", result.Value);
        Assert.Null(result.Error);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void NoContentShouldCreateSuccessfulResultWithoutValue()
    {
        Result<string> result = Result<string>.NoContent();

        Assert.Equal(ResultStatus.NoContent, result.Status);
        Assert.Null(result.Value);
        Assert.Null(result.Error);
        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(ResultStatus.ValidationError)]
    [InlineData(ResultStatus.NotFound)]
    [InlineData(ResultStatus.Conflict)]
    [InlineData(ResultStatus.Unauthorized)]
    [InlineData(ResultStatus.Forbidden)]
    public void FailureResultShouldNotBeSuccessful(ResultStatus status)
    {
        Result<string> result = status switch
        {
            ResultStatus.ValidationError => Result<string>.ValidationError("error"),
            ResultStatus.NotFound => Result<string>.NotFound("error"),
            ResultStatus.Conflict => Result<string>.Conflict("error"),
            ResultStatus.Unauthorized => Result<string>.Unauthorized("error"),
            ResultStatus.Forbidden => Result<string>.Forbidden("error"),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        Assert.Equal(status, result.Status);
        Assert.Null(result.Value);
        Assert.Equal("error", result.Error);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void FromFailureShouldConvertFailureResult()
    {
        Result<int> source = Result<int>.NotFound("Item not found.");

        Result<string> result = Result<string>.FromFailure(source);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        Assert.Null(result.Value);
        Assert.Equal("Item not found.", result.Error);
        Assert.False(result.IsSuccess);
    }

    [Theory]
    [InlineData(ResultStatus.Success)]
    [InlineData(ResultStatus.Created)]
    [InlineData(ResultStatus.NoContent)]
    public void FromFailureRejectsAllSuccessfulResults(ResultStatus status)
    {
        Result<int> source = status switch
        {
            ResultStatus.Success => Result<int>.Success(1),
            ResultStatus.Created => Result<int>.Created(1),
            ResultStatus.NoContent => Result<int>.NoContent(),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Result<string>.FromFailure(source));

        Assert.Equal("A successful result cannot be converted to a failure result.", exception.Message);
    }
}
