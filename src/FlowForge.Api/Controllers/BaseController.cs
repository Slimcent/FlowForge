using FlowForge.Api.Infrastructures;
using Microsoft.AspNetCore.Mvc;

namespace FlowForge.Api.Controllers;

[Produces("application/json")]
public abstract class BaseController : ControllerBase
{
    [NonAction]
    public override OkObjectResult Ok(object? value)
    {
        SuccessResponse response = new() { Data = value, Success = true };
        return base.Ok(response);
    }

    [NonAction]
    public new OkObjectResult Ok()
    {
        SuccessResponse response = new() { Success = true };
        return base.Ok(response);
    }

    [NonAction]
    public new NotFoundObjectResult NotFound()
    {
        SuccessResponse response = new() { Success = false };
        return base.NotFound(response);
    }

    [NonAction]
    public OkObjectResult Invalid()
    {
        SuccessResponse response = new() { Success = false };
        return base.Ok(response);
    }

    [NonAction]
    public OkObjectResult Error()
    {
        SuccessResponse response = new() { Success = false };
        return base.Ok(response);
    }
}
