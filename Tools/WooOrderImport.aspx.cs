using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using TrackerSQL.Classes;
using TrackerSQL.Managers;
using TrackerSQL.Models;
using TrackerSQL.Repositories;

namespace TrackerSQL.Tools
{
    public partial class WooOrderImport : Page
    {
        private readonly WooCommerceOrderImportManager _manager = new WooCommerceOrderImportManager();
        private readonly WooCommerceSettingsManager _settings = new WooCommerceSettingsManager();

        private const string VsPreview = "WooOrderImport.Preview";
        private const string SessionUiState = "WooOrderImport.UiState";

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!UserCanManage())
            {
                pnlMain.Visible = false;
                pnlWooDisabled.Visible = false;
                pnlAccessDenied.Visible = true;
                lblAccessDenied.Text = MessageProvider.Get(MessageKeys.SystemPreferences.AccessDenied);
                return;
            }

            if (!_settings.IsIntegrationEnabled())
            {
                pnlMain.Visible = false;
                pnlAccessDenied.Visible = false;
                pnlWooDisabled.Visible = true;
                litWooDisabled.Text = MessageProvider.Get(MessageKeys.WooCommerce.MapNeedWooEnabled);
                btnStartWooWizard.Text = MessageProvider.Get(MessageKeys.WooCommerce.StartWizard);
                return;
            }

            pnlWooDisabled.Visible = false;
            _settings.EnsureSchemaOnce();

            if (!IsPostBack)
            {
                SyncModePanels();
                BindLastSyncHint();
                BindConflicts();

                // Only restore when returning from Order Detail / Contact (?restore=1).
                // A normal visit (menu / toolbar) uses General auto-pull (default: today's orders)
                // so the mode combo and preview stay in sync.
                bool wantRestore = string.Equals(
                    Request.QueryString["restore"], "1", StringComparison.OrdinalIgnoreCase);
                bool wantRefresh = string.Equals(
                    Request.QueryString["refresh"], "1", StringComparison.OrdinalIgnoreCase);

                if (wantRefresh && TryRestorePreviewFromSession() && GetPreviewRows().Count > 0)
                {
                    SyncModePanels();
                    RefreshCurrentPreviewFromWoo("Mapping or Woo changed — ");
                }
                else if (wantRestore && TryRestorePreviewFromSession() && GetPreviewRows().Count > 0)
                {
                    SyncModePanels();
                    SetStatus("Preview restored — continue importing without re-pulling.", false);
                }
                else
                {
                    Session.Remove(SessionUiState);
                    ViewState[VsPreview] = null;
                    ApplyConfiguredPullModeToDropdown();
                    SyncModePanels();
                    TryAutoPullOnOpen();
                }
            }
        }

        private bool UserCanManage()
        {
            var user = Context?.User;
            return user != null && user.Identity != null && user.Identity.IsAuthenticated &&
                   (user.IsInRole("Administrators") || user.IsInRole("Admin"));
        }

        protected void ddlMode_SelectedIndexChanged(object sender, EventArgs e)
        {
            SyncModePanels();

            string mode = ddlMode.SelectedValue ?? string.Empty;
            // Modes that need extra fields: show panels first; pull when values are already filled.
            if (string.Equals(mode, "Specific", StringComparison.OrdinalIgnoreCase))
            {
                SaveUiStateToSession(GetPreviewRows(), keepFiltersWhenEmpty: true);
                if (ParseLong(txtOrderId.Text) > 0)
                    PullPreviewFromUi("Mode changed — ");
                else
                    SetStatus("Enter a Woo order #, then Pull preview (or change mode again after entering it).", false);
                upnlWooOrderImport.Update();
                return;
            }

            if (string.Equals(mode, "DateRange", StringComparison.OrdinalIgnoreCase))
            {
                SaveUiStateToSession(GetPreviewRows(), keepFiltersWhenEmpty: true);
                if (ParseDate(txtFromDate.Text).HasValue && ParseDate(txtToDate.Text).HasValue)
                    PullPreviewFromUi("Mode changed — ");
                else
                    SetStatus("Choose From and To dates, then Pull preview.", false);
                upnlWooOrderImport.Update();
                return;
            }

            // Today / Last 7 days / Latest / Since last sync — pull immediately.
            PullPreviewFromUi("Mode changed — ");
            upnlWooOrderImport.Update();
        }

        protected void btnClearPreview_Click(object sender, EventArgs e)
        {
            ViewState[VsPreview] = null;
            Session.Remove(SessionUiState);
            gvPreview.PageIndex = 0;
            BindPreview();
            pnlResults.Visible = false;
            SetStatus("Preview cleared.", false);
        }

        protected void btnRefreshFromWoo_Click(object sender, EventArgs e)
        {
            RefreshCurrentPreviewFromWoo(null);
        }

        /// <summary>
        /// Re-pulls Woo for every order id currently in the preview (e.g. after mapping, or ?refresh=1).
        /// </summary>
        private void RefreshCurrentPreviewFromWoo(string statusPrefix)
        {
            var existing = GetPreviewRows();
            var ids = existing.Select(r => r.WooOrderId).Where(id => id > 0).Distinct().ToList();
            if (ids.Count == 0)
            {
                SetStatus("Nothing to refresh — pull a preview first.", true);
                return;
            }

            try
            {
                var rows = _manager.RefreshPreviewFromWoo(ids, out string error);
                if (!string.IsNullOrEmpty(error))
                {
                    SetStatus(error, true);
                    return;
                }

                StorePreviewRows(rows);
                gvPreview.PageIndex = 0;
                BindPreview();
                SaveUiStateToSession(rows);
                OfferMappingIfNeeded(rows);
                string prefix = string.IsNullOrEmpty(statusPrefix) ? string.Empty : statusPrefix.TrimEnd() + " ";
                SetStatus(string.Format(CultureInfo.InvariantCulture,
                    "{0}Refreshed {1} order(s) from Woo.", prefix, rows.Count), false);
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message, true);
            }
        }

        protected void chkUpdateExisting_CheckedChanged(object sender, EventArgs e)
        {
            BindPreview();
            SaveUiStateToSession(GetPreviewRows());
        }

        protected bool ShowAddOrderButton(object canImport, object alreadyImported)
        {
            if (!(canImport is bool can) || !can)
                return false;
            if (alreadyImported is bool imported && imported)
                return chkUpdateExisting.Checked;
            return true;
        }

        protected bool ShowWooLinkButton(object alreadyImported, object canWooLink)
        {
            if (alreadyImported is bool imported && imported)
                return false;
            return canWooLink is bool can && can;
        }

        protected string GetAddOrderButtonText(object alreadyImported)
        {
            return alreadyImported is bool b && b
                ? "Update order in Tracker"
                : "Add order to Tracker";
        }

        protected string GetWooStatusCssClass(object status)
        {
            string s = Convert.ToString(status, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
            if (string.Equals(s, "cancelled", StringComparison.OrdinalIgnoreCase))
                return "status-badge woo-import-status is-cancelled";
            if (string.Equals(s, "completed", StringComparison.OrdinalIgnoreCase))
                return "status-badge woo-import-status is-completed";
            return "woo-import-status";
        }

        protected void gvPreview_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow)
                return;

            var preview = e.Row.DataItem as WooOrderImportPreviewRow;
            if (preview == null)
                return;

            var btn = e.Row.FindControl("btnAddOrder") as ImageButton;
            if (btn != null)
            {
                string msg = BuildAddOrderConfirmMessage(preview);
                btn.OnClientClick = "return confirm(" + HttpUtility.JavaScriptStringEncode(msg) + ");";
            }

            // Already imported → show view-orders icon to open the Tracker order.
            var phOpen = e.Row.FindControl("phOpenTrackerOrder") as PlaceHolder;
            var hlOpen = e.Row.FindControl("hlOpenTrackerOrder") as HyperLink;
            if (phOpen != null && hlOpen != null
                && preview.AlreadyImported
                && preview.ExistingTrackerOrderId.HasValue
                && preview.ExistingTrackerOrderId.Value > 0)
            {
                phOpen.Visible = true;
                hlOpen.NavigateUrl = GetTrackerOrderUrl(preview.ExistingTrackerOrderId.Value);
                hlOpen.ToolTip = "Open Tracker order #"
                    + preview.ExistingTrackerOrderId.Value.ToString(CultureInfo.InvariantCulture);
            }
            else if (phOpen != null)
            {
                phOpen.Visible = false;
            }
        }

        private string BuildAddOrderConfirmMessage(WooOrderImportPreviewRow preview)
        {
            if (preview == null)
                return "Add this Woo order to Tracker?";

            var parts = new List<string>();
            if (IsWooStatusCompleted(preview.WooStatus))
                parts.Add("This Woo order is marked completed in WooCommerce.");

            if (preview.AlreadyImported)
                parts.Add("Update this order in Tracker (refresh lines and notes from Woo)?");
            else if (preview.CanAddContact)
            {
                string name = string.IsNullOrWhiteSpace(preview.ContactDisplayName)
                    ? "the Woo customer"
                    : preview.ContactDisplayName.Trim();
                parts.Add("No matching contact was found. Create contact \""
                    + name
                    + "\" from the Woo shipping address (with default coffee/type settings where applicable) and add this order?");
            }
            else
                parts.Add("Add this Woo order to Tracker?");

            return string.Join(" ", parts);
        }

        private static bool IsWooStatusCompleted(string wooStatus)
        {
            return string.Equals(wooStatus?.Trim(), "completed", StringComparison.OrdinalIgnoreCase);
        }

        private void ApplyConfiguredPullModeToDropdown()
        {
            string mode = WooCommerceSettingsManager.NormalizeAutoPullMode(
                _settings.GetSettings()?.ImportAutoPullMode);
            if (string.Equals(mode, "None", StringComparison.OrdinalIgnoreCase))
                mode = "SinceLastSync";
            if (ddlMode.Items.FindByValue(mode) != null)
            {
                ddlMode.ClearSelection();
                ddlMode.SelectedValue = mode;
            }
        }

        private void TryAutoPullOnOpen()
        {
            string autoMode = WooCommerceSettingsManager.NormalizeAutoPullMode(
                _settings.GetSettings()?.ImportAutoPullMode);
            if (string.Equals(autoMode, "None", StringComparison.OrdinalIgnoreCase))
                return;

            if (ddlMode.Items.FindByValue(autoMode) != null)
                ddlMode.SelectedValue = autoMode;
            SyncModePanels();

            try
            {
                var mode = ParseMode(ddlMode.SelectedValue);
                var rows = _manager.PullPreview(mode, 0, null, null, out string error);
                if (!string.IsNullOrWhiteSpace(error))
                {
                    SetStatus(error, true);
                    return;
                }

                StorePreviewRows(rows);
                gvPreview.PageIndex = 0;
                BindPreview();
                SaveUiStateToSession(rows);
                OfferMappingIfNeeded(rows);
                SetStatus(string.Format(CultureInfo.InvariantCulture,
                    "Auto-pulled {0} order(s) ({1}).",
                    rows.Count,
                    ddlMode.SelectedItem != null ? ddlMode.SelectedItem.Text : autoMode), false);
                WooCommerceUserLog.Write("Order import auto-pull on open",
                    string.Format(CultureInfo.InvariantCulture, "mode={0}, count={1}", mode, rows.Count),
                    UserName());
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog("woo", "Order import auto-pull on open: " + ex.Message);
                SetStatus("Auto-pull failed: " + ex.Message, true);
            }
        }

        private void SyncModePanels()
        {
            string mode = ddlMode.SelectedValue ?? string.Empty;
            pnlSpecific.Visible = string.Equals(mode, "Specific", StringComparison.OrdinalIgnoreCase);
            pnlDateRange.Visible = string.Equals(mode, "DateRange", StringComparison.OrdinalIgnoreCase);
        }

        private void BindLastSyncHint()
        {
            try
            {
                long maxWooId = new WooOrderInfoRepository().GetMaxWooOrderId();
                if (maxWooId > 0)
                {
                    litLastSync.Text = string.Format(CultureInfo.InvariantCulture,
                        "Highest imported Woo order ID: {0}. “Since last import sync” pulls Woo orders with a higher ID.",
                        maxWooId);
                }
                else
                {
                    litLastSync.Text =
                        "No imported Woo orders yet. “Since last import sync” falls back to the last 30 days until the first import.";
                }
            }
            catch
            {
                litLastSync.Text = string.Empty;
            }
        }

        protected void btnPull_Click(object sender, EventArgs e)
        {
            PullPreviewFromUi(null);
        }

        private void PullPreviewFromUi(string statusPrefix)
        {
            try
            {
                var mode = ParseMode(ddlMode.SelectedValue);
                long orderId = ParseLong(txtOrderId.Text);
                DateTime? from = ParseDate(txtFromDate.Text);
                DateTime? to = ParseDate(txtToDate.Text);

                var rows = _manager.PullPreview(mode, orderId, from, to, out string error);
                if (!string.IsNullOrWhiteSpace(error))
                {
                    SetStatus(error, true);
                    return;
                }

                StorePreviewRows(rows);
                gvPreview.PageIndex = 0;
                BindPreview();
                SaveUiStateToSession(rows);
                OfferMappingIfNeeded(rows);
                string prefix = string.IsNullOrEmpty(statusPrefix) ? string.Empty : statusPrefix;
                SetStatus(string.Format(CultureInfo.InvariantCulture,
                    "{0}Pulled {1} order(s) for preview.", prefix, rows.Count), false);
                WooCommerceUserLog.Write("Order import pull preview (UI)",
                    string.Format(CultureInfo.InvariantCulture, "mode={0}, count={1}", mode, rows.Count),
                    UserName());
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message, true);
            }
        }

        protected void gvPreview_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            long wooOrderId = ParseLong(Convert.ToString(e.CommandArgument, CultureInfo.InvariantCulture));
            if (wooOrderId <= 0)
            {
                SetStatus("Invalid Woo order.", true);
                return;
            }

            if (string.Equals(e.CommandName, "AddOrder", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var result = _manager.ImportOne(wooOrderId, chkUpdateExisting.Checked, UserName());
                    RefreshPreviewAfterImport(wooOrderId);
                    SaveUiStateToSession(GetPreviewRows());
                    BindLastSyncHint();
                    BindConflicts();

                    if (result.Failed > 0)
                    {
                        string failMsg = result.Messages != null && result.Messages.Count > 0
                            ? result.Messages[0]
                            : "Add order failed.";
                        ShowImportResult(result, failMsg);
                        return;
                    }

                    if (result.LastTrackerOrderId.HasValue
                        && result.LastTrackerOrderId.Value > 0
                        && (result.Imported > 0 || result.Updated > 0))
                    {
                        RedirectToOrderDetail(result.LastTrackerOrderId.Value);
                        return;
                    }

                    ShowImportResult(result, "Add order finished.");
                }
                catch (Exception ex)
                {
                    SetStatus(ex.Message, true);
                }
                return;
            }

            if (string.Equals(e.CommandName, "WooLink", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    ShowWooLinkPrompt(wooOrderId);
                }
                catch (Exception ex)
                {
                    SetStatus(ex.Message, true);
                }
                return;
            }

            if (string.Equals(e.CommandName, "AddContact", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    ContactDuplicateSet duplicates = _manager.FindNewContactDuplicates(wooOrderId, out string error);
                    if (!string.IsNullOrEmpty(error) && (duplicates == null || !duplicates.Any))
                    {
                        SetStatus(error, true);
                        return;
                    }

                    if (duplicates != null && duplicates.Any)
                    {
                        ShowWooDuplicatePrompt(wooOrderId, duplicates);
                        return;
                    }

                    CreateWooContact(wooOrderId, confirmDuplicate: false);
                }
                catch (Exception ex)
                {
                    SetStatus(ex.Message, true);
                }
                return;
            }

            if (string.Equals(e.CommandName, "UpdateContact", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    ShowContactUpdatePrompt(wooOrderId);
                }
                catch (Exception ex)
                {
                    SetStatus(ex.Message, true);
                }
            }
        }

        protected string GetUpdateContactClientClick(object dataItem)
        {
            return "return true;";
        }

        private void ShowWooLinkPrompt(long wooOrderId)
        {
            HideWooLinkPrompt();
            var candidates = _manager.FindTrackerLinkCandidates(wooOrderId, out string error);
            if (candidates == null || candidates.Count == 0)
            {
                SetStatus(error ?? "No Tracker orders to link.", true);
                return;
            }

            hdnWooLinkWooOrderId.Value = wooOrderId.ToString(CultureInfo.InvariantCulture);
            litWooLinkPrompt.Text = HttpUtility.HtmlEncode(
                "Pick the Tracker order that was entered manually for Woo #"
                + (candidates[0].WooOrderNumber ?? wooOrderId.ToString(CultureInfo.InvariantCulture))
                + " (" + (candidates[0].ContactName ?? "contact") + "). Same contact, order/delivery date within ±2 days.");

            rblWooLinkCandidates.Items.Clear();
            foreach (var c in candidates)
            {
                rblWooLinkCandidates.Items.Add(new ListItem(
                    c.Label ?? ("Tracker #" + c.TrackerOrderId),
                    c.TrackerOrderId.ToString(CultureInfo.InvariantCulture)));
            }
            if (rblWooLinkCandidates.Items.Count > 0)
                rblWooLinkCandidates.SelectedIndex = 0;

            pnlWooLinkPrompt.Visible = true;
        }

        private void HideWooLinkPrompt()
        {
            if (pnlWooLinkPrompt != null)
                pnlWooLinkPrompt.Visible = false;
            if (hdnWooLinkWooOrderId != null)
                hdnWooLinkWooOrderId.Value = string.Empty;
            if (rblWooLinkCandidates != null)
                rblWooLinkCandidates.Items.Clear();
        }

        private void ShowWooDuplicatePrompt(long wooOrderId, ContactDuplicateSet duplicates)
        {
            HideWooLinkPrompt();
            string company = duplicates != null && duplicates.Company != null && duplicates.Company.Count > 0
                ? duplicates.Company[0].CompanyName
                : string.Empty;
            int targetId = duplicates != null && duplicates.MergeTarget != null ? duplicates.MergeTarget.ContactID : 0;
            hdnWooDupOrderId.Value = wooOrderId.ToString(CultureInfo.InvariantCulture);
            hdnWooDupTargetId.Value = targetId.ToString(CultureInfo.InvariantCulture);
            litWooDupTitle.Text = HttpUtility.HtmlEncode(MessageProvider.Get(MessageKeys.ContactDuplicate.Title));
            litWooDupPrompt.Text = ContactDuplicateChecker.WarningHtml(duplicates, company);
            litWooDupYes.Text = HttpUtility.HtmlEncode(MessageProvider.Get(MessageKeys.ContactDuplicate.TypeYes)) + " ";
            txtWooDupYes.Text = string.Empty;
            btnWooDupCreate.Text = MessageProvider.Get(MessageKeys.ContactDuplicate.Create);
            btnWooDupMerge.Text = MessageProvider.Get(MessageKeys.ContactDuplicate.Merge);
            btnWooDupMerge.Visible = targetId > 0;
            btnWooDupIgnore.Text = MessageProvider.Get(MessageKeys.ContactDuplicate.Ignore);
            pnlWooDupPrompt.Visible = true;
        }

        private void HideWooDuplicatePrompt()
        {
            if (pnlWooDupPrompt != null)
                pnlWooDupPrompt.Visible = false;
            if (hdnWooDupOrderId != null)
                hdnWooDupOrderId.Value = string.Empty;
            if (hdnWooDupTargetId != null)
                hdnWooDupTargetId.Value = string.Empty;
        }

        private void CreateWooContact(long wooOrderId, bool confirmDuplicate)
        {
            int contactId = _manager.CreateContactFromWooOrder(wooOrderId, UserName(), confirmDuplicate, out string error);
            if (contactId <= 0)
            {
                SetStatus(error ?? "Could not create contact.", true);
                return;
            }

            HideWooDuplicatePrompt();
            RefreshPreviewAfterImport(wooOrderId);
            SaveUiStateToSession(GetPreviewRows());
            RedirectToContactDetails(contactId);
        }

        protected void btnWooDupCreate_Click(object sender, EventArgs e)
        {
            if (!ContactDuplicateChecker.IsConfirmed(txtWooDupYes != null ? txtWooDupYes.Text : null))
            {
                SetStatus(MessageProvider.Get(MessageKeys.ContactDuplicate.YesRequired), true);
                if (pnlWooDupPrompt != null)
                    pnlWooDupPrompt.Visible = true;
                return;
            }

            if (!long.TryParse(hdnWooDupOrderId.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long wooOrderId)
                || wooOrderId <= 0)
            {
                SetStatus("Invalid Woo order.", true);
                return;
            }

            try
            {
                CreateWooContact(wooOrderId, confirmDuplicate: true);
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message, true);
            }
        }

        protected void btnWooDupMerge_Click(object sender, EventArgs e)
        {
            if (!long.TryParse(hdnWooDupOrderId.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long wooOrderId)
                || wooOrderId <= 0
                || !int.TryParse(hdnWooDupTargetId.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int targetId)
                || targetId <= 0)
            {
                SetStatus("No existing contact selected to merge into.", true);
                return;
            }

            try
            {
                if (!_manager.MergeWooIntoExisting(wooOrderId, targetId, UserName(), out string error))
                {
                    SetStatus(error ?? "Merge failed.", true);
                    return;
                }

                HideWooDuplicatePrompt();
                RefreshPreviewAfterImport(wooOrderId);
                SaveUiStateToSession(GetPreviewRows());
                RedirectToContactDetails(targetId);
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message, true);
            }
        }

        protected void btnWooDupIgnore_Click(object sender, EventArgs e)
        {
            HideWooDuplicatePrompt();
            SetStatus(MessageProvider.Get(MessageKeys.ContactDuplicate.Ignored), false);
        }

        protected void btnWooLinkConfirm_Click(object sender, EventArgs e)
        {
            long wooOrderId = ParseLong(hdnWooLinkWooOrderId.Value);
            int trackerOrderId = 0;
            if (rblWooLinkCandidates.SelectedItem != null)
                int.TryParse(rblWooLinkCandidates.SelectedValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out trackerOrderId);

            HideWooLinkPrompt();
            if (wooOrderId <= 0 || trackerOrderId <= 0)
            {
                SetStatus("Select a Tracker order to link.", true);
                return;
            }

            if (!_manager.LinkWooToTrackerOrder(wooOrderId, trackerOrderId, UserName(), out string error))
            {
                SetStatus(error ?? "Link failed.", true);
                return;
            }

            RefreshPreviewAfterImport(wooOrderId);
            SaveUiStateToSession(GetPreviewRows());
            BindConflicts();
            SetStatus(string.Format(CultureInfo.InvariantCulture,
                "Linked Woo order to Tracker order #{0}.", trackerOrderId), false);
        }

        protected void btnWooLinkCancel_Click(object sender, EventArgs e)
        {
            HideWooLinkPrompt();
            SetStatus("Link cancelled.", false);
        }

        private void ShowContactUpdatePrompt(long wooOrderId)
        {
            var offer = _manager.GetContactUpdateOffer(wooOrderId, out string error);
            if (!string.IsNullOrWhiteSpace(error) && !offer.HasAnyOffer)
            {
                SetStatus(error ?? "Nothing to update.", true);
                return;
            }

            litCompanyPromptTitle.Text = "Update contact from Woo";
            litCompanyPromptBody.Text = string.IsNullOrWhiteSpace(offer.WooOrderNumber)
                ? "Choose which fields to update from this Woo order."
                : "Woo #" + offer.WooOrderNumber + " — choose which fields to update.";

            hdnPendingUpdateWooOrderId.Value = wooOrderId.ToString(CultureInfo.InvariantCulture);

            pnlCompanyChoice.Visible = offer.ShowCompanyChoice;
            if (offer.ShowCompanyChoice)
            {
                litCompanyPromptBody.Text = MessageProvider.Format(
                    MessageKeys.WooCommerce.ImportCompanyPromptBody,
                    string.IsNullOrWhiteSpace(offer.WooCompanyName) ? "(none)" : offer.WooCompanyName.Trim(),
                    string.IsNullOrWhiteSpace(offer.ContactCompanyName) ? "(blank)" : offer.ContactCompanyName.Trim());

                string defaultMode = WooCommerceSettingsManager.NormalizeCompanyNameMode(
                    offer.DefaultCompanyNameMode ?? _settings.GetSettings()?.ImportCompanyNameMode);
                rblCompanyNameMode.Items.Clear();
                rblCompanyNameMode.Items.Add(new ListItem(
                    MessageProvider.Get(MessageKeys.WooCommerce.ImportCompanyPromptCareOf), "CareOfPrefix"));
                rblCompanyNameMode.Items.Add(new ListItem(
                    MessageProvider.Get(MessageKeys.WooCommerce.ImportCompanyPromptUpdate), "UpdateName"));
                var selected = rblCompanyNameMode.Items.FindByValue(defaultMode);
                if (selected != null)
                    selected.Selected = true;
                else
                    rblCompanyNameMode.SelectedIndex = 0;
            }

            chkUpdateAddress.Visible = offer.OfferAddress;
            chkUpdateAddress.Checked = offer.OfferAddress;
            chkUpdateAddress.Text = "Update billing address / postcode / area";
            litUpdateAddressDetail.Text = offer.OfferAddress
                ? HtmlEncodeDetail(offer.AddressFrom, offer.AddressTo)
                : string.Empty;

            chkUpdatePhone.Visible = offer.OfferPhone;
            chkUpdatePhone.Checked = offer.OfferPhone;
            chkUpdatePhone.Text = "Update Tel (phone) number";
            litUpdatePhoneDetail.Text = offer.OfferPhone
                ? HtmlEncodeDetail(offer.PhoneFrom, offer.PhoneTo)
                : string.Empty;

            pnlPhoneSkipHint.Visible = !string.IsNullOrWhiteSpace(offer.PhoneSkipReason);
            litPhoneSkipHint.Text = offer.PhoneSkipReason ?? string.Empty;

            chkUpdateAltEmail.Visible = offer.OfferAltEmail;
            chkUpdateAltEmail.Checked = offer.OfferAltEmail;
            chkUpdateAltEmail.Text = "Update alternative email";
            litUpdateAltEmailDetail.Text = offer.OfferAltEmail
                ? HtmlEncodeDetail(offer.AltEmailFrom, offer.AltEmailTo)
                : string.Empty;

            chkUpdatePersonNames.Visible = offer.OfferPersonNames;
            chkUpdatePersonNames.Checked = offer.OfferPersonNames;
            chkUpdatePersonNames.Text = "Update first / last name";
            litUpdatePersonNamesDetail.Text = offer.OfferPersonNames
                ? (offer.PersonNamesSummary ?? string.Empty)
                : string.Empty;

            btnCompanyPromptConfirm.Text = MessageProvider.Get(MessageKeys.WooCommerce.ImportCompanyPromptConfirm);
            btnCompanyPromptCancel.Text = MessageProvider.Get(MessageKeys.WooCommerce.ImportCompanyPromptCancel);
            pnlCompanyNamePrompt.Visible = true;
        }

        private static string HtmlEncodeDetail(string from, string to)
        {
            string f = string.IsNullOrWhiteSpace(from) ? "(blank)" : from.Trim();
            string t = string.IsNullOrWhiteSpace(to) ? "(blank)" : to.Trim();
            return System.Web.HttpUtility.HtmlEncode(f + " → " + t);
        }

        protected void btnCompanyPromptConfirm_Click(object sender, EventArgs e)
        {
            long wooOrderId = ParseLong(hdnPendingUpdateWooOrderId.Value);
            var options = new WooContactUpdateOptions
            {
                CompanyNameMode = pnlCompanyChoice.Visible ? rblCompanyNameMode.SelectedValue : null,
                UpdateCompany = pnlCompanyChoice.Visible,
                UpdateAddress = chkUpdateAddress.Visible && chkUpdateAddress.Checked,
                UpdatePhone = chkUpdatePhone.Visible && chkUpdatePhone.Checked,
                UpdateAltEmail = chkUpdateAltEmail.Visible && chkUpdateAltEmail.Checked,
                UpdatePersonNames = chkUpdatePersonNames.Visible && chkUpdatePersonNames.Checked
            };
            pnlCompanyNamePrompt.Visible = false;
            hdnPendingUpdateWooOrderId.Value = string.Empty;
            if (wooOrderId <= 0)
            {
                SetStatus("Invalid Woo order.", true);
                return;
            }
            CompleteUpdateContact(wooOrderId, options);
        }

        protected void btnCompanyPromptCancel_Click(object sender, EventArgs e)
        {
            pnlCompanyNamePrompt.Visible = false;
            hdnPendingUpdateWooOrderId.Value = string.Empty;
            SetStatus("Contact update cancelled.", false);
        }

        private void CompleteUpdateContact(long wooOrderId, WooContactUpdateOptions options)
        {
            try
            {
                int contactId = _manager.UpdateContactFromWooOrder(wooOrderId, options, UserName(), out string error);
                if (contactId <= 0)
                {
                    SetStatus(error ?? "Could not update contact.", true);
                    return;
                }

                RefreshPreviewAfterImport(wooOrderId);
                SaveUiStateToSession(GetPreviewRows());
                RedirectToContactDetails(contactId);
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message, true);
            }
        }

        private void RedirectToContactDetails(int contactId)
        {
            string returnUrl = ResolveUrl("~/Tools/WooOrderImport.aspx?restore=1");
            string url = ResolveUrl("~/Pages/ContactDetails.aspx?ID="
                + contactId.ToString(CultureInfo.InvariantCulture)
                + "&ReturnUrl=" + HttpUtility.UrlEncode(returnUrl));
            Response.Redirect(url, false);
            Context.ApplicationInstance.CompleteRequest();
        }

        private void RedirectToOrderDetail(int orderId)
        {
            string returnUrl = ResolveUrl("~/Tools/WooOrderImport.aspx?restore=1");
            string url = ResolveUrl("~/Pages/OrderDetail.aspx?OrderID="
                + orderId.ToString(CultureInfo.InvariantCulture)
                + "&ReturnUrl=" + HttpUtility.UrlEncode(returnUrl));
            Response.Redirect(url, false);
            Context.ApplicationInstance.CompleteRequest();
        }

        protected void gvPreview_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvPreview.PageIndex = e.NewPageIndex;
            BindPreview();
            SaveUiStateToSession(GetPreviewRows());
        }

        protected void gvPreview_RowCreated(object sender, GridViewRowEventArgs e)
        {
            GridPager.BuildPager(gvPreview, e.Row);
        }

        private void BindPreview()
        {
            gvPreview.DataSource = GetPreviewRows();
            gvPreview.DataBind();
        }

        private List<WooOrderImportPreviewRow> GetPreviewRows()
        {
            return ViewState[VsPreview] as List<WooOrderImportPreviewRow>
                ?? new List<WooOrderImportPreviewRow>();
        }

        private void StorePreviewRows(List<WooOrderImportPreviewRow> rows)
        {
            if (rows != null)
            {
                foreach (var r in rows)
                {
                    if (r != null)
                        r.RawJson = null;
                }
            }
            ViewState[VsPreview] = rows;
        }

        private void RefreshPreviewAfterImport(long wooOrderId)
        {
            var rows = GetPreviewRows();
            if (rows.Count == 0)
                return;

            var updated = _manager.GetPreviewForOrder(wooOrderId, out string error);
            if (updated == null)
            {
                BindPreview();
                SaveUiStateToSession(rows);
                return;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].WooOrderId == wooOrderId)
                {
                    rows[i] = updated;
                    break;
                }
            }

            StorePreviewRows(rows);
            BindPreview();
            SaveUiStateToSession(rows);
        }

        private void SaveUiStateToSession(List<WooOrderImportPreviewRow> rows, bool keepFiltersWhenEmpty = false)
        {
            if (rows == null || rows.Count == 0)
            {
                if (!keepFiltersWhenEmpty)
                {
                    Session.Remove(SessionUiState);
                    return;
                }

                var existing = Session[SessionUiState] as WooOrderImportUiState
                    ?? new WooOrderImportUiState();
                existing.WooOrderIds = existing.WooOrderIds ?? new List<long>();
                existing.PreviewRows = existing.PreviewRows ?? new List<WooOrderImportPreviewRow>();
                existing.PageIndex = 0;
                existing.Mode = ddlMode.SelectedValue;
                existing.OrderId = txtOrderId.Text;
                existing.FromDate = txtFromDate.Text;
                existing.ToDate = txtToDate.Text;
                existing.UpdateExisting = chkUpdateExisting.Checked;
                Session[SessionUiState] = existing;
                return;
            }

            foreach (var r in rows)
            {
                if (r != null)
                    r.RawJson = null;
            }

            Session[SessionUiState] = new WooOrderImportUiState
            {
                WooOrderIds = rows.Select(r => r.WooOrderId).ToList(),
                PreviewRows = rows,
                PageIndex = gvPreview.PageIndex,
                Mode = ddlMode.SelectedValue,
                OrderId = txtOrderId.Text,
                FromDate = txtFromDate.Text,
                ToDate = txtToDate.Text,
                UpdateExisting = chkUpdateExisting.Checked,
                StatusMessage = litStatus.Text,
                StatusIsError = pnlStatus.CssClass != null && pnlStatus.CssClass.IndexOf("status-error", StringComparison.OrdinalIgnoreCase) >= 0
            };
        }

        private bool TryRestorePreviewFromSession()
        {
            var state = Session[SessionUiState] as WooOrderImportUiState;
            if (state == null)
                return false;

            try
            {
                if (!string.IsNullOrWhiteSpace(state.Mode)
                    && ddlMode.Items.FindByValue(state.Mode) != null)
                {
                    ddlMode.ClearSelection();
                    ddlMode.SelectedValue = state.Mode;
                }
            }
            catch
            {
                // ignore invalid saved mode
            }

            txtOrderId.Text = state.OrderId ?? string.Empty;
            txtFromDate.Text = state.FromDate ?? string.Empty;
            txtToDate.Text = state.ToDate ?? string.Empty;
            chkUpdateExisting.Checked = state.UpdateExisting;
            SyncModePanels();

            var rows = state.PreviewRows;
            if (rows == null || rows.Count == 0)
            {
                // Legacy session: IDs only — restore filters; user can Refresh from Woo.
                if (state.WooOrderIds == null || state.WooOrderIds.Count == 0)
                    return !string.IsNullOrWhiteSpace(state.Mode);
                return true;
            }

            StorePreviewRows(rows);
            int page = state.PageIndex;
            if (page < 0)
                page = 0;
            int pageCount = (int)Math.Ceiling(rows.Count / (double)Math.Max(1, gvPreview.PageSize));
            if (pageCount > 0 && page >= pageCount)
                page = pageCount - 1;
            gvPreview.PageIndex = page;
            BindPreview();
            return true;
        }

        private void ShowImportResult(WooOrderImportBatchResult result, string statusMessage)
        {
            pnlResults.Visible = true;
            blResults.Items.Clear();
            blResults.Items.Add(string.Format(CultureInfo.InvariantCulture,
                "Added: {0}, updated: {1}, skipped: {2}, failed: {3}.",
                result.Imported, result.Updated, result.Skipped, result.Failed));
            foreach (string msg in result.Messages)
                blResults.Items.Add(msg);

            SetStatus(statusMessage, result.Failed > 0);
            WooCommerceUserLog.Write("Order import add order (UI)",
                string.Format(CultureInfo.InvariantCulture,
                    "added={0}, updated={1}, skipped={2}, failed={3}",
                    result.Imported, result.Updated, result.Skipped, result.Failed),
                UserName());
        }

        private static WooOrderImportMode ParseMode(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return WooOrderImportMode.SinceLastSync;
            if (Enum.TryParse(value, true, out WooOrderImportMode mode))
                return mode;
            return WooOrderImportMode.SinceLastSync;
        }

        private static long ParseLong(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return 0;
            long n;
            return long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        private static DateTime? ParseDate(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            // Keep Kind=Unspecified so TimeZoneUtils.ConvertToUtc treats the value as app-local wall clock.
            if (DateTime.TryParse(text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt))
                return DateTime.SpecifyKind(dt.Date, DateTimeKind.Unspecified);
            return null;
        }

        private string UserName()
        {
            return Context?.User?.Identity?.Name ?? "woo-import";
        }

        private void SetStatus(string message, bool isError)
        {
            StatusMessageHelper.Set(pnlStatus, litStatus, message, isError ? true : (bool?)null);
        }

        private void OfferMappingIfNeeded(IEnumerable<WooOrderImportPreviewRow> rows)
        {
            bool needed = rows != null && rows.Any(r => r.Conflicts != null && r.Conflicts.Any(NeedsMappingConflict));
            if (!needed)
                return;
            string message = HttpUtility.JavaScriptStringEncode(
                MessageProvider.Get(MessageKeys.WooCommerce.ImportOfferMapping));
            string find = HttpUtility.JavaScriptStringEncode(FirstMappingSearchTerm(rows) ?? string.Empty);
            string script = "if (confirm(\"" + message + "\")) {"
                + "var u='WooCommerceMapping.aspx?tab=map&return=WooOrderImport.aspx';"
                + "if(\"" + find + "\".length) u+='&find='+encodeURIComponent(\"" + find + "\");"
                + "window.location.href=u;"
                + "}";
            ScriptManager.RegisterStartupScript(this, GetType(), "wooOfferMapping", script, true);
        }

        private static string FirstMappingSearchTerm(IEnumerable<WooOrderImportPreviewRow> rows)
        {
            if (rows == null)
                return null;
            foreach (var row in rows)
            {
                if (row?.Conflicts == null)
                    continue;
                foreach (string conflict in row.Conflicts)
                {
                    if (!NeedsMappingConflict(conflict))
                        continue;
                    string name = WooCommerceImportConflictText.ProductNameFromConflict(conflict);
                    if (!string.IsNullOrWhiteSpace(name))
                        return name;
                }
            }
            return null;
        }

        private static bool NeedsMappingConflict(string conflict)
        {
            if (string.IsNullOrWhiteSpace(conflict))
                return false;
            return conflict.StartsWith(SystemConstants.WooCommerceConstants.SkuMissingConflictPrefix, StringComparison.OrdinalIgnoreCase)
                || conflict.StartsWith(SystemConstants.WooCommerceConstants.UnmappedSkuConflictPrefix, StringComparison.OrdinalIgnoreCase);
        }

        protected string FormatWarnings(object conflictsObj, object warningsObj)
        {
            var parts = new List<string>();
            var conflicts = conflictsObj as List<string>;
            if (conflicts != null)
                parts.AddRange(conflicts);
            var warnings = warningsObj as List<string>;
            if (warnings != null)
            {
                foreach (string w in warnings)
                {
                    if (!parts.Contains(w))
                        parts.Add(w);
                }
            }
            return string.Join("; ", parts);
        }

        protected bool HasContactLink(object contactIdObj)
        {
            return TryContactId(contactIdObj, out int id) && id > 0;
        }

        protected string GetContactUrl(object contactIdObj)
        {
            if (!TryContactId(contactIdObj, out int id))
                return "#";
            return ResolveUrl("~/Pages/ContactDetails.aspx?ID=" + id.ToString(CultureInfo.InvariantCulture));
        }

        protected bool HasTrackerOrderLink(object alreadyImportedObj, object trackerOrderIdObj)
        {
            return alreadyImportedObj is bool already && already
                && TryParseInt(trackerOrderIdObj, out int orderId)
                && orderId > 0;
        }

        protected string GetTrackerOrderUrl(object trackerOrderIdObj)
        {
            if (!TryParseInt(trackerOrderIdObj, out int orderId) || orderId <= 0)
                return "#";
            return GetTrackerOrderUrl(orderId);
        }

        protected string GetTrackerOrderUrl(int orderId)
        {
            if (orderId <= 0)
                return "#";
            string returnUrl = ResolveUrl("~/Tools/WooOrderImport.aspx?restore=1");
            return ResolveUrl("~/Pages/OrderDetail.aspx?OrderID="
                + orderId.ToString(CultureInfo.InvariantCulture)
                + "&ReturnUrl=" + HttpUtility.UrlEncode(returnUrl));
        }

        private static bool TryContactId(object contactIdObj, out int contactId)
        {
            return TryParseInt(contactIdObj, out contactId);
        }

        private static bool TryParseInt(object value, out int result)
        {
            result = 0;
            if (value == null || value == DBNull.Value)
                return false;
            if (value is int i)
            {
                result = i;
                return true;
            }
            if (value is long l && l <= int.MaxValue && l >= int.MinValue)
            {
                result = (int)l;
                return true;
            }
            return int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
        }

        private void BindConflicts()
        {
            gvConflicts.DataSource = _manager.GetImportConflicts();
            gvConflicts.DataBind();
        }

        protected void btnRefreshConflicts_Click(object sender, EventArgs e)
        {
            int changed = _manager.ReconcileStoredImportConflicts(UserName());
            BindConflicts();
            SetStatus(changed > 0
                ? string.Format(CultureInfo.InvariantCulture,
                    "Refreshed conflict status for {0} order(s) from Woo and current maps.", changed)
                : "Conflict list refreshed from Woo and current maps.", false);
        }
    }
}
