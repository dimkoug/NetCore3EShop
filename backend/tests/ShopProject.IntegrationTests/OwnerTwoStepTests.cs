using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Infrastructure;

namespace ShopProject.IntegrationTests;

/// <summary>The password of an owner alone does not open the management area. The other tests run with this switched off.</summary>
public class OwnerTwoStepTests(ShopFixture shop)
{
    [Fact]
    public async Task An_owner_manages_the_shop_only_with_two_step_sign_in()
    {
        await using var api = shop.Api.WithWebHostBuilder(web => web.UseSetting("Shop:OwnersNeedTwoStep", "true"));
        var email = $"{Guid.NewGuid():N}@example.com";
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = new IdentityUser { UserName = email, Email = email };
            Assert.True((await users.CreateAsync(user, ShopFixture.Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "Owner")).Succeeded);
        }
        var owner = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        Use(await owner.PostAsJsonAsync("/api/auth/login", new { email, password = ShopFixture.Password }));

        foreach (var path in new[] { "manage/orders", "manage/customers", "manage/reviews", "manage/products", "manage/shop-categories/tree" })
            Assert.Equal((path, HttpStatusCode.Forbidden), (path, (await owner.GetAsync($"/api/{path}")).StatusCode));
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.DeleteAsync("/api/tags/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync("/api/hubs/orders/negotiate?negotiateVersion=1", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/account")).StatusCode);
        Assert.True((await SecurityAsync()).GetProperty("twoFactorRequired").GetBoolean());

        var key = await (await owner.PostAsJsonAsync("/api/account/security/authenticator", new { password = ShopFixture.Password })).Content.ReadFromJsonAsync<JsonElement>();
        var code = ApiAccountTests.CodeFor(key.GetProperty("sharedKey").GetString()!);
        Use(await owner.PostAsJsonAsync("/api/account/security/two-factor", new { code, password = ShopFixture.Password }));
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/manage/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync("/api/hubs/orders/negotiate?negotiateVersion=1", null)).StatusCode);

        // A customer has the choice, and still gets nowhere here.
        var customer = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        customer.DefaultRequestHeaders.Authorization = (await shop.SignedInApiClientAsync(ShopFixture.Client)).DefaultRequestHeaders.Authorization;
        Assert.False((await customer.GetFromJsonAsync<JsonElement>("/api/account/security")).GetProperty("twoFactorRequired").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/manage/orders")).StatusCode);

        await shop.QueryAsync(db => db.Users.Where(u => u.Email == email).ExecuteDeleteAsync());

        Task<JsonElement> SecurityAsync() => owner.GetFromJsonAsync<JsonElement>("/api/account/security");
        void Use(HttpResponseMessage response)
        {
            Assert.True(response.IsSuccessStatusCode, response.Content.ReadAsStringAsync().Result);
            owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                response.Content.ReadFromJsonAsync<JsonElement>().Result.GetProperty("accessToken").GetString());
        }
    }

    [Fact]
    public void Nothing_for_owners_forgets_to_ask_for_it() => Assert.Empty(typeof(Api.Program).Assembly.GetTypes()
        .SelectMany(t => t.GetMethods().Cast<MemberInfo>().Append(t))
        .Where(m => m.GetCustomAttributes<AuthorizeAttribute>(inherit: false).Any(a => a.Roles == "Owner" && a.Policy is null))
        .Select(m => m.ToString()));
}
