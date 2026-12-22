using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222180602_SavedCarts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "UserId",
            table: "ShoppingCarts",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingCarts_UserId",
            table: "ShoppingCarts",
            column: "UserId",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_ShoppingCarts_AspNetUsers_UserId",
            table: "ShoppingCarts",
            column: "UserId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_ShoppingCarts_AspNetUsers_UserId",
            table: "ShoppingCarts");

        migrationBuilder.DropIndex(
            name: "IX_ShoppingCarts_UserId",
            table: "ShoppingCarts");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "ShoppingCarts");
    }
}
