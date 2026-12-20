using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OrderLineUnitCost : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "unit_cost",
                table: "order_lines",
                type: "numeric(10,2)",
                nullable: false,
                defaultValue: 0m);

            // Old lines had no saved cost: they take the product's cost as it is today.
            migrationBuilder.Sql(
                "UPDATE order_lines AS l SET unit_cost = p.unit_cost FROM products AS p WHERE p.id = l.product_id;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "unit_cost",
                table: "order_lines");
        }
    }
}
