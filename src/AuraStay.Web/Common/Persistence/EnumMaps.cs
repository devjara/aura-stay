using Goals = AuraStay.Web.Features.Hospitality.Reporting.Models;
using Menu = AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Common.Domain;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Mapa canónico enum ↔ cadena en base de datos. Sección 9 de
/// <c>staydatabase.md</c>.
/// </summary>
public static class EnumMaps
{
    public static readonly ValueConverter<BookingStatus, string> BookingStatus = For(
        (Domain.BookingStatus.Pending, "pending"),
        (Domain.BookingStatus.Confirmed, "confirmed"),
        (Domain.BookingStatus.CheckedIn, "checked_in"),
        (Domain.BookingStatus.CheckedOut, "checked_out"),
        (Domain.BookingStatus.Cancelled, "cancelled"));

    public static readonly ValueConverter<BookingSource, string> BookingSource = For(
        (Domain.BookingSource.WebDirect, "web"),
        (Domain.BookingSource.BookingIcal, "booking_ical"),
        (Domain.BookingSource.AirbnbIcal, "airbnb_ical"),
        (Domain.BookingSource.Manual, "manual"),
        (Domain.BookingSource.Expedia, "expedia"));

    public static readonly ValueConverter<PlatformCollection, string> PlatformCollection = For(
        (Domain.PlatformCollection.Hotel, "hotel"),
        (Domain.PlatformCollection.Platform, "platform"),
        (Domain.PlatformCollection.Resale, "resale"));

    public static readonly ValueConverter<InvoiceStatus, string> InvoiceStatus = For(
        (Domain.InvoiceStatus.Prepared, "prepared"),
        (Domain.InvoiceStatus.Discarded, "discarded"),
        (Domain.InvoiceStatus.Cancelled, "cancelled"));

    public static readonly ValueConverter<StampState, string> StampState = For(
        (Domain.StampState.Sending, "sending"),
        (Domain.StampState.Waiting, "waiting"),
        (Domain.StampState.Stamped, "stamped"),
        (Domain.StampState.Rejected, "rejected"));

    public static readonly ValueConverter<CancelState, string> CancelState = For(
        (Domain.CancelState.Held, "held"),
        (Domain.CancelState.Sending, "sending"),
        (Domain.CancelState.Asking, "asking"),
        (Domain.CancelState.Refused, "refused"),
        (Domain.CancelState.Failed, "failed"),
        (Domain.CancelState.Kept, "kept"),
        (Domain.CancelState.Cancelled, "cancelled"));

    public static readonly ValueConverter<InvoiceType, string> InvoiceType = For(
        (Domain.InvoiceType.Invoice, "invoice"),
        (Domain.InvoiceType.Global, "global"),
        (Domain.InvoiceType.CreditNote, "credit_note"));

    public static readonly ValueConverter<EventInvoicing, string> EventInvoicing = For(
        (Domain.EventInvoicing.AtEnd, "at_end"),
        (Domain.EventInvoicing.PerPayment, "per_payment"),
        (Domain.EventInvoicing.Never, "never"));

    public static readonly ValueConverter<BusinessSales, string> BusinessSales = For(
        (Domain.BusinessSales.Both, "both"),
        (Domain.BusinessSales.Lodging, "lodging"),
        (Domain.BusinessSales.Restaurant, "restaurant"));

    public static readonly ValueConverter<InvoicePeriod, string> InvoicePeriod = For(
        (Domain.InvoicePeriod.Day, "day"),
        (Domain.InvoicePeriod.Week, "week"),
        (Domain.InvoicePeriod.Month, "month"));

    public static readonly ValueConverter<AuraStay.Invoicing.Models.CancelReason, string> InvoiceCancelReason = For(
        (AuraStay.Invoicing.Models.CancelReason.Replaced, "replaced"),
        (AuraStay.Invoicing.Models.CancelReason.Duplicate, "duplicate"),
        (AuraStay.Invoicing.Models.CancelReason.NotDone, "not_done"),
        (AuraStay.Invoicing.Models.CancelReason.SplitFromGlobal, "split_from_global"));

    public static readonly ValueConverter<AuraStay.Invoicing.Models.PartyKind, string> InvoicePartyKind = For(
        (AuraStay.Invoicing.Models.PartyKind.Person, "person"),
        (AuraStay.Invoicing.Models.PartyKind.Company, "company"));

    public static readonly ValueConverter<Domain.InvoiceLinkChannel, string> InvoiceLinkChannel = For(
        (Domain.InvoiceLinkChannel.WhatsApp, "whatsapp"),
        (Domain.InvoiceLinkChannel.Email, "email"),
        (Domain.InvoiceLinkChannel.Copied, "copied"));

    public static readonly ValueConverter<Domain.InvoiceDataOrigin, string> InvoiceDataOrigin = For(
        (Domain.InvoiceDataOrigin.Portal, "portal"),
        (Domain.InvoiceDataOrigin.Link, "link"));

    public static readonly ValueConverter<AuraStay.Invoicing.Models.CardKind, string> InvoiceCardKind = For(
        (AuraStay.Invoicing.Models.CardKind.Credit, "credit"),
        (AuraStay.Invoicing.Models.CardKind.Debit, "debit"));

    public static readonly ValueConverter<AuraStay.Invoicing.Models.ChargeKind, string> InvoiceChargeKind = For(
        (AuraStay.Invoicing.Models.ChargeKind.Lodging, "lodging"),
        (AuraStay.Invoicing.Models.ChargeKind.Restaurant, "restaurant"),
        (AuraStay.Invoicing.Models.ChargeKind.Event, "event"),
        (AuraStay.Invoicing.Models.ChargeKind.Other, "other"));

    public static readonly ValueConverter<AuraStay.Invoicing.Models.TaxKind, string> InvoiceTaxKind = For(
        (AuraStay.Invoicing.Models.TaxKind.Vat, "vat"),
        (AuraStay.Invoicing.Models.TaxKind.LodgingTax, "lodging_tax"));

    public static readonly ValueConverter<LodgingTaxMode, string> LodgingTaxMode = For(
        (Domain.LodgingTaxMode.None, "none"),
        (Domain.LodgingTaxMode.Included, "included"),
        (Domain.LodgingTaxMode.Added, "added"));

    public static readonly ValueConverter<BlockKind, string> BlockKind = For(
        (Domain.BlockKind.Maintenance, "maintenance"),
        (Domain.BlockKind.DeepCleaning, "deep_clean"),
        (Domain.BlockKind.OwnerUse, "owner_use"),
        (Domain.BlockKind.Internal, "internal"),
        (Domain.BlockKind.PrivateEvent, "private_event"),
        (Domain.BlockKind.SeasonalClosure, "seasonal_close"),
        (Domain.BlockKind.ExternalIcal, "external_ical"));

    public static readonly ValueConverter<PaymentProvider, string> PaymentProvider = For(
        (Domain.PaymentProvider.Stripe, "stripe"),
        (Domain.PaymentProvider.MercadoPago, "mercadopago"),
        (Domain.PaymentProvider.Transfer, "transfer"),
        (Domain.PaymentProvider.Cash, "cash"),
        (Domain.PaymentProvider.PosTerminal, "pos_terminal"));

    public static readonly ValueConverter<PaymentType, string> PaymentType = For(
        (Domain.PaymentType.Deposit, "deposit"),
        (Domain.PaymentType.Full, "full"),
        (Domain.PaymentType.Balance, "balance"),
        (Domain.PaymentType.Refund, "refund"),
        (Domain.PaymentType.Tip, "tip"));

    public static readonly ValueConverter<TableLineState, string> TableLineState = For(
        (Domain.TableLineState.Pending, "pending"),
        (Domain.TableLineState.InKitchen, "in_kitchen"),
        (Domain.TableLineState.Served, "served"),
        (Domain.TableLineState.Cancelled, "cancelled"));

    public static readonly ValueConverter<TableCheckBilling, string> TableCheckBilling = For(
        (Domain.TableCheckBilling.Room, "room"),
        (Domain.TableCheckBilling.Pos, "pos"),
        (Domain.TableCheckBilling.Cash, "cash"));

    public static readonly ValueConverter<DietFlag, string> DietFlag = For(
        (Domain.DietFlag.Nuts, "nuts"),
        (Domain.DietFlag.Shellfish, "shellfish"),
        (Domain.DietFlag.Gluten, "gluten"),
        (Domain.DietFlag.Lactose, "lactose"),
        (Domain.DietFlag.Vegetarian, "vegetarian"),
        (Domain.DietFlag.Vegan, "vegan"));

    public static readonly ValueConverter<TipPayoutMethod, string> TipPayoutMethod = For(
        (Domain.TipPayoutMethod.Equal, "equal"),
        (Domain.TipPayoutMethod.ByChecks, "by_checks"),
        (Domain.TipPayoutMethod.Manual, "manual"));

    public static readonly ValueConverter<PaymentStatus, string> PaymentStatus = For(
        (Domain.PaymentStatus.Pending, "pending"),
        (Domain.PaymentStatus.Succeeded, "succeeded"),
        (Domain.PaymentStatus.Failed, "failed"),
        (Domain.PaymentStatus.Refunded, "refunded"));

    public static readonly ValueConverter<AddonPricingType, string> AddonPricingType = For(
        (Domain.AddonPricingType.PerStay, "per_stay"),
        (Domain.AddonPricingType.PerNight, "per_night"),
        (Domain.AddonPricingType.PerGuest, "per_guest"));

    public static readonly ValueConverter<DiscountType, string> DiscountType = For(
        (Domain.DiscountType.Percentage, "percentage"),
        (Domain.DiscountType.Fixed, "fixed"));

    public static readonly ValueConverter<UnitStatus, string> UnitStatus = For(
        (Domain.UnitStatus.Active, "active"),
        (Domain.UnitStatus.Maintenance, "maintenance"),
        (Domain.UnitStatus.Inactive, "inactive"));

    /// <summary>PascalCase a propósito: estas cadenas viajan en el JWT.</summary>
    public static readonly ValueConverter<UserRole, string> UserRole = For(
        (Domain.UserRole.SuperAdmin, "SuperAdmin"),
        (Domain.UserRole.Admin, "Admin"),
        (Domain.UserRole.Staff, "Staff"));

    public static readonly ValueConverter<IcalPlatform, string> IcalPlatform = For(
        (Domain.IcalPlatform.Booking, "booking"),
        (Domain.IcalPlatform.Airbnb, "airbnb"),
        (Domain.IcalPlatform.Expedia, "expedia"),
        (Domain.IcalPlatform.Other, "other"));

    public static readonly ValueConverter<LogoVariant, string> LogoVariant = For(
        (Domain.LogoVariant.Wide, "wide"),
        (Domain.LogoVariant.Square, "square"),
        (Domain.LogoVariant.Cover, "cover"));

    public static readonly ValueConverter<SyncStatus, string> SyncStatus = For(
        (Domain.SyncStatus.Ok, "ok"),
        (Domain.SyncStatus.Error, "error"));

    public static readonly ValueConverter<DemandLevel, string> DemandLevel = For(
        (Domain.DemandLevel.Medium, "medium"),
        (Domain.DemandLevel.High, "high"));

    public static readonly ValueConverter<SocialNetwork, string> SocialNetwork = For(
        (Domain.SocialNetwork.Instagram, "instagram"),
        (Domain.SocialNetwork.Facebook, "facebook"),
        (Domain.SocialNetwork.TikTok, "tiktok"));

    public static readonly ValueConverter<PostStep, string> PostStep = For(
        (Domain.PostStep.Announce, "announce"),
        (Domain.PostStep.Show, "show"),
        (Domain.PostStep.Price, "price"),
        (Domain.PostStep.LastCall, "last_call"),
        (Domain.PostStep.Arrive, "arrive"));

    public static readonly ValueConverter<PriceIdeaKind, string> PriceIdeaKind = For(
        (Domain.PriceIdeaKind.Gap, "gap"),
        (Domain.PriceIdeaKind.Market, "market"),
        (Domain.PriceIdeaKind.Fair, "fair"));

    public static readonly ValueConverter<PrivateEventType, string> PrivateEventType = For(
        (Domain.PrivateEventType.Wedding, "wedding"),
        (Domain.PrivateEventType.Honeymoon, "honeymoon"),
        (Domain.PrivateEventType.PrivateDinner, "private_dinner"),
        (Domain.PrivateEventType.Corporate, "corporate"),
        (Domain.PrivateEventType.Quinceanera, "quinceanera"),
        (Domain.PrivateEventType.Birthday, "birthday"),
        (Domain.PrivateEventType.Gathering, "gathering"),
        (Domain.PrivateEventType.Other, "other"));

    public static readonly ValueConverter<InquiryStatus, string> InquiryStatus = For(
        (Domain.InquiryStatus.New, "new"),
        (Domain.InquiryStatus.InReview, "in_review"),
        (Domain.InquiryStatus.Confirmed, "confirmed"),
        (Domain.InquiryStatus.Discarded, "discarded"));

    public static readonly ValueConverter<EventGuestKind, string> EventGuestKind = For(
        (Domain.EventGuestKind.Adult, "adult"),
        (Domain.EventGuestKind.Minor, "minor"));

    public static readonly ValueConverter<TableStatus, string> TableStatus = For(
        (Domain.TableStatus.Pending, "pending"),
        (Domain.TableStatus.Confirmed, "confirmed"),
        (Domain.TableStatus.Seated, "seated"),
        (Domain.TableStatus.Cancelled, "cancelled"),
        (Domain.TableStatus.NoShow, "no_show"),
        (Domain.TableStatus.Waiting, "waiting"),
        (Domain.TableStatus.Released, "released"));

    public static readonly ValueConverter<CategoryCatalog, string> CategoryCatalog = For(
        (Domain.CategoryCatalog.Units, "units"),
        (Domain.CategoryCatalog.Dishes, "dishes"),
        (Domain.CategoryCatalog.Services, "services"),
        (Domain.CategoryCatalog.Supplies, "supplies"),
        (Domain.CategoryCatalog.LostItems, "lost_items"),
        (Domain.CategoryCatalog.MealServices, "meal_services"),
        (Domain.CategoryCatalog.ServiceAreas, "service_areas"));

    public static readonly ValueConverter<CategoryTone, string> CategoryTone = For(
        (Domain.CategoryTone.Blue, "blue"),
        (Domain.CategoryTone.Peach, "peach"),
        (Domain.CategoryTone.Green, "green"),
        (Domain.CategoryTone.Lilac, "lilac"),
        (Domain.CategoryTone.Sand, "sand"),
        (Domain.CategoryTone.Pink, "pink"));

    public static readonly ValueConverter<Menu.DietTag, string> DietTag = For(
        (Menu.DietTag.GlutenFree, "gluten_free"),
        (Menu.DietTag.Vegan, "vegan"),
        (Menu.DietTag.Vegetarian, "vegetarian"),
        (Menu.DietTag.LactoseFree, "lactose_free"),
        (Menu.DietTag.ContainsNuts, "contains_nuts"),
        (Menu.DietTag.Shellfish, "shellfish"));

    public static readonly ValueConverter<LuggagePieceKind, string> LuggagePieceKind = For(
        (Domain.LuggagePieceKind.Suitcase, "suitcase"),
        (Domain.LuggagePieceKind.Bag, "bag"),
        (Domain.LuggagePieceKind.Box, "box"),
        (Domain.LuggagePieceKind.SportsGear, "sports"));

    public static readonly ValueConverter<StorageMoment, string> StorageMoment = For(
        (Domain.StorageMoment.PreCheckIn, "pre_check_in"),
        (Domain.StorageMoment.PostCheckOut, "post_check_out"),
        (Domain.StorageMoment.Temporary, "temporary"));

    public static readonly ValueConverter<LostItemDelivery, string> LostItemDelivery = For(
        (Domain.LostItemDelivery.InPerson, "in_person"),
        (Domain.LostItemDelivery.Courier, "courier"));

    public static readonly ValueConverter<TagKind, string> TagKind = For(
        (Domain.TagKind.Luggage, "luggage"),
        (Domain.TagKind.Wristband, "wristband"));

    public static readonly ValueConverter<TagCondition, string> TagCondition = For(
        (Domain.TagCondition.Ok, "ok"),
        (Domain.TagCondition.Damaged, "damaged"),
        (Domain.TagCondition.Lost, "lost"),
        (Domain.TagCondition.Retired, "retired"));

    public static readonly ValueConverter<DeviceKind, string> DeviceKind = For(
        (Domain.DeviceKind.NfcReader, "nfc_reader"),
        (Domain.DeviceKind.Printer58, "printer_58"),
        (Domain.DeviceKind.Printer80, "printer_80"),
        (Domain.DeviceKind.QrScanner, "qr_scanner"));

    public static readonly ValueConverter<DeviceConnection, string> DeviceConnection = For(
        (Domain.DeviceConnection.Usb, "usb"),
        (Domain.DeviceConnection.Network, "network"),
        (Domain.DeviceConnection.Browser, "browser"));

    public static readonly ValueConverter<PlateLocation, string> PlateLocation = For(
        (Domain.PlateLocation.Accommodation, "accommodation"),
        (Domain.PlateLocation.Restaurant, "restaurant"),
        (Domain.PlateLocation.CommonArea, "common_area"));

    public static readonly ValueConverter<PlateAction, string> PlateAction = For(
        (Domain.PlateAction.DigitalMenu, "digital_menu"),
        (Domain.PlateAction.Concierge, "concierge"),
        (Domain.PlateAction.ResortAgenda, "resort_agenda"));

    public static readonly ValueConverter<StockMeasure, string> StockMeasure = For(
        (Domain.StockMeasure.Piece, "piece"),
        (Domain.StockMeasure.Bottle, "bottle"),
        (Domain.StockMeasure.Liter, "liter"),
        (Domain.StockMeasure.Kilogram, "kilogram"),
        (Domain.StockMeasure.Box, "box"),
        (Domain.StockMeasure.Package, "package"),
        (Domain.StockMeasure.Load, "load"));

    public static readonly ValueConverter<StockPlace, string> StockPlace = For(
        (Domain.StockPlace.General, "general"),
        (Domain.StockPlace.Kitchen, "kitchen"),
        (Domain.StockPlace.Cleaning, "cleaning"),
        (Domain.StockPlace.Reception, "reception"));

    public static readonly ValueConverter<StockMovementType, string> StockMovementType = For(
        (Domain.StockMovementType.Entry, "entry"),
        (Domain.StockMovementType.Exit, "exit"),
        (Domain.StockMovementType.Count, "count"));

    public static readonly ValueConverter<StockArea, string> StockArea = For(
        (Domain.StockArea.Kitchen, "kitchen"),
        (Domain.StockArea.Cleaning, "cleaning"),
        (Domain.StockArea.Units, "units"),
        (Domain.StockArea.Maintenance, "maintenance"),
        (Domain.StockArea.Reception, "reception"),
        (Domain.StockArea.Purchase, "purchase"),
        (Domain.StockArea.Count, "count"));

    public static readonly ValueConverter<StockPayment, string> StockPayment = For(
        (Domain.StockPayment.Cash, "cash"),
        (Domain.StockPayment.Transfer, "transfer"),
        (Domain.StockPayment.Card, "card"),
        (Domain.StockPayment.Courtesy, "courtesy"));

    public static readonly ValueConverter<ChatAuthor, string> ChatAuthor = For(
        (Domain.ChatAuthor.Guest, "guest"),
        (Domain.ChatAuthor.Staff, "staff"),
        (Domain.ChatAuthor.System, "system"));

    public static readonly ValueConverter<ServiceOrderState, string> ServiceOrderState = For(
        (Domain.ServiceOrderState.Received, "received"),
        (Domain.ServiceOrderState.InProgress, "in_progress"),
        (Domain.ServiceOrderState.Delivered, "delivered"),
        (Domain.ServiceOrderState.Cancelled, "cancelled"),
        (Domain.ServiceOrderState.Reversed, "reversed"));

    public static readonly ValueConverter<ServiceOrderChannel, string> ServiceOrderChannel = For(
        (Domain.ServiceOrderChannel.Portal, "portal"),
        (Domain.ServiceOrderChannel.Phone, "phone"));

    public static readonly ValueConverter<CashShiftStatus, string> CashShiftStatus = For(
        (Domain.CashShiftStatus.Open, "open"),
        (Domain.CashShiftStatus.Closed, "closed"));

    public static readonly ValueConverter<CashFloatSource, string> CashFloatSource = For(
        (Domain.CashFloatSource.Personal, "personal"),
        (Domain.CashFloatSource.Hotel, "hotel"),
        (Domain.CashFloatSource.Manual, "manual"));

    public static readonly ValueConverter<CashCutType, string> CashCutType = For(
        (Domain.CashCutType.Partial, "partial"),
        (Domain.CashCutType.Final, "final"));


    public static readonly ValueConverter<Features.Dashboard.Models.DoorStyle, string> DoorStyle = For(
        (Features.Dashboard.Models.DoorStyle.Standard, "standard"),
        (Features.Dashboard.Models.DoorStyle.Premium, "premium"),
        (Features.Dashboard.Models.DoorStyle.Suite, "suite"));

    public static readonly ValueConverter<Goals.TeamArea, string> TeamArea = For(
        (Goals.TeamArea.Management, "management"),
        (Goals.TeamArea.Reception, "reception"),
        (Goals.TeamArea.Operations, "operations"));

    public static readonly ValueConverter<Goals.GoalOrigin, string> GoalOrigin = For(
        (Goals.GoalOrigin.Catalog, "catalog"),
        (Goals.GoalOrigin.Custom, "custom"));

    public static readonly ValueConverter<Goals.GoalRule, string> GoalRule = For(
        (Goals.GoalRule.Minimum, "minimum"),
        (Goals.GoalRule.Maximum, "maximum"));

    public static readonly ValueConverter<Goals.GoalPriority, string> GoalPriority = For(
        (Goals.GoalPriority.Normal, "normal"),
        (Goals.GoalPriority.High, "high"));

    public static readonly ValueConverter<ServiceOrderBilling, string> ServiceOrderBilling = For(
        (Domain.ServiceOrderBilling.Room, "room"),
        (Domain.ServiceOrderBilling.OnDelivery, "on_delivery"),
        (Domain.ServiceOrderBilling.Free, "free"));

    public static readonly ValueConverter<NotifyChannel, string> NotifyChannel = For(
        (Domain.NotifyChannel.Email, "email"),
        (Domain.NotifyChannel.WhatsApp, "whatsapp"),
        (Domain.NotifyChannel.InApp, "in_app"));

    public static readonly ValueConverter<NotifyStatus, string> NotifyStatus = For(
        (Domain.NotifyStatus.Pending, "pending"),
        (Domain.NotifyStatus.Sent, "sent"),
        (Domain.NotifyStatus.Failed, "failed"));

    public static readonly ValueConverter<EmailStatus, string> EmailStatus = For(
        (Domain.EmailStatus.Queued, "queued"),
        (Domain.EmailStatus.Sent, "sent"),
        (Domain.EmailStatus.Delivered, "delivered"),
        (Domain.EmailStatus.Bounced, "bounced"),
        (Domain.EmailStatus.Complained, "complained"),
        (Domain.EmailStatus.Failed, "failed"),
        (Domain.EmailStatus.Suppressed, "suppressed"));

    public static readonly ValueConverter<EmailDomainStatus, string> EmailDomainStatus = For(
        (Domain.EmailDomainStatus.Pending, "pending"),
        (Domain.EmailDomainStatus.Verified, "verified"),
        (Domain.EmailDomainStatus.Failed, "failed"));

    /// <summary>
    /// Convertidor de ida y vuelta a partir de los pares declarados.
    /// </summary>
    private static ValueConverter<T, string> For<T>(params (T Value, string Text)[] pairs)
        where T : struct, Enum
    {
        var toText = pairs.ToDictionary(p => p.Value, p => p.Text);
        var toValue = pairs.ToDictionary(p => p.Text, p => p.Value, StringComparer.Ordinal);

        return new ValueConverter<T, string>(
            value => toText[value],
            text => Parse(toValue, text));
    }

    /// <summary>
    /// Método aparte y no un ternario dentro del convertidor: un árbol de
    /// expresión no admite declarar una variable <c>out</c>.
    /// </summary>
    private static T Parse<T>(Dictionary<string, T> map, string text)
        where T : struct, Enum =>
        map.TryGetValue(text, out var parsed)
            ? parsed
            : throw new InvalidOperationException(
                $"'{text}' no es un valor conocido de {typeof(T).Name}. " +
                "Revisa el mapa canónico de enums (staydatabase.md, sección 9).");
}
