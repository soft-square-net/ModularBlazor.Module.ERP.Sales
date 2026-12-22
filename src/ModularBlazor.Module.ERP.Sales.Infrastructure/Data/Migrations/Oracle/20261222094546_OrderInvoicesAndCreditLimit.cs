using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Sales.Infrastructure.Data.Migrations.Oracle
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
                type: "DECIMAL(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CreditLimit",
                table: "erp_sales_parties",
                type: "DECIMAL(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sales_order_invoices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    InvoiceNumber = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: false),
                    LineNumber = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Quantity = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    SalesOrderId = table.Column<int>(type: "NUMBER(10)", nullable: false)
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
                });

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
