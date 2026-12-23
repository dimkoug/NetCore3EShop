using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223131013_ProductVariants : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "VariantOfId",
            table: "Products",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Products_VariantOfId",
            table: "Products",
            column: "VariantOfId");

        migrationBuilder.AddForeignKey(
            name: "FK_Products_Products_VariantOfId",
            table: "Products",
            column: "VariantOfId",
            principalTable: "Products",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Products_Products_VariantOfId",
            table: "Products");

        migrationBuilder.DropIndex(
            name: "IX_Products_VariantOfId",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "VariantOfId",
            table: "Products");
    }
}
