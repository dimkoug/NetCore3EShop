using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222174339_OwnerLists : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_Customers_Email",
            table: "Customers",
            column: "Email")
            .Annotation("Npgsql:IndexMethod", "gin")
            .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

        // For the owner's search. EF cannot describe an index on an expression; it has to match the one in
        // OrderRepository.SearchAsync.
        migrationBuilder.Sql("""
            CREATE INDEX "IX_Orders_Customer_Email" ON "Orders" USING gin ("Customer_Email" gin_trgm_ops);
            CREATE INDEX "IX_Orders_Customer_Name" ON "Orders"
                USING gin (("Customer_FirstName" || ' ' || "Customer_LastName") gin_trgm_ops);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP INDEX "IX_Orders_Customer_Email"; DROP INDEX "IX_Orders_Customer_Name";""");

        migrationBuilder.DropIndex(
            name: "IX_Customers_Email",
            table: "Customers");
    }
}
