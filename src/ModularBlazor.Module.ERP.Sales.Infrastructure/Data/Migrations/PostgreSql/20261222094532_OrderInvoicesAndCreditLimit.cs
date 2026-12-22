using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Sales.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class OrderInvoicesAndCreditLimit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "InvoicedQuantity",
                schema: "erp_sales",
                table: "sales_order_lines",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CreditLimit",
                schema: "erp_sales",
                table: "parties",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sales_order_invoices",
                schema: "erp_sales",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InvoiceNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    SalesOrderId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sales_order_invoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_sales_order_invoices_sales_orders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalSchema: "erp_sales",
                        principalTable: "sales_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_sales_order_invoices_SalesOrderId_InvoiceNumber_LineNumber",
                schema: "erp_sales",
                table: "sales_order_invoices",
                columns: new[] { "SalesOrderId", "InvoiceNumber", "LineNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sales_order_invoices",
                schema: "erp_sales");

            migrationBuilder.DropColumn(
                name: "InvoicedQuantity",
                schema: "erp_sales",
                table: "sales_order_lines");

            migrationBuilder.DropColumn(
                name: "CreditLimit",
                schema: "erp_sales",
                table: "parties");
        }
    }
}
