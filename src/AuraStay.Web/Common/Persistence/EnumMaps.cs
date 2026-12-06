using Goals = AuraStay.Web.Features.Hospitality.Reporting.Models;
using Menu = AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Common.Domain;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Mapa canónico enum ↔ cadena en base de datos. Sección 9 de
/// <c>staydatabase.md</c>.
/// </summary>
/// <remarks>
/// Los mapas son <b>explícitos</b> y no derivados del nombre del miembro: la
/// conversión automática de EF Core (<c>HasConversion&lt;string&gt;()</c>)
/// emite el nombre en PascalCase, y varias columnas no lo usan
/// (<c>WebDirect</c> → <c>web</c>, <c>DeepCleaning</c> → <c>deep_clean</c>,
/// <c>MercadoPago</c> → <c>mercadopago</c>). Una regla automática acertaría en
/// la mayoría y fallaría en silencio en esas tres, que es la peor combinación.
///
/// Cambiar una cadena de aquí es una <b>migración de datos</b>, no un
/// refactor: estas son las que están escritas en las filas y las que viajan a
/// las APIs públicas.
/// </remarks>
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
        (Domain.BookingSource.Manual, "manual"));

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
        (Domain.PaymentType.Refund, "refund"));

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
        (Domain.LogoVariant.Monochrome, "monochrome"),
        (Domain.LogoVariant.Cover, "cover"));

    public static readonly ValueConverter<SyncStatus, string> SyncStatus = For(
        (Domain.SyncStatus.Ok, "ok"),
        (Domain.SyncStatus.Error, "error"));

    public static readonly ValueConverter<PrivateEventType, string> PrivateEventType = For(
        (Domain.PrivateEventType.Wedding, "wedding"),
        (Domain.PrivateEventType.Honeymoon, "honeymoon"),
        (Domain.PrivateEventType.PrivateDinner, "private_dinner"),
        (Domain.PrivateEventType.Corporate, "corporate"));

    public static readonly ValueConverter<InquiryStatus, string> InquiryStatus = For(
        (Domain.InquiryStatus.New, "new"),
        (Domain.InquiryStatus.InReview, "in_review"),
        (Domain.InquiryStatus.Confirmed, "confirmed"),
        (Domain.InquiryStatus.Discarded, "discarded"));

    public static readonly ValueConverter<EventGuestKind, string> EventGuestKind = For(
        (Domain.EventGuestKind.Adult, "adult"),
        (Domain.EventGuestKind.Minor, "minor"));

    public static readonly ValueConverter<MealPeriod, string> MealPeriod = For(
        (Domain.MealPeriod.Breakfast, "breakfast"),
        (Domain.MealPeriod.Lunch, "lunch"),
        (Domain.MealPeriod.Dinner, "dinner"));

    public static readonly ValueConverter<TableStatus, string> TableStatus = For(
        (Domain.TableStatus.Pending, "pending"),
        (Domain.TableStatus.Confirmed, "confirmed"),
        (Domain.TableStatus.Seated, "seated"),
        (Domain.TableStatus.Cancelled, "cancelled"),
        (Domain.TableStatus.NoShow, "no_show"));

    public static readonly ValueConverter<Menu.DishCategory, string> DishCategory = For(
        (Menu.DishCategory.Breakfast, "breakfast"),
        (Menu.DishCategory.Starters, "starters"),
        (Menu.DishCategory.MainCourses, "main_courses"),
        (Menu.DishCategory.Grill, "grill"),
        (Menu.DishCategory.Desserts, "desserts"),
        (Menu.DishCategory.Drinks, "drinks"));

    public static readonly ValueConverter<Menu.DietTag, string> DietTag = For(
        (Menu.DietTag.GlutenFree, "gluten_free"),
        (Menu.DietTag.Vegan, "vegan"),
        (Menu.DietTag.Vegetarian, "vegetarian"),
        (Menu.DietTag.LactoseFree, "lactose_free"),
        (Menu.DietTag.ContainsNuts, "contains_nuts"),
        (Menu.DietTag.Shellfish, "shellfish"));

    // `sports` y no `sports_gear`: es la única de las cuatro cuyo nombre en
    // C# lleva dos palabras, y la columna no gana nada con el sufijo.
    public static readonly ValueConverter<LuggagePieceKind, string> LuggagePieceKind = For(
        (Domain.LuggagePieceKind.Suitcase, "suitcase"),
        (Domain.LuggagePieceKind.Bag, "bag"),
        (Domain.LuggagePieceKind.Box, "box"),
        (Domain.LuggagePieceKind.SportsGear, "sports"));

    public static readonly ValueConverter<StorageMoment, string> StorageMoment = For(
        (Domain.StorageMoment.PreCheckIn, "pre_check_in"),
        (Domain.StorageMoment.PostCheckOut, "post_check_out"),
        (Domain.StorageMoment.Temporary, "temporary"));

    public static readonly ValueConverter<LostItemCategory, string> LostItemCategory = For(
        (Domain.LostItemCategory.Electronics, "electronics"),
        (Domain.LostItemCategory.Documents, "documents"),
        (Domain.LostItemCategory.Clothing, "clothing"),
        (Domain.LostItemCategory.Jewelry, "jewelry"),
        (Domain.LostItemCategory.Other, "other"));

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

    // ops: insumos y almacén.

    public static readonly ValueConverter<StockCategory, string> StockCategory = For(
        (Domain.StockCategory.Food, "food"),
        (Domain.StockCategory.Cleaning, "cleaning"),
        (Domain.StockCategory.Linen, "linen"),
        (Domain.StockCategory.Maintenance, "maintenance"));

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

    // ops: chat de Atención al huésped.

    public static readonly ValueConverter<ChatAuthor, string> ChatAuthor = For(
        (Domain.ChatAuthor.Guest, "guest"),
        (Domain.ChatAuthor.Staff, "staff"),
        (Domain.ChatAuthor.System, "system"));

    // ops: pedidos de servicio a la unidad.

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

    public static readonly ValueConverter<CashCutType, string> CashCutType = For(
        (Domain.CashCutType.Partial, "partial"),
        (Domain.CashCutType.Final, "final"));

    // Metas del personal. Los enums viven en Reporting.Models porque son de esa
    // pantalla; las cadenas, como todas, se fijan aquí.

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

    public static readonly ValueConverter<ServiceCategory, string> ServiceCategory = For(
        (Domain.ServiceCategory.Food, "food"),
        (Domain.ServiceCategory.Spa, "spa"),
        (Domain.ServiceCategory.Assistance, "assistance"),
        (Domain.ServiceCategory.Maintenance, "maintenance"));

    public static readonly ValueConverter<NotifyChannel, string> NotifyChannel = For(
        (Domain.NotifyChannel.Email, "email"),
        (Domain.NotifyChannel.WhatsApp, "whatsapp"),
        (Domain.NotifyChannel.InApp, "in_app"));

    public static readonly ValueConverter<NotifyStatus, string> NotifyStatus = For(
        (Domain.NotifyStatus.Pending, "pending"),
        (Domain.NotifyStatus.Sent, "sent"),
        (Domain.NotifyStatus.Failed, "failed"));

    /// <summary>
    /// Convertidor de ida y vuelta a partir de los pares declarados.
    /// </summary>
    /// <remarks>
    /// Al leer, una cadena desconocida <b>lanza</b> en vez de caer al primer
    /// valor del enum. Un valor que la aplicación no reconoce es un dato
    /// corrupto o de una versión más nueva, y tratarlo como
    /// <c>pending</c> por descarte lo volvería invisible.
    /// </remarks>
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
