using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.IntegrationTests;

/// <summary>The table with every category above every other. The database keeps it up to date by itself.</summary>
public class CategoryClosureTests(ShopFixture shop)
{
    [Fact]
    public Task It_is_complete_for_the_demo_catalogue() => shop.QueryAsync(async db =>
    {
        await AssertCompleteAsync(db);
        Assert.Equal(2, await db.ShopCategoryClosure.MaxAsync(c => c.Depth));
        return 0;
    });

    [Fact]
    public Task It_follows_every_change() => InTransactionAsync(async (_, db) =>
    {
        // a > b > c > d, and x
        var a = new ShopCategory { Title = "a" };
        var b = new ShopCategory { Title = "b", Parent = a };
        var c = new ShopCategory { Title = "c", Parent = b };
        var d = new ShopCategory { Title = "d", Parent = c };
        var x = new ShopCategory { Title = "x" };
        db.AddRange(d, x);
        await SaveAsync();
        Assert.Equal([(a.Id, 3), (b.Id, 2), (c.Id, 1), (d.Id, 0)], await AboveAsync(d));

        b.Parent = x; // with everything below it
        await SaveAsync();
        Assert.Equal([(x.Id, 3), (b.Id, 2), (c.Id, 1), (d.Id, 0)], await AboveAsync(d));

        c.Parent = null;
        c.ParentId = null;
        await SaveAsync();
        Assert.Equal([(c.Id, 1), (d.Id, 0)], await AboveAsync(d));

        c.Title = "renamed";
        db.Remove(d);
        await SaveAsync();
        Assert.Empty(await AboveAsync(d));

        async Task SaveAsync()
        {
            await db.SaveChangesAsync();
            await AssertCompleteAsync(db);
        }

        async Task<List<(int, int)>> AboveAsync(ShopCategory category) =>
            [.. (await db.ShopCategoryClosure.AsNoTracking().Where(l => l.DescendantId == category.Id).OrderByDescending(l => l.Depth).ToListAsync())
                .Select(l => (l.AncestorId, l.Depth))];
    });

    [Theory]
    [InlineData("Electronics", "Smartphones")]
    [InlineData("Electronics", "Phones & Tablets")]
    [InlineData("Electronics", "Electronics")]
    public async Task A_category_cannot_be_moved_below_itself(string title, string below)
    {
        await using var scope = shop.Mvc.Services.CreateAsyncScope();
        var categories = scope.ServiceProvider.GetRequiredService<ICrudService<ShopCategoryModel>>();
        var all = await categories.GetAllPlainAsync();
        var model = all.Single(c => c.Title == title);
        model.ParentId = all.Single(c => c.Title == below).Id;

        var error = await Assert.ThrowsAsync<DomainException>(() => categories.UpdateAsync(model));

        Assert.Equal("A category cannot be below itself. Choose another parent.", error.Message);
        Assert.Null(await shop.QueryAsync(db => db.ShopCategories.Where(c => c.Title == title).Select(c => c.ParentId).SingleAsync()));
    }

    [Fact]
    public Task A_blog_category_cannot_be_moved_below_itself() => InTransactionAsync(async (services, _) =>
    {
        var categories = services.GetRequiredService<ICrudService<BlogCategoryModel>>();
        var a = await categories.AddAsync(new BlogCategoryModel { Title = "a" });
        var b = await categories.AddAsync(new BlogCategoryModel { Title = "b", ParentId = a });
        var c = await categories.AddAsync(new BlogCategoryModel { Title = "c", ParentId = b });

        foreach (var below in new[] { a, c })
        {
            var error = await Assert.ThrowsAsync<DomainException>(() =>
                categories.UpdateAsync(new BlogCategoryModel { Id = a, Title = "a", ParentId = below }));
            Assert.Equal("A category cannot be below itself. Choose another parent.", error.Message);
        }
    });

    [Fact]
    public Task A_product_cannot_be_moved_below_itself() => InTransactionAsync(async (services, db) =>
    {
        var added = Enumerable.Range(0, 3).Select(i => new Product(new ProductDetails($"Loop {i}", null, 1, 1, null, 0, true, false, false))).ToList();
        var category = await db.ShopCategories.SingleAsync(c => c.Title == "Coffee");
        added.ForEach(p => p.ReplaceCategories([category]));
        db.AddRange(added);
        await db.SaveChangesAsync();
        var products = services.GetRequiredService<ICrudService<ProductModel>>();
        await MoveAsync(1, 0);
        await MoveAsync(2, 1);

        var error = await Assert.ThrowsAsync<DomainException>(() => MoveAsync(0, 2));

        Assert.Equal("A product cannot be below itself. Choose another parent.", error.Message);

        async Task MoveAsync(int product, int parent)
        {
            var model = (await products.GetAsync(added[product].Id))!;
            model.ParentId = added[parent].Id;
            await products.UpdateAsync(model);
        }
    });

    /// <summary>Each move is fine by itself; together they would make a circle.</summary>
    [Fact]
    public async Task Two_owners_cannot_make_a_circle_at_the_same_moment()
    {
        var (a, b) = await shop.QueryAsync(async db =>
        {
            var pair = (new ShopCategory { Title = "Circle a" }, new ShopCategory { Title = "Circle b" });
            db.AddRange(pair.Item1, pair.Item2);
            await db.SaveChangesAsync();
            return (pair.Item1.Id, pair.Item2.Id);
        });

        var results = await Task.WhenAll(MoveAsync(a, b), MoveAsync(b, a));

        Assert.Single(results, moved => moved);
        await shop.QueryAsync(async db =>
        {
            await AssertCompleteAsync(db);
            await db.ShopCategories.Where(c => c.ParentId == a || c.ParentId == b).ExecuteDeleteAsync();
            return await db.ShopCategories.Where(c => c.Id == a || c.Id == b).ExecuteDeleteAsync();
        });

        async Task<bool> MoveAsync(int id, int parent)
        {
            try
            {
                return await shop.QueryAsync(async db =>
                {
                    await using var transaction = await db.Database.BeginTransactionAsync();
                    await db.ShopCategories.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.ParentId, parent));
                    await Task.Delay(300);
                    await transaction.CommitAsync();
                    return true;
                });
            }
            catch (PostgresException)
            {
                return false;
            }
        }
    }

    [Fact]
    public Task A_product_goes_only_in_a_lowest_category() => InTransactionAsync(async (services, db) =>
    {
        var products = services.GetRequiredService<ICrudService<ProductModel>>();
        var model = (await products.GetAsync(1))!;
        model.SelectedCategories = [await db.ShopCategories.Where(c => c.Title == "Phones & Tablets").Select(c => c.Id).SingleAsync()];

        var error = await Assert.ThrowsAsync<DomainException>(() => products.UpdateAsync(model));

        Assert.Equal("Products go only in the lowest categories. Choose one without categories below it.", error.Message);
    });

    [Fact]
    public Task Nothing_goes_below_a_category_with_products() => InTransactionAsync(async (services, db) =>
    {
        var categories = services.GetRequiredService<ICrudService<ShopCategoryModel>>();
        var ids = await db.ShopCategories.ToDictionaryAsync(c => c.Title, c => c.Id);

        // A new one, and one from elsewhere
        var added = await Assert.ThrowsAsync<DomainException>(() =>
            categories.AddAsync(new ShopCategoryModel { Title = "Trainers", ParentId = ids["Shoes"] }));
        db.ChangeTracker.Clear();
        var moved = await Assert.ThrowsAsync<DomainException>(() =>
            categories.UpdateAsync(new ShopCategoryModel { Id = ids["Coffee"], Title = "Coffee", ParentId = ids["Shoes"] }));
        db.ChangeTracker.Clear();

        const string message = "The chosen parent has products, so no category can be below it. Move its products to another category first.";
        Assert.Equal((message, message), (added.Message, moved.Message));

        await db.Database.ExecuteSqlAsync($"""DELETE FROM "ProductShopCategories" WHERE "CategoriesId" = {ids["Shoes"]}""");
        Assert.True(await categories.AddAsync(new ShopCategoryModel { Title = "Trainers", ParentId = ids["Shoes"] }) > 0);
    });

    /// <summary>One owner adds a product to a category while another adds a category below it.</summary>
    [Fact]
    public async Task A_category_does_not_get_products_and_categories_at_the_same_moment()
    {
        var id = await shop.QueryAsync(async db =>
        {
            var category = new ShopCategory { Title = "Contested" };
            db.Add(category);
            await db.SaveChangesAsync();
            return category.Id;
        });

        var results = await Task.WhenAll(
            RunAsync($"""INSERT INTO "ProductShopCategories" ("CategoriesId", "ProductId") VALUES ({id}, 1)"""),
            RunAsync($"""
                INSERT INTO "ShopCategories" ("Title", "ParentId", "Order", "CreatedAt", "UpdatedAt", "Published", "Deleted")
                VALUES ('Below', {id}, 0, now(), now(), true, false)
                """));

        await shop.QueryAsync(async db =>
        {
            await db.ShopCategories.Where(c => c.ParentId == id).ExecuteDeleteAsync();
            return await db.ShopCategories.Where(c => c.Id == id).ExecuteDeleteAsync();
        });
        Assert.Single(results, done => done);

        async Task<bool> RunAsync(FormattableString sql)
        {
            try
            {
                return await shop.QueryAsync(async db =>
                {
                    await using var transaction = await db.Database.BeginTransactionAsync();
                    await db.Database.ExecuteSqlAsync(sql);
                    await Task.Delay(300);
                    await transaction.CommitAsync();
                    return true;
                });
            }
            catch (PostgresException)
            {
                return false;
            }
        }
    }

    /// <summary>Takes one link out of the table, which the menu must then show.</summary>
    [Fact]
    public Task The_menu_is_built_from_the_table() => InTransactionAsync(async (services, db) =>
    {
        var menu = services.GetRequiredService<ICategoryMenuService>();
        Assert.Equal(["Electronics", "Fashion", "Home"], (await menu.GetAsync()).Select(c => c.Title));

        await db.ShopCategoryClosure
            .Where(l => l.Depth == 1 && db.ShopCategories.Any(c => c.Id == l.DescendantId && c.Title == "Computers"))
            .ExecuteDeleteAsync();

        Assert.Equal(["Electronics", "Computers", "Fashion", "Home"], (await menu.GetAsync()).Select(c => c.Title));
    });

    [Fact]
    public Task The_table_has_the_order_of_every_category() => InTransactionAsync(async (_, db) =>
    {
        var parent = new ShopCategory { Title = "parent", Order = 5 };
        var category = new ShopCategory { Title = "category", Order = 7, Parent = parent };
        db.Add(category);
        await db.SaveChangesAsync();
        Assert.Equal([7, 7], await OrdersAsync());

        category.Order = 2;
        await db.SaveChangesAsync();
        Assert.Equal([2, 2], await OrdersAsync());

        (category.Order, category.Parent, category.ParentId) = (9, null, null);
        await db.SaveChangesAsync();
        Assert.Equal([9], await OrdersAsync());

        Task<List<int>> OrdersAsync() => db.Database.SqlQuery<int>(
            $"""SELECT "Order" AS "Value" FROM "ShopCategoryClosure" WHERE "DescendantId" = {category.Id}""").ToListAsync();
    });

    [Fact]
    public async Task Owners_choose_the_order_and_see_it_everywhere()
    {
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        var home = await shop.QueryAsync(db => db.ShopCategories.Where(c => c.Title == "Home").Select(c => c.Id).SingleAsync());
        try
        {
            // Without an order of its own "Zebra" would come first; the ids and titles would put it last.
            foreach (var (title, order) in new[] { ("Order Zebra", "-2"), ("Order Apple", "-1") })
                await owner.SubmitAsync("/ShopCategories/Create", new() { ["Title"] = title, ["Order"] = order, ["ParentId"] = $"{home}", ["Published"] = "true" });

            foreach (var url in new[] { "/ShopCategories", "/ShopCategories/Create", "/Products/Create", "/Features/Create", "/Offers/Create" })
                AssertInOrder(await owner.GetStringAsync(url), url, "Order Zebra", "Order Apple", "Coffee");
            // Each category is followed by those below it.
            AssertInOrder(await owner.GetStringAsync("/ShopCategories/Create"), "tree",
                "Electronics", "Phones &amp; Tablets", "Smartphones", "Tablets", "Computers", "Fashion", "Home", "Order Zebra");
            AssertInOrder(await shop.ApiClient().GetStringAsync("/api/categories"), "api", "Order Zebra", "Order Apple", "Kitchen");

            var id = await shop.QueryAsync(db => db.ShopCategories.Where(c => c.Title == "Order Zebra").Select(c => c.Id).SingleAsync());
            Assert.Matches("<input[^>]*type=\"number\"[^>]*name=\"Order\"[^>]*value=\"-2\"", await owner.GetStringAsync($"/ShopCategories/Edit/{id}"));
            await owner.SubmitAsync($"/ShopCategories/Edit/{id}", new() { ["Title"] = "Order Zebra", ["Order"] = "99", ["ParentId"] = $"{home}", ["Published"] = "true" });
            AssertInOrder(await shop.ApiClient().GetStringAsync("/api/categories"), "api", "Order Apple", "Kitchen", "Order Zebra");
        }
        finally
        {
            await shop.QueryAsync(db => db.ShopCategories.Where(c => c.Title.StartsWith("Order ")).ExecuteDeleteAsync());
        }

        static void AssertInOrder(string text, string where, params string[] titles)
        {
            var at = 0;
            foreach (var title in titles)
            {
                var next = System.Text.RegularExpressions.Regex.Match(text[at..], $"[>\"]\\s*{System.Text.RegularExpressions.Regex.Escape(title)}\\s*[<\"]");
                Assert.True(next.Success, $"{where}: {title} is not where it belongs");
                at += next.Index + 1;
            }
        }
    }

    [Fact]
    public Task Owners_move_a_category_on_the_page_of_all_categories() => WithBranchAsync(async (owner, ids) =>
    {
        // Among its neighbours, then below one of them
        Assert.Equal(HttpStatusCode.NoContent, (await MoveAsync(owner, ids["c"], ids["top"], ids["c"], ids["a"], ids["b"])).StatusCode);
        Assert.Equal(["c", "a", "b"], await BelowAsync(ids["top"]));
        Assert.Equal(HttpStatusCode.NoContent, (await MoveAsync(owner, ids["a"], ids["b"], ids["a"])).StatusCode);
        Assert.Equal(["c", "b"], await BelowAsync(ids["top"]));
        Assert.Equal(["a"], await BelowAsync(ids["b"]));

        // The page shows the same tree
        var html = await owner.GetStringAsync("/ShopCategories");
        Assert.Matches($"(?s)<ul[^>]*data-parent=\"{ids["b"]}\"[^>]*>\\s*<li[^>]*data-id=\"{ids["a"]}\"", html);
        Assert.Matches("(?s)<ul[^>]*data-parent=\"\"[^>]*>\\s*<li[^>]*data-id=\"1\"", html);

        // To the top level and back
        var roots = await shop.QueryAsync(db => db.ShopCategories.Where(c => c.ParentId == null).OrderBy(c => c.Order).ThenBy(c => c.Title).Select(c => c.Id).ToListAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await MoveAsync(owner, ids["a"], null, [.. roots, ids["a"]])).StatusCode);
        Assert.Null(await shop.QueryAsync(db => db.ShopCategories.Where(c => c.Id == ids["a"]).Select(c => c.ParentId).SingleAsync()));
        Assert.Equal(HttpStatusCode.NoContent, (await MoveAsync(owner, ids["a"], ids["b"], ids["a"])).StatusCode);
        await shop.QueryAsync(async db => { await AssertCompleteAsync(db); return 0; });
    });

    [Fact]
    public Task A_move_that_is_not_allowed_changes_nothing() => WithBranchAsync(async (owner, ids) =>
    {
        var shoes = await shop.QueryAsync(db => db.ShopCategories.Where(c => c.Title == "Shoes").Select(c => c.Id).SingleAsync());
        const string stale = "The categories were changed in the meantime. Load the page again.";

        await AssertRefusedAsync(ids["top"], ids["a"], "A category cannot be below itself. Choose another parent.", ids["top"]);
        await AssertRefusedAsync(ids["a"], shoes, "The chosen parent has products, so no category can be below it. Move its products to another category first.", ids["a"]);
        // The page of the owner is older than the last change: b is missing, twice there, or does not exist.
        await AssertRefusedAsync(ids["a"], ids["top"], stale, ids["c"], ids["a"]);
        await AssertRefusedAsync(ids["a"], ids["top"], stale, ids["c"], ids["a"], ids["c"]);
        await AssertRefusedAsync(int.MaxValue, ids["top"], stale, ids["a"], ids["b"], ids["c"], int.MaxValue);

        async Task AssertRefusedAsync(int id, int? parent, string message, params int[] siblings)
        {
            var response = await MoveAsync(owner, id, parent, siblings);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(message, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString());
            Assert.Equal(["a", "b", "c"], await BelowAsync(ids["top"]));
        }
    });

    [Fact]
    public Task Only_owners_move_categories() => WithBranchAsync(async (owner, ids) =>
    {
        var client = await shop.SignedInBrowserAsync(ShopFixture.Client);
        await MoveAsync(client, ids["c"], ids["top"], ids["c"], ids["a"], ids["b"]);
        // Without the token of the page, as from another site
        var forged = await owner.PostAsync("/ShopCategories/Move", new FormUrlEncodedContent([new("id", $"{ids["c"]}"), new("siblings", $"{ids["c"]}")]));

        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Equal(["a", "b", "c"], await BelowAsync(ids["top"]));
    });

    private static async Task<HttpResponseMessage> MoveAsync(HttpClient browser, int id, int? parent, params int[] siblings) =>
        await browser.PostAsync("/ShopCategories/Move", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", await browser.TokenAsync("/Identity/Account/Manage")),
            new("id", $"{id}"), new("parentId", $"{parent}"), .. siblings.Select(s => new KeyValuePair<string, string>("siblings", $"{s}"))
        ]));

    private Task<List<string>> BelowAsync(int id) => shop.QueryAsync(db =>
        db.ShopCategories.Where(c => c.ParentId == id).OrderBy(c => c.Order).Select(c => c.Title).ToListAsync());

    /// <summary>A category "top" with a, b and c below it, for this test only.</summary>
    private async Task WithBranchAsync(Func<HttpClient, Dictionary<string, int>, Task> test)
    {
        var ids = await shop.QueryAsync(async db =>
        {
            var top = new ShopCategory { Title = "top", Order = 1000 };
            ShopCategory[] all = [top, .. new[] { "a", "b", "c" }.Select((title, i) => new ShopCategory { Title = title, Order = i, Parent = top })];
            db.AddRange(all);
            await db.SaveChangesAsync();
            return all.ToDictionary(c => c.Title, c => c.Id);
        });
        try
        {
            await test(await shop.SignedInBrowserAsync(ShopFixture.Owner), ids);
        }
        finally
        {
            await shop.QueryAsync(async db =>
            {
                await db.ShopCategories.Where(c => ids.Values.Contains(c.Id)).ExecuteUpdateAsync(s => s.SetProperty(c => c.ParentId, (int?)null));
                return await db.ShopCategories.Where(c => ids.Values.Contains(c.Id)).ExecuteDeleteAsync();
            });
        }
    }

    [Fact]
    public async Task The_product_form_offers_only_the_lowest_categories()
    {
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        foreach (var url in new[] { "/Products/Create", "/Products/Edit/1" })
        {
            var html = await owner.GetStringAsync(url);
            Assert.Contains(">Smartphones</option>", html);
            Assert.Contains(">Coffee</option>", html);
            Assert.DoesNotContain(">Electronics</option>", html);
            Assert.DoesNotContain(">Computers</option>", html);
        }
    }

    [Fact]
    public async Task A_category_shows_the_products_of_all_categories_below_it_once()
    {
        var (fashion, expected) = await shop.QueryAsync(async db =>
        {
            var ids = await db.ShopCategories.Where(c => c.Title == "Fashion" || c.Title == "Clothing" || c.Title == "T-Shirts" || c.Title == "Shoes")
                .ToDictionaryAsync(c => c.Title, c => c.Id);
            return (ids["Fashion"], await db.Products.Where(p => p.Published && !p.Deleted && p.Categories.Any(c => ids.Values.Contains(c.Id)))
                .Select(p => p.Id).ToListAsync());
        });
        Assert.NotEmpty(expected);

        var found = await shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/products?categoryId={fashion}&pageSize=50");

        Assert.Equal(expected.Count, found.GetProperty("totalCount").GetInt32());
        var html = await shop.Browser().GetStringAsync($"/ShopCategories/Details/{fashion}");
        Assert.Contains("Pelagos Logo Tee", html);
    }

    [Fact]
    public async Task Upgrading_a_shop_fills_the_table_from_its_categories()
    {
        await using var db = await shop.NewDatabaseAsync();
        await BeforeClosureAsync(db, "(1, 'a', null), (2, 'b', 1), (3, 'c', 2), (4, 'x', null)");

        await db.Database.MigrateAsync();

        await AssertCompleteAsync(db);
        Assert.Equal(7, await db.ShopCategoryClosure.CountAsync());

        // And back again: nothing may be left that refers to the table.
        await db.GetService<IMigrator>().MigrateAsync("EndedSessions");
        Assert.Equal(1, await db.ShopCategories.Where(c => c.Id == 4).ExecuteUpdateAsync(s => s.SetProperty(c => c.ParentId, 3)));
    }

    [Theory]
    [InlineData("ShopCategories")]
    [InlineData("BlogCategories")]
    public async Task Upgrading_names_rows_that_already_are_in_a_circle(string table)
    {
        await using var db = await shop.NewDatabaseAsync();
        await BeforeClosureAsync(db, "(1, 'a', 3), (2, 'b', 1), (3, 'c', 2), (4, 'x', null)", table);

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.MigrateAsync());

        Assert.Contains($"\"{table}\" are below themselves: 1, 2, 3.", error.MessageText);
    }

    private static async Task BeforeClosureAsync(ApplicationDbContext db, string categories, string table = "ShopCategories")
    {
        await db.GetService<IMigrator>().MigrateAsync("EndedSessions");
#pragma warning disable EF1002 // the text comes from this file
        await db.Database.ExecuteSqlRawAsync($"""
            INSERT INTO "{table}" ("Id", "Title", "ParentId", "Order", "CreatedAt", "UpdatedAt", "Published", "Deleted")
            SELECT id, title, parent::int, 0, now(), now(), true, false FROM (VALUES {categories}) AS v(id, title, parent)
            """);
#pragma warning restore EF1002
    }

    /// <summary>Works the whole table out from the parents and compares.</summary>
    private static async Task AssertCompleteAsync(ApplicationDbContext db)
    {
        var categories = await db.ShopCategories.AsNoTracking().ToDictionaryAsync(c => c.Id);
        var expected = new List<(int, int, int, int)>();
        foreach (var id in categories.Keys)
        {
            var depth = 0;
            for (int? above = id; above is { } a; above = categories[a].ParentId) expected.Add((a, id, depth++, categories[id].Order));
        }

        var actual = (await db.ShopCategoryClosure.AsNoTracking().ToListAsync()).Select(c => (c.AncestorId, c.DescendantId, c.Depth, c.Order));
        Assert.Equal(expected.Order(), actual.Order());
    }

    /// <summary>Leaves the catalogue of the other tests as it was.</summary>
    private async Task InTransactionAsync(Func<IServiceProvider, ApplicationDbContext, Task> test)
    {
        await using var scope = shop.Mvc.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await test(scope.ServiceProvider, db);
        await transaction.RollbackAsync();
    }
}
