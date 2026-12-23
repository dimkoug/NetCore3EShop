using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Customers;
using ShopProject.Domain.Ordering;

namespace ShopProject.Api.Controllers;

public sealed record BirthdayRequest(DateOnly Birthday);

public sealed record NewsRequest(bool Wanted);

public sealed record StopNewsRequest([Required] string Key);

/// <summary>The benefits of an account, and whose it is.</summary>
public sealed record AccountResponse(
    int Points, decimal Credit, string ReferralCode, DateOnly? Birthday, IReadOnlyList<string> Groups, bool WantsNews, string Email,
    IReadOnlyList<string> Roles);

public sealed record AddressResponse(
    int Id, string FirstName, string LastName, string AddressLine1, string? AddressLine2, string ZipCode, string City, string Email,
    string? State, string? PhoneNumber, string Country)
{
    public static AddressResponse From(int id, CustomerDetails d) => new(
        id, d.FirstName, d.LastName, d.AddressLine1, d.AddressLine2, d.ZipCode, d.City, d.Email, d.State, d.PhoneNumber, d.Country);
}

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
        return new AccountResponse(a.Points, a.Credit, a.ReferralCode, a.Birthday, a.Groups, a.WantsNews, Email,
            [.. User.FindAll(ClaimTypes.Role).Select(c => c.Value)]);
    }

    /// <summary>For the next order, the last one first.</summary>
    [HttpGet("addresses")]
    public async Task<IEnumerable<AddressResponse>> Addresses() =>
        (await accounts.ListAddressesAsync(UserId)).Select(a => AddressResponse.From(a.Id, a.Details));

    [HttpDelete("addresses/{id:int}")]
    public async Task<IActionResult> DeleteAddress(int id) => await accounts.RemoveAddressAsync(UserId, id) ? NoContent() : NotFound();

    /// <summary>Whether to get emails about offers.</summary>
    [HttpPut("news")]
    public async Task<AccountResponse> PutNews(NewsRequest request)
    {
        await accounts.ChooseNewsAsync(UserId, Email, request.Wanted);
        return await Get();
    }

    /// <summary>For the link in these emails, which has to work without a sign-in.</summary>
    [HttpPost("news/stop"), AllowAnonymous]
    public async Task<IActionResult> StopNews(StopNewsRequest request)
    {
        await accounts.StopNewsAsync(request.Key);
        return NoContent();
    }

    /// <summary>Can only be done once.</summary>
    [HttpPut("birthday")]
    public async Task<AccountResponse> PutBirthday(BirthdayRequest request)
    {
        await accounts.EnterBirthdayAsync(UserId, Email, request.Birthday);
        return await Get();
    }
}
