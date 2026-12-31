using FlowForge.Api.Controllers;
using FlowForge.Api.Extensions;
using FlowForge.Api.Infrastructures;
using FlowForge.Api.Middlewares;
using FlowForge.Models.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace FlowForge.UnitTests.Api.Extensions;

public class ResultActionResultExtensionsTests
{
    private static ControllerBase CreateController()
    {
        DefaultHttpContext httpContext = new();
        httpContext.Request.Path = "/api/v1/test";
        httpContext.TraceIdentifier = "trace-123";
        httpContext.Items[CorrelationIdMiddleware.CorrelationIdItemName] = "correlation-123";

        ControllerContext controllerContext = new()
        {
            HttpContext = httpContext
        };

        TestController controller = new()
        {
            ControllerContext = controllerContext
        };

        return controller;
    }

    [Fact]
    public void ToActionResultWithSuccessShouldReturnOk()
    {
        ControllerBase controller = CreateController();
        Result<string> result = Result<string>.Success("Success");

        IActionResult actionResult = result.ToActionResult(controller);

        OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);

        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Equal("Success", okResult.Value);
    }

    [Fact]
    public void ToActionResultWithCreatedShouldReturnCreated()
    {
        ControllerBase controller = CreateController();
        Result<string> result = Result<string>.Created("Created");

        IActionResult actionResult = result.ToActionResult(controller);

        ObjectResult objectResult = Assert.IsType<ObjectResult>(actionResult);

        Assert.Equal(StatusCodes.Status201Created, objectResult.StatusCode);
        Assert.Equal("Created", objectResult.Value);
    }

    [Fact]
    public void ToActionResultWithNoContentShouldReturnNoContent()
    {
        ControllerBase controller = CreateController();
        Result<string> result = Result<string>.NoContent();

        IActionResult actionResult = result.ToActionResult(controller);

        NoContentResult noContentResult = Assert.IsType<NoContentResult>(actionResult);

        Assert.Equal(StatusCodes.Status204NoContent, noContentResult.StatusCode);
    }

    [Fact]
    public void ToActionResultWithValidationErrorShouldReturnBadRequestProblemDetails()
    {
        ControllerBase controller = CreateController();
        Result<string> result = Result<string>.ValidationError("Invalid data");

        IActionResult actionResult = result.ToActionResult(controller);

        ObjectResult objectResult = Assert.IsType<ObjectResult>(actionResult);
        ProblemDetails problemDetails = Assert.IsType<ProblemDetails>(objectResult.Value);

        Assert.Equal(StatusCodes.Status400BadRequest, objectResult.StatusCode);
        Assert.Equal(StatusCodes.Status400BadRequest, problemDetails.Status);
        Assert.Equal("Validation error", problemDetails.Title);
        Assert.Equal("Invalid data", problemDetails.Detail);
        Assert.Equal("/api/v1/test", problemDetails.Instance);
        Assert.Equal("trace-123", problemDetails.Extensions["traceId"]);
        Assert.Equal("correlation-123", problemDetails.Extensions["correlationId"]);
    }

    [Fact]
    public void ToActionResultWithNotFoundShouldReturnNotFoundProblemDetails()
    {
        ControllerBase controller = CreateController();
        Result<string> result = Result<string>.NotFound("Resource missing");

        IActionResult actionResult = result.ToActionResult(controller);

        ObjectResult objectResult = Assert.IsType<ObjectResult>(actionResult);
        ProblemDetails problemDetails = Assert.IsType<ProblemDetails>(objectResult.Value);

        Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
        Assert.Equal("Resource not found", problemDetails.Title);
        Assert.Equal("Resource missing", problemDetails.Detail);
    }

    [Fact]
    public void ToActionResultWithConflictShouldReturnConflictProblemDetails()
    {
        ControllerBase controller = CreateController();
        Result<string> result = Result<string>.Conflict("Resource already exists");

        IActionResult actionResult = result.ToActionResult(controller);

        ObjectResult objectResult = Assert.IsType<ObjectResult>(actionResult);
        ProblemDetails problemDetails = Assert.IsType<ProblemDetails>(objectResult.Value);

        Assert.Equal(StatusCodes.Status409Conflict, objectResult.StatusCode);
        Assert.Equal("Conflict", problemDetails.Title);
        Assert.Equal("Resource already exists", problemDetails.Detail);
    }

    [Fact]
    public void ToActionResultWithUnauthorizedShouldReturnUnauthorizedProblemDetails()
    {
        ControllerBase controller = CreateController();
        Result<string> result = Result<string>.Unauthorized("Authentication required");

        IActionResult actionResult = result.ToActionResult(controller);

        ObjectResult objectResult = Assert.IsType<ObjectResult>(actionResult);
        ProblemDetails problemDetails = Assert.IsType<ProblemDetails>(objectResult.Value);

        Assert.Equal(StatusCodes.Status401Unauthorized, objectResult.StatusCode);
        Assert.Equal("Unauthorized", problemDetails.Title);
        Assert.Equal("Authentication required", problemDetails.Detail);
    }

    [Fact]
    public void ToActionResultWithForbiddenShouldReturnForbiddenProblemDetails()
    {
        ControllerBase controller = CreateController();
        Result<string> result = Result<string>.Forbidden("Access denied");

        IActionResult actionResult = result.ToActionResult(controller);

        ObjectResult objectResult = Assert.IsType<ObjectResult>(actionResult);
        ProblemDetails problemDetails = Assert.IsType<ProblemDetails>(objectResult.Value);

        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
        Assert.Equal("Forbidden", problemDetails.Title);
        Assert.Equal("Access denied", problemDetails.Detail);
    }

    [Fact]
    public void BaseControllerWrapsOnlySuccessfulOkValues()
    {
        BaseController controller = new TestBaseController();
        object data = new();

        OkObjectResult ok = Assert.IsType<OkObjectResult>(Result<object>.Success(data).ToActionResult(controller));
        SuccessResponse body = Assert.IsType<SuccessResponse>(ok.Value);
        Assert.True(body.Success);
        Assert.Same(data, body.Data);

        ObjectResult created = Assert.IsType<ObjectResult>(Result<object>.Created(data).ToActionResult(controller));
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        Assert.Same(data, created.Value);
        Assert.IsType<NoContentResult>(Result<object>.NoContent().ToActionResult(controller));
    }

    [Fact]
    public void MissingCorrelationIdUsesTheReferenceFallback()
    {
        ControllerBase controller = CreateController();
        controller.HttpContext.Items.Clear();

        ObjectResult error = Assert.IsType<ObjectResult>(Result<string>.Conflict("Duplicate").ToActionResult(controller));
        ProblemDetails problem = Assert.IsType<ProblemDetails>(error.Value);
        Assert.Null(problem.Type);
        Assert.Equal("Unavailable", problem.Extensions["correlationId"]);
        Assert.Equal("trace-123", problem.Extensions["traceId"]);
    }

    private sealed class TestBaseController : BaseController
    {
    }

    private class TestController : ControllerBase
    {
    }
}
