using System;
using System.Collections.Generic;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using TrackerSQL.Classes;
using TrackerSQL.Managers;
using TrackerSQL.Models;

namespace TrackerSQL.Tools
{
    public partial class MergeContacts : Page
    {
        private const string VsKeep = "MergeContacts.Keep";
        private const string VsDrop = "MergeContacts.Drop";
        private const string VsHits = "MergeContacts.Hits";
        private const string VsChoices = "MergeContacts.Choices";

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!UserCanManage())
            {
                pnlMain.Visible = false;
                pnlAccessDenied.Visible = true;
                lblAccessDenied.Text = MessageProvider.Get(MessageKeys.SystemPreferences.AccessDenied);
                return;
            }

            if (!IsPostBack)
                ApplyLinkedSearch();
        }

        private void ApplyLinkedSearch()
        {
            string first = (Request.QueryString["a"] ?? string.Empty).Trim();
            string second = (Request.QueryString["b"] ?? string.Empty).Trim();
            if (first.Length == 0 && second.Length == 0)
                return;

            txtSearch.Text = first;
            txtSearch2.Text = second;
            btnSearch_Click(this, EventArgs.Empty);
        }

        protected void btnSearch_Click(object sender, EventArgs e)
        {
            string first = (txtSearch.Text ?? string.Empty).Trim();
            string second = (txtSearch2.Text ?? string.Empty).Trim();
            if (first.Length == 0 && second.Length == 0)
            {
                BindHits(null);
                ShowCompare(null);
                SetStatus(MessageProvider.Get(MessageKeys.ContactMerge.SearchEmpty), true);
                return;
            }

            List<ContactMergeHit> hits = new ContactMergeManager().Search(first, second);
            ViewState[VsHits] = hits;
            BindHits(hits);
            if (hits.Count == 0)
            {
                ShowCompare(null);
                SetStatus(MessageProvider.Get(MessageKeys.ContactMerge.NoMatches), true);
                return;
            }

            FillChoices(hits);
            if (hits.Count < 2)
            {
                ShowCompare(null);
                SetStatus(MessageProvider.Get(MessageKeys.ContactMerge.NeedSecond), true);
                return;
            }

            ApplyChoice(SuggestionMessage(hits));
        }

        protected void ddlChoice_Changed(object sender, EventArgs e)
        {
            BindHits(ViewState[VsHits] as List<ContactMergeHit>);
            ApplyChoice(null);
        }

        protected void btnMerge_Click(object sender, EventArgs e)
        {
            if (!TryReadIds(out int keepId, out int dropId)
                || !(ViewState[VsKeep] is int comparedKeep)
                || !(ViewState[VsDrop] is int comparedDrop)
                || comparedKeep != keepId
                || comparedDrop != dropId)
            {
                SetStatus(MessageProvider.Get(MessageKeys.ContactMerge.NeedCompare), true);
                return;
            }

            ContactMergeResult result = new ContactMergeManager().Merge(
                keepId, dropId, User.Identity.Name, ReadChoices());
            SetStatus(result.Message, !result.Succeeded, result.Succeeded);
            if (!result.Succeeded)
                return;

            btnMerge.Enabled = false;
            ViewState.Remove(VsKeep);
            ViewState.Remove(VsDrop);
            ContactMergePreview after = new ContactMergeManager().Compare(keepId, dropId);
            ShowCompare(after.Ok ? after : null);
        }

        private void ShowCompare(ContactMergePreview preview)
        {
            bool show = preview != null && preview.Ok;
            pnlCompare.Visible = show;
            btnMerge.Enabled = show;
            if (!show || preview.Keep == null || preview.Disable == null)
            {
                pnlChoices.Visible = false;
                pnlChoiceFields.Visible = false;
                pnlChoiceTable.Visible = false;
                return;
            }

            blReasons.DataSource = preview.Reasons;
            blReasons.DataBind();
            bool hasChoices = preview.Choices != null && preview.Choices.Count > 0;
            pnlChoices.Visible = true;
            pnlChoiceFields.Visible = hasChoices;
            pnlChoiceTable.Visible = hasChoices;
            ViewState[VsChoices] = preview.Choices;
            rptChoices.DataSource = preview.Choices;
            rptChoices.DataBind();
            BindSide(preview.Keep, litKeepName, litKeepPerson, litKeepEmail, litKeepPhone, litKeepPostal,
                litKeepEnabled, litKeepOrders, litKeepItems, litKeepCups, litKeepRecurring);
            BindSide(preview.Disable, litDropName, litDropPerson, litDropEmail, litDropPhone, litDropPostal,
                litDropEnabled, litDropOrders, litDropItems, litDropCups, litDropRecurring);
        }

        protected void rptChoices_ItemDataBound(object sender, RepeaterItemEventArgs e)
        {
            if (e.Item.ItemType != ListItemType.Item && e.Item.ItemType != ListItemType.AlternatingItem)
                return;
            var choice = e.Item.DataItem as ContactMergeFieldChoice;
            if (choice == null || choice.Options == null || choice.Options.Count < 2)
                return;
            var litA = e.Item.FindControl("litA") as Literal;
            var litB = e.Item.FindControl("litB") as Literal;
            var radA = e.Item.FindControl("radA") as RadioButton;
            var radB = e.Item.FindControl("radB") as RadioButton;
            if (litA != null)
                litA.Text = HttpUtility.HtmlEncode(choice.Options[0].Text ?? string.Empty);
            if (litB != null)
                litB.Text = HttpUtility.HtmlEncode(choice.Options[1].Text ?? string.Empty);
            if (radA != null)
                radA.Checked = choice.Selected == choice.Options[0].Value;
            if (radB != null)
                radB.Checked = choice.Selected == choice.Options[1].Value;
        }

        private List<ContactMergeFieldChoice> ReadChoices()
        {
            var stored = ViewState[VsChoices] as List<ContactMergeFieldChoice> ?? new List<ContactMergeFieldChoice>();
            for (int i = 0; i < rptChoices.Items.Count && i < stored.Count; i++)
            {
                if (stored[i].Options == null || stored[i].Options.Count < 2)
                    continue;
                var radB = rptChoices.Items[i].FindControl("radB") as RadioButton;
                stored[i].Selected = radB != null && radB.Checked
                    ? stored[i].Options[1].Value
                    : stored[i].Options[0].Value;
            }
            return stored;
        }

        private static void BindSide(ContactMergeSide side, Literal name, Literal person, Literal email, Literal phone,
            Literal postal, Literal enabled, Literal orders, Literal items, Literal cups, Literal recurring)
        {
            name.Text = Encode(side.CompanyName) + " (ID " + side.ContactID + ")";
            person.Text = Encode(side.PersonName);
            email.Text = Encode(Join(side.EmailAddress, side.AltEmailAddress));
            phone.Text = Encode(Join(side.PhoneNumber, side.CellNumber));
            postal.Text = Encode(side.PostalCode);
            enabled.Text = side.Enabled ? "Yes" : "No";
            orders.Text = side.OrderCount.ToString();
            items.Text = side.ItemUsageCount.ToString();
            cups.Text = side.ServiceUsageCount.ToString();
            recurring.Text = side.RecurringOrderCount.ToString();
        }

        private void BindHits(List<ContactMergeHit> hits)
        {
            bool show = hits != null && hits.Count > 0;
            gvHits.DataSource = hits;
            gvHits.DataBind();
            if (gvHits.HeaderRow != null)
                gvHits.HeaderRow.TableSection = TableRowSection.TableHeader;
            pnlChoice.Visible = show;
            pnlPick.Visible = show && hits.Count > 1;
        }

        private void FillChoices(List<ContactMergeHit> hits)
        {
            ddlKeep.Items.Clear();
            ddlDisable.Items.Clear();
            foreach (ContactMergeHit hit in hits)
            {
                var item = new ListItem(hit.ChoiceText, hit.ContactID.ToString());
                ddlKeep.Items.Add(item);
                ddlDisable.Items.Add(new ListItem(hit.ChoiceText, hit.ContactID.ToString()));
            }

            ddlKeep.SelectedIndex = 0;
            int disableIndex = hits.Count > 1 ? 1 : 0;
            ddlDisable.SelectedIndex = disableIndex;
        }

        private void ApplyChoice(string suggestion)
        {
            if (!TryReadIds(out int keepId, out int dropId))
            {
                ShowCompare(null);
                SetStatus(MessageProvider.Get(MessageKeys.ContactMerge.SameId), true);
                return;
            }

            ContactMergePreview preview = new ContactMergeManager().Compare(keepId, dropId);
            ShowCompare(preview);
            if (!preview.Ok)
            {
                ViewState.Remove(VsKeep);
                ViewState.Remove(VsDrop);
                SetStatus(preview.Message, true);
                return;
            }

            ViewState[VsKeep] = keepId;
            ViewState[VsDrop] = dropId;
            SetStatus(suggestion ?? string.Empty, false);
        }

        private static string SuggestionMessage(List<ContactMergeHit> hits)
        {
            ContactMergeHit keep = hits[0];
            if (!keep.LastOrderDate.HasValue)
                return MessageProvider.Get(MessageKeys.ContactMerge.NoLatestOrder);
            string name = string.IsNullOrWhiteSpace(keep.CompanyName) ? keep.ChoiceText : keep.CompanyName.Trim();
            return MessageProvider.Format(MessageKeys.ContactMerge.SuggestedKeep, name, keep.LastOrderText);
        }

        private bool TryReadIds(out int keepId, out int dropId)
        {
            keepId = 0;
            dropId = 0;
            return ddlKeep.SelectedItem != null
                && ddlDisable.SelectedItem != null
                && int.TryParse(ddlKeep.SelectedValue, out keepId)
                && int.TryParse(ddlDisable.SelectedValue, out dropId)
                && keepId > 0
                && dropId > 0
                && keepId != dropId;
        }

        private void SetStatus(string message, bool error, bool success = false)
        {
            ltrlStatus.Text = HttpUtility.HtmlEncode(message ?? string.Empty);
            string css = "status-message";
            if (!string.IsNullOrWhiteSpace(message))
                css += error ? " status-error" : (success ? " status-success" : " status-info");
            pnlStatus.Attributes["class"] = css;
        }

        private static string Join(string a, string b)
        {
            bool hasA = !string.IsNullOrWhiteSpace(a);
            bool hasB = !string.IsNullOrWhiteSpace(b);
            if (hasA && hasB)
                return a.Trim() + " / " + b.Trim();
            if (hasA)
                return a.Trim();
            if (hasB)
                return b.Trim();
            return string.Empty;
        }

        private static string Encode(string value) => HttpUtility.HtmlEncode(value ?? string.Empty);

        private bool UserCanManage()
        {
            var user = Context?.User;
            return user != null && user.Identity != null && user.Identity.IsAuthenticated &&
                   (user.IsInRole("Administrators") || user.IsInRole("Admin"));
        }
    }
}
