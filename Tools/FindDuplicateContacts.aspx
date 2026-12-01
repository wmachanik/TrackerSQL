<%@ Page Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true"
    CodeBehind="FindDuplicateContacts.aspx.cs" Inherits="TrackerSQL.Tools.FindDuplicateContacts"
    Title="Find Duplicate Contacts" MaintainScrollPositionOnPostback="true" %>

<asp:Content ID="cntFindDupContactsBdy" ContentPlaceHolderID="MainContent" runat="server">
    <asp:Panel ID="pnlAccessDenied" runat="server" Visible="false" CssClass="status-message status-error">
        <asp:Label ID="lblAccessDenied" runat="server" />
    </asp:Panel>

    <asp:Panel ID="pnlMain" runat="server" CssClass="simpleForm page-tone-panel page-tone-tools">
        <div class="page-tone-header tool-card-header">
            <img class="tool-card-icon" src="../images/imgButtons/ContactCardLink.png" alt="" />
            <div>
                <h1 class="page-tone-title">Find Duplicate Contacts</h1>
                <p class="page-tone-subtitle">
                    Groups contacts that share a company name, email, cell number, or address.
                    Open a pair in Merge Contacts when they are the same customer.
                </p>
            </div>
        </div>

        <div class="complex-form-section">
            <p class="woo-map-section-note">
                Company names match after case, spacing, and punctuation are ignored.
                Emails include the alternate address.                 Cell numbers include a South African 0 / 27 prefix
                and a mobile stored on the phone field or a deliver-to address. Addresses match the
                contact address, the account shipping address, or a deliver-to address, with the postal
                code when one is present. Account billing addresses are not compared.
                The sundry customer is skipped. Placeholder names such as “test” or “cash” are skipped.
            </p>
            <div class="tool-card-options">
                <asp:CheckBox ID="chkCompany" runat="server" Checked="true" Text="Company name" />
                <asp:CheckBox ID="chkEmail" runat="server" Checked="true" Text="Email" />
                <asp:CheckBox ID="chkCell" runat="server" Checked="true" Text="Cell number" />
                <asp:CheckBox ID="chkAddress" runat="server" Checked="true" Text="Address" />
                <asp:CheckBox ID="chkIncludeDisabled" runat="server" Text="Include disabled contacts" />
            </div>
            <div class="button-toolbar-rounded">
                <asp:Button ID="btnScan" runat="server" Text="Scan" CssClass="filter-panel-btn"
                    OnClick="btnScan_Click" CausesValidation="false" />
                <asp:Button ID="btnBack" runat="server" Text="Back" CssClass="filter-panel-btn"
                    PostBackUrl="~/Tools/SystemTools.aspx" CausesValidation="false" />
            </div>
            <asp:Label ID="lblMessage" runat="server" CssClass="status-message" Visible="false"
                style="display:block; margin: 12px 0;" />
            <asp:Literal ID="litSummary" runat="server" />
        </div>

        <asp:Repeater ID="rptGroups" runat="server" OnItemDataBound="rptGroups_ItemDataBound">
            <ItemTemplate>
                <div class="results-container">
                    <h3><%# Eval("KindLabel") %>: <%# Eval("SharedValue") %> (<%# Eval("Count") %>)</h3>
                    <asp:GridView ID="gvMembers" runat="server" AutoGenerateColumns="false"
                        CssClass="TblCoffee" GridLines="None">
                        <Columns>
                            <asp:TemplateField HeaderText="Contact">
                                <ItemTemplate>
                                    <asp:HyperLink runat="server"
                                        NavigateUrl='<%# Eval("ContactUrl") %>'
                                        Text='<%# Eval("CompanyName") %>' />
                                </ItemTemplate>
                            </asp:TemplateField>
                            <asp:BoundField DataField="ContactID" HeaderText="ID" />
                            <asp:BoundField DataField="PersonName" HeaderText="Person" />
                            <asp:BoundField DataField="EmailAddress" HeaderText="Email" />
                            <asp:BoundField DataField="CellNumber" HeaderText="Cell" />
                            <asp:BoundField DataField="BillingAddress" HeaderText="Address" />
                            <asp:BoundField DataField="PostalCode" HeaderText="Postal" />
                            <asp:BoundField DataField="Where" HeaderText="Matched on" />
                            <asp:BoundField DataField="EnabledText" HeaderText="Enabled" />
                        </Columns>
                    </asp:GridView>
                    <div class="button-toolbar-rounded">
                        <asp:HyperLink ID="lnkMerge" runat="server" CssClass="filter-panel-btn" Text="Open in Merge Contacts" />
                    </div>
                    <p class="woo-map-section-note"><asp:Literal ID="litMergeNote" runat="server" /></p>
                </div>
            </ItemTemplate>
        </asp:Repeater>
    </asp:Panel>
</asp:Content>
