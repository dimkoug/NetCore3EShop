using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Customers;

namespace ShopProject.Api.Controllers;

public sealed record BirthdayRequest(DateOnly Birthday);

/// <summary>The points, credit and other benefits of the signed-in customer.</summary>
[ApiController, Route("api/account"), Authorize]
public class AccountController(IAccountService accounts) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private string Email => User.Identity!.Name!;

    [HttpGet]
    public Task<AccountModel> Get() => accounts.GetAsync(UserId, Email);

    /// <summary>Can only be done once.</summary>
    [HttpPut("birthday")]
    public async Task<AccountModel> PutBirthday(BirthdayRequest request)
    {
        await accounts.EnterBirthdayAsync(UserId, Email, request.Birthday);
        return await Get();
    }
}
