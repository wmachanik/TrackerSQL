using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using TrackerSQL.Classes;
using TrackerSQL.Models;
using TrackerSQL.Repositories;

namespace TrackerSQL.Managers
{
    /// <summary>
    /// Pulls Woo orders and creates/updates Tracker orders + WooOrderInfoTbl companion rows.
    /// </summary>
    public class WooCommerceOrderImportManager
    {
        private readonly WooCommerceSettingsManager _settingsManager = new WooCommerceSettingsManager();
        private readonly WooCommerceSettingsRepository _settingsRepo = new WooCommerceSettingsRepository();
        private readonly WooCommerceApiClient _api = new WooCommerceApiClient();
        private readonly WooCommerceAreaMappingManager _areaManager = new WooCommerceAreaMappingManager();
        private readonly WooOrderInfoRepository _wooOrderRepo = new WooOrderInfoRepository();
        private readonly WooItemMappingRepository _itemMapRepo = new WooItemMappingRepository();
        private readonly WooPaymentMethodMapRepository _paymentMapRepo = new WooPaymentMethodMapRepository();
        private readonly WooCatalogCacheRepository _catalogRepo = new WooCatalogCacheRepository();
        private readonly WooCategoryFilterRepository _categoryRepo = new WooCategoryFilterRepository();
        private readonly ContactsRepository _contactsRepo = new ContactsRepository();
        private readonly OrderManager _orderManager = new OrderManager();
        private readonly OrdersRepository _ordersRepo = new OrdersRepository();
        private readonly ItemsRepository _itemsRepo = new ItemsRepository();
        private readonly ItemPackagingsRepository _packRepo = new ItemPackagingsRepository();
        private readonly ContactsAccInfoRepository _accInfoRepo = new ContactsAccInfoRepository();
        private readonly AreasRepository _areasRepo = new AreasRepository();
        private readonly PersonsRepository _personsRepo = new PersonsRepository();
        private readonly WooCommerceMappingManager _mappingManager = new WooCommerceMappingManager();

        private string _contactCreateBlock;
        private HashSet<long> _gearCategoryIds;
        private List<WooCategoryFilter> _categoryFilters;
        private string _categoryFilterMode;
        private WooImportAddressConfig _addressConfig;
        private WooOrderImportPreviewContext _previewContext;
        private List<Item> _skuMatchItems;

        private const string NoteNoItemMap = "No item map";
        private const string NoteCategoryNotImported = "Category not imported";

        private WooImportAddressConfig AddressConfig =>
            _addressConfig ?? (_addressConfig = WooImportAddressHelper.FromSettings(_settingsManager.GetSettings()));

        private void ClearPreviewContext()
        {
            _previewContext = null;
            _gearCategoryIds = null;
            _categoryFilters = null;
            _categoryFilterMode = null;
        }

        private void EnsurePreviewContext()
        {
            if (_previewContext != null)
                return;

            var ctx = new WooOrderImportPreviewContext
            {
                GearCategoryIds = LoadGearCategoryIds(),
                PaymentMaps = _paymentMapRepo.GetAllOrdered(includeInactive: false) ?? new List<WooPaymentMethodMap>(),
                AttributeCache = _mappingManager.BuildAttributeResolveCache()
            };

            var maps = _itemMapRepo.GetAllWithItems() ?? new List<WooItemMapping>();
            foreach (var m in maps)
            {
                if (m == null || !m.IsActive || !m.WooProductId.HasValue || m.WooProductId.Value <= 0)
                    continue;
                string key = WooOrderImportPreviewContext.ItemMapKey(m.WooProductId.Value, m.WooVariationId);
                if (!ctx.ItemMapsByKey.ContainsKey(key))
                    ctx.ItemMapsByKey[key] = m;
            }

            ctx.CategoryFilters = _categoryRepo.GetAllOrdered() ?? new List<WooCategoryFilter>();
            ctx.CategoryFilterMode = _settingsManager.GetSettings()?.CategoryFilterMode ?? "All";

            _previewContext = ctx;
            _gearCategoryIds = ctx.GearCategoryIds;
            _categoryFilters = ctx.CategoryFilters;
            _categoryFilterMode = ctx.CategoryFilterMode;
        }

        private Item GetItemCached(int itemId)
        {
            if (itemId <= 0)
                return null;
            EnsurePreviewContext();
            Item item;
            if (_previewContext.ItemsById.TryGetValue(itemId, out item))
                return item;
            item = _itemsRepo.GetById(itemId);
            _previewContext.ItemsById[itemId] = item;
            return item;
        }

        public List<WooOrderImportPreviewRow> PullPreview(
            WooOrderImportMode mode,
            long specificOrderId,
            DateTime? rangeFrom,
            DateTime? rangeTo,
            out string error)
        {
            error = null;
            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out error))
                return new List<WooOrderImportPreviewRow>();

            List<WooOrderDto> orders = FetchOrders(creds, mode, specificOrderId, rangeFrom, rangeTo);
            ClearPreviewContext();
            EnsurePreviewContext();

            var previews = new List<WooOrderImportPreviewRow>();
            foreach (WooOrderDto o in orders)
            {
                if (o == null)
                    continue;
                try
                {
                    previews.Add(BuildPreview(o));
                }
                catch (Exception ex)
                {
                    AppLogger.WriteLog("woo",
                        string.Format(CultureInfo.InvariantCulture,
                            "BuildPreview failed for Woo #{0}: {1}",
                            o.Number ?? o.Id.ToString(CultureInfo.InvariantCulture),
                            ex.Message));
                    var failed = new WooOrderImportPreviewRow
                    {
                        WooOrderId = o.Id,
                        WooOrderNumber = o.Number ?? o.Id.ToString(CultureInfo.InvariantCulture),
                        WooStatus = o.Status,
                        OrderDate = o.DateCreated,
                        Selected = false,
                        CanImport = false
                    };
                    failed.Warnings.Add("Preview failed: " + ex.Message);
                    previews.Add(failed);
                }
            }

            previews = previews
                .OrderByDescending(r => r.OrderDate ?? DateTime.MinValue)
                .ToList();

            WooCommerceUserLog.Write(
                "Order import pull preview",
                string.Format(CultureInfo.InvariantCulture, "mode={0}, orders={1}", mode, previews.Count));

            return previews;
        }

        /// <summary>
        /// Timing probe / New Order check: how long to discover Woo orders newer than MAX imported Woo ID.
        /// Does not import — only counts.
        /// </summary>
        public WooNewOrdersCheckResult CheckNewOrdersSinceLastImport()
        {
            var result = new WooNewOrdersCheckResult();
            var total = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                var dbSw = System.Diagnostics.Stopwatch.StartNew();
                result.MaxImportedWooOrderId = _wooOrderRepo.GetMaxWooOrderId();
                dbSw.Stop();
                result.DbElapsedMs = dbSw.ElapsedMilliseconds;

                if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out string credError))
                {
                    result.Succeeded = false;
                    result.Detail = string.IsNullOrWhiteSpace(credError)
                        ? "Woo credentials not configured."
                        : credError;
                    return result;
                }

                var wooSw = System.Diagnostics.Stopwatch.StartNew();
                List<WooOrderDto> orders = result.MaxImportedWooOrderId <= 0
                    ? _api.GetOrdersSince(creds, DateTime.UtcNow.AddDays(-30))
                    : _api.GetOrdersAfterId(creds, result.MaxImportedWooOrderId);
                wooSw.Stop();
                result.WooElapsedMs = wooSw.ElapsedMilliseconds;

                result.NewOrderCount = orders != null ? orders.Count : 0;
                if (orders != null && orders.Count > 0)
                {
                    result.SampleNewWooOrderIds = orders
                        .Where(o => o != null && o.Id > 0)
                        .OrderBy(o => o.Id)
                        .Select(o => o.Id)
                        .Take(8)
                        .ToList();
                }

                result.Succeeded = true;
                if (result.MaxImportedWooOrderId <= 0)
                {
                    result.Detail = result.NewOrderCount == 0
                        ? "No prior imports — checked last 30 days; no Woo orders found."
                        : "No prior imports — checked last 30 days.";
                }
                else
                {
                    result.Detail = result.NewOrderCount == 0
                        ? "No Woo orders newer than ID " + result.MaxImportedWooOrderId + "."
                        : result.NewOrderCount + " Woo order(s) newer than ID " + result.MaxImportedWooOrderId + ".";
                }
            }
            catch (Exception ex)
            {
                result.Succeeded = false;
                result.Detail = "Woo check failed: " + ex.Message;
                AppLogger.WriteLog("woo", "CheckNewOrdersSinceLastImport: " + ex.Message);
            }
            finally
            {
                total.Stop();
                result.ElapsedMs = total.ElapsedMilliseconds;
            }

            return result;
        }

        /// <summary>
        /// Finder for WooLink from Woo Import: unlinked Tracker orders for the matched contact near the Woo order date.
        /// </summary>
        public List<WooOrderLinkCandidate> FindTrackerLinkCandidates(long wooOrderId, out string error)
        {
            error = null;
            var list = new List<WooOrderLinkCandidate>();
            if (wooOrderId <= 0)
            {
                error = "Invalid Woo order id.";
                return list;
            }

            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out error))
                return list;

            WooOrderDto order = _api.GetOrder(creds, wooOrderId);
            if (order == null)
            {
                error = "Woo order not found.";
                return list;
            }

            if (ResolveExistingImportLink(order) != null)
            {
                error = "That Woo order is already linked to a Tracker order.";
                return list;
            }

            EnsurePreviewContext();
            var preview = BuildPreview(order);
            if (!preview.MatchedContactId.HasValue || preview.MatchedContactId.Value <= 0)
            {
                error = "No matching Tracker contact for this Woo order (name/email). Add or match the contact first.";
                return list;
            }

            DateTime center = (order.DateCreated ?? TimeZoneUtils.Now()).Date;
            List<Order> candidates = _ordersRepo.FindUnlinkedOrdersNearDate(
                preview.MatchedContactId.Value, center, dayWindow: 2, maxRows: 20);

            foreach (Order o in candidates)
            {
                if (o == null || o.OrderID <= 0)
                    continue;
                list.Add(new WooOrderLinkCandidate
                {
                    TrackerOrderId = o.OrderID,
                    WooOrderId = order.Id,
                    WooOrderNumber = order.Number ?? order.Id.ToString(CultureInfo.InvariantCulture),
                    TrackerOrderDate = o.OrderDate,
                    TrackerRequiredByDate = o.RequiredByDate,
                    WooOrderDate = order.DateCreated,
                    ContactName = preview.ContactDisplayName,
                    Label = FormatTrackerLinkLabel(o)
                });
            }

            if (list.Count == 0)
                error = "No unlinked Tracker orders for this contact within ±2 days of the Woo order date.";

            return list;
        }

        /// <summary>
        /// Finder for WooLink from Order Detail: unlinked Woo orders matching this Tracker order's contact near its dates.
        /// </summary>
        public List<WooOrderLinkCandidate> FindWooLinkCandidates(int trackerOrderId, out string error)
        {
            error = null;
            var list = new List<WooOrderLinkCandidate>();
            if (trackerOrderId <= 0)
            {
                error = "Save the order first.";
                return list;
            }

            if (_wooOrderRepo.GetByTrackerOrderId(trackerOrderId) != null)
            {
                error = "This Tracker order is already linked to Woo.";
                return list;
            }

            Order tracker = _ordersRepo.GetById(trackerOrderId);
            if (tracker == null)
            {
                error = "Tracker order not found.";
                return list;
            }

            int contactId = tracker.ContactID ?? 0;
            if (contactId <= 0)
            {
                error = "Order has no contact — cannot match Woo orders.";
                return list;
            }

            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out error))
                return list;

            DateTime center = (tracker.OrderDate ?? tracker.RequiredByDate ?? TimeZoneUtils.Now()).Date;
            DateTime fromUtc = TimeZoneUtils.ConvertToUtc(center.AddDays(-2));
            DateTime toUtc = TimeZoneUtils.ConvertToUtc(center.AddDays(3));

            List<WooOrderDto> wooOrders;
            try
            {
                wooOrders = _api.GetOrdersInRange(creds, fromUtc, toUtc);
            }
            catch (Exception ex)
            {
                error = "Woo API error: " + ex.Message;
                return list;
            }

            EnsurePreviewContext();
            Contact contact = _contactsRepo.GetById(contactId);
            string contactName = contact != null
                ? (contact.CompanyName ?? ("Contact #" + contactId))
                : ("Contact #" + contactId);

            foreach (WooOrderDto woo in wooOrders ?? new List<WooOrderDto>())
            {
                if (woo == null || woo.Id <= 0)
                    continue;
                if (ResolveExistingImportLink(woo) != null)
                    continue;

                var preview = BuildPreview(woo);
                if (!preview.MatchedContactId.HasValue || preview.MatchedContactId.Value != contactId)
                    continue;

                list.Add(new WooOrderLinkCandidate
                {
                    TrackerOrderId = trackerOrderId,
                    WooOrderId = woo.Id,
                    WooOrderNumber = woo.Number ?? woo.Id.ToString(CultureInfo.InvariantCulture),
                    TrackerOrderDate = tracker.OrderDate,
                    TrackerRequiredByDate = tracker.RequiredByDate,
                    WooOrderDate = woo.DateCreated,
                    ContactName = contactName,
                    Label = FormatWooLinkLabel(woo)
                });
            }

            if (list.Count == 0)
                error = "No unlinked Woo orders for this contact within ±2 days of the order date.";

            return list;
        }

        public bool LinkWooToTrackerOrder(long wooOrderId, int trackerOrderId, string updatedBy, out string error)
        {
            error = null;
            if (wooOrderId <= 0 || trackerOrderId <= 0)
            {
                error = "Invalid order ids.";
                return false;
            }

            if (_wooOrderRepo.GetLiveByWooOrderId(wooOrderId) != null)
            {
                error = "That Woo order is already linked.";
                return false;
            }
            if (_wooOrderRepo.GetByTrackerOrderId(trackerOrderId) != null)
            {
                error = "That Tracker order is already linked to Woo.";
                return false;
            }

            if (!_ordersRepo.OrderExists(trackerOrderId))
            {
                error = "Tracker order not found.";
                return false;
            }

            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out error))
                return false;

            WooOrderDto order = _api.GetOrder(creds, wooOrderId);
            if (order == null)
            {
                error = "Woo order not found.";
                return false;
            }

            string wooNumber = (order.Number ?? order.Id.ToString(CultureInfo.InvariantCulture)).Trim();
            _wooOrderRepo.Upsert(new WooOrderInfo
            {
                OrderID = trackerOrderId,
                WooOrderId = order.Id,
                WooOrderNumber = wooNumber,
                WooStatus = order.Status,
                PaymentMethod = order.PaymentMethodTitle ?? order.PaymentMethod,
                PaymentStatus = order.Status,
                PaymentPaid = order.DatePaid.HasValue,
                LastSyncedUtc = DateTime.UtcNow,
                RawSnapshotJson = order.RawJson,
                ImportConflicts = null
            });

            _ordersRepo.UpdatePurchaseOrderIfEmpty(trackerOrderId, wooNumber);

            AppLogger.WriteLog("woo",
                string.Format(CultureInfo.InvariantCulture,
                    "WooLink: Woo #{0} → Tracker order #{1}", wooNumber, trackerOrderId),
                updatedBy);
            WooCommerceUserLog.Write(
                "WooLink",
                string.Format(CultureInfo.InvariantCulture, "Woo #{0} linked to Tracker #{1}", wooNumber, trackerOrderId),
                updatedBy);

            return true;
        }

        private static string FormatTrackerLinkLabel(Order o)
        {
            if (o == null)
                return string.Empty;
            string dates = string.Empty;
            if (o.OrderDate.HasValue)
                dates += " ordered " + o.OrderDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (o.RequiredByDate.HasValue)
                dates += " delivery " + o.RequiredByDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string po = string.IsNullOrWhiteSpace(o.PurchaseOrder) ? string.Empty : " PO " + o.PurchaseOrder.Trim();
            return "Tracker #" + o.OrderID + dates + po;
        }

        private static string FormatWooLinkLabel(WooOrderDto woo)
        {
            if (woo == null)
                return string.Empty;
            string num = woo.Number ?? woo.Id.ToString(CultureInfo.InvariantCulture);
            string date = woo.DateCreated.HasValue
                ? woo.DateCreated.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : "?";
            string status = string.IsNullOrWhiteSpace(woo.Status) ? string.Empty : " · " + woo.Status;
            return "Woo #" + num + " (" + date + status + ")";
        }

        /// <summary>Re-fetch listed Woo orders and rebuild preview (explicit refresh from Woo).</summary>
        public List<WooOrderImportPreviewRow> RefreshPreviewFromWoo(IList<long> wooOrderIds, out string error)
        {
            error = null;
            var result = new List<WooOrderImportPreviewRow>();
            if (wooOrderIds == null || wooOrderIds.Count == 0)
                return result;

            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out error))
                return result;

            ClearPreviewContext();
            EnsurePreviewContext();
            foreach (long id in wooOrderIds.Distinct())
            {
                if (id <= 0)
                    continue;
                try
                {
                    WooOrderDto order = _api.GetOrder(creds, id);
                    if (order == null)
                        continue;
                    var row = BuildPreview(order);
                    if (row != null)
                        result.Add(row);
                }
                catch (Exception ex)
                {
                    AppLogger.WriteLog("woo", "Refresh preview Woo #" + id + ": " + ex.Message);
                }
            }

            return result
                .OrderByDescending(r => r.OrderDate ?? DateTime.MinValue)
                .ToList();
        }

        public WooOrderImportPreviewRow GetPreviewForOrder(long wooOrderId, out string error)
        {
            error = null;
            if (wooOrderId <= 0)
            {
                error = "Invalid Woo order.";
                return null;
            }

            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out error))
                return null;

            ClearPreviewContext();
            EnsurePreviewContext();
            WooOrderDto order = _api.GetOrder(creds, wooOrderId);
            if (order == null)
            {
                error = "Woo order not found.";
                return null;
            }

            return BuildPreview(order);
        }

        public WooOrderImportBatchResult ImportOne(long wooOrderId, bool updateExisting, string updatedBy)
        {
            if (wooOrderId <= 0)
            {
                return new WooOrderImportBatchResult
                {
                    Failed = 1,
                    Messages = { "Invalid Woo order." }
                };
            }

            return ImportSelected(
                new List<WooOrderImportPreviewRow>
                {
                    new WooOrderImportPreviewRow { WooOrderId = wooOrderId, Selected = true }
                },
                updateExisting,
                updatedBy);
        }

        /// <summary>Create a Tracker contact from Woo shipping/billing, then caller opens Contact Details.</summary>
        public int CreateContactFromWooOrder(long wooOrderId, string updatedBy, bool confirmDuplicate, out string error)
        {
            error = null;
            WooOrderDto order;
            WooOrderImportPreviewRow preview;
            Contact contact = PrepareNewWooContact(wooOrderId, out order, out preview, out error);
            if (contact == null)
                return 0;

            if (!confirmDuplicate)
            {
                ContactDuplicateSet duplicates = DuplicatesFor(contact);
                if (duplicates.Any)
                {
                    error = MessageProvider.Get(MessageKeys.ContactDuplicate.YesRequired);
                    return 0;
                }
            }

            int newId = _contactsRepo.Insert(contact);
            if (newId <= 0)
            {
                error = "Could not save contact.";
                return 0;
            }

            contact.ContactID = newId;
            WooContactBootstrap.EnsureAccInfo(_accInfoRepo, contact, order, newId);
            SendTrackingWelcomeIfNeeded(contact);
            TryEnsureContactGps(newId, updatedBy);

            WooCommerceUserLog.Write(
                string.Format(CultureInfo.InvariantCulture, "Created contact from Woo #{0}", preview.WooOrderNumber),
                FormatContactLogName(contact),
                updatedBy);

            return newId;
        }

        /// <summary>Matches for a Woo contact that has not been saved yet. Empty when the order cannot create a contact.</summary>
        public ContactDuplicateSet FindNewContactDuplicates(long wooOrderId, out string error)
        {
            Contact contact = PrepareNewWooContact(wooOrderId, out _, out _, out error);
            if (contact == null)
                return new ContactDuplicateSet();
            return DuplicatesFor(contact);
        }

        /// <summary>Fill blank fields on an existing contact from the Woo order. Does not create a contact.</summary>
        public bool MergeWooIntoExisting(long wooOrderId, int targetId, string updatedBy, out string error)
        {
            error = null;
            if (targetId <= 0)
            {
                error = "No existing contact selected to merge into.";
                return false;
            }

            Contact incoming = PrepareNewWooContact(wooOrderId, out _, out _, out error);
            if (incoming == null)
                return false;

            Contact existing = _contactsRepo.GetById(targetId);
            if (existing == null)
            {
                error = "Existing contact not found for merge.";
                return false;
            }

            Contact before = _contactsRepo.GetById(targetId);
            FillBlankContactFields(existing, incoming);
            if (!_contactsRepo.Update(existing))
            {
                error = "Merge failed — could not update the existing contact.";
                return false;
            }

            ContactChangeLogManager.LogDiff(
                targetId,
                before,
                existing,
                ContactChangeLogManager.SourceWooImport,
                "Merged Woo contact fields into existing contact",
                updatedBy);
            return true;
        }

        private Contact PrepareNewWooContact(long wooOrderId, out WooOrderDto order, out WooOrderImportPreviewRow preview, out string error)
        {
            order = null;
            preview = null;
            error = null;
            if (wooOrderId <= 0)
            {
                error = "Invalid Woo order.";
                return null;
            }

            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out error))
                return null;

            EnsurePreviewContext();
            order = _api.GetOrder(creds, wooOrderId);
            if (order == null)
            {
                error = "Woo order not found.";
                return null;
            }

            preview = BuildPreview(order);
            if (preview.UseZzName)
            {
                error = "Gear-only (ZZName) orders do not create contacts.";
                return null;
            }

            if (preview.MatchedContactId.HasValue && preview.MatchedContactId.Value > 0)
            {
                error = "Contact already exists — use Update contact if shipping details changed.";
                return null;
            }

            WooAddressDto ship = order.Shipping ?? new WooAddressDto();
            return BuildContactFromWoo(order, preview, ship);
        }

        private static ContactDuplicateSet DuplicatesFor(Contact contact)
        {
            if (contact == null)
                return new ContactDuplicateSet();
            string cell = string.IsNullOrWhiteSpace(contact.CellNumber) ? contact.PhoneNumber : contact.CellNumber;
            return new ContactDuplicateChecker().Find(
                contact.CompanyName, contact.EmailAddress, contact.AltEmailAddress, cell, null);
        }

        private static void FillBlankContactFields(Contact target, Contact source)
        {
            if (target == null || source == null)
                return;
            if (string.IsNullOrWhiteSpace(target.ContactFirstName)) target.ContactFirstName = source.ContactFirstName;
            if (string.IsNullOrWhiteSpace(target.ContactLastName)) target.ContactLastName = source.ContactLastName;
            if (string.IsNullOrWhiteSpace(target.BillingAddress)) target.BillingAddress = source.BillingAddress;
            if (string.IsNullOrWhiteSpace(target.PostalCode)) target.PostalCode = source.PostalCode;
            if (string.IsNullOrWhiteSpace(target.StateOrProvince)) target.StateOrProvince = source.StateOrProvince;
            if (string.IsNullOrWhiteSpace(target.CountryOrRegion)) target.CountryOrRegion = source.CountryOrRegion;
            if (!target.AreaID.HasValue || target.AreaID.Value <= 0) target.AreaID = source.AreaID;
            if (string.IsNullOrWhiteSpace(target.PhoneNumber)) target.PhoneNumber = source.PhoneNumber;
            if (string.IsNullOrWhiteSpace(target.CellNumber)) target.CellNumber = source.CellNumber;
            if (string.IsNullOrWhiteSpace(target.EmailAddress)) target.EmailAddress = source.EmailAddress;
            if (string.IsNullOrWhiteSpace(target.Notes)) target.Notes = source.Notes;
        }

        /// <summary>Build the Update-contact checklist offer for a Woo order.</summary>
        public WooContactUpdateOffer GetContactUpdateOffer(long wooOrderId, out string error)
        {
            error = null;
            var offer = new WooContactUpdateOffer { WooOrderId = wooOrderId };
            if (wooOrderId <= 0)
            {
                error = "Invalid Woo order.";
                return offer;
            }

            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out error))
                return offer;

            EnsurePreviewContext();
            WooOrderDto order = _api.GetOrder(creds, wooOrderId);
            if (order == null)
            {
                error = "Woo order not found.";
                return offer;
            }

            var preview = BuildPreview(order);
            offer.WooOrderNumber = preview.WooOrderNumber;
            if (preview.UseZzName)
            {
                error = "Gear-only (ZZName) orders do not update contacts.";
                return offer;
            }

            if (!preview.MatchedContactId.HasValue || preview.MatchedContactId.Value <= 0)
            {
                error = "No matched contact — use Add contact first.";
                return offer;
            }

            Contact contact = _contactsRepo.GetById(preview.MatchedContactId.Value);
            if (contact == null)
            {
                error = "Contact not found.";
                return offer;
            }

            WooAddressDto ship = order.Shipping ?? new WooAddressDto();
            WooImportAddressConfig config = AddressConfig;
            var areaForDiff = _areaManager.ResolveArea(ship.Postcode, ship.Suburb, ship.State);
            string companyMode = ResolveCompanyNameMode(null);

            offer.DefaultCompanyNameMode = companyMode;
            string wooCompany = FirstNonEmpty(ship.Company, order.Billing?.Company);
            offer.WooCompanyName = wooCompany;
            offer.ContactCompanyName = contact.CompanyName;
            offer.ShowCompanyChoice = !string.IsNullOrWhiteSpace(wooCompany)
                && !NormEquals(contact.CompanyName, wooCompany);

            string areaName = GetContactAreaName(contact);
            string wooAreaName = areaForDiff?.AreaID != null
                ? _areasRepo.GetAreaName(areaForDiff.AreaID.Value)
                : null;
            string careOf = ResolveCareOfCompany(contact, order, ship, companyMode);
            bool addressMatches = WooImportAddressHelper.BillingAddressesMatch(
                contact.BillingAddress, ship, config, areaName, wooAreaName, careOf);
            bool postcodeDiff = false;
            string wooPostcode = NormalizePostcode(ship.Postcode);
            string oldPost = (contact.PostalCode ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(oldPost) && !string.IsNullOrWhiteSpace(wooPostcode))
                postcodeDiff = true;
            else if (!string.IsNullOrWhiteSpace(oldPost) && !string.IsNullOrWhiteSpace(wooPostcode)
                && !NormEquals(oldPost, wooPostcode))
                postcodeDiff = true;
            bool areaFill = (!contact.AreaID.HasValue || contact.AreaID.Value <= 0)
                && areaForDiff?.AreaID != null && areaForDiff.AreaID.Value > 0;
            bool addressMoved = !addressMatches || postcodeDiff;
            bool areaMoved = ShouldAdoptWooArea(contact, areaForDiff?.AreaID, addressMoved);
            bool careOfOnly = !string.IsNullOrWhiteSpace(wooCompany)
                && !IsUpdateCompanyNameMode(companyMode)
                && !NormEquals(contact.CompanyName, wooCompany)
                && !BillingAlreadyHasCareOf(contact.BillingAddress, wooCompany);

            offer.OfferAddress = !addressMatches || postcodeDiff || areaFill || areaMoved || careOfOnly;
            if (offer.OfferAddress)
            {
                offer.AddressFrom = TruncateNoteValue(contact.BillingAddress, 60);
                offer.AddressTo = TruncateNoteValue(
                    WooImportAddressHelper.FormatBillingAddress(ship, config, wooAreaName ?? areaName, careOf),
                    60);
            }

            string wooPhoneRaw = FirstNonEmpty(ship.Phone, order.Billing?.Phone);
            bool matchesTel = WooImportAddressHelper.PhonesMatch(contact.PhoneNumber, wooPhoneRaw, config);
            bool matchesCell = WooImportAddressHelper.PhonesMatch(contact.CellNumber, wooPhoneRaw, config);
            if (!string.IsNullOrWhiteSpace(wooPhoneRaw) && !matchesTel && matchesCell)
            {
                offer.OfferPhone = false;
                offer.PhoneSkipReason = "Woo phone matches contact mobile (Cell) — Tel left unchanged.";
            }
            else if (!string.IsNullOrWhiteSpace(wooPhoneRaw) && !matchesTel)
            {
                offer.OfferPhone = true;
                offer.PhoneFrom = TruncateNoteValue(contact.PhoneNumber, 24);
                offer.PhoneTo = TruncateNoteValue(WooImportAddressHelper.FormatPhone(wooPhoneRaw, config), 24);
            }

            string wooEmail = FirstNonEmpty(ship.Email, order.Billing?.Email);
            if (!string.IsNullOrWhiteSpace(wooEmail)
                && !NormEquals(contact.EmailAddress, wooEmail)
                && !NormEquals(contact.AltEmailAddress, wooEmail))
            {
                offer.OfferAltEmail = true;
                offer.AltEmailFrom = TruncateNoteValue(contact.AltEmailAddress, 40);
                offer.AltEmailTo = TruncateNoteValue(wooEmail, 40);
            }

            var nameParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(ship.FirstName) && !NormEquals(contact.ContactFirstName, ship.FirstName))
                nameParts.Add("first → " + TruncateNoteValue(ship.FirstName, 24));
            if (!string.IsNullOrWhiteSpace(ship.LastName) && !NormEquals(contact.ContactLastName, ship.LastName))
                nameParts.Add("last → " + TruncateNoteValue(ship.LastName, 24));
            if (nameParts.Count > 0)
            {
                offer.OfferPersonNames = true;
                offer.PersonNamesSummary = string.Join("; ", nameParts);
            }

            if (!offer.HasAnyOffer)
                error = "Nothing to update — address, phone, email, and company already match.";

            return offer;
        }

        /// <summary>Update matched contact using the Update-contact checklist selections.</summary>
        public int UpdateContactFromWooOrder(long wooOrderId, WooContactUpdateOptions options, string updatedBy, out string error)
        {
            error = null;
            options = options ?? new WooContactUpdateOptions();

            if (wooOrderId <= 0)
            {
                error = "Invalid Woo order.";
                return 0;
            }

            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out error))
                return 0;

            EnsurePreviewContext();
            WooOrderDto order = _api.GetOrder(creds, wooOrderId);
            if (order == null)
            {
                error = "Woo order not found.";
                return 0;
            }

            var preview = BuildPreview(order);
            if (preview.UseZzName)
            {
                error = "Gear-only (ZZName) orders do not update contacts.";
                return 0;
            }

            if (!preview.MatchedContactId.HasValue || preview.MatchedContactId.Value <= 0)
            {
                error = "No matched contact — use Add contact first.";
                return 0;
            }

            Contact contact = _contactsRepo.GetById(preview.MatchedContactId.Value);
            if (contact == null)
            {
                error = "Contact not found.";
                return 0;
            }

            if (!options.UpdateCompany && !options.UpdateAddress && !options.UpdatePhone
                && !options.UpdateAltEmail && !options.UpdatePersonNames)
            {
                error = "Select at least one item to update.";
                return 0;
            }

            WooAddressDto ship = order.Shipping ?? new WooAddressDto();
            string companyMode = ResolveCompanyNameMode(options.CompanyNameMode);
            var changeParts = new List<string>();
            Contact before = _contactsRepo.GetById(contact.ContactID);

            ApplyContactUpdateSelections(contact, order, ship, options, companyMode, changeParts);

            if (changeParts.Count == 0)
            {
                error = "No changes applied under the selected options.";
                return preview.MatchedContactId.Value;
            }

            if (!_contactsRepo.Update(contact))
            {
                error = "Could not update contact.";
                return 0;
            }

            if (options.UpdateAddress)
            {
                WooContactBootstrap.UpdateAccInfoAddresses(_accInfoRepo, contact, order, contact.ContactID);
                TryEnsureContactGps(contact.ContactID, updatedBy);
            }

            string changeDetail = string.Join("; ", changeParts);
            string noteMsg = string.Format(CultureInfo.InvariantCulture,
                "Updated from Woo #{0}.",
                preview.WooOrderNumber);
            _contactsRepo.AppendSystemNote(contact.ContactID, noteMsg,
                source: ContactChangeLogManager.SourceWooUpdate,
                changedBy: updatedBy,
                writeChangeLog: false);
            ContactChangeLogManager.LogDiff(
                contact.ContactID,
                before,
                contact,
                ContactChangeLogManager.SourceWooUpdate,
                noteMsg,
                updatedBy);

            WooCommerceUserLog.Write(
                string.Format(CultureInfo.InvariantCulture, "Updated contact from Woo #{0}", preview.WooOrderNumber),
                FormatContactLogName(contact) + " — " + changeDetail + " [companyMode=" + companyMode + "]",
                updatedBy);

            return contact.ContactID;
        }

        private void ApplyContactUpdateSelections(
            Contact contact,
            WooOrderDto order,
            WooAddressDto ship,
            WooContactUpdateOptions options,
            string companyMode,
            List<string> changeParts)
        {
            WooImportAddressConfig config = AddressConfig;

            if (options.UpdateCompany)
            {
                if (IsUpdateCompanyNameMode(companyMode))
                    ApplyCompanyNamePolicy(contact, order, ship, changeParts, companyMode);
                else
                {
                    string wooCompany = FirstNonEmpty(ship?.Company, order?.Billing?.Company);
                    if (!string.IsNullOrWhiteSpace(wooCompany)
                        && !NormEquals(contact.CompanyName, wooCompany)
                        && !BillingAlreadyHasCareOf(contact.BillingAddress, wooCompany))
                    {
                        // Care-of is applied with address; note intent if address also updating.
                        if (!options.UpdateAddress)
                            changeParts.Add("address c/o " + TruncateNoteValue(wooCompany, 40));
                    }
                }
            }

            if (options.UpdateAddress)
            {
                var areaResult = _areaManager.ResolveArea(ship.Postcode, ship.Suburb, ship.State);
                bool addressMoved = IsShippingAddressMoved(contact, order, ship, areaResult?.AreaName);
                ApplyAreaAndDeliveryDefaults(contact, order, areaResult, addressMoved, changeParts);
                string areaName = GetContactAreaName(contact);
                if (string.IsNullOrWhiteSpace(areaName) && areaResult != null)
                    areaName = areaResult.AreaName;

                string careOf = null;
                if (options.UpdateCompany || IsUpdateCompanyNameMode(companyMode) == false)
                    careOf = ResolveCareOfCompany(contact, order, ship, companyMode);

                string newBilling = WooImportAddressHelper.FormatBillingAddress(ship, config, areaName, careOf);
                if (!NormEquals(contact.BillingAddress, newBilling))
                {
                    changeParts.Add(string.IsNullOrWhiteSpace(contact.BillingAddress)
                        ? "address → " + TruncateNoteValue(newBilling, 40)
                        : "address " + TruncateNoteValue(contact.BillingAddress, 40) + " → " + TruncateNoteValue(newBilling, 40));
                    contact.BillingAddress = newBilling;
                }

                string wooPostcode = NormalizePostcode(ship.Postcode);
                if (!string.IsNullOrWhiteSpace(wooPostcode) && !NormEquals(contact.PostalCode, wooPostcode))
                {
                    changeParts.Add(string.IsNullOrWhiteSpace(contact.PostalCode)
                        ? "postcode → " + wooPostcode
                        : "postcode " + contact.PostalCode.Trim() + " → " + wooPostcode);
                    contact.PostalCode = wooPostcode;
                }

                contact.StateOrProvince = ship.State ?? contact.StateOrProvince;
                if (!string.IsNullOrWhiteSpace(ship.Country))
                    contact.CountryOrRegion = ship.Country;

            }
            else
            {
                var areaResult = _areaManager.ResolveArea(ship.Postcode, ship.Suburb, ship.State);
                ApplyAreaAndDeliveryDefaults(contact, order, areaResult, addressMoved: false, changeParts);
            }

            if (options.UpdatePhone)
            {
                string wooPhoneRaw = FirstNonEmpty(ship.Phone, order.Billing?.Phone);
                if (!string.IsNullOrWhiteSpace(wooPhoneRaw)
                    && !WooImportAddressHelper.PhonesMatch(contact.CellNumber, wooPhoneRaw, config)
                    && !WooImportAddressHelper.PhonesMatch(contact.PhoneNumber, wooPhoneRaw, config))
                {
                    string formatted = WooImportAddressHelper.FormatPhone(wooPhoneRaw, config);
                    changeParts.Add(string.IsNullOrWhiteSpace(contact.PhoneNumber)
                        ? "phone → " + TruncateNoteValue(formatted, 24)
                        : "phone " + TruncateNoteValue(contact.PhoneNumber, 24) + " → " + TruncateNoteValue(formatted, 24));
                    contact.PhoneNumber = formatted;
                }
            }

            if (options.UpdateAltEmail)
            {
                string wooEmail = FirstNonEmpty(ship.Email, order.Billing?.Email);
                if (!string.IsNullOrWhiteSpace(wooEmail)
                    && !NormEquals(contact.EmailAddress, wooEmail)
                    && !NormEquals(contact.AltEmailAddress, wooEmail))
                {
                    changeParts.Add(string.IsNullOrWhiteSpace(contact.AltEmailAddress)
                        ? "alt email → " + TruncateNoteValue(wooEmail, 40)
                        : "alt email " + TruncateNoteValue(contact.AltEmailAddress, 40) + " → " + TruncateNoteValue(wooEmail, 40));
                    contact.AltEmailAddress = wooEmail.Trim();
                }
            }

            if (options.UpdatePersonNames)
                ApplyWooPersonNames(contact, ship, changeParts);
        }

        /// <summary>Legacy overload — applies all detected shipping changes using company mode override.</summary>
        public int UpdateContactFromWooOrder(long wooOrderId, string companyNameModeOverride, string updatedBy, out string error)
        {
            var offer = GetContactUpdateOffer(wooOrderId, out error);
            if (!string.IsNullOrWhiteSpace(error) && !offer.HasAnyOffer)
                return 0;

            var options = new WooContactUpdateOptions
            {
                CompanyNameMode = companyNameModeOverride,
                UpdateCompany = offer.ShowCompanyChoice,
                UpdateAddress = offer.OfferAddress,
                UpdatePhone = offer.OfferPhone,
                UpdateAltEmail = offer.OfferAltEmail,
                UpdatePersonNames = offer.OfferPersonNames
            };
            return UpdateContactFromWooOrder(wooOrderId, options, updatedBy, out error);
        }

        public WooOrderImportBatchResult ImportSelected(
            IList<WooOrderImportPreviewRow> rows,
            bool updateExisting,
            string updatedBy)
        {
            var result = new WooOrderImportBatchResult();
            if (rows == null || rows.Count == 0)
            {
                result.Messages.Add("No orders selected.");
                return result;
            }

            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out string credError))
            {
                result.Messages.Add(credError ?? "Could not load Woo credentials.");
                return result;
            }

            ClearPreviewContext();
            EnsurePreviewContext();
            DateTime? maxImportedDate = null;
            long maxImportedWooId = 0;

            foreach (var row in rows.Where(r => r != null && r.Selected))
            {
                try
                {
                    WooOrderDto order = _api.GetOrder(creds, row.WooOrderId);
                    if (order == null)
                    {
                        result.Failed++;
                        result.Messages.Add("Failed Woo #" + row.WooOrderNumber + " — Woo order not found.");
                        continue;
                    }

                    var preview = BuildPreview(order);
                    preview.Selected = true;

                    if (preview.AlreadyImported && !updateExisting)
                    {
                        result.Skipped++;
                        result.Messages.Add(string.Format(CultureInfo.InvariantCulture,
                            "Skipped Woo #{0} — already imported as Tracker order #{1}.",
                            preview.WooOrderNumber, preview.ExistingTrackerOrderId));
                        continue;
                    }

                    if (!preview.CanImport)
                    {
                        result.Failed++;
                        result.Messages.Add(string.Format(CultureInfo.InvariantCulture,
                            "Failed Woo #{0} — {1}",
                            preview.WooOrderNumber,
                            preview.Warnings.Count > 0 ? preview.Warnings[0] : "cannot import"));
                        continue;
                    }

                    bool wasUpdate = preview.AlreadyImported && updateExisting;
                    int? existingId = wasUpdate ? preview.ExistingTrackerOrderId : null;
                    int orderId = CommitOrder(order, preview, existingId, updatedBy);
                    if (orderId <= 0)
                    {
                        result.Failed++;
                        string why = string.IsNullOrWhiteSpace(_contactCreateBlock)
                            ? "could not save Tracker order."
                            : _contactCreateBlock;
                        result.Messages.Add("Failed Woo #" + preview.WooOrderNumber + " — " + why);
                        continue;
                    }

                    if (wasUpdate)
                        result.Updated++;
                    else
                        result.Imported++;

                    result.LastTrackerOrderId = orderId;

                    if (preview.OrderDate.HasValue)
                    {
                        if (!maxImportedDate.HasValue || preview.OrderDate.Value > maxImportedDate.Value)
                            maxImportedDate = preview.OrderDate.Value;
                    }
                    if (preview.WooOrderId > maxImportedWooId)
                        maxImportedWooId = preview.WooOrderId;

                    result.Messages.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0} Woo #{1} → Tracker order #{2}.",
                        wasUpdate ? "Updated" : "Imported",
                        preview.WooOrderNumber,
                        orderId));
                }
                catch (Exception ex)
                {
                    result.Failed++;
                    result.Messages.Add("Failed Woo #" + row.WooOrderNumber + " — " + ex.Message);
                    AppLogger.WriteLog("woo", "Order import error Woo #" + row.WooOrderNumber + ": " + ex.Message, updatedBy);
                }
            }

            if (maxImportedDate.HasValue || maxImportedWooId > 0)
                TouchOrdersSyncCursor(maxImportedDate, maxImportedWooId, updatedBy);

            WooCommerceUserLog.Write(
                "Order import batch",
                string.Format(CultureInfo.InvariantCulture,
                    "imported={0}, updated={1}, skipped={2}, failed={3}",
                    result.Imported, result.Updated, result.Skipped, result.Failed),
                updatedBy);

            return result;
        }

        private List<WooOrderDto> FetchOrders(
            WooCommerceApiClient.ApiCredentials creds,
            WooOrderImportMode mode,
            long specificOrderId,
            DateTime? rangeFrom,
            DateTime? rangeTo)
        {
            switch (mode)
            {
                case WooOrderImportMode.Specific:
                    if (specificOrderId <= 0)
                        throw new InvalidOperationException("Enter a Woo order number.");
                    var one = _api.GetOrder(creds, specificOrderId);
                    return one != null ? new List<WooOrderDto> { one } : new List<WooOrderDto>();

                case WooOrderImportMode.Last:
                    return _api.GetLatestOrders(creds, 1);

                case WooOrderImportMode.SinceLastSync:
                {
                    // Sync from the highest Woo order id already imported (live Tracker link).
                    long maxImportedWooId = _wooOrderRepo.GetMaxWooOrderId();
                    if (maxImportedWooId <= 0)
                    {
                        // First import — avoid pulling the entire Woo history.
                        return _api.GetOrdersSince(creds, DateTime.UtcNow.AddDays(-30));
                    }
                    return _api.GetOrdersAfterId(creds, maxImportedWooId);
                }

                case WooOrderImportMode.Today:
                {
                    DateTime todayLocal = TimeZoneUtils.Now().Date;
                    return _api.GetOrdersInRange(
                        creds,
                        TimeZoneUtils.ConvertToUtc(todayLocal),
                        TimeZoneUtils.ConvertToUtc(todayLocal.AddDays(1)));
                }

                case WooOrderImportMode.ThisWeek:
                {
                    // Stored as ThisWeek for settings compatibility; pulls last 7 local calendar days.
                    DateTime todayLocal = TimeZoneUtils.Now().Date;
                    DateTime last7FromLocal = todayLocal.AddDays(-6);
                    return _api.GetOrdersInRange(
                        creds,
                        TimeZoneUtils.ConvertToUtc(last7FromLocal),
                        TimeZoneUtils.ConvertToUtc(todayLocal.AddDays(1)));
                }

                case WooOrderImportMode.DateRange:
                {
                    if (!rangeFrom.HasValue || !rangeTo.HasValue)
                        throw new InvalidOperationException("Enter both from and to dates.");
                    // Inclusive calendar days in app local time → UTC window [from, to+1day).
                    DateTime rangeFromLocal = rangeFrom.Value.Date;
                    DateTime toExclusiveLocal = rangeTo.Value.Date.AddDays(1);
                    return _api.GetOrdersInRange(
                        creds,
                        TimeZoneUtils.ConvertToUtc(rangeFromLocal),
                        TimeZoneUtils.ConvertToUtc(toExclusiveLocal));
                }
                default:
                    throw new InvalidOperationException("Unknown import mode.");
            }
        }

        private WooOrderImportPreviewRow BuildPreview(WooOrderDto order)
        {
            if (order == null)
                return null;

            var preview = new WooOrderImportPreviewRow
            {
                WooOrderId = order.Id,
                WooOrderNumber = order.Number ?? order.Id.ToString(CultureInfo.InvariantCulture),
                WooStatus = order.Status,
                OrderDate = order.DateCreated,
                PaymentAbbrev = _paymentMapRepo.ResolveAbbrev(
                    order.PaymentMethod,
                    order.PaymentMethodTitle,
                    _previewContext?.PaymentMaps),
                ShippingMethod = order.ShippingLines.FirstOrDefault()?.MethodTitle ?? string.Empty
                // RawJson omitted from preview — reloaded from Woo at commit
            };

            var existing = ResolveExistingImportLink(order);
            if (existing != null)
            {
                preview.AlreadyImported = true;
                preview.ExistingTrackerOrderId = existing.OrderID;
            }

            WooAddressDto ship = order.Shipping ?? new WooAddressDto();
            preview.ShippingSummary = ship.FormattedAddress;
            preview.Lines = order.LineItems.Select(li => BuildLinePreview(li)).ToList();

            preview.IsGearOnly = preview.Lines.Count > 0 && preview.Lines.All(l => l.IsGear);
            // Gear-only falls back to ZZName only when no contact matches (enabled preferred, then disabled).
            preview.UseZzName = false;

            ResolveContactPreview(order, preview, ship);
            ResolveDeliveryPreview(order, preview, ship);
            CollectConflicts(order, preview, ship);
            try
            {
                ResolveCanWooLink(order, preview);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog("woo", "ResolveCanWooLink: " + ex.Message);
            }

            preview.LinesSummary = string.Join("; ", preview.Lines.Select(l =>
            {
                if (l.IsUnmappedForNotes
                    || string.Equals(l.MapType, "Notes", StringComparison.OrdinalIgnoreCase))
                    return string.Format(CultureInfo.InvariantCulture, "{0}× order notes ({1})", l.WooQty, l.Sku ?? l.Name);
                if (l.TrackerItemId.HasValue && l.TrackerItemId.Value > 0)
                    return string.Format(CultureInfo.InvariantCulture, "{0}× {1}", l.TrackerQty, l.TrackerSku ?? l.Sku);
                return (l.Sku ?? l.Name) + " (" + (l.Note ?? "?") + ")";
            }));

            preview.CanImport = preview.Lines.Any(l => l.CanImport)
                && preview.Lines.Any(l => l.CanImport && (
                    l.IsUnmappedForNotes
                    || string.Equals(l.MapType, "Notes", StringComparison.OrdinalIgnoreCase)
                    || (l.TrackerItemId.HasValue && l.TrackerItemId.Value > 0)));
            if (!preview.CanImport && preview.Lines.Count == 0)
                preview.Warnings.Add("Order has no line items.");
            else if (!preview.CanImport)
                preview.Warnings.Add("No importable mapped lines — check item maps or Notes mode.");

            return preview;
        }

        /// <summary>
        /// Live Tracker order linked to this Woo order: WooOrderInfo join, else PurchaseOrder = Woo #.
        /// Orphaned WooOrderInfo rows (Tracker order deleted) are cleared so re-import is allowed.
        /// </summary>
        private WooOrderInfo ResolveExistingImportLink(WooOrderDto order)
        {
            if (order == null || order.Id <= 0)
                return null;

            string wooNumber = (order.Number ?? order.Id.ToString(CultureInfo.InvariantCulture)).Trim();

            WooOrderInfo live = _wooOrderRepo.GetLiveByWooOrderId(order.Id);
            if (live != null)
            {
                if (_ordersRepo.OrderExists(live.OrderID))
                    return live;

                _wooOrderRepo.DeleteByWooOrderId(order.Id);
                _wooOrderRepo.DeleteByOrderId(live.OrderID);
            }
            else
            {
                // Clear any orphaned WooOrderInfo rows that no longer join to OrdersTbl.
                WooOrderInfo orphan = _wooOrderRepo.GetByWooOrderId(order.Id);
                if (orphan != null)
                {
                    _wooOrderRepo.DeleteByWooOrderId(order.Id);
                    if (orphan.OrderID > 0 && !_ordersRepo.OrderExists(orphan.OrderID))
                        _wooOrderRepo.DeleteByOrderId(orphan.OrderID);
                }
            }

            int? byPo = _ordersRepo.FindOrderIdByPurchaseOrder(wooNumber);
            if (!byPo.HasValue || byPo.Value <= 0 || !_ordersRepo.OrderExists(byPo.Value))
                return null;

            // Confirm this PO really is the Woo order number (avoid loose matches).
            var header = _ordersRepo.GetOrderHeaderByOrderId(byPo.Value);
            if (header == null
                || !string.Equals((header.PurchaseOrder ?? string.Empty).Trim(), wooNumber, StringComparison.OrdinalIgnoreCase))
                return null;

            return new WooOrderInfo
            {
                OrderID = byPo.Value,
                WooOrderId = order.Id,
                WooOrderNumber = wooNumber
            };
        }

        private WooOrderLinePreview BuildLinePreview(WooOrderLineDto li)
        {
            var line = new WooOrderLinePreview
            {
                Sku = li.Sku,
                Name = li.Name,
                WooProductId = li.ProductId,
                WooVariationId = li.VariationId,
                WooQty = li.Quantity,
                IsGear = IsGearProduct(li.ProductId, li.VariationId)
            };

            bool variantParentItemNotes;
            WooItemMapping map = ResolveLineMap(li, out variantParentItemNotes);

            if (map != null)
            {
                line.MapType = map.MapType;
                if (map.IsExcludeMap || !map.IncludeInImport)
                {
                    line.CanImport = false;
                    line.Note = map.IsExcludeMap ? "Excluded" : "Not included in import";
                    return line;
                }

                if (!map.IsNotesMap && map.ItemID > 0)
                    return ApplyMappedProductLine(li, line, map);
            }

            // Exact / prefix / wildcard SKU match beats inherited parent → order notes.
            if (TryApplySkuMatchLine(li, line))
                return line;

            if (variantParentItemNotes)
            {
                line.MapType = "Notes";
                line.CanImport = true;
                line.Note = "→ order notes (variant)";
                return line;
            }

            if (map == null)
            {
                TryResolveUnmappedLine(li, line);
                return line;
            }

            if (map.IsNotesMap)
            {
                line.CanImport = true;
                line.Note = "→ order notes";
                return line;
            }

            if (map.ItemID <= 0)
            {
                line.CanImport = false;
                line.Note = "Notes map — no Tracker item";
                return line;
            }

            return ApplyMappedProductLine(li, line, map);
        }

        private WooOrderLinePreview ApplyMappedProductLine(WooOrderLineDto li, WooOrderLinePreview line, WooItemMapping map)
        {
            var item = GetItemCached(map.ItemID);
            line.TrackerItemId = map.ItemID;
            line.TrackerSku = item?.SKU;
            double qtyFactor = map.QtyFactor > 0 ? map.QtyFactor : 1;
            int? packagingId = map.PackagingID.HasValue && map.PackagingID.Value > 0
                ? map.PackagingID
                : null;

            int serviceTypeId = item?.ItemServiceTypeID ?? 0;
            WooLineAttributeResolveResult attr = _mappingManager.ResolveOrderLineAttributes(
                li.MetaData,
                serviceTypeId,
                qtyFactor,
                packagingId,
                _previewContext?.AttributeCache);
            if (attr != null)
            {
                if (attr.QtyFactor > 0)
                    qtyFactor = attr.QtyFactor;
                if (attr.PackagingId.HasValue && attr.PackagingId.Value > 0)
                    packagingId = attr.PackagingId;
                if (attr.PrepTypeId.HasValue && attr.PrepTypeId.Value > 0)
                    line.PrepTypeId = attr.PrepTypeId;
                if (attr.NoteParts != null && attr.NoteParts.Count > 0)
                    line.AttributeNoteParts = attr.NoteParts;
                if (!string.IsNullOrWhiteSpace(attr.Reason))
                    line.Note = attr.Reason;
            }

            line.SuppressPriorPackagingInfer = LineMetaHasPrepOrPackaging(li.MetaData);
            line.TrackerQty = Math.Round(qtyFactor * li.Quantity, SystemConstants.DatabaseConstants.NumDecimalPoints);
            line.PackagingId = packagingId;
            line.CanImport = true;
            return line;
        }

        private static bool LineMetaHasPrepOrPackaging(IList<WooMetaDto> meta)
        {
            if (meta == null || meta.Count == 0)
                return false;
            foreach (var m in meta)
            {
                string key = (m?.Key ?? string.Empty).Trim();
                string display = (m?.DisplayKey ?? string.Empty).Trim();
                if (IsPrepOrPackagingAttributeName(key) || IsPrepOrPackagingAttributeName(display))
                    return true;
            }
            return false;
        }

        private static bool IsPrepOrPackagingAttributeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;
            string n = name.Trim();
            if (n.StartsWith("pa_", StringComparison.OrdinalIgnoreCase))
                n = n.Substring(3).Replace('-', ' ');
            return n.IndexOf("prep", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(n, "Packaging", StringComparison.OrdinalIgnoreCase)
                || n.IndexOf("packaging", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Variation lines inherit parent maps for ParentNotes / Exclude; ParentItem variants → notes.
        /// Variants mode requires a per-variation map.
        /// </summary>
        private WooItemMapping ResolveLineMap(WooOrderLineDto li, out bool variantParentItemNotes)
        {
            variantParentItemNotes = false;
            long variationId = li.VariationId > 0 ? li.VariationId : 0;

            WooItemMapping map = FindItemMap(li.ProductId, variationId > 0 ? (long?)variationId : null);

            if (map != null)
                return map;

            WooItemMapping parentMap = FindItemMap(li.ProductId, null);
            if (parentMap == null)
                return null;

            if (variationId <= 0)
                return parentMap;

            if (parentMap.IsNotesMap || parentMap.IsExcludeMap)
                return parentMap;

            if (parentMap.IsVariantsMap)
                return null;

            if (parentMap.ItemID > 0)
            {
                variantParentItemNotes = true;
                return null;
            }

            return null;
        }

        private WooItemMapping FindItemMap(long productId, long? variationId)
        {
            EnsurePreviewContext();
            string key = WooOrderImportPreviewContext.ItemMapKey(productId, variationId);
            WooItemMapping map;
            if (_previewContext.ItemMapsByKey.TryGetValue(key, out map))
                return map;
            return null;
        }

        /// <summary>
        /// WooLink is only useful when a matched contact already has an unlinked Tracker order near the Woo date.
        /// </summary>
        private void ResolveCanWooLink(WooOrderDto order, WooOrderImportPreviewRow preview)
        {
            preview.CanWooLink = false;
            if (preview == null || preview.AlreadyImported)
                return;
            if (!preview.MatchedContactId.HasValue || preview.MatchedContactId.Value <= 0)
                return;

            DateTime center = (order?.DateCreated ?? TimeZoneUtils.Now()).Date;
            preview.CanWooLink = _ordersRepo.HasUnlinkedOrderNearDate(
                preview.MatchedContactId.Value, center, dayWindow: 2);
        }

        private void ResolveContactPreview(WooOrderDto order, WooOrderImportPreviewRow preview, WooAddressDto ship)
        {
            Contact matched = FindMatchedContact(order, preview, ship);
            var areaResult = _areaManager.ResolveArea(ship.Postcode, ship.Suburb, ship.State);
            int? resolvedAreaId = areaResult?.AreaID;

            if (matched != null)
            {
                preview.UseZzName = false;
                preview.MatchedContactId = matched.ContactID;
                preview.IsNewContact = false;
                preview.ContactStatusLabel = "Found";
                preview.ContactDisplayName = FormatStoredContactName(matched);
                preview.ContactHasShippingChanges = HasShippingChanges(matched, order, ship, resolvedAreaId);
                string wooCompany = FirstNonEmpty(ship.Company, order.Billing?.Company);
                preview.WooCompanyName = wooCompany;
                preview.ContactCompanyName = matched.CompanyName;
                preview.NeedsCompanyNameDecision = !string.IsNullOrWhiteSpace(wooCompany)
                    && !NormEquals(matched.CompanyName, wooCompany);
                preview.CanAddContact = false;
                preview.CanUpdateContact = preview.ContactHasShippingChanges || preview.NeedsCompanyNameDecision;
                preview.ContactSummary = string.Empty;
                return;
            }

            // No email/name match — gear-only walk-ins stay on ZZName; otherwise offer Add Contact.
            if (preview.IsGearOnly)
            {
                preview.UseZzName = true;
                preview.MatchedContactId = null;
                preview.IsNewContact = false;
                preview.CanAddContact = false;
                preview.CanUpdateContact = false;
                preview.ContactHasShippingChanges = false;
                preview.NeedsCompanyNameDecision = false;
                preview.ContactStatusLabel = string.Empty;
                string email = FirstNonEmpty(ship.Email, order.Billing?.Email);
                preview.ContactDisplayName = GetWooContactName(order, ship);
                preview.ContactSummary = "ZZName — " + BuildZzNameNotePrefix(ship.Company, ship.FullName, email);
                return;
            }

            preview.UseZzName = false;
            preview.MatchedContactId = null;
            preview.IsNewContact = true;
            preview.ContactStatusLabel = "New";
            preview.ContactDisplayName = GetWooContactName(order, ship);
            preview.ContactHasShippingChanges = false;
            preview.NeedsCompanyNameDecision = false;
            preview.WooCompanyName = null;
            preview.ContactCompanyName = null;
            preview.CanAddContact = true;
            preview.CanUpdateContact = false;
            string newEmail = FirstNonEmpty(ship.Email, order.Billing?.Email);
            preview.ContactSummary = preview.ContactDisplayName
                + (string.IsNullOrWhiteSpace(newEmail) ? string.Empty : " (" + newEmail + ")");
        }

        private Contact FindMatchedContact(WooOrderDto order, WooOrderImportPreviewRow preview, WooAddressDto ship)
        {
            string email = FirstNonEmpty(ship.Email, order.Billing?.Email);
            EmailMatchResolution emailResolution = ResolveEmailMatch(email, order, ship);
            preview.ContactEmailConflict = emailResolution.ConflictNote;
            if (emailResolution.Contact != null)
                return emailResolution.Contact;

            Contact byName = FindContactByName(order, ship);
            if (byName != null)
                return byName;

            if (preview.AlreadyImported && preview.ExistingTrackerOrderId.HasValue && preview.ExistingTrackerOrderId.Value > 0)
            {
                var trackerOrder = _ordersRepo.GetById(preview.ExistingTrackerOrderId.Value);
                int? contactId = trackerOrder?.ContactID;
                if (contactId.HasValue
                    && contactId.Value > 0
                    && contactId.Value != SystemConstants.CustomerConstants.SundryCustomerID)
                {
                    Contact byOrder = _contactsRepo.GetById(contactId.Value);
                    if (byOrder != null)
                        return byOrder;
                }
            }

            return null;
        }

        private sealed class EmailMatchResolution
        {
            public Contact Contact { get; set; }
            public string ConflictNote { get; set; }
        }

        private EmailMatchResolution ResolveEmailMatch(string email, WooOrderDto order, WooAddressDto ship)
        {
            var empty = new EmailMatchResolution();
            if (string.IsNullOrWhiteSpace(email))
                return empty;

            string normalized = email.Trim();
            var hits = PreferEnabledContacts(_contactsRepo.FindByEmailExact(normalized)
                .Where(c => EmailMatches(c.EmailAddress, normalized) || EmailMatches(c.AltEmailAddress, normalized))
                .ToList());

            if (hits.Count == 0)
                return empty;

            if (hits.Count == 1)
                return new EmailMatchResolution { Contact = hits[0] };

            // 1) Name / company match is the primary disambiguator across all email hits.
            var scored = hits
                .Select(c => new
                {
                    Contact = c,
                    NameScore = ScoreOrderNameMatch(c, GetWooContactName(order, ship), ship, order?.Billing),
                    IsPrimaryEmail = EmailMatches(c.EmailAddress, normalized)
                })
                .ToList();

            int bestName = scored.Max(x => x.NameScore);
            Contact picked;
            string reason;

            if (bestName > 0)
            {
                var nameWinners = scored.Where(x => x.NameScore == bestName).ToList();
                if (nameWinners.Count == 1)
                {
                    picked = nameWinners[0].Contact;
                    reason = nameWinners[0].IsPrimaryEmail
                        ? "name/company match"
                        : "name/company match (alt email)";
                }
                else
                {
                    // 2) Names tied / hard to distinguish — prefer primary EmailAddress over AltEmailAddress.
                    var primaryAmongNames = nameWinners.Where(x => x.IsPrimaryEmail).ToList();
                    if (primaryAmongNames.Count == 1)
                    {
                        picked = primaryAmongNames[0].Contact;
                        reason = "name tie — primary EmailAddress";
                    }
                    else if (primaryAmongNames.Count > 1)
                    {
                        picked = primaryAmongNames.OrderBy(x => x.Contact.ContactID).First().Contact;
                        reason = "name tie — lowest ContactID among primary emails";
                    }
                    else
                    {
                        picked = nameWinners.OrderBy(x => x.Contact.ContactID).First().Contact;
                        reason = "name tie — lowest ContactID (alt emails only)";
                    }
                }
            }
            else
            {
                // 3) No usable name/company signal — prefer primary email, then lowest ContactID.
                var primaryOnly = scored.Where(x => x.IsPrimaryEmail).ToList();
                if (primaryOnly.Count == 1)
                {
                    picked = primaryOnly[0].Contact;
                    reason = "primary EmailAddress (names not distinguishable)";
                }
                else if (primaryOnly.Count > 1)
                {
                    picked = primaryOnly.OrderBy(x => x.Contact.ContactID).First().Contact;
                    reason = "lowest ContactID among primary emails (names not distinguishable)";
                }
                else
                {
                    picked = scored.OrderBy(x => x.Contact.ContactID).First().Contact;
                    reason = "lowest ContactID among alt emails (names not distinguishable)";
                }
            }

            string note = string.Format(CultureInfo.InvariantCulture,
                "Multiple contacts match email {0} — using {1} ({2})",
                normalized,
                FormatStoredContactName(picked),
                reason);

            return new EmailMatchResolution { Contact = picked, ConflictNote = note };
        }

        private Contact PickContactByOrderName(IList<Contact> candidates, WooOrderDto order, WooAddressDto ship)
        {
            if (candidates == null || candidates.Count == 0)
                return null;
            if (candidates.Count == 1)
                return candidates[0];

            string wooName = GetWooContactName(order, ship);

            var scored = candidates
                .Select(c => new { Contact = c, Score = ScoreOrderNameMatch(c, wooName, ship, order?.Billing) })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Contact.ContactID)
                .ToList();

            if (scored.Count == 0)
                return null;
            if (scored.Count == 1)
                return scored[0].Contact;
            if (scored[0].Score > scored[1].Score)
                return scored[0].Contact;

            return null;
        }

        private static int ScoreOrderNameMatch(Contact contact, string wooName, WooAddressDto ship, WooAddressDto billing)
        {
            if (contact == null)
                return 0;

            int score = 0;
            string company = FirstNonEmpty(ship?.Company, billing?.Company);
            if (!string.IsNullOrWhiteSpace(company) && !string.IsNullOrWhiteSpace(contact.CompanyName))
            {
                string wooCo = company.Trim();
                string storedCo = contact.CompanyName.Trim();
                if (string.Equals(storedCo, wooCo, StringComparison.OrdinalIgnoreCase))
                    score += 120;
                else if (storedCo.IndexOf(wooCo, StringComparison.OrdinalIgnoreCase) >= 0
                    || wooCo.IndexOf(storedCo, StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 50;
            }

            if (!string.IsNullOrWhiteSpace(wooName))
            {
                string woo = wooName.Trim();
                if (!string.IsNullOrWhiteSpace(contact.CompanyName)
                    && string.Equals(contact.CompanyName.Trim(), woo, StringComparison.OrdinalIgnoreCase))
                    score += 100;
                else if (string.Equals(FormatStoredContactName(contact), woo, StringComparison.OrdinalIgnoreCase))
                    score += 90;
            }

            // Person names — score shipping once; billing only if different.
            int personScore = 0;
            if (ship != null)
            {
                if (!string.IsNullOrWhiteSpace(ship.FullName)
                    && string.Equals(FormatStoredContactName(contact), ship.FullName.Trim(), StringComparison.OrdinalIgnoreCase))
                    personScore = Math.Max(personScore, 90);
                if (PersonNameMatches(contact, ship.FirstName, ship.LastName))
                    personScore = Math.Max(personScore, 85);
            }

            if (billing != null)
            {
                bool sameAsShip = ship != null
                    && string.Equals(ship.FirstName ?? string.Empty, billing.FirstName ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(ship.LastName ?? string.Empty, billing.LastName ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                if (!sameAsShip && PersonNameMatches(contact, billing.FirstName, billing.LastName))
                    personScore = Math.Max(personScore, 80);
            }

            score += personScore;
            return score;
        }

        /// <summary>Enabled contacts win. Disabled contacts are used only when no enabled contact matches.</summary>
        private static List<Contact> PreferEnabledContacts(List<Contact> hits)
        {
            if (hits == null || hits.Count == 0)
                return hits ?? new List<Contact>();
            var enabled = hits.Where(c => c != null && c.Enabled != false).ToList();
            return enabled.Count > 0 ? enabled : hits.Where(c => c != null).ToList();
        }

        private Contact FindContactByName(WooOrderDto order, WooAddressDto ship)
        {
            string wooName = GetWooContactName(order, ship);
            if (!string.IsNullOrWhiteSpace(wooName))
            {
                Contact byCompany = _contactsRepo.GetByContactNamePreferEnabled(wooName.Trim());
                if (byCompany != null)
                    return byCompany;

                var companyHits = PreferEnabledContacts(_contactsRepo.SearchByContactNameLike(wooName.Trim())
                    .Where(c => string.Equals(c.CompanyName?.Trim(), wooName.Trim(), StringComparison.OrdinalIgnoreCase))
                    .ToList());
                if (companyHits.Count == 1)
                    return companyHits[0];
            }

            Contact byShipPerson = FindContactByPersonName(ship.FirstName, ship.LastName);
            if (byShipPerson != null)
                return byShipPerson;

            if (order?.Billing != null)
            {
                Contact byBillPerson = FindContactByPersonName(order.Billing.FirstName, order.Billing.LastName);
                if (byBillPerson != null)
                    return byBillPerson;
            }

            return null;
        }

        private Contact FindContactByPersonName(string firstName, string lastName)
        {
            if (string.IsNullOrWhiteSpace(lastName))
                return null;

            string fullName = string.Join(" ",
                new[] { firstName, lastName }.Where(s => !string.IsNullOrWhiteSpace(s))).Trim();
            if (!string.IsNullOrWhiteSpace(fullName))
            {
                Contact byFullName = _contactsRepo.GetByContactNamePreferEnabled(fullName);
                if (byFullName != null)
                    return byFullName;
            }

            var hits = PreferEnabledContacts(_contactsRepo.SearchByLastName(lastName.Trim()).ToList());
            if (hits.Count == 0)
                return null;

            if (string.IsNullOrWhiteSpace(firstName))
                return hits.Count == 1 ? hits[0] : null;

            var matched = hits.Where(c => PersonNameMatches(c, firstName, lastName)).ToList();
            if (matched.Count == 1)
                return matched[0];

            return null;
        }

        private static bool PersonNameMatches(Contact contact, string firstName, string lastName)
        {
            if (contact == null)
                return false;

            if (LastNameMatches(contact.ContactLastName, lastName) && FirstNameMatches(contact.ContactFirstName, firstName))
                return true;
            if (LastNameMatches(contact.ContactAltLastName, lastName) && FirstNameMatches(contact.ContactAltFirstName, firstName))
                return true;
            if (CompanyNameMatchesPerson(contact.CompanyName, firstName, lastName))
                return true;

            return false;
        }

        private static bool CompanyNameMatchesPerson(string companyName, string firstName, string lastName)
        {
            if (string.IsNullOrWhiteSpace(companyName) || string.IsNullOrWhiteSpace(lastName))
                return false;

            string company = NormalizeCompare(companyName);
            string last = lastName.Trim();
            if (!company.EndsWith(last, StringComparison.OrdinalIgnoreCase)
                && company.IndexOf(" " + last, StringComparison.OrdinalIgnoreCase) < 0)
                return false;

            return string.IsNullOrWhiteSpace(firstName) || FirstNameMatches(company, firstName);
        }

        private static bool LastNameMatches(string stored, string probe)
        {
            if (string.IsNullOrWhiteSpace(stored) || string.IsNullOrWhiteSpace(probe))
                return false;

            return string.Equals(stored.Trim(), probe.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static bool FirstNameMatches(string stored, string probe)
        {
            if (string.IsNullOrWhiteSpace(stored) || string.IsNullOrWhiteSpace(probe))
                return false;

            stored = stored.Trim();
            probe = probe.Trim();
            if (string.Equals(stored, probe, StringComparison.OrdinalIgnoreCase))
                return true;

            string storedFirst = stored.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? stored;
            string probeFirst = probe.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? probe;

            if (string.Equals(storedFirst, probeFirst, StringComparison.OrdinalIgnoreCase))
                return true;

            if (storedFirst.Length >= 3 && probeFirst.Length >= 3)
            {
                if (storedFirst.StartsWith(probeFirst, StringComparison.OrdinalIgnoreCase)
                    || probeFirst.StartsWith(storedFirst, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool EmailMatches(string stored, string probe)
        {
            if (string.IsNullOrWhiteSpace(stored) || string.IsNullOrWhiteSpace(probe))
                return false;
            return string.Equals(stored.Trim(), probe.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static string GetWooContactName(WooOrderDto order, WooAddressDto ship)
        {
            string company = FirstNonEmpty(ship.Company, order.Billing?.Company);
            if (!string.IsNullOrWhiteSpace(company))
                return company.Trim();

            string vat = ExtractVatNumber(order);
            if (!string.IsNullOrWhiteSpace(vat))
                return vat.Trim();

            return ship.FullName ?? string.Empty;
        }

        private static string FormatStoredContactName(Contact contact)
        {
            if (contact == null)
                return string.Empty;
            if (!string.IsNullOrWhiteSpace(contact.CompanyName))
                return contact.CompanyName.Trim();

            return string.Join(" ",
                new[] { contact.ContactFirstName, contact.ContactLastName }
                    .Where(s => !string.IsNullOrWhiteSpace(s))).Trim();
        }

        private static string FormatContactLogName(Contact contact)
        {
            string name = FormatStoredContactName(contact);
            return string.IsNullOrWhiteSpace(name) ? "Contact" : name;
        }

        private static string ExtractVatNumber(WooOrderDto order)
        {
            return WooContactBootstrap.ExtractVatNumber(order);
        }

        private bool HasShippingChanges(Contact contact, WooOrderDto order, WooAddressDto ship, int? wooResolvedAreaId)
        {
            return DescribeShippingChanges(contact, order, ship, wooResolvedAreaId, null).Count > 0;
        }

        /// <summary>Human-readable list of contact fields that differ from Woo shipping (before apply).</summary>
        private List<string> DescribeShippingChanges(
            Contact contact,
            WooOrderDto order,
            WooAddressDto ship,
            int? wooResolvedAreaId,
            string companyNameModeOverride = null)
        {
            var parts = new List<string>();
            if (contact == null)
                return parts;

            string companyMode = ResolveCompanyNameMode(companyNameModeOverride);
            bool updateCompany = IsUpdateCompanyNameMode(companyMode);

            WooImportAddressConfig config = AddressConfig;
            string areaName = GetContactAreaName(contact);
            string wooAreaName = null;
            if (wooResolvedAreaId.HasValue && wooResolvedAreaId.Value > 0)
                wooAreaName = _areasRepo.GetAreaName(wooResolvedAreaId.Value);

            string careOf = ResolveCareOfCompany(contact, order, ship, companyMode);
            bool addressMatches = WooImportAddressHelper.BillingAddressesMatch(
                contact.BillingAddress, ship, config, areaName, wooAreaName, careOf);

            if (!addressMatches)
            {
                string from = TruncateNoteValue(contact.BillingAddress, 40);
                string to = TruncateNoteValue(
                    WooImportAddressHelper.FormatBillingAddress(ship, config, wooAreaName ?? areaName, careOf),
                    40);
                parts.Add(string.IsNullOrEmpty(from)
                    ? "address → " + to
                    : "address " + from + " → " + to);
            }

            string wooCompany = FirstNonEmpty(ship.Company, order.Billing?.Company);
            if (!string.IsNullOrWhiteSpace(wooCompany)
                && updateCompany
                && !NormEquals(contact.CompanyName, wooCompany))
            {
                string fromCo = TruncateNoteValue(contact.CompanyName, 40);
                parts.Add(string.IsNullOrEmpty(fromCo)
                    ? "company → " + TruncateNoteValue(wooCompany, 40)
                    : "company " + fromCo + " → " + TruncateNoteValue(wooCompany, 40));
            }
            else if (!string.IsNullOrWhiteSpace(wooCompany)
                && !updateCompany
                && !NormEquals(contact.CompanyName, wooCompany)
                && !BillingAlreadyHasCareOf(contact.BillingAddress, wooCompany)
                && addressMatches)
            {
                // Base address already matches; note only that c/o will be applied.
                parts.Add("address c/o " + TruncateNoteValue(wooCompany, 40));
            }

            string wooPostcode = NormalizePostcode(ship.Postcode);
            string oldPost = (contact.PostalCode ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(oldPost) && !string.IsNullOrWhiteSpace(wooPostcode))
                parts.Add("postcode → " + wooPostcode);
            else if (!string.IsNullOrWhiteSpace(oldPost)
                && !string.IsNullOrWhiteSpace(wooPostcode)
                && !NormEquals(oldPost, wooPostcode))
                parts.Add("postcode " + oldPost + " → " + wooPostcode);

            string wooPhoneRaw = FirstNonEmpty(ship.Phone, order.Billing?.Phone);
            // If Woo phone already matches Cell (mobile), do not treat Tel as needing an update.
            bool wooMatchesCell = WooImportAddressHelper.PhonesMatch(contact.CellNumber, wooPhoneRaw, config);
            if (!string.IsNullOrWhiteSpace(wooPhoneRaw)
                && !wooMatchesCell
                && !WooImportAddressHelper.PhonesMatch(contact.PhoneNumber, wooPhoneRaw, config))
            {
                string oldPhone = TruncateNoteValue(contact.PhoneNumber, 24);
                string newPhone = TruncateNoteValue(
                    WooImportAddressHelper.FormatPhone(wooPhoneRaw, config),
                    24);
                parts.Add(string.IsNullOrEmpty(oldPhone)
                    ? "phone → " + newPhone
                    : "phone " + oldPhone + " → " + newPhone);
            }

            bool addressMoved = !addressMatches
                || (!string.IsNullOrWhiteSpace(oldPost) && !string.IsNullOrWhiteSpace(wooPostcode)
                    && !NormEquals(oldPost, wooPostcode))
                || (string.IsNullOrWhiteSpace(oldPost) && !string.IsNullOrWhiteSpace(wooPostcode));
            if (ShouldAdoptWooArea(contact, wooResolvedAreaId, addressMoved))
            {
                string fromArea = GetContactAreaName(contact);
                if (string.IsNullOrWhiteSpace(fromArea) && contact.AreaID.HasValue && contact.AreaID.Value > 0)
                    fromArea = "#" + contact.AreaID.Value.ToString(CultureInfo.InvariantCulture);
                string toArea = string.IsNullOrWhiteSpace(wooAreaName)
                    ? ("#" + wooResolvedAreaId.Value.ToString(CultureInfo.InvariantCulture))
                    : wooAreaName.Trim();
                parts.Add(string.IsNullOrWhiteSpace(fromArea)
                    ? "area → " + toArea
                    : "area " + fromArea + " → " + toArea);
            }

            if (!IsWooOrderCollect(order) && IsCollectionDeliveryPerson(contact.PreferredAgentID))
            {
                int? areaForDriver = ShouldAdoptWooArea(contact, wooResolvedAreaId, addressMoved)
                    ? wooResolvedAreaId
                    : contact.AreaID;
                int deliveryId = ResolveNonCollectDeliveryPersonId(areaForDriver, null);
                if (deliveryId > 0 && !IsCollectionDeliveryPerson(deliveryId))
                {
                    parts.Add("delivery by " + PersonLabel(contact.PreferredAgentID)
                        + " → " + PersonLabel(deliveryId));
                }
            }

            if (ship != null)
            {
                if (!string.IsNullOrWhiteSpace(ship.FirstName) && !NormEquals(contact.ContactFirstName, ship.FirstName))
                {
                    string from = TruncateNoteValue(contact.ContactFirstName, 24);
                    parts.Add(string.IsNullOrEmpty(from)
                        ? "first name → " + TruncateNoteValue(ship.FirstName, 24)
                        : "first name " + from + " → " + TruncateNoteValue(ship.FirstName, 24));
                }
                if (!string.IsNullOrWhiteSpace(ship.LastName) && !NormEquals(contact.ContactLastName, ship.LastName))
                {
                    string from = TruncateNoteValue(contact.ContactLastName, 24);
                    parts.Add(string.IsNullOrEmpty(from)
                        ? "last name → " + TruncateNoteValue(ship.LastName, 24)
                        : "last name " + from + " → " + TruncateNoteValue(ship.LastName, 24));
                }
            }

            return parts;
        }

        private static string TruncateNoteValue(string value, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;
            string s = NormalizeCompare(value);
            if (s.Length <= maxLen)
                return s;
            return s.Substring(0, Math.Max(0, maxLen - 1)) + "…";
        }

        private static bool NormEquals(string a, string b)
        {
            return WooImportAddressHelper.NormEquals(a, b);
        }

        private static string NormalizeCompare(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;
            return System.Text.RegularExpressions.Regex.Replace(value.Trim(), @"\s+", " ");
        }

        private void ApplyWooShippingToContact(
            Contact contact,
            WooOrderDto order,
            WooAddressDto ship,
            List<string> changeParts = null,
            string companyNameModeOverride = null)
        {
            WooImportAddressConfig config = AddressConfig;
            var areaResult = _areaManager.ResolveArea(ship.Postcode, ship.Suburb, ship.State);
            bool addressMoved = IsShippingAddressMoved(contact, order, ship, areaResult?.AreaName);
            ApplyAreaAndDeliveryDefaults(contact, order, areaResult, addressMoved, changeParts);

            string areaName = GetContactAreaName(contact);
            if (string.IsNullOrWhiteSpace(areaName) && areaResult != null)
                areaName = areaResult.AreaName;

            string companyMode = ResolveCompanyNameMode(companyNameModeOverride);
            ApplyCompanyNamePolicy(contact, order, ship, changeParts, companyMode);

            string careOf = ResolveCareOfCompany(contact, order, ship, companyMode);
            contact.BillingAddress = WooImportAddressHelper.FormatBillingAddress(ship, config, areaName, careOf);
            contact.PostalCode = NormalizePostcode(ship.Postcode);
            contact.StateOrProvince = ship.State ?? contact.StateOrProvince;
            if (!string.IsNullOrWhiteSpace(ship.Country))
                contact.CountryOrRegion = ship.Country;

            string phone = FirstNonEmpty(ship.Phone, order.Billing?.Phone);
            if (!string.IsNullOrWhiteSpace(phone)
                && !WooImportAddressHelper.PhonesMatch(contact.CellNumber, phone, config)
                && !WooImportAddressHelper.PhonesMatch(contact.PhoneNumber, phone, config))
            {
                contact.PhoneNumber = WooImportAddressHelper.FormatPhone(phone, config);
            }

        }

        private void ApplyCompanyNamePolicy(
            Contact contact,
            WooOrderDto order,
            WooAddressDto ship,
            List<string> changeParts,
            string companyNameMode)
        {
            if (contact == null || !IsUpdateCompanyNameMode(companyNameMode))
                return;

            string wooCompany = FirstNonEmpty(ship.Company, order.Billing?.Company);
            if (string.IsNullOrWhiteSpace(wooCompany))
                return;
            if (NormEquals(contact.CompanyName, wooCompany))
                return;

            if (changeParts != null)
            {
                string fromCo = TruncateNoteValue(contact.CompanyName, 40);
                changeParts.Add(string.IsNullOrEmpty(fromCo)
                    ? "company → " + TruncateNoteValue(wooCompany, 40)
                    : "company " + fromCo + " → " + TruncateNoteValue(wooCompany, 40));
            }
            contact.CompanyName = wooCompany.Trim();
        }

        private void ApplyWooPersonNames(Contact contact, WooAddressDto ship, List<string> changeParts)
        {
            if (contact == null || ship == null)
                return;

            if (!string.IsNullOrWhiteSpace(ship.FirstName) && !NormEquals(contact.ContactFirstName, ship.FirstName))
            {
                if (changeParts != null)
                {
                    string from = TruncateNoteValue(contact.ContactFirstName, 24);
                    changeParts.Add(string.IsNullOrEmpty(from)
                        ? "first name → " + TruncateNoteValue(ship.FirstName, 24)
                        : "first name " + from + " → " + TruncateNoteValue(ship.FirstName, 24));
                }
                contact.ContactFirstName = ship.FirstName.Trim();
            }

            if (!string.IsNullOrWhiteSpace(ship.LastName) && !NormEquals(contact.ContactLastName, ship.LastName))
            {
                if (changeParts != null)
                {
                    string from = TruncateNoteValue(contact.ContactLastName, 24);
                    changeParts.Add(string.IsNullOrEmpty(from)
                        ? "last name → " + TruncateNoteValue(ship.LastName, 24)
                        : "last name " + from + " → " + TruncateNoteValue(ship.LastName, 24));
                }
                contact.ContactLastName = ship.LastName.Trim();
            }
        }

        private string ResolveCompanyNameMode(string modeOverride)
        {
            if (!string.IsNullOrWhiteSpace(modeOverride))
                return WooCommerceSettingsManager.NormalizeCompanyNameMode(modeOverride);
            return WooCommerceSettingsManager.NormalizeCompanyNameMode(
                _settingsManager.GetSettings()?.ImportCompanyNameMode);
        }

        private bool IsUpdateCompanyNameMode(string mode = null)
        {
            return string.Equals(
                ResolveCompanyNameMode(mode),
                "UpdateName",
                StringComparison.OrdinalIgnoreCase);
        }

        private string ResolveCareOfCompany(Contact contact, WooOrderDto order, WooAddressDto ship, string companyNameMode = null)
        {
            if (IsUpdateCompanyNameMode(companyNameMode))
                return null;

            string wooCompany = FirstNonEmpty(ship?.Company, order?.Billing?.Company);
            if (string.IsNullOrWhiteSpace(wooCompany))
                return null;
            if (NormEquals(contact?.CompanyName, wooCompany))
                return null;
            return wooCompany.Trim();
        }

        private static bool BillingAlreadyHasCareOf(string billingAddress, string company)
        {
            if (string.IsNullOrWhiteSpace(billingAddress) || string.IsNullOrWhiteSpace(company))
                return false;
            string needle = "c/o " + company.Trim();
            return billingAddress.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private string GetContactAreaName(Contact contact)
        {
            if (contact?.AreaID == null || contact.AreaID.Value <= 0)
                return null;
            return _areasRepo.GetAreaName(contact.AreaID.Value);
        }

        /// <summary>
        /// True when Woo shipping is a different place than the stored contact address
        /// (postcode or formatted billing address).
        /// </summary>
        private bool IsShippingAddressMoved(Contact contact, WooOrderDto order, WooAddressDto ship, string wooAreaName)
        {
            if (contact == null || ship == null)
                return false;

            WooImportAddressConfig config = AddressConfig;
            string contactAreaName = GetContactAreaName(contact);
            string careOf = ResolveCareOfCompany(contact, order, ship, null);
            bool addressMatches = WooImportAddressHelper.BillingAddressesMatch(
                contact.BillingAddress, ship, config, contactAreaName, wooAreaName, careOf);

            string wooPostcode = NormalizePostcode(ship.Postcode);
            string oldPost = (contact.PostalCode ?? string.Empty).Trim();
            bool postcodeDiff = !string.IsNullOrWhiteSpace(oldPost)
                && !string.IsNullOrWhiteSpace(wooPostcode)
                && !NormEquals(oldPost, wooPostcode);
            bool postcodeFilled = string.IsNullOrWhiteSpace(oldPost) && !string.IsNullOrWhiteSpace(wooPostcode);
            return !addressMatches || postcodeDiff || postcodeFilled;
        }

        /// <summary>
        /// Use the Woo-resolved area when the contact has none, or the shipping address
        /// has actually moved to a different area. Keep a staff-set area if the address
        /// is unchanged (postcode default can differ from the chosen suburb area).
        /// </summary>
        private static bool ShouldAdoptWooArea(Contact contact, int? wooAreaId, bool addressMoved)
        {
            if (!wooAreaId.HasValue || wooAreaId.Value <= 0)
                return false;
            if (contact == null || !contact.AreaID.HasValue || contact.AreaID.Value <= 0)
                return true;
            if (contact.AreaID.Value == wooAreaId.Value)
                return false;
            return addressMoved;
        }

        private void ApplyAreaAndDeliveryDefaults(
            Contact contact,
            WooOrderDto order,
            WooAreaResolveResult areaResult,
            bool addressMoved,
            List<string> changeParts)
        {
            if (contact == null)
                return;

            bool wooIsCollect = IsWooOrderCollect(order);
            int? wooAreaId = areaResult?.AreaID;
            string wooAreaName = areaResult?.AreaName;
            bool adoptedArea = false;

            if (ShouldAdoptWooArea(contact, wooAreaId, addressMoved))
            {
                string fromName = GetContactAreaName(contact);
                int fromId = contact.AreaID.GetValueOrDefault();
                contact.AreaID = wooAreaId;
                adoptedArea = true;
                string toName = string.IsNullOrWhiteSpace(wooAreaName)
                    ? ("#" + wooAreaId.Value.ToString(CultureInfo.InvariantCulture))
                    : wooAreaName.Trim();
                string fromLabel = string.IsNullOrWhiteSpace(fromName)
                    ? (fromId > 0 ? "#" + fromId.ToString(CultureInfo.InvariantCulture) : string.Empty)
                    : fromName;
                if (changeParts != null)
                {
                    changeParts.Add(string.IsNullOrWhiteSpace(fromLabel)
                        ? "area → " + toName
                        : "area " + fromLabel + " → " + toName);
                }
                AppLogger.WriteLog(SystemConstants.LogTypes.Woo, MessageProvider.Format(
                    MessageKeys.WooCommerce.ImportDatesAreaMoved,
                    string.IsNullOrWhiteSpace(fromLabel) ? "(none)" : fromLabel,
                    fromId,
                    toName,
                    wooAreaId.Value));
            }

            if (wooIsCollect)
                return;

            int? areaForDriver = contact.AreaID;
            if (!areaForDriver.HasValue || areaForDriver.Value <= 0)
                areaForDriver = wooAreaId;
            int deliveryId = ResolveNonCollectDeliveryPersonId(areaForDriver, areaResult);
            if (deliveryId <= 0 || IsCollectionDeliveryPerson(deliveryId))
                return;

            bool wasCollect = IsCollectionDeliveryPerson(contact.PreferredAgentID);
            bool areaNeedsDriver = adoptedArea
                && (!contact.PreferredAgentID.HasValue
                    || contact.PreferredAgentID.Value <= 0
                    || contact.PreferredAgentID.Value != deliveryId);

            if (!wasCollect && !areaNeedsDriver)
                return;
            if (contact.PreferredAgentID.GetValueOrDefault() == deliveryId)
                return;

            string fromPerson = PersonLabel(contact.PreferredAgentID);
            contact.PreferredAgentID = deliveryId;
            string toPerson = PersonLabel(deliveryId);
            if (changeParts != null)
                changeParts.Add("delivery by " + fromPerson + " → " + toPerson);
            if (wasCollect)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Woo, MessageProvider.Format(
                    MessageKeys.WooCommerce.ImportAgentCollectToDelivery, toPerson));
            }
        }

        private static string GetWooShippingMethodTitle(WooOrderDto order)
        {
            return order?.ShippingLines?.FirstOrDefault()?.MethodTitle ?? string.Empty;
        }

        private bool IsWooOrderCollect(WooOrderDto order)
        {
            string title = GetWooShippingMethodTitle(order);
            int? mapped = _areaManager.ResolveDeliveryPersonForShippingMethod(title);
            return IsWooCollectShippingMethod(title, mapped);
        }

        private string PersonLabel(int? personId)
        {
            if (!personId.HasValue || personId.Value <= 0)
                return "none";
            if (personId.Value == SystemConstants.DeliveryConstants.CollectionID)
                return SystemConstants.DeliveryConstants.CollectionIDStr;
            Person person = _personsRepo.GetById(personId.Value);
            if (person == null)
                return "#" + personId.Value.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(person.Abbreviation))
                return person.Abbreviation.Trim();
            if (!string.IsNullOrWhiteSpace(person.PersonName))
                return person.PersonName.Trim();
            return "#" + personId.Value.ToString(CultureInfo.InvariantCulture);
        }

        private void ResolveDeliveryPreview(WooOrderDto order, WooOrderImportPreviewRow preview, WooAddressDto ship)
        {
            Contact matched = null;
            if (preview.MatchedContactId.HasValue && preview.MatchedContactId.Value > 0)
                matched = _contactsRepo.GetById(preview.MatchedContactId.Value);

            WooAreaResolveResult areaResult = _areaManager.ResolveArea(ship.Postcode, ship.Suburb, ship.State);
            bool addressMoved = matched != null
                && IsShippingAddressMoved(matched, order, ship, areaResult?.AreaName);
            bool adoptWoo = ShouldAdoptWooArea(matched, areaResult?.AreaID, addressMoved);

            if (adoptWoo && areaResult?.AreaID != null && areaResult.AreaID.Value > 0)
            {
                preview.ResolvedAreaId = areaResult.AreaID;
                preview.ResolvedAreaName = areaResult.AreaName;
            }
            else if (matched?.AreaID != null && matched.AreaID.Value > 0)
            {
                preview.ResolvedAreaId = matched.AreaID;
                preview.ResolvedAreaName = _areasRepo.GetAreaName(matched.AreaID.Value);
            }
            else if (areaResult != null && areaResult.AreaID.HasValue)
            {
                preview.ResolvedAreaId = areaResult.AreaID;
                preview.ResolvedAreaName = areaResult.AreaName;
            }

            int? mappedShipPerson = _areaManager.ResolveDeliveryPersonForShippingMethod(preview.ShippingMethod);
            if (IsWooCollectShippingMethod(preview.ShippingMethod, mappedShipPerson))
            {
                preview.DeliveryPersonId = ResolveCollectPersonForImport(mappedShipPerson);
                return;
            }

            // Delivery order: area default / SQ — never the contact’s Collect (Cllct) default.
            preview.DeliveryPersonId = ResolveNonCollectDeliveryPersonId(preview.ResolvedAreaId, areaResult);
        }

        private bool IsCollectionDeliveryPerson(int? personId)
        {
            if (!personId.HasValue || personId.Value <= 0)
                return false;
            if (personId.Value == SystemConstants.DeliveryConstants.CollectionID)
                return true;
            return _personsRepo.GetDeliveryType(personId.Value) == DeliveryTypes.Collect;
        }

        /// <summary>Area default driver, or system default — never a Collect (shop) person.</summary>
        private int ResolveNonCollectDeliveryPersonId(int? areaId, WooAreaResolveResult areaResult)
        {
            int? candidate = null;
            if (areaId.HasValue && areaId.Value > 0)
                candidate = _areaManager.ResolveDeliveryPersonForArea(areaId.Value);
            else if (areaResult?.AreaID != null && areaResult.AreaID.Value > 0)
                candidate = _areaManager.ResolveDeliveryPersonForArea(areaResult.AreaID.Value);
            else if (areaResult?.DefaultPreferredAgentID != null && areaResult.DefaultPreferredAgentID.Value > 0)
                candidate = areaResult.DefaultPreferredAgentID;

            if (candidate.HasValue && candidate.Value > 0 && !IsCollectionDeliveryPerson(candidate))
                return candidate.Value;

            int fallback = WooCommerceAreaMappingManager.GetSystemDefaultDeliveryPersonId();
            if (fallback > 0 && !IsCollectionDeliveryPerson(fallback))
                return fallback;

            return candidate ?? fallback;
        }

        private bool IsWooCollectShippingMethod(string methodTitle, int? mappedPersonId)
        {
            if (mappedPersonId.HasValue && IsCollectionDeliveryPerson(mappedPersonId))
                return true;
            if (string.IsNullOrWhiteSpace(methodTitle))
                return false;
            string keywords = _settingsManager.GetImportCollectShippingKeywords();
            foreach (string part in keywords.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string keyword = part.Trim();
                if (keyword.Length == 0)
                    continue;
                if (methodTitle.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static int ResolveCollectPersonForImport(int? mappedPersonId)
        {
            if (mappedPersonId.HasValue && mappedPersonId.Value > 0)
                return mappedPersonId.Value;
            return SystemConstants.DeliveryConstants.CollectionID;
        }

        private void CollectConflicts(WooOrderDto order, WooOrderImportPreviewRow preview, WooAddressDto ship)
        {
            foreach (var line in preview.Lines.Where(l => l.IsUnmappedForNotes))
            {
                string label = string.IsNullOrWhiteSpace(line.Name) ? (line.Sku ?? string.Empty).Trim() : line.Name.Trim();
                if (line.Note != null && line.Note.StartsWith(NoteCategoryNotImported, StringComparison.OrdinalIgnoreCase))
                    preview.Conflicts.Add(line.Note + " — " + label);
                else if (string.IsNullOrWhiteSpace(line.Sku))
                {
                    string wooRef = line.WooProductId > 0
                        ? line.WooProductId.ToString(CultureInfo.InvariantCulture)
                        : "?";
                    preview.Conflicts.Add(MessageProvider.Format(MessageKeys.WooCommerce.ImportSkuMissing, label, wooRef));
                }
                else
                    preview.Conflicts.Add(MessageProvider.Format(MessageKeys.WooCommerce.ImportUnmappedSku, label, line.Sku.Trim()));
            }

            var areaResult = _areaManager.ResolveArea(ship.Postcode, ship.Suburb, ship.State);
            bool matchedContactHasArea = preview.MatchedContactId.HasValue
                && preview.MatchedContactId.Value > 0
                && _contactsRepo.GetById(preview.MatchedContactId.Value)?.AreaID is int matchedAreaId
                && matchedAreaId > 0;

            if (areaResult != null && !matchedContactHasArea)
            {
                if (areaResult.IsAmbiguous)
                    preview.Conflicts.Add("Area: " + (areaResult.Reason ?? "ambiguous postcode"));
                else if (areaResult.UsedDefaultArea)
                    preview.Conflicts.Add("Area: used catch-all — " + (areaResult.Reason ?? string.Empty));
            }

            if (preview.AlreadyImported)
                preview.Conflicts.Add(
                    "Order #"
                    + (preview.ExistingTrackerOrderId.HasValue
                        ? preview.ExistingTrackerOrderId.Value.ToString(CultureInfo.InvariantCulture)
                        : "?"));

            if (preview.Lines.Any(LineGoesToOrderNotes) && ResolveImportNotesItemId() <= 0)
                preview.Conflicts.Add("Notes SKUs will go to order notes, but no Notes item is configured (Woo Mapping → Mappings).");

            if (!preview.UseZzName)
            {
                if (!string.IsNullOrWhiteSpace(preview.ContactEmailConflict))
                    preview.Conflicts.Add(preview.ContactEmailConflict);

                if (preview.MatchedContactId.HasValue
                    && preview.MatchedContactId.Value > 0)
                {
                    DateTime orderDate = TimeZoneUtils.Now().Date;
                    ImportScheduleDecision schedule = ResolveImportScheduleDates(
                        preview.MatchedContactId.Value, orderDate, preview);
                    DateTime deliveryDate = schedule.DeliveryDate;
                    var probe = new OrderHeaderData
                    {
                        CustomerID = preview.MatchedContactId.Value,
                        RequiredByDate = deliveryDate
                    };
                    int? dup = _orderManager.FindExistingOrderForHeader(probe);
                    if (dup.HasValue && dup.Value > 0
                        && (!preview.ExistingTrackerOrderId.HasValue || preview.ExistingTrackerOrderId.Value != dup.Value))
                    {
                        preview.Conflicts.Add("An order already exists for this contact on delivery date "
                            + deliveryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                    }
                }
            }

            foreach (string c in preview.Conflicts)
            {
                if (!preview.Warnings.Contains(c))
                    preview.Warnings.Add(c);
            }
        }

        public List<WooPaymentMethodMap> GetPaymentMethodMaps()
        {
            return _paymentMapRepo.GetAllOrdered();
        }

        public void SavePaymentMethodMaps(IList<WooPaymentMethodMap> maps, string updatedBy)
        {
            if (maps == null)
                return;
            foreach (var map in maps)
            {
                if (map == null || string.IsNullOrWhiteSpace(map.MethodMatch))
                    continue;
                if (map.MapID > 0)
                    _paymentMapRepo.UpdateMap(map, updatedBy);
                else
                    _paymentMapRepo.InsertMap(map, updatedBy);
            }
        }

        public void DeletePaymentMethodMap(int mapId, string updatedBy)
        {
            if (mapId > 0)
                _paymentMapRepo.DeleteMap(mapId);
        }

        public List<WooOrderImportConflictRow> GetImportConflicts(int maxRows = 200)
        {
            return _wooOrderRepo.GetOrdersWithConflicts(maxRows);
        }

        /// <summary>Re-checks stored import conflicts against live Woo and current maps.</summary>
        public int ReconcileStoredImportConflicts(string updatedBy)
        {
            if (!_settingsManager.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out _))
                return 0;

            ClearPreviewContext();
            EnsurePreviewContext();
            int changed = 0;
            foreach (var row in _wooOrderRepo.GetOrdersWithConflicts())
            {
                if (row == null || row.OrderID <= 0)
                    continue;
                WooOrderInfo info = _wooOrderRepo.GetByTrackerOrderId(row.OrderID);
                if (info == null || info.WooOrderId <= 0)
                    continue;
                try
                {
                    WooOrderDto order = _api.GetOrder(creds, info.WooOrderId);
                    if (order == null)
                        continue;
                    WooOrderImportPreviewRow preview = BuildPreview(order);
                    string conflictText = preview?.Conflicts != null && preview.Conflicts.Count > 0
                        ? string.Join("; ", preview.Conflicts)
                        : null;
                    string before = (info.ImportConflicts ?? string.Empty).Trim();
                    string after = (conflictText ?? string.Empty).Trim();
                    if (string.Equals(before, after, StringComparison.Ordinal))
                        continue;
                    info.ImportConflicts = string.IsNullOrWhiteSpace(after) ? null : after;
                    _wooOrderRepo.Upsert(info);
                    changed++;
                }
                catch (Exception ex)
                {
                    AppLogger.WriteLog("woo", "Reconcile import conflicts order " + row.OrderID + ": " + ex.Message, updatedBy);
                }
            }
            return changed;
        }

        private int CommitOrder(WooOrderDto order, WooOrderImportPreviewRow preview, int? existingOrderId, string updatedBy)
        {
            WooAddressDto ship = order.Shipping ?? new WooAddressDto();
            long contactId = ResolveContactId(order, preview, ship, updatedBy, out bool contactCreated);
            if (contactId <= 0)
                return 0;

            // Contact update may have run in ResolveContactId; re-apply delivery driver after shipping is known.
            ResolveDeliveryPreview(order, preview, ship);

            DateTime orderDate;
            DateTime prepDate;
            DateTime deliveryDate;
            ImportScheduleDecision schedule;
            if (existingOrderId.HasValue && existingOrderId.Value > 0)
            {
                // Refreshing: keep existing schedule dates; only replace lines/notes.
                var existingHeader = _ordersRepo.GetOrderHeaderByOrderId(existingOrderId.Value);
                if (existingHeader != null)
                {
                    orderDate = existingHeader.OrderDate.Date;
                    prepDate = existingHeader.PrepDate.Date;
                    deliveryDate = existingHeader.RequiredByDate.Date;
                    schedule = ImportScheduleDecision.KeptExisting(prepDate, deliveryDate);
                }
                else
                {
                    orderDate = TimeZoneUtils.Now().Date;
                    schedule = ResolveImportScheduleDates(contactId, orderDate, preview);
                    prepDate = schedule.PrepDate;
                    deliveryDate = schedule.DeliveryDate;
                }
            }
            else
            {
                // New import: OrderDate = today; prep from area prep days; delivery/dispatch
                // from the area's website promise when one matches (e.g. Cape Town Friday).
                orderDate = TimeZoneUtils.Now().Date;
                schedule = ResolveImportScheduleDates(contactId, orderDate, preview);
                prepDate = schedule.PrepDate;
                deliveryDate = schedule.DeliveryDate;
            }

            var header = new OrderHeaderData
            {
                CustomerID = contactId,
                OrderDate = orderDate,
                PrepDate = prepDate,
                RequiredByDate = deliveryDate,
                ToBeDeliveredBy = preview.DeliveryPersonId ?? WooCommerceAreaMappingManager.GetSystemDefaultDeliveryPersonId(),
                Confirmed = order.DatePaid.HasValue
                    || string.Equals(order.Status, "processing", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(order.Status, "completed", StringComparison.OrdinalIgnoreCase),
                PurchaseOrder = preview.WooOrderNumber,
                Notes = BuildOrderNotes(order, preview, ship,
                    existingOrderId.HasValue && existingOrderId.Value > 0,
                    contactCreated),
                WalkInAreaID = preview.UseZzName && preview.ResolvedAreaId.HasValue && preview.ResolvedAreaId.Value > 0
                    ? preview.ResolvedAreaId
                    : (int?)null
            };

            string conflictText = preview.Conflicts != null && preview.Conflicts.Count > 0
                ? string.Join("; ", preview.Conflicts)
                : string.Empty;
            if (!string.IsNullOrWhiteSpace(conflictText))
            {
                header.Notes = (header.Notes ?? string.Empty).Trim();
                if (header.Notes.Length > 0)
                    header.Notes += " | ";
                header.Notes += "Conflict: " + conflictText;
            }
            if (preview.UseZzName
                && !IsWooCollectShippingMethod(preview.ShippingMethod, preview.DeliveryPersonId))
            {
                string person = FirstNonEmpty(preview.ContactDisplayName, GetWooContactName(order, ship), "Guest");
                ContactDeliverToAddress match = ZzNameDeliverTo.FindMatch(
                    (int)SystemConstants.CustomerConstants.SundryCustomerID, person, ship.FormattedAddress);
                if (match == null)
                {
                    var alt = new ContactDeliverToAddress
                    {
                        ContactID = (int)SystemConstants.CustomerConstants.SundryCustomerID,
                        Label = person,
                        DeliverToPerson = person,
                        AddressKind = AlternativeAddressKind.Sundry,
                        Address1 = NullIfEmpty(ship.Address1),
                        Address2 = NullIfEmpty(ship.Address2),
                        Address3 = NullIfEmpty(ship.City),
                        PostalCode = NullIfEmpty(ship.Postcode),
                        StateOrProvince = NullIfEmpty(ship.State),
                        AreaID = preview.ResolvedAreaId,
                        ToBeDeliveredByID = preview.DeliveryPersonId,
                        CellNumber = NullIfEmpty(ship.Phone),
                        Enabled = true
                    };
                    int altId = ZzNameDeliverTo.Save(alt, updatedBy);
                    if (altId > 0)
                    {
                        header.DeliverToAddressID = altId;
                        TryEnsureDeliverToGps(altId, updatedBy);
                    }
                }
                else
                {
                    header.DeliverToAddressID = match.DeliverToAddressID;
                    if (!match.HasGpsPoint)
                        TryEnsureDeliverToGps(match.DeliverToAddressID, updatedBy);
                }

                if (header.DeliverToAddressID.GetValueOrDefault() > 0)
                    ZzNameDeliverTo.TouchLastUsed(header.DeliverToAddressID.Value);
            }

            int orderId;
            if (existingOrderId.HasValue && existingOrderId.Value > 0)
            {
                orderId = existingOrderId.Value;
                header.OrderID = orderId;
                if (!_orderManager.UpdateOrderHeader(orderId, header))
                    return 0;
                _ordersRepo.DeleteLinesForOrder(orderId);
            }
            else
            {
                var ensure = _orderManager.EnsureOrderHeader(header, forceNewOrder: true);
                if (ensure.OrderId <= 0)
                    throw new InvalidOperationException(ensure.Error ?? "Could not create order header.");
                orderId = ensure.OrderId;
            }

            bool inferPackagingFromPriorOrders = ShouldInferPackagingFromPriorOrders(preview, contactId);
            var packagingNoteLines = new List<string>();
            var packagingLogLines = new List<string>();

            foreach (var line in preview.Lines)
            {
                if (!line.CanImport)
                    continue;
                if (string.Equals(line.MapType, "Notes", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!line.TrackerItemId.HasValue || line.TrackerItemId.Value <= 0)
                    continue;

                _mappingManager.EnsureItemEnabled(line.TrackerItemId.Value, updatedBy);

                int packagingId = line.PackagingId ?? 0;
                if (inferPackagingFromPriorOrders
                    && packagingId <= 0
                    && !line.SuppressPriorPackagingInfer)
                {
                    string inferredNote;
                    string inferredLog;
                    packagingId = TryInferPackagingFromPriorOrder(
                        contactId,
                        line,
                        orderId,
                        out inferredNote,
                        out inferredLog);
                    if (packagingId > 0)
                    {
                        line.PackagingId = packagingId;
                        if (!string.IsNullOrWhiteSpace(inferredNote))
                            packagingNoteLines.Add(inferredNote);
                        if (!string.IsNullOrWhiteSpace(inferredLog))
                            packagingLogLines.Add(inferredLog);
                    }
                }

                int prepTypeId = line.PrepTypeId ?? 0;
                var add = _orderManager.AddOrderLineToOrder(
                    orderId,
                    line.TrackerItemId.Value,
                    line.TrackerQty,
                    packagingId,
                    prepTypeId);
                if (!string.IsNullOrEmpty(add.Error))
                    throw new InvalidOperationException(add.Error);
            }

            TryAddNotesItemLine(orderId, preview);

            if (packagingNoteLines.Count > 0)
            {
                header.Notes = (header.Notes ?? string.Empty).Trim();
                if (header.Notes.Length > 0)
                    header.Notes += " | ";
                header.Notes += string.Join("; ", packagingNoteLines);
                header.OrderID = orderId;
                _orderManager.UpdateOrderHeader(orderId, header);
            }

            _wooOrderRepo.Upsert(new WooOrderInfo
            {
                OrderID = orderId,
                WooOrderId = order.Id,
                WooOrderNumber = preview.WooOrderNumber,
                WooStatus = order.Status,
                PaymentMethod = order.PaymentMethodTitle ?? order.PaymentMethod,
                PaymentStatus = order.Status,
                PaymentPaid = order.DatePaid.HasValue,
                LastSyncedUtc = DateTime.UtcNow,
                RawSnapshotJson = order.RawJson,
                ImportConflicts = conflictText
            });

            AppLogger.WriteLog("woo",
                string.Format(CultureInfo.InvariantCulture, "Imported Woo #{0} → Order #{1}", preview.WooOrderNumber, orderId)
                + (packagingLogLines.Count > 0 ? "; " + string.Join("; ", packagingLogLines) : string.Empty),
                updatedBy);
            WooCommerceUserLog.Write(
                string.Format(CultureInfo.InvariantCulture, "Imported Woo #{0}", preview.WooOrderNumber),
                "Tracker order #" + orderId
                + (packagingLogLines.Count > 0 ? "; " + string.Join("; ", packagingLogLines) : string.Empty),
                updatedBy);

            bool isUpdate = existingOrderId.HasValue && existingOrderId.Value > 0;
            LogWooImportToOrdersLog(orderId, contactId, order, preview, isUpdate, prepDate, deliveryDate, schedule, updatedBy);
            WriteImportDateLogicLog(preview, contactId, schedule, updatedBy);

            if (!isUpdate && contactId > 0 && contactId != SystemConstants.CustomerConstants.SundryCustomerID)
            {
                try
                {
                    string email = FirstNonEmpty(order.Billing?.Email, order.Shipping?.Email, ship.Email);
                    long wooCustomerId = order.CustomerId;
                    new QuaffeeLoversMembershipManager().TryAfterOrderImported(
                        (int)contactId, email, wooCustomerId, updatedBy);
                }
                catch (Exception ex)
                {
                    AppLogger.WriteLog("woo",
                        "Quaffee Lovers check after import failed for contact " + contactId + ": " + ex.Message,
                        updatedBy);
                }
            }

            return orderId;
        }

        /// <summary>
        /// orders.log line for a Woo import create/update. AppLogger prefixes the user.
        /// </summary>
        private void LogWooImportToOrdersLog(
            int orderId,
            long contactId,
            WooOrderDto order,
            WooOrderImportPreviewRow preview,
            bool isUpdate,
            DateTime prepDate,
            DateTime deliveryDate,
            ImportScheduleDecision schedule,
            string updatedBy)
        {
            try
            {
                string company = contactId > 0
                    ? (_contactsRepo.GetContactNameById((int)contactId) ?? string.Empty)
                    : string.Empty;
                string contactPart = contactId > 0
                    ? (string.IsNullOrWhiteSpace(company)
                        ? "Customer #" + contactId.ToString(CultureInfo.InvariantCulture)
                        : "Customer " + company + " (#" + contactId.ToString(CultureInfo.InvariantCulture) + ")")
                    : "Customer (none)";

                string wooNumber = preview != null ? preview.WooOrderNumber : null;
                if (string.IsNullOrWhiteSpace(wooNumber) && order != null)
                    wooNumber = order.Number;
                if (string.IsNullOrWhiteSpace(wooNumber) && order != null && order.Id > 0)
                    wooNumber = order.Id.ToString(CultureInfo.InvariantCulture);
                if (string.IsNullOrWhiteSpace(wooNumber))
                    wooNumber = "(unknown)";

                long wooId = 0;
                if (order != null && order.Id > 0)
                    wooId = order.Id;
                else if (preview != null && preview.WooOrderId > 0)
                    wooId = preview.WooOrderId;

                string action = isUpdate ? "Updated from Woo import" : "Added by Woo import";
                var details = new List<string>
                {
                    "Woo order #" + wooNumber.Trim()
                };
                if (wooId > 0)
                    details[0] += " (Woo id " + wooId.ToString(CultureInfo.InvariantCulture) + ")";
                details.Add("Prep " + prepDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                details.Add("Delivery " + deliveryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                if (schedule != null && !string.IsNullOrWhiteSpace(schedule.Summary))
                    details.Add(schedule.Summary);
                string lines = SummarizeImportedLinesForLog(preview);
                if (!string.IsNullOrWhiteSpace(lines))
                    details.Add("Lines " + lines);

                AppLogger.WriteLog(
                    SystemConstants.LogTypes.Orders,
                    "Order " + orderId.ToString(CultureInfo.InvariantCulture)
                    + " | " + contactPart
                    + " | " + action
                    + " | " + string.Join("; ", details),
                    updatedBy);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog("woo", "orders.log Woo import line failed: " + ex.Message, updatedBy);
            }
        }

        private static string SummarizeImportedLinesForLog(WooOrderImportPreviewRow preview)
        {
            if (preview?.Lines == null || preview.Lines.Count == 0)
                return string.Empty;
            var parts = new List<string>();
            foreach (var line in preview.Lines.Where(l => l != null && l.CanImport))
            {
                if (line.TrackerItemId.HasValue && line.TrackerItemId.Value > 0)
                {
                    string sku = (line.TrackerSku ?? line.Sku ?? string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(sku))
                        sku = "item " + line.TrackerItemId.Value.ToString(CultureInfo.InvariantCulture);
                    parts.Add(string.Format(CultureInfo.InvariantCulture, "{0}× {1}", line.TrackerQty, sku));
                }
                else if (line.IsUnmappedForNotes
                    || string.Equals(line.MapType, "Notes", StringComparison.OrdinalIgnoreCase))
                {
                    string label = string.IsNullOrWhiteSpace(line.Name) ? (line.Sku ?? "notes") : line.Name;
                    parts.Add(string.Format(CultureInfo.InvariantCulture, "{0}× notes ({1})", line.WooQty, label));
                }
            }
            return parts.Count > 0 ? string.Join(", ", parts) : string.Empty;
        }

        private static bool LineGoesToOrderNotes(WooOrderLinePreview line)
        {
            if (line == null || !line.CanImport)
                return false;
            return line.IsUnmappedForNotes
                || string.Equals(line.MapType, "Notes", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// When SKUs are written to order notes, also add the configured Tracker Notes item
        /// so Order Detail / emails treat the header notes as a notes line.
        /// </summary>
        private void TryAddNotesItemLine(int orderId, WooOrderImportPreviewRow preview)
        {
            if (orderId <= 0 || preview == null)
                return;
            if (!preview.Lines.Any(LineGoesToOrderNotes))
                return;

            int notesItemId = ResolveImportNotesItemId();
            if (notesItemId <= 0)
                return;

            if (preview.Lines.Any(l => l.TrackerItemId.HasValue && l.TrackerItemId.Value == notesItemId))
                return;

            var add = _orderManager.AddOrderLineToOrder(orderId, notesItemId, 1, 0);
            if (!string.IsNullOrEmpty(add.Error))
            {
                AppLogger.WriteLog("woo",
                    "Notes item line skipped for order " + orderId + ": " + add.Error);
            }
        }

        private int ResolveImportNotesItemId()
        {
            var settings = _settingsManager.GetSettings();
            int configured = settings?.ImportNotesItemID ?? 0;
            if (configured > 0 && _itemsRepo.GetById(configured) != null)
                return configured;

            int legacyId = SystemConstants.ItemConstants.NoteItemTimeID;
            if (legacyId > 0 && _itemsRepo.GetById(legacyId) != null)
                return legacyId;

            var byName = _itemsRepo.FindFirstByDescription("Notes");
            return byName != null && byName.ItemID > 0 ? byName.ItemID : 0;
        }

        private static bool ShouldInferPackagingFromPriorOrders(WooOrderImportPreviewRow preview, long contactId)
        {
            if (preview == null || preview.UseZzName || preview.IsNewContact)
                return false;
            if (contactId <= 0 || contactId == SystemConstants.CustomerConstants.SundryCustomerID)
                return false;
            return true;
        }

        private int TryInferPackagingFromPriorOrder(
            long contactId,
            WooOrderLinePreview line,
            int currentOrderId,
            out string orderNote,
            out string logDetail)
        {
            orderNote = null;
            logDetail = null;
            if (line == null || !line.TrackerItemId.HasValue || line.TrackerItemId.Value <= 0)
                return 0;

            int sortOrder = _itemsRepo.GetItemSortOrder(line.TrackerItemId.Value);
            if (sortOrder <= 0)
                return 0;

            PriorOrderPackagingHint hint = _ordersRepo.GetRecentPackagingForContactSortGroup(
                contactId,
                sortOrder,
                currentOrderId);
            if (hint == null || hint.PackagingId <= 0)
                return 0;

            string packLabel = GetPackagingLabel(hint.PackagingId);
            string lineSku = !string.IsNullOrWhiteSpace(line.TrackerSku)
                ? line.TrackerSku
                : (!string.IsNullOrWhiteSpace(line.Sku) ? line.Sku : line.Name);
            string sourceItem = !string.IsNullOrWhiteSpace(hint.SourceItemSku)
                ? hint.SourceItemSku.Trim()
                : (hint.SourceItemDesc ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(sourceItem))
                sourceItem = "item #" + hint.SourceItemId.ToString(CultureInfo.InvariantCulture);

            orderNote = string.Format(CultureInfo.InvariantCulture,
                "Packaging for {0}: {1} (from order #{2}, same sort group as {3})",
                lineSku ?? "line",
                packLabel,
                hint.SourceOrderId,
                sourceItem);

            logDetail = string.Format(CultureInfo.InvariantCulture,
                "packaging for {0} from order #{1} ({2})",
                lineSku ?? "line",
                hint.SourceOrderId,
                packLabel);

            return hint.PackagingId;
        }

        /// <summary>
        /// OrderDate = today. Delivery/dispatch from the area's website promise when a window matches
        /// (Cape Town Friday, courier next-workday, etc.). Prep from AreaPrepDays for that delivery.
        /// Walk-in / ZZName uses the Woo-resolved area, not the sundry contact.
        /// </summary>
        private ImportScheduleDecision ResolveImportScheduleDates(
            long contactId,
            DateTime orderDate,
            WooOrderImportPreviewRow preview)
        {
            var decision = new ImportScheduleDecision();
            DateTime today = orderDate.Date;
            decision.PrepDate = today;
            decision.DeliveryDate = today;

            try
            {
                Contact contact = contactId > 0 ? _contactsRepo.GetById((int)contactId) : null;
                int? areaId = null;
                string areaSource = null;

                if (preview?.ResolvedAreaId != null && preview.ResolvedAreaId.Value > 0)
                {
                    areaId = preview.ResolvedAreaId.Value;
                    int contactAreaId = contact?.AreaID.GetValueOrDefault() ?? 0;
                    if (preview.UseZzName)
                        areaSource = "Woo shipping (walk-in)";
                    else if (contactAreaId > 0 && contactAreaId != areaId.Value)
                        areaSource = "Woo shipping (address moved)";
                    else if (contactAreaId > 0)
                        areaSource = "contact";
                    else
                        areaSource = "Woo shipping";
                }
                else if (contact?.AreaID != null && contact.AreaID.Value > 0)
                {
                    areaId = contact.AreaID.Value;
                    areaSource = "contact";
                }

                string areaName = areaId.HasValue
                    ? (FirstNonEmpty(preview?.ResolvedAreaName, _areasRepo.GetAreaName(areaId.Value)) ?? string.Empty)
                    : (preview?.ResolvedAreaName ?? string.Empty);

                if (areaId.HasValue && areaId.Value > 0)
                {
                    decision.Steps.Add(MessageProvider.Format(
                        MessageKeys.WooCommerce.ImportDatesArea,
                        string.IsNullOrWhiteSpace(areaName) ? "(unnamed)" : areaName.Trim(),
                        areaId.Value,
                        areaSource ?? "resolved area"));
                    int previousAreaId = contact?.AreaID.GetValueOrDefault() ?? 0;
                    if (previousAreaId > 0 && previousAreaId != areaId.Value)
                    {
                        decision.Steps.Add(MessageProvider.Format(
                            MessageKeys.WooCommerce.ImportDatesAreaMoved,
                            GetContactAreaName(contact) ?? ("#" + previousAreaId),
                            previousAreaId,
                            string.IsNullOrWhiteSpace(areaName) ? ("#" + areaId.Value) : areaName.Trim(),
                            areaId.Value));
                    }

                    var tools = new TrackerTools();
                    tools.RefreshNextPreparationDateForArea(areaId.Value);

                    List<AreaPrepDays> prepRules = new AreaPrepDaysRepository()
                        .GetAll("AreaID, PrepDayOfWeekID")
                        .Where(r => r != null && r.AreaID == areaId.Value)
                        .ToList();
                    if (prepRules.Count > 0)
                    {
                        decision.Steps.Add(MessageProvider.Format(
                            MessageKeys.WooCommerce.ImportDatesPrepRules,
                            string.Join("; ", prepRules.Select(DescribePrepRule))));
                    }
                    else
                    {
                        decision.Steps.Add(MessageProvider.Get(MessageKeys.WooCommerce.ImportDatesNoPrepRules));
                    }

                    var slotRules = prepRules
                        .Select(r => new PrepRule
                        {
                            PrepDayOfWeekID = (r.PrepDayOfWeekID ?? 0) >= 1 && (r.PrepDayOfWeekID ?? 0) <= 7
                                ? (r.PrepDayOfWeekID.Value - 1)
                                : (r.PrepDayOfWeekID ?? 0),
                            DeliveryDelayDays = r.DeliveryDelayDays ?? 0
                        })
                        .ToList();
                    DateTime orderedForSlot = TimeZoneUtils.Now();
                    if (AreaPrepSlot.TryNext(slotRules, orderedForSlot, out DateTime slotPrep, out DateTime slotDelivery))
                    {
                        decision.PrepDate = slotPrep.Date;
                        decision.DeliveryDate = slotDelivery.Date;
                        if (decision.PrepDate < today)
                            decision.PrepDate = today <= decision.DeliveryDate ? today : decision.DeliveryDate;
                        decision.Summary = MessageProvider.Format(
                            MessageKeys.WooCommerce.ImportDatesPrepSlot,
                            AreaPrepSlot.CutoffHour,
                            decision.PrepDate, FormatWeekday(decision.PrepDate),
                            decision.DeliveryDate, FormatWeekday(decision.DeliveryDate));
                        decision.Steps.Add(decision.Summary);
                        return decision;
                    }

                    DateTime calendarDelivery = today;
                    DateTime calendarPrep = tools.GetNextPreparationDateByAreaID(areaId.Value, ref calendarDelivery);
                    bool calendarOk = calendarPrep > DateTime.MinValue && calendarDelivery > DateTime.MinValue;
                    if (calendarOk)
                    {
                        decision.Steps.Add(MessageProvider.Format(
                            MessageKeys.WooCommerce.ImportDatesAreaCalendar,
                            calendarPrep, FormatWeekday(calendarPrep),
                            calendarDelivery, FormatWeekday(calendarDelivery)));
                    }
                    else
                    {
                        decision.Steps.Add(MessageProvider.Get(MessageKeys.WooCommerce.ImportDatesNoAreaCalendar));
                    }

                    DateTime orderedAt = TimeZoneUtils.Now();
                    DeliveryPromiseResult promise = new DeliveryPromiseManager().GetPromisedDate(
                        areaId, orderedAt, areaName);
                    bool promiseSkipped = false;
                    if (promise.FoundRule && promise.PromisedDate.HasValue)
                    {
                        string notes = string.IsNullOrWhiteSpace(promise.Notes)
                            ? string.Empty
                            : " — " + promise.Notes.Trim();
                        string kind = string.IsNullOrWhiteSpace(promise.PromiseKind)
                            ? "delivery"
                            : promise.PromiseKind.Trim().ToLowerInvariant();
                        decision.Steps.Add(MessageProvider.Format(
                            MessageKeys.WooCommerce.ImportDatesPromise,
                            kind,
                            promise.PromisedDate.Value,
                            FormatWeekday(promise.PromisedDate.Value),
                            notes));

                        if (prepRules.Count > 0 && !PromiseMatchesAreaDeliveryDay(prepRules, promise.PromisedDate.Value))
                        {
                            promiseSkipped = true;
                            decision.Steps.Add(MessageProvider.Format(
                                MessageKeys.WooCommerce.ImportDatesPromiseNotAreaDay,
                                promise.PromisedDate.Value,
                                FormatWeekday(promise.PromisedDate.Value)));
                        }
                        else
                        {
                        decision.DeliveryDate = promise.PromisedDate.Value.Date;
                        decision.PrepDate = tools.CalculatePrepDateForAreaDelivery(areaId.Value, decision.DeliveryDate);
                        if (decision.PrepDate > decision.DeliveryDate)
                            decision.PrepDate = decision.DeliveryDate;
                        if (decision.PrepDate < today)
                            decision.PrepDate = today <= decision.DeliveryDate ? today : decision.DeliveryDate;

                        decision.Summary = MessageProvider.Format(
                            MessageKeys.WooCommerce.ImportDatesChosenPromise,
                            decision.DeliveryDate, FormatWeekday(decision.DeliveryDate),
                            decision.PrepDate, FormatWeekday(decision.PrepDate));
                        decision.Steps.Add(decision.Summary);
                        return decision;
                        }
                    }

                    if (!promiseSkipped)
                    {
                        decision.Steps.Add(MessageProvider.Format(
                            MessageKeys.WooCommerce.ImportDatesNoPromise, orderedAt));
                    }

                    if (calendarOk)
                    {
                        decision.PrepDate = calendarPrep.Date;
                        decision.DeliveryDate = calendarDelivery.Date;
                        decision.Summary = MessageProvider.Format(
                            MessageKeys.WooCommerce.ImportDatesChosenCalendar,
                            decision.PrepDate, FormatWeekday(decision.PrepDate),
                            decision.DeliveryDate, FormatWeekday(decision.DeliveryDate));
                        decision.Steps.Add(decision.Summary);
                        return decision;
                    }
                }
                else
                {
                    decision.Steps.Add(MessageProvider.Get(MessageKeys.WooCommerce.ImportDatesNoArea));
                }

                if (contactId > 0)
                {
                    DateTime delivery = today;
                    DateTime prep = new TrackerTools().GetNextPreparationDateByCustomerID(contactId, ref delivery);
                    if (prep > DateTime.MinValue && delivery > DateTime.MinValue)
                    {
                        decision.PrepDate = prep.Date;
                        decision.DeliveryDate = delivery.Date;
                        decision.Summary = MessageProvider.Format(
                            MessageKeys.WooCommerce.ImportDatesContactFallback,
                            decision.PrepDate, FormatWeekday(decision.PrepDate),
                            decision.DeliveryDate, FormatWeekday(decision.DeliveryDate));
                        decision.Steps.Add(decision.Summary);
                        return decision;
                    }
                }
            }
            catch (Exception ex)
            {
                decision.Steps.Add(MessageProvider.Format(
                    MessageKeys.WooCommerce.ImportDatesException, ex.Message));
                AppLogger.WriteLog(SystemConstants.LogTypes.Woo,
                    "ResolveImportScheduleDates: " + ex.Message);
            }

            var fallback = _orderManager.CalculateOrderDates(today);
            decision.PrepDate = fallback.PrepDate.Date;
            decision.DeliveryDate = fallback.deliveryDate.Date;
            decision.Summary = MessageProvider.Format(
                MessageKeys.WooCommerce.ImportDatesFallback,
                decision.PrepDate, FormatWeekday(decision.PrepDate),
                decision.DeliveryDate, FormatWeekday(decision.DeliveryDate));
            decision.Steps.Add(decision.Summary);
            return decision;
        }

        private static void WriteImportDateLogicLog(
            WooOrderImportPreviewRow preview,
            long contactId,
            ImportScheduleDecision schedule,
            string updatedBy)
        {
            if (schedule == null)
                return;
            try
            {
                string wooNumber = preview != null ? preview.WooOrderNumber : null;
                if (string.IsNullOrWhiteSpace(wooNumber))
                    wooNumber = "(unknown)";
                string contactLabel = contactId > 0
                    ? contactId.ToString(CultureInfo.InvariantCulture)
                    : "none";
                var lines = new List<string>
                {
                    MessageProvider.Format(MessageKeys.WooCommerce.ImportDatesHeader, wooNumber, contactLabel)
                };
                if (schedule.Steps != null && schedule.Steps.Count > 0)
                    lines.AddRange(schedule.Steps);
                AppLogger.WriteLog(SystemConstants.LogTypes.Woo, string.Join(" | ", lines), updatedBy);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Woo, "Date logic log failed: " + ex.Message, updatedBy);
            }
        }

        /// <summary>
        /// AreaPrepDaysTbl.PrepDayOfWeekID is 1=Sunday … 7=Saturday. A website promise is only used
        /// when that weekday is one of those delivery days.
        /// </summary>
        private static bool PromiseMatchesAreaDeliveryDay(List<AreaPrepDays> prepRules, DateTime promised)
        {
            int promisedDow = (int)promised.DayOfWeek;
            foreach (AreaPrepDays row in prepRules)
            {
                if (row == null)
                    continue;
                int prepId = row.PrepDayOfWeekID ?? 0;
                if (prepId < 1 || prepId > 7)
                    continue;
                int delay = row.DeliveryDelayDays ?? 0;
                int deliveryDow = ((prepId - 1 + delay) % 7 + 7) % 7;
                if (deliveryDow == promisedDow)
                    return true;
            }
            return false;
        }

        private static string DescribePrepRule(AreaPrepDays row)
        {
            if (row == null)
                return string.Empty;
            string[] names = SystemConstants.DeliveryConstants.PrepDayNamesSundayFirst;
            int prepId = row.PrepDayOfWeekID ?? 0;
            string prepName = prepId >= 1 && prepId < names.Length ? names[prepId] : "?";
            int delay = row.DeliveryDelayDays ?? 0;
            int prepNet = prepId <= 0 ? 0 : prepId - 1;
            int delNet = ((prepNet + delay) % 7 + 7) % 7;
            string delName = names[delNet + 1];
            return string.Format(CultureInfo.InvariantCulture,
                "{0} prep, {1} day delay → {2} delivery",
                prepName, delay, delName);
        }

        private static string FormatWeekday(DateTime date)
        {
            return date.ToString("dddd", CultureInfo.GetCultureInfo("en-GB"));
        }

        private sealed class ImportScheduleDecision
        {
            public DateTime PrepDate { get; set; }
            public DateTime DeliveryDate { get; set; }
            public string Summary { get; set; }
            public List<string> Steps { get; } = new List<string>();

            public static ImportScheduleDecision KeptExisting(DateTime prepDate, DateTime deliveryDate)
            {
                var d = new ImportScheduleDecision
                {
                    PrepDate = prepDate.Date,
                    DeliveryDate = deliveryDate.Date
                };
                d.Summary = MessageProvider.Format(
                    MessageKeys.WooCommerce.ImportDatesKeptExisting, d.PrepDate, d.DeliveryDate);
                d.Steps.Add(d.Summary);
                return d;
            }
        }

        private string GetPackagingLabel(int packagingId)
        {
            if (packagingId <= 0)
                return string.Empty;

            var pack = _packRepo.GetById(packagingId);
            if (pack != null && !string.IsNullOrWhiteSpace(pack.Symbol))
                return pack.Symbol.Trim();
            return _packRepo.GetPackagingDescById(packagingId);
        }

        private long ResolveContactId(WooOrderDto order, WooOrderImportPreviewRow preview, WooAddressDto ship, string updatedBy, out bool contactCreated)
        {
            contactCreated = false;
            _contactCreateBlock = null;
            if (preview.UseZzName)
                return SystemConstants.CustomerConstants.SundryCustomerID;

            Contact contact = FindMatchedContact(order, preview, ship);

            if (contact == null)
            {
                contact = BuildContactFromWoo(order, preview, ship);
                ContactDuplicateSet duplicates = DuplicatesFor(contact);
                if (duplicates.Any)
                {
                    Contact match = duplicates.MergeTarget;
                    string name = match != null && !string.IsNullOrWhiteSpace(match.CompanyName)
                        ? match.CompanyName.Trim()
                        : "contact";
                    int id = match != null ? match.ContactID : 0;
                    _contactCreateBlock = MessageProvider.Format(MessageKeys.ContactDuplicate.WooImportBlocked, name, id);
                    return 0;
                }

                int newId = _contactsRepo.Insert(contact);
                if (newId <= 0)
                    return 0;
                contact.ContactID = newId;
                WooContactBootstrap.EnsureAccInfo(_accInfoRepo, contact, order, newId);
                SendTrackingWelcomeIfNeeded(contact);
                contactCreated = true;
                ContactChangeLogManager.LogSummary(
                    newId,
                    ContactChangeLogManager.SourceWooImport,
                    string.Format(CultureInfo.InvariantCulture, "Created from Woo #{0}.", preview.WooOrderNumber),
                    updatedBy);
                TryEnsureContactGps(newId, updatedBy);
                return newId;
            }

            var areaForDiff = _areaManager.ResolveArea(ship.Postcode, ship.Suburb, ship.State);
            var changeParts = DescribeShippingChanges(contact, order, ship, areaForDiff?.AreaID);
            Contact before = _contactsRepo.GetById(contact.ContactID);
            ApplyWooShippingToContact(contact, order, ship, null);
            ApplyWooPersonNames(contact, ship, null);
            _contactsRepo.Update(contact);
            bool fieldsChanged = ContactChangeLogManager.Diff(before, contact).Count > 0;
            if (changeParts.Count > 0 || fieldsChanged)
            {
                string noteMsg = string.Format(CultureInfo.InvariantCulture,
                    "Updated from Woo #{0}.",
                    preview.WooOrderNumber);
                _contactsRepo.AppendSystemNote(contact.ContactID, noteMsg,
                    source: ContactChangeLogManager.SourceWooImport,
                    changedBy: updatedBy,
                    writeChangeLog: false);
                ContactChangeLogManager.LogDiff(
                    contact.ContactID,
                    before,
                    contact,
                    ContactChangeLogManager.SourceWooImport,
                    noteMsg,
                    updatedBy);
                TryEnsureContactGps(contact.ContactID, updatedBy);
            }
            return contact.ContactID;
        }

        /// <summary>Looks up a GPS point after Woo creates/updates a contact (skipped for courier/collect / no address).</summary>
        private static void TryEnsureContactGps(int contactId, string userName)
        {
            if (contactId <= 0 || contactId == SystemConstants.CustomerConstants.SundryCustomerID)
                return;
            try
            {
                new CustomerLocationManager().EnsureForContact(contactId, userName);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Customers,
                    "Woo import contact GPS: " + ex.Message, userName);
            }
        }

        private static void TryEnsureDeliverToGps(int deliverToAddressId, string userName)
        {
            if (deliverToAddressId <= 0)
                return;
            try
            {
                new CustomerLocationManager().EnsureForDeliverToAddress(deliverToAddressId, userName);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Customers,
                    "Woo import deliver-to GPS: " + ex.Message, userName);
            }
        }

        private Contact BuildContactFromWoo(WooOrderDto order, WooOrderImportPreviewRow preview, WooAddressDto ship)
        {
            string email = FirstNonEmpty(ship.Email, order.Billing?.Email);
            var areaResult = _areaManager.ResolveArea(ship.Postcode, ship.Suburb, ship.State);
            int? mappedShip = _areaManager.ResolveDeliveryPersonForShippingMethod(preview.ShippingMethod);
            int? deliveryPersonId = IsWooCollectShippingMethod(preview.ShippingMethod, mappedShip)
                ? ResolveCollectPersonForImport(mappedShip)
                : ResolveNonCollectDeliveryPersonId(areaResult?.AreaID, areaResult);
            int salesAgentId = PersonDefaults.GetDefaultSalesAgentId();
            string contactName = GetWooContactName(order, ship);

            var contact = new Contact
            {
                ContactFirstName = ship.FirstName ?? string.Empty,
                ContactLastName = ship.LastName ?? string.Empty,
                CompanyName = contactName,
                BillingAddress = WooImportAddressHelper.FormatBillingAddress(ship, AddressConfig, areaResult?.AreaName),
                PostalCode = NormalizePostcode(ship.Postcode),
                StateOrProvince = ship.State ?? string.Empty,
                CountryOrRegion = ship.Country ?? string.Empty,
                EmailAddress = email ?? string.Empty,
                PhoneNumber = WooImportAddressHelper.FormatPhone(
                    FirstNonEmpty(ship.Phone, order.Billing?.Phone) ?? string.Empty,
                    AddressConfig),
                AreaID = areaResult?.AreaID,
                PreferredAgentID = deliveryPersonId,
                SalesAgentID = salesAgentId > 0 ? salesAgentId : (int?)null,
                Enabled = true,
                Notes = string.Format(CultureInfo.InvariantCulture,
                    "{0:yyyy-MM-dd}: Created from Woo #{1}.\n",
                    TimeZoneUtils.Now(),
                    preview.WooOrderNumber)
            };

            WooContactBootstrap.ApplyCoffeePreferences(contact, preview, _itemsRepo);
            WooContactBootstrap.ApplyCapitalization(contact);
            return contact;
        }

        private static void SendTrackingWelcomeIfNeeded(Contact contact)
        {
            try
            {
                new CustomerManager().TrySendTrackingWelcomeEmail(contact);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Email,
                    "Woo tracking welcome: " + ex.Message);
            }
        }

        private int? ResolveDeliveryPersonForArea(WooAreaResolveResult areaResult)
        {
            if (areaResult?.AreaID != null && areaResult.AreaID.Value > 0)
                return _areaManager.ResolveDeliveryPersonForArea(areaResult.AreaID.Value);
            if (areaResult?.DefaultPreferredAgentID != null && areaResult.DefaultPreferredAgentID.Value > 0)
                return areaResult.DefaultPreferredAgentID;
            return WooCommerceAreaMappingManager.GetSystemDefaultDeliveryPersonId();
        }

        private string BuildOrderNotes(WooOrderDto order, WooOrderImportPreviewRow preview, WooAddressDto ship, bool isUpdate, bool contactCreated)
        {
            var orderKeys = WooCommerceSettingsManager.ParseNotePartOrder(
                _settingsManager.GetSettings()?.ImportNotePartOrder);
            var rendered = new List<string>();

            foreach (string key in orderKeys)
            {
                string part = RenderNotePart(key, order, preview, ship, contactCreated);
                if (!string.IsNullOrWhiteSpace(part))
                    rendered.Add(part.Trim());
            }

            return JoinRenderedNoteParts(rendered);
        }

        private string RenderNotePart(
            string key,
            WooOrderDto order,
            WooOrderImportPreviewRow preview,
            WooAddressDto ship,
            bool contactCreated)
        {
            switch ((key ?? string.Empty).Trim())
            {
                case "Name":
                    // Walk-in / ZZName (and gear-only) — name before ':' for delivery sheet.
                    if (preview != null && preview.UseZzName)
                        return BuildZzNameNamePrefix(ship?.Company, ship?.FullName);
                    return null;

                case "Gear":
                {
                    var gear = CollectGearNoteParts(preview);
                    return gear.Count == 0 ? null : string.Join(" ", gear);
                }

                case "Address":
                {
                    return ResolveAddressNotePart(order, preview, ship);
                }

                case "WooPay":
                {
                    string woo = (preview?.WooOrderNumber ?? string.Empty).Trim();
                    string pay = (preview?.PaymentAbbrev ?? string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(woo) && string.IsNullOrWhiteSpace(pay))
                        return null;
                    var sb = new StringBuilder("[#");
                    if (!string.IsNullOrWhiteSpace(woo))
                        sb.Append(woo);
                    if (!string.IsNullOrWhiteSpace(pay))
                    {
                        if (!string.IsNullOrWhiteSpace(woo))
                            sb.Append(": ");
                        sb.Append(pay);
                    }
                    sb.Append(']');
                    return sb.ToString();
                }

                case "Email":
                {
                    // Walk-in identity only — matched contacts already have email on the contact record.
                    if (preview == null || !preview.UseZzName)
                        return null;
                    string email = FirstNonEmpty(ship?.Email, order?.Billing?.Email);
                    return string.IsNullOrWhiteSpace(email) ? null : "[#" + email.Trim() + "#]";
                }

                case "CustomerNote":
                    return string.IsNullOrWhiteSpace(order?.CustomerNote) ? null : order.CustomerNote.Trim();

                case "ContactCreated":
                    return contactCreated ? "Contact created" : null;

                default:
                    return null;
            }
        }

        /// <summary>
        /// ZZName always gets the shipping address in Notes.
        /// Matched contacts: only when Woo address differs by more than 50% from contact billing.
        /// </summary>
        private string ResolveAddressNotePart(WooOrderDto order, WooOrderImportPreviewRow preview, WooAddressDto ship)
        {
            if (ship == null)
                return null;

            string areaName = preview?.ResolvedAreaName;
            string wooAddress = WooImportAddressHelper.FormatBillingAddress(ship, AddressConfig, areaName);
            if (string.IsNullOrWhiteSpace(wooAddress))
            {
                wooAddress = (ship.FormattedAddress ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(wooAddress))
                    return null;
            }

            if (preview != null && preview.UseZzName)
                return wooAddress;

            // New / unmatched contact — address is stored on the contact, not needed in Notes.
            if (preview == null || !preview.MatchedContactId.HasValue || preview.MatchedContactId.Value <= 0)
                return null;

            Contact contact = _contactsRepo.GetById(preview.MatchedContactId.Value);
            if (contact == null)
                return null;

            string contactArea = GetContactAreaName(contact);
            string storedNorm = WooImportAddressHelper.NormalizeStoredBillingAddress(
                contact.BillingAddress, AddressConfig, contactArea ?? areaName);
            string wooNorm = WooImportAddressHelper.NormalizeStoredBillingAddress(
                wooAddress, AddressConfig, areaName ?? contactArea);

            if (!WooImportAddressHelper.AddressesDifferSignificantly(storedNorm, wooNorm, 0.5))
                return null;

            return "Addr differs: " + wooAddress;
        }

        private static string JoinRenderedNoteParts(List<string> parts)
        {
            if (parts == null || parts.Count == 0)
                return string.Empty;

            // Name part ends with ": " — keep it leading without an extra pipe for delivery sheet.
            string first = parts[0];
            if (first.TrimEnd().EndsWith(":", StringComparison.Ordinal) || first.EndsWith(": ", StringComparison.Ordinal))
            {
                if (parts.Count == 1)
                    return first.TrimEnd();
                return first.TrimEnd() + " " + string.Join(" | ", parts.Skip(1));
            }

            return string.Join(" | ", parts);
        }

        private List<string> CollectGearNoteParts(WooOrderImportPreviewRow preview)
        {
            var parts = new List<string>();
            if (preview?.Lines == null)
                return parts;

            foreach (var line in preview.Lines.Where(l => l != null && l.CanImport && (
                l.IsUnmappedForNotes
                || string.Equals(l.MapType, "Notes", StringComparison.OrdinalIgnoreCase))))
            {
                string text = FormatNoteLine(line);
                if (!string.IsNullOrWhiteSpace(text))
                    parts.Add(text.Trim());
            }

            foreach (var line in preview.Lines.Where(l => l != null && l.CanImport
                && l.AttributeNoteParts != null && l.AttributeNoteParts.Count > 0))
            {
                foreach (string part in line.AttributeNoteParts)
                {
                    if (!string.IsNullOrWhiteSpace(part))
                        parts.Add(part.Trim());
                }
            }

            return parts;
        }

        private static void AppendNotePart(StringBuilder sb, string part)
        {
            if (sb == null || string.IsNullOrWhiteSpace(part))
                return;
            if (sb.Length > 0)
                sb.Append(" | ");
            sb.Append(part.Trim());
        }

        private string FormatNoteLine(WooOrderLinePreview line)
        {
            if (line == null)
                return string.Empty;

            string sku = (line.Sku ?? string.Empty).Trim();
            string name = (line.Name ?? string.Empty).Trim();
            string label;
            string format = WooCommerceSettingsManager.NormalizeNoteLineFormat(
                _settingsManager.GetSettings()?.ImportNoteLineFormat);
            if (string.Equals(format, "SkuOnly", StringComparison.OrdinalIgnoreCase))
            {
                label = !string.IsNullOrWhiteSpace(sku) ? sku : name;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(sku) && !string.IsNullOrWhiteSpace(name)
                    && !string.Equals(sku, name, StringComparison.OrdinalIgnoreCase))
                    label = sku + " (" + name + ")";
                else
                    label = !string.IsNullOrWhiteSpace(sku) ? sku : name;
            }

            if (line.IsUnmappedForNotes && line.WooQty > 0)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0}× {1}", line.WooQty, label);
            }

            return label ?? string.Empty;
        }

        private static string BuildZzNameNotePrefix(string company, string contactName, string email)
        {
            string prefix = BuildZzNameNamePrefix(company, contactName);
            if (!string.IsNullOrWhiteSpace(email))
                prefix += "[#" + email.Trim() + "#] ";
            return prefix;
        }

        private static string BuildZzNameNamePrefix(string company, string contactName)
        {
            if (string.IsNullOrWhiteSpace(company))
                return (contactName ?? string.Empty).Trim() + ": ";
            return company.Trim() + ", " + (contactName ?? string.Empty).Trim() + ": ";
        }

        private bool IsGearProduct(long productId, long variationId)
        {
            if (_gearCategoryIds == null || _gearCategoryIds.Count == 0)
                return IsGearFromCacheLabel(productId, variationId);

            var cats = GetProductCategoryIds(productId, variationId);
            return cats.Any(id => _gearCategoryIds.Contains(id));
        }

        private bool IsGearFromCacheLabel(long productId, long variationId)
        {
            string label = GetCategoriesLabel(productId, variationId);
            return !string.IsNullOrWhiteSpace(label)
                && label.IndexOf("Gear", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private HashSet<long> LoadGearCategoryIds()
        {
            var set = new HashSet<long>();
            var cats = _categoryRepo.GetAllOrdered() ?? new List<WooCategoryFilter>();
            foreach (var c in cats)
            {
                if (c == null || c.WooCategoryId <= 0)
                    continue;
                if (!string.IsNullOrWhiteSpace(c.CategoryName)
                    && c.CategoryName.IndexOf("Gear", StringComparison.OrdinalIgnoreCase) >= 0)
                    set.Add(c.WooCategoryId);
            }
            // Include direct children of Gear categories.
            foreach (var c in cats)
            {
                if (c == null || c.WooCategoryId <= 0)
                    continue;
                if (c.ParentWooCategoryId > 0 && set.Contains(c.ParentWooCategoryId))
                    set.Add(c.WooCategoryId);
            }
            return set;
        }

        private void EnsureSkuMatchItems()
        {
            if (_skuMatchItems != null)
                return;
            _skuMatchItems = _itemsRepo.GetAll() ?? new List<Item>();
        }

        private bool TryApplySkuMatchLine(WooOrderLineDto li, WooOrderLinePreview line)
        {
            Item bySku = TryMatchTrackerSku(li.Sku, out string skuMatchReason);
            if (bySku == null)
                return false;

            line.MapType = "SkuMatch";
            line.TrackerItemId = bySku.ItemID;
            line.TrackerSku = bySku.SKU;
            line.IsUnmappedForNotes = false;
            double qtyFactor = 1;
            int? packagingId = null;
            WooLineAttributeResolveResult attr = _mappingManager.ResolveOrderLineAttributes(
                li.MetaData,
                bySku.ItemServiceTypeID ?? 0,
                qtyFactor,
                packagingId,
                _previewContext?.AttributeCache);
            if (attr != null)
            {
                if (attr.QtyFactor > 0)
                    qtyFactor = attr.QtyFactor;
                if (attr.PackagingId.HasValue && attr.PackagingId.Value > 0)
                    packagingId = attr.PackagingId;
                if (attr.PrepTypeId.HasValue && attr.PrepTypeId.Value > 0)
                    line.PrepTypeId = attr.PrepTypeId;
                if (attr.NoteParts != null && attr.NoteParts.Count > 0)
                    line.AttributeNoteParts = attr.NoteParts;
                string baseNote = FormatSkuMatchNote(skuMatchReason);
                if (!string.IsNullOrWhiteSpace(attr.Reason))
                    line.Note = baseNote + " + " + attr.Reason;
                else
                    line.Note = baseNote;
            }
            else
                line.Note = FormatSkuMatchNote(skuMatchReason);

            line.SuppressPriorPackagingInfer = LineMetaHasPrepOrPackaging(li.MetaData);
            line.TrackerQty = Math.Round(qtyFactor * li.Quantity, SystemConstants.DatabaseConstants.NumDecimalPoints);
            line.PackagingId = packagingId;
            line.CanImport = true;
            return true;
        }

        private void TryResolveUnmappedLine(WooOrderLineDto li, WooOrderLinePreview line)
        {
            if (TryApplySkuMatchLine(li, line))
                return;

            string catNote = GetExcludedCategoryNote(li.ProductId, li.VariationId);
            line.MapType = "Notes";
            line.CanImport = true;
            line.IsUnmappedForNotes = true;
            if (!string.IsNullOrWhiteSpace(catNote))
                line.Note = catNote + " → order notes";
            else
                line.Note = "Unmapped → order notes";
        }

        private static string FormatSkuMatchNote(string skuMatchReason)
        {
            return string.IsNullOrWhiteSpace(skuMatchReason)
                ? "Matched Tracker SKU"
                : "Matched Tracker SKU (" + skuMatchReason.Trim() + ")";
        }

        private Item TryMatchTrackerSku(string sku, out string matchReason)
        {
            matchReason = null;
            if (string.IsNullOrWhiteSpace(sku))
                return null;

            sku = sku.Trim();
            Item exact = _itemsRepo.GetBySku(sku);
            if (exact != null)
            {
                matchReason = "Exact SKU";
                return exact;
            }

            EnsureSkuMatchItems();
            Item match;
            if (_mappingManager.TryResolveTrackerItemForWooSku(sku, _skuMatchItems, out match, out matchReason))
                return match;

            return null;
        }

        private void EnsureCategoryFilterContext()
        {
            if (_categoryFilters != null)
                return;
            _categoryFilters = _categoryRepo.GetAllOrdered() ?? new List<WooCategoryFilter>();
            _categoryFilterMode = _settingsManager.GetSettings()?.CategoryFilterMode ?? "All";
        }

        private string GetExcludedCategoryNote(long productId, long variationId)
        {
            var catIds = GetProductCategoryIds(productId, variationId);
            if (catIds.Count == 0)
                return null;

            EnsureCategoryFilterContext();
            if (_categoryFilters.Count == 0)
                return null;

            if (ProductPassesCategoryFilter(catIds, _categoryFilterMode, _categoryFilters))
                return null;

            string label = GetCategoriesLabel(productId, variationId);
            if (string.IsNullOrWhiteSpace(label))
                label = FormatCategoryNames(catIds, _categoryFilters);
            return NoteCategoryNotImported + ": " + label;
        }

        private static string FormatCategoryNames(IList<long> categoryIds, IList<WooCategoryFilter> filters)
        {
            if (categoryIds == null || categoryIds.Count == 0 || filters == null)
                return string.Empty;

            var byId = filters
                .Where(f => f != null && f.WooCategoryId > 0)
                .ToDictionary(f => f.WooCategoryId, f => f.CategoryName ?? string.Empty);

            var names = new List<string>();
            foreach (long id in categoryIds)
            {
                string name;
                if (byId.TryGetValue(id, out name) && !string.IsNullOrWhiteSpace(name))
                    names.Add(name.Trim());
            }

            return names.Count > 0
                ? string.Join(", ", names.Distinct(StringComparer.OrdinalIgnoreCase))
                : string.Empty;
        }

        private static bool ProductPassesCategoryFilter(
            IList<long> categoryIds,
            string mode,
            List<WooCategoryFilter> filters)
        {
            if (filters == null || filters.Count == 0)
                return true;
            if (categoryIds == null || categoryIds.Count == 0)
                return true;

            mode = (mode ?? "All").Trim();
            bool anyUnticked = filters.Any(f => f != null && !f.IncludeInSync);
            bool useIncludeList = string.Equals(mode, "IncludeList", StringComparison.OrdinalIgnoreCase)
                || (string.Equals(mode, "All", StringComparison.OrdinalIgnoreCase) && anyUnticked);

            if (string.Equals(mode, "ExcludeList", StringComparison.OrdinalIgnoreCase))
            {
                var exclude = new HashSet<long>(filters.Where(f => f != null && !f.IncludeInSync).Select(f => f.WooCategoryId));
                if (exclude.Count == 0)
                    return true;
                return !categoryIds.Any(id => exclude.Contains(id));
            }

            if (!useIncludeList)
                return true;

            var include = BuildEffectiveIncludeCategoryIds(filters);
            if (include.Count == 0)
                return false;

            return categoryIds.Any(id => include.Contains(id));
        }

        private static HashSet<long> BuildEffectiveIncludeCategoryIds(List<WooCategoryFilter> filters)
        {
            var unticked = new HashSet<long>(filters.Where(f => f != null && !f.IncludeInSync).Select(f => f.WooCategoryId));
            var include = new HashSet<long>(filters.Where(f => f != null && f.IncludeInSync).Select(f => f.WooCategoryId));
            var childrenOf = filters.Where(f => f != null).ToLookup(f => f.ParentWooCategoryId);

            var queue = new Queue<long>(include);
            while (queue.Count > 0)
            {
                long id = queue.Dequeue();
                foreach (var child in childrenOf[id])
                {
                    if (unticked.Contains(child.WooCategoryId))
                        continue;
                    if (include.Add(child.WooCategoryId))
                        queue.Enqueue(child.WooCategoryId);
                }
            }

            include.ExceptWith(unticked);
            return include;
        }

        private List<long> GetProductCategoryIds(long productId, long variationId)
        {
            string raw = LookupCacheColumn(productId, variationId, "CategoryIds");
            var list = new List<long>();
            if (string.IsNullOrWhiteSpace(raw))
                return list;
            foreach (string part in raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                long id;
                if (long.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out id) && id > 0)
                    list.Add(id);
            }
            return list;
        }

        private string GetCategoriesLabel(long productId, long variationId)
        {
            return LookupCacheColumn(productId, variationId, "CategoriesLabel");
        }

        private string LookupCacheColumn(long productId, long variationId, string column)
        {
            if (!_catalogRepo.TableExists() || productId <= 0)
                return string.Empty;

            long varId = variationId > 0 ? variationId : 0;
            string sql = @"
SELECT TOP 1 " + column + @" FROM WooCatalogCacheTbl
WHERE WooProductId = @P AND (WooVariationId = @V OR (@V > 0 AND WooVariationId = 0))
ORDER BY CASE WHEN WooVariationId = @V THEN 0 ELSE 1 END";

            var p = new List<DBParameter>
            {
                new DBParameter { ParamName = "@P", DataValue = productId, DataDbType = DbType.Int64 },
                new DBParameter { ParamName = "@V", DataValue = varId, DataDbType = DbType.Int64 }
            };
            using (var db = new TrackerSQLDb())
                return db.ExecuteScalar<string>(sql, p) ?? string.Empty;
        }

        private void TouchOrdersSyncCursor(DateTime? latestOrderUtc, long maxWooOrderId, string updatedBy)
        {
            var settings = _settingsManager.GetSettings();
            bool changed = false;

            if (latestOrderUtc.HasValue
                && (!settings.LastOrdersSyncUtc.HasValue || latestOrderUtc.Value > settings.LastOrdersSyncUtc.Value))
            {
                settings.LastOrdersSyncUtc = latestOrderUtc.Value;
                changed = true;
            }

            if (maxWooOrderId > 0)
            {
                long previousId = 0;
                if (!string.IsNullOrWhiteSpace(settings.LastOrdersSyncOrderNumber))
                    long.TryParse(settings.LastOrdersSyncOrderNumber.Trim(), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out previousId);
                if (maxWooOrderId > previousId)
                {
                    settings.LastOrdersSyncOrderNumber = maxWooOrderId.ToString(CultureInfo.InvariantCulture);
                    changed = true;
                }
            }

            if (changed)
                _settingsRepo.SaveSettings(settings, updatedBy);
        }

        private static string FirstNonEmpty(params string[] values)
        {
            if (values == null)
                return null;
            foreach (string v in values)
            {
                if (!string.IsNullOrWhiteSpace(v))
                    return v.Trim();
            }
            return null;
        }

        private static string NullIfEmpty(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static string NormalizePostcode(string postcode)
        {
            if (string.IsNullOrWhiteSpace(postcode))
                return string.Empty;
            string digits = new string(postcode.Where(char.IsDigit).ToArray());
            return digits.Length > 0 ? digits.PadLeft(4, '0') : postcode.Trim();
        }
    }
}
