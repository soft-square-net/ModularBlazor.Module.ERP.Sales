using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Sales.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class OrderDeliveries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ClosedByDelivery",
                schema: "erp_sales",
                table: "sales_orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "DeliveredQuantity",
                schema: "erp_sales",
                table: "sales_order_lines",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "sales_order_deliveries",
                schema: "erp_sales",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DocumentNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    SalesOrderId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sales_order_deliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_sales_order_deliveries_sales_orders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalSchema: "erp_sales",
                        principalTable: "sales_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_sales_order_deliveries_SalesOrderId_DocumentNumber_LineNumb~",
                schema: "erp_sales",
                table: "sales_order_deliveries",
                columns: new[] { "SalesOrderId", "DocumentNumber", "LineNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sales_order_deliveries",
                schema: "erp_sales");

            migrationBuilder.DropColumn(
                name: "ClosedByDelivery",
                schema: "erp_sales",
                table: "sales_orders");

            migrationBuilder.DropColumn(
                name: "DeliveredQuantity",
                schema: "erp_sales",
                table: "sales_order_lines");
        }
    }
}
