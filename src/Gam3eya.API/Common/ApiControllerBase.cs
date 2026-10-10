using Gam3eya.Contracts.Responses;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Common;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult Success<T>(
        T data,
        string message = "Request completed successfully.",
        int statusCode = StatusCodes.Status200OK)
    {
        return StatusCode(
            statusCode,
            ApiResponse<T>.Ok(data, message, statusCode));
    }

    protected IActionResult Success(
        string message = "Request completed successfully.",
        int statusCode = StatusCodes.Status200OK)
    {
        return StatusCode(
            statusCode,
            ApiResponse.Ok(message, statusCode));
    }

    protected IActionResult CreatedResponse<T>(
        T data,
        string message = "Resource created successfully.")
    {
        return Success(data, message, StatusCodes.Status201Created);
    }
}
