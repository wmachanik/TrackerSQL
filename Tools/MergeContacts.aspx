<%@ Page Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true"
    CodeBehind="MergeContacts.aspx.cs" Inherits="TrackerSQL.Tools.MergeContacts"
    Title="Merge Contacts" MaintainScrollPositionOnPostback="true" %>

<asp:Content ID="cntMergeContactsBdy" ContentPlaceHolderID="MainContent" runat="server">
    <script type="text/javascript">
        function mergeContactsBegin(btn) {
            if (!confirm('Move orders and item usage onto the contact that stays enabled, then disable the other contact?'))
                return false;
            if (!btn || btn.getAttribute('data-busy') === '1')
                return false;
            btn.setAttribute('data-busy', '1');
            btn.value = 'Merging';
            var status = document.getElementById('<%= pnlStatus.ClientID %>');
            if (status) {
                status.className = 'status-message status-info';
                status.textContent = 'Merging';
            }
            return true;
        }
    </script>
    <asp:ScriptManager ID="tsmMergeContacts" runat="server" />

    <asp:Panel ID="pnlAccessDenied" runat="server" Visible="false" CssClass="status-message status-error">
        <asp:Label ID="lblAccessDenied" runat="server" />
    </asp:Panel>

    <asp:Panel ID="pnlMain" runat="server" CssClass="simpleForm page-tone-panel page-tone-tools">
        <div class="page-tone-header tool-card-header">
            <img class="tool-card-icon" src="../images/imgButtons/ContactCardLink.png" alt="" />
            <div>
                <h1 class="page-tone-title">Merge Contacts</h1>
                <p class="page-tone-subtitle">Move orders and item usage onto one contact, then disable the duplicate.</p>
            </div>
        </div>

        <asp:UpdateProgress ID="uprgMergeContacts" runat="server" AssociatedUpdatePanelID="upnlMergeContacts" DisplayAfter="0">
            <ProgressTemplate>
                <div class="status-message status-info page-tone-progress">
                    <img src="../images/animi/QuaffeeProgress.gif" alt="please wait..." />
                    &nbsp;Please wait...
                </div>
            </ProgressTemplate>
        </asp:UpdateProgress>

        <asp:UpdatePanel ID="upnlMergeContacts" runat="server" UpdateMode="Conditional">
            <Triggers>
                <asp:PostBackTrigger ControlID="btnBack" />
            </Triggers>
            <ContentTemplate>
                <div>
                <div class="results-container">
                    <h3>Search</h3>
                    <p class="woo-map-section-note">
                        Search by name, email, phone, or contact ID. Use the second box when the two records
                        do not share a name. The contact with the latest order is selected to stay enabled.
                    </p>
                    <div class="results-container-fit">
                    <table class="TblCoffee" cellpadding="0" cellspacing="0">
                        <tr>
                            <td>Search&nbsp;&nbsp;</td>
                            <td><asp:TextBox ID="txtSearch" runat="server" Width="22em" /></td>
                        </tr>
                        <tr>
                            <td>Second Search&nbsp;&nbsp;</td>
                            <td><asp:TextBox ID="txtSearch2" runat="server" Width="22em" /></td>
                        </tr>
                    </table>
                    <div class="button-toolbar-rounded">
                        <asp:Button ID="btnSearch" runat="server" Text="Search" CssClass="filter-panel-btn"
                            OnClick="btnSearch_Click" CausesValidation="false" />
                        <asp:Button ID="btnBack" runat="server" Text="Back" CssClass="filter-panel-btn"
                            PostBackUrl="~/Tools/SystemTools.aspx" CausesValidation="false" />
                    </div>
                    </div>
                </div>
                </div>

                <div>
                <asp:Panel ID="pnlChoice" runat="server" Visible="false" CssClass="results-container">
                    <h3>Matches</h3>
                    <asp:GridView ID="gvHits" runat="server" AutoGenerateColumns="false"
                        CssClass="TblCoffee" GridLines="None">
                        <Columns>
                            <asp:BoundField DataField="CompanyName" HeaderText="Contact" />
                            <asp:BoundField DataField="PersonName" HeaderText="Person" />
                            <asp:BoundField DataField="EmailAddress" HeaderText="Email" />
                            <asp:BoundField DataField="EnabledText" HeaderText="Enabled" />
                            <asp:BoundField DataField="OrderCount" HeaderText="Orders" />
                            <asp:BoundField DataField="LastOrderText" HeaderText="Latest Order" />
                        </Columns>
                    </asp:GridView>
                    <asp:Panel ID="pnlPick" runat="server">
                        <table class="TblCoffee" cellpadding="0" cellspacing="0">
                            <tr>
                                <td>Stays Enabled</td>
                                <td>
                                    <asp:DropDownList ID="ddlKeep" runat="server" AutoPostBack="true"
                                        OnSelectedIndexChanged="ddlChoice_Changed" />
                                </td>
                            </tr>
                            <tr>
                                <td>Disable</td>
                                <td>
                                    <asp:DropDownList ID="ddlDisable" runat="server" AutoPostBack="true"
                                        OnSelectedIndexChanged="ddlChoice_Changed" />
                                </td>
                            </tr>
                        </table>
                    </asp:Panel>
                </asp:Panel>
                </div>

                <asp:Panel ID="pnlCompare" runat="server" Visible="false">
                    <div>
                    <div class="results-container">
                        <h3>Why These Look Like The Same Contact</h3>
                        <asp:BulletedList ID="blReasons" runat="server" CssClass="woo-map-section-note" />
                    </div>
                    </div>
                    <div>
                    <div class="results-container">
                        <h3>The Two Contacts</h3>
                        <table class="TblCoffee" cellpadding="0" cellspacing="0">
                            <thead>
                            <tr>
                                <th></th>
                                <th>Stays Enabled</th>
                                <th>Disable</th>
                            </tr>
                            </thead>
                            <tbody>
                            <tr>
                                <td>Contact</td>
                                <td><asp:Literal ID="litKeepName" runat="server" /></td>
                                <td><asp:Literal ID="litDropName" runat="server" /></td>
                            </tr>
                            <tr>
                                <td>Person</td>
                                <td><asp:Literal ID="litKeepPerson" runat="server" /></td>
                                <td><asp:Literal ID="litDropPerson" runat="server" /></td>
                            </tr>
                            <tr>
                                <td>Email</td>
                                <td><asp:Literal ID="litKeepEmail" runat="server" /></td>
                                <td><asp:Literal ID="litDropEmail" runat="server" /></td>
                            </tr>
                            <tr>
                                <td>Phone</td>
                                <td><asp:Literal ID="litKeepPhone" runat="server" /></td>
                                <td><asp:Literal ID="litDropPhone" runat="server" /></td>
                            </tr>
                            <tr>
                                <td>Postal Code</td>
                                <td><asp:Literal ID="litKeepPostal" runat="server" /></td>
                                <td><asp:Literal ID="litDropPostal" runat="server" /></td>
                            </tr>
                            <tr>
                                <td>Enabled</td>
                                <td><asp:Literal ID="litKeepEnabled" runat="server" /></td>
                                <td><asp:Literal ID="litDropEnabled" runat="server" /></td>
                            </tr>
                            <tr>
                                <td>Orders</td>
                                <td><asp:Literal ID="litKeepOrders" runat="server" /></td>
                                <td><asp:Literal ID="litDropOrders" runat="server" /></td>
                            </tr>
                            <tr>
                                <td>Item Usage</td>
                                <td><asp:Literal ID="litKeepItems" runat="server" /></td>
                                <td><asp:Literal ID="litDropItems" runat="server" /></td>
                            </tr>
                            <tr>
                                <td>Cup Usage</td>
                                <td><asp:Literal ID="litKeepCups" runat="server" /></td>
                                <td><asp:Literal ID="litDropCups" runat="server" /></td>
                            </tr>
                            <tr>
                                <td>Recurring Orders</td>
                                <td><asp:Literal ID="litKeepRecurring" runat="server" /></td>
                                <td><asp:Literal ID="litDropRecurring" runat="server" /></td>
                            </tr>
                            </tbody>
                        </table>
                    </div>
                    </div>
                    <div>
                    <asp:Panel ID="pnlChoices" runat="server" Visible="false" CssClass="results-container">
                        <asp:Panel ID="pnlChoiceFields" runat="server">
                        <h3>Details To Keep</h3>
                        <p class="woo-map-section-note">
                            Pick the side to keep for each detail. An email you do not copy is still remembered,
                            so a later order with that address uses this contact.
                        </p>
                        </asp:Panel>
                        <div class="results-container-fit">
                        <asp:Panel ID="pnlChoiceTable" runat="server" CssClass="results-container-fit">
                        <table class="TblCoffee" cellpadding="0" cellspacing="0">
                            <thead>
                            <tr>
                                <th></th>
                                <th>Stays Enabled</th>
                                <th>Other Contact</th>
                            </tr>
                            </thead>
                            <tbody>
                            <asp:Repeater ID="rptChoices" runat="server" OnItemDataBound="rptChoices_ItemDataBound">
                                <ItemTemplate>
                                    <tr>
                                        <td><%# Eval("Label") %></td>
                                        <td>
                                            <asp:RadioButton ID="radA" runat="server" GroupName="side" />
                                            <asp:Literal ID="litA" runat="server" />
                                        </td>
                                        <td>
                                            <asp:RadioButton ID="radB" runat="server" GroupName="side" />
                                            <asp:Literal ID="litB" runat="server" />
                                        </td>
                                    </tr>
                                </ItemTemplate>
                            </asp:Repeater>
                            </tbody>
                        </table>
                        </asp:Panel>
                        <div class="button-toolbar-rounded">
                            <asp:Button ID="btnMerge" runat="server" Text="Merge And Disable" CssClass="filter-panel-btn"
                                OnClick="btnMerge_Click" CausesValidation="false" Enabled="false"
                                OnClientClick="return mergeContactsBegin(this);" />
                        </div>
                        </div>
                    </asp:Panel>
                    </div>
                </asp:Panel>

                <div class="status-message" id="pnlStatus" runat="server">
                    <asp:Literal ID="ltrlStatus" runat="server" />
                </div>
            </ContentTemplate>
        </asp:UpdatePanel>
    </asp:Panel>
</asp:Content>
