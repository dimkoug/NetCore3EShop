using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222212826_FeaturedProducts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_Products_Featured",
            table: "Products",
            columns: new[] { "Order", "Id" },
            filter: "\"Featured\" AND \"Published\" AND NOT \"Deleted\"");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Products_Featured",
            table: "Products");
    }
}
