<%@ Page Title="Order Done" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true"
    CodeBehind="OrderDone.aspx.cs" Inherits="TrackerSQL.Pages.OrderDone" %>

<asp:Content ID="cntOrderDoneHdr" ContentPlaceHolderID="HeadContent" runat="server">
    <%-- Keep HeadContent free of <%= %> — ScriptManager cannot modify <head> when it contains code blocks. --%>
</asp:Content>

<asp:Content ID="cntOrderDoneBdy" ContentPlaceHolderID="MainContent" runat="server">
    <asp:ScriptManager ID="smOrderDone" runat="server" EnablePartialRendering="true" />

    <%-- No AssociatedUpdatePanelID — show for all async postbacks (Done, email option). --%>
    <asp:UpdateProgress ID="updtprgOrderDone" runat="server" DisplayAfter="0" DynamicLayout="true">
        <ProgressTemplate>
            <div class="status-message status-info page-tone-progress page-tone-send-progress">
                <img src="../images/animi/QuaffeeProgress.gif" alt="please wait..." />
                &nbsp;Please wait...
            </div>
        </ProgressTemplate>
    </asp:UpdateProgress>

    <asp:UpdatePanel ID="updtpnlOrderDone" runat="server" UpdateMode="Conditional" ChildrenAsTriggers="true">
        <Triggers>
            <asp:AsyncPostBackTrigger ControlID="btnDone" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="rbtnSendConfirm" EventName="SelectedIndexChanged" />
            <asp:AsyncPostBackTrigger ControlID="btnQuaffeeLoversInvite" EventName="Click" />
            <asp:AsyncPostBackTrigger ControlID="btnQuaffeeLoversLater" EventName="Click" />
            <asp:PostBackTrigger ControlID="btnCancel" />
            <asp:PostBackTrigger ControlID="btnReturnToDeliveres" />
        </Triggers>
        <ContentTemplate>
            <asp:Panel ID="pnlOrderShell" runat="server" CssClass="simpleForm page-tone-panel page-tone-orders">
                <div class="page-tone-header tool-card-header">
                    <img class="tool-card-icon" src="../images/imgButtons/icons8-order-completed-16.png" alt="Order Done" />
                    <div>
                        <h1 class="page-tone-title">Order Done</h1>
                        <p class="page-tone-subtitle">Confirm delivery and update contact usage</p>
                    </div>
                </div>

                <asp:Panel ID="pnlOrderDetails" runat="server">
                    <asp:FormView ID="fvOrderDone" runat="server" DataSourceID="odsOrderDoneHeader"
                        CssClass="detail-form-table" Width="100%">
                        <ItemTemplate>
                            <table class="TblCoffee detail-form-table detail-form-table-full">
                                <tr>
                                    <td>Company</td>
                                    <td>
                                        <asp:Label ID="CompanyNameLabel" runat="server" Text='<%# Eval("CompanyName") %>' />
                                        <asp:Label ID="CustomerIDLabel" runat="server" Text='<%# Eval("CustomerID") %>' Visible="false" />
                                    </td>
                                    <td>Delivery date</td>
                                    <td>
                                        <asp:TextBox ID="ByDateTextBox" runat="server"
                                            Text='<%# Eval("RequiredByDate", "{0:yyyy-MM-dd}") %>' Width="10em" />
                                    </td>
                                </tr>
                            </table>
                        </ItemTemplate>
                    </asp:FormView>

                    <div class="results-container mt-12">
                        <asp:GridView ID="gvOrderDoeLines" runat="server" AllowSorting="True" AutoGenerateColumns="False"
                            DataKeyNames="TOLineID" CssClass="results-table" DataSourceID="odsOrderDoneLines"
                            EmptyDataText="No lines on this delivery.">
                            <Columns>
                                <asp:BoundField DataField="TOLineID" HeaderText="ID" Visible="false" InsertVisible="False"
                                    ReadOnly="True" SortExpression="TOLineID" />
                                <asp:TemplateField HeaderText="Item" SortExpression="ItemID">
                                    <EditItemTemplate>
                                        <asp:DropDownList ID="ddlItemDesc" runat="server" DataSourceID="odsItemTypes"
                                            DataTextField="ItemDesc" DataValueField="ItemTypeID"
                                            AppendDataBoundItems="True" SelectedValue='<%# Bind("ItemID") %>'>
                                            <asp:ListItem Value="0">n/a</asp:ListItem>
                                        </asp:DropDownList>
                                    </EditItemTemplate>
                                    <ItemTemplate>
                                        <asp:DropDownList ID="ddlItemDesc" runat="server" DataSourceID="odsItemTypes"
                                            DataTextField="ItemDesc" DataValueField="ItemTypeID" Enabled="false"
                                            AppendDataBoundItems="True"
                                            SelectedValue='<%# Eval("ItemID") == null ? "0" : Eval("ItemID").ToString() %>'>
                                            <asp:ListItem Value="0">n/a</asp:ListItem>
                                        </asp:DropDownList>
                                    </ItemTemplate>
                                </asp:TemplateField>
                                <asp:BoundField DataField="Qty" HeaderText="Qty" SortExpression="Qty">
                                    <ItemStyle HorizontalAlign="Right" Width="4em" />
                                </asp:BoundField>
                                <asp:TemplateField HeaderText="Packaging" SortExpression="PackagingID">
                                    <EditItemTemplate>
                                        <asp:DropDownList ID="ddlPackaging" runat="server" AppendDataBoundItems="true"
                                            DataSourceID="odsPackagingTypes" DataTextField="Description"
                                            DataValueField="PackagingID" SelectedValue='<%# Bind("PackagingID") %>'>
                                            <asp:ListItem Value="0">n/a</asp:ListItem>
                                        </asp:DropDownList>
                                    </EditItemTemplate>
                                    <ItemTemplate>
                                        <asp:DropDownList ID="ddlPackaging" runat="server" AppendDataBoundItems="true"
                                            DataSourceID="odsPackagingTypes" DataTextField="Description"
                                            DataValueField="PackagingID" Enabled="false"
                                            SelectedValue='<%# Eval("PackagingID") == null ? "0" : Eval("PackagingID").ToString() %>'>
                                            <asp:ListItem Value="0">n/a</asp:ListItem>
                                        </asp:DropDownList>
                                    </ItemTemplate>
                                </asp:TemplateField>
                                <asp:CommandField ButtonType="Button" ShowDeleteButton="True" ShowEditButton="True"
                                    HeaderText="Action" ControlStyle-CssClass="filter-panel-btn" />
                            </Columns>
                        </asp:GridView>
                    </div>

                    <asp:Panel ID="pnlTracking" runat="server" Visible="false" CssClass="complex-form-section order-done-courier-panel">
                        <h3 class="woo-map-section-title">Courier dispatch</h3>
                        <p class="woo-map-section-note">
                            Select the courier and enter the waybill number. Tracker emails the courier name, tracking number, and track URL.
                            WooCommerce orders get a customer note; the Woo order stays open.
                        </p>
                        <div class="filter-section order-done-courier-fields">
                            <div class="filter-control">
                                <asp:Label ID="lblCourierService" runat="server" AssociatedControlID="ddlCourierService"
                                    Text="Courier service" CssClass="small" />
                                <asp:DropDownList ID="ddlCourierService" runat="server" CssClass="sys-prefs-input" Width="14em" />
                            </div>
                            <div class="filter-control">
                                <asp:Label ID="lblTracking" runat="server" AssociatedControlID="tbxTrackingNumber"
                                    Text="Tracking / waybill" CssClass="small" />
                                <asp:TextBox ID="tbxTrackingNumber" runat="server" Width="14em" MaxLength="100"
                                    CssClass="sys-prefs-input" />
                                <asp:RequiredFieldValidator ID="rfvTracking" runat="server" ControlToValidate="tbxTrackingNumber"
                                    Enabled="false" Display="Dynamic" CssClass="status-error"
                                    ErrorMessage="Tracking / waybill number is required for Pargo and courier." />
                            </div>
                        </div>
                        <asp:Panel ID="pnlWaybillFormat" runat="server" Visible="false" CssClass="status-message status-error">
                            <asp:Literal ID="ltrlWaybillFormat" runat="server" />
                            <br />
                            <asp:CheckBox ID="cbxWaybillFormatOk" runat="server" TextAlign="Right"
                                Text="Yes, this waybill is right - use it" />
                        </asp:Panel>
                    </asp:Panel>

                    <table class="TblCoffee detail-form-table detail-form-table-spaced">
                        <tr>
                            <td class="col-width-8em">Stock (kg)</td>
                            <td class="col-width-8em">
                                <asp:TextBox ID="tbxStock" runat="server" Width="5em" CssClass="small" />
                            </td>
                            <td rowspan="2" class="align-top-pl-16">
                                <asp:RadioButtonList ID="rbtnSendConfirm" runat="server" CssClass="small"
                                    AutoPostBack="true" OnSelectedIndexChanged="rbtnSendConfirm_SelectedIndexChanged">
                                    <asp:ListItem Text="No confirmation email" Value="none" />
                                    <asp:ListItem Text="Send 'in the post box' message" Value="postbox" />
                                    <asp:ListItem Text="Send 'order dispatch' message" Value="dispatched" />
                                    <asp:ListItem Text="Send 'order collected' message" Value="collected" />
                                    <asp:ListItem Text="Send 'order delivered' message" Value="done" Selected="True" />
                                </asp:RadioButtonList>
                            </td>
                        </tr>
                        <tr>
                            <td>Cup count</td>
                            <td>
                                <asp:TextBox ID="tbxCount" runat="server" Width="5em" CssClass="small" />
                            </td>
                        </tr>
                    </table>

                    <div class="button-row mt-16">
                        <asp:Button ID="btnDone" Text="Done" runat="server" AccessKey="D" CssClass="filter-panel-btn"
                            OnClick="btnDone_Click" UseSubmitBehavior="true"
                            OnClientClick="return orderDoneBeginSubmit(this);"
                            ToolTip="Mark order delivered and update usage (Alt+D)" />
                        <span class="image-button" title="Cancel and return to delivery sheet">
                            <asp:ImageButton ID="btnCancel" runat="server"
                                ImageUrl="~/images/imgButtons/Back.gif"
                                AlternateText="Back"
                                ToolTip="Cancel and return to delivery sheet"
                                OnClick="btnCancel_Click"
                                CausesValidation="false" />
                        </span>
                    </div>
                </asp:Panel>

                <asp:HiddenField ID="hdnQuaffeeLoversAsk" runat="server" Value="0" />
                <asp:HiddenField ID="hdnQuaffeeLoversAskText" runat="server" />
                <asp:HiddenField ID="hdnQuaffeeLoversContactId" runat="server" />

                <asp:Panel ID="pnlCustomerDetailsUpdated" runat="server" Visible="false">
                    <h2 class="page-tone-subtitle section-heading-sm">Contact updated</h2>
                    <asp:Label ID="tbxCustomerName" Text="" runat="server" CssClass="small font-semibold" />
                    <asp:Panel ID="pnlQuaffeeLoversInvite" runat="server" Visible="false"
                        CssClass="confirm-modal-overlay" data-tracker-unsaved-ignore="1">
                        <div class="confirm-modal">
                            <h2>Quaffee Lovers</h2>
                            <p><asp:Literal ID="litQuaffeeLoversInvite" runat="server" /></p>
                            <div class="button-row confirm-modal-buttons">
                                <asp:Button ID="btnQuaffeeLoversInvite" runat="server" CssClass="filter-panel-btn"
                                    Text="Invite Member" OnClick="btnQuaffeeLoversInvite_Click"
                                    CausesValidation="false" />
                                <asp:Button ID="btnQuaffeeLoversLater" runat="server" CssClass="filter-panel-btn"
                                    Text="Not Now" OnClick="btnQuaffeeLoversLater_Click"
                                    CausesValidation="false" />
                            </div>
                        </div>
                    </asp:Panel>
                    <div class="results-container mt-12 scroll-x">
                        <asp:DataGrid ID="dgCustomerUsage" runat="server" CssClass="results-table small" Width="100%">
                            <Columns>
                                <asp:BoundColumn DataField="CustomerID" Visible="false" />
                                <asp:BoundColumn DataField="LastCupCount" HeaderText="Last Count" ItemStyle-HorizontalAlign="Right" />
                                <asp:BoundColumn DataField="NextCoffeeBy" HeaderText="Next coffee" DataFormatString="{0:d}" />
                                <asp:BoundColumn DataField="DailyConsumption" HeaderText="Daily use" ItemStyle-HorizontalAlign="Right" DataFormatString="{0:0.##}" />
                                <asp:BoundColumn DataField="NextCleanOn" HeaderText="Next clean" DataFormatString="{0:d}" />
                                <asp:BoundColumn DataField="CleanAveCount" HeaderText="Clean avg" ItemStyle-HorizontalAlign="Right" DataFormatString="{0:0.##}" />
                                <asp:BoundColumn DataField="NextFilterEst" HeaderText="Next filter" DataFormatString="{0:d}" />
                                <asp:BoundColumn DataField="FilterAveCount" HeaderText="Filter avg" ItemStyle-HorizontalAlign="Right" DataFormatString="{0:0.##}" />
                                <asp:BoundColumn DataField="NextDescaleEst" HeaderText="Next descale" DataFormatString="{0:d}" />
                                <asp:BoundColumn DataField="DescaleAveCount" HeaderText="Descale avg" ItemStyle-HorizontalAlign="Right" DataFormatString="{0:0.##}" />
                                <asp:BoundColumn DataField="NextServiceEst" HeaderText="Next service" DataFormatString="{0:d}" />
                                <asp:BoundColumn DataField="ServiceAveCount" HeaderText="Service avg" ItemStyle-HorizontalAlign="Right" DataFormatString="{0:0.##}" />
                            </Columns>
                        </asp:DataGrid>
                    </div>
                    <div class="button-row mt-16">
                        <asp:Button ID="btnReturnToDeliveres" Text="Return to Delivery Sheet" AccessKey="D"
                            runat="server" CssClass="filter-panel-btn" OnClick="btnReturnToDeliveres_Click" />
                    </div>
                </asp:Panel>

                <div class="status-message mt-12" id="pnlStatus" runat="server">
                    <asp:Literal ID="ltrlStatus" runat="server" />
                </div>
            </asp:Panel>
        </ContentTemplate>
    </asp:UpdatePanel>

    <asp:ObjectDataSource ID="odsOrderDoneHeader" runat="server"
        TypeName="TrackerSQL.Managers.OrderDoneDataSource"
        SelectMethod="GetHeader">
        <SelectParameters>
            <asp:SessionParameter Name="toHeaderId" SessionField="TempOrderHeaderId" Type="Int32" DefaultValue="0" />
        </SelectParameters>
    </asp:ObjectDataSource>

    <asp:ObjectDataSource ID="odsOrderDoneLines" runat="server"
        TypeName="TrackerSQL.Managers.OrderDoneDataSource"
        SelectMethod="GetLines"
        UpdateMethod="UpdateLine"
        DeleteMethod="DeleteLine">
        <SelectParameters>
            <asp:SessionParameter Name="toHeaderId" SessionField="TempOrderHeaderId" Type="Int32" DefaultValue="0" />
        </SelectParameters>
        <UpdateParameters>
            <asp:Parameter Name="TOLineID" Type="Int32" />
            <asp:Parameter Name="ItemID" Type="Int32" />
            <asp:Parameter Name="Qty" Type="Single" />
            <asp:Parameter Name="PackagingID" Type="Int32" />
        </UpdateParameters>
        <DeleteParameters>
            <asp:Parameter Name="TOLineID" Type="Int32" />
        </DeleteParameters>
    </asp:ObjectDataSource>

    <asp:ObjectDataSource ID="odsItemTypes" runat="server"
        TypeName="TrackerSQL.Managers.OrderLookupDataSource"
        SelectMethod="GetItems">
        <SelectParameters>
            <asp:Parameter Name="sortBy" Type="String" DefaultValue="" />
        </SelectParameters>
    </asp:ObjectDataSource>

    <asp:ObjectDataSource ID="odsPackagingTypes" runat="server"
        TypeName="TrackerSQL.Managers.OrderLookupDataSource"
        SelectMethod="GetPackagingTypes" />

    <script type="text/javascript">
        (function () {
            var btnDoneId = '<%= btnDone.ClientID %>';
            var doneLabel = 'Done';

            function orderDoneSetBusy(btn) {
                if (!btn) {
                    return;
                }
                if (!btn.getAttribute('data-order-done-label')) {
                    btn.setAttribute('data-order-done-label', btn.value || doneLabel);
                }
                btn.disabled = true;
                btn.value = 'Updating...';
                btn.setAttribute('aria-busy', 'true');
            }

            function askQuaffeeLoversInvite() {
                var flag = document.getElementById('<%= hdnQuaffeeLoversAsk.ClientID %>');
                var textEl = document.getElementById('<%= hdnQuaffeeLoversAskText.ClientID %>');
                var invite = document.getElementById('<%= btnQuaffeeLoversInvite.ClientID %>');
                var later = document.getElementById('<%= btnQuaffeeLoversLater.ClientID %>');
                if (!flag || flag.value !== '1') {
                    return;
                }
                flag.value = '0';
                var text = textEl ? textEl.value : '';
                if (window.confirm(text)) {
                    if (invite) {
                        invite.click();
                    }
                } else if (later) {
                    later.click();
                }
            }

            function orderDoneResetButton() {
                var btn = document.getElementById(btnDoneId);
                if (!btn) {
                    return;
                }
                btn.removeAttribute('data-order-done-submitting');
                var label = btn.getAttribute('data-order-done-label') || doneLabel;
                btn.disabled = false;
                btn.value = label;
                btn.removeAttribute('aria-busy');
            }

            // Do not disable the button here — that can cancel the async postback and hide UpdateProgress.
            window.orderDoneBeginSubmit = function (btn) {
                if (!btn || btn.getAttribute('data-order-done-submitting') === '1') {
                    return false;
                }
                if (typeof (Page_ClientValidate) === 'function' && !Page_ClientValidate()) {
                    return false;
                }
                btn.setAttribute('data-order-done-submitting', '1');
                return true;
            };

            function wireOrderDoneAsync() {
                if (!window.Sys || !Sys.WebForms || !Sys.WebForms.PageRequestManager) {
                    return false;
                }
                var prm = Sys.WebForms.PageRequestManager.getInstance();
                if (prm._orderDoneBusyHandlersAttached) {
                    return true;
                }
                prm._orderDoneBusyHandlersAttached = true;
                prm.add_beginRequest(function (sender, args) {
                    var el = args.get_postBackElement();
                    if (el && el.id === btnDoneId) {
                        orderDoneSetBusy(el);
                    }
                });
                prm.add_endRequest(function () {
                    orderDoneResetButton();
                    askQuaffeeLoversInvite();
                });
                return true;
            }

            if (document.readyState === 'loading') {
                document.addEventListener('DOMContentLoaded', wireOrderDoneAsync);
            } else {
                wireOrderDoneAsync();
            }
            if (window.Sys && Sys.Application) {
                Sys.Application.add_load(wireOrderDoneAsync);
            }
        })();
    </script>
</asp:Content>
