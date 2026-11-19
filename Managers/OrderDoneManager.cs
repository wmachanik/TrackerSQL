using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using TrackerSQL.Classes;
using TrackerSQL.Models;
using TrackerSQL.Repositories;

namespace TrackerSQL.Managers
{
    public class OrderDoneResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public CustomerUsageDisplay OriginalUsage { get; set; }
        public CustomerUsageDisplay UpdatedUsage { get; set; }
        public bool OfferQuaffeeLoversInvite { get; set; }
        public string QuaffeeLoversPrompt { get; set; }
    }

    public class OrderDoneManager
    {
        private readonly ContactsUsageRepository _contactsUsageRepository;
        private readonly TempOrdersLinesRepository _tempOrdersLinesRepository;
        private readonly TempOrdersHeaderRepository _tempOrdersHeaderRepository;
        private readonly OrdersRepository _ordersRepository;
        private readonly ContactsRepository _contactsRepository;
        private readonly ContactsItemUsageRepository _contactsItemUsageRepository;
        private readonly ContactUsageLinesRepository _contactUsageLinesRepository;
        private readonly RecurringOrdersRepository _recurringOrdersRepository;
        private readonly ItemsRepository _itemsRepository;
        private readonly ItemGroupsRepository _itemGroupsRepository;

        public OrderDoneManager()
        {
            _contactsUsageRepository = new ContactsUsageRepository();
            _tempOrdersLinesRepository = new TempOrdersLinesRepository();
            _tempOrdersHeaderRepository = new TempOrdersHeaderRepository();
            _ordersRepository = new OrdersRepository();
            _contactsRepository = new ContactsRepository();
            _contactsItemUsageRepository = new ContactsItemUsageRepository();
            _contactUsageLinesRepository = new ContactUsageLinesRepository();
            _recurringOrdersRepository = new RecurringOrdersRepository();
            _itemsRepository = new ItemsRepository();
            _itemGroupsRepository = new ItemGroupsRepository();
        }

        public static OrderDoneResult CompleteOrder(
            int customerId,
            DateTime deliveryDate,
            string stockText,
            string cupCountText,
            string statusKey,
            string trackingNumber = null,
            int? courierServiceId = null)
        {
            return new OrderDoneManager().CompleteOrderInternal(
                customerId, deliveryDate, stockText, cupCountText, statusKey, trackingNumber, courierServiceId);
        }

        public static bool RequiresTrackingNumber(int? deliveredByPersonId, string confirmValue)
        {
            bool dispatchContext = string.Equals(confirmValue, "dispatched", StringComparison.OrdinalIgnoreCase)
                || IsDispatchDeliveryPerson(deliveredByPersonId);
            if (!dispatchContext)
                return false;

            try
            {
                var settings = new WooCommerceSettingsManager().GetSettings();
                if (settings != null && !settings.TrackingNumberRequired)
                    return false;
            }
            catch
            {
                // default: require
            }
            return true;
        }

        public static bool IsDispatchDeliveryPerson(int? personId)
        {
            if (!personId.HasValue || personId.Value <= 0)
                return false;

            try
            {
                return new PersonsRepository().IsDispatchPerson(personId.Value);
            }
            catch
            {
                // Fallback when PeopleTbl / column unavailable
                return personId.Value == SystemConstants.DeliveryConstants.CourierDeliveryID
                    || personId.Value == SystemConstants.DeliveryConstants.ParcelDispatchID;
            }
        }

        /// <summary>
        /// Returns a user-facing warning when this tracking + courier pair already exists on another order.
        /// Null when the combination is unused (or inputs are empty).
        /// </summary>
        public static string GetDuplicateWaybillWarning(string trackingNumber, int? courierServiceId, int excludeOrderId = 0)
        {
            if (string.IsNullOrWhiteSpace(trackingNumber))
                return null;

            var existing = new OrderWaybillRepository().FindDuplicateWaybill(
                trackingNumber.Trim(),
                courierServiceId,
                excludeOrderId);
            if (existing == null)
                return null;

            string customerName = ResolveWaybillCustomerName(existing);
            string usedOn = existing.DispatchedAt > DateTime.MinValue
                ? existing.DispatchedAt.ToString("d MMM yyyy")
                : "an earlier date";

            return MessageProvider.Format(
                MessageKeys.Order.WaybillDuplicate,
                trackingNumber.Trim(),
                customerName,
                usedOn);
        }

        /// <summary>
        /// Null when the waybill fits the courier's usual formats (Lookups → Couriers) or the courier has none;
        /// otherwise an "are you sure?" message saying what that courier's waybills normally look like.
        /// </summary>
        public static string GetWaybillFormatWarning(string trackingNumber, int? courierServiceId)
        {
            if (string.IsNullOrWhiteSpace(trackingNumber) || !courierServiceId.HasValue)
                return null;
            CourierService courier = new CourierServicesRepository().GetByIdSafe(courierServiceId.Value);
            if (courier == null || courier.IsNone || WaybillFormat.Matches(trackingNumber, courier.WaybillFormats))
                return null;
            return "'" + trackingNumber.Trim() + "' doesn't look like a " + (courier.ServiceName ?? courier.ServiceCode)
                + " waybill (usually " + WaybillFormat.Describe(courier.WaybillFormats) + "). Check the number and the courier.";
        }

        /// <summary>Key for "the user confirmed this waybill for this courier", so a changed number is checked again.</summary>
        public static string WaybillConfirmKey(string trackingNumber, int? courierServiceId)
        {
            return (courierServiceId ?? 0) + "|" + WaybillFormat.Normalise(trackingNumber);
        }

        private static string ResolveWaybillCustomerName(OrderWaybill waybill)
        {
            if (waybill == null)
                return "another customer";

            try
            {
                if (waybill.ContactID.HasValue && waybill.ContactID.Value > 0)
                {
                    var contact = new ContactsRepository().GetById(waybill.ContactID.Value);
                    if (!string.IsNullOrWhiteSpace(contact?.CompanyName))
                        return contact.CompanyName.Trim();
                }

                if (waybill.OrderID > 0)
                {
                    var header = new OrdersRepository().GetOrderHeaderByOrderId(waybill.OrderID);
                    if (header != null && header.CustomerID > 0)
                    {
                        var contact = new ContactsRepository().GetById((int)header.CustomerID);
                        if (!string.IsNullOrWhiteSpace(contact?.CompanyName))
                            return contact.CompanyName.Trim();
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Orders,
                    "ResolveWaybillCustomerName failed: " + ex.Message);
            }

            return waybill.OrderID > 0
                ? "order " + waybill.OrderID
                : "another customer";
        }

        private OrderDoneResult CompleteOrderInternal(
            int customerId,
            DateTime deliveryDate,
            string stockText,
            string cupCountText,
            string statusKey,
            string trackingNumber,
            int? courierServiceId)
        {
            var result = new OrderDoneResult();
            if (!TempOrderSession.TryResolve(out int tempHeaderId, out int orderId))
            {
                result.Success = false;
                result.Message = MessageProvider.Get(MessageKeys.Order.NoTempOrder);
                return result;
            }

            var tempHeader = _tempOrdersHeaderRepository.GetById(tempHeaderId);
            if (tempHeader == null || tempHeader.ContactID != customerId)
            {
                result.Success = false;
                result.Message = MessageProvider.Get(MessageKeys.Order.NoTempOrder);
                return result;
            }

            if (!_tempOrdersHeaderRepository.HeaderBelongsToUser(
                    tempHeader, ContactChangeLogManager.CurrentUserName()))
            {
                result.Success = false;
                result.Message = MessageProvider.Get(MessageKeys.Order.TempOrderWrongUser);
                AppLogger.WriteLog(
                    SystemConstants.LogTypes.Orders,
                    "Order Done blocked: temp header " + tempHeaderId
                    + " belongs to '" + (tempHeader.CreatedBy ?? string.Empty)
                    + "', not the current user.");
                return result;
            }

            var trackerTools = new TrackerTools();
            trackerTools.SetTrackerSessionErrorString(string.Empty);

            var originalUsage = _contactsUsageRepository.GetByContactId(customerId);
            bool hasCoffee = _tempOrdersLinesRepository.HasCoffeeInTempOrder(tempHeaderId);

            if (!string.IsNullOrEmpty(trackerTools.GetTrackerSessionErrorString()))
            {
                result.Success = false;
                result.Message = trackerTools.GetTrackerSessionErrorString();
                return result;
            }

            if (!string.IsNullOrEmpty(stockText) && double.TryParse(stockText, out double stock) && stock > 50.0)
            {
                result.Success = false;
                result.Message = "The stock quantity appears very high. Please check that you have entered the correct value in kilograms.";
                return result;
            }

            double pStock = string.IsNullOrEmpty(stockText) ? 0.0 : Math.Round(Convert.ToDouble(stockText), SystemConstants.DatabaseConstants.NumDecimalPoints);
            var latestUsageData = GetLatestUsageData(customerId, SystemConstants.ServiceTypeConstants.Coffee);
            int existingLastCupCount = _contactsUsageRepository.GetByContactId(customerId)?.LastCupCount ?? 0;

            bool pIsActual = !string.IsNullOrEmpty(cupCountText);
            int pCupCount = 0;
            if (pIsActual)
            {
                pCupCount = Convert.ToInt32(cupCountText);
            }

            if (pCupCount < 1 || pCupCount < latestUsageData.LastCount)
            {
                int estimated = CalcEstCupCount(customerId, latestUsageData, hasCoffee, tempHeaderId, existingLastCupCount);
                if (estimated >= 1)
                {
                    pCupCount = estimated;
                    pIsActual = false;
                }
                else if (existingLastCupCount >= 1)
                {
                    // Do not wipe a known contact reading when estimate cannot be calculated.
                    pCupCount = existingLastCupCount;
                    pIsActual = false;
                }
            }

            bool skipPrediction = OrderIsGiftOrOnBehalf(orderId);
            int updatedCupCount = existingLastCupCount;
            if (!skipPrediction)
            {
                updatedCupCount = AddItemsToUsageTables(customerId, tempHeaderId, pIsActual, pCupCount, pStock, deliveryDate);

                if (!_contactsUsageRepository.UpdateLastCupCount(customerId, updatedCupCount))
                {
                    result.Success = false;
                    result.Message =
                        "Could not save the cup count for this contact (no usage/prediction record could be created). " +
                        "Try again, or enter a cup count and retry.";
                    AppLogger.WriteLog(
                        SystemConstants.LogTypes.Orders,
                        $"OrderDone: UpdateLastCupCount failed for ContactID={customerId}, cupCount={updatedCupCount}");
                    return result;
                }

                RecordSystemCupCountTotal(orderId, customerId, updatedCupCount);
                UpdatePredictions(customerId, updatedCupCount);
            }
            else
            {
                AppLogger.WriteLog(
                    SystemConstants.LogTypes.Orders,
                    $"OrderDone: skipped usage/prediction for ContactID={customerId} (gift or on-behalf address)");
            }

            if (orderId > 0)
                _ordersRepository.MarkDoneForOrderId(orderId);
            else
                _ordersRepository.MarkDoneForTempOrderHeader(tempHeaderId);
            if (!skipPrediction)
                _contactsRepository.ResetReminderCount(customerId, hasCoffee);

            string companyName = _contactsRepository.GetContactNameById(customerId) ?? string.Empty;
            string orderPart = orderId > 0 ? $"Order {orderId}" : $"TempOrder {tempHeaderId}";
            string contactPart = string.IsNullOrWhiteSpace(companyName)
                ? $"Contact={customerId}"
                : $"Contact={customerId} ({companyName})";
            string countNote = pIsActual
                ? $"cupCount={updatedCupCount} (actual)"
                : $"cupCount={updatedCupCount} (estimate)";
            string stockNote = pStock > 0 ? $"; stockKg={pStock}" : string.Empty;
            // AppLogger prefixes the authenticated user (e.g. [User: warren]).
            AppLogger.WriteLog(
                SystemConstants.LogTypes.Orders,
                $"{orderPart} | {contactPart} | Order marked done | delivery={deliveryDate:yyyy-MM-dd}; {countNote}{stockNote}");

            string sentStatus = null;
            bool emailSent = false;
            if (!string.IsNullOrEmpty(statusKey))
            {
                sentStatus = SendOrderStatusEmail(customerId, statusKey, orderId, trackingNumber, courierServiceId);
                emailSent = sentStatus == null;
            }

            string wooNoteStatus = ApplyDispatchTracking(
                orderId, customerId, trackingNumber, !string.IsNullOrEmpty(statusKey), emailSent, courierServiceId);
            string wooCompleteStatus = CompleteWooOrder(orderId, tempHeader.ToBeDeliveredByID, statusKey, trackingNumber);
            if (!string.IsNullOrWhiteSpace(wooCompleteStatus))
                wooNoteStatus = string.IsNullOrWhiteSpace(wooNoteStatus) ? wooCompleteStatus : wooNoteStatus + " " + wooCompleteStatus;

            var recurringNotes = SyncRecurringOrderLastDone(customerId, tempHeaderId, deliveryDate);
            TempOrderSession.CleanupCompletedOrder(orderId, tempHeaderId);

            // Order completion succeeded even if confirmation email failed
            result.Success = true;
            if (sentStatus == null)
                result.Message = "Order completed successfully.";
            else
                result.Message = "Order completed, but confirmation email failed: " + sentStatus;

            if (!string.IsNullOrWhiteSpace(wooNoteStatus))
                result.Message += " " + wooNoteStatus;

            if (recurringNotes != null && recurringNotes.Count > 0)
                result.Message += " " + string.Join(" ", recurringNotes);

            result.OriginalUsage = CustomerUsageDisplay.FromContactsUsage(originalUsage);
            result.UpdatedUsage = CustomerUsageDisplay.FromContactsUsage(_contactsUsageRepository.GetByContactId(customerId));

            try
            {
                var lovers = new QuaffeeLoversMembershipManager().TryAfterOrderDone(
                    customerId, ContactChangeLogManager.CurrentUserName());
                result.OfferQuaffeeLoversInvite = lovers.OfferInvite;
                result.QuaffeeLoversPrompt = lovers.Message;
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(
                    SystemConstants.LogTypes.Woo,
                    "Quaffee Lovers after Order Done failed for contact " + customerId + ": " + ex.Message);
            }

            return result;
        }

        private int AddItemsToUsageTables(int contactId, int tempHeaderId, bool pIsActual, int pCupCount, double pStock, DateTime pDeliveryDate)
        {
            List<TempOrderUsageLine> all = _tempOrdersLinesRepository.GetUsageLinesForContact(contactId, tempHeaderId);
            int index1 = 0;
            string str = pIsActual ? "actual count" : "estimate count";

            if (pStock > 0.0)
            {
                pCupCount -= Convert.ToInt32(Math.Round(pStock * 100.0, 0));
                str = $"{str}; Stock of: {pCupCount.ToString()}";
            }

            while (all.Count > index1)
            {
                var summaryLine = new ContactUsageLine
                {
                    ContactID = all[index1].ContactID,
                    UsageDate = pDeliveryDate,
                    ItemServiceTypeID = all[index1].ItemServiceTypeID,
                    Qty = 0.0,
                    CupCount = pCupCount,
                    Notes = str
                };

                int serviceTypeId = all[index1].ItemServiceTypeID;
                do
                {
                    summaryLine.Qty += all[index1].Qty * all[index1].UnitsPerQty;
                    _contactsItemUsageRepository.InsertUsageLine(new ContactsItemUsage
                    {
                        ContactID = all[index1].ContactID,
                        DeliveryDate = pDeliveryDate,
                        ItemProvidedID = all[index1].ItemID,
                        QtyProvided = all[index1].Qty,
                        ItemPackagingID = all[index1].ItemPackagingID,
                        Notes = str
                    });
                    ++index1;
                }
                while (all.Count > index1 && serviceTypeId == all[index1].ItemServiceTypeID);

                _contactUsageLinesRepository.InsertUsageLine(summaryLine);
            }

            return pCupCount;
        }

        public static string SendOrderStatusEmail(long customerId, string statusKey, int orderId = 0, string trackingNumber = null, int? courierServiceId = null)
        {
            if (statusKey == null)
            {
                return "? Status key is null.";
            }

            var customer = new ContactsRepository().GetById((int)customerId);
            if (customer == null)
            {
                return "? Contact not found.";
            }

            string recipient = !string.IsNullOrWhiteSpace(customer.EmailAddress) ? customer.EmailAddress : customer.AltEmailAddress;

            // ZZName / sundry: email lives in order notes as [#address#] (same as Order Detail confirm).
            if (customerId == SystemConstants.CustomerConstants.SundryCustomerID && orderId > 0)
            {
                var header = new OrdersRepository().GetOrderHeaderByOrderId(orderId);
                string fromNotes = new OrderManager().ExtractEmailFromNotes(header?.Notes);
                if (!string.IsNullOrWhiteSpace(fromNotes))
                    recipient = fromNotes.Trim();
            }

            if (string.IsNullOrWhiteSpace(recipient))
            {
                return "? No recipient email address found.";
            }

            var emailSettings = new EmailSettings();
            emailSettings.SetRecipient(recipient);

            var email = new EmailMailKitCls(emailSettings);
            email.AddSysCCFAddress();
            email.SetEmailSubject(MessageProvider.Get(MessageKeys.Order.StatusSubject));

            string contactName = !string.IsNullOrWhiteSpace(customer.ContactFirstName)
                ? customer.ContactFirstName
                : MessageProvider.Get(MessageKeys.Order.StatusDefaultContact);

            string statusMessage = MessageProvider.Get(statusKey);
            string body = MessageProvider.Format(MessageKeys.Order.StatusBody, contactName, statusMessage);
            email.AddToBody(body);
            AppendTrackingBody(email, trackingNumber, courierServiceId);
            string portalBlurb = ContactPortalManager.BuildEmailPortalBlurbHtml((int)customerId);
            if (!string.IsNullOrWhiteSpace(portalBlurb))
                email.AddToBody(portalBlurb);
            email.AddToBody(MessageProvider.Get(MessageKeys.Order.StatusFooter));
            email.AddToBody(MessageProvider.Get(MessageProvider.GetEmailSignature()));

            bool success = email.SendEmail();
            if (success)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Email, $"? Order done message sent to {recipient}");
            }
            else
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Email, $"? Failed to send email to {recipient}: {email.myResults.sResult}");
            }

            return success ? null : $"? Failed to send email to {recipient}: {email.myResults.sResult}";
        }

        /// <summary>
        /// Corrects a previously saved waybill and optionally emails the contact.
        /// Returns a status message; messages starting with '?' indicate failure.
        /// </summary>
        public static string UpdateWaybillAndNotify(
            int orderId,
            string newWaybillNumber,
            int? courierServiceId,
            bool notifyCustomer)
        {
            if (orderId <= 0)
                return "? Invalid order.";
            if (string.IsNullOrWhiteSpace(newWaybillNumber))
                return "? Enter a waybill / tracking number.";

            string track = newWaybillNumber.Trim();
            var waybillRepo = new OrderWaybillRepository();
            var existing = waybillRepo.GetByOrderId(orderId);
            if (existing == null || string.IsNullOrWhiteSpace(existing.WaybillNumber))
                return "? No waybill found for this order. Use Order Done to dispatch first.";

            string previous = existing.WaybillNumber.Trim();
            var ordersRepo = new OrdersRepository();
            var header = ordersRepo.GetOrderHeaderByOrderId(orderId);
            int customerId = existing.ContactID
                ?? (header != null ? (int)header.CustomerID : 0);

            CourierService courier = null;
            if (courierServiceId.HasValue && courierServiceId.Value > 0)
                courier = new CourierServicesRepository().GetByIdSafe(courierServiceId.Value);
            else if (existing.CourierServiceID.HasValue && existing.CourierServiceID.Value > 0)
                courier = new CourierServicesRepository().GetByIdSafe(existing.CourierServiceID.Value);

            string carrierName = courier != null && !courier.IsNone
                ? (courier.ServiceName ?? courier.ServiceCode)
                : existing.Carrier;

            var wooRepo = new WooOrderInfoRepository();
            var info = wooRepo.GetByTrackerOrderId(orderId);
            long? wooOrderId = info != null && info.WooOrderId > 0
                ? info.WooOrderId
                : existing.WooOrderId;

            bool wooNotePosted = false;
            string wooMessage = null;
            if (wooOrderId.HasValue)
            {
                if (info != null)
                {
                    info.TrackingNumber = track;
                    wooRepo.Upsert(info);
                }

                WooCommerceApiClient.ApiCredentials creds;
                string credError;
                if (!new WooCommerceSettingsManager().TryGetApiCredentials(out creds, out credError))
                {
                    wooMessage = "Woo note not sent (" + (credError ?? "no credentials") + ").";
                }
                else
                {
                    string note = BuildCorrectedTrackingNote(previous, track, courier);
                    string detail;
                    wooNotePosted = new WooCommerceApiClient().AddOrderNote(
                        creds, wooOrderId.Value, note, customerNote: true, out detail);
                    if (wooNotePosted)
                    {
                        AppLogger.WriteLog("woo",
                            "Waybill correction posted Woo customer note for Woo #"
                            + (info?.WooOrderNumber ?? wooOrderId.Value.ToString())
                            + " previous=" + previous + " new=" + track);
                    }
                    else
                    {
                        wooMessage = "Woo customer note failed: " + (detail ?? "unknown");
                        AppLogger.WriteLog("woo", "Waybill correction Woo note failed: " + (detail ?? "unknown"));
                    }
                }
            }

            existing.WaybillNumber = track;
            existing.Carrier = carrierName;
            existing.CourierServiceID = courier != null && !courier.IsNone
                ? courier.CourierServiceID
                : (int?)null;
            existing.WooOrderId = wooOrderId;
            if (wooNotePosted)
                existing.WooNotePosted = true;
            existing.CreatedBy = HttpContext.Current?.User?.Identity?.Name;
            waybillRepo.Upsert(existing);

            string emailResult = null;
            if (notifyCustomer)
            {
                if (customerId <= 0)
                    emailResult = "? Waybill saved, but no contact on the order to notify.";
                else
                    emailResult = SendWaybillUpdatedEmail(customerId, orderId, previous, track,
                        courier != null && !courier.IsNone ? courier.CourierServiceID : (int?)null);
            }

            if (customerId > 0 && courier != null && !courier.IsNone)
                new OrderDoneManager().SyncContactPreferredCourier(customerId, courier);

            bool emailFailed = !string.IsNullOrEmpty(emailResult) && emailResult.StartsWith("?", StringComparison.Ordinal);
            if (emailFailed)
                return emailResult;

            var parts = new List<string> { "Waybill updated to " + track + "." };
            if (notifyCustomer && emailResult == null)
                parts.Add("Customer notified.");
            if (!string.IsNullOrEmpty(wooMessage))
                parts.Add(wooMessage);
            else if (wooNotePosted)
                parts.Add("Woo customer note posted.");
            return string.Join(" ", parts);
        }

        public static string SendWaybillUpdatedEmail(
            long customerId,
            int orderId,
            string previousWaybill,
            string newWaybill,
            int? courierServiceId)
        {
            var customer = new ContactsRepository().GetById((int)customerId);
            if (customer == null)
                return "? Contact not found.";

            string recipient = !string.IsNullOrWhiteSpace(customer.EmailAddress)
                ? customer.EmailAddress
                : customer.AltEmailAddress;

            if (customerId == SystemConstants.CustomerConstants.SundryCustomerID && orderId > 0)
            {
                var header = new OrdersRepository().GetOrderHeaderByOrderId(orderId);
                string fromNotes = new OrderManager().ExtractEmailFromNotes(header?.Notes);
                if (!string.IsNullOrWhiteSpace(fromNotes))
                    recipient = fromNotes.Trim();
            }

            if (string.IsNullOrWhiteSpace(recipient))
                return "? No recipient email address found.";

            var emailSettings = new EmailSettings();
            emailSettings.SetRecipient(recipient);
            var email = new EmailMailKitCls(emailSettings);
            email.AddSysCCFAddress();
            email.SetEmailSubject(MessageProvider.Get(MessageKeys.Order.WaybillUpdatedSubject));

            string contactName = !string.IsNullOrWhiteSpace(customer.ContactFirstName)
                ? customer.ContactFirstName
                : MessageProvider.Get(MessageKeys.Order.StatusDefaultContact);

            email.AddToBody(MessageProvider.Format(
                MessageKeys.Order.WaybillUpdatedBody,
                contactName,
                previousWaybill ?? string.Empty,
                newWaybill ?? string.Empty));
            AppendTrackingBody(email, newWaybill, courierServiceId);
            string portalBlurb = ContactPortalManager.BuildEmailPortalBlurbHtml((int)customerId);
            if (!string.IsNullOrWhiteSpace(portalBlurb))
                email.AddToBody(portalBlurb);
            email.AddToBody(MessageProvider.Get(MessageKeys.Order.StatusFooter));
            email.AddToBody(MessageProvider.Get(MessageProvider.GetEmailSignature()));

            bool success = email.SendEmail();
            if (success)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Email,
                    "Waybill correction emailed to " + recipient + " order=" + orderId
                    + " previous=" + previousWaybill + " new=" + newWaybill);
                return null;
            }

            AppLogger.WriteLog(SystemConstants.LogTypes.Email,
                "Failed waybill correction email to " + recipient + ": " + email.myResults.sResult);
            return "? Failed to send email to " + recipient + ": " + email.myResults.sResult;
        }

        private static string BuildCorrectedTrackingNote(string previous, string track, CourierService courier)
        {
            string baseNote = "Corrected tracking / waybill number. Previous: " + previous + ". New: " + track + ".";
            if (courier != null && !courier.IsNone)
            {
                string trackUrl = courier.BuildTrackingUrl(track);
                if (!string.IsNullOrWhiteSpace(trackUrl))
                {
                    return baseNote + " Sent with " + (courier.ServiceName ?? courier.ServiceCode)
                        + ". Track here: " + trackUrl;
                }
                return baseNote + " Sent with " + (courier.ServiceName ?? courier.ServiceCode) + ".";
            }
            return baseNote;
        }

        private static void AppendTrackingBody(EmailMailKitCls email, string trackingNumber, int? courierServiceId)
        {
            if (email == null || string.IsNullOrWhiteSpace(trackingNumber))
                return;

            string track = trackingNumber.Trim();
            CourierService courier = null;
            if (courierServiceId.HasValue && courierServiceId.Value > 0)
                courier = new CourierServicesRepository().GetByIdSafe(courierServiceId.Value);

            if (courier != null && !courier.IsNone && !string.IsNullOrWhiteSpace(courier.TrackingUrl))
            {
                string trackUrl = courier.BuildTrackingUrl(track) ?? courier.TrackingUrl.Trim();
                string trackDisplay = track;
                if (courier.CanDeepLinkTracking(track))
                {
                    trackDisplay = "<a href=\"" + HttpUtility.HtmlAttributeEncode(trackUrl) + "\">"
                        + HttpUtility.HtmlEncode(track) + "</a>";
                }
                else
                {
                    trackDisplay = HttpUtility.HtmlEncode(track);
                }

                email.AddToBody(MessageProvider.Format(
                    MessageKeys.Order.StatusTrackingWithCourier,
                    HttpUtility.HtmlEncode(courier.ServiceName ?? courier.ServiceCode),
                    trackDisplay,
                    trackUrl));
            }
            else if (courier != null && !courier.IsNone)
            {
                email.AddToBody(MessageProvider.Format(MessageKeys.Order.StatusTrackingLine, HttpUtility.HtmlEncode(track)));
                email.AddToBody("Sent with " + HttpUtility.HtmlEncode(courier.ServiceName ?? courier.ServiceCode) + ".<br /><br />");
            }
            else
            {
                email.AddToBody(MessageProvider.Format(MessageKeys.Order.StatusTrackingLine, HttpUtility.HtmlEncode(track)));
            }
        }

        /// <summary>
        /// Sets the linked Woo order to Completed when the setting is on. Courier / dispatch orders
        /// (waybill, "dispatched" message or a dispatch delivery person) stay open. Null when nothing was done.
        /// </summary>
        private static string CompleteWooOrder(int orderId, int? deliveredByPersonId, string statusKey, string trackingNumber)
        {
            if (orderId <= 0)
                return null;
            if (!string.IsNullOrWhiteSpace(trackingNumber)
                || string.Equals(statusKey, MessageKeys.Order.StatusDispatched, StringComparison.Ordinal)
                || IsDispatchDeliveryPerson(deliveredByPersonId))
                return null;

            try
            {
                var wooRepo = new WooOrderInfoRepository();
                WooOrderInfo info = wooRepo.GetByTrackerOrderId(orderId);
                if (info == null || info.WooOrderId <= 0)
                    return null;
                string wooNumber = info.WooOrderNumber ?? info.WooOrderId.ToString();
                string current = (info.WooStatus ?? string.Empty).Trim().ToLowerInvariant();
                if (current == "completed" || current == "cancelled" || current == "refunded")
                    return null;

                var settingsManager = new WooCommerceSettingsManager();
                settingsManager.EnsureSchemaOnce();
                WooCommerceSettings settings = settingsManager.GetSettings();
                if (settings == null || !settings.CompleteWooOrderOnDone)
                    return null;

                if (!settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out string credError))
                {
                    AppLogger.WriteLog("woo", "Order Done: Woo #" + wooNumber + " not completed (" + (credError ?? "no credentials") + ")");
                    return "The Woo order was not marked Completed (" + (credError ?? "no credentials") + ").";
                }

                if (!new WooCommerceApiClient().SetOrderStatus(creds, info.WooOrderId, "completed", out string detail))
                {
                    AppLogger.WriteLog("woo", "Order Done: Woo #" + wooNumber + " could not be marked completed: " + (detail ?? "unknown"));
                    return "The Woo order could not be marked Completed: " + (detail ?? "unknown").TrimEnd('.') + ".";
                }

                info.WooStatus = "completed";
                wooRepo.Upsert(info);
                AppLogger.WriteLog("woo", "Order Done: Woo #" + wooNumber + " marked completed (Tracker order " + orderId + ")");
                return "Woo order #" + wooNumber + " marked Completed.";
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog("woo", "Order Done: Woo complete failed for Tracker order " + orderId + ": " + ex.Message);
                return "The Woo order could not be marked Completed: " + ex.Message;
            }
        }

        /// <summary>
        /// Saves the waybill on the Tracker order, emails already sent above,
        /// and posts a Woo customer note (does not complete the Woo order).
        /// </summary>
        private string ApplyDispatchTracking(
            int orderId,
            int customerId,
            string trackingNumber,
            bool emailAttempted,
            bool emailSent,
            int? courierServiceId)
        {
            if (orderId <= 0 || string.IsNullOrWhiteSpace(trackingNumber))
                return null;

            string track = trackingNumber.Trim();
            var header = _ordersRepository.GetOrderHeaderByOrderId(orderId);
            var settings = new WooCommerceSettingsManager().GetSettings();
            if (header != null && settings != null && settings.AppendTrackingToOrderNotes)
            {
                string notes = header.Notes ?? string.Empty;
                if (notes.IndexOf(track, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    if (notes.Length > 0)
                        notes = notes.TrimEnd() + " | ";
                    notes += "Tracking: " + track;
                    _ordersRepository.UpdateOrderNotes(orderId, notes);
                }
            }

            var courierRepo = new CourierServicesRepository();
            CourierService courier = null;
            if (courierServiceId.HasValue && courierServiceId.Value > 0)
                courier = courierRepo.GetByIdSafe(courierServiceId.Value);

            string carrierName = courier != null && !courier.IsNone
                ? (courier.ServiceName ?? courier.ServiceCode)
                : CarrierLabel(header?.ToBeDeliveredBy ?? 0);

            var wooRepo = new WooOrderInfoRepository();
            var info = wooRepo.GetByTrackerOrderId(orderId);
            long? wooOrderId = info != null && info.WooOrderId > 0 ? info.WooOrderId : (long?)null;

            bool wooNotePosted = false;
            string wooMessage = null;
            if (wooOrderId.HasValue)
            {
                info.TrackingNumber = track;
                wooRepo.Upsert(info);

                WooCommerceApiClient.ApiCredentials creds;
                string credError;
                if (!new WooCommerceSettingsManager().TryGetApiCredentials(out creds, out credError))
                {
                    wooMessage = "Woo tracking note not sent (" + (credError ?? "no credentials") + "). Woo order was not completed.";
                }
                else
                {
                    string note = BuildCustomerTrackingNote(track, courier);
                    string detail;
                    wooNotePosted = new WooCommerceApiClient().AddOrderNote(
                        creds, wooOrderId.Value, note, customerNote: true, out detail);
                    if (wooNotePosted)
                    {
                        AppLogger.WriteLog("woo",
                            "Order Done posted Woo customer note for Woo #" + (info.WooOrderNumber ?? wooOrderId.Value.ToString())
                            + " waybill=" + track + " (status not completed)");
                        wooMessage = "Waybill saved and sent to WooCommerce as a customer note. The Woo order was left open.";
                    }
                    else
                    {
                        AppLogger.WriteLog("woo", "Order Done Woo customer note failed: " + (detail ?? "unknown"));
                        wooMessage = "Waybill saved on the Tracker order, but the Woo customer note failed: "
                            + (detail ?? "unknown") + " Woo order was not completed.";
                    }
                }
            }

            var waybill = new OrderWaybill
            {
                OrderID = orderId,
                ContactID = customerId > 0 ? customerId : (int?)null,
                WaybillNumber = track,
                Carrier = carrierName,
                CourierServiceID = courier != null && !courier.IsNone ? courier.CourierServiceID : (int?)null,
                DispatchStatus = "Dispatched",
                DispatchedAt = TimeZoneUtils.Now(),
                WooOrderId = wooOrderId,
                WooNotePosted = wooNotePosted,
                CustomerEmailSent = emailAttempted && emailSent,
                CreatedBy = HttpContext.Current?.User?.Identity?.Name
            };
            new OrderWaybillRepository().Upsert(waybill);

            SyncContactPreferredCourier(customerId, courier);

            if (wooMessage != null)
                return wooMessage;
            return "Waybill " + track + " saved on the order.";
        }

        /// <summary>
        /// If dispatch used a real courier and it differs from the contact preference, update the contact
        /// so the next Order Done defaults to that courier.
        /// </summary>
        private void SyncContactPreferredCourier(int customerId, CourierService courier)
        {
            if (customerId <= 0 || courier == null || courier.IsNone || courier.CourierServiceID <= 0)
                return;

            try
            {
                var contact = _contactsRepository.GetById(customerId);
                if (contact == null)
                    return;

                if (contact.PreferredCourierServiceID.HasValue
                    && contact.PreferredCourierServiceID.Value == courier.CourierServiceID)
                    return;

                if (_contactsRepository.UpdatePreferredCourierServiceId(customerId, courier.CourierServiceID))
                {
                    AppLogger.WriteLog(SystemConstants.LogTypes.Customers,
                        "Contact " + customerId + " preferred courier set to "
                        + (courier.ServiceName ?? courier.ServiceCode)
                        + " (ID " + courier.CourierServiceID + ") from Order Done dispatch");
                }
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.System,
                    "SyncContactPreferredCourier failed: " + ex.Message);
            }
        }

        private static string BuildCustomerTrackingNote(string track, CourierService courier)
        {
            if (courier != null && !courier.IsNone)
            {
                string trackUrl = courier.BuildTrackingUrl(track);
                if (!string.IsNullOrWhiteSpace(trackUrl))
                {
                    return string.Format(
                        System.Globalization.CultureInfo.InvariantCulture,
                        "Your order has been dispatched with {0}. Waybill / tracking number: {1}. Track here: {2}. The order stays open until the parcel is received.",
                        courier.ServiceName ?? courier.ServiceCode,
                        track,
                        trackUrl);
                }

                return "Your order has been dispatched with " + (courier.ServiceName ?? courier.ServiceCode)
                    + ". Waybill / tracking number: " + track
                    + ". This number is also on your order in the shop. The order stays open until the parcel is received.";
            }

            return "Your order has been dispatched. Waybill / tracking number: " + track
                + ". This number is also on your order in the shop. The order stays open until the parcel is received.";
        }

        private static string CarrierLabel(int personId)
        {
            if (personId == SystemConstants.DeliveryConstants.ParcelDispatchID)
                return "Pargo";
            if (personId == SystemConstants.DeliveryConstants.CourierDeliveryID)
                return "Courier";
            return null;
        }

        private static bool IsCoffeeOrConsumableServiceType(int serviceType)
        {
            return serviceType == SystemConstants.ServiceTypeConstants.Coffee;
        }

        private bool IsCoffeeOrConsumable(int itemId)
        {
            return IsCoffeeOrConsumableServiceType(_itemsRepository.GetServiceTypeForItem(itemId));
        }

        private List<string> SyncRecurringOrderLastDone(int customerId, int tempHeaderId, DateTime deliveryDate)
        {
            var notes = new List<string>();
            var reoccurOrders = _recurringOrdersRepository.GetEnabledSummariesByContactId(customerId);
            var deliveredItems = _tempOrdersLinesRepository.GetUsageLinesForContact(customerId, tempHeaderId);

            AppLogger.WriteLog(SystemConstants.LogTypes.System,
                $"SyncRecurringOrderLastDone: Cust={customerId} RecurCnt={reoccurOrders.Count} DeliveredCnt={deliveredItems.Count}");

            var updatedOrderIds = new HashSet<int>();
            int updatedLineCount = 0;

            foreach (var reoccurOrder in reoccurOrders)
            {
                bool matched = false;
                foreach (var item in deliveredItems)
                {
                    if (!OrderMatchesReoccuringOrder(item, reoccurOrder))
                        continue;

                    matched = true;
                    bool wasEnabled = reoccurOrder.Enabled != false;
                    _recurringOrdersRepository.SetRecurringOrderItemDates(
                        deliveryDate,
                        reoccurOrder.RecurringOrderItemID,
                        orderDone: true);
                    updatedLineCount++;

                    AppLogger.WriteLog(SystemConstants.LogTypes.Orders,
                        $"Recurring updated (Cust={customerId}, RecItemID={reoccurOrder.RecurringOrderItemID}, RequiredItem={reoccurOrder.ItemRequiredID}) using delivered ItemID={item.ItemID}");

                    if (wasEnabled && !updatedOrderIds.Contains(reoccurOrder.RecurringOrderID))
                    {
                        updatedOrderIds.Add(reoccurOrder.RecurringOrderID);
                        // Re-read enabled flag after update (SetRecurringOrderItemDates may have disabled)
                        var refreshed = _recurringOrdersRepository.GetById(reoccurOrder.RecurringOrderID);
                        if (refreshed != null && refreshed.Enabled == false)
                        {
                            string name = string.IsNullOrWhiteSpace(reoccurOrder.CompanyName)
                                ? "contact"
                                : reoccurOrder.CompanyName.Trim();
                            notes.Add($"Recurring order for {name} ended (past until date) and was disabled.");
                        }
                    }

                    break;
                }

                if (!matched)
                {
                    AppLogger.WriteLog(SystemConstants.LogTypes.Orders,
                        $"SyncRecurringOrderLastDone: no delivered match for Cust={customerId} RecItemID={reoccurOrder.RecurringOrderItemID} RequiredItem={reoccurOrder.ItemRequiredID}");
                }
            }

            AppLogger.WriteLog(SystemConstants.LogTypes.Orders,
                $"SyncRecurringOrderLastDone: Cust={customerId} updated {updatedLineCount}/{reoccurOrders.Count} recurring lines");

            return notes;
        }

        private bool IsGroupItem(int itemTypeId)
        {
            return _itemsRepository.GetServiceTypeForItem(itemTypeId) == SystemConstants.ServiceTypeConstants.GroupItem;
        }

        private bool GroupContainsCoffeeOrConsumable(IEnumerable<int> groupItemIds)
        {
            foreach (var id in groupItemIds)
            {
                if (IsCoffeeOrConsumable(id))
                {
                    return true;
                }
            }

            return false;
        }

        private bool OrderMatchesReoccuringOrder(TempOrderUsageLine deliveredItem, RecurringOrderSummary reoccurOrder)
        {
            int itemRequiredId = reoccurOrder.ItemRequiredID ?? 0;

            if (IsGroupItem(itemRequiredId))
            {
                var groupItemIds = _itemGroupsRepository.GetItemIdsForGroup(itemRequiredId);

                if (groupItemIds.Contains(deliveredItem.ItemID))
                {
                    return true;
                }

                if (IsCoffeeOrConsumable(deliveredItem.ItemID) && GroupContainsCoffeeOrConsumable(groupItemIds))
                {
                    return true;
                }

                return false;
            }

            bool requiredIsCoffeeLike = IsCoffeeOrConsumable(itemRequiredId);
            bool deliveredIsCoffeeLike = IsCoffeeOrConsumable(deliveredItem.ItemID);

            if (requiredIsCoffeeLike && deliveredIsCoffeeLike)
            {
                return true;
            }

            return deliveredItem.ItemID == itemRequiredId;
        }

        private struct LineUsageData
        {
            public int LastCount;
            public double LastQty;
            public DateTime UsageDate;
        }

        private LineUsageData GetLatestUsageData(int contactId, int serviceTypeId)
        {
            var line = _contactUsageLinesRepository.GetLatestUsageLine(contactId, serviceTypeId);
            return new LineUsageData
            {
                LastCount = line?.CupCount ?? 0,
                LastQty = line?.Qty ?? 0,
                UsageDate = line?.UsageDate ?? DateTime.MinValue
            };
        }

        private int CalcEstCupCount(
            int contactId,
            LineUsageData usageData,
            bool hasCoffee,
            int tempHeaderId,
            int existingLastCupCount)
        {
            double dailyAverage = _contactsUsageRepository.GetByContactId(contactId)?.DailyConsumption
                ?? SystemConstants.BusinessConstants.TypicalAverageConsumption;
            if (dailyAverage <= 0)
                dailyAverage = SystemConstants.BusinessConstants.TypicalAverageConsumption;

            if (usageData.UsageDate > DateTime.MinValue)
            {
                int daysSince = (TimeZoneUtils.Now().Date - usageData.UsageDate.Date).Days;
                double estimate = !hasCoffee || usageData.LastQty == 0.0
                    ? usageData.LastCount + (daysSince * dailyAverage)
                    : usageData.LastCount + (usageData.LastQty * SystemConstants.BusinessConstants.TypicalCupsPerKg);

                return Convert.ToInt32(Math.Round(estimate));
            }

            // First usable estimate: previous contact reading + coffee on this order (kg × cups/kg).
            if (hasCoffee && tempHeaderId > 0 && contactId > 0)
            {
                double coffeeKg = GetCoffeeKgOnTempOrder(contactId, tempHeaderId);
                if (coffeeKg > 0)
                {
                    int baseCount = Math.Max(existingLastCupCount, usageData.LastCount);
                    return baseCount + Convert.ToInt32(Math.Round(coffeeKg * SystemConstants.BusinessConstants.TypicalCupsPerKg));
                }
            }

            return existingLastCupCount > 0 ? existingLastCupCount : 0;
        }

        private double GetCoffeeKgOnTempOrder(int contactId, int tempHeaderId)
        {
            try
            {
                List<TempOrderUsageLine> lines = _tempOrdersLinesRepository.GetUsageLinesForContact(contactId, tempHeaderId);
                if (lines == null || lines.Count == 0)
                    return 0;

                int coffeeType = SystemConstants.ServiceTypeConstants.Coffee;
                return lines
                    .Where(l => l.ItemServiceTypeID == coffeeType)
                    .Sum(l => l.Qty * l.UnitsPerQty);
            }
            catch
            {
                return 0;
            }
        }

        private bool OrderIsGiftOrOnBehalf(int orderId)
        {
            if (orderId <= 0 || !OrdersRepository.HasDeliverToAddressIdColumn())
                return false;

            try
            {
                OrderHeaderData header = _ordersRepository.GetOrderHeaderByOrderId(orderId);
                int? deliverToId = header?.DeliverToAddressID;
                if (!deliverToId.HasValue || deliverToId.Value <= 0)
                    return false;

                ContactDeliverToAddress addr = new ContactDeliverToAddressRepository().GetById(deliverToId.Value);
                return addr != null && AlternativeAddressKind.SkipsUsagePrediction(addr.AddressKind);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Orders,
                    "OrderDone: gift/on-behalf check failed: " + ex.Message);
                return false;
            }
        }

        private void UpdatePredictions(int contactId, int lastCupCount)
        {
            // LastCupCount is already written via UpdateLastCupCount in CompleteOrderInternal.
            // Recalculate NextCoffeeBy / service dates from latest usage (legacy UpdatePredictions).
            if (contactId <= 0 || lastCupCount <= 0)
                return;

            try
            {
                new PredictionManager().UpdatePredictions(contactId, lastCupCount);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Orders,
                    $"OrderDone: UpdatePredictions failed for ContactID={contactId}: {ex.Message}");
            }
        }

        /// <summary>
        /// Snapshot the live SUM(LastCupCount) into TotalCountTrackerTbl after each Order Done.
        /// Home page uses the live sum; this keeps the tracker history in sync.
        /// </summary>
        private void RecordSystemCupCountTotal(int orderId, int contactId, int contactCupCount)
        {
            try
            {
                long totalCups = _contactsUsageRepository.GetSumOfLastCupCounts();
                if (totalCups > int.MaxValue)
                    totalCups = int.MaxValue;

                string comments = orderId > 0
                    ? string.Format(
                        System.Globalization.CultureInfo.InvariantCulture,
                        "Order {0} done; Contact {1} cupCount={2}",
                        orderId, contactId, contactCupCount)
                    : string.Format(
                        System.Globalization.CultureInfo.InvariantCulture,
                        "Order done; Contact {0} cupCount={1}",
                        contactId, contactCupCount);

                new TotalCountTrackerRepository().Add((int)totalCups, comments);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Orders,
                    "OrderDone: TotalCountTracker update failed: " + ex.Message);
            }
        }
    }
}
