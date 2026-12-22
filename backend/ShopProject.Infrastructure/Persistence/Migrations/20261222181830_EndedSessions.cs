using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222181830_EndedSessions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EndedSessions",
            columns: table => new
            {
                Id = table.Column<string>(type: "text", nullable: false),
                Until = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EndedSessions", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EndedSessions_Until",
            table: "EndedSessions",
            column: "Until");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EndedSessions");
    }
}
