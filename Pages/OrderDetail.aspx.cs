using AjaxControlToolkit;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using TrackerSQL.Classes;
using TrackerSQL.Managers;
using TrackerSQL.Models;
using TrackerSQL.Repositories;

namespace TrackerSQL.Pages
{
    /// <summary>
    /// Order detail page. URL carries OrderID (?OrderID= saved order, ?NewOrder=true draft).
    /// After the first line is saved, OrderID is kept in ViewState and the browser URL is updated
    /// via history.replaceState (no full redirect).
    /// Contact id is stored in hdnSelectedContactId — not in the URL. Header changes are saved with Save Header.
    /// </summary>
    public partial class OrderDetail : Page
    {
        public const string CONST_QRYSTR_ORDERID = "OrderID";
        public const string CONST_QRYSTR_NEWORDER = "NewOrder";
        public const string CONST_QRYSTR_WOOCHECK = "WooCheck";
        public const string CONST_QRYSTR_DELIVERYDATE = "DeliveryDate";
        public const string CONST_QRYSTR_NOTES = "Notes";
        public const string CONST_QRYSTR_DELIVERED = "Delivered";
        public const string CONST_QRYSTR_INVOICED = "Invoiced";
        public const string CONST_QRYSTR_ContactID = "ContactID";
        protected const string HeaderUnsavedStatusMessage = "You have unsaved changes. Click Save to keep them.";

        private const string SESSION_RETURN_URL = "OrderDetailReturnUrl";
        private const string DEFAULT_RETURN_URL = "~/Pages/DeliverySheet.aspx";

        private const string CONST_ORDERLINE_ITEM_COMBOBOX_ID = "cboItemDesc";
        private const string CONST_ORDERLINE_HIDDENFIELD_ITEM_LABEL = "lblItemDesc";
        private const string CONST_ORDERLINE_HIDDENFIELD_ITEM_ID = "hdnItemTypeID";
        private const string CONST_ORDERLINE_PACKAGING_COMBOBOX_ID = "cboPackaging";
        private const string CONST_ORDERLINE_HIDDENFIELD_PACKAGING_LABEL = "lblPackagingDesc";
        private const string CONST_ORDERLINE_HIDDENFIELD_PACKAGING_ID = "hdnPackagingID";
        private const string CONST_ORDERLINE_HIDDENFIELD_ORDER_ID = "hdnOrderID";

        private const string NoLastOrderItemsMessage =
            "No previous order or preferred item found for this contact. Use New Item to add items, or set a preferred item on the contact.";

        private const string VSKEY_PERSISTED_ORDER_ID = "PersistedOrderId";
        private const string VSKEY_CONFLICT_ORDER_ID = "ConflictOrderId";
        private const string DeliverToEditorOverlayClass = "confirm-modal-overlay deliver-to-editor-overlay";
        private const string VSKEY_HEADER_UNDO = "HeaderUndoSnapshot";
        private const string VSKEY_PREFERRED_DELIVERY = "PreferredDeliveryPersonId";
        private const string VSKEY_LAST_CONTACT_DELIVERY = "LastContactIdForDeliveryPref";
        private const string VSKEY_PENDING_ITEM_ID = "PendingItemId";
        private const string VSKEY_PENDING_QTY = "PendingQty";
        private const string VSKEY_PENDING_PACKAGING = "PendingPackagingId";
        private const string VSKEY_PENDING_LAST_ORDER = "PendingLastOrder";
        private const string VSKEY_FORCE_NEW_HEADER_KEY = "ForceNewHeaderKey";
        private const string VSKEY_MERGEABLE_ORDER_ID = "MergeableOrderId";

        private readonly OrderManager _orderManager = new OrderManager();
        private readonly PersonsRepository _personsRepository = new PersonsRepository();
        private PageStatePersister _sessionPageStatePersister;

        /// <summary>Keep large ComboBox ViewState off the wire (same pattern as Recurring Order Details).</summary>
        protected override PageStatePersister PageStatePersister
        {
            get
            {
                if (_sessionPageStatePersister == null)
                    _sessionPageStatePersister = new SessionPageStatePersister(this);
                return _sessionPageStatePersister;
            }
        }

        private int PersistedOrderId
        {
            get => ViewState[VSKEY_PERSISTED_ORDER_ID] as int? ?? 0;
            set => ViewState[VSKEY_PERSISTED_ORDER_ID] = value;
        }

        private int OrderId
        {
            get
            {
                if (int.TryParse(Request.QueryString[CONST_QRYSTR_ORDERID], out int orderId) && orderId > 0)
                    return orderId;
                return PersistedOrderId;
            }
        }

        private int ConflictOrderId
        {
            get => ViewState[VSKEY_CONFLICT_ORDER_ID] as int? ?? 0;
            set => ViewState[VSKEY_CONFLICT_ORDER_ID] = value;
        }

        private int? PreferredDeliveryPersonId
        {
            get => ViewState[VSKEY_PREFERRED_DELIVERY] as int?;
            set => ViewState[VSKEY_PREFERRED_DELIVERY] = value;
        }

        private int LastContactIdForDeliveryPref
        {
            get => ViewState[VSKEY_LAST_CONTACT_DELIVERY] as int? ?? 0;
            set => ViewState[VSKEY_LAST_CONTACT_DELIVERY] = value;
        }

        private OrderHeaderData HeaderUndoSnapshot
        {
            get => ViewState[VSKEY_HEADER_UNDO] as OrderHeaderData;
            set => ViewState[VSKEY_HEADER_UNDO] = value;
        }

        private int PendingItemId
        {
            get => ViewState[VSKEY_PENDING_ITEM_ID] as int? ?? 0;
            set => ViewState[VSKEY_PENDING_ITEM_ID] = value;
        }

        private double PendingQty
        {
            get => ViewState[VSKEY_PENDING_QTY] as double? ?? 0;
            set => ViewState[VSKEY_PENDING_QTY] = value;
        }

        private int PendingPackagingId
        {
            get => ViewState[VSKEY_PENDING_PACKAGING] as int? ?? 0;
            set => ViewState[VSKEY_PENDING_PACKAGING] = value;
        }

        private bool PendingLastOrder
        {
            get => ViewState[VSKEY_PENDING_LAST_ORDER] as bool? ?? false;
            set => ViewState[VSKEY_PENDING_LAST_ORDER] = value;
        }

        private string ForceNewHeaderKey
        {
            get => ViewState[VSKEY_FORCE_NEW_HEADER_KEY] as string;
            set => ViewState[VSKEY_FORCE_NEW_HEADER_KEY] = value;
        }

        private int MergeableOrderId
        {
            get => ViewState[VSKEY_MERGEABLE_ORDER_ID] as int? ?? 0;
            set => ViewState[VSKEY_MERGEABLE_ORDER_ID] = value;
        }

        private bool HasPendingAddItem => PendingItemId > 0 && PendingQty > 0;

        private bool _redirectingAfterSave;
        private bool _orderLineSavedDuringHeaderSave;

        protected void Page_Load(object sender, EventArgs e)
        {
            RegisterAsyncPostBackControls();

            if (!IsPostBack)
            {
                CaptureReturnUrlIfNeeded();

                if (TryRedirectLegacyOrderUrl())
                    return;

                if (IsNewOrderRequest())
                {
                    InitializeNewOrder();
                }
                else if (OrderId > 0)
                {
                    // Action links from DeliverySheet still need the complete order loaded.
                    // In particular, Done copies the bound grid lines into TempOrdersLinesTbl.
                    LoadExistingOrder(OrderId);
                }
                else
                {
                    Response.Redirect("OrderDetail.aspx?NewOrder=true", true);
                    return;
                }

                if (Request.QueryString[CONST_QRYSTR_INVOICED] == "Y" && OrderId > 0)
                {
                    MarkItemAsInvoiced();
                }

                if (Request.QueryString[CONST_QRYSTR_DELIVERED] == "Y" && OrderId > 0)
                {
                    btnOrderDelivered_Click(this, EventArgs.Empty);
                    return;
                }
            }
        }

        protected void Page_LoadComplete(object sender, EventArgs e)
        {
            if (!IsPostBack || _redirectingAfterSave)
                return;

            ApplyHeaderUiState();
            UpdateNewItemButtonState();
            UpdateHeaderUndoButton();
        }

        protected void Page_PreRender(object sender, EventArgs e)
        {
            if (_redirectingAfterSave)
                return;

            EnsureContactComboPopulated();
            RestoreContactComboDisplay();
            RepairContactComboSelection();
            EnsureContactDisplayed();
            UpdateNewItemButtonState();
            UpdateHeaderUndoButton();
            ConfigureMergeButtonConfirm();
            RegisterHeaderDirtyTracking();
            ApplyDeliverToEditorPanelState();
        }

        /// <summary>
        /// Keeps Ajax ComboBox SelectedIndex in sync with hdnSelectedContactId so render/UpdatePanel never hits SelectedValue.
        /// </summary>
        private void RepairContactComboSelection()
        {
            if (cboContacts == null)
                return;

            int contactId = ReadPostedContactId();
            if (contactId <= 0)
                contactId = CurrentContactId;

            if (contactId > 0)
                EnsureContactComboSelectionValid(contactId);
        }

        private void EnsureContactComboSelectionValid(int contactId)
        {
            EnsureListControlSelectionByValue(cboContacts, contactId > 0 ? contactId.ToString() : null);
        }

        /// <summary>
        /// Sets list selection by item value using SelectedIndex only — never SelectedValue or Text (Ajax Toolkit safe).
        /// </summary>
        private static bool EnsureListControlSelectionByValue(ListControl list, string value)
        {
            if (list == null || string.IsNullOrEmpty(value))
                return false;

            int targetIndex = -1;
            for (int i = 0; i < list.Items.Count; i++)
            {
                if (string.Equals(list.Items[i].Value, value, StringComparison.Ordinal))
                {
                    targetIndex = i;
                    break;
                }
            }

            if (targetIndex < 0)
                return false;

            if (GetSafeComboSelectedIndex(list) == targetIndex)
                return true;

            list.ClearSelection();
            list.SelectedIndex = targetIndex;
            return true;
        }

        private static int GetSafeComboSelectedIndex(ListControl combo)
        {
            if (combo == null)
                return -1;

            int index = combo.SelectedIndex;
            return index >= 0 && index < combo.Items.Count ? index : -1;
        }

        protected void Page_PreRenderComplete(object sender, EventArgs e)
        {
            if (IsPostBack || Request.QueryString.Count == 0)
                return;

            if (Request.QueryString[SystemConstants.UrlParameterConstants.CustomerID] != null)
                SetContactById(Request.QueryString[SystemConstants.UrlParameterConstants.CustomerID]);
            else if (Request.QueryString[SystemConstants.UrlParameterConstants.CustomerName] != null)
                SetContactByName(
                    Request.QueryString[SystemConstants.UrlParameterConstants.CompanyName],
                    Request.QueryString[SystemConstants.UrlParameterConstants.CustomerName],
                    Request.QueryString[SystemConstants.UrlParameterConstants.Email]);

            if (IsNewOrderRequest()
                && Request.QueryString[SystemConstants.UrlParameterConstants.LastOrder] == "Y")
            {
                btnLastOrder_Click(this, EventArgs.Empty);
            }

            // Last Order runs after PreRender, so dirty-field wiring (which needs OrderId > 0)
            // must be registered here once the order exists.
            RegisterHeaderDirtyTracking();
        }

        #region Page initialization

        private bool IsNewOrderRequest()
        {
            return Request.QueryString[CONST_QRYSTR_NEWORDER] != null
                || OrderId <= 0;
        }

        private bool IsWooCheckRequest()
        {
            string raw = Request.QueryString[CONST_QRYSTR_WOOCHECK];
            if (string.IsNullOrWhiteSpace(raw))
                return false;
            return string.Equals(raw, "1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(raw, "yes", StringComparison.OrdinalIgnoreCase);
        }

        private void InitializeNewOrder()
        {
            ApplyPageTone(isNewOrder: true);
            litPageTitle.Text = "New Order";
            Page.Title = "New Order";

            DateTime orderDate = TimeZoneUtils.Now().Date;
            var (prepDate, deliveryDate) = _orderManager.CalculateOrderDates(orderDate);
            tbxOrderDate.Text = orderDate.ToString("yyyy-MM-dd");
            tbxPrepDate.Text = prepDate.ToString("yyyy-MM-dd");
            tbxRequiredByDate.Text = deliveryDate.ToString("yyyy-MM-dd");

            cboContacts.ClearSelection();
            cboContacts.Text = string.Empty;
            SetContactId(0);
            BindContactDropdown();
            BindDeliveryPersonDropdown(forceRebind: true);
            BindInvoiceTypeDropdown(0, null);
            BindNewItemLookups();
            btnLastOrder.Visible = false;
            btnConfirmOrder.Enabled = false;
            btnOrderDelivered.Enabled = false;
            btnUnDoDone.Enabled = false;
            if (btnWooLink != null)
                btnWooLink.Visible = false;
            if (spnWooLink != null)
                spnWooLink.Visible = false;
            if (trWooLink != null)
                trWooLink.Visible = false;
            PersistedOrderId = 0;
            ClearHeaderUndo();
            ClearDraftConflictState();
            SetNewItemPanelVisible(false);
            UpdateNewItemButtonState();
            BindOrderLines();

            if (pnlNewWooOrders != null)
                pnlNewWooOrders.Visible = false;

            if (ShouldRunNewOrderWooCheck())
                RunNewOrderWooCheck();
            else
                SetStatusMessage("Select a contact, then add items.");
        }

        private bool ShouldRunNewOrderWooCheck()
        {
            // Legacy ?WooCheck=1 still forces the check.
            if (IsWooCheckRequest())
                return true;
            try
            {
                var mgr = new WooCommerceSettingsManager();
                mgr.EnsureSchemaOnce();
                var settings = mgr.GetSettings();
                return settings == null || settings.CheckNewOrdersOnNewOrder;
            }
            catch
            {
                return true;
            }
        }

        /// <summary>
        /// Checks Woo for orders newer than the max imported Woo ID (when enabled in General settings).
        /// If any are found, offers Import vs continue manually.
        /// </summary>
        private void RunNewOrderWooCheck()
        {
            WooNewOrdersCheckResult check;
            try
            {
                check = new WooCommerceOrderImportManager().CheckNewOrdersSinceLastImport();
            }
            catch (Exception ex)
            {
                SetStatusMessage("Woo new-order check failed: " + ex.Message
                    + " You can still add an order manually.", isError: true);
                return;
            }

            if (!check.Succeeded)
            {
                SetStatusMessage("Woo new-order check failed: " + (check.Detail ?? "unknown error")
                    + " You can still add an order manually.", isError: true);
                return;
            }

            if (check.NewOrderCount <= 0)
            {
                SetStatusMessage("Select a contact, then add items.");
                return;
            }

            string sample = string.Empty;
            if (check.SampleNewWooOrderIds != null && check.SampleNewWooOrderIds.Count > 0)
            {
                sample = " (IDs: "
                    + string.Join(", ", check.SampleNewWooOrderIds.ConvertAll(id =>
                        id.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                    + (check.NewOrderCount > check.SampleNewWooOrderIds.Count ? "…" : string.Empty)
                    + ")";
            }

            string headline = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "There {0} {1} new Woo order{2} since last imported Woo ID {3}{4}.",
                check.NewOrderCount == 1 ? "is" : "are",
                check.NewOrderCount,
                check.NewOrderCount == 1 ? string.Empty : "s",
                check.MaxImportedWooOrderId,
                sample);

            if (litNewWooOrdersPrompt != null)
                litNewWooOrdersPrompt.Text = HttpUtility.HtmlEncode(headline);
            if (pnlNewWooOrders != null)
                pnlNewWooOrders.Visible = true;

            // Import is the default action: focus it and make Enter submit Import.
            if (btnNewWooOrdersImport != null)
            {
                Form.DefaultButton = btnNewWooOrdersImport.UniqueID;
                ScriptManager.RegisterStartupScript(
                    this,
                    GetType(),
                    "focusNewWooOrdersImport",
                    "setTimeout(function(){var b=document.getElementById('"
                        + btnNewWooOrdersImport.ClientID
                        + "');if(b){b.focus();}},0);",
                    true);
            }

            SetStatusMessage(
                headline + " Choose Import or continue adding a manual order.",
                isWarn: true);
        }

        protected void btnNewWooOrdersImport_Click(object sender, EventArgs e)
        {
            if (pnlNewWooOrders != null)
                pnlNewWooOrders.Visible = false;
            Response.Redirect(ResolveUrl("~/Tools/WooOrderImport.aspx"), true);
        }

        protected void btnNewWooOrdersContinue_Click(object sender, EventArgs e)
        {
            if (pnlNewWooOrders != null)
                pnlNewWooOrders.Visible = false;
            SetStatusMessage("Select a contact, then add items.");
        }

        private void ApplyPageTone(bool isNewOrder)
        {
            if (pnlOrderShell != null)
            {
                pnlOrderShell.CssClass = isNewOrder
                    ? "simpleForm page-tone-panel page-tone-neworder"
                    : "simpleForm page-tone-panel page-tone-orders";
            }

            if (imgPageToneIcon != null)
            {
                imgPageToneIcon.ImageUrl = isNewOrder
                    ? "~/images/imgButtons/icons8-new-order-16.png"
                    : "~/images/imgButtons/icons8-view-orders-16.png";
            }

            if (litPageSubtitle != null)
            {
                litPageSubtitle.Text = isNewOrder
                    ? "Create a new customer order"
                    : "Manage existing orders and deliveries";
            }
        }

        private void LoadExistingOrder(int orderId)
        {
            var header = _orderManager.GetOrderHeader(orderId);
            if (header == null)
            {
                SetStatusMessage("Order not found.", isError: true);
                return;
            }

            ClearHeaderUndo();
            ApplyPageTone(isNewOrder: false);
            BindContactDropdown();
            BindHeaderToControls(header);
            BindNewItemLookups();
            ClearHeaderDirtyState();
            SyncSessionForDataSources(header);
            BindOrderLines();
            RefreshPageTitle();
            SetStatusMessage(OrderStatusBaseline(orderId), log: false);
            btnLastOrder.Visible = header.CustomerID > 0;
            SetNewItemPanelVisible(false);
            UpdateDuplicateMergeState();
            ApplyHeaderUiState();
            SyncWooLinkButtonVisibility();
        }

        private bool TryRedirectLegacyOrderUrl()
        {
            if (Request.QueryString[CONST_QRYSTR_ORDERID] != null)
                return false;

            string contactParam = Request.QueryString["ContactID"] ?? Request.QueryString[CONST_QRYSTR_ContactID];
            if (contactParam == null || !long.TryParse(contactParam, out long contactId) || contactId <= 0)
                return false;

            var ordersRepository = new OrdersRepository();
            int? orderId = null;

            if (Request.QueryString[CONST_QRYSTR_DELIVERYDATE] != null
                && DateTime.TryParse(Request.QueryString[CONST_QRYSTR_DELIVERYDATE], out DateTime deliveryDate))
            {
                string notes = Request.QueryString[CONST_QRYSTR_NOTES] ?? string.Empty;
                orderId = ordersRepository.FindOrderIdByRequiredByDate(contactId, deliveryDate.Date, notes);
            }
            else if (Request.QueryString["PrepDate"] != null
                     && DateTime.TryParse(Request.QueryString["PrepDate"], out DateTime prepDate))
            {
                orderId = ordersRepository.FindOrderIdByPrepDate(contactId, prepDate.Date);
            }

            if (!orderId.HasValue)
                return false;

            Response.Redirect($"OrderDetail.aspx?{CONST_QRYSTR_ORDERID}={orderId.Value}", true);
            return true;
        }

        #endregion

        #region Header binding and persistence

        private OrderHeaderData ReadHeaderFromControls()
        {
            long contactId = GetEffectiveContactId();
            int? deliveryBy = null;
            if (TryGetListControlValue(ddlToBeDeliveredBy, out string deliveryValue)
                && int.TryParse(deliveryValue, out int ddlDelivery)
                && ddlDelivery > 0)
            {
                deliveryBy = ddlDelivery;
            }

            if (!deliveryBy.HasValue)
                deliveryBy = PreferredDeliveryPersonId;

            if (!deliveryBy.HasValue || deliveryBy.Value <= 0)
                deliveryBy = SystemConstants.DeliveryConstants.DefaultDeliveryPersonID;

            var header = new OrderHeaderData
            {
                OrderID = OrderId,
                CustomerID = contactId,
                ToBeDeliveredBy = deliveryBy.Value,
                Confirmed = cbxConfirmed.Checked,
                InvoiceDone = cbxInvoiceDone.Checked,
                Done = cbxDone.Checked,
                PurchaseOrder = tbxPurchaseOrder.Text ?? string.Empty,
                Notes = tbxNotes.Text ?? string.Empty,
                InvoiceTypeID = (trOrderFlag == null || trOrderFlag.Visible)
                    && TryGetListControlValue(ddlInvoiceType, out string invoiceTypeValue)
                    && int.TryParse(invoiceTypeValue, out int invoiceTypeId) && invoiceTypeId > 0
                        ? invoiceTypeId
                        : (int?)null,
                WalkInAreaID = WalkInOrderSite.IsWalkIn(contactId) ? ReadWalkInAreaId() : (int?)null
            };

            header.OrderDate = DateTime.TryParse(tbxOrderDate.Text, out DateTime orderDate) ? orderDate.Date : DateTime.MinValue;
            header.PrepDate = DateTime.TryParse(tbxPrepDate.Text, out DateTime prepDate) ? prepDate.Date : DateTime.MinValue;
            header.RequiredByDate = DateTime.TryParse(tbxRequiredByDate.Text, out DateTime requiredBy) ? requiredBy.Date : DateTime.MinValue;
            header.DeliverToAddressID = ReadDeliverToAddressIdFromControls();
            DeliveryOnBehalfManager.ApplyDeliverToDriver(header);
            return header;
        }

        private void BindHeaderToControls(OrderHeaderData header)
        {
            if (header == null)
                return;

            SelectContactInCombo(header.CustomerID);
            BindDeliverToOrderDropdown((int)header.CustomerID, header.DeliverToAddressID);
            DeliveryOnBehalfManager.ApplyDeliverToDriver(header);
            tbxOrderDate.Text = header.OrderDate.ToString("yyyy-MM-dd");
            tbxPrepDate.Text = header.PrepDate.ToString("yyyy-MM-dd");
            tbxRequiredByDate.Text = header.RequiredByDate.ToString("yyyy-MM-dd");
            tbxPurchaseOrder.Text = header.PurchaseOrder ?? string.Empty;
            tbxNotes.Text = header.Notes ?? string.Empty;
            BindWalkInAreaRow(header.CustomerID, header.WalkInAreaID);
            cbxConfirmed.Checked = header.Confirmed;
            cbxInvoiceDone.Checked = header.InvoiceDone;
            cbxDone.Checked = header.Done;

            BindWaybillRow();

            BindDeliveryPersonDropdown(forceRebind: false);
            if (header.ToBeDeliveredBy > 0)
            {
                ListItem deliveryItem = ddlToBeDeliveredBy.Items.FindByValue(header.ToBeDeliveredBy.ToString());
                if (deliveryItem != null)
                {
                    ddlToBeDeliveredBy.ClearSelection();
                    deliveryItem.Selected = true;
                }
            }

            BindInvoiceTypeDropdown(header.CustomerID, header.InvoiceTypeID);

            UpdateContactLink(header.CustomerID);
        }

        /// <summary>
        /// Order flag list. A new or unset order defaults to the system Standard invoice type.
        /// Hidden for supplier / collection-only contacts (no invoice flag on pickups).
        /// </summary>
        private void BindInvoiceTypeDropdown(long contactId, int? selectedInvoiceTypeId)
        {
            bool hideForSupplier = IsSupplierOrCollectionOnlyContact(contactId);
            if (trOrderFlag != null)
                trOrderFlag.Visible = !hideForSupplier;

            var invoiceTypes = new InvoiceTypesRepository().GetAll("InvoiceTypeID");

            ddlInvoiceType.Items.Clear();
            ddlInvoiceType.Items.Add(new ListItem("No order flag", "0"));
            foreach (var invoiceType in invoiceTypes)
                ddlInvoiceType.Items.Add(new ListItem(invoiceType.InvoiceTypeDesc, invoiceType.InvoiceTypeID.ToString()));

            if (hideForSupplier)
            {
                EnsureListControlSelectionByValue(ddlInvoiceType, "0");
                return;
            }

            ListItem selected = selectedInvoiceTypeId.HasValue
                ? ddlInvoiceType.Items.FindByValue(selectedInvoiceTypeId.Value.ToString())
                : null;
            (selected
                ?? ddlInvoiceType.Items.FindByValue(SystemConstants.InvoiceTypeConstants.DefaultForNewOrder.ToString())
                ?? ddlInvoiceType.Items[0]).Selected = true;
        }

        /// <summary>True when the contact type is Collection only / supplier pickup (Driver App setting).</summary>
        private static bool IsSupplierOrCollectionOnlyContact(long contactId)
        {
            if (contactId <= 0)
                return false;
            Contact contact = new ContactsRepository().GetById((int)contactId);
            return contact != null && MobileApiSettingsManager.IsSupplierPickupContact(contact.ContactTypeID);
        }

        private void BindWalkInAreaRow(long contactId, int? selectedAreaId)
        {
            bool show = false;
            if (trWalkInArea != null)
                trWalkInArea.Visible = show;
            if (ddlWalkInArea == null)
                return;
            ddlWalkInArea.Items.Clear();
            if (!show)
                return;

            ddlWalkInArea.Items.Add(new ListItem("(no area)", "0"));
            foreach (Area area in new AreasRepository().GetLookupList())
            {
                if (area == null || area.AreaID <= 0)
                    continue;
                ddlWalkInArea.Items.Add(new ListItem(area.AreaName, area.AreaID.ToString()));
            }

            string value = selectedAreaId.HasValue && selectedAreaId.Value > 0
                ? selectedAreaId.Value.ToString()
                : "0";
            ListItem item = ddlWalkInArea.Items.FindByValue(value);
            if (item != null)
            {
                ddlWalkInArea.ClearSelection();
                item.Selected = true;
            }
        }

        private int? ReadWalkInAreaId()
        {
            if (ddlWalkInArea == null || !ddlWalkInArea.Visible)
                return null;
            if (!int.TryParse(ddlWalkInArea.SelectedValue, out int id) || id <= 0)
                return null;
            return id;
        }

        private void BindWaybillRow()
        {
            if (trWaybill == null)
                return;
            var wb = OrderId > 0 ? new OrderWaybillRepository().GetByOrderId(OrderId) : null;
            bool has = wb != null && !string.IsNullOrWhiteSpace(wb.WaybillNumber);
            trWaybill.Visible = has;
            if (!has)
            {
                HideWaybillEditPopup();
                return;
            }

            string status = string.IsNullOrWhiteSpace(wb.DispatchStatus) ? "Dispatched" : wb.DispatchStatus;
            if (!string.IsNullOrWhiteSpace(wb.Carrier))
                status += " · " + HttpUtility.HtmlEncode(wb.Carrier);
            lblDispatchStatus.Text = status;

            string waybillText = wb.WaybillNumber.Trim();
            string waybillHtml = HttpUtility.HtmlEncode(waybillText);
            if (wb.CourierServiceID.HasValue && wb.CourierServiceID.Value > 0)
            {
                try
                {
                    var cs = new CourierServicesRepository().GetByIdSafe(wb.CourierServiceID.Value);
                    if (cs != null && cs.CanDeepLinkTracking(waybillText))
                    {
                        string trackUrl = cs.BuildTrackingUrl(waybillText);
                        waybillHtml = "<a href=\"" + HttpUtility.HtmlAttributeEncode(trackUrl)
                            + "\" target=\"_blank\" rel=\"noopener\">"
                            + HttpUtility.HtmlEncode(waybillText) + "</a>";
                    }
                }
                catch { /* plain number fallback */ }
            }
            lblWaybill.Text = waybillHtml;

            if (tbxWaybillEdit != null)
                tbxWaybillEdit.Text = waybillText;
            BindWaybillCourierDropdown(wb.CourierServiceID);
            if (cbxNotifyWaybillChange != null)
                cbxNotifyWaybillChange.Checked = true;
        }

        private void BindWaybillCourierDropdown(int? selectedCourierId)
        {
            if (ddlWaybillCourier == null)
                return;
            try
            {
                var courierRepo = new CourierServicesRepository();
                courierRepo.EnsureExists();
                courierRepo.FillDropDown(ddlWaybillCourier, selectedCourierId, includeNone: true);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.System, "OrderDetail BindWaybillCourierDropdown: " + ex.Message);
            }
        }

        private void ShowWaybillEditPopup()
        {
            if (pnlWaybillEdit == null)
                return;
            BindWaybillRow();
            if (pnlWaybillEditFormat != null)
                pnlWaybillEditFormat.Visible = false;
            pnlWaybillEdit.Visible = true;
            if (upnlWaybillEdit != null)
                upnlWaybillEdit.Update();
        }

        private void HideWaybillEditPopup()
        {
            if (pnlWaybillEdit != null)
                pnlWaybillEdit.Visible = false;
            if (upnlWaybillEdit != null)
                upnlWaybillEdit.Update();
        }

        protected void btnEditWaybill_Click(object sender, ImageClickEventArgs e)
        {
            ShowWaybillEditPopup();
        }

        protected void btnCancelWaybillEdit_Click(object sender, EventArgs e)
        {
            HideWaybillEditPopup();
        }

        protected void btnUpdateWaybill_Click(object sender, EventArgs e)
        {
            if (OrderId <= 0)
            {
                SetStatusMessage("Save the order before updating the waybill.", isError: true);
                return;
            }

            string newNumber = tbxWaybillEdit != null ? tbxWaybillEdit.Text : null;
            int? courierId = null;
            if (ddlWaybillCourier != null
                && int.TryParse(ddlWaybillCourier.SelectedValue, out int parsed)
                && parsed > 0)
            {
                courierId = parsed;
            }

            string duplicateWarning = OrderDoneManager.GetDuplicateWaybillWarning(newNumber, courierId, OrderId);
            if (!string.IsNullOrEmpty(duplicateWarning))
            {
                SetStatusMessage(duplicateWarning, isError: true);
                return;
            }

            string formatWarning = OrderDoneManager.GetWaybillFormatWarning(newNumber, courierId);
            string confirmKey = OrderDoneManager.WaybillConfirmKey(newNumber, courierId);
            if (!string.IsNullOrEmpty(formatWarning))
            {
                bool confirmed = pnlWaybillEditFormat.Visible && cbxWaybillEditFormatOk.Checked
                    && string.Equals(ViewState["WaybillEditWarned"] as string, confirmKey, StringComparison.Ordinal);
                if (!confirmed)
                {
                    ViewState["WaybillEditWarned"] = confirmKey;
                    ltrlWaybillEditFormat.Text = HttpUtility.HtmlEncode(formatWarning + " Tick the box and press Update waybill again to use it.");
                    cbxWaybillEditFormatOk.Checked = false;
                    pnlWaybillEditFormat.Visible = true;
                    upnlWaybillEdit?.Update();
                    return;
                }
                AppLogger.WriteLog(SystemConstants.LogTypes.Orders,
                    $"Order {OrderId}: waybill '{newNumber}' kept after the format warning: {formatWarning}");
            }
            pnlWaybillEditFormat.Visible = false;

            bool notify = cbxNotifyWaybillChange == null || cbxNotifyWaybillChange.Checked;
            string result = OrderDoneManager.UpdateWaybillAndNotify(OrderId, newNumber, courierId, notify);
            bool failed = !string.IsNullOrEmpty(result) && result.StartsWith("?", StringComparison.Ordinal);
            SetStatusMessage(
                failed ? result.TrimStart('?', ' ').Trim() : (result ?? "Waybill updated."),
                isError: failed,
                isSuccess: !failed);

            if (!failed)
                HideWaybillEditPopup();

            BindWaybillRow();
            if (pnlOrderHeader != null)
                pnlOrderHeader.Update();
        }

        /// <summary>
        /// Saves order details when the user clicks Save.
        /// </summary>
        protected void btnSaveHeader_Click(object sender, EventArgs e)
        {
            TrySaveOrderChanges();
        }

        protected void btnSaveAndReturn_Click(object sender, EventArgs e)
        {
            if (hdnSaveReturnRedirectUrl != null)
                hdnSaveReturnRedirectUrl.Value = string.Empty;

            if (!TrySaveOrderChanges(navigatingAway: true))
                return;

            _redirectingAfterSave = true;
            ReturnToPreviousPage();
        }

        private bool TrySaveOrderChanges(bool navigatingAway = false)
        {
            if (OrderId <= 0)
            {
                SetStatusMessage("Add an item to the order before saving changes.", isError: true);
                return false;
            }

            _orderLineSavedDuringHeaderSave = gvOrderLines != null && gvOrderLines.EditIndex >= 0;
            if (!TrySaveActiveOrderLineEdit(exitEditMode: true))
                return false;

            if (!SavePersistedHeader(navigatingAway: navigatingAway))
                return false;

            if (!navigatingAway)
                ClearHeaderDirtyState();

            return true;
        }

        private void CaptureReturnUrlIfNeeded()
        {
            ReturnUrlHelper.CaptureIfNeeded(this, SESSION_RETURN_URL, DEFAULT_RETURN_URL, "OrderDetail.aspx");
        }

        private string GetReturnUrl()
        {
            return ReturnUrlHelper.Get(this, SESSION_RETURN_URL, DEFAULT_RETURN_URL);
        }

        private void ReturnToPreviousPage()
        {
            if (hdnSaveReturnRedirectUrl != null)
                hdnSaveReturnRedirectUrl.Value = GetReturnUrl();

            upnlSaveReturnRedirect?.Update();
        }

        /// <summary>
        /// Writes header fields to OrdersTbl for the current OrderID. Order lines are not updated separately — they follow OrderID.
        /// </summary>
        private bool SavePersistedHeader(int? overrideCustomerId = null, bool navigatingAway = false)
        {
            var header = ReadHeaderFromControls();
            if (overrideCustomerId.HasValue && overrideCustomerId.Value > 0)
                header.CustomerID = overrideCustomerId.Value;

            if (header.CustomerID <= 0)
            {
                SetStatusMessage("Please select a contact.", isError: true);
                pnlOrderHeader.Update();
                return false;
            }

            if (!TryValidateDeliverToSelection(out string deliverToError))
            {
                SetStatusMessage(deliverToError, isError: true);
                pnlOrderHeader.Update();
                return false;
            }

            if (ZzNameDeliverTo.ShowChoice((int)header.CustomerID)
                && header.DeliverToAddressID.GetValueOrDefault() > 0
                && !OrdersRepository.HasDeliverToAddressIdColumn())
            {
                SetStatusMessage(
                    "Deliver-to orders need a database update. Restart the Tracker site once (or run SQLCommands-DriverGps-08), then try again.",
                    isError: true);
                pnlOrderHeader.Update();
                return false;
            }

            int? conflictingId = _orderManager.FindDuplicateOrderForHeader(header, OrderId);
            if (conflictingId.HasValue)
            {
                SetMergeableOrder(conflictingId.Value);
                ShowDuplicateMergePrompt(conflictingId.Value);
                pnlOrderHeader.Update();
                return false;
            }

            ClearMergeableOrder();
            HideDuplicateMergePrompt();

            OrderHeaderData previousHeader = _orderManager.GetOrderHeader(OrderId);
            if (WalkInOrderSite.IsWalkIn(header.CustomerID))
            {
                header.WalkInLatitude = previousHeader?.WalkInLatitude;
                header.WalkInLongitude = previousHeader?.WalkInLongitude;
                header.WalkInAreaID = previousHeader?.WalkInAreaID;
            }

            if (!_orderManager.UpdateOrderHeader(OrderId, header))
            {
                SetStatusMessage("Could not save your changes.", isError: true);
                pnlOrderHeader.Update();
                return false;
            }

            if (header.DeliverToAddressID.GetValueOrDefault() > 0)
            {
                ZzNameDeliverTo.TouchLastUsed(header.DeliverToAddressID.Value);
                if (!navigatingAway
                    && ZzNameDeliverTo.IsZzName(header.CustomerID)
                    && ZzNameDeliverTo.CountOrders(header.DeliverToAddressID.Value) >= 2)
                {
                    string person = SundryNotes.Name(header.Notes);
                    ContactDeliverToAddress alt = new ContactDeliverToAddressRepository().GetById(header.DeliverToAddressID.Value);
                    if (!string.IsNullOrWhiteSpace(alt?.DeliverToPerson))
                        person = alt.DeliverToPerson;
                    ShowPromoteZzName(header.DeliverToAddressID.Value, person);
                }
            }

            bool headerChanged = previousHeader != null && HeaderFieldsDiffer(previousHeader, header);
            if (headerChanged)
            {
                HeaderUndoSnapshot = CloneHeader(previousHeader);
                LogOrderAudit("Header saved", SummarizeHeaderChanges(previousHeader, header));
            }

            SyncSessionForDataSources(header);

            if (navigatingAway)
                return true;

            ApplyHeaderUiState();
            pnlOrderHeader.Update();
            SetStatusMessage(
                _orderLineSavedDuringHeaderSave ? "Order and line changes saved." : "Changes saved.",
                isSuccess: true,
                log: !headerChanged && !_orderLineSavedDuringHeaderSave);
            UpdateDuplicateMergeState();
            return true;
        }

        private static OrderHeaderData CloneHeader(OrderHeaderData source)
        {
            if (source == null)
                return null;

            return new OrderHeaderData
            {
                OrderID = source.OrderID,
                CustomerID = source.CustomerID,
                ToBeDeliveredBy = source.ToBeDeliveredBy,
                OrderDate = source.OrderDate,
                PrepDate = source.PrepDate,
                RequiredByDate = source.RequiredByDate,
                Confirmed = source.Confirmed,
                Done = source.Done,
                InvoiceDone = source.InvoiceDone,
                PurchaseOrder = source.PurchaseOrder,
                Notes = source.Notes,
                InvoiceTypeID = source.InvoiceTypeID,
                DeliverToAddressID = source.DeliverToAddressID,
                WalkInAreaID = source.WalkInAreaID,
                WalkInLatitude = source.WalkInLatitude,
                WalkInLongitude = source.WalkInLongitude
            };
        }

        private static bool HeaderFieldsDiffer(OrderHeaderData previous, OrderHeaderData current)
        {
            if (previous == null || current == null)
                return true;

            return previous.CustomerID != current.CustomerID
                || previous.ToBeDeliveredBy != current.ToBeDeliveredBy
                || previous.OrderDate.Date != current.OrderDate.Date
                || previous.PrepDate.Date != current.PrepDate.Date
                || previous.RequiredByDate.Date != current.RequiredByDate.Date
                || previous.Confirmed != current.Confirmed
                || previous.Done != current.Done
                || previous.InvoiceDone != current.InvoiceDone
                || (previous.PurchaseOrder ?? string.Empty) != (current.PurchaseOrder ?? string.Empty)
                || (previous.Notes ?? string.Empty) != (current.Notes ?? string.Empty)
                || previous.InvoiceTypeID != current.InvoiceTypeID
                || previous.DeliverToAddressID != current.DeliverToAddressID
                || previous.WalkInAreaID != current.WalkInAreaID;
        }

        protected void btnUndoHeader_Click(object sender, EventArgs e)
        {
            if (OrderId <= 0 || HeaderUndoSnapshot == null)
                return;

            var snapshot = HeaderUndoSnapshot;
            snapshot.OrderID = OrderId;

            if (!_orderManager.UpdateOrderHeader(OrderId, snapshot))
            {
                SetStatusMessage("Could not undo the last change.", isError: true);
                return;
            }

            var beforeUndo = ReadHeaderFromControls();

            BindHeaderToControls(snapshot);
            SyncSessionForDataSources(snapshot);
            ClearHeaderUndo();
            ClearHeaderDirtyState();
            ApplyHeaderUiState();
            LogOrderAudit("Header undo", SummarizeHeaderChanges(beforeUndo, snapshot));
            SetStatusMessage("Last change undone.", isSuccess: true, log: false);
            pnlOrderHeader.Update();
        }

        private void ClearHeaderUndo()
        {
            HeaderUndoSnapshot = null;
            UpdateHeaderUndoButton();
        }

        private void UpdateHeaderUndoButton()
        {
            if (btnUndoHeader == null)
                return;

            bool show = OrderId > 0 && HeaderUndoSnapshot != null;
            btnUndoHeader.Visible = true;
            btnUndoHeader.Style["display"] = show ? "inline-block" : "none";
        }

        private void RegisterAsyncPostBackControls()
        {
            var scriptManager = ScriptManager.GetCurrent(Page);
            if (scriptManager == null)
                return;

            scriptManager.RegisterAsyncPostBackControl(cboContacts);
            scriptManager.RegisterAsyncPostBackControl(btnSaveHeader);
            scriptManager.RegisterAsyncPostBackControl(btnSaveAndReturn);
            scriptManager.RegisterAsyncPostBackControl(btnUndoHeader);
            scriptManager.RegisterAsyncPostBackControl(btnLastOrder);
            scriptManager.RegisterAsyncPostBackControl(btnNewItem);
            scriptManager.RegisterAsyncPostBackControl(btnAdd);
            scriptManager.RegisterAsyncPostBackControl(btnCancel);
            scriptManager.RegisterAsyncPostBackControl(btnUseExistingOrder);
            scriptManager.RegisterAsyncPostBackControl(btnCreateNewOrderAnyway);
            scriptManager.RegisterAsyncPostBackControl(btnOpenExistingOrder);
            scriptManager.RegisterAsyncPostBackControl(btnDismissConflict);
            scriptManager.RegisterAsyncPostBackControl(btnMerge);
            scriptManager.RegisterAsyncPostBackControl(btnConfirmMergeDuplicate);
            scriptManager.RegisterAsyncPostBackControl(btnOpenDuplicateOrder);
            scriptManager.RegisterAsyncPostBackControl(btnDismissMergePrompt);
            if (ddlDeliverToOrder != null)
                scriptManager.RegisterAsyncPostBackControl(ddlDeliverToOrder);
            if (btnEditDeliverToOrder != null)
                scriptManager.RegisterAsyncPostBackControl(btnEditDeliverToOrder);
            if (btnSaveOdDeliverTo != null)
                scriptManager.RegisterAsyncPostBackControl(btnSaveOdDeliverTo);
            if (btnCancelOdDeliverTo != null)
                scriptManager.RegisterAsyncPostBackControl(btnCancelOdDeliverTo);
            if (btnPromoteZzNameYes != null)
                scriptManager.RegisterAsyncPostBackControl(btnPromoteZzNameYes);
            if (btnPromoteZzNameNo != null)
                scriptManager.RegisterAsyncPostBackControl(btnPromoteZzNameNo);
            if (btnOdGpsRefresh != null)
                scriptManager.RegisterAsyncPostBackControl(btnOdGpsRefresh);
        }

        /// <summary>Contact id from hdnSelectedContactId — single source of truth on the form.</summary>
        private int CurrentContactId
        {
            get
            {
                if (int.TryParse(hdnSelectedContactId?.Value, out int id) && id > 0)
                    return id;

                if (IsPostBack)
                {
                    id = ReadPostedContactId();
                    if (id > 0)
                        return id;
                }

                return 0;
            }
        }

        private void SetContactId(int contactId)
        {
            SyncContactHiddenField(contactId);
        }

        private void MarkHeaderDirty()
        {
            if (hdnHeaderDirty != null)
                hdnHeaderDirty.Value = "1";

            SetSaveButtonsEnabled(true);
            SetStatusMessage(HeaderUnsavedStatusMessage, log: false);
        }

        private void ClearHeaderDirtyState()
        {
            if (hdnHeaderDirty != null)
                hdnHeaderDirty.Value = "0";

            // Header-only Save: disabled until a header field change (line items save via OrderID).
            SetSaveButtonsEnabled(false);

            RegisterPageStartupScript("orderHeaderClearDirty",
                "if (window.TrackerUnsaved) { TrackerUnsaved.clearDirty(); } else if (window.orderHeaderClearDirty) { orderHeaderClearDirty(); }");
        }

        private void SetSaveButtonsEnabled(bool enabled)
        {
            if (btnSaveHeader != null)
                btnSaveHeader.Enabled = enabled;

            if (btnSaveAndReturn != null)
                btnSaveAndReturn.Enabled = enabled;
        }

        private void RegisterHeaderDirtyTracking()
        {
            if (OrderId <= 0 || cbxDone.Checked)
                return;

            if (btnSaveHeader != null)
                btnSaveHeader.Visible = true;

            if (btnSaveAndReturn != null)
                btnSaveAndReturn.Visible = true;

            string[] fieldIds =
            {
                tbxOrderDate?.ClientID,
                tbxPrepDate?.ClientID,
                tbxRequiredByDate?.ClientID,
                ddlToBeDeliveredBy?.ClientID,
                tbxPurchaseOrder?.ClientID,
                ddlInvoiceType?.ClientID,
                cbxConfirmed?.ClientID,
                cbxInvoiceDone?.ClientID,
                tbxNotes?.ClientID,
                cboContacts?.ClientID
            };

            var quotedIds = new List<string>();
            foreach (string fieldId in fieldIds)
            {
                if (!string.IsNullOrWhiteSpace(fieldId))
                    quotedIds.Add("'" + fieldId.Replace("'", "\\'") + "'");
            }

            if (quotedIds.Count == 0)
                return;

            string idsArray = string.Join(", ", quotedIds);
            RegisterPageStartupScript(
                "orderHeaderWireFields",
                $"window.orderHeaderTrackedFieldIds = [{idsArray}]; if (window.orderHeaderWireFields) {{ window.orderHeaderWireFields(window.orderHeaderTrackedFieldIds); }}");

            if (hdnHeaderDirty != null && hdnHeaderDirty.Value == "1")
            {
                SetSaveButtonsEnabled(true);

                RegisterPageStartupScript("orderHeaderMarkDirtyFromServer",
                    "if (window.TrackerUnsaved) { TrackerUnsaved.markDirty(); } else if (window.orderHeaderMarkDirtyFromServer) { orderHeaderMarkDirtyFromServer(); }");
            }
        }

        private void RegisterPageStartupScript(string key, string script)
        {
            ScriptManager.RegisterStartupScript(this, GetType(), key + "_" + OrderId, script, true);
        }

        private void SyncContactHiddenField(int contactId)
        {
            if (hdnSelectedContactId == null)
                return;

            hdnSelectedContactId.Value = contactId > 0 ? contactId.ToString() : string.Empty;
        }

        /// <summary>Contact id from hdnSelectedContactId — set only when user picks a contact.</summary>
        private int ReadPostedContactId()
        {
            int id = ReadFormInt(Request.Form, hdnSelectedContactId?.UniqueID);
            if (id > 0)
                return id;

            if (int.TryParse(hdnSelectedContactId?.Value, out id) && id > 0)
                return id;

            return 0;
        }

        private void ApplyContactSelection(int contactId)
        {
            if (contactId <= 0)
                return;

            SetContactId(contactId);

            if (OrderId <= 0)
            {
                ClearDraftConflictState();
                btnLastOrder.Visible = !cbxDone.Checked && contactId > 0;
            }
            else
            {
                btnLastOrder.Visible = !cbxDone.Checked;
            }
        }

        private static int ReadFormInt(NameValueCollection form, string controlUniqueId)
        {
            if (form == null || string.IsNullOrEmpty(controlUniqueId))
                return 0;

            string formKey = controlUniqueId.Replace('$', '_');
            if (int.TryParse(form[formKey]?.Trim(), out int id) && id > 0)
                return id;

            return 0;
        }

        private int ReadContactIdFromPostedForm()
        {
            int id = ReadPostedContactId();
            if (id > 0)
                return id;

            if (cboContacts != null && IsPostBack && Request.Form != null)
            {
                string textBoxKey = FindComboTextBoxFormKey(cboContacts);
                if (!string.IsNullOrEmpty(textBoxKey))
                {
                    string postedText = Request.Form[textBoxKey]?.Trim();
                    if (!string.IsNullOrWhiteSpace(postedText))
                        return ResolveContactIdFromDisplayText(postedText);
                }
            }

            if (!IsPostBack && cboContacts != null)
                return ResolveContactIdFromDisplayText(cboContacts.Text);

            return 0;
        }

        private void SetNewItemPanelVisible(bool visible)
        {
            if (pnlNewItem != null)
            {
                pnlNewItem.Visible = visible;
                pnlNewItem.Style.Remove("display");
            }

            if (btnAdd != null)
            {
                btnAdd.Visible = visible;
                btnAdd.Style.Remove("display");
            }

            if (btnCancel != null)
            {
                btnCancel.Visible = visible;
                btnCancel.Style.Remove("display");
            }

            // Hide New Item while the add-line form is open (CSS !important was overriding inline display:none).
            if (btnNewItem != null)
                btnNewItem.Visible = !visible;

            // "Please add items…" is redundant while the add-line form is open.
            SetEmptyOrderLinesHintVisible(!visible);
        }

        /// <summary>
        /// EmptyDataTemplate hint lives in upnlOrderLines — hide the empty grid shell
        /// while pnlNewItem is open (avoids a leftover bordered square).
        /// </summary>
        private void SetEmptyOrderLinesHintVisible(bool showHint)
        {
            if (gvOrderLines == null)
                return;

            bool hasDataRows = false;
            foreach (GridViewRow row in gvOrderLines.Rows)
            {
                if (row.RowType == DataControlRowType.DataRow)
                {
                    hasDataRows = true;
                    break;
                }
            }

            // Real lines must stay visible while adding another item.
            // Empty grid: hide entirely while the add-line form is open.
            gvOrderLines.Visible = hasDataRows || showHint;

            if (upnlOrderLines != null && upnlOrderLines.UpdateMode == UpdatePanelUpdateMode.Conditional)
                upnlOrderLines.Update();
        }

        private void UpdateNewItemButtonState()
        {
            if (btnNewItem == null)
                return;

            // Keep Enabled=true so a JS-enabled click can post back (WebForms ignores
            // clicks on controls rendered disabled). Gate is JS visual + ShouldEnableNewItemButton on click.
            long contactId = GetEffectiveContactId();
            string contactName = GetSelectedContactDisplayName() ?? string.Empty;
            bool hasContact = contactId > 0
                || (!string.IsNullOrWhiteSpace(contactName)
                    && !string.Equals(contactName, "none", StringComparison.OrdinalIgnoreCase));

            btnNewItem.Enabled = hasContact;
            if (hasContact && Page?.ClientScript != null)
            {
                ScriptManager.RegisterStartupScript(
                    this,
                    GetType(),
                    "orderDetailSyncNewItem",
                    "if (window.orderDetailSyncNewItemButton) window.orderDetailSyncNewItemButton();",
                    true);
            }
        }

        protected void cboContacts_SelectedIndexChanged(object sender, EventArgs e)
        {
            try
            {
                if (!TryResolveContactIdFromComboPostback(out int contactId))
                {
                    SetContactId(0);
                    BindDeliverToOrderDropdown(0, null);
                    if (OrderId <= 0)
                    {
                        btnLastOrder.Visible = false;
                        SetStatusMessage("Select a contact to continue.");
                    }
                    UpdateNewItemButtonState();
                    RefreshOrderDetailPanels();
                    return;
                }

                EnsureContactComboSelectionValid(contactId);
                ApplyContactSelection(contactId);
                RefreshPageTitle();

                if (OrderId <= 0)
                {
                    string contactName = GetSelectedContactDisplayName();
                    SetStatusMessage("Loading customer preferences...", log: false);
                    ApplyContactPreferences(contactId);
                    SetStatusMessage(
                        string.IsNullOrEmpty(contactName)
                            ? $"Contact selected. Prep {tbxPrepDate.Text}, delivery {tbxRequiredByDate.Text}."
                            : $"{contactName} selected. Prep {tbxPrepDate.Text}, delivery {tbxRequiredByDate.Text}.",
                        isSuccess: true);
                }
                else
                {
                    MarkHeaderDirty();
                    int? deliverTo = ZzNameDeliverTo.ShowChoice(contactId)
                        ? ReadDeliverToAddressIdFromControls()
                        : null;
                    BindDeliverToOrderDropdown(contactId, deliverTo);
                    int? currentFlag = TryGetListControlValue(ddlInvoiceType, out string flagRaw)
                        && int.TryParse(flagRaw, out int flagId) && flagId > 0
                            ? flagId
                            : (int?)null;
                    BindInvoiceTypeDropdown(contactId, currentFlag);
                }

                UpdateNewItemButtonState();
                RefreshOrderDetailPanels();
            }
            catch (Exception ex)
            {
                ReportUserError("Error loading customer preferences", ex);
                RefreshOrderDetailPanels();
            }
        }

        private static bool TryParseContactListValue(string rawValue, out int contactId)
        {
            contactId = 0;
            return !string.IsNullOrWhiteSpace(rawValue)
                && int.TryParse(NormalizeContactId(rawValue), out contactId)
                && contactId > 0;
        }

        private void SyncComboDisplay(int contactId)
        {
            if (cboContacts == null || contactId <= 0 || IsPostBack)
                return;

            string idStr = contactId.ToString();
            ListItem item = cboContacts.Items.FindByValue(idStr);
            if (item == null)
                return;

            cboContacts.ClearSelection();
            item.Selected = true;
            cboContacts.Text = item.Text;
        }

        private void RefreshOrderDetailPanels()
        {
            if (pnlOrderHeader != null && pnlOrderHeader.UpdateMode == UpdatePanelUpdateMode.Conditional)
                pnlOrderHeader.Update();
            if (upnlWaybillEdit != null && upnlWaybillEdit.UpdateMode == UpdatePanelUpdateMode.Conditional)
                upnlWaybillEdit.Update();

            RefreshNewItemPanel();
            RefreshStatusPanel();
        }

        private void RefreshNewItemPanel()
        {
            if (upnlNewOrderItem != null && upnlNewOrderItem.UpdateMode == UpdatePanelUpdateMode.Conditional)
                upnlNewOrderItem.Update();
        }

        private void RefreshStatusPanel()
        {
            if (upnlStatus != null && upnlStatus.UpdateMode == UpdatePanelUpdateMode.Conditional)
                upnlStatus.Update();
        }

        private void SetStatusMessage(string message, bool isError = false, bool isSuccess = false, bool log = true, string logMessage = null, bool isWarn = false)
        {
            message = message ?? string.Empty;
            ltrlStatus.Text = message;

            if (pnlStatusMessage != null)
            {
                string cssClass = "status-message";
                if (!string.IsNullOrWhiteSpace(message))
                {
                    if (isError)
                        cssClass += " status-error";
                    else if (isWarn)
                        cssClass += " status-warn";
                    else if (isSuccess)
                        cssClass += " status-success";
                    else
                        cssClass += " status-info";
                }

                pnlStatusMessage.CssClass = cssClass;
            }

            if (log && !string.IsNullOrWhiteSpace(message))
            {
                string textForLog = string.IsNullOrWhiteSpace(logMessage) ? message : logMessage;
                LogOrderAudit("Status", textForLog);
            }

            RefreshStatusPanel();
        }

        /// <summary>
        /// Writes an orders.log audit line. AppLogger already prefixes the logged-in user.
        /// </summary>
        private void LogOrderAudit(string action, string details = null, int knownOrderId = 0)
        {
            long contactId = GetEffectiveContactId();
            string company = GetSelectedContactDisplayName();
            if (string.IsNullOrWhiteSpace(company) && contactId > 0)
                company = new ContactsRepository().GetContactNameById((int)contactId) ?? string.Empty;

            int id = knownOrderId > 0 ? knownOrderId : OrderId;
            string orderPart = id > 0 ? $"Order {id}" : "New order";
            string contactPart = contactId > 0
                ? (string.IsNullOrWhiteSpace(company)
                    ? $"Customer #{contactId}"
                    : $"Customer {company} (#{contactId})")
                : "Customer (none)";

            string line = $"{orderPart} | {contactPart} | {action}";
            if (!string.IsNullOrWhiteSpace(details))
                line += $" | {details}";

            AppLogger.WriteLog(SystemConstants.LogTypes.Orders, line);
        }

        private string FormatItemAuditDetails(int itemId, double qty, int packagingId)
        {
            string itemDesc = GetItemDescById(itemId);
            if (string.IsNullOrWhiteSpace(itemDesc))
                itemDesc = $"ItemID={itemId}";

            string prep = packagingId > 0 ? GetPackagingDesc(packagingId) : "n/a";
            if (string.IsNullOrWhiteSpace(prep))
                prep = packagingId > 0 ? $"PackagingID={packagingId}" : "n/a";

            return $"Item={itemDesc} (ID={itemId}); Qty={qty}; Prep={prep}";
        }

        private static string SummarizeHeaderChanges(OrderHeaderData previous, OrderHeaderData current)
        {
            if (previous == null || current == null)
                return "header updated";

            var parts = new List<string>();
            if (previous.CustomerID != current.CustomerID)
                parts.Add($"Contact {previous.CustomerID}->{current.CustomerID}");
            if (previous.ToBeDeliveredBy != current.ToBeDeliveredBy)
                parts.Add($"DeliveryBy {previous.ToBeDeliveredBy}->{current.ToBeDeliveredBy}");
            if (previous.OrderDate.Date != current.OrderDate.Date)
                parts.Add($"OrderDate {previous.OrderDate:yyyy-MM-dd}->{current.OrderDate:yyyy-MM-dd}");
            if (previous.PrepDate.Date != current.PrepDate.Date)
                parts.Add($"Prep {previous.PrepDate:yyyy-MM-dd}->{current.PrepDate:yyyy-MM-dd}");
            if (previous.RequiredByDate.Date != current.RequiredByDate.Date)
                parts.Add($"Delivery {previous.RequiredByDate:yyyy-MM-dd}->{current.RequiredByDate:yyyy-MM-dd}");
            if (previous.Confirmed != current.Confirmed)
                parts.Add($"Confirmed {previous.Confirmed}->{current.Confirmed}");
            if (previous.Done != current.Done)
                parts.Add($"Done {previous.Done}->{current.Done}");
            if (previous.InvoiceDone != current.InvoiceDone)
                parts.Add($"Invoiced {previous.InvoiceDone}->{current.InvoiceDone}");
            if ((previous.PurchaseOrder ?? string.Empty) != (current.PurchaseOrder ?? string.Empty))
                parts.Add("PO changed");
            if ((previous.Notes ?? string.Empty) != (current.Notes ?? string.Empty))
                parts.Add("Notes changed");
            if (previous.InvoiceTypeID != current.InvoiceTypeID)
                parts.Add($"Flag {previous.InvoiceTypeID?.ToString() ?? "default"}->{current.InvoiceTypeID?.ToString() ?? "default"}");
            if (previous.DeliverToAddressID != current.DeliverToAddressID)
                parts.Add($"DeliverTo {previous.DeliverToAddressID?.ToString() ?? "main"}->{current.DeliverToAddressID?.ToString() ?? "main"}");
            if (previous.WalkInAreaID != current.WalkInAreaID)
                parts.Add($"Walk-in area {previous.WalkInAreaID?.ToString() ?? "none"}->{current.WalkInAreaID?.ToString() ?? "none"}");

            return parts.Count > 0 ? string.Join("; ", parts) : "header updated";
        }

        private static string FormatSchedule(OrderHeaderData header)
        {
            if (header == null)
                return string.Empty;
            return $"Prep={header.PrepDate:yyyy-MM-dd}; Delivery={header.RequiredByDate:yyyy-MM-dd}";
        }

        private string BuildOrderDetailUrl(int orderId)
        {
            return ResolveUrl($"~/Pages/OrderDetail.aspx?{CONST_QRYSTR_ORDERID}={orderId}");
        }

        private string BuildOrderDetailLink(int orderId, string linkText = null)
        {
            if (orderId <= 0)
                return string.Empty;

            string text = HttpUtility.HtmlEncode(linkText ?? "order");
            string url = HttpUtility.HtmlAttributeEncode(BuildOrderDetailUrl(orderId));
            return $"<a href=\"{url}\">{text}</a>";
        }

        /// <summary>
        /// Page title shows the contact name when known — never raw OrderID (not useful in the UI).
        /// </summary>
        private string GetSelectedContactDisplayName()
        {
            if (cboContacts?.SelectedItem != null
                && cboContacts.SelectedItem.Value != "0"
                && !string.IsNullOrWhiteSpace(cboContacts.SelectedItem.Text)
                && !string.Equals(cboContacts.SelectedItem.Text, "none", StringComparison.OrdinalIgnoreCase))
            {
                return cboContacts.SelectedItem.Text.Trim();
            }

            if (!string.IsNullOrWhiteSpace(cboContacts?.Text)
                && cboContacts.Text.IndexOf("Select name", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return cboContacts.Text.Trim();
            }

            long contactId = GetEffectiveContactId();
            if (contactId > 0)
            {
                string name = new ContactsRepository().GetContactNameById((int)contactId);
                if (!string.IsNullOrWhiteSpace(name))
                    return name.Trim();
            }

            return string.Empty;
        }

        private static string OrderStatusBaseline(int orderId)
        {
            return orderId > 0
                ? "Order #" + orderId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "."
                : string.Empty;
        }

        private void RefreshPageTitle()
        {
            bool isNew = OrderId <= 0;
            int orderId = OrderId > 0 ? OrderId : PersistedOrderId;
            string contactName = GetSelectedContactDisplayName();

            if (!string.IsNullOrEmpty(contactName))
            {
                litPageTitle.Text = contactName;
                Page.Title = orderId > 0
                    ? "Order " + orderId.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : contactName;
            }
            else
            {
                litPageTitle.Text = isNew
                    ? "New Order"
                    : orderId > 0
                        ? "Order " + orderId.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        : "Order Detail";
                Page.Title = litPageTitle.Text;
            }

            if (litPageSubtitle != null)
            {
                litPageSubtitle.Text = isNew
                    ? "Create a new customer order"
                    : orderId > 0
                        ? "Tracker order #" + orderId.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        : "Manage existing orders and deliveries";
            }

            if (upnlPageTitle != null && upnlPageTitle.UpdateMode == UpdatePanelUpdateMode.Conditional)
                upnlPageTitle.Update();
        }

        private void ActivatePersistedOrder(int orderId, string message, bool isSuccess = true)
        {
            PersistedOrderId = orderId;

            var header = _orderManager.GetOrderHeader(orderId);
            if (header != null)
            {
                BindHeaderToControls(header);
                SyncSessionForDataSources(header);
            }

            HideNewOrderItemPanel();
            BindOrderLines();
            ClearHeaderDirtyState();
            ApplyHeaderUiState();
            UpdateDuplicateMergeState();
            RefreshPageTitle();
            // Re-wire unsaved tracking after draft becomes a real order (PreRender may have
            // skipped this while OrderId was still 0 — e.g. Add Last / LastOrder=Y).
            RegisterHeaderDirtyTracking();
            pnlOrderHeader.Update();
            upnlOrderLines.Update();

            string activateAction = !string.IsNullOrEmpty(message)
                && message.IndexOf("created", StringComparison.OrdinalIgnoreCase) >= 0
                ? "Order created"
                : "Order opened";
            string schedule = FormatSchedule(header);
            string details = string.IsNullOrWhiteSpace(schedule) ? message : message + " | " + schedule;
            LogOrderAudit(activateAction, details, orderId);
            SetStatusMessage(message, isSuccess: isSuccess, log: false);

            string url = ResolveUrl($"~/Pages/OrderDetail.aspx?{CONST_QRYSTR_ORDERID}={orderId}");
            ScriptManager.RegisterStartupScript(
                this,
                GetType(),
                "orderUrlSync",
                $"if (window.history && window.history.replaceState) {{ window.history.replaceState(null, document.title, '{url}'); }}",
                true);
        }

        /// <summary>
        /// Sets prep/delivery dates, delivery person, PO hint, and default item from contact preferences (new orders only).
        /// </summary>
        private void ApplyContactPreferences(int contactId)
        {
            if (contactId <= 0 || OrderId > 0)
                return;

            BindDeliverToOrderDropdown(contactId, null);
            ApplyScheduleDatesForSelection(contactId, ReadDeliverToAddressIdFromControls());

            var prefs = new TrackerTools().RetrieveCustomerPrefs(contactId);
            int deliveryId = prefs.PreferredDeliveryByID > 0
                ? prefs.PreferredDeliveryByID
                : SystemConstants.DeliveryConstants.DefaultDeliveryPersonID;

            DateTime deliveryDate;
            if (!DateTime.TryParse(tbxRequiredByDate.Text, out deliveryDate))
                deliveryDate = TimeZoneUtils.Now().Date;
            int dayOfWeek = (int)(deliveryDate.DayOfWeek + 1);
            if (!IsNormalDeliveryDoW(deliveryId, dayOfWeek))
            {
                deliveryId = SystemConstants.DeliveryConstants.DefaultDeliveryPersonID;
                if (!string.IsNullOrEmpty(tbxNotes.Text))
                    tbxNotes.Text += " ";
                tbxNotes.Text += "Default delivery person changed due to day-of-week.";
            }

            PreferredDeliveryPersonId = deliveryId;
            LastContactIdForDeliveryPref = contactId;
            BindDeliveryPersonDropdown(forceRebind: true, preservePersonId: deliveryId);

            int? chosenInvoiceTypeId = TryGetListControlValue(ddlInvoiceType, out string invoiceTypeValue)
                && int.TryParse(invoiceTypeValue, out int invoiceTypeId) && invoiceTypeId > 0
                    ? invoiceTypeId
                    : (int?)null;
            BindInvoiceTypeDropdown(contactId, chosenInvoiceTypeId);
            BindWalkInAreaRow(contactId, ReadWalkInAreaId());

            if (prefs.RequiresPurchOrder && string.IsNullOrWhiteSpace(tbxPurchaseOrder.Text))
                tbxPurchaseOrder.Text = SystemConstants.UIConstants.PORequiredText;

            if (prefs.PreferedItem > 0 && cboNewItemDesc != null
                && EnsureListControlSelectionByValue(cboNewItemDesc, prefs.PreferedItem.ToString()))
            {
                tbxNewQuantityOrdered.Text = prefs.PreferedQty.ToString();
            }
        }

        /// <summary>Prep/delivery from the deliver-to address area when selected, else the contact's area.</summary>
        private void ApplyScheduleDatesForSelection(int contactId, int? deliverToAddressId)
        {
            if (contactId <= 0)
                return;

            DateTime deliveryDate = TimeZoneUtils.Now().Date;
            DateTime prepDate = DateTime.MinValue;
            int? areaId = DeliveryOnBehalfManager.ResolveEffectiveAreaId(contactId, deliverToAddressId);
            if (areaId.HasValue)
                prepDate = new TrackerTools().GetNextPreparationDateByAreaID(areaId.Value, ref deliveryDate);
            else
                prepDate = new TrackerTools().GetNextPreparationDateByCustomerID(contactId, ref deliveryDate);

            if (prepDate <= DateTime.MinValue || deliveryDate <= DateTime.MinValue)
            {
                var fallback = _orderManager.CalculateOrderDates(TimeZoneUtils.Now().Date);
                prepDate = fallback.PrepDate;
                deliveryDate = fallback.deliveryDate;
            }

            tbxPrepDate.Text = prepDate.ToString("yyyy-MM-dd");
            tbxRequiredByDate.Text = deliveryDate.ToString("yyyy-MM-dd");
        }

        /// <summary>
        /// Ajax ComboBox inside an UpdatePanel can return with only the markup list item after a partial postback.
        /// </summary>
        private void EnsureContactComboPopulated()
        {
            if (cboContacts == null)
                return;

            if (cboContacts.Items.Count > 1)
                return;

            BindContactDropdown();
        }

        /// <summary>Keep the contact name visible in the ComboBox text box after UpdatePanel refreshes.</summary>
        private void RestoreContactComboDisplay()
        {
            if (cboContacts == null)
                return;

            int contactId = CurrentContactId;
            if (contactId <= 0)
                return;

            string idStr = contactId.ToString();
            ListItem item = cboContacts.Items.FindByValue(idStr);
            if (item == null)
            {
                SelectContactInCombo(contactId);
                return;
            }

            EnsureListControlSelectionByValue(cboContacts, idStr);

            if (string.IsNullOrWhiteSpace(cboContacts.Text)
                || string.Equals(cboContacts.Text.Trim(), "none", StringComparison.OrdinalIgnoreCase))
            {
                cboContacts.Text = item.Text;
            }
        }

        private void BindDeliverToOrderDropdown(int contactId, int? selectedDeliverToAddressId)
        {
            if (trDeliverToOrder == null || ddlDeliverToOrder == null)
                return;

            bool show = ZzNameDeliverTo.ShowChoice(contactId);
            trDeliverToOrder.Visible = show;
            ddlDeliverToOrder.Items.Clear();
            if (btnEditDeliverToOrder != null)
                btnEditDeliverToOrder.Visible = false;
            if (pnlEditDeliverToOrder != null)
                pnlEditDeliverToOrder.Visible = false;
            if (!show)
                return;

            ddlDeliverToOrder.Items.Add(new ListItem("Standard", ZzNameDeliverTo.StandardValue));

            foreach (ContactDeliverToAddress row in new ContactDeliverToAddressRepository().ListForContact(contactId, enabledOnly: true))
            {
                ddlDeliverToOrder.Items.Add(new ListItem(
                    row.ShortNameForOrders,
                    row.DeliverToAddressID.ToString()));
            }

            ddlDeliverToOrder.Items.Add(new ListItem("New alternative…", ZzNameDeliverTo.NewAddressValue));

            string selected = ZzNameDeliverTo.StandardValue;
            if (selectedDeliverToAddressId.HasValue && selectedDeliverToAddressId.Value > 0)
                selected = selectedDeliverToAddressId.Value.ToString();

            if (!string.IsNullOrEmpty(selected))
            {
                ListItem pick = ddlDeliverToOrder.Items.FindByValue(selected);
                if (pick != null)
                {
                    ddlDeliverToOrder.ClearSelection();
                    pick.Selected = true;
                }
            }

            UpdateDeliverToEditButton();
        }

        private void UpdateDeliverToEditButton()
        {
            if (btnEditDeliverToOrder == null)
                return;
            bool showEdit = ReadDeliverToAddressIdFromControls().GetValueOrDefault() > 0;
            btnEditDeliverToOrder.Visible = showEdit;
            if (pnlEditDeliverToOrder != null)
                pnlEditDeliverToOrder.Visible = showEdit;
        }

        private int? ReadDeliverToAddressIdFromControls()
        {
            if (trDeliverToOrder == null || !trDeliverToOrder.Visible || ddlDeliverToOrder == null)
                return null;
            if (!TryGetListControlValue(ddlDeliverToOrder, out string raw) || string.IsNullOrEmpty(raw))
                return null;
            if (raw == "0")
                return null;
            return int.TryParse(raw, out int id) && id > 0 ? id : (int?)null;
        }

        private bool TryValidateDeliverToSelection(out string errorMessage)
        {
            errorMessage = null;
            int contactId = (int)GetEffectiveContactId();
            if (trDeliverToOrder == null || !trDeliverToOrder.Visible)
                return true;

            if (!OrdersRepository.HasDeliverToAddressIdColumn())
            {
                errorMessage =
                    "Deliver-to orders need a database update. Restart the Tracker site once (or run SQLCommands-DriverGps-08), then try again.";
                return false;
            }

            if (ddlDeliverToOrder == null || string.IsNullOrEmpty(ddlDeliverToOrder.SelectedValue)
                || ddlDeliverToOrder.SelectedValue == ZzNameDeliverTo.NewAddressValue)
            {
                errorMessage = "Choose Standard or an alternative address.";
                return false;
            }

            if (ddlDeliverToOrder.SelectedValue != "0"
                && int.TryParse(ddlDeliverToOrder.SelectedValue, out int deliverToId))
            {
                ContactDeliverToAddress row = new ContactDeliverToAddressRepository().GetById(deliverToId);
                if (row == null || row.ContactID != contactId || !row.Enabled)
                {
                    errorMessage = "The selected deliver-to address is not valid for this contact.";
                    return false;
                }
            }

            return true;
        }

        protected void ddlDeliverToOrder_SelectedIndexChanged(object sender, EventArgs e)
        {
            int contactId = (int)GetEffectiveContactId();

            if (!TryGetListControlValue(ddlDeliverToOrder, out string raw)
                || raw == string.Empty
                || raw == ZzNameDeliverTo.StandardValue)
            {
                if (contactId > 0)
                    ApplyScheduleDatesForSelection(contactId, null);
                UpdateDeliverToEditButton();
                MarkHeaderDirty();
                pnlOrderHeader.Update();
                return;
            }

            if (raw == ZzNameDeliverTo.NewAddressValue)
            {
                ShowDeliverToEditor(0);
                return;
            }

            if (!int.TryParse(raw, out int id) || id <= 0)
                return;

            ContactDeliverToAddress row = new ContactDeliverToAddressRepository().GetById(id);
            int? nextDriver = null;
            if (row?.ToBeDeliveredByID is int personId && personId > 0)
                nextDriver = personId;
            else
            {
                // Alternative address with no driver of its own: leave Collect (shop) so the stop is a signed delivery.
                int? currentBy = null;
                if (TryGetListControlValue(ddlToBeDeliveredBy, out string byRaw)
                    && int.TryParse(byRaw, out int byId) && byId > 0)
                    currentBy = byId;
                else if (PreferredDeliveryPersonId.HasValue && PreferredDeliveryPersonId.Value > 0)
                    currentBy = PreferredDeliveryPersonId;
                if (DeliveryOnBehalfManager.IsCollectDeliveryPerson(currentBy))
                {
                    int resolved = DeliveryOnBehalfManager.ResolveNonCollectDriver(
                        row?.AreaID is int area && area > 0 ? area : (int?)null);
                    if (resolved > 0)
                        nextDriver = resolved;
                }
            }

            if (nextDriver.HasValue && nextDriver.Value > 0)
            {
                PreferredDeliveryPersonId = nextDriver;
                BindDeliveryPersonDropdown(forceRebind: false, preservePersonId: nextDriver.Value);
                ListItem item = ddlToBeDeliveredBy?.Items.FindByValue(nextDriver.Value.ToString());
                if (item != null)
                {
                    ddlToBeDeliveredBy.ClearSelection();
                    item.Selected = true;
                }
            }

            if (contactId > 0)
                ApplyScheduleDatesForSelection(contactId, id);

            MaybeApplyDeliverToPurchaseOrder(id, row);
            UpdateDeliverToEditButton();
            MarkHeaderDirty();
            pnlOrderHeader.Update();
        }

        protected void btnEditDeliverToOrder_Click(object sender, EventArgs e)
        {
            int? id = ReadDeliverToAddressIdFromControls();
            if (id.GetValueOrDefault() > 0)
                ShowDeliverToEditor(id.Value);
        }

        private void ShowDeliverToEditor(int deliverToAddressId)
        {
            int contactId = (int)GetEffectiveContactId();
            if (contactId <= 0)
                return;

            hdnDeliverToEditorId.Value = deliverToAddressId.ToString();
            litDeliverToEditorTitle.Text = deliverToAddressId > 0 ? "Edit alternative address" : "New alternative address";
            lblOdDeliverToError.Visible = false;

            BindOdDeliverToLookups();

            ContactDeliverToAddress row = deliverToAddressId > 0
                ? new ContactDeliverToAddressRepository().GetById(deliverToAddressId)
                : null;
            if (row != null && row.ContactID == contactId)
            {
                tbxOdDeliverToPerson.Text = row.DeliverToPerson ?? row.Label;
                tbxOdDeliverToCell.Text = row.CellNumber;
                tbxOdDeliverToAddr1.Text = row.Address1;
                tbxOdDeliverToAddr2.Text = row.Address2;
                tbxOdDeliverToAddr3.Text = row.Address3;
                tbxOdDeliverToPostal.Text = row.PostalCode;
                SelectDropValue(ddlOdDeliverToArea, row.AreaID);
                SelectDropValue(ddlOdDeliverToBy, row.ToBeDeliveredByID);
            }
            else
            {
                tbxOdDeliverToPerson.Text = ZzNameDeliverTo.IsZzName(contactId) ? SundryNotes.Name(tbxNotes.Text) : string.Empty;
                tbxOdDeliverToCell.Text = string.Empty;
                string addr = ZzNameDeliverTo.IsZzName(contactId) ? SundryNotes.Address(tbxNotes.Text) : string.Empty;
                tbxOdDeliverToAddr1.Text = addr;
                tbxOdDeliverToAddr2.Text = string.Empty;
                tbxOdDeliverToAddr3.Text = string.Empty;
                tbxOdDeliverToPostal.Text = string.Empty;
                ddlOdDeliverToArea.ClearSelection();
                if (ddlOdDeliverToArea.Items.Count > 0)
                    ddlOdDeliverToArea.Items[0].Selected = true;
                SelectDropValue(ddlOdDeliverToBy, PreferredDeliveryPersonId);
            }

            DeliverToEditorOpen = true;
            ApplyDeliverToEditorPanelState();
            UpdateOdDeliverToGpsLine();
            ResetOdDeliverToSaveButton();
            upnlDeliverToEditor.Update();
            RegisterPageStartupScript("orderDeliverToOpen", "if(window.orderDeliverToSyncShell){orderDeliverToSyncShell();}");
        }

        private bool DeliverToEditorOpen
        {
            get => hdnDeliverToEditorOpen != null && hdnDeliverToEditorOpen.Value == "1";
            set
            {
                if (hdnDeliverToEditorOpen != null)
                    hdnDeliverToEditorOpen.Value = value ? "1" : "0";
            }
        }

        private void ApplyDeliverToEditorPanelState()
        {
            if (pnlDeliverToEditor == null)
                return;

            pnlDeliverToEditor.Visible = true;
            pnlDeliverToEditor.CssClass = DeliverToEditorOpen
                ? DeliverToEditorOverlayClass + " is-open"
                : DeliverToEditorOverlayClass;
            pnlDeliverToEditor.Attributes["data-open"] = DeliverToEditorOpen ? "1" : "0";
        }

        private void CloseDeliverToEditorPanel(int contactId, int? selectedDeliverToAddressId)
        {
            if (contactId > 0)
                BindDeliverToOrderDropdown(contactId, selectedDeliverToAddressId);

            lblOdDeliverToError.Visible = false;
            DeliverToEditorOpen = false;
            ApplyDeliverToEditorPanelState();
            ResetOdDeliverToSaveButton();
            MarkHeaderDirty();
            pnlOrderHeader?.Update();
            upnlDeliverToEditor?.Update();
            RegisterPageStartupScript("orderDeliverToClose", "if(window.orderDeliverToSyncShell){orderDeliverToSyncShell();}");
        }

        private void ResetOdDeliverToSaveButton()
        {
            if (btnSaveOdDeliverTo == null)
                return;

            btnSaveOdDeliverTo.Text = "Save & close";
            btnSaveOdDeliverTo.Enabled = true;
            btnSaveOdDeliverTo.Attributes.Remove("data-busy");
        }

        private void BindOdDeliverToLookups()
        {
            ddlOdDeliverToArea.Items.Clear();
            ddlOdDeliverToArea.Items.Add(new ListItem("- please select -", "0"));
            foreach (Area area in new AreasRepository().GetLookupList())
            {
                if (area == null || area.AreaID <= 0)
                    continue;
                ddlOdDeliverToArea.Items.Add(new ListItem(area.AreaName, area.AreaID.ToString()));
            }

            ddlOdDeliverToBy.Items.Clear();
            ddlOdDeliverToBy.Items.Add(new ListItem("- please select -", "0"));
            foreach (ListItem item in ddlToBeDeliveredBy.Items)
            {
                if (item.Value == "0")
                    continue;
                ddlOdDeliverToBy.Items.Add(new ListItem(item.Text, item.Value));
            }
        }

        private static void SelectDropValue(DropDownList ddl, int? id)
        {
            if (ddl == null)
                return;
            ddl.ClearSelection();
            string v = id.HasValue && id.Value > 0 ? id.Value.ToString() : "0";
            ListItem item = ddl.Items.FindByValue(v) ?? ddl.Items[0];
            if (item != null)
                item.Selected = true;
        }

        protected void btnCancelOdDeliverTo_Click(object sender, EventArgs e)
        {
            CloseDeliverToEditorPanel((int)GetEffectiveContactId(), ReadDeliverToAddressIdFromControls());
        }

        protected void btnSaveOdDeliverTo_Click(object sender, EventArgs e)
        {
            int contactId = (int)GetEffectiveContactId();
            if (contactId <= 0)
            {
                ResetOdDeliverToSaveButton();
                upnlDeliverToEditor.Update();
                return;
            }

            string person = (tbxOdDeliverToPerson.Text ?? string.Empty).Trim();
            if (person.Length == 0)
            {
                lblOdDeliverToError.Text = "Enter the person name.";
                lblOdDeliverToError.Visible = true;
                ResetOdDeliverToSaveButton();
                upnlDeliverToEditor.Update();
                return;
            }

            int.TryParse(hdnDeliverToEditorId.Value, out int editId);
            int? areaId = int.TryParse(ddlOdDeliverToArea.SelectedValue, out int a) && a > 0 ? a : (int?)null;
            int? byId = int.TryParse(ddlOdDeliverToBy.SelectedValue, out int b) && b > 0 ? b : (int?)null;
            if (!byId.HasValue)
                byId = PreferredDeliveryPersonId;

            ContactDeliverToAddress existing = editId > 0 ? new ContactDeliverToAddressRepository().GetById(editId) : null;
            var row = existing ?? new ContactDeliverToAddress { ContactID = contactId, Enabled = true };
            row.ContactID = contactId;
            row.DeliverToPerson = person;
            row.Label = person;
            row.CellNumber = NullIfEmpty(tbxOdDeliverToCell.Text);
            row.Address1 = NullIfEmpty(tbxOdDeliverToAddr1.Text);
            row.Address2 = NullIfEmpty(tbxOdDeliverToAddr2.Text);
            row.Address3 = NullIfEmpty(tbxOdDeliverToAddr3.Text);
            row.PostalCode = NullIfEmpty(tbxOdDeliverToPostal.Text);
            row.AreaID = areaId;
            row.ToBeDeliveredByID = byId;
            if (ZzNameDeliverTo.IsZzName(contactId))
                row.AddressKind = AlternativeAddressKind.Sundry;
            else if (string.IsNullOrWhiteSpace(row.AddressKind))
                row.AddressKind = AlternativeAddressKind.Other;

            bool addressChanged = existing == null
                || !CustomerLocationManager.SameDeliverToPhysicalAddress(existing, row);
            int saved = ZzNameDeliverTo.Save(row, User?.Identity?.Name);
            if (saved <= 0)
            {
                lblOdDeliverToError.Text = "Could not save this address.";
                lblOdDeliverToError.Visible = true;
                ResetOdDeliverToSaveButton();
                upnlDeliverToEditor.Update();
                return;
            }

            // Full geocode (area-aware) after save — TryGeocode in Save is a thin first pass only.
            if (addressChanged)
            {
                try
                {
                    new CustomerLocationManager().EnsureForDeliverToAddress(
                        saved, User?.Identity?.Name, force: true);
                }
                catch (Exception ex)
                {
                    AppLogger.WriteLog(SystemConstants.LogTypes.Delivery, "Order Detail deliver-to GPS: " + ex.Message);
                }
            }

            hdnDeliverToEditorId.Value = saved.ToString();
            CloseDeliverToEditorPanel(contactId, saved);
        }

        protected void btnOdGpsRefresh_Click(object sender, EventArgs e)
        {
            UpdateOdDeliverToGpsLine();
            upnlDeliverToEditor.Update();
        }

        private void UpdateOdDeliverToGpsLine()
        {
            if (lblOdDeliverToGps != null)
            {
                lblOdDeliverToGps.Text = string.Empty;
                lblOdDeliverToGps.CssClass = "contact-gps-value";
            }
            if (btnOdDeliverToGpsCheck != null)
                btnOdDeliverToGpsCheck.Visible = false;
            if (lblOdDeliverToGpsPending != null)
                lblOdDeliverToGpsPending.Visible = false;
            if (litOdDeliverToGpsCaption != null)
                litOdDeliverToGpsCaption.Text = "GPS";

            int.TryParse(hdnDeliverToEditorId?.Value, out int editId);
            if (editId <= 0)
            {
                if (lblOdDeliverToGpsPending != null)
                    lblOdDeliverToGpsPending.Visible = true;
                return;
            }

            int contactId = (int)GetEffectiveContactId();
            if (contactId <= 0)
                return;

            if (!new CustomerLocationManager().IsReady)
            {
                if (lblOdDeliverToGps != null)
                    lblOdDeliverToGps.Text = "GPS lookup is not configured.";
                return;
            }

            ContactDeliverToAddress row = new ContactDeliverToAddressRepository().GetById(editId);
            CustomerLocation loc = row?.ToDisplayLocation();
            string tip = loc == null
                ? "No GPS point yet — press Check"
                : loc.CoordinatesText + " (" + loc.StatusDisplay + ", " + loc.OriginText + ")";
            if (litOdDeliverToGpsCaption != null)
                litOdDeliverToGpsCaption.Text = "GPS " + CustomerLocation.BadgeHtml(loc, tip);
            if (loc == null)
            {
                if (lblOdDeliverToGps != null)
                {
                    lblOdDeliverToGps.Text = "Press Check to place a GPS point";
                    lblOdDeliverToGps.CssClass = "contact-gps-value contact-gps-review";
                }
            }
            else if (lblOdDeliverToGps != null)
            {
                lblOdDeliverToGps.Text = HttpUtility.HtmlEncode(loc.StatusDisplay + " (" + loc.OriginText + ")");
                lblOdDeliverToGps.ToolTip = loc.CoordinatesText;
            }

            if (btnOdDeliverToGpsCheck != null)
            {
                btnOdDeliverToGpsCheck.Visible = true;
                btnOdDeliverToGpsCheck.OnClientClick = "trackerOpenGps(" + contactId + "," + editId + "); return false;";
            }
        }

        private static string NullIfEmpty(string value)
        {
            string t = (value ?? string.Empty).Trim();
            return t.Length == 0 ? null : t;
        }

        private void ShowPromoteZzName(int deliverToAddressId, string personName)
        {
            hdnDeliverToEditorId.Value = deliverToAddressId.ToString();
            litPromoteZzName.Text = HttpUtility.HtmlEncode(personName)
                + " already has a previous order at this address. Create a real contact from these details?";
            pnlPromoteZzName.Visible = true;
            upnlDeliverToEditor.Update();
        }

        protected void btnPromoteZzNameNo_Click(object sender, EventArgs e)
        {
            pnlPromoteZzName.Visible = false;
            upnlDeliverToEditor.Update();
        }

        protected void btnPromoteZzNameYes_Click(object sender, EventArgs e)
        {
            int.TryParse(hdnDeliverToEditorId.Value, out int id);
            int newId = ZzNameDeliverTo.PromoteToContact(id, User?.Identity?.Name, out string error);
            pnlPromoteZzName.Visible = false;
            upnlDeliverToEditor.Update();
            if (newId <= 0)
            {
                SetStatusMessage(error ?? "Could not create the contact.", isError: true);
                return;
            }
            Response.Redirect("~/Pages/ContactDetails.aspx?ID=" + newId, true);
        }

        private void MaybeApplyDeliverToPurchaseOrder(int deliverToAddressId, ContactDeliverToAddress row = null)
        {
            if (deliverToAddressId <= 0 || tbxPurchaseOrder == null)
                return;

            row = row ?? new ContactDeliverToAddressRepository().GetById(deliverToAddressId);
            if (row == null)
                return;

            string current = tbxPurchaseOrder.Text?.Trim() ?? string.Empty;
            if (!string.IsNullOrEmpty(current) && !DeliveryOnBehalfManager.LooksLikeAutoDeliverToPo(current))
                return;

            DateTime requiredBy = DateTime.TryParse(tbxRequiredByDate?.Text, out DateTime day)
                ? day.Date
                : TimeZoneUtils.Now().Date;
            long contactId = GetEffectiveContactId();
            if (contactId <= 0)
                contactId = row.ContactID;
            int seq = new OrdersRepository().NextDeliverToPoSequence(deliverToAddressId, contactId, requiredBy, OrderId);
            tbxPurchaseOrder.Text = DeliveryOnBehalfManager.FormatDeliverToPurchaseOrder(
                row.ShortNameForOrders, requiredBy, seq);
        }

        private void SyncSessionForDataSources(OrderHeaderData header)
        {
            if (header == null)
                return;

            Session[SystemConstants.SessionConstants.BoundCustomerID] = header.CustomerID;
            Session[SystemConstants.SessionConstants.BoundDeliveryDate] = header.RequiredByDate.Date;
            Session[SystemConstants.SessionConstants.BoundNotes] = header.Notes ?? string.Empty;
        }

        private void SetHeaderFieldsEnabled(bool enabled)
        {
            tbxOrderDate.Enabled = enabled;
            tbxPrepDate.Enabled = enabled;
            tbxRequiredByDate.Enabled = enabled;
            ddlToBeDeliveredBy.Enabled = enabled;
            tbxPurchaseOrder.Enabled = enabled;
            ddlInvoiceType.Enabled = enabled;
            cbxConfirmed.Enabled = enabled;
            cbxInvoiceDone.Enabled = enabled;
            tbxNotes.Enabled = enabled;
            if (ddlWalkInArea != null)
                ddlWalkInArea.Enabled = enabled;
        }

        private void ApplyHeaderUiState()
        {
            bool orderDone = cbxDone.Checked;

            if (cboContacts != null)
                cboContacts.Enabled = !orderDone;

            bool contactSelected = GetEffectiveContactId() > 0;
            if (!orderDone)
                SetHeaderFieldsEnabled(true);

            if (btnSaveHeader != null)
                btnSaveHeader.Visible = OrderId > 0 && !orderDone;

            if (btnSaveAndReturn != null)
                btnSaveAndReturn.Visible = OrderId > 0 && !orderDone;

            // Enable Save only when the header is dirty (typing/change). Line items persist via OrderID.
            bool headerDirty = hdnHeaderDirty != null && hdnHeaderDirty.Value == "1";
            if (OrderId > 0 && !orderDone)
                SetSaveButtonsEnabled(headerDirty);
            else
                SetSaveButtonsEnabled(false);

            UpdateNewItemButtonState();
            btnConfirmOrder.Enabled = OrderId > 0;
            btnMerge.Visible = MergeableOrderId > 0 && OrderId > 0 && !orderDone;
            btnMerge.Enabled = MergeableOrderId > 0 && OrderId > 0 && !orderDone;
            btnOrderDelivered.Enabled = OrderId > 0 && !orderDone;
            btnUnDoDone.Enabled = OrderId > 0 && orderDone;
            btnLastOrder.Visible = contactSelected && !orderDone;
            SyncWooLinkButtonVisibility();
            ApplyCancelOrderButtonAccess(orderDone);
            UpdateHeaderUndoButton();
            RefreshFooterButtonPanel();
        }

        private void RefreshFooterButtonPanel()
        {
            if (updtButtonPanel != null && updtButtonPanel.UpdateMode == UpdatePanelUpdateMode.Conditional)
                updtButtonPanel.Update();
        }

        private void SyncWooLinkButtonVisibility()
        {
            SyncWooLinkDisplay();
        }

        /// <summary>
        /// Shows durable Woo link from WooOrderInfoTbl (not Notes). Link button only when unlinked.
        /// </summary>
        private void SyncWooLinkDisplay()
        {
            SetWooLinkButtonVisible(false);
            if (trWooLink != null)
                trWooLink.Visible = false;
            if (hlWooOrder != null)
            {
                hlWooOrder.Visible = false;
                hlWooOrder.NavigateUrl = string.Empty;
                hlWooOrder.Text = string.Empty;
            }
            if (lblWooOrder != null)
            {
                lblWooOrder.Visible = false;
                lblWooOrder.Text = string.Empty;
            }

            int orderId = OrderId > 0 ? OrderId : PersistedOrderId;
            if (orderId <= 0)
                return;

            try
            {
                var link = new WooOrderInfoRepository().GetByTrackerOrderId(orderId);
                if (link == null)
                {
                    SetWooLinkButtonVisible(true);
                    return;
                }

                string number = !string.IsNullOrWhiteSpace(link.WooOrderNumber)
                    ? link.WooOrderNumber.Trim()
                    : link.WooOrderId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                string label = "Woo #" + number;
                if (link.WooOrderId > 0 && !string.Equals(number, link.WooOrderId.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal))
                    label += " (id " + link.WooOrderId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";

                string adminUrl = BuildWooAdminOrderUrl(link.WooOrderId);
                if (trWooLink != null)
                    trWooLink.Visible = true;

                if (!string.IsNullOrWhiteSpace(adminUrl) && hlWooOrder != null)
                {
                    hlWooOrder.Visible = true;
                    hlWooOrder.Text = HttpUtility.HtmlEncode(label);
                    hlWooOrder.NavigateUrl = adminUrl;
                }
                else if (lblWooOrder != null)
                {
                    lblWooOrder.Visible = true;
                    lblWooOrder.Text = label;
                }
            }
            catch
            {
                SetWooLinkButtonVisible(false);
            }
        }

        private void SetWooLinkButtonVisible(bool visible)
        {
            if (spnWooLink != null)
                spnWooLink.Visible = visible;
            if (btnWooLink != null)
                btnWooLink.Visible = visible;
        }

        private static string BuildWooAdminOrderUrl(long wooOrderId)
        {
            if (wooOrderId <= 0)
                return null;
            try
            {
                var settings = new WooCommerceSettingsManager().GetSettings();
                string admin = settings?.AdminBaseUrl?.Trim();
                if (string.IsNullOrWhiteSpace(admin))
                    return null;
                // HPOS / modern Woo admin: …/wp-admin/admin.php?page=wc-orders&action=edit&id={id}
                return admin.TrimEnd('/') + "/admin.php?page=wc-orders&action=edit&id="
                    + wooOrderId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch
            {
                return null;
            }
        }

        protected void btnWooLink_Click(object sender, EventArgs e)
        {
            int orderId = OrderId > 0 ? OrderId : PersistedOrderId;
            if (orderId <= 0)
            {
                SetStatusMessage("Save the order before linking to Woo.", isError: true);
                return;
            }

            var candidates = new WooCommerceOrderImportManager().FindWooLinkCandidates(orderId, out string error);
            if (candidates == null || candidates.Count == 0)
            {
                if (!CanOfferManualWooLink(error))
                {
                    SetStatusMessage(error ?? "No matching unlinked Woo orders found.", isError: true);
                    HideWooLinkDialog();
                    return;
                }

                ShowManualWooLinkDialog(orderId, error);
                return;
            }

            ShowWooLinkCandidateDialog(orderId, candidates);
        }

        private static bool CanOfferManualWooLink(string error)
        {
            return !string.IsNullOrEmpty(error)
                && error.StartsWith("No unlinked Woo orders for this contact", StringComparison.Ordinal);
        }

        private void ShowWooLinkCandidateDialog(int orderId, List<WooOrderLinkCandidate> candidates)
        {
            if (pnlWooLinkCandidates != null)
                pnlWooLinkCandidates.Visible = true;
            if (pnlWooLinkManual != null)
                pnlWooLinkManual.Visible = false;
            if (tbxWooLinkManualNumber != null)
                tbxWooLinkManualNumber.Text = string.Empty;
            if (btnWooLinkConfirm != null)
                btnWooLinkConfirm.Text = "Link Selected";

            litWooLinkPrompt.Text = HttpUtility.HtmlEncode(
                "Pick the Woo order to link to Tracker #" + orderId
                + ". Same contact, Woo order date within ±2 days of this order. Already-linked Woo orders are excluded.");

            rblWooLinkCandidates.Items.Clear();
            foreach (var c in candidates)
            {
                rblWooLinkCandidates.Items.Add(new ListItem(
                    c.Label ?? ("Woo #" + c.WooOrderId),
                    c.WooOrderId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
            if (rblWooLinkCandidates.Items.Count > 0)
                rblWooLinkCandidates.SelectedIndex = 0;

            pnlWooLink.Visible = true;
            if (upnlWooLink != null)
                upnlWooLink.Update();
        }

        private void ShowManualWooLinkDialog(int orderId, string finderMessage)
        {
            if (pnlWooLinkCandidates != null)
                pnlWooLinkCandidates.Visible = false;
            if (pnlWooLinkManual != null)
                pnlWooLinkManual.Visible = true;
            if (tbxWooLinkManualNumber != null)
                tbxWooLinkManualNumber.Text = string.Empty;
            if (btnWooLinkConfirm != null)
                btnWooLinkConfirm.Text = "Link to Woo Order";

            string detail = string.IsNullOrWhiteSpace(finderMessage)
                ? "No matching unlinked Woo orders were found for the automatic search."
                : finderMessage.Trim();
            litWooLinkPrompt.Text = HttpUtility.HtmlEncode(
                detail
                + " You can link Tracker order #" + orderId
                + " manually by entering the Woo order number (or Woo order ID from Woo admin).");

            rblWooLinkCandidates.Items.Clear();
            pnlWooLink.Visible = true;
            if (upnlWooLink != null)
                upnlWooLink.Update();
        }

        private void HideWooLinkDialog()
        {
            if (pnlWooLink != null)
                pnlWooLink.Visible = false;
            if (upnlWooLink != null)
                upnlWooLink.Update();
        }

        private static bool TryResolveWooOrderIdFromManualInput(string raw, out long wooOrderId, out string error)
        {
            wooOrderId = 0;
            error = null;
            string input = (raw ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(input))
            {
                error = "Enter a Woo order number.";
                return false;
            }

            if (!long.TryParse(input, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out long parsed) || parsed <= 0)
            {
                error = "Enter a valid Woo order number.";
                return false;
            }

            var preview = new WooCommerceOrderImportManager().GetPreviewForOrder(parsed, out error);
            if (preview == null)
                return false;

            string wooNumber = (preview.WooOrderNumber ?? string.Empty).Trim();
            bool numberMatch = string.Equals(wooNumber, input, StringComparison.OrdinalIgnoreCase);
            bool idMatch = preview.WooOrderId == parsed;
            if (!numberMatch && !idMatch)
            {
                error = "Woo order #" + input + " was not found. Check the number in Woo admin.";
                return false;
            }

            wooOrderId = preview.WooOrderId;
            error = null;
            return true;
        }

        protected void btnWooLinkConfirm_Click(object sender, EventArgs e)
        {
            int orderId = OrderId > 0 ? OrderId : PersistedOrderId;
            long wooOrderId = 0;
            string resolveError = null;

            if (pnlWooLinkManual != null && pnlWooLinkManual.Visible)
            {
                if (!TryResolveWooOrderIdFromManualInput(tbxWooLinkManualNumber?.Text, out wooOrderId, out resolveError))
                {
                    SetStatusMessage(resolveError ?? "Could not resolve that Woo order.", isError: true);
                    pnlWooLink.Visible = true;
                    if (upnlWooLink != null)
                        upnlWooLink.Update();
                    return;
                }
            }
            else if (rblWooLinkCandidates.SelectedItem != null)
            {
                long.TryParse(rblWooLinkCandidates.SelectedValue, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out wooOrderId);
            }

            pnlWooLink.Visible = false;
            if (pnlWooLinkManual != null)
                pnlWooLinkManual.Visible = false;
            if (upnlWooLink != null)
                upnlWooLink.Update();

            if (orderId <= 0 || wooOrderId <= 0)
            {
                SetStatusMessage(resolveError ?? "Select a Woo order to link.", isError: true);
                return;
            }

            string user = Context?.User?.Identity?.Name ?? string.Empty;
            if (!new WooCommerceOrderImportManager().LinkWooToTrackerOrder(wooOrderId, orderId, user, out string error))
            {
                SetStatusMessage(error ?? "Link failed.", isError: true);
                return;
            }

            SyncWooLinkButtonVisibility();
            SetStatusMessage("Linked Tracker order #" + orderId + " to Woo order #" + wooOrderId + ".", isSuccess: true);
            if (pnlOrderHeader != null)
                pnlOrderHeader.Update();
            RefreshFooterButtonPanel();
        }

        protected void btnWooLinkCancel_Click(object sender, EventArgs e)
        {
            HideWooLinkDialog();
            if (pnlWooLinkManual != null)
                pnlWooLinkManual.Visible = false;
            if (tbxWooLinkManualNumber != null)
                tbxWooLinkManualNumber.Text = string.Empty;
            SetStatusMessage("Woo link cancelled.", log: false);
        }

        private void ApplyCancelOrderButtonAccess(bool orderMarkedDone = false)
        {
            if (btnOrderCancelled == null)
                return;

            bool isAdmin = SecurityManager.IsAdmin();
            btnOrderCancelled.Visible = isAdmin;
            btnOrderCancelled.Enabled = isAdmin && OrderId > 0 && !orderMarkedDone;
        }

        #endregion

        #region Duplicate order handling

        private static string BuildHeaderConflictKey(OrderHeaderData header)
        {
            if (header == null || header.CustomerID <= 0 || header.RequiredByDate <= DateTime.MinValue)
                return string.Empty;

            return $"{header.CustomerID}|{header.RequiredByDate:yyyy-MM-dd}";
        }

        private bool ShouldForceNewOrder(OrderHeaderData header)
        {
            string key = BuildHeaderConflictKey(header);
            return !string.IsNullOrEmpty(key)
                && string.Equals(ForceNewHeaderKey, key, StringComparison.Ordinal);
        }

        private void SetForceNewOrder(OrderHeaderData header)
        {
            ForceNewHeaderKey = BuildHeaderConflictKey(header);
        }

        private void ClearPendingConflictActions()
        {
            PendingItemId = 0;
            PendingQty = 0;
            PendingPackagingId = 0;
            PendingLastOrder = false;
        }

        private void ClearDraftConflictState()
        {
            ClearPendingConflictActions();
            ForceNewHeaderKey = null;
            HideOrderConflict();
            ClearMergeableOrder();
        }

        private void ClearMergeableOrder()
        {
            MergeableOrderId = 0;
        }

        private void SetMergeableOrder(int duplicateOrderId)
        {
            MergeableOrderId = duplicateOrderId > 0 ? duplicateOrderId : 0;
            ApplyHeaderUiState();
        }

        private void UpdateDuplicateMergeState()
        {
            if (OrderId <= 0 || cbxDone.Checked)
            {
                ClearMergeableOrder();
                return;
            }

            var header = ReadHeaderFromControls();
            if (header.CustomerID <= 0 || header.RequiredByDate <= DateTime.MinValue)
            {
                ClearMergeableOrder();
                return;
            }

            int? duplicateId = _orderManager.FindDuplicateOrderForHeader(header, OrderId);
            MergeableOrderId = duplicateId ?? 0;
            ApplyHeaderUiState();
        }

        private void ConfigureMergeButtonConfirm()
        {
            if (btnMerge == null)
                return;

            if (btnMerge.Visible && MergeableOrderId > 0 && OrderId > 0)
            {
                string message =
                    "Merge the other order for this contact and delivery date into this order?\n\n" +
                    "All lines from the other order will be moved here and that order will be removed.";
                // Do not use "return confirm(...)" — for UpdatePanel async postbacks that
                // returns true and skips the ScriptManager __doPostBack that follows.
                btnMerge.OnClientClick =
                    "if (!confirm(\"" + System.Web.HttpUtility.JavaScriptStringEncode(message) + "\")) return false;";
            }
            else
            {
                btnMerge.OnClientClick = string.Empty;
            }
        }

        protected void btnMerge_Click(object sender, EventArgs e)
        {
            int mergeFromOrderId = MergeableOrderId;
            int keepOrderId = OrderId;
            if (mergeFromOrderId <= 0 || keepOrderId <= 0)
            {
                // Re-resolve from current header in case ViewState was stale after Save conflict.
                if (keepOrderId > 0)
                {
                    var header = ReadHeaderFromControls();
                    int? duplicateId = _orderManager.FindDuplicateOrderForHeader(header, keepOrderId);
                    mergeFromOrderId = duplicateId ?? 0;
                    if (mergeFromOrderId > 0)
                        MergeableOrderId = mergeFromOrderId;
                }

                if (mergeFromOrderId <= 0 || keepOrderId <= 0)
                {
                    SetStatusMessage(
                        "Nothing to merge — no other open order was found for this contact and delivery date.",
                        isError: true);
                    ApplyHeaderUiState();
                    return;
                }
            }

            try
            {
                var result = _orderManager.MergeOrderInto(keepOrderId, mergeFromOrderId);
                if (!result.Success)
                {
                    SetStatusMessage(result.Error, isError: true);
                    return;
                }

                ClearMergeableOrder();
                BindOrderLines();
                ApplyHeaderUiState();
                UpdateDuplicateMergeState();
                pnlOrderHeader.Update();
                upnlOrderLines.Update();

                string linesNote = result.LinesMoved == 1
                    ? "1 line was moved."
                    : $"{result.LinesMoved} lines were moved.";
                string message = $"Orders merged. {linesNote}";
                if (MergeableOrderId > 0)
                    message += " Another duplicate order still exists — use Merge again if needed.";
                SetStatusMessage(message, isSuccess: true, log: false);
                LogOrderAudit(
                    "Orders merged",
                    $"from=#{mergeFromOrderId}; linesMoved={result.LinesMoved}");
            }
            catch (Exception ex)
            {
                ReportUserError("Error merging orders", ex);
            }
        }

        private void StorePendingAddItem(int itemId, double qty, int packagingId)
        {
            PendingLastOrder = false;
            PendingItemId = itemId;
            PendingQty = qty;
            PendingPackagingId = packagingId;
        }

        private void ShowOrderConflict(int existingOrderId)
        {
            ConflictOrderId = existingOrderId;
            litConflictMessage.Text =
                "<strong>Another order already exists</strong> for this contact on the required-by date.<br />" +
                "What would you like to do?";
            if (pnlAddLineConflictActions != null)
                pnlAddLineConflictActions.Visible = true;
            if (pnlMergePromptActions != null)
                pnlMergePromptActions.Visible = false;
            pnlOrderConflictShell.Visible = true;
            upnlOrderConflict?.Update();
            SetStatusMessage(
                "Another order exists for this delivery date. Choose how to continue.",
                isWarn: true,
                log: false);

            string shellId = pnlOrderConflictShell.ClientID;
            ScriptManager.RegisterStartupScript(
                this,
                GetType(),
                "scrollOrderConflict",
                $"var el = document.getElementById('{shellId}'); if (el) {{ el.scrollIntoView({{ behavior: 'smooth', block: 'start' }}); }}",
                true);
        }

        /// <summary>
        /// Shown when saving an existing order whose contact+date already has another open order.
        /// Asks clearly whether to merge (instead of a quiet green status line).
        /// </summary>
        private void ShowDuplicateMergePrompt(int duplicateOrderId)
        {
            SetMergeableOrder(duplicateOrderId);
            ConflictOrderId = duplicateOrderId;
            litConflictMessage.Text =
                "<strong>Another order already exists</strong> for this contact and delivery date.<br />" +
                "Do you want to merge that order into this one?<br />" +
                "<span class='small'>Merging moves all lines here and removes the other order.</span>";
            if (pnlAddLineConflictActions != null)
                pnlAddLineConflictActions.Visible = false;
            if (pnlMergePromptActions != null)
                pnlMergePromptActions.Visible = true;
            pnlOrderConflictShell.Visible = true;
            upnlOrderConflict?.Update();
            SetStatusMessage(
                "Another order exists for this contact and delivery date — choose whether to merge.",
                isWarn: true,
                log: false);

            string shellId = pnlOrderConflictShell.ClientID;
            ScriptManager.RegisterStartupScript(
                this,
                GetType(),
                "scrollMergePrompt",
                $"var el = document.getElementById('{shellId}'); if (el) {{ el.scrollIntoView({{ behavior: 'smooth', block: 'start' }}); }}",
                true);
        }

        private void HideDuplicateMergePrompt()
        {
            if (pnlMergePromptActions != null)
                pnlMergePromptActions.Visible = false;
            if (pnlOrderConflictShell != null && pnlAddLineConflictActions != null
                && !pnlAddLineConflictActions.Visible)
            {
                pnlOrderConflictShell.Visible = false;
            }

            upnlOrderConflict?.Update();
        }

        private void HideOrderConflict()
        {
            ConflictOrderId = 0;
            if (pnlAddLineConflictActions != null)
                pnlAddLineConflictActions.Visible = true;
            if (pnlMergePromptActions != null)
                pnlMergePromptActions.Visible = false;
            pnlOrderConflictShell.Visible = false;
            upnlOrderConflict?.Update();
        }

        protected void btnConfirmMergeDuplicate_Click(object sender, EventArgs e)
        {
            HideDuplicateMergePrompt();
            btnMerge_Click(sender, e);
        }

        protected void btnOpenDuplicateOrder_Click(object sender, EventArgs e)
        {
            int otherOrderId = ConflictOrderId > 0 ? ConflictOrderId : MergeableOrderId;
            HideDuplicateMergePrompt();
            if (otherOrderId > 0)
                Response.Redirect($"OrderDetail.aspx?{CONST_QRYSTR_ORDERID}={otherOrderId}", true);
        }

        protected void btnDismissMergePrompt_Click(object sender, EventArgs e)
        {
            HideDuplicateMergePrompt();
            SetStatusMessage(
                "Merge cancelled. Use the Merge button when you are ready, or change the delivery date before saving.",
                isWarn: true,
                log: false);
            ApplyHeaderUiState();
        }

        protected void btnOpenExistingOrder_Click(object sender, EventArgs e)
        {
            int existingOrderId = ConflictOrderId;
            ClearPendingConflictActions();
            HideOrderConflict();

            if (existingOrderId > 0)
                Response.Redirect($"OrderDetail.aspx?{CONST_QRYSTR_ORDERID}={existingOrderId}", true);
        }

        protected void btnUseExistingOrder_Click(object sender, EventArgs e)
        {
            int existingOrderId = ConflictOrderId;
            if (existingOrderId <= 0)
                return;

            try
            {
                if (PendingLastOrder)
                {
                    CompleteLastOrderItems(existingOrderId, wasDraftOrder: OrderId <= 0);
                    ClearPendingConflictActions();
                    HideOrderConflict();
                    return;
                }

                if (HasPendingAddItem)
                {
                    var addResult = _orderManager.AddOrderLineToOrder(
                        existingOrderId,
                        PendingItemId,
                        PendingQty,
                        PendingPackagingId);
                    if (!addResult.Success)
                    {
                        SetStatusMessage("Error adding item: " + addResult.Error, isError: true);
                        return;
                    }

                    LogOrderAudit(
                        "Item added",
                        FormatItemAuditDetails(PendingItemId, PendingQty, PendingPackagingId)
                        + "; via=merge-into-existing");

                    ClearPendingConflictActions();
                    HideOrderConflict();
                    HideNewOrderItemPanel();

                    if (OrderId <= 0)
                    {
                        ActivatePersistedOrder(existingOrderId, "Line merged into the existing order.");
                        return;
                    }

                    BindOrderLines();
                    ApplyHeaderUiState();
                    SetStatusMessage("Line merged into the existing order.", isSuccess: true, log: false);
                    pnlOrderHeader.Update();
                    RefreshNewItemPanel();
                    upnlOrderLines.Update();
                    return;
                }

                ClearPendingConflictActions();
                HideOrderConflict();
                ActivatePersistedOrder(existingOrderId, "Opened the existing order.");
            }
            catch (Exception ex)
            {
                ReportUserError("Error adding to existing order", ex);
            }
        }

        protected void btnCreateNewOrderAnyway_Click(object sender, EventArgs e)
        {
            var header = ReadHeaderFromControls();
            SetForceNewOrder(header);
            HideOrderConflict();

            try
            {
                if (PendingLastOrder)
                {
                    CompleteLastOrderItems(orderId: 0, wasDraftOrder: true, forceNewOrder: true);
                    ClearPendingConflictActions();
                    return;
                }

                if (HasPendingAddItem)
                {
                    var ensure = _orderManager.EnsureOrderHeader(header, forceNewOrder: true);
                    if (!ensure.Success)
                    {
                        SetStatusMessage(ensure.Error, isError: true);
                        return;
                    }

                    int itemId = PendingItemId;
                    double qty = PendingQty;
                    int packagingId = PendingPackagingId;
                    ClearPendingConflictActions();

                    var addResult = _orderManager.AddOrderLineToOrder(ensure.OrderId, itemId, qty, packagingId);
                    if (!addResult.Success)
                    {
                        SetStatusMessage("Error adding item: " + addResult.Error, isError: true);
                        return;
                    }

                    LogOrderAudit(
                        "Item added",
                        FormatItemAuditDetails(itemId, qty, packagingId) + "; via=create-new-anyway",
                        ensure.OrderId);

                    HideNewOrderItemPanel();
                    ActivatePersistedOrder(ensure.OrderId, "Order created. Item added.");
                    return;
                }

                ClearPendingConflictActions();
                SetStatusMessage("A new order will be created when you add items.", log: false);
            }
            catch (Exception ex)
            {
                ReportUserError("Error creating new order", ex);
            }
        }

        protected void btnDismissConflict_Click(object sender, EventArgs e)
        {
            ClearPendingConflictActions();
            HideOrderConflict();
            SetStatusMessage("Line not added.", log: false);
            RefreshNewItemPanel();
        }

        private void CompleteLastOrderItems(int orderId, bool wasDraftOrder, bool forceNewOrder = false,
            List<OrderManager.OrderLineData> lastItems = null)
        {
            long effectiveContactId = GetEffectiveContactId();
            int contactId = effectiveContactId > 0
                ? (int)effectiveContactId
                : ResolveContactIdFromCombo();
            if (contactId <= 0)
            {
                SetStatusMessage("Please select a contact first.", isError: true);
                return;
            }

            // Check for items before EnsureOrderHeader so an empty order is never created
            if (lastItems == null)
                lastItems = _orderManager.GetLastOrderItems(contactId, setDates: false);
            if (lastItems.Count == 0)
            {
                SetStatusMessage(NoLastOrderItemsMessage, isWarn: true);
                return;
            }

            var header = ReadHeaderFromControls();
            header.CustomerID = contactId;

            if (!TryValidateDeliverToSelection(out string deliverToError))
            {
                SetStatusMessage(deliverToError, isError: true);
                pnlOrderHeader.Update();
                return;
            }

            if (orderId <= 0)
            {
                var ensure = _orderManager.EnsureOrderHeader(header, forceNewOrder: forceNewOrder);
                if (ensure.IsConflict)
                {
                    ShowOrderConflict(ensure.ConflictingOrderId);
                    PendingLastOrder = true;
                    return;
                }

                if (!ensure.Success)
                {
                    SetStatusMessage(ensure.Error, isError: true);
                    return;
                }

                orderId = ensure.OrderId;
            }

            var lines = new List<OrderTblData>();
            foreach (var item in lastItems)
            {
                lines.Add(new OrderTblData
                {
                    CustomerID = contactId,
                    OrderDate = header.OrderDate,
                    PrepDate = header.PrepDate,
                    RequiredByDate = header.RequiredByDate,
                    ToBeDeliveredBy = header.ToBeDeliveredBy,
                    PurchaseOrder = header.PurchaseOrder,
                    Confirmed = header.Confirmed,
                    InvoiceDone = header.InvoiceDone,
                    Done = header.Done,
                    Notes = header.Notes,
                    ItemTypeID = item.ItemID,
                    QuantityOrdered = item.Qty,
                    PrepTypeID = item.PrepTypeID,
                    PackagingID = item.PackagingID
                });
            }

            var addResult = _orderManager.AddOrderLines(header, lines, orderId);
            if (!addResult.Success)
            {
                SetStatusMessage("Error adding last order items: " + addResult.Error, isError: true);
                return;
            }

            LogOrderAudit(
                "Last order items added",
                FormatSchedule(header) + "; " + string.Join("; ", lines.Select(l => FormatItemAuditDetails(l.ItemTypeID, l.QuantityOrdered, l.PackagingID))),
                addResult.OrderId);

            if (wasDraftOrder || OrderId <= 0)
            {
                ActivatePersistedOrder(addResult.OrderId, "Last order items added.");
                return;
            }

            BindOrderLines();
            ApplyHeaderUiState();
            SetStatusMessage("Last order items added.", isSuccess: true, log: false);
            pnlOrderHeader.Update();
            upnlOrderLines.Update();
        }

        #endregion

        #region Order lines

        private void BindOrderLines()
        {
            if (OrderId <= 0)
            {
                // Bind an empty list so EmptyDataTemplate ("Please add items…") always renders.
                gvOrderLines.DataSource = new List<OrderDetailData>();
                gvOrderLines.DataBind();
                // Keep hidden if the add-line form is open (no leftover empty square).
                gvOrderLines.Visible = pnlNewItem == null || !pnlNewItem.Visible;
                if (upnlOrderLines != null && upnlOrderLines.UpdateMode == UpdatePanelUpdateMode.Conditional)
                    upnlOrderLines.Update();
                return;
            }

            gvOrderLines.DataSource = _orderManager.GetOrderLines(OrderId);
            gvOrderLines.DataBind();
            gvOrderLines.Visible = true;
            upnlOrderLines.Update();
        }

        protected void btnNewItem_Click(object sender, EventArgs e)
        {
            if (!ShouldEnableNewItemButton())
            {
                long contactId = GetEffectiveContactId();
                string contactName = GetSelectedContactDisplayName() ?? string.Empty;
                bool needsNotes = contactId == SystemConstants.CustomerConstants.SundryCustomerID
                    || contactName.StartsWith(SystemConstants.CustomerConstants.SundryCustomerNamePrefix, StringComparison.OrdinalIgnoreCase);

                SetStatusMessage(
                    needsNotes
                        ? "Enter notes (more than 1 character) for ZZName before adding items."
                        : "Please select a contact before adding items.",
                    isError: true);
                return;
            }

            SetNewItemPanelVisible(true);
            BindNewItemLookups();
            SetStatusMessage(string.Empty, log: false);
            RefreshNewItemPanel();
        }

        protected void btnCancel_Click(object sender, EventArgs e) => HideNewOrderItemPanel();

        private void HideNewOrderItemPanel()
        {
            SetNewItemPanelVisible(false);
            RefreshNewItemPanel();
        }

        protected void btnAdd_Click(object sender, EventArgs e)
        {
            try
            {
                var header = ReadHeaderFromControls();
                if (header.CustomerID <= 0)
                {
                    int contactId = ResolveContactIdFromCombo();
                    if (contactId > 0)
                        header.CustomerID = contactId;
                }

                if (header.CustomerID <= 0)
                {
                    SetStatusMessage("Please select a contact before adding items.", isError: true);
                    return;
                }

                if (!TryValidateDeliverToSelection(out string deliverToError))
                {
                    SetStatusMessage(deliverToError, isError: true);
                    pnlOrderHeader.Update();
                    return;
                }

                int itemId = ResolveComboIntValue(cboNewItemDesc);
                if (itemId <= 0)
                {
                    SetStatusMessage("Please select an item.", isError: true);
                    return;
                }

                if (string.IsNullOrEmpty(tbxNewQuantityOrdered?.Text))
                {
                    SetStatusMessage("Please enter a quantity.", isError: true);
                    return;
                }

                double qty = SystemConstants.FormatConstants.OrderLineQtyAtLeastOne(
                    Convert.ToDouble(tbxNewQuantityOrdered.Text));
                int packagingId = ResolveComboIntValue(cboNewPackaging);

                int orderId = OrderId;
                bool isNewOrder = orderId <= 0;

                if (isNewOrder)
                {
                    var ensure = _orderManager.EnsureOrderHeader(header, forceNewOrder: ShouldForceNewOrder(header));
                    if (ensure.IsConflict)
                    {
                        StorePendingAddItem(itemId, qty, packagingId);
                        ShowOrderConflict(ensure.ConflictingOrderId);
                        RefreshNewItemPanel();
                        return;
                    }

                    if (!ensure.Success)
                    {
                        SetStatusMessage(ensure.Error, isError: true);
                        return;
                    }

                    orderId = ensure.OrderId;
                }

                var addResult = _orderManager.AddOrderLineToOrder(orderId, itemId, qty, packagingId);
                if (!addResult.Success)
                {
                    SetStatusMessage("Error adding item: " + addResult.Error, isError: true);
                    return;
                }

                LogOrderAudit("Item added", FormatItemAuditDetails(itemId, qty, packagingId), orderId);

                if (isNewOrder)
                {
                    ActivatePersistedOrder(orderId, "Order created. Item added.");
                    return;
                }

                HideNewOrderItemPanel();
                BindOrderLines();
                ApplyHeaderUiState();
                SetStatusMessage("Item added.", isSuccess: true, log: false);
                pnlOrderHeader.Update();
                RefreshNewItemPanel();
                upnlOrderLines.Update();
            }
            catch (Exception ex)
            {
                ReportUserError("Error adding item", ex);
            }
        }

        protected void btnLastOrder_Click(object sender, EventArgs e)
        {
            long effectiveContactId = GetEffectiveContactId();
            int contactId = effectiveContactId > 0
                ? (int)effectiveContactId
                : ResolveContactIdFromCombo();
            if (contactId <= 0)
            {
                SetStatusMessage("Please select a contact first.", isError: true);
                pnlOrderHeader.Update();
                return;
            }

            try
            {
                var lastItems = _orderManager.GetLastOrderItems(contactId, setDates: false);
                if (lastItems.Count == 0)
                {
                    SetStatusMessage(NoLastOrderItemsMessage, isWarn: true);
                    return;
                }

                bool wasDraftOrder = OrderId <= 0;
                var header = ReadHeaderFromControls();
                header.CustomerID = contactId;

                int orderId = OrderId;
                if (orderId <= 0)
                {
                    var ensure = _orderManager.EnsureOrderHeader(header, forceNewOrder: ShouldForceNewOrder(header));
                    if (ensure.IsConflict)
                    {
                        PendingLastOrder = true;
                        PendingItemId = 0;
                        PendingQty = 0;
                        PendingPackagingId = 0;
                        ShowOrderConflict(ensure.ConflictingOrderId);
                        return;
                    }

                    if (!ensure.Success)
                    {
                        SetStatusMessage(ensure.Error, isError: true);
                        return;
                    }

                    orderId = ensure.OrderId;
                }

                CompleteLastOrderItems(orderId, wasDraftOrder, lastItems: lastItems);
            }
            catch (Exception ex)
            {
                ReportUserError("Error loading last order", ex);
                RefreshStatusPanel();
            }
        }

        protected void gvOrderLines_RowUpdated(object sender, GridViewUpdatedEventArgs e)
        {
            gvOrderLines.EditIndex = -1;
            BindOrderLines();
        }

        protected void gvOrderLines_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvOrderLines.EditIndex = -1;
            BindOrderLines();
        }

        protected void gvOrderLines_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvOrderLines.EditIndex = e.NewEditIndex;
            BindOrderLines();
        }

        protected void gvOrderLines_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            e.Cancel = true;
            if (TrySaveEditedOrderLine(e.RowIndex, exitEditMode: true))
                SetStatusMessage("Line updated.", isSuccess: true, log: false);
        }

        private bool TrySaveActiveOrderLineEdit(bool exitEditMode)
        {
            if (gvOrderLines == null || gvOrderLines.EditIndex < 0)
                return true;

            return TrySaveEditedOrderLine(gvOrderLines.EditIndex, exitEditMode);
        }

        private bool TrySaveEditedOrderLine(int rowIndex, bool exitEditMode)
        {
            if (rowIndex < 0 || rowIndex >= gvOrderLines.DataKeys.Count)
            {
                SetStatusMessage("Could not identify the order line to update.", isError: true);
                return false;
            }

            if (rowIndex >= gvOrderLines.Rows.Count)
            {
                SetStatusMessage("Could not read the edited order line.", isError: true);
                return false;
            }

            long orderLineId = Convert.ToInt64(gvOrderLines.DataKeys[rowIndex].Value);
            GridViewRow row = gvOrderLines.Rows[rowIndex];
            OrderDetailData existingLine = _orderManager.GetOrderLines(OrderId)
                .FirstOrDefault(l => l.OrderLineID == orderLineId);

            var itemCombo = row.FindControl(CONST_ORDERLINE_ITEM_COMBOBOX_ID) as ComboBox;
            var packagingCombo = row.FindControl(CONST_ORDERLINE_PACKAGING_COMBOBOX_ID) as ComboBox;
            var hdnItem = row.FindControl(CONST_ORDERLINE_HIDDENFIELD_ITEM_ID) as HiddenField;
            var hdnPackaging = row.FindControl(CONST_ORDERLINE_HIDDENFIELD_PACKAGING_ID) as HiddenField;

            int itemId = ResolveGridEditComboValue(
                itemCombo,
                hdnItem,
                existingLine,
                line => line.ItemTypeID,
                BindItemCombo,
                GetItemDescById,
                allowZero: false,
                "0",
                "--Invalid Item--",
                inactiveSuffix: false);

            int packagingId = ResolveGridEditComboValue(
                packagingCombo,
                hdnPackaging,
                existingLine,
                line => line.PackagingID,
                BindPackagingCombo,
                GetPackagingDesc,
                allowZero: true,
                "0",
                "n/a",
                inactiveSuffix: true);

            if (!TryGetUpdatedQuantity(row, out double qty))
            {
                SetStatusMessage("Please enter a valid quantity.", isError: true);
                return false;
            }

            qty = SystemConstants.FormatConstants.OrderLineQtyAtLeastOne(qty);

            if (itemId <= 0)
            {
                SetStatusMessage("Please select an item.", isError: true);
                return false;
            }

            var header = ReadHeaderFromControls();
            if (!_orderManager.UpdateOrderLine(orderLineId, header.CustomerID, itemId, header.RequiredByDate, qty, packagingId))
            {
                SetStatusMessage("Error updating order line.", isError: true);
                return false;
            }

            string oldItem = existingLine != null
                ? $"{GetItemDescById(existingLine.ItemTypeID)} (ID={existingLine.ItemTypeID})"
                : "(unknown)";
            string newItem = $"{GetItemDescById(itemId)} (ID={itemId})";
            double oldQty = existingLine?.QuantityOrdered ?? 0;
            int oldPack = existingLine?.PackagingID ?? 0;
            LogOrderAudit(
                "Line updated",
                $"OrderLineID={orderLineId}; Item {oldItem}->{newItem}; Qty {oldQty}->{qty}; Prep {oldPack}->{packagingId}");

            if (exitEditMode)
                gvOrderLines.EditIndex = -1;

            BindOrderLines();
            return true;
        }

        private int ResolveGridEditComboValue(
            ComboBox combo,
            HiddenField hidden,
            OrderDetailData existingLine,
            Func<OrderDetailData, int> getExistingId,
            Action<ComboBox> bindCombo,
            Func<int, string> getDescription,
            bool allowZero,
            string fallbackValue,
            string fallbackText,
            bool inactiveSuffix)
        {
            if (combo == null)
                return existingLine != null ? getExistingId(existingLine) : 0;

            string postedText = null;
            int? postedIndex = null;
            if (Request.Form != null)
            {
                string textKey = FindComboTextBoxFormKey(combo);
                if (!string.IsNullOrEmpty(textKey))
                    postedText = Request.Form[textKey]?.Trim();

                string hiddenKey = FindComboHiddenFieldFormKey(combo);
                if (!string.IsNullOrEmpty(hiddenKey)
                    && int.TryParse(Request.Form[hiddenKey]?.Trim(), out int parsedIndex))
                {
                    postedIndex = parsedIndex;
                }
            }

            bindCombo(combo);

            if (existingLine != null)
            {
                EnsureComboBoxSelection(
                    combo,
                    getExistingId(existingLine),
                    getDescription,
                    fallbackValue,
                    fallbackText,
                    inactiveSuffix);
            }

            if (!string.IsNullOrWhiteSpace(postedText))
            {
                for (int i = 0; i < combo.Items.Count; i++)
                {
                    if (!ComboItemTextMatches(combo.Items[i].Text, postedText))
                        continue;

                    if (int.TryParse(combo.Items[i].Value, out int matchedId) && (matchedId > 0 || allowZero))
                        return matchedId;
                }
            }

            if (postedIndex.HasValue
                && postedIndex.Value >= 0
                && postedIndex.Value < combo.Items.Count
                && int.TryParse(combo.Items[postedIndex.Value].Value, out int indexedId)
                && (indexedId > 0 || allowZero))
            {
                return indexedId;
            }

            if (TryGetComboIntValue(combo, allowZero, out int resolvedId))
                return resolvedId;

            int hiddenId = ReadPostedHiddenFieldInt(hidden);
            if (hiddenId > 0 || (allowZero && hiddenId == 0))
                return hiddenId;

            return existingLine != null ? getExistingId(existingLine) : (allowZero ? 0 : 0);
        }

        private static bool ComboItemTextMatches(string itemText, string postedText)
        {
            if (string.IsNullOrWhiteSpace(itemText) || string.IsNullOrWhiteSpace(postedText))
                return false;

            string item = itemText.Trim();
            string posted = postedText.Trim();
            if (string.Equals(item, posted, StringComparison.OrdinalIgnoreCase))
                return true;

            if (item.StartsWith(posted, StringComparison.OrdinalIgnoreCase))
                return true;

            const string inactiveSuffix = "(Inactive)";
            if (item.EndsWith(inactiveSuffix, StringComparison.OrdinalIgnoreCase))
            {
                string withoutInactive = item.Substring(0, item.Length - inactiveSuffix.Length).TrimEnd();
                if (string.Equals(withoutInactive, posted, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private bool TryGetUpdatedQuantity(GridViewRow row, out double qty)
        {
            return TryGetUpdatedQuantity(null, row, out qty);
        }

        private bool TryGetUpdatedQuantity(GridViewUpdateEventArgs e, GridViewRow row, out double qty)
        {
            qty = 0;
            if (e?.NewValues != null && e.NewValues.Contains("QuantityOrdered") && e.NewValues["QuantityOrdered"] != null)
            {
                qty = SystemConstants.FormatConstants.OrderLineQtyAtLeastOne(Convert.ToDouble(e.NewValues["QuantityOrdered"]));
                return true;
            }

            var qtyBox = row.FindControl("tbxQuantityOrdered") as TextBox;
            if (TryReadPostedDouble(qtyBox, out qty))
            {
                qty = SystemConstants.FormatConstants.OrderLineQtyAtLeastOne(qty);
                return true;
            }

            if (Request.Form == null)
                return false;

            foreach (string key in Request.Form.AllKeys)
            {
                if (string.IsNullOrEmpty(key) || !key.EndsWith("tbxQuantityOrdered", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (double.TryParse(Request.Form[key], out qty))
                {
                    qty = SystemConstants.FormatConstants.OrderLineQtyAtLeastOne(qty);
                    return true;
                }
            }

            return false;
        }

        private int ReadPostedHiddenFieldInt(HiddenField field)
        {
            if (field == null)
                return 0;

            string value = ReadPostedHiddenFieldValue(field);
            return int.TryParse(value, out int id) ? id : 0;
        }

        private string ReadPostedHiddenFieldValue(HiddenField field)
        {
            if (field == null)
                return string.Empty;

            if (Request.Form == null)
                return field.Value ?? string.Empty;

            string formKey = field.UniqueID.Replace('$', '_');
            return Request.Form[formKey] ?? field.Value ?? string.Empty;
        }

        protected void gvOrderLines_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName == "MoveOneDayOn")
            {
                if (OrderId <= 0)
                {
                    SetStatusMessage("Save the order before moving a line.", isError: true);
                    return;
                }

                if (!int.TryParse(e.CommandArgument?.ToString(), out int orderLineId) || orderLineId <= 0)
                {
                    SetStatusMessage("Could not identify the order line to move.", isError: true);
                    return;
                }

                var result = _orderManager.MoveOrderLineToNextWorkingDay(OrderId, orderLineId);
                if (!result.Success)
                {
                    SetStatusMessage(result.Error, isError: true);
                    return;
                }

                if (result.MovedWholeOrder)
                {
                    var header = _orderManager.GetOrderHeader(result.TargetOrderId);
                    if (header != null)
                        BindHeaderToControls(header);
                }
                else if (result.SourceOrderRemoved || result.TargetOrderId != OrderId)
                {
                    // Line left this order — stay on remaining lines, or open the target if source was removed.
                    if (result.SourceOrderRemoved && result.TargetOrderId > 0)
                    {
                        Response.Redirect(ResolveUrl("~/Pages/OrderDetail.aspx?OrderID=" + result.TargetOrderId), false);
                        Context.ApplicationInstance.CompleteRequest();
                        return;
                    }
                }

                BindOrderLines();
                UpdateDuplicateMergeState();
                ApplyHeaderUiState();
                upnlOrderLines.Update();
                pnlOrderHeader.Update();

                if (result.MovedWholeOrder)
                {
                    string orderLink = BuildOrderDetailLink(result.TargetOrderId, "Open order");
                    SetStatusMessage(
                        $"Order rescheduled to delivery {result.NewRequiredByDate:yyyy-MM-dd} (prep unchanged). {orderLink}",
                        isSuccess: true,
                        logMessage: $"Order {result.TargetOrderId} rescheduled to delivery {result.NewRequiredByDate:yyyy-MM-dd} (prep unchanged).");
                }
                else
                {
                    string orderLink = BuildOrderDetailLink(result.TargetOrderId, "Open order");
                    SetStatusMessage(
                        $"Line moved to a new order for delivery {result.NewRequiredByDate:yyyy-MM-dd}. {orderLink}",
                        isSuccess: true,
                        logMessage: $"Line moved to new order {result.TargetOrderId} (delivery {result.NewRequiredByDate:yyyy-MM-dd}).");
                }
            }
            else if (e.CommandName == "DeleteOrder")
            {
                DeleteOrderLine(e.CommandArgument.ToString());
                BindOrderLines();
                pnlOrderHeader.Update();
            }
        }

        protected void gvOrderLines_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow)
                return;
            if ((e.Row.RowState & DataControlRowState.Edit) == 0)
                return;

            var line = e.Row.DataItem as OrderDetailData;
            if (line == null)
                return;

            var itemCombo = e.Row.FindControl(CONST_ORDERLINE_ITEM_COMBOBOX_ID) as ComboBox;
            if (itemCombo != null)
            {
                BindItemCombo(itemCombo);
                EnsureComboBoxSelection(
                    itemCombo,
                    line.ItemTypeID, GetItemDescById, "0", "--Invalid Item--", inactiveSuffix: false);
            }

            var packagingCombo = e.Row.FindControl(CONST_ORDERLINE_PACKAGING_COMBOBOX_ID) as ComboBox;
            if (packagingCombo != null)
            {
                BindPackagingCombo(packagingCombo);
                EnsureComboBoxSelection(
                    packagingCombo,
                    line.PackagingID, GetPackagingDesc, "0", "n/a", inactiveSuffix: true);
            }
        }

        public void DeleteOrderLine(string orderLineId)
        {
            string result = _orderManager.DeleteOrderLine(Convert.ToInt32(orderLineId));
            if (string.IsNullOrEmpty(result))
            {
                LogOrderAudit("Item deleted", $"OrderLineID={orderLineId}");
                SetStatusMessage("Item deleted.", isSuccess: true, log: false);
            }
            else
                SetStatusMessage("Error deleting item: " + result, isError: true);
        }

        #endregion

        #region Footer actions

        protected void btnConfirmOrder_Click(object sender, EventArgs e)
        {
            if (OrderId <= 0)
            {
                SetStatusMessage("Save the order before sending confirmation.", isError: true);
                return;
            }

            // Persist unsaved header/line edits before emailing (same pattern as Order Done).
            bool headerDirty = hdnHeaderDirty != null && hdnHeaderDirty.Value == "1";
            if (headerDirty)
            {
                if (!TrySaveOrderChanges(navigatingAway: false))
                    return;
            }

            string contactId = GetEffectiveContactId().ToString();
            ContactEmailDetails contact = GetEmailDetails(contactId);
            OrderHeaderData header = ReadHeaderFromControls();
            header.OrderID = OrderId;

            var orderLines = BuildLineListFromGrid();
            string notes = header.Notes ?? string.Empty;
            var emailManager = new OrderDetailManager();
            bool success = emailManager.SendOrderConfirmation(contact, header, orderLines, notes, out string statusMsg);

            string recipient = contact?.EmailAddress;
            if (string.IsNullOrWhiteSpace(recipient))
                recipient = "(no email)";

            if (success)
                LogOrderAudit("Confirmation email sent", $"to={recipient}; status=OK");
            else
                LogOrderAudit("Confirmation email failed", $"to={recipient}; {GetShortUserMessage(statusMsg)}");

            string displayMessage = success ? statusMsg : FormatEmailSendError(statusMsg);
            SetStatusMessage(displayMessage, isError: !success, isSuccess: success, log: false);
        }

        private static string FormatEmailSendError(string fullMessage)
        {
            if (string.IsNullOrWhiteSpace(fullMessage))
                return "Error sending email. See App_Data/email.log for details.";

            string detail = GetShortUserMessage(fullMessage);
            detail = detail.Replace("ERROR:", string.Empty).Trim();

            int messageIndex = detail.IndexOf("Message:", StringComparison.OrdinalIgnoreCase);
            if (detail.StartsWith("Exception Type:", StringComparison.OrdinalIgnoreCase) && messageIndex >= 0)
                detail = detail.Substring(messageIndex + "Message:".Length).Trim();

            if (detail.IndexOf("connection attempt failed", StringComparison.OrdinalIgnoreCase) >= 0
                || detail.IndexOf("connected host has failed", StringComparison.OrdinalIgnoreCase) >= 0
                || detail.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string host = ConfigHelper.GetString("EMailSMTP", "SMTP server");
                string port = ConfigHelper.GetString("EMailPort", "587");
                return $"Mail server {host}:{port} is reachable but SMTP did not complete (TLS or login timed out). " +
                    "Check EMailLogIn/EMailPassword, that SMTP AUTH is enabled for the mailbox, and try increasing EmailTimeout in Web.config. " +
                    "See App_Data/email.log for details.";
            }

            if (detail.IndexOf("535", StringComparison.OrdinalIgnoreCase) >= 0
                || detail.IndexOf("credentials were incorrect", StringComparison.OrdinalIgnoreCase) >= 0
                || detail.IndexOf("Authentication unsuccessful", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string login = ConfigHelper.GetString("EMailLogIn", "SMTP login");
                return $"SMTP login failed for {login}. Update EMailPassword in Web.config (or Email Diagnostics → Save to Web.config), " +
                    "confirm the password works in Outlook, and ensure SMTP AUTH is enabled for that mailbox in Microsoft 365 admin. " +
                    "Office 365 on port 587 needs StartTls — a passing combo test on '587 None' does not count.";
            }

            if (detail.StartsWith("Error sending email", StringComparison.OrdinalIgnoreCase))
                return detail;

            return $"Error sending email: {detail}";
        }

        protected void btnOrderDelivered_Click(object sender, EventArgs e)
        {
            if (OrderId <= 0)
                return;

            // Client confirmSaveThenContinue posts with hdnHeaderDirty=1 when the user agreed to save first.
            bool headerDirty = hdnHeaderDirty != null && hdnHeaderDirty.Value == "1";
            if (headerDirty)
            {
                if (!TrySaveOrderChanges(navigatingAway: true))
                    return;
            }

            // Always build Order Done from persisted OrderID data — not from the grid/controls.
            // DeliverySheet Done (?Delivered=Y) must work even if the UI bind path changes.
            if (!_orderManager.CompleteOrderDeliveryByOrderId(OrderId))
            {
                SetStatusMessage("Error preparing order done workflow. The order may have no lines.", isError: true);
                return;
            }

            Response.Redirect($"OrderDone.aspx?OrderID={OrderId}", true);
        }

        protected void btnCancelled_Click(object sender, EventArgs e)
        {
            if (!SecurityManager.IsAdmin() || OrderId <= 0)
                return;

            string result = _orderManager.DeleteOrderItem(OrderId);
            if (!string.IsNullOrEmpty(result))
            {
                SetStatusMessage(result, isError: true);
                return;
            }

            Response.Redirect("DeliverySheet.aspx", true);
        }

        protected void btnBack_Click(object sender, ImageClickEventArgs e)
        {
            Response.Redirect(GetReturnUrl(), true);
        }

        protected void btnNewOrder_Click(object sender, EventArgs e)
        {
            // PostBackUrl left IsPostBack=true on the target page, so InitializeNewOrder never ran.
            Response.Redirect(ResolveUrl("~/Pages/OrderDetail.aspx?NewOrder=true"), true);
        }

        protected void btnUnDoDone_Click(object sender, EventArgs e)
        {
            if (OrderId <= 0)
                return;

            string undoResult = _orderManager.UnDoOrderItem(OrderId);
            bool undoOk = string.IsNullOrEmpty(undoResult);
            SetStatusMessage(
                undoOk ? "Order undo completed." : undoResult,
                isSuccess: undoOk,
                isError: !undoOk);
            var header = _orderManager.GetOrderHeader(OrderId);
            if (header != null)
                BindHeaderToControls(header);

            BindOrderLines();
            ApplyHeaderUiState();
            pnlOrderHeader.Update();
        }

        protected void MarkItemAsInvoiced()
        {
            if (OrderId <= 0)
                return;

            string markResult = _orderManager.MarkItemAsInvoiced(OrderId);
            if (!string.IsNullOrEmpty(markResult))
            {
                SetStatusMessage(markResult, isError: true);
                pnlOrderHeader.Update();
                return;
            }

            var header = _orderManager.GetOrderHeader(OrderId);
            if (header != null)
                BindHeaderToControls(header);

            // Lines were loaded before this call (DeliverySheet Invoiced=Y path).
            // Drop Invoiced=Y from the browser URL so refresh does not re-enter the action.
            string cleanUrl = ResolveUrl($"~/Pages/OrderDetail.aspx?{CONST_QRYSTR_ORDERID}={OrderId}");
            ScriptManager.RegisterStartupScript(
                this,
                GetType(),
                "orderInvoicedUrlSync",
                $"if (window.history && window.history.replaceState) {{ window.history.replaceState(null, document.title, '{cleanUrl}'); }}",
                true);

            // Audit line is written in OrderManager.MarkItemAsInvoiced (do not also log status).
            SetStatusMessage("Order marked as invoiced.", isSuccess: true, log: false);
            pnlOrderHeader.Update();
            upnlOrderLines.Update();
        }

        #endregion

        #region Contact helpers

        /// <summary>
        /// Populates the contact combo from ContactsRepository via OrderManager.
        /// Called on initial page load only — not on postback (ViewState keeps the list stable).
        /// </summary>
        private void BindContactDropdown()
        {
            if (cboContacts == null)
                return;

            cboContacts.Items.Clear();
            cboContacts.Items.Add(new ListItem("none", "0"));

            foreach (var contact in _orderManager.GetContactLookups())
            {
                cboContacts.Items.Add(new ListItem(
                    contact.CompanyName,
                    contact.ContactID.ToString()));
            }
        }

        private void SetContactById(string ContactID)
        {
            if (!int.TryParse(ContactID, out int id) || id <= 0)
                return;

            SelectContactInCombo(id);
            if (OrderId <= 0)
                ApplyContactPreferences(id);
            SetHeaderFieldsEnabled(true);
            btnLastOrder.Visible = true;
            if (OrderId <= 0)
                ClearDraftConflictState();
            UpdateNewItemButtonState();
        }

        private void SetContactByName(string companyName, string contactName, string email)
        {
            var result = _orderManager.SetCustomerPreferencesByContact(companyName, contactName, email);
            if (!result.Success)
            {
                SetStatusMessage(result.ErrorMessage, isError: true);
                return;
            }

            SelectContactInCombo(result.CustomerID);
            if (result.UseSundryCustomer && !string.IsNullOrEmpty(result.NoteText))
                tbxNotes.Text = result.NoteText;

            if (OrderId <= 0)
                ApplyContactPreferences((int)result.CustomerID);
            SetHeaderFieldsEnabled(true);
            btnLastOrder.Visible = true;
            if (OrderId <= 0)
                ClearDraftConflictState();
            UpdateNewItemButtonState();
        }

        private void SelectContactInCombo(long contactId)
        {
            SetContactId((int)contactId);
            UpdateContactLink(contactId);

            if (cboContacts == null)
                return;

            if (contactId <= 0)
            {
                cboContacts.ClearSelection();
                if (!IsPostBack)
                    cboContacts.Text = string.Empty;
                return;
            }

            string idStr = contactId.ToString();
            ListItem item = cboContacts.Items.FindByValue(idStr);
            if (item == null)
            {
                var contact = new ContactsRepository().GetById((int)contactId);
                string companyName = contact?.CompanyName;
                if (string.IsNullOrWhiteSpace(companyName))
                    companyName = new ContactsRepository().GetContactNameById((int)contactId);
                if (string.IsNullOrWhiteSpace(companyName))
                    companyName = $"Contact #{contactId}";

                companyName = LookupFormatter.FormatLookupText(companyName, contact?.Enabled);
                item = new ListItem(companyName, idStr);
                cboContacts.Items.Add(item);
            }

            cboContacts.ClearSelection();
            item.Selected = true;
            if (!IsPostBack)
                cboContacts.Text = item.Text;
        }

        private void BindDeliveryPersonDropdown(bool forceRebind, int? preservePersonId = null)
        {
            if (!forceRebind && ddlToBeDeliveredBy.Items.Count > 1)
                return;

            int restoreId = preservePersonId ?? 0;
            if (!preservePersonId.HasValue
                && TryGetListControlValue(ddlToBeDeliveredBy, out string currentValue)
                && int.TryParse(currentValue, out int current)
                && current > 0)
            {
                restoreId = current;
            }

            ddlToBeDeliveredBy.ClearSelection();
            ddlToBeDeliveredBy.Items.Clear();

            ddlToBeDeliveredBy.DataSource = _orderManager.GetDeliveryPersons();
            ddlToBeDeliveredBy.DataTextField = nameof(Person.Abbreviation);
            ddlToBeDeliveredBy.DataValueField = nameof(Person.PersonID);
            ddlToBeDeliveredBy.DataBind();
            if (ddlToBeDeliveredBy.Items.FindByValue("0") == null)
                ddlToBeDeliveredBy.Items.Insert(0, new ListItem("n/a", "0"));

            if (restoreId > 0)
            {
                ListItem restoreItem = ddlToBeDeliveredBy.Items.FindByValue(restoreId.ToString());
                if (restoreItem != null)
                    restoreItem.Selected = true;
            }
        }

        private void ReportUserError(string context, Exception ex)
        {
            string detail = ex?.GetBaseException()?.Message;
            if (string.IsNullOrWhiteSpace(detail))
                detail = "Unknown error";

            SetStatusMessage($"{context}: {detail}", isError: true);
            AppLogger.WriteError(
                SystemConstants.LogTypes.Orders,
                $"{context}: {ex}",
                nameof(OrderDetail));
        }

        private static string GetShortUserMessage(string fullMessage)
        {
            if (string.IsNullOrWhiteSpace(fullMessage))
                return string.Empty;

            int stackIndex = fullMessage.IndexOf("Stack Trace:", StringComparison.OrdinalIgnoreCase);
            string message = stackIndex > 0 ? fullMessage.Substring(0, stackIndex).Trim() : fullMessage.Trim();
            return message.Length > 400 ? message.Substring(0, 397) + "..." : message;
        }

        private void BindNewItemLookups()
        {
            BindItemCombo(cboNewItemDesc);
            BindPackagingCombo(cboNewPackaging);
        }

        private void BindItemCombo(ComboBox combo)
        {
            if (combo == null)
                return;

            combo.ClearSelection();
            combo.Items.Clear();
            combo.DataSource = _orderManager.GetItemLookups();
            combo.DataTextField = nameof(OrderItemLookup.ItemDesc);
            combo.DataValueField = nameof(OrderItemLookup.ItemTypeID);
            combo.DataBind();
        }

        private void BindPackagingCombo(ComboBox combo)
        {
            if (combo == null)
                return;

            combo.ClearSelection();
            combo.Items.Clear();
            combo.DataSource = _orderManager.GetPackagingLookups();
            combo.DataTextField = nameof(OrderPackagingLookup.Description);
            combo.DataValueField = nameof(OrderPackagingLookup.PackagingID);
            combo.DataBind();

            if (combo.Items.FindByValue("0") == null)
                combo.Items.Insert(0, new ListItem("n/a", "0"));
        }

        private void UpdateContactLink(long ContactID)
        {
            if (hlContactHdr == null)
                return;

            if (ContactID > 0)
            {
                hlContactHdr.NavigateUrl = $"~/Pages/ContactDetails.aspx?ID={ContactID}";
                hlContactHdr.Enabled = true;
            }
            else
            {
                hlContactHdr.NavigateUrl = "#";
                hlContactHdr.Enabled = false;
            }
        }

        private long GetEffectiveContactId()
        {
            int id = CurrentContactId;
            if (id > 0)
                return id;

            if (OrderId > 0)
            {
                var header = _orderManager.GetOrderHeader(OrderId);
                if (header != null && header.CustomerID > 0)
                    return header.CustomerID;
            }

            return 0;
        }

        /// <summary>
        /// Disabled combos do not post back; re-select contact from the saved order for display.
        /// On postback the ComboBox already has the user's selection — re-applying breaks Ajax Toolkit.
        /// </summary>
        private void EnsureContactDisplayed()
        {
            if (cboContacts == null || IsPostBack)
                return;

            long contactId = GetEffectiveContactId();
            if (contactId > 0)
                SelectContactInCombo(contactId);
        }

        private int ResolveContactIdFromCombo()
        {
            int id = CurrentContactId;
            if (id > 0)
                return id;

            return TryResolveContactIdFromComboPostback(out id) ? id : 0;
        }

        /// <summary>
        /// Resolves contact id from raw form postback only — never reads ComboBox.SelectedValue/Text/SelectedItem.
        /// Ajax Toolkit HiddenField posts list index; ViewState may hold a stale contact id that makes SelectedValue throw.
        /// </summary>
        private bool TryResolveContactIdFromComboPostback(out int contactId)
        {
            contactId = 0;
            if (cboContacts == null || Request.Form == null)
                return false;

            string hiddenFieldKey = FindComboHiddenFieldFormKey(cboContacts);
            if (!string.IsNullOrEmpty(hiddenFieldKey)
                && int.TryParse(Request.Form[hiddenFieldKey]?.Trim(), out int postedIndex)
                && postedIndex > 0
                && postedIndex < cboContacts.Items.Count
                && TryParseContactListValue(cboContacts.Items[postedIndex].Value, out contactId))
            {
                return true;
            }

            string textBoxKey = FindComboTextBoxFormKey(cboContacts);
            if (!string.IsNullOrEmpty(textBoxKey))
            {
                string postedText = Request.Form[textBoxKey]?.Trim();
                if (!string.IsNullOrWhiteSpace(postedText))
                {
                    contactId = ResolveContactIdFromDisplayText(postedText);
                    if (contactId > 0)
                        return true;
                }
            }

            return false;
        }

        private static bool TryGetListControlValue(ListControl list, out string value)
        {
            value = null;
            if (list == null || list.SelectedIndex < 0 || list.SelectedIndex >= list.Items.Count)
                return false;

            value = list.Items[list.SelectedIndex].Value;
            return !string.IsNullOrEmpty(value);
        }

        private string FindComboHiddenFieldFormKey(Control combo)
        {
            if (Request.Form == null || combo == null)
                return null;

            foreach (string key in Request.Form.AllKeys)
            {
                if (string.IsNullOrEmpty(key))
                    continue;

                if (key.IndexOf(combo.ID, StringComparison.OrdinalIgnoreCase) >= 0
                    && key.IndexOf("HiddenField", StringComparison.OrdinalIgnoreCase) >= 0)
                    return key;
            }

            return null;
        }

        private string FindComboTextBoxFormKey(Control combo)
        {
            if (Request.Form == null || combo == null)
                return null;

            foreach (string key in Request.Form.AllKeys)
            {
                if (string.IsNullOrEmpty(key))
                    continue;

                if (key.IndexOf(combo.ID, StringComparison.OrdinalIgnoreCase) >= 0
                    && key.IndexOf("TextBox", StringComparison.OrdinalIgnoreCase) >= 0)
                    return key;
            }

            return null;
        }

        private int ResolveContactIdByCompanyName(string displayText)
        {
            string name = StripDisabledLookupPrefix(displayText?.Trim() ?? string.Empty);
            if (string.IsNullOrEmpty(name))
                return 0;

            var contact = new ContactsRepository().GetByContactNamePreferEnabled(name);
            return contact?.ContactID ?? 0;
        }

        private int ResolveContactIdFromDisplayText(string displayText)
        {
            if (string.IsNullOrWhiteSpace(displayText)
                || string.Equals(displayText.Trim(), "none", StringComparison.OrdinalIgnoreCase))
                return 0;

            if (cboContacts == null)
                return ResolveContactIdByCompanyName(displayText.Trim());

            string text = displayText.Trim();
            int enabledMatch = 0;
            int disabledMatch = 0;
            foreach (ListItem item in cboContacts.Items)
            {
                if (!ContactDisplayTextMatches(item.Text, text))
                    continue;

                if (!int.TryParse(NormalizeContactId(item.Value), out int id) || id <= 0)
                    continue;

                if (item.Text.StartsWith("_"))
                    disabledMatch = id;
                else
                    enabledMatch = id;
            }

            if (enabledMatch > 0)
                return enabledMatch;
            if (disabledMatch > 0)
                return disabledMatch;

            return ResolveContactIdByCompanyName(text);
        }

        private static bool ContactDisplayTextMatches(string itemText, string enteredText)
        {
            if (string.IsNullOrWhiteSpace(itemText) || string.IsNullOrWhiteSpace(enteredText))
                return false;

            string a = itemText.Trim();
            string b = enteredText.Trim();
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                return true;

            return string.Equals(StripDisabledLookupPrefix(a), StripDisabledLookupPrefix(b), StringComparison.OrdinalIgnoreCase);
        }

        private static string StripDisabledLookupPrefix(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text.StartsWith("_") ? text.Substring(1) : text;
        }

        private static string NormalizeContactId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "0";
            return value.Trim();
        }

        private int ResolveComboIntValue(ComboBox combo)
        {
            if (combo == null)
                return 0;

            if (GetSafeComboSelectedIndex(combo) >= 0
                && int.TryParse(combo.Items[combo.SelectedIndex].Value, out int selectedId) && selectedId > 0)
            {
                return selectedId;
            }

            if (Request.Form == null)
                return 0;

            if (TryResolveComboIntFromForm(combo, out int postedId))
                return postedId;

            return 0;
        }

        private int ResolveOrderLineComboValue(ComboBox combo, Action<ComboBox> bindCombo, bool allowZero)
        {
            if (combo == null)
                return 0;

            if (TryGetComboIntValue(combo, allowZero, out int value))
                return value;

            bindCombo?.Invoke(combo);
            ApplyPostedComboSelection(combo);

            if (TryGetComboIntValue(combo, allowZero, out value))
                return value;

            return allowZero ? 0 : value;
        }

        private bool TryGetComboIntValue(ComboBox combo, bool allowZero, out int value)
        {
            value = 0;
            if (combo == null)
                return false;

            if (GetSafeComboSelectedIndex(combo) >= 0
                && int.TryParse(combo.Items[combo.SelectedIndex].Value, out value)
                && (value > 0 || allowZero))
            {
                return true;
            }

            return Request.Form != null && TryResolveComboIntFromForm(combo, out value, allowZero);
        }

        private int ResolveOrderLineComboValue(ComboBox combo, Action<ComboBox> bindCombo)
        {
            return ResolveOrderLineComboValue(combo, bindCombo, allowZero: false);
        }

        private bool TryResolveComboIntFromForm(ComboBox combo, out int value)
        {
            return TryResolveComboIntFromForm(combo, out value, allowZero: false);
        }

        private bool TryResolveComboIntFromForm(ComboBox combo, out int value, bool allowZero)
        {
            value = 0;
            if (combo == null || Request.Form == null)
                return false;

            string textBoxKey = FindComboTextBoxFormKey(combo);
            if (!string.IsNullOrEmpty(textBoxKey))
            {
                string postedText = Request.Form[textBoxKey]?.Trim();
                if (!string.IsNullOrWhiteSpace(postedText)
                    && TryResolveComboIntFromDisplayText(combo, postedText, out value, allowZero))
                {
                    return true;
                }
            }

            string hiddenFieldKey = FindComboHiddenFieldFormKey(combo);
            if (!string.IsNullOrEmpty(hiddenFieldKey)
                && int.TryParse(Request.Form[hiddenFieldKey]?.Trim(), out int postedIndex)
                && postedIndex >= 0
                && postedIndex < combo.Items.Count
                && int.TryParse(combo.Items[postedIndex].Value, out value)
                && (value > 0 || allowZero))
            {
                return true;
            }

            return false;
        }

        private static bool TryResolveComboIntFromDisplayText(ComboBox combo, string displayText, out int value)
        {
            return TryResolveComboIntFromDisplayText(combo, displayText, out value, allowZero: false);
        }

        private static bool TryResolveComboIntFromDisplayText(ComboBox combo, string displayText, out int value, bool allowZero)
        {
            value = 0;
            if (combo == null || string.IsNullOrWhiteSpace(displayText))
                return false;

            string text = displayText.Trim();
            foreach (ListItem item in combo.Items)
            {
                if (!string.Equals(item.Text?.Trim(), text, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (int.TryParse(item.Value, out value) && (value > 0 || allowZero))
                    return true;
            }

            return false;
        }

        private void ApplyPostedComboSelection(ComboBox combo)
        {
            if (combo == null || Request.Form == null)
                return;

            string textBoxKey = FindComboTextBoxFormKey(combo);
            if (!string.IsNullOrEmpty(textBoxKey))
            {
                string postedText = Request.Form[textBoxKey]?.Trim();
                if (!string.IsNullOrWhiteSpace(postedText))
                {
                    for (int i = 0; i < combo.Items.Count; i++)
                    {
                        if (!string.Equals(combo.Items[i].Text?.Trim(), postedText, StringComparison.OrdinalIgnoreCase))
                            continue;

                        combo.ClearSelection();
                        combo.SelectedIndex = i;
                        return;
                    }
                }
            }

            string hiddenFieldKey = FindComboHiddenFieldFormKey(combo);
            if (!string.IsNullOrEmpty(hiddenFieldKey)
                && int.TryParse(Request.Form[hiddenFieldKey]?.Trim(), out int postedIndex)
                && postedIndex >= 0
                && postedIndex < combo.Items.Count)
            {
                combo.ClearSelection();
                combo.SelectedIndex = postedIndex;
            }
        }

        private bool TryReadPostedDouble(TextBox textBox, out double value)
        {
            value = 0;
            if (textBox == null)
                return false;

            string postedText = ReadPostedTextBoxValue(textBox);
            return !string.IsNullOrWhiteSpace(postedText) && double.TryParse(postedText, out value);
        }

        private string ReadPostedTextBoxValue(TextBox textBox)
        {
            if (textBox == null)
                return string.Empty;

            if (Request.Form == null)
                return textBox.Text ?? string.Empty;

            string formKey = textBox.UniqueID.Replace('$', '_');
            return Request.Form[formKey] ?? textBox.Text ?? string.Empty;
        }

        private bool IsNormalDeliveryDoW(int personId, int dayOfWeek)
        {
            int? normalDoW = _personsRepository.GetNormalDeliveryDoW(personId);
            if (!normalDoW.HasValue || normalDoW.Value == 0)
                return true;
            return normalDoW.Value == dayOfWeek;
        }

        private void ApplyPreferredDeliveryForContact(int contactId)
        {
            if (contactId <= 0)
                return;

            if (LastContactIdForDeliveryPref == contactId && PreferredDeliveryPersonId.HasValue)
            {
                SelectDeliveryPerson(PreferredDeliveryPersonId.Value);
                return;
            }

            var prefs = _orderManager.SetCustomerPreferencesById(contactId.ToString());
            int deliveryId = prefs.PreferredDeliveryByID > 0
                ? prefs.PreferredDeliveryByID
                : SystemConstants.DeliveryConstants.DefaultDeliveryPersonID;

            PreferredDeliveryPersonId = deliveryId;
            LastContactIdForDeliveryPref = contactId;
            SelectDeliveryPerson(deliveryId);
        }

        private void SelectDeliveryPerson(int personId)
        {
            BindDeliveryPersonDropdown(forceRebind: false);
            ListItem item = ddlToBeDeliveredBy.Items.FindByValue(personId.ToString());
            if (item != null)
            {
                ddlToBeDeliveredBy.ClearSelection();
                item.Selected = true;
            }
        }

        private bool ShouldEnableNewItemButton()
        {
            long contactId = GetEffectiveContactId();
            if (contactId <= 0)
                return false;

            if (contactId == SystemConstants.CustomerConstants.SundryCustomerID)
                return (tbxNotes?.Text ?? string.Empty).Trim().Length > 1;

            // Fallback: ZZ* display name without resolved id still requires notes
            string contactName = GetSelectedContactDisplayName() ?? string.Empty;
            if (contactName.StartsWith(SystemConstants.CustomerConstants.SundryCustomerNamePrefix, StringComparison.OrdinalIgnoreCase))
                return (tbxNotes?.Text ?? string.Empty).Trim().Length > 1;

            return true;
        }

        #endregion

        #region Display helpers

        public string GetItemDescById(int itemId)
        {
            return itemId > 0 ? new ItemsRepository().GetItemDescById(itemId) : string.Empty;
        }

        public string GetPackagingDesc(int packagingId)
        {
            return packagingId > 0 ? new ItemPackagingsRepository().GetPackagingDescById(packagingId) : string.Empty;
        }

        public string GetItemUoMObj(object itemId)
        {
            return itemId == null ? string.Empty : GetItemUoM(Convert.ToInt32(itemId));
        }

        public string GetItemUoM(int itemId)
        {
            return itemId > 0 ? new ItemsRepository().GetItemUnitOfMeasure(itemId) : string.Empty;
        }

        private List<OrderLineData> BuildLineListFromGrid()
        {
            var lines = new List<OrderLineData>();
            foreach (GridViewRow row in gvOrderLines.Rows)
            {
                var (itemId, itemDesc) = GetControlIdAndDescFromRow(
                    row, CONST_ORDERLINE_ITEM_COMBOBOX_ID, CONST_ORDERLINE_HIDDENFIELD_ITEM_LABEL, CONST_ORDERLINE_HIDDENFIELD_ITEM_ID);
                var qtyLbl = (Label)row.FindControl("lblQuantityOrdered");
                var (packagingIdStr, packagingDesc) = GetControlIdAndDescFromRow(
                    row, CONST_ORDERLINE_PACKAGING_COMBOBOX_ID, CONST_ORDERLINE_HIDDENFIELD_PACKAGING_LABEL, CONST_ORDERLINE_HIDDENFIELD_PACKAGING_ID);

                lines.Add(new OrderLineData
                {
                    ItemID = Convert.ToInt32(itemId),
                    ItemName = itemDesc,
                    Qty = Convert.ToDouble(qtyLbl.Text),
                    PackagingID = int.TryParse(packagingIdStr, out int packagingId) ? packagingId : 0,
                    PackagingName = packagingDesc
                });
            }

            return lines;
        }

        private static (string controlId, string controlDesc) GetControlIdAndDescFromRow(
            GridViewRow row, string comboBoxName, string labelName, string hiddenFieldName)
        {
            var combo = row.FindControl(comboBoxName) as ComboBox;
            if (combo != null && GetSafeComboSelectedIndex(combo) >= 0)
            {
                ListItem item = combo.Items[combo.SelectedIndex];
                return (item.Value, item.Text ?? string.Empty);
            }

            var hidden = row.FindControl(hiddenFieldName) as HiddenField;
            var label = row.FindControl(labelName) as Label;
            if (hidden != null && !string.IsNullOrEmpty(hidden.Value))
                return (hidden.Value, label?.Text ?? string.Empty);

            return (string.Empty, string.Empty);
        }

        private static int GetControlSelectedValue(GridViewRow row, string comboBoxControlName, string hiddenControlName)
        {
            var comboBox = row.FindControl(comboBoxControlName) as ComboBox;
            if (comboBox != null && GetSafeComboSelectedIndex(comboBox) >= 0
                && int.TryParse(comboBox.Items[comboBox.SelectedIndex].Value, out int comboValue))
            {
                return comboValue;
            }

            var hiddenField = row.FindControl(hiddenControlName) as HiddenField;
            if (hiddenField != null && !string.IsNullOrEmpty(hiddenField.Value)
                && int.TryParse(hiddenField.Value, out int hiddenValue))
                return hiddenValue;

            return SystemConstants.DatabaseConstants.InvalidID;
        }

        private static void EnsureComboBoxSelection(
            ComboBox combo, int selectedId, Func<int, string> getDescription,
            string fallbackValue, string fallbackText, bool inactiveSuffix)
        {
            if (combo == null)
                return;

            if (!combo.Items.Cast<ListItem>().Any(item => item.Value == fallbackValue))
                combo.Items.Insert(0, new ListItem(fallbackText, fallbackValue));

            string selectedIdStr = selectedId.ToString();
            if (!combo.Items.Cast<ListItem>().Any(item => item.Value == selectedIdStr) && selectedId > 0)
            {
                string description = getDescription(selectedId);
                if (!string.IsNullOrEmpty(description))
                {
                    string label = inactiveSuffix ? $"{description} (Inactive)" : description;
                    combo.Items.Add(new ListItem(label, selectedIdStr));
                }
            }

            if (!EnsureListControlSelectionByValue(combo, selectedIdStr))
                EnsureListControlSelectionByValue(combo, fallbackValue);
        }

        private ContactEmailDetails GetEmailDetails(string contactId)
        {
            if (contactId == SystemConstants.CustomerConstants.SundryCustomerIDStr)
            {
                string email = _orderManager.ExtractEmailFromNotes(tbxNotes.Text);
                return string.IsNullOrEmpty(email) ? null : new ContactEmailDetails { EmailAddress = email };
            }

            return new ContactsRepository().GetContactEmailDetails(Convert.ToInt32(contactId));
        }

        #endregion
    }
}
