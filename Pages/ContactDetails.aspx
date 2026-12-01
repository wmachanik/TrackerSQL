<%@ Page Title="Contact Details" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" MaintainScrollPositionOnPostback="true"
    CodeBehind="ContactDetails.aspx.cs" Inherits="TrackerSQL.Pages.ContactDetails" %>

<asp:Content ID="cntContactDetailsHdr" title="Contact Details" ContentPlaceHolderID="HeadContent" runat="server">
    <%-- Keep HeadContent free of <%= %> — ScriptManager cannot modify <head> when it contains code blocks. --%>
    <script type="text/javascript">
        function redirect(url) {
            alert("Contact Added");
            window.location = url;
        }
        function showMessage(thisMessage) {
            alert(thisMessage);
        }
        function contactDetailsBeginAddLast(btn) {
            if (typeof contactDetailsConfirmLeave === 'function' && !contactDetailsConfirmLeave())
                return false;
            if (!btn || btn.getAttribute('data-busy') === '1')
                return false;
            btn.setAttribute('data-busy', '1');
            btn.value = 'Adding...';
            return true;
        }
    </script>
</asp:Content>
<asp:Content ID="cntContactDetailsBdy" ContentPlaceHolderID="MainContent" runat="server">
    <asp:Label ID="lblContactID" Visible="false" runat="server" />
    <asp:ScriptManager ID="smContactDetails" runat="server" EnablePartialRendering="true" />

    <asp:Panel ID="pnlContactDetails" runat="server" CssClass="simpleForm page-tone-panel page-tone-contacts">
        <div class="page-tone-header tool-card-header">
            <img class="tool-card-icon" src="../images/imgButtons/icons8-new-contact-48.png" alt="" />
            <div>
                <h1 class="page-tone-title">Contact Details</h1>
                <p class="page-tone-subtitle">Manage contact information and accounts</p>
            </div>
        </div>

        <%-- No AssociatedUpdatePanelID: show for all async postbacks (form, tabs, account actions) --%>
        <asp:UpdateProgress ID="uprgContactDetails" runat="server"
            DisplayAfter="0" DynamicLayout="true">
        <ProgressTemplate>
                <div class="status-message status-info page-tone-progress">
                    <img src="../images/animi/QuaffeeProgress.gif" alt="please wait..." />
                    &nbsp;Please wait...
                </div>
        </ProgressTemplate>
    </asp:UpdateProgress>

        <asp:HiddenField ID="hdnContactDirty" runat="server" Value="0" />

    <asp:UpdatePanel ID="upnlContactDetails" runat="server" ChildrenAsTriggers="true" UpdateMode="Conditional">
        <Triggers>
            <asp:AsyncPostBackTrigger ControlID="btnUpdate" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="btnInsert" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="btnDuplicateAddAnyway" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="btnDuplicateMerge" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="btnDuplicateCancel" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="btnCopy2AccInfo" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="btnForceNext" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="btnForceCheckup" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="btnSendReminder" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="btnRecalcAverage" EventName="Click" />
            <asp:PostBackTrigger ControlID="btnUpdateAndReturn" />
            <asp:PostBackTrigger ControlID="btnAddLasOrder" />
            <asp:PostBackTrigger ControlID="btnCancel" />
        </Triggers>
        <ContentTemplate>
            <table class="TblMudZebra" cellpadding="0" cellspacing="0">
                <tr>
                    <td>Company Name</td>
                    <td colspan="4"><asp:TextBox ID="CompanyNameTextBox" runat="server" Width="33em" /></td>
                    <td><asp:Label ID="CompanyIDLabel" runat="server" /></td>
                </tr>
                <tr>
                    <td>First Name</td>
                    <td><asp:TextBox ID="ContactFirstNameTextBox" runat="server" /></td>
                    <td>Last Name</td>
                    <td><asp:TextBox ID="ContactLastNameTextBox" runat="server" /></td>
                    <td>Title</td>
                    <td><asp:TextBox ID="ContactTitleTextBox" runat="server" Width="3em" /></td>
                </tr>
                <tr>
                    <td>Alt First Name</td>
                    <td><asp:TextBox ID="ContactAltFirstNameTextBox" runat="server" /></td>
                    <td>Alt Last Name</td>
                    <td><asp:TextBox ID="ContactAltLastNameTextBox" runat="server" /></td>
                    <td>&nbsp;</td><td>&nbsp;</td>
                </tr>
                <tr>
                    <td>Address</td>
                    <td colspan="3"><asp:TextBox ID="BillingAddressTextBox" runat="server" Width="33em" /></td>
                    <td>Department</td>
                    <td><asp:TextBox ID="DepartmentTextBox" runat="server" /></td>
                </tr>
                <tr>
                    <td>Post Code</td>
                    <td>
                        <asp:TextBox ID="PostalCodeTextBox" runat="server" />
                        <asp:Button ID="btnSuggestPostal" runat="server" Text="Suggest"
                            CssClass="filter-panel-btn contact-postal-suggest" CausesValidation="false"
                            OnClick="btnSuggestPostal_Click"
                            ToolTip="Fill postcode from address / suburb; set area if shared postcode can be resolved" />
                    </td>
                    <td>Delivery Area</td>
                    <td>
                        <asp:DropDownList ID="ddlAreas" runat="server" AppendDataBoundItems="True" DataSourceID="odsAreas" DataTextField="AreaName" DataValueField="AreaID">
                            <asp:ListItem Value="0" Text="-please select-" />
                        </asp:DropDownList>
                        <asp:RequiredFieldValidator ID="RequiredFieldValidatorAreas" runat="server"
                            ErrorMessage="Please select a delivery area" ControlToValidate="ddlAreas" InitialValue="0"
                            Display="None" />
                    </td>
                    <td>Prov</td>
                    <td><asp:TextBox ID="ProvinceTextBox" runat="server" /></td>
                </tr>
                <tr>
                    <td>Phone</td>
                    <td><asp:TextBox ID="PhoneNumberTextBox" runat="server" /></td>
                    <td>Cell</td>
                    <td><asp:TextBox ID="CellNumberTextBox" runat="server" /></td>
                    <td>Fax</td>
                    <td><asp:TextBox ID="FaxNumberTextBox" runat="server" /></td>
                </tr>
                <tr>
                    <td>Email</td>
                    <td><asp:TextBox ID="EmailAddressTextBox" runat="server" Width="100%" /></td>
                    <td>Alt Email Addr</td>
                    <td colspan="3"><asp:TextBox ID="AltEmailAddressTextBox" runat="server" Width="25em" /></td>
                </tr>
                <tr>
                    <td>Contact Type</td>
                    <td>
                        <asp:DropDownList ID="ddlContactTypes" runat="server" DataSourceID="odsContactTypes" DataTextField="ContactTypeDesc" DataValueField="ContactTypeID" AppendDataBoundItems="true">
                            <asp:ListItem Value="0" Text="-please select-" />
                        </asp:DropDownList>
                    </td>
                    <td>Equip Type</td>
                    <td>
                        <asp:DropDownList ID="ddlEquipTypes" runat="server" AppendDataBoundItems="true" DataSourceID="odsEquipTypes" DataTextField="EquipTypeName" DataValueField="EquipTypeId">
                            <asp:ListItem Text="none" Value="0" />
                        </asp:DropDownList>
                    </td>
                    <td>S/N</td>
                    <td><asp:TextBox ID="MachineSNTextBox" runat="server" /></td>
                </tr>
                <tr>
                    <td>1st Preference</td>
                    <td>
                        <asp:DropDownList ID="ddlFirstPreference" runat="server" AppendDataBoundItems="true" DataSourceID="odsItems" DataTextField="ItemDesc" DataValueField="ItemID">
                            <asp:ListItem Text="none" Value="0" />
                        </asp:DropDownList>
                    </td>
                    <td>Pri Pref Qty</td>
                    <td><asp:TextBox ID="PriPrefQtyTextBox" runat="server" /></td>
                    <td>Packaging</td>
                    <td>
                        <asp:DropDownList ID="ddlItemPackagingTypes" runat="server" AppendDataBoundItems="true" DataSourceID="odsItemPackagingTypes" DataTextField="ItemPackagingDesc" DataValueField="ItemPackagingID">
                            <asp:ListItem Text="none" Value="0" />
                        </asp:DropDownList>
                    </td>
                </tr>
                <tr>
                    <td>Delivery By</td>
                    <td>
                        <asp:DropDownList ID="ddlDeliveryBy" runat="server" AppendDataBoundItems="true" DataSourceID="odsPersons" DataTextField="Abbreviation" DataValueField="PersonID"
                            AutoPostBack="true" OnSelectedIndexChanged="ddlDeliveryBy_SelectedIndexChanged">
                            <asp:ListItem Text="- ? -" Value="0" />
                        </asp:DropDownList>
                        <asp:RequiredFieldValidator ID="ddlDeliveryByRequiredFieldValidator" runat="server"
                            ErrorMessage="Please select who will deliver" ControlToValidate="ddlDeliveryBy" InitialValue="0"
                            Display="None" />
                    </td>
                    <td>Agent</td>
                    <td>
                        <asp:DropDownList ID="ddlAgent" runat="server" AppendDataBoundItems="true" DataSourceID="odsPersons" DataTextField="Abbreviation" DataValueField="PersonID">
                            <asp:ListItem Text="none" Value="0" />
                        </asp:DropDownList>
                    </td>
                    <asp:PlaceHolder ID="phCourier" runat="server">
                        <td>Courier</td>
                        <td>
                            <asp:DropDownList ID="ddlCourierService" runat="server" />
                        </td>
                    </asp:PlaceHolder>
                    <asp:PlaceHolder ID="phCourierBlank" runat="server" Visible="false">
                        <td><asp:Label ID="lblGpsCaption" runat="server" Text="GPS" Visible="false"
                            ToolTip="Where our driver delivers: looked up once from the address, kept until the address changes" /></td>
                        <td>
                            <asp:Label ID="lblGpsLocation" runat="server" CssClass="contact-gps-value" />
                            <asp:Button ID="btnGpsCheck" runat="server" Text="Check" Visible="false"
                                CssClass="filter-panel-btn contact-postal-suggest" CausesValidation="false" UseSubmitBehavior="false"
                                ToolTip="Open the map: confirm the pin, drag it, type GPS co-ordinates or search for the address" />
                            <asp:Button ID="btnGpsRefresh" runat="server" CssClass="contact-gps-refresh" CausesValidation="false"
                                OnClick="btnGpsRefresh_Click" UseSubmitBehavior="false" TabIndex="-1" />
                        </td>
                    </asp:PlaceHolder>
                </tr>
                <tr>
                    <td>Alt. Addresses</td>
                    <td>
                        <asp:CheckBox ID="chkDeliveryOnBehalf" runat="server" Text="This contact has alternative delivery addresses"
                            AutoPostBack="true" OnCheckedChanged="chkDeliveryOnBehalf_CheckedChanged" />
                        <asp:Label ID="lblDeliveryOnBehalfPending" runat="server" Visible="false" CssClass="muted small"
                            Text="Restart the site once (database update)." />
                    </td>
                    <td>Reminders</td>
                    <td colspan="4">[<asp:Label ID="ReminderCountLabel" runat="server" />] &ndash; Last sent: <asp:Label ID="LastReminderLabel" runat="server" /></td>
                </tr>
                <tr>
                    <td>Stati</td>
                    <td colspan="5">
                        <asp:CheckBox ID="enabledCheckBox" runat="server" Text="Enabled" TextAlign="Right" Checked="true" />
                        <asp:CheckBox ID="autofulfillCheckBox" runat="server" Text="Auto Fulfill" TextAlign="Right" />
                        <asp:CheckBox ID="UsesFilterCheckBox" runat="server" Text="Uses Filter" TextAlign="Right" />
                        <asp:CheckBox ID="PredictionDisabledCheckBox" runat="server" Text="Prediction Disabled" TextAlign="Right" />
                        <asp:CheckBox ID="AlwaysSendChkUpCheckBox" runat="server" Text="Always Send Checkup" TextAlign="Right" />
                        <asp:CheckBox ID="NormallyRespondsCheckBox" runat="server" Text="Normally Responds" TextAlign="Right" />
                    </td>
                </tr>
                <tr>
                    <td>Notes</td>
                    <td colspan="5"><asp:TextBox ID="NotesTextBox" runat="server" TextMode="MultiLine" Height="4em" Width="93%" /></td>
                </tr>
                <tr>
                    <td colspan="6" class="rowOddC button-row">
                        <asp:Button ID="btnUpdate" Text="Save" runat="server" CssClass="filter-panel-btn"
                            OnClick="btnUpdate_Click" ToolTip="Save this contact and stay on the page" />
                        <asp:Button ID="btnUpdateAndReturn" Text="Save &amp; Return" runat="server" CssClass="filter-panel-btn"
                            OnClick="btnUpdateAndReturn_Click"
                            OnClientClick="return contactDetailsAllowNavigate();"
                            ToolTip="Save and return to the page you came from" />
                        <asp:Button ID="btnInsert" Text="Insert" runat="server" CssClass="filter-panel-btn"
                            OnClick="btnInsert_Click" ToolTip="Insert a new contact" />
                        <asp:Button ID="btnCopy2AccInfo" Text="Copy2Acc" runat="server" CssClass="filter-panel-btn"
                            OnClick="btnCopy2AccInfo_Click" CausesValidation="false" ToolTip="Copy contact fields into account info" />
                        <asp:Button ID="btnAddLasOrder" Text="Add Last" runat="server" CssClass="filter-panel-btn"
                            OnClick="btnAddLasOrder_Click" CausesValidation="false"
                            OnClientClick="return contactDetailsBeginAddLast(this);"
                            ToolTip="Create order from last order" />
                        <asp:Button ID="btnForceNext" Text="Force Next" runat="server" CssClass="filter-panel-btn"
                            OnClick="btnForceNext_Click" CausesValidation="false"
                            ToolTip="Skip about a week of prediction (sets Next Coffee forward)" />
                        <asp:Button ID="btnForceCheckup" Text="Force Checkup" runat="server" CssClass="filter-panel-btn"
                            OnClick="btnForceCheckup_Click" CausesValidation="false"
                            ToolTip="Force contact into next checkup cycle (Next Coffee in 5 days, reset reminders)" />
                        <asp:Button ID="btnSendReminder" Text="Send Reminder" runat="server" CssClass="filter-panel-btn"
                            OnClick="btnSendReminder_Click" CausesValidation="false"
                            OnClientClick="return confirm('Send a coffee checkup reminder email to this contact now?');"
                            ToolTip="Email a checkup reminder now (updates last reminder date and count)" />
                        <asp:Button ID="btnRecalcAverage" Text="Recalc Ave" runat="server" CssClass="filter-panel-btn"
                            OnClick="btnRecalcAverage_Click" CausesValidation="false" />
                        <span class="image-button" title="Return to the page you came from without saving">
                            <asp:ImageButton ID="btnCancel" runat="server"
                                ImageUrl="~/images/imgButtons/Back.gif"
                                AlternateText="Back"
                                ToolTip="Return to the page you came from without saving"
                                OnClick="btnCancel_Click"
                                CausesValidation="false"
                                OnClientClick="return contactDetailsConfirmLeave();" />
                        </span>
                    </td>
                </tr>
            </table>

            <asp:Panel ID="pnlDuplicatePrompt" runat="server" Visible="false"
                CssClass="confirm-modal-overlay" data-tracker-unsaved-ignore="1">
                <div class="confirm-modal">
                    <h2><asp:Literal ID="litDuplicateTitle" runat="server" Text="Possible duplicate contact" /></h2>
                    <div class="confirm-modal-option">
                        <asp:Literal ID="litDuplicatePrompt" runat="server" />
                    </div>
                    <asp:Panel ID="pnlDuplicateYes" runat="server" Visible="false" CssClass="confirm-modal-option">
                        <asp:Literal ID="litDuplicateYes" runat="server" />
                        <asp:TextBox ID="txtDuplicateYes" runat="server" MaxLength="8" Width="8em" AutoCompleteType="Disabled" />
                    </asp:Panel>
                    <div class="button-row confirm-modal-buttons">
                        <asp:Button ID="btnDuplicateAddAnyway" runat="server" Text="Add as new (unique name)"
                            CssClass="filter-panel-btn" OnClick="btnDuplicateAddAnyway_Click"
                            CausesValidation="false"
                            ToolTip="Create/save with a unique name (appends a number if needed)" />
                        <asp:Button ID="btnDuplicateMerge" runat="server" Text="Merge into existing"
                            CssClass="filter-panel-btn" OnClick="btnDuplicateMerge_Click"
                            CausesValidation="false"
                            ToolTip="Fill blank fields on the existing contact from this form, then open that contact" />
                        <asp:Button ID="btnDuplicateCancel" runat="server" Text="Cancel"
                            CssClass="filter-panel-btn" OnClick="btnDuplicateCancel_Click"
                            CausesValidation="false"
                            ToolTip="Do not create or change contacts" />
                    </div>
                </div>
            </asp:Panel>

            <div class="status-message mt-12" id="pnlStatus" runat="server">
                <asp:Literal ID="ltrlStatus" Text="" runat="server" />
            </div>
            <asp:ValidationSummary ID="valContactSave" runat="server" CssClass="status-message status-error mt-8"
                HeaderText="Please fix the following:" DisplayMode="BulletList" ShowSummary="true" />
        </ContentTemplate>
    </asp:UpdatePanel>

    <asp:UpdatePanel ID="uppnlTabContainer" runat="server" UpdateMode="Conditional" ChildrenAsTriggers="true">
        <ContentTemplate>
            <%-- No AutoPostBack: all tab content is bound on load, so switching is instant
                 client-side (a server round trip here left the progress overlay stuck). --%>
            <ajaxToolkit:TabContainer ID="tabcContact" runat="server" AutoPostBack="false">
                <ajaxToolkit:TabPanel runat="server" HeaderText="Settings" ID="tabpnlSettings">
                    <ContentTemplate>
                        <div class="pad-4 contact-settings-tab">
                            <asp:Panel ID="pnlContactPortalSection" runat="server" CssClass="settings-section">
                                <h3 class="settings-section-title">Contact portal</h3>
                                <table class="TblCoffee" cellpadding="0" cellspacing="0">
                                    <tr>
                                        <td>Status</td>
                                        <td>
                                            <asp:Label ID="lblPortalStatus" runat="server" Text="" />
                                        </td>
                                    </tr>
                                    <tr>
                                        <td colspan="2">
                                            <asp:Literal ID="ltrlPortalConflicts" runat="server" EnableViewState="false" />
                                        </td>
                                    </tr>
                                    <tr>
                                        <td colspan="2" class="button-row">
                                            <asp:Button ID="btnInvitePortal" Text="Invite to portal" runat="server" CssClass="filter-panel-btn"
                                                OnClick="btnInvitePortal_Click" CausesValidation="false"
                                                OnClientClick="return confirm('Email this contact a temporary password for the contact portal?');"
                                                ToolTip="Create or reset Contact-role login and email a temporary password" />
                                            <asp:Button ID="btnViewInPortal" Text="View in portal" runat="server" Visible="false"
                                                CssClass="filter-panel-btn portal-preview-btn" CausesValidation="false"
                                                ToolTip="Administrators: open the Contact Portal as this contact in a new tab (read-only preview)" />
                                        </td>
                                    </tr>
                                </table>
                            </asp:Panel>

                            <asp:Panel ID="pnlWooCommerceSection" runat="server" CssClass="settings-section">
                                <h3 class="settings-section-title">WooCommerce</h3>
                                <table class="TblCoffee" cellpadding="0" cellspacing="0">
                                    <tr>
                                        <td>Shop connection</td>
                                        <td class="button-row">
                                            <asp:Button ID="btnVerifyShopLogin" Text="Verify login" runat="server" CssClass="filter-panel-btn"
                                                OnClick="btnVerifyShopLogin_Click" CausesValidation="false"
                                                ToolTip="Test WooCommerce API keys and WordPress role admin login configured in WooCommerce Mapping" />
                                            <asp:Label ID="lblShopLoginVerify" runat="server" CssClass="muted small" />
                                        </td>
                                    </tr>
                                    <tr>
                                        <td>Woo orders</td>
                                        <td><asp:Label ID="lblWooOrderCount" runat="server" Text="&mdash;" /></td>
                                    </tr>
                                    <tr>
                                        <td>Orders before member</td>
                                        <td><asp:Label ID="lblWooOrderThreshold" runat="server" Text="&mdash;" /></td>
                                    </tr>
                                    <tr>
                                        <td>Woo customer</td>
                                        <td><asp:Label ID="lblWooCustomerInfo" runat="server" Text="&mdash;" /></td>
                                    </tr>
                                    <tr>
                                        <td>Shop role</td>
                                        <td><asp:Label ID="lblWooShopRole" runat="server" Text="&mdash;" /></td>
                                    </tr>
                                    <tr id="trQuaffeeExclude" runat="server">
                                        <td>Member Invite</td>
                                        <td>
                                            <asp:CheckBox ID="chkQuaffeeExcludeFromInvite" runat="server" AutoPostBack="true"
                                                Text="Do Not Invite As Member" TextAlign="Right"
                                                OnCheckedChanged="chkQuaffeeExcludeFromInvite_CheckedChanged" CausesValidation="false"
                                                ToolTip="Order Done and the invite list will not send the welcome or grant the shop member role. Force Member on this page still can." />
                                        </td>
                                    </tr>
                                    <tr id="trQuaffeeLoversStatus" runat="server">
                                        <td>Quaffee Lovers</td>
                                        <td>
                                            <asp:Panel ID="pnlQuaffeeLoversStati" runat="server" CssClass="contact-stati-quaffee">
                                                <asp:Label ID="lblQuaffeeLoversStatus" runat="server" CssClass="status-badge" Visible="false" />
                                            </asp:Panel>
                                            <asp:Label ID="lblQuaffeeLoversDetail" runat="server" CssClass="muted small" Visible="false" />
                                        </td>
                                    </tr>
                                    <tr>
                                        <td colspan="2" class="button-row">
                                            <asp:Button ID="btnQuaffeeCheckWoo" Text="Check Woo" runat="server" CssClass="filter-panel-btn"
                                                OnClick="btnQuaffeeCheckWoo_Click" CausesValidation="false"
                                                ToolTip="Look up this contact on the shop and refresh member role status (no email)" />
                                            <asp:Button ID="btnQuaffeeInviteMember" Text="Invite member" runat="server" CssClass="filter-panel-btn"
                                                OnClick="btnQuaffeeInviteMember_Click" CausesValidation="false"
                                                OnClientClick="return confirm('Grant the shop member role and send the welcome email?');"
                                                ToolTip="When they have enough completed shop orders — grant member and send welcome email" />
                                            <asp:Button ID="btnQuaffeeForceMember" Text="Force member" runat="server" CssClass="filter-panel-btn"
                                                OnClick="btnQuaffeeForceMember_Click" CausesValidation="false"
                                                OnClientClick="return confirm('Grant the shop member role and send welcome email, even if they have fewer orders than the threshold?');"
                                                ToolTip="Grant the configured shop member role and welcome email (ignores order threshold)" />
                                            <asp:Button ID="btnQuaffeeDisableMember" Text="Disable member" runat="server" CssClass="filter-panel-btn"
                                                OnClick="btnQuaffeeDisableMember_Click" CausesValidation="false"
                                                OnClientClick="return confirm('Remove the shop member role (set to customer) and clear Quaffee Lovers membership?');"
                                                ToolTip="Sets shop role to customer and clears membership in Tracker" />
                                        </td>
                                    </tr>
                                </table>
                            </asp:Panel>
                        </div>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
                <ajaxToolkit:TabPanel ID="tabpnlAccountInfo" runat="server" HeaderText="Accounts Info">
                    <ContentTemplate>
                        <asp:UpdatePanel ID="dvContactsAccInfoUpdatePanel" runat="server" ChildrenAsTriggers="true" UpdateMode="Conditional">
                            <ContentTemplate>
                                <table class="TblCoffee" cellpadding="0" cellspacing="0">
                                    <tr>
                                        <td>Acc Company Name</td>
                                        <td><asp:TextBox ID="accFullCoNameTextBox" runat="server" Width="20em" /></td>
                                        <td>Contact VAT No</td>
                                        <td><asp:TextBox ID="accContactVATNoTextBox" runat="server" Width="15em" /></td>
                                    </tr>
                                    <tr>
                                        <td>Invoice Type</td>
                                        <td>
                                            <asp:DropDownList ID="accInvoiceTypesDropDownList" runat="server" DataSourceID="odsInvoiceTypes" DataTextField="InvoiceTypeDesc" DataValueField="InvoiceTypeID" AppendDataBoundItems="true">
                                                <asp:ListItem Text="-select-" Value="0" />
                                            </asp:DropDownList>
                                        </td>
                                        <td colspan="2" align="center">
                                            <asp:CheckBox ID="accRequiresPurchOrderCheckBox" runat="server" Text="Requires Purchase Order" />
                                            <asp:CheckBox ID="accEnabledCheckBox" runat="server" Text="Account Enabled" />
                                        </td>
                                    </tr>
                                    <!-- Billing / Shipping etc (restored) -->
                                    <tr>
                                        <td>Billing Address</td>
                                        <td>1:<asp:TextBox ID="accBillAddr1TextBox" runat="server" Width="20em" /><br />
                                            2:<asp:TextBox ID="accBillAddr2TextBox" runat="server" Width="20em" /><br />
                                            3:<asp:TextBox ID="accBillAddr3TextBox" runat="server" Width="20em" /><br />
                                            4:<asp:TextBox ID="accBillAddr4TextBox" runat="server" Width="20em" /><br />
                                            5:<asp:TextBox ID="accBillAddr5TextBox" runat="server" Width="15em" /></td>
                                        <td>Shipping Address</td>
                                        <td>1:<asp:TextBox ID="accShipAddr1TextBox" runat="server" Width="20em" /><br />
                                            2:<asp:TextBox ID="accShipAddr2TextBox" runat="server" Width="20em" /><br />
                                            3:<asp:TextBox ID="accShipAddr3TextBox" runat="server" Width="20em" /><br />
                                            4:<asp:TextBox ID="accShipAddr4TextBox" runat="server" Width="20em" /><br />
                                            5:<asp:TextBox ID="accShipAddr5TextBox" runat="server" Width="15em" /></td>
                                    </tr>
                                    <tr>
                                        <td>Accounts First Name</td>
                                        <td><asp:TextBox ID="accFirstNameTextBox" runat="server" Width="20em" /></td>
                                        <td>Accounts Last Name</td>
                                        <td><asp:TextBox ID="accLastNameTextBox" runat="server" Width="20em" /></td>
                                    </tr>
                                    <tr>
                                        <td>Accounts Email</td>
                                        <td colspan="3"><asp:TextBox ID="accAccEmailTextBox" runat="server" Width="30em" /></td>
                                    </tr>
                                    <tr>
                                        <td>Accounts CC FirstName</td>
                                        <td><asp:TextBox ID="accAltFirstNameTextBox" runat="server" Width="20em" /></td>
                                        <td>Accounts CC LastName</td>
                                        <td><asp:TextBox ID="accAltLastNameTextBox" runat="server" Width="20em" /></td>
                                    </tr>
                                    <tr>
                                        <td>Accounts CC Email</td>
                                        <td colspan="3"><asp:TextBox ID="accAltEmailTextBox" runat="server" Width="30em" /></td>
                                    </tr>
                                    <tr>
                                        <td>Payment Terms</td>
                                        <td>
                                            <asp:DropDownList ID="accPaymentTermsDropDownList" runat="server" DataSourceID="odsPaymentTerms" DataTextField="PaymentTermDesc" DataValueField="PaymentTermID" AppendDataBoundItems="true" OnDataBound="accPaymentTermsDropDownList_DataBound">
                                                <asp:ListItem Text="-select-" Value="0" />
                                            </asp:DropDownList>
                                        </td>
                                        <td>Price Level</td>
                                        <td>
                                            <asp:DropDownList ID="accPriceLevelsDropDownList" runat="server" DataSourceID="odsPriceLevels" DataTextField="PriceLevelDesc" DataValueField="PriceLevelID" AppendDataBoundItems="true">
                                                <asp:ListItem Text="-select-" Value="" />
                                            </asp:DropDownList>
                                        </td>
                                    </tr>
                                    <tr>
                                        <td>Registration No.</td>
                                        <td><asp:TextBox ID="accRegNoTextBox" runat="server" Width="15em" /></td>
                                        <td>Limit</td>
                                        <td><asp:TextBox ID="accLimitTextBox" runat="server" Width="15em" /></td>
                                    </tr>
                                    <tr>
                                        <td>Bank Account No.</td>
                                        <td><asp:TextBox ID="accBankAccNoTextBox" runat="server" Width="10em" /></td>
                                        <td>Bank Branch</td>
                                        <td><asp:TextBox ID="accBankBranchTextBox" runat="server" Width="10em" /></td>
                                    </tr>
                                    <tr>
                                        <td>Accounts Notes</td>
                                        <td colspan="3"><asp:TextBox ID="accNotesTextBox" runat="server" Width="40em" TextMode="MultiLine" /><asp:Label ID="ContactsAccInfoIDLabel" runat="server" CssClass="small" /></td>
                                    </tr>
                                    <tr>
                                        <td colspan="4" class="horizMiddle button-row">
                                            <asp:Button ID="accAddDetailsButton" runat="server" Text="Add Account Details"
                                                CssClass="filter-panel-btn" OnClick="accAddDetailsButton_Click"
                                                ToolTip="Create account details for this contact" />
                                            <asp:Button ID="accUpdateButton" runat="server" Text="Update Account Details"
                                                CssClass="filter-panel-btn" OnClick="accUpdateButton_Click"
                                                ToolTip="Save account details for this contact" />
                                        </td>
                                    </tr>
                                </table>
                            </ContentTemplate>
                        </asp:UpdatePanel>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
                <ajaxToolkit:TabPanel runat="server" HeaderText="Predicted Items" ID="tabpnlNextRequired">
                    <HeaderTemplate>Predicted Items</HeaderTemplate>
                    <ContentTemplate>
                        <asp:UpdatePanel ID="upnlNextItems" runat="server" UpdateMode="Conditional">
                            <ContentTemplate>
                                <div class="pad-4">
                                    <asp:GridView ID="gvPrediction" runat="server" CssClass="TblWhite small" AutoGenerateColumns="False">
                                        <Columns>
                                            <asp:BoundField DataField="LastCupCount" HeaderText="Last Cups" />
                                            <asp:BoundField DataField="NextCoffeeBy" HeaderText="Next Coffee" DataFormatString="{0:d}" />
                                            <asp:BoundField DataField="NextCleanOn" HeaderText="Next Clean" DataFormatString="{0:d}" />
                                            <asp:BoundField DataField="NextFilterEst" HeaderText="Next Filter" DataFormatString="{0:d}" />
                                            <asp:BoundField DataField="NextDescaleEst" HeaderText="Next Descale" DataFormatString="{0:d}" />
                                            <asp:BoundField DataField="NextServiceEst" HeaderText="Next Service" DataFormatString="{0:d}" />
                                            <asp:BoundField DataField="DailyConsumption" HeaderText="Daily Cons" DataFormatString="{0:0.###}" />
                                        </Columns>
                                    </asp:GridView>
                                </div>
                            </ContentTemplate>
                        </asp:UpdatePanel>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
                <ajaxToolkit:TabPanel runat="server" HeaderText="Item Usage" ID="tabpnlItems">
                    <HeaderTemplate>Item Usage</HeaderTemplate>
                    <ContentTemplate>
                        <asp:UpdatePanel ID="upnlItems" runat="server" UpdateMode="Conditional" ChildrenAsTriggers="true">
                            <ContentTemplate>
                                <div class="pad-4">
                                    <asp:GridView ID="gvContactItems" runat="server" AllowSorting="False" CssClass="TblWhite small"
                                        EmptyDataText="no data yet" AutoGenerateColumns="False" AllowPaging="True" PageSize="15"
                                        DataKeyNames="ContactItemUsageLineNo">
                                        <Columns>
                                            <asp:TemplateField ShowHeader="False">
                                                <ItemTemplate>
                                                    <asp:ImageButton ID="btnEditItem" runat="server" CausesValidation="False" CommandName="Edit"
                                                        AlternateText="Edit" ToolTip="Edit this usage line"
                                                        ImageUrl="~/images/imgButtons/EditItem.gif" />
                                                    &nbsp;
                                                    <asp:ImageButton ID="btnDeleteItem" runat="server" CausesValidation="False" CommandName="Delete"
                                                        AlternateText="Delete" ToolTip="Delete this usage line"
                                                        ImageUrl="~/images/imgButtons/DelItem.gif"
                                                        OnClientClick="return confirm('Are you sure you want to delete this item usage line?');" />
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:ImageButton ID="btnUpdateItem" runat="server" CausesValidation="False" CommandName="Update"
                                                        AlternateText="Update" ToolTip="Save this usage line"
                                                        ImageUrl="~/images/imgButtons/UpdateItem.gif" />
                                                    &nbsp;
                                                    <asp:ImageButton ID="btnCancelItem" runat="server" CausesValidation="False" CommandName="Cancel"
                                                        AlternateText="Cancel" ToolTip="Cancel edit"
                                                        ImageUrl="~/images/imgButtons/CancelItem.gif" />
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="#">
                                                <ItemTemplate>
                                                    <asp:Label ID="lblUsageLineNo" runat="server" Text='<%# Eval("ContactItemUsageLineNo") %>' CssClass="small" />
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:Label ID="lblUsageLineNoEdit" runat="server" Text='<%# Eval("ContactItemUsageLineNo") %>' CssClass="small" />
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="Date">
                                                <ItemTemplate>
                                                    <asp:Label ID="lblItemDate" runat="server" Text='<%# Eval("DeliveryDate", "{0:d}") %>' />
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:TextBox ID="tbxItemDate" runat="server" Text='<%# Bind("DeliveryDate", "{0:d}") %>' Width="7em" />
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="Item">
                                                <ItemTemplate>
                                                    <asp:Label ID="lblItemProvided" runat="server" Text='<%# Eval("ItemProvided") %>' />
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:DropDownList ID="ddlItemsUsage" runat="server" DataSourceID="odsItems"
                                                        DataTextField="ItemDesc" DataValueField="ItemID" AppendDataBoundItems="true">
                                                        <asp:ListItem Value="0" Text="n/a" />
                                                    </asp:DropDownList>
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="Qty">
                                                <ItemTemplate>
                                                    <asp:Label ID="lblQty" runat="server" Text='<%# Eval("QtyProvided", "{0:0.###}") %>' />
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:TextBox ID="tbxAmountProvided" runat="server" Text='<%# Bind("QtyProvided", "{0:0.###}") %>' Width="4em" />
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="Prep Type">
                                                <ItemTemplate>
                                                    <asp:Label ID="lblPrepType" runat="server" Text='<%# Eval("PrepType") %>' />
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:DropDownList ID="ddlPrepTypeUsage" runat="server" DataSourceID="odsItemPrepTypes"
                                                        DataTextField="ItemPrepTypeDesc" DataValueField="ItemPrepID" AppendDataBoundItems="true">
                                                        <asp:ListItem Value="0" Text="n/a" />
                                                    </asp:DropDownList>
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="Packaging">
                                                <ItemTemplate>
                                                    <asp:Label ID="lblPackaging" runat="server" Text='<%# Eval("Packaging") %>' />
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:DropDownList ID="ddlPackagingUsage" runat="server" DataSourceID="odsItemPackagingTypes"
                                                        DataTextField="ItemPackagingDesc" DataValueField="ItemPackagingID" AppendDataBoundItems="true">
                                                        <asp:ListItem Value="0" Text="n/a" />
                                                    </asp:DropDownList>
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="Notes">
                                                <ItemTemplate>
                                                    <asp:Label ID="lblNotes" runat="server" Text='<%# Eval("Notes") %>' />
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:TextBox ID="tbxNotes" runat="server" Text='<%# Bind("Notes") %>' TextMode="MultiLine" Rows="2" Width="12em" />
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                        </Columns>
                                    </asp:GridView>
                                </div>
                            </ContentTemplate>
                        </asp:UpdatePanel>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
                <ajaxToolkit:TabPanel runat="server" HeaderText="Change Log" ID="tabpnlChangeLog">
                    <HeaderTemplate>Change Log</HeaderTemplate>
                    <ContentTemplate>
                        <asp:UpdatePanel ID="upnlContactChangeLog" runat="server" UpdateMode="Conditional" ChildrenAsTriggers="true">
                            <ContentTemplate>
                                <div class="pad-4">
                                    <p class="sys-prefs-help">Field changes are stored here permanently (separate from Notes, which can be edited).</p>
                                    <asp:GridView ID="gvContactChangeLog" runat="server" CssClass="TblWhite small"
                                        AutoGenerateColumns="False" EmptyDataText="No field changes recorded yet."
                                        AllowPaging="True" PageSize="20"
                                        OnPageIndexChanging="gvContactChangeLog_PageIndexChanging"
                                        OnRowCreated="gvContactChangeLog_RowCreated">
                                        <Columns>
                                            <asp:BoundField DataField="ChangedAt" HeaderText="When" DataFormatString="{0:yyyy-MM-dd HH:mm}" />
                                            <asp:BoundField DataField="ChangedBy" HeaderText="By" />
                                            <asp:BoundField DataField="Source" HeaderText="Source" />
                                            <asp:BoundField DataField="FieldName" HeaderText="Field" />
                                            <asp:BoundField DataField="ChangeDisplay" HeaderText="Change" />
                                            <asp:BoundField DataField="Summary" HeaderText="Note" />
                                        </Columns>
                                        <PagerStyle CssClass="pager-row" />
                                        <PagerTemplate>
                                            <asp:PlaceHolder ID="plhPager" runat="server" />
                                        </PagerTemplate>
                                    </asp:GridView>
                                </div>
                            </ContentTemplate>
                        </asp:UpdatePanel>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
                <ajaxToolkit:TabPanel runat="server" HeaderText="Orders" ID="tabpnlOrders">
                    <HeaderTemplate>Orders</HeaderTemplate>
                    <ContentTemplate>
                        <asp:UpdatePanel ID="upnlContactOrders" runat="server" UpdateMode="Conditional" ChildrenAsTriggers="true">
                            <ContentTemplate>
                                <div class="pad-4">
                                    <asp:GridView ID="gvContactOrders" runat="server" CssClass="TblWhite small"
                                        AutoGenerateColumns="False" EmptyDataText="no orders yet"
                                        AllowPaging="True" PageSize="15"
                                        DataKeyNames="OrderID">
                                    <Columns>
                                            <asp:TemplateField ShowHeader="False">
                                                <ItemTemplate>
                                                    <asp:HyperLink ID="hlEditOrder" runat="server"
                                                        Visible='<%# (bool)Eval("IsEditable") %>'
                                                        ImageUrl="~/images/imgButtons/EditItem.gif"
                                                        ToolTip="Edit this order"
                                                        NavigateUrl='<%# Eval("EditNavigateUrl") %>' />
                                                    <asp:Image ID="imgOrderDone" runat="server"
                                                        Visible='<%# (bool)Eval("Done") %>'
                                                        ImageUrl="~/images/imgButtons/DoneButton.gif"
                                                        AlternateText="Done"
                                                        ToolTip="Order is done" />
                                                </ItemTemplate>
                                                <ItemStyle HorizontalAlign="Center" />
                                            </asp:TemplateField>
                                            <asp:BoundField DataField="OrderID" HeaderText="Order #" />
                                            <asp:BoundField DataField="OrderDate" HeaderText="Ordered" DataFormatString="{0:yyyy-MM-dd}" />
                                            <asp:BoundField DataField="PrepDate" HeaderText="Prep" DataFormatString="{0:yyyy-MM-dd}" />
                                            <asp:BoundField DataField="RequiredByDate" HeaderText="Required By" DataFormatString="{0:yyyy-MM-dd}" />
                                            <asp:BoundField DataField="ItemsDisplay" HeaderText="Item(s)" />
                                            <asp:BoundField DataField="StatusDisplay" HeaderText="Status" />
                                            <asp:BoundField DataField="WaybillNumber" HeaderText="Waybill" />
                                            <asp:TemplateField HeaderText="Confirmed">
                                                <ItemTemplate>
                                                    <asp:Label ID="lblOrderConfirmed" runat="server"
                                                        Text='<%# (bool)Eval("Confirmed") ? "Y" : "" %>' />
                                                </ItemTemplate>
                                                <ItemStyle HorizontalAlign="Center" />
                                            </asp:TemplateField>
                                        <asp:BoundField DataField="Notes" HeaderText="Notes" />
                                    </Columns>
                                        <PagerStyle CssClass="pager-row" />
                                        <PagerTemplate>
                                            <asp:PlaceHolder ID="plhPager" runat="server" />
                                        </PagerTemplate>
                                </asp:GridView>
                                </div>
                            </ContentTemplate>
                        </asp:UpdatePanel>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
                <ajaxToolkit:TabPanel runat="server" HeaderText="Waybills" ID="tabpnlWaybills" Visible="false">
                    <HeaderTemplate>Waybills</HeaderTemplate>
                    <ContentTemplate>
                        <div class="pad-4">
                            <asp:GridView ID="gvContactWaybills" runat="server" CssClass="TblWhite small"
                                AutoGenerateColumns="False" EmptyDataText="no dispatched waybills">
                                <Columns>
                                    <asp:TemplateField ShowHeader="False">
                                        <ItemTemplate>
                                            <asp:HyperLink ID="hlWaybillOrder" runat="server"
                                                ImageUrl="~/images/imgButtons/EditItem.gif"
                                                ToolTip="Open order to edit waybill"
                                                NavigateUrl='<%# Eval("OrderNavigateUrl") %>' />
                                        </ItemTemplate>
                                        <ItemStyle HorizontalAlign="Center" />
                                    </asp:TemplateField>
                                    <asp:BoundField DataField="OrderID" HeaderText="Order #" />
                                    <asp:BoundField DataField="DispatchedAt" HeaderText="Dispatched" DataFormatString="{0:yyyy-MM-dd}" />
                                    <asp:BoundField DataField="Carrier" HeaderText="Carrier" />
                                    <asp:BoundField DataField="WaybillNumber" HeaderText="Waybill" />
                                    <asp:BoundField DataField="DispatchStatus" HeaderText="Status" />
                                    <asp:BoundField DataField="WooNoteDisplay" HeaderText="Woo note" ItemStyle-HorizontalAlign="Center" />
                                    <asp:BoundField DataField="EmailSentDisplay" HeaderText="Email" ItemStyle-HorizontalAlign="Center" />
                                </Columns>
                            </asp:GridView>
                        </div>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
                <%-- Only visible when the driver app has captured proof of delivery for the contact --%>
                <ajaxToolkit:TabPanel runat="server" HeaderText="Proof of Delivery" ID="tabpnlProofs" Visible="false">
                    <HeaderTemplate>Proof of Delivery</HeaderTemplate>
                    <ContentTemplate>
                        <asp:UpdatePanel ID="upnlContactProofs" runat="server" UpdateMode="Conditional" ChildrenAsTriggers="true">
                        <ContentTemplate>
                        <div class="pad-4">
                            <p class="small muted">If the driver picked the wrong how, tap <strong>Change</strong> on that row and choose the right delivery outcome.</p>
                            <div class="pod-toolbar">
                                <label for="<%= txtPodEmail.ClientID %>">Email the proof of delivery to</label>
                                <asp:TextBox ID="txtPodEmail" runat="server" TextMode="Email" MaxLength="200" Columns="34"
                                    placeholder="the client's email address" />
                                <span class="small muted">Leave empty for the client's address (a walk-in's [#email#] in the order notes).</span>
                            </div>
                            <asp:Literal ID="litProofMessage" runat="server" />
                            <asp:GridView ID="gvContactProofs" runat="server" CssClass="TblWhite small contact-proofs-table"
                                AutoGenerateColumns="False" EmptyDataText="no proof of delivery" DataKeyNames="ProofID"
                                OnRowCommand="gvContactProofs_RowCommand"
                                OnRowEditing="gvContactProofs_RowEditing"
                                OnRowCancelingEdit="gvContactProofs_RowCancelingEdit"
                                OnRowUpdating="gvContactProofs_RowUpdating"
                                OnRowDataBound="gvContactProofs_RowDataBound">
                                <Columns>
                                    <asp:TemplateField ShowHeader="False">
                                        <ItemTemplate>
                                            <asp:HyperLink ID="hlProofOrder" runat="server"
                                                ImageUrl="~/images/imgButtons/EditItem.gif"
                                                ToolTip="Open the order"
                                                NavigateUrl='<%# Eval("OrderNavigateUrl") %>' />
                                        </ItemTemplate>
                                        <ItemStyle HorizontalAlign="Center" />
                                    </asp:TemplateField>
                                    <asp:BoundField DataField="OrderID" HeaderText="Order #" />
                                    <asp:BoundField DataField="WalkInName" HeaderText="Walk-in" Visible="false" />
                                    <asp:BoundField DataField="DeliveredAt" HeaderText="When" DataFormatString="{0:yyyy-MM-dd HH:mm}" />
                                    <asp:BoundField DataField="OutcomeDisplay" HeaderText="Outcome" ReadOnly="true" />
                                    <asp:TemplateField HeaderText="How">
                                        <ItemTemplate>
                                            <span><%# Eval("Reason") %></span>
                                            <asp:LinkButton ID="lbChangeHow" runat="server" CommandName="Edit" Text="Change"
                                                CssClass="pod-change-how" CausesValidation="false"
                                                ToolTip="Change how it was delivered if the driver picked the wrong type" />
                                        </ItemTemplate>
                                        <EditItemTemplate>
                                            <asp:DropDownList ID="ddlProofHow" runat="server" CssClass="pod-how-list" />
                                            <div class="pod-how-actions">
                                                <asp:LinkButton ID="lbSaveHow" runat="server" CommandName="Update" Text="Save" CausesValidation="false" />
                                                <asp:LinkButton ID="lbCancelHow" runat="server" CommandName="Cancel" Text="Cancel" CausesValidation="false" />
                                            </div>
                                        </EditItemTemplate>
                                    </asp:TemplateField>
                                    <asp:BoundField DataField="ReceivedByName" HeaderText="Received by" />
                                    <asp:TemplateField HeaderText="POD">
                                        <ItemTemplate>
                                            <span class="pod-actions">
                                                <asp:HyperLink ID="hlPodPdf" runat="server" Text="PDF" Target="_blank"
                                                    Visible='<%# (bool)Eval("HasSignature") %>'
                                                    NavigateUrl='<%# Eval("PodUrl") %>'
                                                    ToolTip="Open the proof of delivery (PDF)" />
                                                <asp:LinkButton ID="lbSendPod" runat="server" Text="Email"
                                                    Visible='<%# (bool)Eval("IsDelivered") %>'
                                                    CommandName="SendPod" CommandArgument='<%# Eval("ProofID") %>'
                                                    ToolTip='<%# (bool)Eval("HasSignature") ? "Email the proof of delivery PDF to the client (or the address above)" : "Email the delivery confirmation to the client (or the address above)" %>'
                                                    OnClientClick='<%# "return contactConfirmSendPod(" + ((bool)Eval("HasSignature")).ToString().ToLowerInvariant() + ");" %>' />
                                            </span>
                                            <span class="pod-sent"><%#: Eval("PodSentDisplay") %></span>
                                        </ItemTemplate>
                                    </asp:TemplateField>
                                    <asp:TemplateField HeaderText="Terms">
                                        <ItemTemplate>
                                            <span class='<%# (bool?)Eval("TermsAccepted") == false ? "pod-terms is-missing" : "pod-terms" %>'
                                                title="The person receiving it ticked our terms on the driver app (blank: app version without the box)"><%#: Eval("TermsDisplay") %></span>
                                        </ItemTemplate>
                                    </asp:TemplateField>
                                    <asp:TemplateField HeaderText="Signature">
                                        <ItemTemplate>
                                            <asp:Image ID="imgProofSignature" runat="server" CssClass="contact-proof-signature"
                                                EnableViewState="false"
                                                Visible='<%# (bool)Eval("HasSignature") %>'
                                                ImageUrl='<%# Eval("SignatureDataUrl") %>'
                                                AlternateText="Signature" ToolTip="Signature captured on the driver app" />
                                        </ItemTemplate>
                                    </asp:TemplateField>
                                    <asp:BoundField DataField="MissingItems" HeaderText="Not handed over" />
                                    <asp:BoundField DataField="DriverNote" HeaderText="Driver note" />
                                    <asp:BoundField DataField="Driver" HeaderText="Driver" />
                                    <asp:TemplateField HeaderText="Where">
                                        <ItemTemplate>
                                            <asp:HyperLink ID="hlProofMap" runat="server" Text="map" Target="_blank"
                                                Visible='<%# (bool)Eval("HasLocation") %>'
                                                NavigateUrl='<%# Eval("MapUrl") %>'
                                                ToolTip="Where the phone was when the proof was captured (opens OpenStreetMap)" />
                                        </ItemTemplate>
                                    </asp:TemplateField>
                                    <asp:TemplateField HeaderText="GPS point">
                                        <ItemTemplate>
                                            <span class='<%# Eval("GpsCheckCss") %>'
                                                title="The phone position at delivery compared with the client's GPS point now"><%#: Eval("GpsCheck") %></span>
                                        </ItemTemplate>
                                    </asp:TemplateField>
                                </Columns>
                            </asp:GridView>
                        </div>
                        </ContentTemplate>
                        </asp:UpdatePanel>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
                <%-- Only visible when the contact has recurring orders (enabled or disabled) --%>
                <ajaxToolkit:TabPanel runat="server" HeaderText="Recurring Orders" ID="tabpnlRecurring" Visible="false">
                    <HeaderTemplate>Recurring Orders</HeaderTemplate>
                    <ContentTemplate>
                        <div class="pad-4">
                            <asp:GridView ID="gvContactRecurring" runat="server" CssClass="TblWhite small"
                                AutoGenerateColumns="False" EmptyDataText="no enabled recurring orders">
                                <Columns>
                                    <asp:TemplateField ShowHeader="False">
                                        <ItemTemplate>
                                            <asp:HyperLink ID="hlEditRecurring" runat="server"
                                                ImageUrl="~/images/imgButtons/EditItem.gif"
                                                ToolTip="Edit this recurring order"
                                                NavigateUrl='<%# Eval("DetailsNavigateUrl") %>' />
                                        </ItemTemplate>
                                        <ItemStyle HorizontalAlign="Center" />
                                    </asp:TemplateField>
                                    <asp:BoundField DataField="EnabledDisplay" HeaderText="Status" />
                                    <asp:BoundField DataField="ItemsDisplay" HeaderText="Item" />
                                    <asp:BoundField DataField="RecurringPatternDisplay" HeaderText="Recurrence" />
                                    <asp:BoundField DataField="DateLastDone" HeaderText="Last Done" DataFormatString="{0:yyyy-MM-dd}" />
                                    <asp:BoundField DataField="NextDateRequired" HeaderText="Next Date" DataFormatString="{0:yyyy-MM-dd}" />
                                    <asp:BoundField DataField="RequireUntilDate" HeaderText="Until" DataFormatString="{0:yyyy-MM-dd}" />
                                    <asp:BoundField DataField="DeliveryByDisplay" HeaderText="Delivery By" />
                                </Columns>
                            </asp:GridView>
                        </div>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
                <%-- Visible when the contact has any repairs (open or done) --%>
                <ajaxToolkit:TabPanel runat="server" HeaderText="Alternative Addresses" ID="tabpnlDeliverTo" Visible="false">
                    <ContentTemplate>
                        <asp:UpdatePanel ID="upnlDeliverTo" runat="server" UpdateMode="Conditional" ChildrenAsTriggers="true">
                            <ContentTemplate>
                                <div class="pad-4 contact-deliver-to-tab">
                                    <asp:GridView ID="gvDeliverToAddresses" runat="server" CssClass="TblWhite small"
                                        AutoGenerateColumns="False" EmptyDataText="No alternative addresses yet."
                                        DataKeyNames="DeliverToAddressID"
                                        OnRowCommand="gvDeliverTo_RowCommand" OnRowDeleting="gvDeliverTo_RowDeleting">
                                        <Columns>
                                            <asp:TemplateField ShowHeader="False">
                                                <ItemTemplate>
                                                    <asp:ImageButton ID="btnEditDeliverTo" runat="server" CommandName="EditDeliverTo"
                                                        CommandArgument='<%# Eval("DeliverToAddressID") %>' CausesValidation="false"
                                                        ImageUrl="~/images/imgButtons/EditItem.gif" AlternateText="Edit" ToolTip="Edit this address" />
                                                    &nbsp;
                                                    <asp:ImageButton ID="btnDeleteDeliverTo" runat="server" CommandName="Delete" CausesValidation="false"
                                                        ImageUrl="~/images/imgButtons/DelItem.gif" AlternateText="Delete" ToolTip="Delete this address"
                                                        OnClientClick="return confirm('Delete this alternative address?');" />
                                                    <asp:ImageButton ID="btnPromoteDeliverTo" runat="server" CommandName="PromoteDeliverTo"
                                                        CommandArgument='<%# Eval("DeliverToAddressID") %>' CausesValidation="false"
                                                        CssClass="deliver-to-icon-btn"
                                                        ImageUrl="~/images/imgButtons/AddContact.png" AlternateText="Create contact"
                                                        ToolTip="Create a real contact from this ZZName address"
                                                        Visible='<%# ZzNamePromoteVisible(Container.DataItem) %>'
                                                        OnClientClick="return confirm('Create a contact from this alternative address?');" />
                                                </ItemTemplate>
                                            </asp:TemplateField>
                                            <asp:BoundField DataField="AddressKindDisplay" HeaderText="Type" />
                                            <asp:BoundField DataField="DeliverToPerson" HeaderText="Recipient (signs)" />
                                            <asp:BoundField DataField="Label" HeaderText="Label" />
                                            <asp:TemplateField HeaderText="Mobile">
                                                <ItemTemplate><%# DeliverToMobileGridHtml(Container.DataItem) %></ItemTemplate>
                                            </asp:TemplateField>
                                            <asp:BoundField DataField="DeliveryByDisplay" HeaderText="Delivered By" />
                                            <asp:TemplateField HeaderText="Address" ItemStyle-CssClass="deliver-to-col-address" HeaderStyle-CssClass="deliver-to-col-address">
                                                <ItemTemplate><%# DeliverToAddressGridHtml(Container.DataItem) %></ItemTemplate>
                                            </asp:TemplateField>
                                            <asp:BoundField DataField="AreaName" HeaderText="Area" />
                                            <asp:TemplateField HeaderText="GPS">
                                                <ItemTemplate><%# DeliverToGpsGridHtml(Container.DataItem) %></ItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="On">
                                                <ItemTemplate><%# (bool)Eval("Enabled") ? "Yes" : "No" %></ItemTemplate>
                                            </asp:TemplateField>
                                        </Columns>
                                    </asp:GridView>
                                    <div class="contact-deliver-to-bottom">
                                        <div class="contact-deliver-to-toolbar button-row">
                                            <asp:Button ID="btnDeliverToAdd" runat="server" Text="Add Address" CssClass="filter-panel-btn"
                                                OnClick="btnDeliverToAdd_Click" CausesValidation="false"
                                                ToolTip="Add an alternative delivery address for this contact" />
                                        </div>
                                        <asp:Panel ID="pnlDeliverToEditor" runat="server" Visible="false" CssClass="contact-deliver-to-form">
                                        <h3 class="section-heading section-heading-sm"><asp:Literal ID="litDeliverToFormTitle" runat="server" Text="New Address" /></h3>
                                        <table class="TblCoffee" cellpadding="0" cellspacing="0">
                                            <tr>
                                                <td>Type</td>
                                                <td colspan="3">
                                                    <asp:DropDownList ID="ddlDeliverToKind" runat="server" Width="16em"
                                                        ToolTip="Why this address is used (e.g. home, work, on their behalf, gift)" />
                                                </td>
                                            </tr>
                                            <tr>
                                                <td>Recipient</td>
                                                <td><asp:TextBox ID="tbxDeliverToPerson" runat="server" Width="20em"
                                                    ToolTip="Who receives the delivery and signs on the driver app" /></td>
                                                <td>Label</td>
                                                <td><asp:TextBox ID="tbxDeliverToLabel" runat="server" Width="12em"
                                                    ToolTip="Short name on orders and the delivery sheet (defaults to recipient if blank)" /></td>
                                            </tr>
                                            <tr>
                                                <td>Mobile</td>
                                                <td colspan="3"><asp:TextBox ID="tbxDeliverToCell" runat="server" Width="20em"
                                                    ToolTip="Mobile or contact number for this alternative address (driver app and calls)" /></td>
                                            </tr>
                                            <tr>
                                                <td>Delivered By</td>
                                                <td colspan="3">
                                                    <asp:DropDownList ID="ddlDeliverToDeliveryBy" runat="server" AppendDataBoundItems="true"
                                                        DataSourceID="odsPersons" DataTextField="Abbreviation" DataValueField="PersonID"
                                                        AutoPostBack="true" OnDataBound="ddlDeliverToDeliveryBy_DataBound"
                                                        OnSelectedIndexChanged="ddlDeliverToDeliveryBy_SelectedIndexChanged">
                                                        <asp:ListItem Value="0" Text="- please select -" />
                                                    </asp:DropDownList>
                                                </td>
                                            </tr>
                                            <tr>
                                                <td>Address</td>
                                                <td colspan="3">
                                                    <asp:TextBox ID="tbxDeliverToAddr1" runat="server" Width="28em" /><br />
                                                    <asp:TextBox ID="tbxDeliverToAddr2" runat="server" Width="28em" /><br />
                                                    <asp:TextBox ID="tbxDeliverToAddr3" runat="server" Width="28em" />
                                                </td>
                                            </tr>
                                            <tr>
                                                <td>Area</td>
                                                <td>
                                                    <asp:DropDownList ID="ddlDeliverToArea" runat="server" DataSourceID="odsAreas"
                                                        DataTextField="AreaName" DataValueField="AreaID" AppendDataBoundItems="true"
                                                        OnDataBound="ddlDeliverToArea_DataBound">
                                                        <asp:ListItem Value="0" Text="- please select -" />
                                                    </asp:DropDownList>
                                                </td>
                                                <td>Postal Code</td>
                                                <td><asp:TextBox ID="tbxDeliverToPostal" runat="server" Width="8em" /></td>
                                            </tr>
                                            <tr id="trDeliverToGps" runat="server" visible="false">
                                                <td><asp:Literal ID="litDeliverToGpsCaption" runat="server" Text="GPS" /></td>
                                                <td colspan="3">
                                                    <asp:Label ID="lblDeliverToGpsLocation" runat="server" CssClass="contact-gps-value" />
                                                    <asp:Button ID="btnDeliverToGpsCheck" runat="server" Text="Check" Visible="false"
                                                        CssClass="filter-panel-btn contact-postal-suggest" CausesValidation="false" UseSubmitBehavior="false"
                                                        ToolTip="Open the map: confirm the pin, drag it, type GPS co-ordinates or search for the address" />
                                                    <asp:Label ID="lblDeliverToGpsPending" runat="server" Visible="false" CssClass="muted small"
                                                        Text="Save the address first, then use Check for GPS." />
                                                </td>
                                            </tr>
                                            <tr>
                                                <td>&nbsp;</td>
                                                <td colspan="3">
                                                    <asp:CheckBox ID="chkDeliverToEnabled" runat="server" Text="Enabled" Checked="true" />
                                                </td>
                                            </tr>
                                        </table>
                                        <div class="contact-deliver-to-actions button-row">
                                            <asp:Button ID="btnDeliverToSave" runat="server" Text="Save Address" CssClass="filter-panel-btn"
                                                OnClick="btnDeliverToSave_Click" CausesValidation="false"
                                                OnClientClick="if(this.getAttribute('data-busy'))return false;this.setAttribute('data-busy','1');this.value='Saving';return true;" />
                                            <asp:Button ID="btnDeliverToCancel" runat="server" Text="Cancel" CssClass="filter-panel-btn"
                                                OnClick="btnDeliverToCancel_Click" CausesValidation="false" />
                                        </div>
                                        <asp:Label ID="lblDeliverToFormError" runat="server" CssClass="status-message status-error" Visible="false" />
                                        </asp:Panel>
                                    </div>
                                </div>
                            </ContentTemplate>
                        </asp:UpdatePanel>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
                <ajaxToolkit:TabPanel runat="server" HeaderText="Repairs" ID="tabpnlRepairs" Visible="false">
                    <HeaderTemplate>Repairs</HeaderTemplate>
                    <ContentTemplate>
                        <div class="pad-4">
                            <asp:GridView ID="gvContactRepairs" runat="server" CssClass="TblWhite small"
                                AutoGenerateColumns="False" EmptyDataText="no repairs"
                                AllowPaging="True" PageSize="10">
                                <Columns>
                                    <asp:TemplateField ShowHeader="False">
                                        <ItemTemplate>
                                            <asp:HyperLink ID="hlOpenRepair" runat="server"
                                                ImageUrl="~/images/imgButtons/EditItem.gif"
                                                ToolTip='<%# IsRepairEditable(Eval("RepairStatusID")) ? "Edit this repair" : "View this repair" %>'
                                                NavigateUrl='<%# Eval("RepairID", "~/Pages/RepairDetail.aspx?RepairID={0}") %>' />
                                        </ItemTemplate>
                                        <ItemStyle HorizontalAlign="Center" />
                                    </asp:TemplateField>
                                    <asp:BoundField DataField="JobCardNumber" HeaderText="Job Card" />
                                    <asp:BoundField DataField="DateLogged" HeaderText="Logged" DataFormatString="{0:yyyy-MM-dd}" />
                                    <asp:TemplateField HeaderText="Status">
                                        <ItemTemplate>
                                            <asp:Label ID="lblRepairStatus" runat="server"
                                                Text='<%# GetRepairStatusDesc(Eval("RepairStatusID")) %>' />
                                        </ItemTemplate>
                                    </asp:TemplateField>
                                    <asp:BoundField DataField="LastStatusChange" HeaderText="Last Change" DataFormatString="{0:yyyy-MM-dd}" />
                                    <asp:BoundField DataField="EquipSerialNumber" HeaderText="Machine S/N" />
                                    <asp:BoundField DataField="RepairFaultDesc" HeaderText="Fault" />
                                </Columns>
                                <PagerStyle CssClass="pager-row" />
                                <PagerTemplate>
                                    <asp:PlaceHolder ID="plhPager" runat="server" />
                                </PagerTemplate>
                            </asp:GridView>
                        </div>
                    </ContentTemplate>
                </ajaxToolkit:TabPanel>
            </ajaxToolkit:TabContainer>
        </ContentTemplate>
    </asp:UpdatePanel>
    </asp:Panel>

    <asp:ObjectDataSource ID="odsAreas" runat="server" TypeName="TrackerSQL.Repositories.AreasRepository" SelectMethod="GetAll">
        <SelectParameters><asp:Parameter DefaultValue="AreaName" Name="SortBy" Type="String" /></SelectParameters>
    </asp:ObjectDataSource>
    <asp:ObjectDataSource ID="odsItems" runat="server" TypeName="TrackerSQL.Repositories.ItemsRepository" SelectMethod="GetAll">
        <SelectParameters><asp:Parameter DefaultValue="ItemDesc" Name="SortBy" Type="String" /></SelectParameters>
    </asp:ObjectDataSource>
    <asp:ObjectDataSource ID="odsEquipTypes" runat="server" TypeName="TrackerSQL.Repositories.EquipTypesRepository" SelectMethod="GetAll">
        <SelectParameters><asp:Parameter DefaultValue="EquipTypeName" Name="SortBy" Type="String" /></SelectParameters>
    </asp:ObjectDataSource>
    <asp:ObjectDataSource ID="odsContactTypes" runat="server" TypeName="TrackerSQL.Repositories.ContactTypesRepository" SelectMethod="GetAll">
        <SelectParameters><asp:Parameter DefaultValue="ContactTypeDesc" Name="SortBy" Type="String" /></SelectParameters>
    </asp:ObjectDataSource>
    <asp:ObjectDataSource ID="odsPersons" runat="server" TypeName="TrackerSQL.Repositories.PersonsRepository" SelectMethod="GetAll">
        <SelectParameters><asp:Parameter DefaultValue="Abbreviation" Name="SortBy" Type="String" /></SelectParameters>
    </asp:ObjectDataSource>
    <asp:ObjectDataSource ID="odsItemPackagingTypes" runat="server" TypeName="TrackerSQL.Repositories.ItemPackagingsRepository" SelectMethod="GetAll">
        <SelectParameters><asp:Parameter DefaultValue="ItemPackagingDesc" Name="SortBy" Type="String" /></SelectParameters>
    </asp:ObjectDataSource>
    <asp:ObjectDataSource ID="odsItemPrepTypes" runat="server" TypeName="TrackerSQL.Repositories.ItemPrepTypesRepository" SelectMethod="GetAll">
        <SelectParameters><asp:Parameter DefaultValue="ItemPrepTypeDesc" Name="SortBy" Type="String" /></SelectParameters>
    </asp:ObjectDataSource>
    <asp:ObjectDataSource ID="odsInvoiceTypes" runat="server" TypeName="TrackerSQL.Repositories.InvoiceTypesRepository" SelectMethod="GetAll">
        <SelectParameters><asp:Parameter DefaultValue="InvoiceTypeDesc" Name="SortBy" Type="String" /></SelectParameters>
    </asp:ObjectDataSource>
    <asp:ObjectDataSource ID="odsPaymentTerms" runat="server" TypeName="TrackerSQL.Repositories.PaymentTermsRepository" SelectMethod="GetAll">
        <SelectParameters><asp:Parameter DefaultValue="PaymentTermDesc" Name="SortBy" Type="String" /></SelectParameters>
    </asp:ObjectDataSource>
    <asp:ObjectDataSource ID="odsPriceLevels" runat="server" TypeName="TrackerSQL.Repositories.PriceLevelsRepository" SelectMethod="GetAll">
        <SelectParameters><asp:Parameter DefaultValue="PriceLevelDesc" Name="SortBy" Type="String" /></SelectParameters>
    </asp:ObjectDataSource>

    <%-- Init in MainContent (not Head) so <%= ClientID %> does not block ScriptManager --%>
    <script type="text/javascript">
        window.contactConfirmSendPod = function (hasSignature) {
            return confirm(hasSignature
                ? 'Email the proof of delivery for this order?'
                : 'Email the delivery confirmation for this order?');
        };

        TrackerUnsaved.init({
            dirtyFieldId: '<%= hdnContactDirty.ClientID %>',
            rootId: '<%= pnlContactDetails.ClientID %>',
            leaveMessage: 'You have unsaved changes. Leave without saving?',
            aliases: {
                markDirty: 'contactDetailsMarkDirty',
                clearDirty: 'contactDetailsClearDirty',
                allowNavigate: 'contactDetailsAllowNavigate',
                confirmLeave: 'contactDetailsConfirmLeave',
                wireFields: 'contactDetailsWireFields'
            }
        });

        (function () {
            var changed = false;
            var dx = 0, dy = 0;
            function dialog() { return document.querySelector('#contactGpsOverlay .contact-gps-dialog'); }
            function place() { var d = dialog(); if (d) d.style.transform = 'translate(' + dx + 'px, ' + dy + 'px)'; }

            window.trackerOpenGps = function (contactId, deliverToAddressId) {
                changed = false;
                var overlay = document.getElementById('contactGpsOverlay');
                var frame = document.getElementById('contactGpsFrame');
                if (!overlay || !frame) return;
                dx = 0; dy = 0; place();
                var url = 'ContactLocation.aspx?ContactID=' + encodeURIComponent(contactId);
                function val(id) {
                    var el = document.getElementById(id);
                    return el ? (el.value || '') : '';
                }
                if (deliverToAddressId) {
                    url += '&DeliverToAddressID=' + encodeURIComponent(deliverToAddressId);
                    // Only when the editor is open — otherwise grid Check would send blank boxes and clear the lookup.
                    var editor = document.getElementById('<%= pnlDeliverToEditor.ClientID %>');
                    var editorOpen = false;
                    if (editor) {
                        var st = window.getComputedStyle ? getComputedStyle(editor) : editor.style;
                        editorOpen = st && st.display !== 'none' && st.visibility !== 'hidden';
                    }
                    if (editorOpen) {
                        url += '&Addr1=' + encodeURIComponent(val('<%= tbxDeliverToAddr1.ClientID %>'));
                        url += '&Addr2=' + encodeURIComponent(val('<%= tbxDeliverToAddr2.ClientID %>'));
                        url += '&Addr3=' + encodeURIComponent(val('<%= tbxDeliverToAddr3.ClientID %>'));
                        url += '&Postal=' + encodeURIComponent(val('<%= tbxDeliverToPostal.ClientID %>'));
                        url += '&AreaID=' + encodeURIComponent(val('<%= ddlDeliverToArea.ClientID %>'));
                    }
                } else {
                    // Main contact: use the address / postal / area boxes even when not saved yet.
                    url += '&Address=' + encodeURIComponent(val('<%= BillingAddressTextBox.ClientID %>'));
                    url += '&Postal=' + encodeURIComponent(val('<%= PostalCodeTextBox.ClientID %>'));
                    url += '&AreaID=' + encodeURIComponent(val('<%= ddlAreas.ClientID %>'));
                }
                frame.src = url;
                overlay.style.display = 'flex';
            };

            document.addEventListener('mousedown', function (e) {
                var bar = e.target.closest ? e.target.closest('#contactGpsDialogBar') : null;
                if (!bar || e.button !== 0 || e.target.closest('button')) return;
                e.preventDefault();
                var overlay = document.getElementById('contactGpsOverlay');
                var startX = e.clientX - dx, startY = e.clientY - dy;
                overlay.classList.add('is-dragging');
                function move(ev) {
                    var d = dialog(), r = d.getBoundingClientRect();
                    var nx = ev.clientX - startX, ny = ev.clientY - startY;
                    var minVisible = 80;
                    var baseLeft = r.left - dx, baseTop = r.top - dy;
                    nx = Math.min(Math.max(nx, minVisible - baseLeft - r.width), window.innerWidth - minVisible - baseLeft);
                    ny = Math.min(Math.max(ny, -baseTop), window.innerHeight - 40 - baseTop);
                    dx = nx; dy = ny; place();
                }
                function up() {
                    overlay.classList.remove('is-dragging');
                    document.removeEventListener('mousemove', move);
                    document.removeEventListener('mouseup', up);
                }
                document.addEventListener('mousemove', move);
                document.addEventListener('mouseup', up);
            });
            window.trackerGpsChanged = function () { changed = true; };
            window.trackerCloseGps = function (force) {
                var overlay = document.getElementById('contactGpsOverlay');
                var frame = document.getElementById('contactGpsFrame');
                if (!force) {
                    try {
                        var w = frame && frame.contentWindow;
                        if (w && w.gpsRequestClose && !w.gpsRequestClose()) return;
                    } catch (e) { }
                }
                if (overlay) overlay.style.display = 'none';
                if (frame) frame.src = 'about:blank';
                if (changed) {
                    var btn = document.getElementById('<%= btnGpsRefresh.ClientID %>');
                    if (btn) btn.click();
                }
            };
        })();
    </script>

    <div id="contactGpsOverlay" class="contact-gps-overlay" style="display:none;" role="dialog" aria-label="Customer GPS location">
        <div class="contact-gps-dialog">
            <div class="contact-gps-dialog-bar" id="contactGpsDialogBar" title="Drag to move this window">
                <span><strong>Customer GPS location</strong><span class="contact-location-muted">drag this bar to move the window</span></span>
                <button type="button" class="filter-panel-btn" onclick="trackerCloseGps();">Close</button>
            </div>
            <iframe id="contactGpsFrame" class="contact-gps-frame" src="about:blank" title="Customer GPS location"></iframe>
        </div>
    </div>
</asp:Content>
