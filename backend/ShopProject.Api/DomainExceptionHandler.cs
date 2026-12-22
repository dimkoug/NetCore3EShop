using Microsoft.AspNetCore.Diagnostics;
using ShopProject.Domain.Common;

namespace ShopProject.Api;

/// <summary>Answers a broken business rule with 400 and its message, which is written for the user.</summary>
public class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not DomainException) return ValueTask.FromResult(false);

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return problems.TryWriteAsync(new()
        {
            HttpContext = context, ProblemDetails = { Status = StatusCodes.Status400BadRequest, Detail = exception.Message }
        });
    }
}
