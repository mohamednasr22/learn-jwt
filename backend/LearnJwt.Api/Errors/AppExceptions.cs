using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LearnJwt.Api.Errors;

/// <summary>Thrown by services; <see cref="AppExceptionHandler"/> turns it into a ProblemDetails response.</summary>
public abstract class AppException(int statusCode, string title, string detail) : Exception(detail)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
}

public sealed class BadRequestException(string detail)
    : AppException(StatusCodes.Status400BadRequest, "Bad Request", detail);

public sealed class ForbiddenException(string detail)
    : AppException(StatusCodes.Status403Forbidden, "Forbidden", detail);

public sealed class NotFoundException(string detail)
    : AppException(StatusCodes.Status404NotFound, "Not Found", detail);

public sealed class ConflictException(string detail)
    : AppException(StatusCodes.Status409Conflict, "Conflict", detail);

public sealed class AppExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        if (exception is not AppException app)
            return false; // falls through to the default 500 response

        httpContext.Response.StatusCode = app.StatusCode;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = app.StatusCode,
                Title = app.Title,
                Detail = app.Message
            }
        });
    }
}
