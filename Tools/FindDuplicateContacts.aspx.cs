using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using TrackerSQL.Classes;
using TrackerSQL.Managers;
using TrackerSQL.Models;

namespace TrackerSQL.Tools
{
    public partial class FindDuplicateContacts : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (!UserCanManage())
            {
                pnlMain.Visible = false;
                pnlAccessDenied.Visible = true;
                lblAccessDenied.Text = MessageProvider.Get(MessageKeys.SystemPreferences.AccessDenied);
            }
        }

        protected void btnScan_Click(object sender, EventArgs e)
        {
            if (!UserCanManage())
                return;

            var options = new ContactDuplicateScanOptions
            {
                IncludeDisabled = chkIncludeDisabled.Checked,
                MatchCompany = chkCompany.Checked,
                MatchEmail = chkEmail.Checked,
                MatchCell = chkCell.Checked,
                MatchAddress = chkAddress.Checked
            };

            ContactDuplicateScanResult result = new ContactDuplicateScanManager().Scan(options);
            if (!string.IsNullOrEmpty(result.Error))
            {
                litSummary.Text = string.Empty;
                rptGroups.DataSource = null;
                rptGroups.DataBind();
                SetStatus(result.Error, true);
                return;
            }

            foreach (ContactDuplicateGroup group in result.Groups)
            {
                if (group.Members == null)
                    continue;
                foreach (ContactDuplicateMember member in group.Members)
                {
                    member.ContactUrl = ResolveUrl("~/Pages/ContactDetails.aspx?ID=" + member.ContactID.ToString());
                }

                if (group.Members.Count >= 2)
                {
                    group.MergeUrl = ResolveUrl("~/Tools/MergeContacts.aspx?a="
                        + group.Members[0].ContactID.ToString()
                        + "&b="
                        + group.Members[1].ContactID.ToString());
                }
            }

            rptGroups.DataSource = result.Groups;
            rptGroups.DataBind();

            string summary = result.Groups.Count.ToString()
                + " group(s) from "
                + result.ContactsRead.ToString()
                + " contact(s): "
                + result.CompanyGroups.ToString() + " company, "
                + result.EmailGroups.ToString() + " email, "
                + result.CellGroups.ToString() + " cell, "
                + result.AddressGroups.ToString() + " address.";
            if (result.Truncated)
                summary += " Showing the first 200 groups.";
            if (result.Groups.Count == 0)
                summary += " Nothing shared on the selected fields.";

            litSummary.Text = "<p class=\"woo-map-section-note\">" + HttpUtility.HtmlEncode(summary) + "</p>";
            SetStatus(result.Groups.Count == 0 ? "No likely duplicates." : "Scan finished.", false);
        }

        protected void rptGroups_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (e.Item.ItemType != ListItemType.Item && e.Item.ItemType != ListItemType.AlternatingItem)
                return;

            var group = e.Item.DataItem as ContactDuplicateGroup;
            if (group == null)
                return;

            var grid = e.Item.FindControl("gvMembers") as GridView;
            if (grid != null)
            {
                grid.DataSource = group.Members;
                grid.DataBind();
            }

            var merge = e.Item.FindControl("lnkMerge") as HyperLink;
            if (merge != null)
            {
                merge.NavigateUrl = group.MergeUrl ?? string.Empty;
                merge.Visible = !string.IsNullOrEmpty(group.MergeUrl);
            }

            var note = e.Item.FindControl("litMergeNote") as Literal;
            if (note != null)
                note.Text = HttpUtility.HtmlEncode(group.MergeNote ?? string.Empty);
        }

        private void SetStatus(string message, bool error)
        {
            lblMessage.Visible = !string.IsNullOrWhiteSpace(message);
            lblMessage.Text = message ?? string.Empty;
            lblMessage.CssClass = error ? "status-message status-error" : "status-message status-success";
        }

        private bool UserCanManage()
        {
            var user = Context?.User;
            return user != null && user.Identity != null && user.Identity.IsAuthenticated &&
                   (user.IsInRole("Administrators") || user.IsInRole("Admin"));
        }
    }
}
