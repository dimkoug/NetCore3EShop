using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223115637_OrderStatus : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "DeliveredAt",
            table: "Orders",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ReturnReason",
            table: "Orders",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Status",
            table: "Orders",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<uint>(
            name: "xmin",
            table: "Orders",
            type: "xid",
            rowVersion: true,
            nullable: false,
            defaultValue: 0u);

        // Nobody noted when older orders arrived. Without this, customers could cancel or return purchases of long ago.
        // Newer ones stay as received (0), for the owner to look at.
        migrationBuilder.Sql("""
            UPDATE "Orders" SET "Status" = 2, "DeliveredAt" = "PlacedAt" WHERE "PlacedAt" < now() - interval '14 days'
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DeliveredAt",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "ReturnReason",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "Status",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "xmin",
            table: "Orders");
    }
}
