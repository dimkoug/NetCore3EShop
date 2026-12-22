using Microsoft.AspNetCore.Diagnostics;
using ShopProject.Application.Common;
using ShopProject.Domain.Common;

namespace ShopProject.Api;

/// <summary>Answers a broken business rule with 400, or 429 for too many requests, and its message for the user.</summary>
public class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not DomainException) return ValueTask.FromResult(false);

        var status = exception is TooManyRequestsException ? StatusCodes.Status429TooManyRequests : StatusCodes.Status400BadRequest;
        context.Response.StatusCode = status;
        return problems.TryWriteAsync(new()
        {
            HttpContext = context, ProblemDetails = { Status = status, Detail = exception.Message }
        });
    }
}
