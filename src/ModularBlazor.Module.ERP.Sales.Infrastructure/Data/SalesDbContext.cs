using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Sales.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Sales.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PriceListAggregate;
using ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;

namespace ModularBlazor.Module.ERP.Sales.Infrastructure.Data;

/// <summary>
/// The module's tenant data: schema "erp_sales" in each tenant's database (table prefix on engines without schemas).
/// The platform's <see cref="TenantDbContext"/> adds the tenant filter on every <c>ITenantOwned</c> entity, stamps the
/// tenant on save and dispatches domain events. The entity mappings are the <c>IEntityTypeConfiguration</c> classes in
/// <c>Data/Config</c>; the migrations, one set per engine, are in <c>Data/Migrations/&lt;Provider&gt;</c>.
/// <para><see cref="UsesIntegrationEvents"/> maps the platform's integration outbox and inbox.</para>
/// </summary>
public sealed class SalesDbContext(DbContextOptions<SalesDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => "erp_sales";

    protected override bool UsesIntegrationEvents => true;

    public DbSet<CompanyCopy> Companies => Set<CompanyCopy>();
    public DbSet<ItemCopy> Items => Set<ItemCopy>();
    public DbSet<PartyCopy> Parties => Set<PartyCopy>();
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<SalesSettings> Settings => Set<SalesSettings>();
    public DbSet<ApprovalLimit> ApprovalLimits => Set<ApprovalLimit>();
    public DbSet<SalesCounter> SalesCounters => Set<SalesCounter>();
    public DbSet<PriceList> PriceLists => Set<PriceList>();
    public DbSet<CustomerPriceList> CustomerPriceLists => Set<CustomerPriceList>();
    public DbSet<Quotation> Quotations => Set<Quotation>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
}
