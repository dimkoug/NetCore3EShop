using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223140024_CustomerNews : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Vouchers_OfferId",
            table: "Vouchers");

        migrationBuilder.AddColumn<int>(
            name: "CustomerId",
            table: "Vouchers",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "RemindedAt",
            table: "ShoppingCarts",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "BirthdayEmailAt",
            table: "Customers",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "NewsKey",
            table: "Customers",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "WantsNews",
            table: "Customers",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateIndex(
            name: "IX_Vouchers_CustomerId",
            table: "Vouchers",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_Vouchers_OfferId_CustomerId",
            table: "Vouchers",
            columns: new[] { "OfferId", "CustomerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ShoppingCarts_LastChangedAt",
            table: "ShoppingCarts",
            column: "LastChangedAt",
            filter: "\"UserId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Customers_NewsKey",
            table: "Customers",
            column: "NewsKey",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Vouchers_Customers_CustomerId",
            table: "Vouchers",
            column: "CustomerId",
            principalTable: "Customers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Vouchers_Customers_CustomerId",
            table: "Vouchers");

        migrationBuilder.DropIndex(
            name: "IX_Vouchers_CustomerId",
            table: "Vouchers");

        migrationBuilder.DropIndex(
            name: "IX_Vouchers_OfferId_CustomerId",
            table: "Vouchers");

        migrationBuilder.DropIndex(
            name: "IX_ShoppingCarts_LastChangedAt",
            table: "ShoppingCarts");

        migrationBuilder.DropIndex(
            name: "IX_Customers_NewsKey",
            table: "Customers");

        migrationBuilder.DropColumn(
            name: "CustomerId",
            table: "Vouchers");

        migrationBuilder.DropColumn(
            name: "RemindedAt",
            table: "ShoppingCarts");

        migrationBuilder.DropColumn(
            name: "BirthdayEmailAt",
            table: "Customers");

        migrationBuilder.DropColumn(
            name: "NewsKey",
            table: "Customers");

        migrationBuilder.DropColumn(
            name: "WantsNews",
            table: "Customers");

        migrationBuilder.CreateIndex(
            name: "IX_Vouchers_OfferId",
            table: "Vouchers",
            column: "OfferId");
    }
}
