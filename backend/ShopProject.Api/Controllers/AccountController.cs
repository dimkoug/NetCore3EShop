using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Customers;

namespace ShopProject.Api.Controllers;

public sealed record BirthdayRequest(DateOnly Birthday);

/// <summary>The benefits of an account, and whose it is.</summary>
public sealed record AccountResponse(
    int Points, decimal Credit, string ReferralCode, DateOnly? Birthday, IReadOnlyList<string> Groups, string Email,
    IReadOnlyList<string> Roles);

/// <summary>The points, credit and other benefits of the signed-in customer.</summary>
[ApiController, Route("api/account"), Authorize]
public class AccountController(IAccountService accounts) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private string Email => User.Identity!.Name!;

    [HttpGet]
    public async Task<AccountResponse> Get()
    {
        var a = await accounts.GetAsync(UserId, Email);
        return new AccountResponse(a.Points, a.Credit, a.ReferralCode, a.Birthday, a.Groups, Email,
            [.. User.FindAll(ClaimTypes.Role).Select(c => c.Value)]);
    }

    /// <summary>Can only be done once.</summary>
    [HttpPut("birthday")]
    public async Task<AccountResponse> PutBirthday(BirthdayRequest request)
    {
        await accounts.EnterBirthdayAsync(UserId, Email, request.Birthday);
        return await Get();
    }
}
