using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Sales.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class OrderInvoicesAndCreditLimit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "InvoicedQuantity",
                table: "sales_order_lines",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CreditLimit",
                table: "erp_sales_parties",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sales_order_invoices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    InvoiceNumber = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    SalesOrderId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sales_order_invoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_sales_order_invoices_erp_sales_sales_orders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "erp_sales_sales_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_sales_order_invoices_SalesOrderId_InvoiceNumber_LineNumber",
                table: "sales_order_invoices",
                columns: new[] { "SalesOrderId", "InvoiceNumber", "LineNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sales_order_invoices");

            migrationBuilder.DropColumn(
                name: "InvoicedQuantity",
                table: "sales_order_lines");

            migrationBuilder.DropColumn(
                name: "CreditLimit",
                table: "erp_sales_parties");
        }
    }
}
