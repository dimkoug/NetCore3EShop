using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223080901_OfferProductIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ProductTags_TagsId",
            table: "ProductTags");

        migrationBuilder.CreateIndex(
            name: "IX_ProductTags_TagsId_ProductId",
            table: "ProductTags",
            columns: new[] { "TagsId", "ProductId" });

        migrationBuilder.CreateIndex(
            name: "IX_Products_BrandId_Order_Id",
            table: "Products",
            columns: new[] { "BrandId", "Order", "Id" },
            filter: "\"Published\" AND NOT \"Deleted\"");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ProductTags_TagsId_ProductId",
            table: "ProductTags");

        migrationBuilder.DropIndex(
            name: "IX_Products_BrandId_Order_Id",
            table: "Products");

        migrationBuilder.CreateIndex(
            name: "IX_ProductTags_TagsId",
            table: "ProductTags",
            column: "TagsId");
    }
}
