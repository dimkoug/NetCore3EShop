using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223123043_SavedAddresses : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SavedAddresses",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                CustomerId = table.Column<int>(type: "integer", nullable: false),
                Details_AddressLine1 = table.Column<string>(type: "text", nullable: false),
                Details_AddressLine2 = table.Column<string>(type: "text", nullable: true),
                Details_City = table.Column<string>(type: "text", nullable: false),
                Details_Country = table.Column<string>(type: "text", nullable: false),
                Details_Email = table.Column<string>(type: "text", nullable: false),
                Details_FirstName = table.Column<string>(type: "text", nullable: false),
                Details_LastName = table.Column<string>(type: "text", nullable: false),
                Details_PhoneNumber = table.Column<string>(type: "text", nullable: true),
                Details_State = table.Column<string>(type: "text", nullable: true),
                Details_ZipCode = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SavedAddresses", x => x.Id);
                table.ForeignKey(
                    name: "FK_SavedAddresses_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SavedAddresses_CustomerId",
            table: "SavedAddresses",
            column: "CustomerId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SavedAddresses");
    }
}
