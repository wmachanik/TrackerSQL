<%@ Page Title="System Preferences" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true"
    CodeBehind="SystemPreferences.aspx.cs" Inherits="TrackerSQL.Tools.SystemPreferences" %>

<asp:Content ID="cntSysPrefsHdr" ContentPlaceHolderID="HeadContent" runat="server">
    <script type="text/javascript">
        (function () {
            function byId(id) { return document.getElementById(id); }

            window.trackerToggleSecret = function (inputId, btn) {
                var input = byId(inputId);
                if (!input || !btn) return;
                var showText = btn.getAttribute('data-show') || 'Show';
                var hideText = btn.getAttribute('data-hide') || 'Hide';
                if (input.type === 'password') {
                    input.type = 'text';
                    btn.value = hideText;
                    btn.setAttribute('aria-pressed', 'true');
                } else {
                    input.type = 'password';
                    btn.value = showText;
                    btn.setAttribute('aria-pressed', 'false');
                }
            };

            window.trackerFillAdminFromStore = function (storeId, adminId, force) {
                var store = byId(storeId);
                var admin = byId(adminId);
                if (!store || !admin) return;
                var base = (store.value || '').trim().replace(/\/+$/, '');
                if (!base) return;
                var suggested = base + '/wp-admin';
                var current = (admin.value || '').trim();
                var autoFlag = admin.getAttribute('data-auto-admin') === '1';
                if (force || !current || autoFlag || current === admin.getAttribute('data-last-auto')) {
                    admin.value = suggested;
                    admin.setAttribute('data-auto-admin', '1');
                    admin.setAttribute('data-last-auto', suggested);
                }
            };

            window.trackerMarkAdminManual = function (adminId) {
                var admin = byId(adminId);
                if (!admin) return;
                admin.setAttribute('data-auto-admin', '0');
            };
        })();
    </script>
</asp:Content>

<asp:Content ID="cntSysPrefsBdy" ContentPlaceHolderID="MainContent" runat="server">
    <asp:ScriptManager ID="smSysPrefs" runat="server" EnablePartialRendering="true" />

    <asp:UpdateProgress ID="updtPrgSysPrefs" runat="server" AssociatedUpdatePanelID="upnlSysPrefs"
        DisplayAfter="0" DynamicLayout="true">
        <ProgressTemplate>
            <div class="status-message status-info page-tone-progress">
                <img src="../images/animi/QuaffeeProgress.gif" alt="please wait..." />
                &nbsp;Please wait...
            </div>
        </ProgressTemplate>
    </asp:UpdateProgress>

    <asp:ObjectDataSource ID="odsSysData" runat="server"
        TypeName="TrackerSQL.Tools.SystemPreferences"
        SelectMethod="GetSystemDataForBinding"
        UpdateMethod="UpdateSystemData"
        DataObjectTypeName="TrackerSQL.Models.SysData">
    </asp:ObjectDataSource>

    <asp:ObjectDataSource ID="odsItemServiceTypes" runat="server"
        TypeName="TrackerSQL.Repositories.ItemServiceTypesRepository"
        SelectMethod="GetAll">
    </asp:ObjectDataSource>

    <asp:UpdatePanel ID="upnlSysPrefs" runat="server" ChildrenAsTriggers="true" UpdateMode="Always">
        <ContentTemplate>
            <asp:Panel ID="pnlAccessDenied" runat="server" Visible="false" CssClass="simpleForm page-tone-panel page-tone-sysdata">
                <asp:Label ID="lblAccessDenied" runat="server" CssClass="status-message status-error" />
            </asp:Panel>

            <asp:Panel ID="pnlSysPrefs" runat="server" CssClass="simpleForm page-tone-panel page-tone-sysdata">
                <div class="page-tone-header tool-card-header">
                    <img class="tool-card-icon" src="../images/imgButtons/Toolbox.png" alt="" />
                    <div>
                        <h1 class="page-tone-title"><asp:Literal ID="litPageTitle" runat="server" /></h1>
                        <p class="page-tone-subtitle"><asp:Literal ID="litPageSubtitle" runat="server" /></p>
                    </div>
                </div>

                <div class="sys-prefs-tabs-wrap">
                    <span class="sys-prefs-tabs-label"><asp:Literal ID="litSectionsHeading" runat="server" /></span>
                    <nav class="sys-prefs-tabs" aria-label="Preferences sections">
                        <asp:LinkButton ID="btnNavGeneral" runat="server" CssClass="sys-prefs-tab" OnClick="btnNavGeneral_Click" CausesValidation="false" />
                        <asp:LinkButton ID="btnNavWoo" runat="server" CssClass="sys-prefs-tab" OnClick="btnNavWoo_Click" CausesValidation="false" />
                        <asp:LinkButton ID="btnNavGps" runat="server" CssClass="sys-prefs-tab" OnClick="btnNavGps_Click" CausesValidation="false" Text="GPS &amp; Drivers" />
                    </nav>
                </div>

                <div class="sys-prefs-content">
                        <asp:MultiView ID="mvSections" runat="server" ActiveViewIndex="0">
                            <asp:View ID="viewGeneral" runat="server">
                                <div class="responsive-layout-container">
                                    <asp:DetailsView ID="dvSystemData" runat="server"
                                        AutoGenerateRows="False"
                                        CssClass="TblFlex table-auto-width"
                                        DataSourceID="odsSysData"
                                        OnItemUpdated="dvSystemData_ItemUpdated"
                                        OnDataBound="dvSystemData_DataBound"
                                        OnModeChanging="dvSystemData_ModeChanging"
                                        DefaultMode="ReadOnly">
                                        <Fields>
                                            <asp:BoundField DataField="ID" HeaderText="ID" ReadOnly="true" />
                                            <asp:CheckBoxField DataField="DoRecurringOrders" HeaderText="Do Recurring Orders" />
                                            <asp:TemplateField HeaderText="Last Recurring Date" SortExpression="LastRecurringDate">
                                                <ItemTemplate>
                                                    <%# Eval("LastRecurringDate", "{0:d}") ?? "(not set)" %>
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:TextBox ID="txtLastRecurringDate" runat="server"
                                                        Text='<%# Bind("LastRecurringDate", "{0:MM/dd/yyyy}") %>' Width="120px" />
                                                    <asp:ImageButton ID="imgCalendarRecurringDate" runat="server" ImageUrl="~/images/imgButtons/CalendarBtn.png"
                                                        AlternateText="Select date" Style="vertical-align: middle;" />
                                                    <ajaxToolkit:CalendarExtender ID="calLastRecurringDate" runat="server"
                                                        TargetControlID="txtLastRecurringDate" PopupButtonID="imgCalendarRecurringDate"
                                                        Format="MM/dd/yyyy" CssClass="calendar-popup" />
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="Date Last Prep Date Calculated" SortExpression="DateLastPrepDateCalcd">
                                                <ItemTemplate>
                                                    <%# Eval("DateLastPrepDateCalcd", "{0:d}") ?? "(not set)" %>
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:TextBox ID="txtDateLastPrepDateCalcd" runat="server"
                                                        Text='<%# Bind("DateLastPrepDateCalcd", "{0:MM/dd/yyyy}") %>' Width="120px" />
                                                    <asp:ImageButton ID="imgCalendarPrepDate" runat="server" ImageUrl="~/images/imgButtons/CalendarBtn.png"
                                                        AlternateText="Select date" Style="vertical-align: middle;" />
                                                    <ajaxToolkit:CalendarExtender ID="calDateLastPrepDateCalcd" runat="server"
                                                        TargetControlID="txtDateLastPrepDateCalcd" PopupButtonID="imgCalendarPrepDate"
                                                        Format="MM/dd/yyyy" CssClass="calendar-popup" />
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="Min Reminder Date" SortExpression="MinReminderDate">
                                                <ItemTemplate>
                                                    <%# Eval("MinReminderDate", "{0:d}") ?? "(not set)" %>
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:TextBox ID="txtMinReminderDate" runat="server"
                                                        Text='<%# Bind("MinReminderDate", "{0:MM/dd/yyyy}") %>' Width="120px" />
                                                    <asp:ImageButton ID="imgMinReminderDate" runat="server" ImageUrl="~/images/imgButtons/CalendarBtn.png"
                                                        AlternateText="Select date" Style="vertical-align: middle;" />
                                                    <ajaxToolkit:CalendarExtender ID="calMinReminderDate" runat="server"
                                                        TargetControlID="txtMinReminderDate" PopupButtonID="imgMinReminderDate"
                                                        Format="MM/dd/yyyy" CssClass="calendar-popup" />
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:TemplateField HeaderText="Group Service Type (used for group items)" SortExpression="GroupReferenceItemID">
                                                <ItemTemplate>
                                                    <%# GetItemServiceTypeName((int?)Eval("GroupReferenceItemID")) %>
                                                </ItemTemplate>
                                                <EditItemTemplate>
                                                    <asp:DropDownList ID="ddlGroupReferenceItemID" runat="server"
                                                        DataSourceID="odsItemServiceTypes"
                                                        DataTextField="ItemServiceTypeName"
                                                        DataValueField="ItemServiceTypeID"
                                                        SelectedValue='<%# Bind("GroupReferenceItemID") %>'
                                                        AppendDataBoundItems="true">
                                                        <asp:ListItem Value="" Text="(none)" />
                                                    </asp:DropDownList>
                                                </EditItemTemplate>
                                            </asp:TemplateField>
                                            <asp:BoundField DataField="InternalContactIDs" HeaderText="Internal Contact IDs" NullDisplayText="(none)" />
                                            <asp:CommandField ShowEditButton="True" ButtonType="Image"
                                                EditImageUrl="~/images/imgButtons/EditItem.gif"
                                                UpdateImageUrl="~/images/imgButtons/UpdateItem.gif"
                                                CancelImageUrl="~/images/imgButtons/CancelItem.gif"
                                                ItemStyle-HorizontalAlign="Center"
                                                ItemStyle-CssClass="command-field-padding" />
                                        </Fields>
                                    </asp:DetailsView>

                                    <div class="sys-prefs-checkup-block complex-form-section">
                                        <h3>Prep day cutoff</h3>
                                        <p class="activity-hint">
                                            An order placed before this hour on a prep day still uses that prep day.
                                            From this hour on, or on a day that is not a prep day, the next prep day is used.
                                            Saved to <code>web.config</code> appSettings. Test with <code>TestNow.Value</code> (include the time, for example 2026-11-30 11:00).
                                        </p>
                                        <table class="detail-form-table sys-prefs-form-table">
                                            <tr>
                                                <td class="sys-prefs-label">Cutoff hour (0–23)</td>
                                                <td class="sys-prefs-field">
                                                    <asp:TextBox ID="txtPrepCutoffHour" runat="server" CssClass="sys-prefs-input" Width="80px" />
                                                    <span class="sys-prefs-field-hint">12 = midday. Before 12:00 stays on that prep day.</span>
                                                </td>
                                            </tr>
                                        </table>
                                        <div class="button-row">
                                            <asp:Button ID="btnSavePrepCutoff" runat="server" Text="Save prep cutoff" CssClass="filter-panel-btn"
                                                OnClick="btnSavePrepCutoff_Click" CausesValidation="false" />
                                        </div>
                                        <asp:Literal ID="litPrepCutoffStatus" runat="server" />
                                    </div>

                                    <div class="sys-prefs-checkup-block complex-form-section">
                                        <h3>Coffee checkup reminders</h3>
                                        <p class="activity-hint">
                                            When a reminder is sent, Tracker increments the contact&apos;s reminder count and sets last-reminder date.
                                            Optional: push <em>Next coffee</em> forward by a fixed number of days on every send, or use escalation
                                            (after reminder #N, add increasing delays). Saved to <code>web.config</code> appSettings.
                                        </p>
                                        <table class="detail-form-table sys-prefs-form-table">
                                            <tr>
                                                <td class="sys-prefs-label">Max reminders per contact</td>
                                                <td class="sys-prefs-field">
                                                    <asp:TextBox ID="txtCheckupMaxReminders" runat="server" CssClass="sys-prefs-input" Width="80px" />
                                                </td>
                                            </tr>
                                            <tr>
                                                <td class="sys-prefs-label">Days to push Next coffee after each reminder</td>
                                                <td class="sys-prefs-field">
                                                    <asp:TextBox ID="txtCheckupDaysPushEach" runat="server" CssClass="sys-prefs-input" Width="80px" />
                                                    <span class="sys-prefs-field-hint">0 = don&apos;t push every time; use escalation below instead (e.g. set 14 for +14 days each send).</span>
                                                </td>
                                            </tr>
                                            <tr>
                                                <td class="sys-prefs-label">Start escalation after reminder #</td>
                                                <td class="sys-prefs-field">
                                                    <asp:TextBox ID="txtCheckupForceDelayCount" runat="server" CssClass="sys-prefs-input" Width="80px" />
                                                    <span class="sys-prefs-field-hint">Only when days-push-each is 0 (default 4 → from 4th reminder onward).</span>
                                                </td>
                                            </tr>
                                            <tr>
                                                <td class="sys-prefs-label">Escalation step (days × step number)</td>
                                                <td class="sys-prefs-field">
                                                    <asp:TextBox ID="txtCheckupEscalationStepDays" runat="server" CssClass="sys-prefs-input" Width="80px" />
                                                    <span class="sys-prefs-field-hint">Default 10 → +10, +20, +30… days on Next prep date.</span>
                                                </td>
                                            </tr>
                                            <tr>
                                                <td class="sys-prefs-label">Default send-checkup window (days)</td>
                                                <td class="sys-prefs-field">
                                                    <asp:TextBox ID="txtCheckupWindowDays" runat="server" CssClass="sys-prefs-input" Width="80px" />
                                                </td>
                                            </tr>
                                        </table>
                                        <div class="button-row">
                                            <asp:Button ID="btnSaveCheckupSettings" runat="server" Text="Save checkup settings" CssClass="filter-panel-btn"
                                                OnClick="btnSaveCheckupSettings_Click" CausesValidation="false" />
                                        </div>
                                        <asp:Literal ID="litCheckupSettingsStatus" runat="server" />
                                    </div>
                                </div>
                            </asp:View>

                            <asp:View ID="viewWoo" runat="server">
                                <h2 class="sys-prefs-section-title"><asp:Literal ID="litWooSectionTitle" runat="server" /></h2>
                                <asp:Panel ID="pnlWooHome" runat="server">
                                    <p><asp:Literal ID="litWooStatus" runat="server" /></p>
                                    <p class="sys-prefs-phase-note"><asp:Literal ID="litPhase2Note" runat="server" /></p>
                                    <div class="button-row">
                                        <asp:Button ID="btnStartWizard" runat="server" CssClass="filter-panel-btn" OnClick="btnStartWizard_Click" CausesValidation="false" />
                                        <asp:HyperLink ID="hlWooMapping" runat="server" NavigateUrl="~/Tools/WooCommerceMapping.aspx"
                                            CssClass="filter-panel-btn sys-prefs-mapping-link" />
                                    </div>
                                    <asp:Panel ID="pnlWooSettings" runat="server" Visible="false" CssClass="sys-prefs-woo-settings">
                                        <table class="detail-form-table sys-prefs-form-table">
                                            <tr>
                                                <td class="sys-prefs-label"><asp:Literal ID="litLblStoreUrl" runat="server" /></td>
                                                <td class="sys-prefs-field"><asp:TextBox ID="txtStoreUrl" runat="server" CssClass="sys-prefs-input" /></td>
                                            </tr>
                                            <tr>
                                                <td class="sys-prefs-label"><asp:Literal ID="litLblAdminUrl" runat="server" /></td>
                                                <td class="sys-prefs-field"><asp:TextBox ID="txtAdminUrl" runat="server" CssClass="sys-prefs-input" /></td>
                                            </tr>
                                            <tr>
                                                <td class="sys-prefs-label"><asp:Literal ID="litLblKey" runat="server" /></td>
                                                <td class="sys-prefs-field">
                                                    <div class="sys-prefs-secret-row">
                                                        <asp:TextBox ID="txtConsumerKey" runat="server" CssClass="sys-prefs-input" TextMode="Password" autocomplete="off" />
                                                        <asp:Button ID="btnToggleKeyHome" runat="server" CssClass="filter-panel-btn sys-prefs-toggle-secret"
                                                            UseSubmitBehavior="false" CausesValidation="false" />
                                                    </div>
                                                </td>
                                            </tr>
                                            <tr>
                                                <td class="sys-prefs-label"><asp:Literal ID="litLblSecret" runat="server" /></td>
                                                <td class="sys-prefs-field">
                                                    <div class="sys-prefs-secret-row">
                                                        <asp:TextBox ID="txtConsumerSecret" runat="server" CssClass="sys-prefs-input" TextMode="Password" autocomplete="off" />
                                                        <asp:Button ID="btnToggleSecretHome" runat="server" CssClass="filter-panel-btn sys-prefs-toggle-secret"
                                                            UseSubmitBehavior="false" CausesValidation="false" />
                                                    </div>
                                                </td>
                                            </tr>
                                        </table>
                                        <p class="sys-prefs-saved-hint"><asp:Literal ID="litSavedKeyHint" runat="server" /></p>
                                        <div class="button-row">
                                            <asp:Button ID="btnSaveWooCreds" runat="server" CssClass="filter-panel-btn" OnClick="btnSaveWooCreds_Click" />
                                            <asp:Button ID="btnTestWoo" runat="server" CssClass="filter-panel-btn" OnClick="btnTestWoo_Click" CausesValidation="false" />
                                        </div>
                                        <asp:Panel ID="pnlEnableNext" runat="server" Visible="false" CssClass="sys-prefs-enable-next">
                                            <p class="sys-prefs-enable-hint"><asp:Literal ID="litEnableNextHint" runat="server" /></p>
                                            <p>
                                                <asp:CheckBox ID="chkOpenMappingAfterEnable" runat="server" Checked="true" />
                                                <asp:Literal ID="litOpenMappingAfterEnable" runat="server" />
                                            </p>
                                            <asp:Button ID="btnEnableWoo" runat="server" CssClass="filter-panel-btn sys-prefs-enable-btn"
                                                OnClick="btnEnableWoo_Click" CausesValidation="false" />
                                        </asp:Panel>
                                        <asp:Panel ID="pnlDisableNext" runat="server" Visible="false" CssClass="sys-prefs-disable-next">
                                            <p class="sys-prefs-disable-hint"><asp:Literal ID="litDisableHint" runat="server" /></p>
                                            <div class="button-row">
                                                <asp:Button ID="btnDisableWoo" runat="server" CssClass="filter-panel-btn"
                                                    OnClick="btnDisableWoo_Click" CausesValidation="false" />
                                                <asp:Button ID="btnRerunWizard" runat="server" CssClass="filter-panel-btn sys-prefs-secondary-btn"
                                                    OnClick="btnStartWizard_Click" CausesValidation="false" />
                                            </div>
                                        </asp:Panel>
                                    </asp:Panel>
                                </asp:Panel>

                                <asp:Panel ID="pnlWizard" runat="server" Visible="false" CssClass="sys-prefs-wizard">
                                    <div class="sys-prefs-progress" aria-label="Setup progress">
                                        <div class="sys-prefs-progress-label"><asp:Literal ID="litProgressLabel" runat="server" /></div>
                                        <ol class="sys-prefs-progress-steps">
                                            <li runat="server" id="liProg1" class="sys-prefs-progress-step"><asp:Literal ID="litProg1" runat="server" /></li>
                                            <li runat="server" id="liProg2" class="sys-prefs-progress-step"><asp:Literal ID="litProg2" runat="server" /></li>
                                            <li runat="server" id="liProg3" class="sys-prefs-progress-step"><asp:Literal ID="litProg3" runat="server" /></li>
                                            <li runat="server" id="liProg4" class="sys-prefs-progress-step"><asp:Literal ID="litProg4" runat="server" /></li>
                                            <li runat="server" id="liProg5" class="sys-prefs-progress-step"><asp:Literal ID="litProg5" runat="server" /></li>
                                            <li runat="server" id="liProg6" class="sys-prefs-progress-step"><asp:Literal ID="litProg6" runat="server" /></li>
                                        </ol>
                                    </div>
                                    <asp:MultiView ID="mvWizard" runat="server" ActiveViewIndex="0">
                                        <asp:View ID="wizPrep" runat="server">
                                            <h3><asp:Literal ID="litWizPrepTitle" runat="server" /></h3>
                                            <div class="sys-prefs-help"><asp:Literal ID="litWizPrepBody" runat="server" Mode="PassThrough" /></div>
                                        </asp:View>
                                        <asp:View ID="wizSchema" runat="server">
                                            <h3><asp:Literal ID="litWizSchemaTitle" runat="server" /></h3>
                                            <p><asp:Literal ID="litWizSchemaBody" runat="server" Mode="PassThrough" /></p>
                                            <asp:Button ID="btnEnsureSchema" runat="server" CssClass="filter-panel-btn" OnClick="btnEnsureSchema_Click" CausesValidation="false" />
                                        </asp:View>
                                        <asp:View ID="wizCreds" runat="server">
                                            <h3><asp:Literal ID="litWizCredsTitle" runat="server" /></h3>
                                            <table class="detail-form-table sys-prefs-form-table">
                                                <tr>
                                                    <td class="sys-prefs-label"><asp:Literal ID="litWizLblStore" runat="server" /></td>
                                                    <td class="sys-prefs-field"><asp:TextBox ID="txtWizStoreUrl" runat="server" CssClass="sys-prefs-input" /></td>
                                                </tr>
                                                <tr>
                                                    <td class="sys-prefs-label"><asp:Literal ID="litWizLblAdmin" runat="server" /></td>
                                                    <td class="sys-prefs-field"><asp:TextBox ID="txtWizAdminUrl" runat="server" CssClass="sys-prefs-input" /></td>
                                                </tr>
                                                <tr>
                                                    <td class="sys-prefs-label"><asp:Literal ID="litWizLblKey" runat="server" /></td>
                                                    <td class="sys-prefs-field">
                                                        <div class="sys-prefs-secret-row">
                                                            <asp:TextBox ID="txtWizKey" runat="server" CssClass="sys-prefs-input" TextMode="Password" autocomplete="off" />
                                                            <asp:Button ID="btnToggleKeyWiz" runat="server" CssClass="filter-panel-btn sys-prefs-toggle-secret"
                                                                UseSubmitBehavior="false" CausesValidation="false" />
                                                        </div>
                                                    </td>
                                                </tr>
                                                <tr>
                                                    <td class="sys-prefs-label"><asp:Literal ID="litWizLblSecret" runat="server" /></td>
                                                    <td class="sys-prefs-field">
                                                        <div class="sys-prefs-secret-row">
                                                            <asp:TextBox ID="txtWizSecret" runat="server" CssClass="sys-prefs-input" TextMode="Password" autocomplete="off" />
                                                            <asp:Button ID="btnToggleSecretWiz" runat="server" CssClass="filter-panel-btn sys-prefs-toggle-secret"
                                                                UseSubmitBehavior="false" CausesValidation="false" />
                                                        </div>
                                                    </td>
                                                </tr>
                                            </table>
                                            <asp:Button ID="btnWizSaveCreds" runat="server" CssClass="filter-panel-btn" OnClick="btnWizSaveCreds_Click" />
                                        </asp:View>
                                        <asp:View ID="wizTest" runat="server">
                                            <h3><asp:Literal ID="litWizTestTitle" runat="server" /></h3>
                                            <p><asp:Literal ID="litWizTestBody" runat="server" /></p>
                                            <asp:Button ID="btnWizTest" runat="server" CssClass="filter-panel-btn" OnClick="btnWizTest_Click" CausesValidation="false" />
                                        </asp:View>
                                        <asp:View ID="wizOptions" runat="server">
                                            <h3><asp:Literal ID="litWizOptionsTitle" runat="server" /></h3>
                                            <table class="detail-form-table">
                                                <tr>
                                                    <td><asp:Literal ID="litWizLblCat" runat="server" /></td>
                                                    <td>
                                                        <asp:DropDownList ID="ddlCategoryMode" runat="server">
                                                            <asp:ListItem Value="All" Text="All" />
                                                        </asp:DropDownList>
                                                    </td>
                                                </tr>
                                                <tr>
                                                    <td><asp:Literal ID="litWizLblDispatch" runat="server" /></td>
                                                    <td>
                                                        <asp:Label ID="lblWizDispatchHint" runat="server" CssClass="woo-map-section-note"
                                                            Text="Set on Lookups → People → Dispatch (Prgo / Cour seeded). Legacy ID list kept for migration only:" />
                                                        <asp:TextBox ID="txtDispatchIds" runat="server" Text="5,7" Width="200px"
                                                            ToolTip="Legacy: migrates into People.IsDispatched on first ensure" />
                                                    </td>
                                                </tr>
                                                <tr>
                                                    <td colspan="2">
                                                        <asp:CheckBox ID="chkTrackingRequired" runat="server" Checked="true" />
                                                        <asp:Literal ID="litWizLblTracking" runat="server" />
                                                    </td>
                                                </tr>
                                            </table>
                                            <asp:Button ID="btnWizSaveOptions" runat="server" CssClass="filter-panel-btn" OnClick="btnWizSaveOptions_Click" />
                                        </asp:View>
                                        <asp:View ID="wizFinish" runat="server">
                                            <h3><asp:Literal ID="litWizFinishTitle" runat="server" /></h3>
                                            <p><asp:Literal ID="litWizFinishBody" runat="server" /></p>
                                            <p>
                                                <asp:CheckBox ID="chkOpenMappingAfterFinish" runat="server" Checked="true" />
                                                <asp:Literal ID="litOpenMappingAfterFinish" runat="server" />
                                            </p>
                                            <asp:Button ID="btnWizFinish" runat="server" CssClass="filter-panel-btn" OnClick="btnWizFinish_Click" CausesValidation="false" />
                                        </asp:View>
                                    </asp:MultiView>
                                    <div class="button-row" style="margin-top: 12px;">
                                        <asp:Button ID="btnWizBack" runat="server" CssClass="filter-panel-btn" OnClick="btnWizBack_Click" CausesValidation="false" />
                                        <asp:Button ID="btnWizNext" runat="server" CssClass="filter-panel-btn" OnClick="btnWizNext_Click" CausesValidation="false" />
                                        <asp:Button ID="btnWizCancel" runat="server" CssClass="filter-panel-btn" OnClick="btnWizCancel_Click" CausesValidation="false" />
                                    </div>
                                </asp:Panel>
                            </asp:View>

                            <asp:View ID="viewGps" runat="server">
                                <h2 class="sys-prefs-section-title">GPS &amp; Drivers</h2>
                                <p class="sys-prefs-phase-note">
                                    Customer GPS points are looked up once from the contact's address and kept until the address changes,
                                    only for contacts our own drivers deliver to ("Delivery By" person set to <em>Does deliveries</em> on
                                    Lookups &rarr; People). Contacts that collect or go by courier (e.g. Pargo) are never looked up.
                                    Each driver's stops on the delivery sheet and in the app are put in route order by geohash.
                                    When a driver delivers with the app, the phone's position replaces the looked-up point; a second
                                    delivery at the same spot marks it checked. Hand-placed pins are never moved.
                                </p>
                                <asp:Label ID="lblGpsMessage" runat="server" CssClass="status-message" Visible="false" />

                                <h3 class="gps-settings-heading">Address lookups</h3>
                                <table class="detail-form-table sys-prefs-form-table">
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Which service turns an address into a GPS point. Azure Maps finds South African street addresses far better; its points are kept 6 months (Microsoft's terms) and then looked up again.">Lookup service</span></td>
                                        <td class="sys-prefs-field">
                                            <asp:DropDownList ID="ddlGpsProvider" runat="server" CssClass="sys-prefs-input">
                                                <asp:ListItem Value="HeiGIT" Text="HeiGIT openrouteservice (OpenStreetMap, free)" />
                                                <asp:ListItem Value="AzureMaps" Text="Azure Maps (Microsoft, pay per use)" />
                                            </asp:DropDownList>
                                            <asp:Label ID="lblGpsProviderHint" runat="server" CssClass="sys-prefs-saved-hint" />
                                        </td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Your Azure Maps account's primary key (Azure portal → your Maps account → Authentication). Stored in the database, never shown again. Leave blank to keep the saved key.">Azure Maps key</span></td>
                                        <td class="sys-prefs-field">
                                            <div class="sys-prefs-secret-row">
                                                <asp:TextBox ID="txtGpsAzureKey" runat="server" CssClass="sys-prefs-input" TextMode="Password" autocomplete="off" />
                                                <asp:Button ID="btnToggleGpsAzureKey" runat="server" CssClass="filter-panel-btn sys-prefs-toggle-secret"
                                                    UseSubmitBehavior="false" CausesValidation="false" />
                                            </div>
                                            <asp:Label ID="lblGpsAzureKeyState" runat="server" CssClass="sys-prefs-saved-hint" />
                                            <asp:CheckBox ID="chkGpsClearAzureKey" runat="server" Text="Remove the saved key" />
                                        </td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Your key from account.heigit.org. Stored in the database, never shown again. Leave blank to keep the saved key.">HeiGIT key</span></td>
                                        <td class="sys-prefs-field">
                                            <div class="sys-prefs-secret-row">
                                                <asp:TextBox ID="txtGpsApiKey" runat="server" CssClass="sys-prefs-input" TextMode="Password" autocomplete="off" />
                                                <asp:Button ID="btnToggleGpsKey" runat="server" CssClass="filter-panel-btn sys-prefs-toggle-secret"
                                                    UseSubmitBehavior="false" CausesValidation="false" />
                                            </div>
                                            <asp:Label ID="lblGpsKeyState" runat="server" CssClass="sys-prefs-saved-hint" />
                                            <asp:CheckBox ID="chkGpsClearKey" runat="server" Text="Remove the saved key" />
                                        </td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Leave as https://api.heigit.org unless HeiGIT changes it (not used by Azure Maps).">HeiGIT address</span></td>
                                        <td class="sys-prefs-field"><asp:TextBox ID="txtGpsBaseUrl" runat="server" CssClass="sys-prefs-input" /></td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Stop looking up addresses after this many a day (each service is counted separately). HeiGIT's free plan allows 3000; Azure Maps gives 5000 free a month, then charges per 1000.">Lookups per day (max)</span></td>
                                        <td class="sys-prefs-field">
                                            <asp:TextBox ID="txtGpsDailyLimit" runat="server" CssClass="gps-num-input" TextMode="Number" />
                                            <asp:Label ID="lblGpsUsedToday" runat="server" CssClass="sys-prefs-saved-hint" />
                                        </td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="HeiGIT's Standard plan allows 100 a minute; Azure Maps allows far more.">Lookups per minute (max)</span></td>
                                        <td class="sys-prefs-field"><asp:TextBox ID="txtGpsPerMinute" runat="server" CssClass="gps-num-input" TextMode="Number" /></td>
                                    </tr>
                                </table>

                                <h3 class="gps-settings-heading">Map and depot</h3>
                                <table class="detail-form-table sys-prefs-form-table">
                                    <tr>
                                        <td class="sys-prefs-label"><span title="The map shown in the GPS popup. Azure Maps has a Road / Satellite switch and uses the Azure Maps key above (the key stays on the server). Without a saved Azure key the OpenStreetMap tiles below are used.">Map</span></td>
                                        <td class="sys-prefs-field">
                                            <asp:DropDownList ID="ddlGpsMapProvider" runat="server" CssClass="sys-prefs-input">
                                                <asp:ListItem Value="OSM" Text="OpenStreetMap (free, the tiles address below)" />
                                                <asp:ListItem Value="AzureMaps" Text="Azure Maps road + satellite (uses the Azure Maps key)" />
                                            </asp:DropDownList>
                                            <asp:Label ID="lblGpsMapHint" runat="server" CssClass="sys-prefs-saved-hint" />
                                        </td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="OpenStreetMap map picture tiles (used when Map is OpenStreetMap). No registration needed (fair use; no bulk downloads).">Map tiles</span></td>
                                        <td class="sys-prefs-field"><asp:TextBox ID="txtGpsTileUrl" runat="server" CssClass="sys-prefs-input" /></td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Where every route starts. The point only changes with Set on map, typed co-ordinates or Look up depot; editing the address alone keeps it.">Depot address</span></td>
                                        <td class="sys-prefs-field">
                                            <asp:TextBox ID="txtGpsDepotAddress" runat="server" CssClass="sys-prefs-input" />
                                            <div class="button-row">
                                                <button type="button" class="filter-panel-btn" onclick="trackerOpenDepot();"
                                                    title="Opens a map: drag the pin to the depot (or type co-ordinates / search), then Save depot point">Set on map</button>
                                                <asp:Button ID="btnGpsLookupDepot" runat="server" CssClass="filter-panel-btn sys-prefs-secondary-btn" Text="Look up depot"
                                                    OnClick="btnGpsLookupDepot_Click" CausesValidation="false"
                                                    ToolTip="Saves the settings, then finds the depot's GPS point from the address (uses one lookup)" />
                                                <asp:Label ID="lblGpsDepotPoint" runat="server" CssClass="sys-prefs-saved-hint" />
                                            </div>
                                            <span class="sys-prefs-saved-hint">Best: <em>Set on map</em> and drag the pin to the depot. Or type GPS co-ordinates
                                                (e.g. -34.03530, 18.41530) here and press Save, or type the address and press <em>Look up depot</em>.</span>
                                        </td>
                                    </tr>
                                </table>

                                <h3 class="gps-settings-heading">Driver tracking (Android driver app)</h3>
                                <table class="detail-form-table sys-prefs-form-table">
                                    <tr>
                                        <td class="sys-prefs-label">Tracking</td>
                                        <td class="sys-prefs-field"><asp:CheckBox ID="chkGpsTrackingEnabled" runat="server" Text="Drivers' phones send their position" /></td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="How often the app sends its position while on route.">Every (minutes)</span></td>
                                        <td class="sys-prefs-field"><asp:TextBox ID="txtGpsPingInterval" runat="server" CssClass="gps-num-input" TextMode="Number" /></td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="POPIA: only track during work time.">When</span></td>
                                        <td class="sys-prefs-field">
                                            <asp:CheckBox ID="chkGpsWeekdaysOnly" runat="server" Text="Weekdays only" />
                                            &nbsp; from <asp:TextBox ID="txtGpsWorkStart" runat="server" CssClass="gps-time-input" TextMode="Time" />
                                            to <asp:TextBox ID="txtGpsWorkEnd" runat="server" CssClass="gps-time-input" TextMode="Time" />
                                        </td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Old positions are deleted after this many days.">Keep positions (days)</span></td>
                                        <td class="sys-prefs-field"><asp:TextBox ID="txtGpsRetention" runat="server" CssClass="gps-num-input" TextMode="Number" /></td>
                                    </tr>
                                </table>

                                <h3 class="gps-settings-heading">Route Order</h3>
                                <table class="detail-form-table sys-prefs-form-table">
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Puts each driver's stops in the quickest order by real road driving times (HeiGIT, uses the HeiGIT key above, also when Azure Maps does the address lookups). Each pair of points is fetched once and kept 180 days. Off, or when HeiGIT can't be reached: straight lines. The driver's own order and the order they usually deliver in still come first.">Road driving times</span></td>
                                        <td class="sys-prefs-field">
                                            <asp:CheckBox ID="chkGpsRoadTimes" runat="server" Text="Order stops by road driving times (HeiGIT)" />
                                            <asp:Label ID="lblGpsRoadTimes" runat="server" CssClass="sys-prefs-saved-hint" />
                                        </td>
                                    </tr>
                                </table>

                                <h3 class="gps-settings-heading">Arrival times</h3>
                                <table class="detail-form-table sys-prefs-form-table">
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Average driving speed between stops, used for the estimated arrival time.">Average speed (km/h)</span></td>
                                        <td class="sys-prefs-field"><asp:TextBox ID="txtGpsSpeed" runat="server" CssClass="gps-num-input" TextMode="Number" /></td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Time spent at each stop.">Minutes per stop</span></td>
                                        <td class="sys-prefs-field"><asp:TextBox ID="txtGpsServiceMinutes" runat="server" CssClass="gps-num-input" TextMode="Number" /></td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Expected times on the driver app and Driver tracking start from this clock until the driver leaves the depot (300 m) or makes a delivery. The delivery log records when they actually start.">Default start time</span></td>
                                        <td class="sys-prefs-field"><asp:TextBox ID="txtGpsDefaultStart" runat="server" CssClass="gps-time-input" TextMode="Time" /></td>
                                    </tr>
                                    <tr>
                                        <td class="sys-prefs-label"><span title="Driver marker is green when the last position is newer than this, orange up to the next value, red after that.">Position colours (minutes)</span></td>
                                        <td class="sys-prefs-field">
                                            green under <asp:TextBox ID="txtGpsFresh" runat="server" CssClass="gps-num-input" TextMode="Number" />
                                            , orange under <asp:TextBox ID="txtGpsStale" runat="server" CssClass="gps-num-input" TextMode="Number" />
                                            , then red
                                        </td>
                                    </tr>
                                </table>

                                <div class="button-row">
                                    <asp:Button ID="btnGpsSave" runat="server" CssClass="filter-panel-btn" Text="Save GPS settings" OnClick="btnGpsSave_Click" />
                                    <asp:HyperLink ID="hlGpsLocations" runat="server" NavigateUrl="~/Tools/CustomerLocations.aspx"
                                        CssClass="filter-panel-btn sys-prefs-secondary-btn" Text="Customer locations…" />
                                </div>
                                <asp:Label ID="lblGpsUpdated" runat="server" CssClass="sys-prefs-saved-hint" />
                            </asp:View>
                        </asp:MultiView>
                </div>

                <div class="page-tone-footer">
                    <asp:Label ID="lblMessage" runat="server" CssClass="status-message" Visible="false"></asp:Label>
                </div>
            </asp:Panel>
        </ContentTemplate>
    </asp:UpdatePanel>

    <script type="text/javascript">
        (function () {
            var dx = 0, dy = 0;
            function dialog() { return document.querySelector('#depotGpsOverlay .contact-gps-dialog'); }
            function place() { var d = dialog(); if (d) d.style.transform = 'translate(' + dx + 'px, ' + dy + 'px)'; }

            window.trackerOpenDepot = function () {
                var overlay = document.getElementById('depotGpsOverlay');
                var frame = document.getElementById('depotGpsFrame');
                if (!overlay || !frame) return;
                dx = 0; dy = 0; place();
                frame.src = '<%= ResolveUrl("~/Tools/DepotLocation.aspx") %>';
                overlay.style.display = 'flex';
            };

            document.addEventListener('mousedown', function (e) {
                var bar = e.target.closest ? e.target.closest('#depotGpsDialogBar') : null;
                if (!bar || e.button !== 0 || e.target.closest('button')) return;
                e.preventDefault();
                var overlay = document.getElementById('depotGpsOverlay');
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

            window.trackerDepotSaved = function (text) {
                var label = document.getElementById('<%= lblGpsDepotPoint.ClientID %>');
                if (label) label.textContent = text;
            };
            window.trackerCloseDepot = function (force) {
                var overlay = document.getElementById('depotGpsOverlay');
                var frame = document.getElementById('depotGpsFrame');
                if (!force) {
                    try {
                        var w = frame && frame.contentWindow;
                        if (w && w.depotRequestClose && !w.depotRequestClose()) return;
                    } catch (e) { }
                }
                if (overlay) overlay.style.display = 'none';
                if (frame) frame.src = 'about:blank';
            };
        })();
    </script>

    <div id="depotGpsOverlay" class="contact-gps-overlay" style="display:none;" role="dialog" aria-label="Depot location">
        <div class="contact-gps-dialog">
            <div class="contact-gps-dialog-bar" id="depotGpsDialogBar" title="Drag to move this window">
                <span><strong>Depot location</strong><span class="contact-location-muted">drag this bar to move the window</span></span>
                <button type="button" class="filter-panel-btn" onclick="trackerCloseDepot();">Close</button>
            </div>
            <iframe id="depotGpsFrame" class="contact-gps-frame" src="about:blank" title="Depot location"></iframe>
        </div>
    </div>
</asp:Content>
