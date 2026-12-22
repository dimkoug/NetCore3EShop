using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222143820_Offers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<List<string>>(
            name: "Codes",
            table: "ShoppingCarts",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'");

        migrationBuilder.AddColumn<int>(
            name: "Delivery",
            table: "ShoppingCarts",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "LastChangedAt",
            table: "ShoppingCarts",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<TimeSpan>(
            name: "LongestPause",
            table: "ShoppingCarts",
            type: "interval",
            nullable: false,
            defaultValue: new TimeSpan(0, 0, 0, 0, 0));

        migrationBuilder.AddColumn<int>(
            name: "Payment",
            table: "ShoppingCarts",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<List<int>>(
            name: "RedeemedOfferIds",
            table: "ShoppingCarts",
            type: "integer[]",
            nullable: false,
            defaultValueSql: "'{}'");

        migrationBuilder.AddColumn<bool>(
            name: "UseCredit",
            table: "ShoppingCarts",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<decimal>(
            name: "CreditUsed",
            table: "Orders",
            type: "numeric(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<int>(
            name: "CustomerId",
            table: "Orders",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Delivery",
            table: "Orders",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<decimal>(
            name: "DeliveryCost",
            table: "Orders",
            type: "numeric(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<int>(
            name: "Payment",
            table: "Orders",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "Title",
            table: "OrderLines",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "Code",
            table: "Offers",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MaxUses",
            table: "Offers",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Rule",
            table: "Offers",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'{}'"); // the default rule: special prices, all that offers could do before

        migrationBuilder.AddColumn<int>(
            name: "UseCount",
            table: "Offers",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<uint>(
            name: "xmin",
            table: "Offers",
            type: "xid",
            rowVersion: true,
            nullable: false,
            defaultValue: 0u);

        migrationBuilder.CreateTable(
            name: "Customers",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<string>(type: "text", nullable: false),
                Email = table.Column<string>(type: "text", nullable: false),
                Groups = table.Column<List<string>>(type: "text[]", nullable: false),
                Birthday = table.Column<DateOnly>(type: "date", nullable: true),
                Points = table.Column<int>(type: "integer", nullable: false),
                Credit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                OrderCount = table.Column<int>(type: "integer", nullable: false),
                ReferralCode = table.Column<string>(type: "text", nullable: false),
                ReferredById = table.Column<int>(type: "integer", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Customers", x => x.Id);
                table.ForeignKey(
                    name: "FK_Customers_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Customers_Customers_ReferredById",
                    column: x => x.ReferredById,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "OrderOffers",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                OfferId = table.Column<int>(type: "integer", nullable: true),
                Title = table.Column<string>(type: "text", nullable: false),
                Effect = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                OrderId = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrderOffers", x => x.Id);
                table.ForeignKey(
                    name: "FK_OrderOffers_Offers_OfferId",
                    column: x => x.OfferId,
                    principalTable: "Offers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_OrderOffers_Orders_OrderId",
                    column: x => x.OrderId,
                    principalTable: "Orders",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Vouchers",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                OfferId = table.Column<int>(type: "integer", nullable: false),
                Code = table.Column<string>(type: "text", nullable: false),
                UsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Vouchers", x => x.Id);
                table.ForeignKey(
                    name: "FK_Vouchers_Offers_OfferId",
                    column: x => x.OfferId,
                    principalTable: "Offers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Orders_CustomerId",
            table: "Orders",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_Offers_Code",
            table: "Offers",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Customers_ReferralCode",
            table: "Customers",
            column: "ReferralCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Customers_ReferredById",
            table: "Customers",
            column: "ReferredById");

        migrationBuilder.CreateIndex(
            name: "IX_Customers_UserId",
            table: "Customers",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OrderOffers_OfferId",
            table: "OrderOffers",
            column: "OfferId");

        migrationBuilder.CreateIndex(
            name: "IX_OrderOffers_OrderId",
            table: "OrderOffers",
            column: "OrderId");

        migrationBuilder.CreateIndex(
            name: "IX_Vouchers_Code",
            table: "Vouchers",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Vouchers_OfferId",
            table: "Vouchers",
            column: "OfferId");

        migrationBuilder.AddForeignKey(
            name: "FK_Orders_Customers_CustomerId",
            table: "Orders",
            column: "CustomerId",
            principalTable: "Customers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        // Earlier orders did not keep the titles of what was ordered.
        migrationBuilder.Sql("""
            UPDATE "OrderLines" SET "Title" = p."Title" FROM "Products" p WHERE p."Id" = "OrderLines"."ProductId"
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Orders_Customers_CustomerId",
            table: "Orders");

        migrationBuilder.DropTable(
            name: "Customers");

        migrationBuilder.DropTable(
            name: "OrderOffers");

        migrationBuilder.DropTable(
            name: "Vouchers");

        migrationBuilder.DropIndex(
            name: "IX_Orders_CustomerId",
            table: "Orders");

        migrationBuilder.DropIndex(
            name: "IX_Offers_Code",
            table: "Offers");

        migrationBuilder.DropColumn(
            name: "Codes",
            table: "ShoppingCarts");

        migrationBuilder.DropColumn(
            name: "Delivery",
            table: "ShoppingCarts");

        migrationBuilder.DropColumn(
            name: "LastChangedAt",
            table: "ShoppingCarts");

        migrationBuilder.DropColumn(
            name: "LongestPause",
            table: "ShoppingCarts");

        migrationBuilder.DropColumn(
            name: "Payment",
            table: "ShoppingCarts");

        migrationBuilder.DropColumn(
            name: "RedeemedOfferIds",
            table: "ShoppingCarts");

        migrationBuilder.DropColumn(
            name: "UseCredit",
            table: "ShoppingCarts");

        migrationBuilder.DropColumn(
            name: "CreditUsed",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "CustomerId",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "Delivery",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "DeliveryCost",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "Payment",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "Title",
            table: "OrderLines");

        migrationBuilder.DropColumn(
            name: "Code",
            table: "Offers");

        migrationBuilder.DropColumn(
            name: "MaxUses",
            table: "Offers");

        migrationBuilder.DropColumn(
            name: "Rule",
            table: "Offers");

        migrationBuilder.DropColumn(
            name: "UseCount",
            table: "Offers");

        migrationBuilder.DropColumn(
            name: "xmin",
            table: "Offers");
    }
}
