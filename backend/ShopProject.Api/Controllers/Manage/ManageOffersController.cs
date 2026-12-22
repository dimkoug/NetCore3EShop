using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Application.Promotions;

namespace ShopProject.Api.Controllers.Manage;

public sealed record VoucherRequest(int Count);

[Route("api/manage/offers")]
public class ManageOffersController(ICrudService<OfferModel> service, IVoucherService vouchers)
    : ManageController<OfferModel>(service)
{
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
}
