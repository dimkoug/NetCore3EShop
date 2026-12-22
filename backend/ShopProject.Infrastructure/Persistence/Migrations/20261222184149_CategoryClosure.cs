using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopProject.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222184149_CategoryClosure : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ShopCategoryClosure",
            columns: table => new
            {
                AncestorId = table.Column<int>(type: "integer", nullable: false),
                DescendantId = table.Column<int>(type: "integer", nullable: false),
                Depth = table.Column<int>(type: "integer", nullable: false),
                Order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShopCategoryClosure", x => new { x.AncestorId, x.DescendantId });
                table.CheckConstraint("CK_ShopCategoryClosure_Depth", "\"Depth\" >= 0");
                table.CheckConstraint("CK_ShopCategoryClosure_Self", "(\"AncestorId\" = \"DescendantId\" AND \"Depth\" = 0) OR (\"AncestorId\" <> \"DescendantId\" AND \"Depth\" > 0)");
                table.ForeignKey(
                    name: "FK_ShopCategoryClosure_ShopCategories_AncestorId",
                    column: x => x.AncestorId,
                    principalTable: "ShopCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ShopCategoryClosure_ShopCategories_DescendantId",
                    column: x => x.DescendantId,
                    principalTable: "ShopCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ShopCategoryClosure_DescendantId",
            table: "ShopCategoryClosure",
            column: "DescendantId");

        // UNION instead of UNION ALL ends the walk, also in a circle.
        migrationBuilder.Sql("""
            DO $$
            DECLARE
                name text;
                circle text;
            BEGIN
                FOREACH name IN ARRAY ARRAY['ShopCategories', 'BlogCategories', 'Products'] LOOP
                    EXECUTE format('
                        WITH RECURSIVE above(start, id) AS (
                            SELECT "Id", "ParentId" FROM %1$I WHERE "ParentId" IS NOT NULL
                            UNION
                            SELECT a.start, r."ParentId" FROM above a JOIN %1$I r ON r."Id" = a.id WHERE r."ParentId" IS NOT NULL)
                        SELECT string_agg(start::text, '', '' ORDER BY start) FROM above WHERE start = id', name) INTO circle;
                    IF circle IS NOT NULL THEN
                        RAISE EXCEPTION 'These rows of "%" are below themselves: %. Set the "ParentId" of one of them to NULL and try again.', name, circle;
                    END IF;
                END LOOP;
            END $$;

            INSERT INTO "ShopCategoryClosure" ("AncestorId", "DescendantId", "Depth", "Order")
            WITH RECURSIVE below(ancestor, descendant, depth) AS (
                SELECT "Id", "Id", 0 FROM "ShopCategories"
                UNION ALL
                SELECT b.ancestor, c."Id", b.depth + 1 FROM below b JOIN "ShopCategories" c ON c."ParentId" = b.descendant)
            SELECT ancestor, descendant, depth, c."Order" FROM below JOIN "ShopCategories" c ON c."Id" = descendant;
            """);

        // In the database, so that no way of changing a category can leave the closure table behind.
        migrationBuilder.Sql("""
            CREATE FUNCTION shop_category_closure_update() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                -- One change of the tree at a time: two moves could each be fine and make a circle together.
                PERFORM pg_advisory_xact_lock(7264110);

                IF TG_OP = 'INSERT' THEN
                    INSERT INTO "ShopCategoryClosure" VALUES (NEW."Id", NEW."Id", 0, NEW."Order");
                END IF;

                IF EXISTS (SELECT FROM "ShopCategoryClosure" WHERE "AncestorId" = NEW."Id" AND "DescendantId" = NEW."ParentId") THEN
                    RAISE EXCEPTION 'Category % cannot be below itself', NEW."Id"
                        USING ERRCODE = 'check_violation', CONSTRAINT = 'CK_ShopCategories_Circle';
                END IF;

                IF EXISTS (SELECT FROM "ProductShopCategories" WHERE "CategoriesId" = NEW."ParentId") THEN
                    RAISE EXCEPTION 'Category % has products, so nothing can be below it', NEW."ParentId"
                        USING ERRCODE = 'check_violation', CONSTRAINT = 'CK_ShopCategories_ParentHasProducts';
                END IF;

                IF TG_OP = 'UPDATE' THEN
                    -- Cuts the category off from everything above it. What is below stays attached to it.
                    DELETE FROM "ShopCategoryClosure" link
                    USING "ShopCategoryClosure" below, "ShopCategoryClosure" above
                    WHERE below."AncestorId" = NEW."Id" AND above."DescendantId" = NEW."Id" AND above."Depth" > 0
                        AND link."AncestorId" = above."AncestorId" AND link."DescendantId" = below."DescendantId";
                END IF;

                IF NEW."ParentId" IS NOT NULL THEN
                    INSERT INTO "ShopCategoryClosure"
                    SELECT above."AncestorId", below."DescendantId", above."Depth" + below."Depth" + 1, below."Order"
                    FROM "ShopCategoryClosure" above CROSS JOIN "ShopCategoryClosure" below
                    WHERE above."DescendantId" = NEW."ParentId" AND below."AncestorId" = NEW."Id";
                    IF NOT FOUND THEN
                        RAISE EXCEPTION 'Add category % before the categories below it', NEW."ParentId";
                    END IF;
                END IF;
                RETURN NULL;
            END $$;

            CREATE TRIGGER shop_category_closure_insert AFTER INSERT ON "ShopCategories"
                FOR EACH ROW EXECUTE FUNCTION shop_category_closure_update();
            CREATE TRIGGER shop_category_closure_move AFTER UPDATE OF "ParentId" ON "ShopCategories"
                FOR EACH ROW WHEN (OLD."ParentId" IS DISTINCT FROM NEW."ParentId") EXECUTE FUNCTION shop_category_closure_update();
            """);

        // The table also has the order of the lower category, so that a branch can be read in order.
        migrationBuilder.Sql("""
            CREATE FUNCTION shop_category_closure_order() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM pg_advisory_xact_lock(7264110);
                UPDATE "ShopCategoryClosure" SET "Order" = NEW."Order" WHERE "DescendantId" = NEW."Id";
                RETURN NULL;
            END $$;

            CREATE TRIGGER shop_category_closure_order AFTER UPDATE OF "Order" ON "ShopCategories"
                FOR EACH ROW WHEN (OLD."Order" <> NEW."Order") EXECUTE FUNCTION shop_category_closure_order();
            """);

        // Products go only in the lowest categories. The shared lock waits for changes of the tree, not for other products.
        migrationBuilder.Sql("""
            CREATE FUNCTION product_in_lowest_category() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM pg_advisory_xact_lock_shared(7264110);
                IF EXISTS (SELECT FROM "ShopCategoryClosure" WHERE "AncestorId" = NEW."CategoriesId" AND "Depth" > 0) THEN
                    RAISE EXCEPTION 'Category % has categories below it, so it cannot have products', NEW."CategoriesId"
                        USING ERRCODE = 'check_violation', CONSTRAINT = 'CK_ProductShopCategories_Lowest';
                END IF;
                RETURN NULL;
            END $$;

            CREATE TRIGGER product_in_lowest_category AFTER INSERT OR UPDATE OF "CategoriesId" ON "ProductShopCategories"
                FOR EACH ROW EXECUTE FUNCTION product_in_lowest_category();
            """);

        // The other trees need no closure table, but a circle in them is just as wrong.
        migrationBuilder.Sql("""
            CREATE FUNCTION refuse_circle() RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE circle boolean;
            BEGIN
                PERFORM pg_advisory_xact_lock(7264111);
                EXECUTE format('
                    WITH RECURSIVE above(id) AS (
                        SELECT $1
                        UNION
                        SELECT r."ParentId" FROM above a JOIN %I r ON r."Id" = a.id WHERE r."ParentId" IS NOT NULL)
                    SELECT EXISTS (SELECT FROM above WHERE id = $2)', TG_TABLE_NAME) INTO circle USING NEW."ParentId", NEW."Id";
                IF circle THEN
                    RAISE EXCEPTION 'Row % of % cannot be below itself', NEW."Id", TG_TABLE_NAME
                        USING ERRCODE = 'check_violation', CONSTRAINT = 'CK_' || TG_TABLE_NAME || '_Circle';
                END IF;
                RETURN NULL;
            END $$;

            CREATE TRIGGER blog_category_circle AFTER INSERT OR UPDATE OF "ParentId" ON "BlogCategories"
                FOR EACH ROW WHEN (NEW."ParentId" IS NOT NULL) EXECUTE FUNCTION refuse_circle();
            CREATE TRIGGER product_circle AFTER INSERT OR UPDATE OF "ParentId" ON "Products"
                FOR EACH ROW WHEN (NEW."ParentId" IS NOT NULL) EXECUTE FUNCTION refuse_circle();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER product_in_lowest_category ON "ProductShopCategories";
            DROP FUNCTION product_in_lowest_category();
            DROP TRIGGER shop_category_closure_order ON "ShopCategories";
            DROP FUNCTION shop_category_closure_order();
            DROP TRIGGER product_circle ON "Products";
            DROP TRIGGER blog_category_circle ON "BlogCategories";
            DROP FUNCTION refuse_circle();
            DROP TRIGGER shop_category_closure_insert ON "ShopCategories";
            DROP TRIGGER shop_category_closure_move ON "ShopCategories";
            DROP FUNCTION shop_category_closure_update();
            """);

        migrationBuilder.DropTable(
            name: "ShopCategoryClosure");
    }
}
