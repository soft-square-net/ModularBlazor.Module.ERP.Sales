using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.Sales.Core;
using ModularBlazor.Module.ERP.Sales.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Sales.Core.OrderAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Sales.Core.PriceListAggregate;
using ModularBlazor.Module.ERP.Sales.Core.QuotationAggregate;
using ModularBlazor.Module.ERP.Sales.Core.SettingsAggregate;

namespace ModularBlazor.Module.ERP.Sales.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class ItemCopyConfiguration : IEntityTypeConfiguration<ItemCopy>
{
    public void Configure(EntityTypeBuilder<ItemCopy> item)
    {
        item.ToTable("items");
        item.Property(i => i.Code).HasMaxLength(ItemCopy.CodeMaxLength);
        item.Property(i => i.NameEn).HasMaxLength(Rules.NameMaxLength);
        item.Property(i => i.NameAr).HasMaxLength(Rules.NameMaxLength);
        item.Property(i => i.UnitCode).HasMaxLength(10);
        item.Property(i => i.Tracking).HasConversion<string>().HasMaxLength(10);
        item.Property(i => i.Barcode).HasMaxLength(50);
        item.HasIndex(i => new { i.TenantId, i.Code }).IsUnique();
    }
}

public sealed class PartyCopyConfiguration : IEntityTypeConfiguration<PartyCopy>
{
    public void Configure(EntityTypeBuilder<PartyCopy> party)
    {
        party.ToTable("parties");
        party.Property(p => p.Code).HasMaxLength(PartyCopy.CodeMaxLength);
        party.Property(p => p.NameEn).HasMaxLength(Rules.NameMaxLength);
        party.Property(p => p.NameAr).HasMaxLength(Rules.NameMaxLength);
        party.Property(p => p.CreditLimit).HasPrecision(19, 4);
        party.HasIndex(p => new { p.TenantId, p.Code }).IsUnique();
    }
}

public sealed class SalesOrderConfiguration : IEntityTypeConfiguration<SalesOrder>
{
    public void Configure(EntityTypeBuilder<SalesOrder> order)
    {
        order.ToTable("sales_orders");
        order.Property(o => o.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        order.Property(o => o.Number).HasMaxLength(SalesOrder.NumberMaxLength);
        order.Property(o => o.CustomerCode).HasMaxLength(PartyCopy.CodeMaxLength);
        order.Property(o => o.Currency).HasMaxLength(3);
        order.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        order.Property(o => o.PriceListCode).HasMaxLength(Rules.CodeMaxLength);
        order.Property(o => o.QuotationNumber).HasMaxLength(SalesOrder.NumberMaxLength);
        order.Property(o => o.Reference).HasMaxLength(SalesOrder.ReferenceMaxLength);
        order.Property(o => o.Notes).HasMaxLength(SalesOrder.TextMaxLength);
        order.Property(o => o.ReturnReason).HasMaxLength(SalesOrder.TextMaxLength);
        order.Property(o => o.CreatedBy).HasMaxLength(SalesOrder.UserMaxLength);
        order.Property(o => o.ApprovedBy).HasMaxLength(SalesOrder.UserMaxLength);
        order.Property(o => o.Version).IsConcurrencyToken();
        order.Ignore(o => o.Total);
        order.Ignore(o => o.NeedsNumber);
        order.HasIndex(o => new { o.TenantId, o.CompanyCode, o.Number });
        order.HasIndex(o => new { o.TenantId, o.CompanyCode, o.Status });
        order.HasIndex(o => new { o.TenantId, o.CompanyCode, o.CustomerCode });
        order.OwnsMany(o => o.Lines, line =>
        {
            line.ToTable("sales_order_lines");
            line.WithOwner().HasForeignKey("SalesOrderId");
            line.HasKey(l => l.Id);
            line.Property(l => l.ItemCode).HasMaxLength(ItemCopy.CodeMaxLength);
            line.Property(l => l.Description).HasMaxLength(LineRules.DescriptionMaxLength);
            line.Property(l => l.Quantity).HasPrecision(19, 4);
            line.Property(l => l.UnitPrice).HasPrecision(19, 6);
            line.Property(l => l.ListPrice).HasPrecision(19, 6);
            line.Property(l => l.DeliveredQuantity).HasPrecision(19, 4);
            line.Property(l => l.InvoicedQuantity).HasPrecision(19, 4);
            line.Property(l => l.OverrideReason).HasMaxLength(LineRules.ReasonMaxLength);
            line.Ignore(l => l.Total);
            line.Ignore(l => l.Remaining);
        });
        order.Navigation(o => o.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
        order.Ignore(o => o.IsDelivering);
        order.Ignore(o => o.IsFullyDelivered);
        order.Ignore(o => o.IsInvoicing);
        order.Ignore(o => o.Uninvoiced);
        order.Ignore(o => o.ToCommit);
        order.OwnsMany(o => o.Deliveries, delivery =>
        {
            delivery.ToTable("sales_order_deliveries");
            delivery.WithOwner().HasForeignKey("SalesOrderId");
            delivery.HasKey(d => d.Id);
            delivery.Property(d => d.DocumentNumber).HasMaxLength(40);
            delivery.Property(d => d.Quantity).HasPrecision(19, 4);
            delivery.HasIndex("SalesOrderId", nameof(OrderDelivery.DocumentNumber), nameof(OrderDelivery.LineNumber)).IsUnique();
        });
        order.Navigation(o => o.Deliveries).UsePropertyAccessMode(PropertyAccessMode.Field);
        order.OwnsMany(o => o.Invoices, invoice =>
        {
            invoice.ToTable("sales_order_invoices");
            invoice.WithOwner().HasForeignKey("SalesOrderId");
            invoice.HasKey(i => i.Id);
            invoice.Property(i => i.InvoiceNumber).HasMaxLength(40);
            invoice.Property(i => i.Quantity).HasPrecision(19, 4);
            invoice.HasIndex("SalesOrderId", nameof(OrderInvoice.InvoiceNumber), nameof(OrderInvoice.LineNumber)).IsUnique();
        });
        order.Navigation(o => o.Invoices).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class SalesSettingsConfiguration : IEntityTypeConfiguration<SalesSettings>
{
    public void Configure(EntityTypeBuilder<SalesSettings> settings)
    {
        settings.ToTable("sales_settings");
        settings.Property(s => s.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        settings.Property(s => s.DefaultApprovalLimit).HasPrecision(19, 4);
        settings.Property(s => s.Version).IsConcurrencyToken();
        settings.HasIndex(s => new { s.TenantId, s.CompanyCode }).IsUnique();
    }
}

public sealed class ApprovalLimitConfiguration : IEntityTypeConfiguration<ApprovalLimit>
{
    public void Configure(EntityTypeBuilder<ApprovalLimit> limit)
    {
        limit.ToTable("approval_limits");
        limit.Property(l => l.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        limit.Property(l => l.UserId).HasMaxLength(ApprovalLimit.UserMaxLength);
        limit.Property(l => l.Limit).HasPrecision(19, 4);
        limit.Property(l => l.Version).IsConcurrencyToken();
        limit.HasIndex(l => new { l.TenantId, l.CompanyCode, l.UserId }).IsUnique();
    }
}

public sealed class SalesCounterConfiguration : IEntityTypeConfiguration<SalesCounter>
{
    public void Configure(EntityTypeBuilder<SalesCounter> counter)
    {
        counter.ToTable("sales_counters");
        counter.Property(c => c.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        counter.Property(c => c.DocumentType).HasMaxLength(20);
        counter.HasIndex(c => new { c.TenantId, c.CompanyCode, c.DocumentType, c.Year }).IsUnique();
    }
}

public sealed class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> list)
    {
        list.ToTable("price_lists");
        list.Property(p => p.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        list.Property(p => p.Code).HasMaxLength(Rules.CodeMaxLength);
        list.Property(p => p.NameEn).HasMaxLength(Rules.NameMaxLength);
        list.Property(p => p.NameAr).HasMaxLength(Rules.NameMaxLength);
        list.Property(p => p.Currency).HasMaxLength(3);
        list.Property(p => p.Version).IsConcurrencyToken();
        list.HasIndex(p => new { p.TenantId, p.CompanyCode, p.Code }).IsUnique();
        list.OwnsMany(p => p.Lines, line =>
        {
            line.ToTable("price_list_lines");
            line.WithOwner().HasForeignKey("PriceListId");
            line.HasKey(l => l.Id);
            line.Property(l => l.ItemCode).HasMaxLength(ItemCopy.CodeMaxLength);
            line.Property(l => l.Price).HasPrecision(19, 6);
            line.Property(l => l.MinQuantity).HasPrecision(19, 4);
            line.HasIndex("PriceListId", nameof(PriceLine.ItemCode));
        });
        list.Navigation(p => p.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class CustomerPriceListConfiguration : IEntityTypeConfiguration<CustomerPriceList>
{
    public void Configure(EntityTypeBuilder<CustomerPriceList> row)
    {
        row.ToTable("customer_price_lists");
        row.Property(c => c.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        row.Property(c => c.CustomerCode).HasMaxLength(PartyCopy.CodeMaxLength);
        row.Property(c => c.PriceListCode).HasMaxLength(Rules.CodeMaxLength);
        row.Property(c => c.Version).IsConcurrencyToken();
        row.HasIndex(c => new { c.TenantId, c.CompanyCode, c.CustomerCode }).IsUnique();
    }
}

public sealed class QuotationConfiguration : IEntityTypeConfiguration<Quotation>
{
    public void Configure(EntityTypeBuilder<Quotation> quotation)
    {
        quotation.ToTable("quotations");
        quotation.Property(q => q.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        quotation.Property(q => q.Number).HasMaxLength(SalesOrder.NumberMaxLength);
        quotation.Property(q => q.CustomerCode).HasMaxLength(PartyCopy.CodeMaxLength);
        quotation.Property(q => q.Currency).HasMaxLength(3);
        quotation.Property(q => q.PriceListCode).HasMaxLength(Rules.CodeMaxLength);
        quotation.Property(q => q.Status).HasConversion<string>().HasMaxLength(20);
        quotation.Property(q => q.Reference).HasMaxLength(Quotation.ReferenceMaxLength);
        quotation.Property(q => q.Notes).HasMaxLength(Quotation.TextMaxLength);
        quotation.Property(q => q.CreatedBy).HasMaxLength(Quotation.UserMaxLength);
        quotation.Property(q => q.Version).IsConcurrencyToken();
        quotation.Ignore(q => q.Total);
        quotation.Ignore(q => q.NeedsNumber);
        quotation.HasIndex(q => new { q.TenantId, q.CompanyCode, q.Number });
        quotation.HasIndex(q => new { q.TenantId, q.CompanyCode, q.Status });
        quotation.OwnsMany(q => q.Lines, line =>
        {
            line.ToTable("quotation_lines");
            line.WithOwner().HasForeignKey("QuotationId");
            line.HasKey(l => l.Id);
            line.Property(l => l.ItemCode).HasMaxLength(ItemCopy.CodeMaxLength);
            line.Property(l => l.Description).HasMaxLength(LineRules.DescriptionMaxLength);
            line.Property(l => l.Quantity).HasPrecision(19, 4);
            line.Property(l => l.UnitPrice).HasPrecision(19, 6);
            line.Property(l => l.ListPrice).HasPrecision(19, 6);
            line.Property(l => l.OverrideReason).HasMaxLength(LineRules.ReasonMaxLength);
            line.Ignore(l => l.Total);
        });
        quotation.Navigation(q => q.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
