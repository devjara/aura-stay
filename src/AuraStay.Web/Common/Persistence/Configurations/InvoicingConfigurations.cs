using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

public sealed class PropertyBillingConfiguration : IEntityTypeConfiguration<PropertyBilling>
{
    public void Configure(EntityTypeBuilder<PropertyBilling> b)
    {
        b.ToTable("PropertyBilling", "core");
        b.HasKey(x => x.PropertyId);
        b.Property(x => x.PropertyId).ValueGeneratedNever();
        b.Property(x => x.Country).HasMaxLength(2).IsFixedLength().IsRequired();
        b.Property(x => x.TaxId).HasMaxLength(20).IsRequired();
        b.Property(x => x.LegalName).HasMaxLength(254).IsRequired();
        b.Property(x => x.Regime).HasMaxLength(10).IsRequired();
        b.Property(x => x.PostalCode).HasMaxLength(10).IsRequired();
        b.Property(x => x.Sells).HasConversion(EnumMaps.BusinessSales).HasMaxLength(10).HasDefaultValue(Domain.BusinessSales.Both).HasSentinel(Domain.BusinessSales.Both).IsRequired();
        b.Property(x => x.LodgingTaxLaw).HasMaxLength(200);
        b.Property(x => x.Events).HasConversion(EnumMaps.EventInvoicing).HasMaxLength(20).HasDefaultValue(Domain.EventInvoicing.AtEnd).HasSentinel(Domain.EventInvoicing.AtEnd).IsRequired();
        b.Property(x => x.GlobalPeriod).HasConversion(EnumMaps.InvoicePeriod).HasMaxLength(10).HasDefaultValue(Domain.InvoicePeriod.Month).HasSentinel(Domain.InvoicePeriod.Month).IsRequired();
        b.Property(x => x.SealTaxId).HasMaxLength(20);
        b.Property(x => x.SealSerial).HasMaxLength(64);
        b.Property(x => x.SealExpiresAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.SealCheckedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<User>().WithMany().HasForeignKey(x => x.SealCheckedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.PdfRequestNotes).HasMaxLength(1000);
        b.Property(x => x.PdfRequestedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<User>().WithMany().HasForeignKey(x => x.PdfRequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PropertySealConfiguration : IEntityTypeConfiguration<PropertySeal>
{
    public void Configure(EntityTypeBuilder<PropertySeal> b)
    {
        b.ToTable("PropertySeals", "core");
        b.HasKey(x => x.PropertyId);
        b.Property(x => x.PropertyId).ValueGeneratedNever();
        b.Property(x => x.TaxId).HasMaxLength(20).IsRequired();
        b.Property(x => x.Content).IsRequired();
        b.Property(x => x.StoredAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.StoredByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PropertyPlatformConfiguration : IEntityTypeConfiguration<PropertyPlatform>
{
    public void Configure(EntityTypeBuilder<PropertyPlatform> b)
    {
        b.ToTable("PropertyPlatforms", "core");
        b.HasKey(x => new { x.PropertyId, x.Source });
        b.Property(x => x.Source).HasConversion(EnumMaps.BookingSource).HasMaxLength(30);
        b.Property(x => x.Collection).HasConversion(EnumMaps.PlatformCollection).HasMaxLength(10).IsRequired();
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> b)
    {
        b.ToTable("Invoices", "core", t =>
        {
            t.HasCheckConstraint("CK_Invoices_Owner", "([Type] = 'invoice' AND (CASE WHEN [BookingId] IS NULL THEN 0 ELSE 1 END) + (CASE WHEN [TableCheckId] IS NULL THEN 0 ELSE 1 END) + (CASE WHEN [InquiryId] IS NULL THEN 0 ELSE 1 END) = 1 AND ([PaymentId] IS NULL OR [InquiryId] IS NOT NULL)) OR ([Type] = 'global' AND [BookingId] IS NULL AND [TableCheckId] IS NULL AND [InquiryId] IS NULL AND [PaymentId] IS NULL AND [Period] IS NOT NULL AND [PeriodFrom] IS NOT NULL AND [PeriodTo] >= [PeriodFrom]) OR ([Type] = 'credit_note' AND [BookingId] IS NULL AND [TableCheckId] IS NULL AND [InquiryId] IS NULL AND [PaymentId] IS NOT NULL AND [OriginalInvoiceId] IS NOT NULL)");
            t.HasCheckConstraint("CK_Invoices_Amounts", "[TotalAmount] > 0 AND [NetAmount] >= 0 AND [VatAmount] >= 0 AND [LodgingTaxAmount] >= 0 AND [TotalAmount] = [NetAmount] + [VatAmount] + [LodgingTaxAmount]");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Status).HasConversion(EnumMaps.InvoiceStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.Type).HasConversion(EnumMaps.InvoiceType).HasMaxLength(20).HasDefaultValue(Domain.InvoiceType.Invoice).HasSentinel(Domain.InvoiceType.Invoice).IsRequired();
        b.Property(x => x.Period).HasConversion(EnumMaps.InvoicePeriod).HasMaxLength(10);
        b.Property(x => x.CancelReason).HasConversion(EnumMaps.InvoiceCancelReason).HasMaxLength(20);
        b.Property(x => x.CancelledAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.AccountName).HasMaxLength(200).IsRequired();
        b.Property(x => x.AccountLabel).HasMaxLength(300).IsRequired();
        b.Property(x => x.Country).HasMaxLength(2).IsFixedLength().IsRequired();
        b.Property(x => x.Part).HasDefaultValue(1);
        b.Property(x => x.DocumentName).HasMaxLength(60).IsRequired();
        b.Property(x => x.IssuerTaxId).HasMaxLength(20).IsRequired();
        b.Property(x => x.IssuerName).HasMaxLength(254).IsRequired();
        b.Property(x => x.IssuerRegime).HasMaxLength(10).IsRequired();
        b.Property(x => x.IssuerPostalCode).HasMaxLength(10).IsRequired();
        b.Property(x => x.CustomerKind).HasConversion(EnumMaps.InvoicePartyKind).HasMaxLength(10).IsRequired();
        b.Property(x => x.CustomerTaxId).HasMaxLength(20).IsRequired();
        b.Property(x => x.CustomerName).HasMaxLength(254).IsRequired();
        b.Property(x => x.CustomerRegime).HasMaxLength(10).IsRequired();
        b.Property(x => x.CustomerUse).HasMaxLength(10).IsRequired();
        b.Property(x => x.CustomerPostalCode).HasMaxLength(10).IsRequired();
        b.Property(x => x.ForeignCountry).HasMaxLength(2).IsFixedLength();
        b.Property(x => x.ForeignTaxId).HasMaxLength(40);
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.NetAmount).HasPrecision(12, 2);
        b.Property(x => x.VatAmount).HasPrecision(12, 2);
        b.Property(x => x.LodgingTaxAmount).HasPrecision(12, 2);
        b.Property(x => x.TotalAmount).HasPrecision(12, 2);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.DiscardedAtUtc).HasColumnType("datetime2(3)");

        b.Property(x => x.PaymentForm).HasMaxLength(10).HasDefaultValue("").IsRequired();
        b.Property(x => x.PaymentMethod).HasMaxLength(10).HasDefaultValue("").IsRequired();
        b.Property(x => x.PaymentCard).HasConversion(EnumMaps.InvoiceCardKind).HasMaxLength(10);

        b.OwnsMany(x => x.Extras, extras => extras.ToJson());
        b.HasIndex(x => new { x.PropertyId, x.CreatedAtUtc });
        b.HasIndex(x => new { x.BookingId, x.Part }).IsUnique().HasFilter("[BookingId] IS NOT NULL AND [Status] = 'prepared' AND [IsSuperseded] = 0");
        b.HasIndex(x => new { x.TableCheckId, x.Part }).IsUnique().HasFilter("[TableCheckId] IS NOT NULL AND [Status] = 'prepared' AND [IsSuperseded] = 0");
        b.HasIndex(x => new { x.PaymentId, x.Part }).IsUnique().HasFilter("[PaymentId] IS NOT NULL AND [Status] = 'prepared' AND [IsSuperseded] = 0");
        b.HasIndex(x => new { x.InquiryId, x.Part }).IsUnique().HasFilter("[InquiryId] IS NOT NULL AND [PaymentId] IS NULL AND [Status] = 'prepared' AND [IsSuperseded] = 0");
        b.HasIndex(x => x.OriginalInvoiceId);

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TableCheck>().WithMany().HasForeignKey(x => x.TableCheckId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PrivateEventInquiry>().WithMany().HasForeignKey(x => x.InquiryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Invoice>().WithMany().HasForeignKey(x => x.OriginalInvoiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CancelledByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DiscardedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvoiceStampConfiguration : IEntityTypeConfiguration<InvoiceStamp>
{
    public void Configure(EntityTypeBuilder<InvoiceStamp> b)
    {
        b.ToTable("InvoiceStamps", "core", t => t.HasCheckConstraint("CK_InvoiceStamps_Stamped",
            "([State] = 'stamped' AND [StampedFile] IS NOT NULL AND [FiscalId] IS NOT NULL AND [StampedAt] IS NOT NULL) OR ([State] <> 'stamped' AND [StampedFile] IS NULL AND [FiscalId] IS NULL AND [StampedAt] IS NULL)"));
        b.HasKey(x => x.InvoiceId);
        b.Property(x => x.InvoiceId).ValueGeneratedNever();
        b.Property(x => x.State).HasConversion(EnumMaps.StampState).HasMaxLength(10).IsRequired();
        b.Property(x => x.SignedFile).IsRequired();
        b.Property(x => x.IssuedAt).HasColumnType("datetime2(0)");
        b.Property(x => x.StampedAt).HasColumnType("datetime2(0)");
        b.Property(x => x.RequestedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.NextAttemptAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.FiscalId).HasMaxLength(64);
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.Detail).HasMaxLength(2000);
        b.HasIndex(x => x.FiscalId).IsUnique().HasFilter("[FiscalId] IS NOT NULL");
        b.HasIndex(x => x.NextAttemptAtUtc).HasFilter("[NextAttemptAtUtc] IS NOT NULL");
        b.HasIndex(x => x.PropertyId);
        b.HasOne(x => x.Invoice).WithOne().HasForeignKey<InvoiceStamp>(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvoiceCancellationConfiguration : IEntityTypeConfiguration<InvoiceCancellation>
{
    public void Configure(EntityTypeBuilder<InvoiceCancellation> b)
    {
        b.ToTable("InvoiceCancellations", "core", t => t.HasCheckConstraint("CK_InvoiceCancellations_State",
            "([State] IN ('sending', 'asking') AND [NextAttemptAtUtc] IS NOT NULL) OR ([State] = 'held' AND [NextAttemptAtUtc] IS NULL AND [ReplacementInvoiceId] IS NOT NULL) OR ([State] IN ('refused', 'failed', 'kept', 'cancelled') AND [NextAttemptAtUtc] IS NULL AND [AnsweredAtUtc] IS NOT NULL)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Reason).HasConversion(EnumMaps.InvoiceCancelReason).HasMaxLength(20).IsRequired();
        b.Property(x => x.State).HasConversion(EnumMaps.CancelState).HasMaxLength(10).IsRequired();
        b.Property(x => x.RequestedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.NextAttemptAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ReceivedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.AnsweredAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.KeptAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.Problem).HasMaxLength(1000);
        b.Property(x => x.Attempts).IsConcurrencyToken();
        b.HasIndex(x => x.InvoiceId).IsUnique().HasDatabaseName("UX_InvoiceCancellations_Moving").HasFilter("[State] IN ('held', 'sending', 'asking')");
        b.HasIndex(x => new { x.InvoiceId, x.RequestedAtUtc });
        b.HasIndex(x => x.NextAttemptAtUtc).HasFilter("[NextAttemptAtUtc] IS NOT NULL");
        b.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Invoice>().WithMany().HasForeignKey(x => x.ReplacementInvoiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.KeptByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvoiceAddendaConfiguration : IEntityTypeConfiguration<InvoiceAddenda>
{
    public void Configure(EntityTypeBuilder<InvoiceAddenda> b)
    {
        b.ToTable("InvoiceAddendas", "core");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TaxId).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(254).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.OwnsMany(x => x.Fields, fields => fields.ToJson());
        b.HasIndex(x => new { x.PropertyId, x.TaxId }).IsUnique();
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvoiceCustomerDataConfiguration : IEntityTypeConfiguration<InvoiceCustomerData>
{
    public void Configure(EntityTypeBuilder<InvoiceCustomerData> b)
    {
        b.ToTable("InvoiceCustomerData", "core", t =>
        {
            t.HasCheckConstraint("CK_InvoiceCustomerData_Owner", "(CASE WHEN [BookingId] IS NULL THEN 0 ELSE 1 END) + (CASE WHEN [TableCheckId] IS NULL THEN 0 ELSE 1 END) + (CASE WHEN [InquiryId] IS NULL THEN 0 ELSE 1 END) = 1 AND ([PaymentId] IS NULL OR [InquiryId] IS NOT NULL)");
            t.HasCheckConstraint("CK_InvoiceCustomerData_Link", "[LinkToken] IS NULL OR ([LinkChannel] IS NOT NULL AND [LinkSentAtUtc] IS NOT NULL AND [LinkExpiresAtUtc] IS NOT NULL)");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.LinkToken).HasMaxLength(64).IsUnicode(false).UseCollation("Latin1_General_BIN2");
        b.Property(x => x.LinkChannel).HasConversion(EnumMaps.InvoiceLinkChannel).HasMaxLength(10);
        b.Property(x => x.LinkSentAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.LinkExpiresAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.Place).HasMaxLength(200).IsRequired();
        b.Property(x => x.TotalAmount).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.CustomerKind).HasConversion(EnumMaps.InvoicePartyKind).HasMaxLength(10).IsRequired();
        b.Property(x => x.Residence).HasMaxLength(2).IsRequired();
        b.Property(x => x.TaxId).HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasMaxLength(254).IsRequired();
        b.Property(x => x.Regime).HasMaxLength(10).IsRequired();
        b.Property(x => x.PostalCode).HasMaxLength(10).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.ReceivedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.Origin).HasConversion(EnumMaps.InvoiceDataOrigin).HasMaxLength(10);

        b.HasIndex(x => x.LinkToken).IsUnique().HasFilter("[LinkToken] IS NOT NULL");
        b.HasIndex(x => x.BookingId).IsUnique().HasFilter("[BookingId] IS NOT NULL");
        b.HasIndex(x => x.TableCheckId).IsUnique().HasFilter("[TableCheckId] IS NOT NULL");
        b.HasIndex(x => x.PaymentId).IsUnique().HasFilter("[PaymentId] IS NOT NULL");
        b.HasIndex(x => x.InquiryId).IsUnique().HasFilter("[InquiryId] IS NOT NULL AND [PaymentId] IS NULL");
        b.HasIndex(x => x.PropertyId);

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TableCheck>().WithMany().HasForeignKey(x => x.TableCheckId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PrivateEventInquiry>().WithMany().HasForeignKey(x => x.InquiryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.LinkSentByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLineRow>
{
    public void Configure(EntityTypeBuilder<InvoiceLineRow> b)
    {
        b.ToTable("InvoiceLines", "core");
        b.HasKey(x => new { x.InvoiceId, x.Position });
        b.Property(x => x.Position).ValueGeneratedNever();
        b.Property(x => x.Kind).HasConversion(EnumMaps.InvoiceChargeKind).HasMaxLength(20).IsRequired();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.NetAmount).HasPrecision(12, 2);
        b.Property(x => x.AccountName).HasMaxLength(200);
        b.Property(x => x.AccountLabel).HasMaxLength(300);
        b.OwnsMany(x => x.Taxes, taxes =>
        {
            taxes.ToTable("InvoiceLineTaxes", "core", t =>
                t.HasCheckConstraint("CK_InvoiceLineTaxes_Amounts", "[BaseAmount] >= 0 AND [Amount] >= 0 AND [Rate] BETWEEN 0 AND 100"));
            taxes.WithOwner().HasForeignKey("InvoiceId", "Position");
            taxes.HasKey("InvoiceId", "Position", "Kind", "Rate");
            taxes.Property(x => x.Kind).HasConversion(EnumMaps.InvoiceTaxKind).HasMaxLength(20).ValueGeneratedNever();
            taxes.Property(x => x.Rate).HasPrecision(7, 4).ValueGeneratedNever();
            taxes.Property(x => x.BaseAmount).HasPrecision(12, 2);
            taxes.Property(x => x.Amount).HasPrecision(12, 2);
        });
        b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TableCheck>().WithMany().HasForeignKey(x => x.TableCheckId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PrivateEventInquiry>().WithMany().HasForeignKey(x => x.InquiryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Invoice).WithMany(x => x.Lines).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
    }
}
