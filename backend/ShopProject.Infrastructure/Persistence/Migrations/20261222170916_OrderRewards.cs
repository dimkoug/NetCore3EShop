using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222170916_OrderRewards : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "PointsSpent",
            table: "Orders",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<List<string>>(
            name: "VoucherCodes",
            table: "Orders",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'"); // for the orders that already exist
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PointsSpent",
            table: "Orders");

        migrationBuilder.DropColumn(
            name: "VoucherCodes",
            table: "Orders");
    }
}
