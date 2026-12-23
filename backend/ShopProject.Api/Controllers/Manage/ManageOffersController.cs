using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Application.Promotions;

namespace ShopProject.Api.Controllers.Manage;

public sealed record VoucherRequest(int Count);

/// <param name="Group">Only customers of this group. Everyone if it is empty.</param>
public sealed record VoucherEmailRequest(string? Group);

public sealed record VoucherEmailResult(int Sent);

public sealed record SpecialPriceRequest(decimal Price);

/// <param name="Values">What to fill in, by the name of the field of an offer.</param>
/// <param name="ToDo">What the owner still has to choose, if anything.</param>
public sealed record ReadyMadeOffer(string Title, string Example, string? ToDo, IReadOnlyDictionary<string, string> Values);

public sealed record ReadyMadeOffers(string Title, IEnumerable<ReadyMadeOffer> Templates);

[Route("api/manage/offers")]
public class ManageOffersController(ICrudService<OfferModel> service, IVoucherService vouchers)
    : ManageController<OfferModel>(service)
{
    /// <summary>Every kind of offer, to start a new one from.</summary>
    [HttpGet("templates")]
    public IEnumerable<ReadyMadeOffers> Templates([FromServices] ShopSettings settings, [FromServices] TimeProvider clock)
    {
        var now = settings.LocalNow(clock);
        return OfferTemplates.Groups.Select(group => new ReadyMadeOffers(group.Title, group.Templates.Select(t =>
            new ReadyMadeOffer(t.Title, t.Example, t.ToDo, OfferTemplates.Values(t, now)
                .ToDictionary(v => JsonNamingPolicy.CamelCase.ConvertName(v.Key), v => v.Value)))));
    }

    [HttpGet("{id:int}/prices")]
    public async Task<ActionResult<List<SpecialPriceModel>>> Prices(int id, [FromServices] ISpecialPrices prices) =>
        await prices.ListAsync(id) is { } found ? found : NotFound();

    /// <summary>Gives a product its price in this offer, instead of an earlier one.</summary>
    [HttpPut("{id:int}/prices/{productId:int}")]
    public async Task<IActionResult> PutPrice(int id, int productId, SpecialPriceRequest request, [FromServices] ISpecialPrices prices) =>
        await prices.SetAsync(id, productId, request.Price) ? NoContent() : NotFound();

    [HttpDelete("{id:int}/prices/{productId:int}")]
    public async Task<IActionResult> DeletePrice(int id, int productId, [FromServices] ISpecialPrices prices) =>
        await prices.RemoveAsync(id, productId) ? NoContent() : NotFound();

    [HttpGet("{id:int}/vouchers")]
    public async Task<ActionResult<List<VoucherModel>>> Vouchers(int id) =>
        await Service.GetAsync(id) is null ? NotFound() : await vouchers.ListAsync(id);

    /// <summary>Makes single-use codes.</summary>
    [HttpPost("{id:int}/vouchers")]
    public async Task<IActionResult> CreateVouchers(int id, VoucherRequest request)
    {
        if (await Service.GetAsync(id) is null) return NotFound();
        await vouchers.CreateAsync(id, request.Count);
        return NoContent();
    }

    /// <summary>Emails a code to each customer who wants emails about offers and has none for this offer yet.</summary>
    [HttpPost("{id:int}/vouchers/email")]
    public async Task<ActionResult<VoucherEmailResult>> EmailVouchers(int id, VoucherEmailRequest request)
    {
        if (await Service.GetAsync(id) is null) return NotFound();
        return new VoucherEmailResult(await vouchers.EmailAsync(id, request.Group));
    }
}
