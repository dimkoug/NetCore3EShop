using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;

namespace ShopProject.Api.Controllers.Manage;

/// <summary>Customers register themselves; the owner looks after their groups and benefits.</summary>
[ApiController, Route("api/manage/customers"), Authorize(Roles = Roles.Owner)]
public class ManageCustomersController(ICrudService<CustomerModel> customers, IOwnerList<CustomerModel> list) : ControllerBase
{
    /// <param name="q">A part of the email address.</param>
    [HttpGet]
    public Task<PagedResult<CustomerModel>> List(int page = 1, string? q = null) => list.SearchAsync(q, page, ListSizes.Page);

    /// <summary>The customers with these ids, or otherwise the first ones whose email contains the text.</summary>
    [HttpGet("options")]
    public async Task<IEnumerable<Option>> Options([FromQuery] int[] ids, string? q = null)
    {
        var found = ids.Length > 0 ? await list.FindManyAsync(ids) : (await list.SearchAsync(q, 1, ListSizes.Options)).Items;
        return found.Select(c => new Option(c.Id, c.Email!));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CustomerModel>> Get(int id) =>
        await customers.GetAsync(id) is { } model ? model : NotFound();

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Put(int id, CustomerModel model)
    {
        model.Id = id;
        return await customers.UpdateAsync(model) ? NoContent() : NotFound();
    }
}

[Route("api/manage/loyalty-levels")]
public class ManageLoyaltyLevelsController(ICrudService<LoyaltyLevelModel> service) : ManageController<LoyaltyLevelModel>(service);
