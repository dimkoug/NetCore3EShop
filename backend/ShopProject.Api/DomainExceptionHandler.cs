using Microsoft.AspNetCore.Diagnostics;
using ShopProject.Application.Common;
using ShopProject.Domain.Common;

namespace ShopProject.Api;

/// <summary>The account was deleted while the request was on its way.</summary>
public sealed class AccountGoneException() : DomainException("You are no longer signed in.");

/// <summary>
/// Answers a broken business rule with 400, 429 for too many requests or 401 for a deleted account, and its message for the
/// user.
/// </summary>
public class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not DomainException) return ValueTask.FromResult(false);

        var status = exception switch
        {
            TooManyRequestsException => StatusCodes.Status429TooManyRequests,
            AccountGoneException => StatusCodes.Status401Unauthorized,
            _ => StatusCodes.Status400BadRequest
        };
        context.Response.StatusCode = status;
        return problems.TryWriteAsync(new()
        {
            HttpContext = context, ProblemDetails = { Status = status, Detail = exception.Message }
        });
    }
}
