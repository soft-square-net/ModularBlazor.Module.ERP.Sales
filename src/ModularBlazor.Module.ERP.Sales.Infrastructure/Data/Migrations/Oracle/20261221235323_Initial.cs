using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Sales.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_sales_approval_limits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    UserId = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    Limit = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_approval_limits", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_companies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    BaseCurrency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_companies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_customer_price_lists",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CustomerCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    PriceListCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_customer_price_lists", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_integration_inbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Source = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_integration_inbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_integration_outbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Envelope = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Attempts = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LastError = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_integration_outbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_items",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    UnitCode = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    IsStockable = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    Tracking = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    Barcode = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_items", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_parties",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    IsCustomer = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_parties", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_price_lists",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Currency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    IsDefault = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_price_lists", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_quotations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: true),
                    CustomerCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    Currency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    PriceListCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    QuotationDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    ValidUntil = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    Reference = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    OrderId = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CreatedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_quotations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_sales_counters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DocumentType = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LastNumber = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_sales_counters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_sales_orders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: true),
                    CustomerCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    Currency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    PriceListCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    QuotationNumber = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: true),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    OrderDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    PromisedDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    Reference = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Revision = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ReturnReason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    CreatedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    ApprovedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_sales_orders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_sales_sales_settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DefaultApprovalLimit = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_sales_sales_settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "price_list_lines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    ItemCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    Price = table.Column<decimal>(type: "DECIMAL(19,6)", precision: 19, scale: 6, nullable: false),
                    MinQuantity = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    ValidFrom = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    ValidTo = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    PriceListId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_list_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_price_list_lines_erp_sales_price_lists_PriceListId",
                        column: x => x.PriceListId,
                        principalTable: "erp_sales_price_lists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "quotation_lines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    LineNumber = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ItemCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    Quantity = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "DECIMAL(19,6)", precision: 19, scale: 6, nullable: false),
                    ListPrice = table.Column<decimal>(type: "DECIMAL(19,6)", precision: 19, scale: 6, nullable: true),
                    OverrideReason = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    QuotationId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quotation_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_quotation_lines_erp_sales_quotations_QuotationId",
                        column: x => x.QuotationId,
                        principalTable: "erp_sales_quotations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sales_order_lines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    LineNumber = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ItemCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    Quantity = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "DECIMAL(19,6)", precision: 19, scale: 6, nullable: false),
                    ListPrice = table.Column<decimal>(type: "DECIMAL(19,6)", precision: 19, scale: 6, nullable: true),
                    OverrideReason = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    SalesOrderId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sales_order_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_sales_order_lines_erp_sales_sales_orders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "erp_sales_sales_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_approval_limits_TenantId",
                table: "erp_sales_approval_limits",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_approval_limits_TenantId_CompanyCode_UserId",
                table: "erp_sales_approval_limits",
                columns: new[] { "TenantId", "CompanyCode", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_companies_TenantId",
                table: "erp_sales_companies",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_companies_TenantId_Code",
                table: "erp_sales_companies",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_customer_price_lists_TenantId",
                table: "erp_sales_customer_price_lists",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_customer_price_lists_TenantId_CompanyCode_CustomerCode",
                table: "erp_sales_customer_price_lists",
                columns: new[] { "TenantId", "CompanyCode", "CustomerCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_integration_inbox_ProcessedAt",
                table: "erp_sales_integration_inbox",
                column: "ProcessedAt");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_integration_outbox_SentAt_OccurredAt",
                table: "erp_sales_integration_outbox",
                columns: new[] { "SentAt", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_items_TenantId",
                table: "erp_sales_items",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_items_TenantId_Code",
                table: "erp_sales_items",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_parties_TenantId",
                table: "erp_sales_parties",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_parties_TenantId_Code",
                table: "erp_sales_parties",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_price_lists_TenantId",
                table: "erp_sales_price_lists",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_price_lists_TenantId_CompanyCode_Code",
                table: "erp_sales_price_lists",
                columns: new[] { "TenantId", "CompanyCode", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_quotations_TenantId",
                table: "erp_sales_quotations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_quotations_TenantId_CompanyCode_Number",
                table: "erp_sales_quotations",
                columns: new[] { "TenantId", "CompanyCode", "Number" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_quotations_TenantId_CompanyCode_Status",
                table: "erp_sales_quotations",
                columns: new[] { "TenantId", "CompanyCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_sales_counters_TenantId",
                table: "erp_sales_sales_counters",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_sales_counters_TenantId_CompanyCode_DocumentType_Year",
                table: "erp_sales_sales_counters",
                columns: new[] { "TenantId", "CompanyCode", "DocumentType", "Year" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_sales_orders_TenantId",
                table: "erp_sales_sales_orders",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_sales_orders_TenantId_CompanyCode_CustomerCode",
                table: "erp_sales_sales_orders",
                columns: new[] { "TenantId", "CompanyCode", "CustomerCode" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_sales_orders_TenantId_CompanyCode_Number",
                table: "erp_sales_sales_orders",
                columns: new[] { "TenantId", "CompanyCode", "Number" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_sales_orders_TenantId_CompanyCode_Status",
                table: "erp_sales_sales_orders",
                columns: new[] { "TenantId", "CompanyCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_sales_settings_TenantId",
                table: "erp_sales_sales_settings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_sales_sales_settings_TenantId_CompanyCode",
                table: "erp_sales_sales_settings",
                columns: new[] { "TenantId", "CompanyCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_price_list_lines_PriceListId_ItemCode",
                table: "price_list_lines",
                columns: new[] { "PriceListId", "ItemCode" });

            migrationBuilder.CreateIndex(
                name: "IX_quotation_lines_QuotationId",
                table: "quotation_lines",
                column: "QuotationId");

            migrationBuilder.CreateIndex(
                name: "IX_sales_order_lines_SalesOrderId",
                table: "sales_order_lines",
                column: "SalesOrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_sales_approval_limits");

            migrationBuilder.DropTable(
                name: "erp_sales_companies");

            migrationBuilder.DropTable(
                name: "erp_sales_customer_price_lists");

            migrationBuilder.DropTable(
                name: "erp_sales_integration_inbox");

            migrationBuilder.DropTable(
                name: "erp_sales_integration_outbox");

            migrationBuilder.DropTable(
                name: "erp_sales_items");

            migrationBuilder.DropTable(
                name: "erp_sales_parties");

            migrationBuilder.DropTable(
                name: "erp_sales_sales_counters");

            migrationBuilder.DropTable(
                name: "erp_sales_sales_settings");

            migrationBuilder.DropTable(
                name: "price_list_lines");

            migrationBuilder.DropTable(
                name: "quotation_lines");

            migrationBuilder.DropTable(
                name: "sales_order_lines");

            migrationBuilder.DropTable(
                name: "erp_sales_price_lists");

            migrationBuilder.DropTable(
                name: "erp_sales_quotations");

            migrationBuilder.DropTable(
                name: "erp_sales_sales_orders");
        }
    }
}
