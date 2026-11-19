using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using TrackerSQL.Classes;
using TrackerSQL.Managers;
using TrackerSQL.Models;
using TrackerSQL.Repositories;

namespace TrackerSQL.Pages
{
    public partial class OrderDone : Page
    {
        private string GetDeliveryMethodFromPersonID(int deliveryPersonID)
        {
            if (OrderDoneManager.IsDispatchDeliveryPerson(deliveryPersonID))
                return "dispatched";

            switch (deliveryPersonID)
            {
                case SystemConstants.DeliveryConstants.CollectionID:
                    return "collected";
                case SystemConstants.DeliveryConstants.DefaultDeliveryPersonID:
                default:
                    return "done";
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            RegisterPostBackControls();

            if (!EnsureTempOrderSessionBound())
                return;

            if (!IsPostBack)
            {
                fvOrderDone.DataBind();
                gvOrderDoeLines.DataBind();
                SetDefaultRadioButtonFromDeliveryType();
                BindCourierDropdown();
                UpdateTrackingUi();
                SetStatus("Ready to confirm delivery.", isError: null);
            }
        }

        private void RegisterPostBackControls()
        {
            var scriptManager = ScriptManager.GetCurrent(Page);
            if (scriptManager == null)
                return;

            scriptManager.RegisterAsyncPostBackControl(btnDone);
            scriptManager.RegisterAsyncPostBackControl(rbtnSendConfirm);
            scriptManager.RegisterAsyncPostBackControl(btnQuaffeeLoversInvite);
            scriptManager.RegisterAsyncPostBackControl(btnQuaffeeLoversLater);
            scriptManager.RegisterPostBackControl(btnCancel);
            scriptManager.RegisterPostBackControl(btnReturnToDeliveres);
        }

        private bool EnsureTempOrderSessionBound()
        {
            if (!TempOrderSession.TryResolve(out int headerId, out _))
            {
                SetStatus(MessageProvider.Get(MessageKeys.Order.NoTempOrder), isError: true);
                btnDone.Enabled = false;
                return false;
            }

            Session[SystemConstants.SessionConstants.TempOrderHeaderId] = headerId;
            return true;
        }

        private void SetDefaultRadioButtonFromDeliveryType()
        {
            try
            {
                int? headerId = TempOrderSession.GetHeaderId();
                if (!headerId.HasValue && TempOrderSession.TryResolve(out int resolvedHeaderId, out _))
                    headerId = resolvedHeaderId;

                if (!headerId.HasValue)
                    return;

                var tempOrderHeader = new TempOrdersHeaderRepository().GetById(headerId.Value);
                if (tempOrderHeader?.ToBeDeliveredByID == null)
                    return;

                string radioButtonValue = GetDeliveryMethodFromPersonID(tempOrderHeader.ToBeDeliveredByID.Value);
                if (rbtnSendConfirm.Items.FindByValue(radioButtonValue) != null)
                    rbtnSendConfirm.SelectedValue = radioButtonValue;
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Orders, $"OrderDone: Error setting delivery method: {ex.Message}");
                rbtnSendConfirm.SelectedValue = "done";
            }
        }

        protected void rbtnSendConfirm_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateTrackingUi();
            updtpnlOrderDone.Update();
        }

        private int? GetDeliveryPersonId()
        {
            int? headerId = TempOrderSession.GetHeaderId();
            if (!headerId.HasValue && TempOrderSession.TryResolve(out int resolvedHeaderId, out _))
                headerId = resolvedHeaderId;
            if (!headerId.HasValue)
                return null;
            return new TempOrdersHeaderRepository().GetById(headerId.Value)?.ToBeDeliveredByID;
        }

        private void BindCourierDropdown()
        {
            try
            {
                var courierRepo = new CourierServicesRepository();
                courierRepo.EnsureExists();

                int? preferred = null;
                Label customerID = fvOrderDone != null
                    ? fvOrderDone.FindControl("CustomerIDLabel") as Label
                    : null;
                if (customerID != null && int.TryParse(customerID.Text, out int contactId) && contactId > 0)
                {
                    var contact = new ContactsRepository().GetById(contactId);
                    preferred = courierRepo.ResolvePreferredId(
                        contact?.PreferredCourierServiceID,
                        GetDeliveryPersonId());
                }
                else
                {
                    preferred = courierRepo.ResolvePreferredId(null, GetDeliveryPersonId());
                }

                courierRepo.FillDropDown(ddlCourierService, preferred, includeNone: true);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.System, "OrderDone BindCourierDropdown: " + ex.Message);
            }
        }

        private void UpdateTrackingUi()
        {
            bool need = OrderDoneManager.RequiresTrackingNumber(GetDeliveryPersonId(), rbtnSendConfirm.SelectedValue);
            pnlTracking.Visible = need;
            rfvTracking.Enabled = need;
            if (need && (ddlCourierService.Items == null || ddlCourierService.Items.Count == 0))
                BindCourierDropdown();
        }

        /// <summary>
        /// True when there is no format warning, or the user ticked "Yes, this waybill is right" for this same number
        /// and courier. Otherwise shows the warning with an unticked box (a changed number is asked about again).
        /// </summary>
        private bool WaybillFormatConfirmed(string warning, string trackingNumber, int? courierServiceId)
        {
            string key = OrderDoneManager.WaybillConfirmKey(trackingNumber, courierServiceId);
            if (string.IsNullOrEmpty(warning))
            {
                pnlWaybillFormat.Visible = false;
                return true;
            }
            if (pnlWaybillFormat.Visible && cbxWaybillFormatOk.Checked && string.Equals(ViewState["WaybillWarned"] as string, key, StringComparison.Ordinal))
                return true;
            ViewState["WaybillWarned"] = key;
            ltrlWaybillFormat.Text = HttpUtility.HtmlEncode(warning);
            cbxWaybillFormatOk.Checked = false;
            pnlWaybillFormat.Visible = true;
            return false;
        }

        private int? GetSelectedCourierServiceId()
        {
            if (ddlCourierService == null || string.IsNullOrEmpty(ddlCourierService.SelectedValue))
                return null;
            if (int.TryParse(ddlCourierService.SelectedValue, out int id) && id > 0)
                return id;
            return null;
        }

        private void SetStatus(string message, bool? isError)
        {
            ltrlStatus.Text = HttpUtility.HtmlEncode(message ?? string.Empty);

            if (string.IsNullOrWhiteSpace(message))
            {
                pnlStatus.Attributes["class"] = "status-message";
                return;
            }

            if (isError == true)
                pnlStatus.Attributes["class"] = "status-message status-error";
            else if (isError == false)
                pnlStatus.Attributes["class"] = "status-message status-success";
            else
                pnlStatus.Attributes["class"] = "status-message status-info";
        }

        protected void ShowResults(string customerName, long customerId, CustomerUsageDisplay originalUsage,
            bool offerInvite = false, string invitePrompt = null)
        {
            pnlOrderDetails.Visible = false;
            tbxCustomerName.Text = customerName ?? string.Empty;

            var clientUsageList = new List<CustomerUsageDisplay>();
            if (originalUsage != null)
                clientUsageList.Add(originalUsage);

            var updatedUsage = new ContactsUsageRepository().GetByContactId((int)customerId);
            clientUsageList.Add(CustomerUsageDisplay.FromContactsUsage(updatedUsage));

            dgCustomerUsage.AutoGenerateColumns = false;
            dgCustomerUsage.DataSource = clientUsageList;
            dgCustomerUsage.DataBind();
            pnlCustomerDetailsUpdated.Visible = true;

            pnlQuaffeeLoversInvite.Visible = offerInvite;
            hdnQuaffeeLoversAsk.Value = offerInvite ? "1" : "0";
            hdnQuaffeeLoversAskText.Value = offerInvite
                ? MessageProvider.Get(MessageKeys.QuaffeeLovers.InviteConfirm)
                : string.Empty;
            if (btnReturnToDeliveres != null)
                btnReturnToDeliveres.Enabled = !offerInvite;
            if (offerInvite)
            {
                hdnQuaffeeLoversContactId.Value = customerId.ToString(CultureInfo.InvariantCulture);
                litQuaffeeLoversInvite.Text = HttpUtility.HtmlEncode(invitePrompt ?? string.Empty);
                btnQuaffeeLoversInvite.Text = MessageProvider.Get(MessageKeys.QuaffeeLovers.InviteButton);
                btnQuaffeeLoversLater.Text = MessageProvider.Get(MessageKeys.QuaffeeLovers.LaterButton);
            }
        }

        protected void btnDone_Click(object sender, EventArgs e)
        {
            try
            {
                Label customerID = (Label)fvOrderDone.FindControl("CustomerIDLabel");
                Label companyName = (Label)fvOrderDone.FindControl("CompanyNameLabel");
                TextBox byDate = (TextBox)fvOrderDone.FindControl("ByDateTextBox");

                if (customerID == null || companyName == null || byDate == null)
                {
                    SetStatus("Could not read order header. Return to Delivery Sheet and try again.", isError: true);
                    updtpnlOrderDone.Update();
                    return;
                }

                if (!int.TryParse(customerID.Text, out int customerId) || customerId <= 0)
                {
                    SetStatus("Invalid contact on this order.", isError: true);
                    updtpnlOrderDone.Update();
                    return;
                }

                if (!DateTime.TryParse(byDate.Text, out DateTime deliveryDate))
                {
                    SetStatus("Please enter a valid delivery date.", isError: true);
                    updtpnlOrderDone.Update();
                    return;
                }

                UpdateTrackingUi();
                string trackingNumber = (tbxTrackingNumber.Text ?? string.Empty).Trim();
                if (pnlTracking.Visible && string.IsNullOrWhiteSpace(trackingNumber))
                {
                    SetStatus(MessageProvider.Get(MessageKeys.Order.TrackingRequired), isError: true);
                    updtpnlOrderDone.Update();
                    return;
                }

                int? courierServiceId = GetSelectedCourierServiceId();
                if (pnlTracking.Visible && !string.IsNullOrWhiteSpace(trackingNumber))
                {
                    int excludeOrderId = 0;
                    if (TempOrderSession.TryResolve(out _, out int resolvedOrderId))
                        excludeOrderId = resolvedOrderId;

                    string duplicateWarning = OrderDoneManager.GetDuplicateWaybillWarning(
                        trackingNumber, courierServiceId, excludeOrderId);
                    if (!string.IsNullOrEmpty(duplicateWarning))
                    {
                        SetStatus(duplicateWarning, isError: true);
                        new showMessageBox(Page, "Duplicate tracking number", duplicateWarning);
                        updtpnlOrderDone.Update();
                        return;
                    }

                    string formatWarning = OrderDoneManager.GetWaybillFormatWarning(trackingNumber, courierServiceId);
                    if (!WaybillFormatConfirmed(formatWarning, trackingNumber, courierServiceId))
                    {
                        SetStatus("Check the waybill: fix the number or courier, or tick 'Yes, this waybill is right' and press Done again.", isError: true);
                        updtpnlOrderDone.Update();
                        return;
                    }
                    if (!string.IsNullOrEmpty(formatWarning))
                        AppLogger.WriteLog(SystemConstants.LogTypes.Orders,
                            $"Order Done: contact {customerId} | waybill '{trackingNumber}' kept after the format warning: {formatWarning}");
                }

                string statusKey = null;
                switch (rbtnSendConfirm.SelectedValue)
                {
                    case "postbox":
                        statusKey = MessageKeys.Order.StatusPostbox;
                        break;
                    case "dispatched":
                        statusKey = MessageKeys.Order.StatusDispatched;
                        break;
                    case "collected":
                        statusKey = MessageKeys.Order.StatusCollected;
                        break;
                    case "done":
                        statusKey = MessageKeys.Order.StatusDelivered;
                        break;
                }

                SetStatus("Completing order...", isError: null);
                btnDone.Enabled = false;
                btnDone.Text = "Updating...";
                updtpnlOrderDone.Update();

                var result = OrderDoneManager.CompleteOrder(
                    customerId,
                    deliveryDate,
                    tbxStock.Text,
                    tbxCount.Text,
                    statusKey,
                    trackingNumber,
                    courierServiceId);

                bool emailWarn = !string.IsNullOrEmpty(result.Message)
                    && result.Message.IndexOf("email failed", StringComparison.OrdinalIgnoreCase) >= 0;

                if (result.Success && !emailWarn)
                {
                    SetStatus(result.Message, isError: false);
                    if (!result.OfferQuaffeeLoversInvite)
                    {
                        new showMessageBox(Page,
                            MessageProvider.Get(MessageKeys.Order.CompletedTitle),
                            MessageProvider.Format(MessageKeys.Order.CompletedSuccess, companyName.Text));
                    }
                }
                else if (result.Success)
                {
                    SetStatus(result.Message, isError: null);
                    if (!result.OfferQuaffeeLoversInvite)
                    {
                        new showMessageBox(Page,
                            MessageProvider.Get(MessageKeys.Order.CompletedTitle),
                            result.Message);
                    }
                }
                else
                {
                    SetStatus(result.Message, isError: true);
                    btnDone.Enabled = true;
                    btnDone.Text = "Done";
                    new showMessageBox(Page,
                        MessageProvider.Get(MessageKeys.Order.CompletedFailed),
                        result.Message);
                    updtpnlOrderDone.Update();
                    return;
                }

                ShowResults(companyName.Text, customerId, result.OriginalUsage,
                    result.OfferQuaffeeLoversInvite, result.QuaffeeLoversPrompt);
                updtpnlOrderDone.Update();
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Orders, $"OrderDone: btnDone_Click failed: {ex.Message}");
                SetStatus("Error completing order: " + ex.Message, isError: true);
                btnDone.Enabled = true;
                btnDone.Text = "Done";
                new showMessageBox(Page, MessageProvider.Get(MessageKeys.Order.CompletedFailed), ex.Message);
                updtpnlOrderDone.Update();
            }
        }

        protected void btnQuaffeeLoversInvite_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(hdnQuaffeeLoversContactId.Value, NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out int contactId)
                || contactId <= 0)
            {
                SetStatus(MessageProvider.Format(MessageKeys.QuaffeeLovers.InviteFailed, "missing contact."),
                    isError: true);
                updtpnlOrderDone.Update();
                return;
            }

            try
            {
                QuaffeeLoversProcessResult invite = new QuaffeeLoversMembershipManager()
                    .TryInviteIfEligible(contactId, ContactChangeLogManager.CurrentUserName());
                if (invite.Succeeded)
                {
                    CloseQuaffeeLoversAsk();
                    SetStatus(invite.Message, isError: false);
                    new showMessageBox(Page,
                        MessageProvider.Get(MessageKeys.QuaffeeLovers.InviteTitle),
                        invite.Message);
                }
                else
                {
                    SetStatus(MessageProvider.Format(MessageKeys.QuaffeeLovers.InviteFailed, invite.Message),
                        isError: true);
                    new showMessageBox(Page,
                        MessageProvider.Get(MessageKeys.QuaffeeLovers.InviteTitle),
                        MessageProvider.Format(MessageKeys.QuaffeeLovers.InviteFailed, invite.Message));
                }
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Woo,
                    "OrderDone: Quaffee Lovers invite failed for contact " + contactId + ": " + ex.Message);
                SetStatus(MessageProvider.Format(MessageKeys.QuaffeeLovers.InviteFailed, ex.Message),
                    isError: true);
            }
            updtpnlOrderDone.Update();
        }

        protected void btnQuaffeeLoversLater_Click(object sender, EventArgs e)
        {
            CloseQuaffeeLoversAsk();
            SetStatus(MessageProvider.Get(MessageKeys.QuaffeeLovers.InviteDeferred), isError: null);
            updtpnlOrderDone.Update();
        }

        private void CloseQuaffeeLoversAsk()
        {
            pnlQuaffeeLoversInvite.Visible = false;
            hdnQuaffeeLoversAsk.Value = "0";
            if (btnReturnToDeliveres != null)
                btnReturnToDeliveres.Enabled = true;
        }

        protected void btnReturnToDeliveres_Click(object sender, EventArgs e)
        {
            Response.Redirect("~/Pages/DeliverySheet.aspx", false);
            Context.ApplicationInstance.CompleteRequest();
        }

        protected void btnCancel_Click(object sender, ImageClickEventArgs e)
        {
            TempOrderSession.CleanupCurrentTempOrder();
            Response.Redirect("~/Pages/DeliverySheet.aspx", false);
            Context.ApplicationInstance.CompleteRequest();
        }
    }
}
