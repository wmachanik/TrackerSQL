//------------------------------------------------------------------------------
// TrackerSQL v3.x — Lookups
// WebForms page code-behind for Lookups.
//------------------------------------------------------------------------------

using AjaxControlToolkit;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using TrackerSQL.Classes;
using TrackerSQL.Managers;
using TrackerSQL.Models;
using TrackerSQL.Repositories;

//- only form later versions #nullable disable
namespace TrackerSQL.Pages
{
    public partial class Lookups : Page
    {
        private const string DefaultItemsSort = "SortOrder, ItemDesc";
        private const int CONST_BGCOLOURCOL = 4;
        protected ScriptManager scmLookup;
        protected UpdateProgress uprgLookup;
        protected Panel pnlLookups;
        protected System.Web.UI.HtmlControls.HtmlGenericControl pnlLookupStatus;
        protected Label lblStatus;
        protected TabContainer tabcLookup;
        protected TabPanel tabpnlItems;
        protected UpdatePanel upnlItems;
        protected TextBox tbxItemSearch;
        protected Button btnGon;
        protected Button btnReset;
        protected GridView gvItems;
        protected ObjectDataSource odsItemUnits;
        protected TabPanel tabpnlPeople;
        protected UpdatePanel upnlPeople;
        protected TextBox tbxPeopleSearch;
        protected Button btnPeopleGo;
        protected Button btnPeopleReset;
        protected GridView gvPeople;
        protected TabPanel tabpnlEquipment;
        protected UpdatePanel upnlEquipment;
        protected TextBox tbxEquipSearch;
        protected Button btnEquipGo;
        protected Button btnEquipReset;
        protected GridView gvEquipment;
        protected TabPanel tabpnlContactTypes;
        protected UpdatePanel upnlContactTypes;
        protected TextBox tbxContactTypeSearch;
        protected Button btnContactTypeGo;
        protected Button btnContactTypeReset;
        protected GridView gvContactTypes;
        protected TabPanel tabpnlAreas;
        protected UpdatePanel upnlAreas;
        protected TextBox tbxAreaSearch;
        protected Button btnAreaGo;
        protected Button btnAreaReset;
        protected GridView gvAreas;
        protected Literal litAreaDaysTitle;
        protected GridView gvAreaDays;
        protected HiddenField hdnOpenAreaId;
        protected Button btnOpenArea;
        protected TabPanel tabpnlDeliveryDays;
        protected UpdatePanel upnlDeliveryDays;
        protected Button btnDeliveryDaysSave;
        protected Button btnDeliveryDaysReset;
        protected HiddenField hdnDeliveryDaysOrder;
        protected HiddenField hdnDeliveryDaysDay;
        protected Literal ltrlDeliveryDays;
        protected TabPanel tabpnlPackaging;
        protected UpdatePanel upnlPackaging;
        protected UpdatePanel upnlLookupStatus;
        protected TextBox tbxPackagingSearch;
        protected Button btnPackagingGo;
        protected Button btnPackagingReset;
        protected GridView gvPackaging;
        protected TabPanel tabInvoiceTypes;
        protected UpdateProgress gvInvoiceTypesUpdateProgress;
        protected UpdatePanel gvInvoiceTypesUpdatePanel;
        protected TextBox tbxInvoiceTypeSearch;
        protected Button btnInvoiceTypeGo;
        protected Button btnInvoiceTypeReset;
        protected GridView gvInvoiceTypes;
        protected TabPanel tabPaymentTerms;
        protected UpdateProgress PaymentTermsUpdateProgress;
        protected UpdatePanel gvPaymentTermsUpdatePanel;
        protected TextBox tbxPaymentTermSearch;
        protected Button btnPaymentTermGo;
        protected Button btnPaymentTermReset;
        protected GridView gvPaymentTerms;
        protected TabPanel tabPriceLevels;
        protected UpdateProgress PriceLevelUpdateProgress;
        protected UpdatePanel gvPriceLevelsUpdatePanel;
        protected TextBox tbxPriceLevelSearch;
        protected Button btnPriceLevelGo;
        protected Button btnPriceLevelReset;
        protected GridView gvPriceLevels;
        protected TabPanel tabpnlRepairStatuses;
        protected UpdatePanel upnlRepairStatuses;
        protected TextBox tbxRepairStatusSearch;
        protected Button btnRepairStatusGo;
        protected Button btnRepairStatusReset;
        protected GridView gvRepairStatuses;
        protected TabPanel tabpnlAltAddressKinds;
        protected UpdatePanel upnlAltAddressKinds;
        protected GridView gvAltAddressKinds;
        protected TabPanel tabpnlSortOrders;
        protected UpdatePanel upnlSortOrders;
        protected GridView gvSortOrders;
        protected TabPanel tabpnlCouriers;
        protected UpdatePanel upnlCouriers;
        protected GridView gvCouriers;
        protected TabPanel tabpnlDriverOptions;
        protected UpdatePanel upnlDriverOptions;
        protected GridView gvDriverOptions;
        protected SqlDataSource sdsUserNames;

        // Per-request caches for Items grid lookup dropdowns (filled once per bind)
        private List<ItemUnit> _itemUnitsCache;
        private List<ItemServiceType> _itemServiceTypesCache;
        private List<OrderItemLookup> _replacementItemsCache;
        private ItemSortOrdersRepository _sortOrdersRepo;
        private CourierServicesRepository _couriersRepo;

        private ItemSortOrdersRepository GetSortOrdersRepo()
        {
            if (_sortOrdersRepo == null)
                _sortOrdersRepo = new ItemSortOrdersRepository();
            return _sortOrdersRepo;
        }

        private CourierServicesRepository GetCouriersRepo()
        {
            if (_couriersRepo == null)
                _couriersRepo = new CourierServicesRepository();
            return _couriersRepo;
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            RegisterLookupPostBackControls();

            if (!this.IsPostBack)
            {
                this.tabcLookup.ActiveTabIndex = ResolveLookupTabIndex(Request.QueryString["tab"]);

                // gvAreaDays is not always populated; protect against out-of-range
                if (this.gvAreaDays != null && this.gvAreaDays.Rows != null && this.gvAreaDays.Rows.Count > 1)
                    this.gvAreaDays.SelectedIndex = 1;
                
                // Initialize Items grid with repository pattern
                Session["SearchItemContains"] = "%"; // Default: show all
                BindItemsGrid();
                
                // Initialize Areas grid with repository pattern
                BindAreasGrid();

                // Manual binding for remaining tabs (ObjectDataSource removed)
                BindPeopleGrid();
                BindEquipmentGrid();
                BindContactTypesGrid();
                BindPackagingGrid();
                BindInvoiceTypesGrid();
                BindPaymentTermsGrid();
                BindPriceLevelsGrid();
                BindRepairStatusesGrid();
                BindAltAddressKindsGrid();
                BindSortOrdersGrid();
                BindCouriersGrid();
                BindDriverOptionsGrid();
            }
        }

        /// <summary>
        /// Deep-link support: Lookups.aspx?tab=People (case-insensitive tab HeaderText / known aliases).
        /// </summary>
        private int ResolveLookupTabIndex(string tab)
        {
            if (string.IsNullOrWhiteSpace(tab) || tabcLookup == null || tabcLookup.Tabs == null)
                return 0;

            string key = tab.Trim();
            for (int i = 0; i < tabcLookup.Tabs.Count; i++)
            {
                string header = tabcLookup.Tabs[i].HeaderText ?? string.Empty;
                if (string.Equals(header, key, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            if (string.Equals(key, "People", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Dispatch", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < tabcLookup.Tabs.Count; i++)
                {
                    if (tabcLookup.Tabs[i] == tabpnlPeople)
                        return i;
                }
            }

            if (string.Equals(key, "Alt Address Types", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Address Types", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < tabcLookup.Tabs.Count; i++)
                {
                    if (tabcLookup.Tabs[i] == tabpnlAltAddressKinds)
                        return i;
                }
            }

            if (string.Equals(key, "Driver Options", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < tabcLookup.Tabs.Count; i++)
                {
                    if (tabcLookup.Tabs[i] == tabpnlDriverOptions)
                        return i;
                }
            }

            if (string.Equals(key, "Contact Types", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "ContactTypes", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < tabcLookup.Tabs.Count; i++)
                {
                    if (tabcLookup.Tabs[i] == tabpnlContactTypes)
                        return i;
                }
            }

            return 0;
        }

        private void RegisterLookupPostBackControls()
        {
            var sm = ScriptManager.GetCurrent(Page);
            if (sm == null)
                return;

            // TabContainer + nested UpdatePanels: search Go/Reset need explicit registration.
            foreach (Control btn in new Control[]
            {
                btnRepairStatusGo, btnRepairStatusReset,
                btnPeopleGo, btnPeopleReset,
                btnPackagingGo, btnPackagingReset,
                btnInvoiceTypeGo, btnInvoiceTypeReset,
                btnPaymentTermGo, btnPaymentTermReset,
                btnPriceLevelGo, btnPriceLevelReset
            })
            {
                if (btn != null)
                    sm.RegisterAsyncPostBackControl(btn);
            }
        }

        protected void Page_PreRender(object sender, EventArgs e)
        {
            // Rebuilt every request so prep-day edits on the Areas tab show straight away.
            BindDeliveryDays();
            ApplyLookupStatusUi();

            // Async tab edits set lblStatus outside their own UpdatePanel — include the
            // shared status strip in the response whenever it has text.
            var sm = ScriptManager.GetCurrent(Page);
            if (sm != null && sm.IsInAsyncPostBack && !string.IsNullOrWhiteSpace(lblStatus?.Text))
                upnlLookupStatus?.Update();
        }

        /// <summary>
        /// Single page-level status under the tabs. Sets colour (error / success / info)
        /// and refreshes the status UpdatePanel so async tab edits show the message.
        /// </summary>
        private void SetLookupStatus(string message, bool? isError = null)
        {
            _lookupStatusIsError = isError;
            if (lblStatus != null)
                lblStatus.Text = message ?? string.Empty;
            ApplyLookupStatusUi();
            upnlLookupStatus?.Update();
        }

        private bool? _lookupStatusIsError;

        private void ApplyLookupStatusUi()
        {
            if (pnlLookupStatus == null)
                return;

            bool hasMessage = !string.IsNullOrWhiteSpace(lblStatus?.Text);
            pnlLookupStatus.Visible = hasMessage;
            if (!hasMessage)
            {
                pnlLookupStatus.Attributes["class"] = "status-message";
                return;
            }

            bool isError = _lookupStatusIsError
                ?? InferLookupStatusIsError(lblStatus.Text);
            if (isError)
                pnlLookupStatus.Attributes["class"] = "status-message status-error";
            else if (_lookupStatusIsError == false)
                pnlLookupStatus.Attributes["class"] = "status-message status-success";
            else
                pnlLookupStatus.Attributes["class"] = "status-message status-info";
        }

        private static bool InferLookupStatusIsError(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;
            return text.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("fail", StringComparison.OrdinalIgnoreCase) >= 0
                || text.StartsWith("Could not", StringComparison.OrdinalIgnoreCase)
                || text.StartsWith("Footer controls missing", StringComparison.OrdinalIgnoreCase);
        }

        private void BindPeopleGrid()
        {
            try
            {
                var repo = new PersonsRepository();
                string sortBy = ViewState["PeopleSortExpression"] as string ?? "Abbreviation";
                var people = repo.GetAll(sortBy);

                string searchFilter = tbxPeopleSearch != null
                    ? tbxPeopleSearch.Text.Trim()
                    : string.Empty;
                if (!string.IsNullOrEmpty(searchFilter))
                {
                    people = people.Where(p =>
                        (p.PersonName != null
                            && p.PersonName.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                        || (p.Abbreviation != null
                            && p.Abbreviation.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0))
                        .ToList();
                }

                gvPeople.DataSource = people;
                gvPeople.DataBind();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error loading people: " + ex.Message, true);
            }
        }

        protected void btnPeopleGo_Click(object sender, EventArgs e)
        {
            gvPeople.EditIndex = -1;
            gvPeople.PageIndex = 0;
            BindPeopleGrid();
        }

        protected void btnPeopleReset_Click(object sender, EventArgs e)
        {
            if (tbxPeopleSearch != null)
                tbxPeopleSearch.Text = string.Empty;
            gvPeople.EditIndex = -1;
            gvPeople.PageIndex = 0;
            BindPeopleGrid();
        }

        protected void tbxPeopleSearch_TextChanged(object sender, EventArgs e)
        {
            btnPeopleGo_Click(sender, e);
        }

        private void BindEquipmentGrid()
        {
            try
            {
                var repo = new EquipTypesRepository();
                string sortBy = ViewState["EquipTypesSortExpression"] as string ?? "EquipTypeName";
                var equip = repo.GetAll(sortBy);

                // Filter is always re-read from the textbox so edit row indexes
                // stay in sync with what is on screen (same approach as Items).
                string searchFilter = tbxEquipSearch != null
                    ? tbxEquipSearch.Text.Trim()
                    : string.Empty;

                if (!string.IsNullOrEmpty(searchFilter))
                {
                    equip = equip.Where(t =>
                        (t.EquipTypeName != null
                            && t.EquipTypeName.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                        || (t.EquipTypeDescription != null
                            && t.EquipTypeDescription.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0))
                        .ToList();
                }

                gvEquipment.DataSource = equip;
                gvEquipment.DataBind();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error loading equipment: " + ex.Message;
            }
        }

        protected void btnEquipGo_Click(object sender, EventArgs e)
        {
            gvEquipment.EditIndex = -1;
            gvEquipment.PageIndex = 0;
            BindEquipmentGrid();
        }

        protected void btnEquipReset_Click(object sender, EventArgs e)
        {
            if (tbxEquipSearch != null)
                tbxEquipSearch.Text = string.Empty;
            gvEquipment.EditIndex = -1;
            gvEquipment.PageIndex = 0;
            BindEquipmentGrid();
        }

        protected void tbxEquipSearch_TextChanged(object sender, EventArgs e)
        {
            btnEquipGo_Click(sender, e);
        }

        private void BindContactTypesGrid()
        {
            try
            {
                var repo = new ContactTypesRepository();
                string sortBy = ViewState["ContactTypesSortExpression"] as string ?? "ContactTypeDesc";
                var types = repo.GetAll(sortBy);

                string searchFilter = tbxContactTypeSearch != null
                    ? tbxContactTypeSearch.Text.Trim()
                    : string.Empty;

                if (!string.IsNullOrEmpty(searchFilter))
                {
                    types = types.Where(t =>
                        (t.ContactTypeDesc != null
                            && t.ContactTypeDesc.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                        || (t.Notes != null
                            && t.Notes.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0))
                        .ToList();
                }

                gvContactTypes.DataSource = types;
                gvContactTypes.DataBind();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error loading contact types: " + ex.Message;
            }
        }

        protected void btnContactTypeGo_Click(object sender, EventArgs e)
        {
            gvContactTypes.EditIndex = -1;
            gvContactTypes.PageIndex = 0;
            BindContactTypesGrid();
        }

        protected void btnContactTypeReset_Click(object sender, EventArgs e)
        {
            if (tbxContactTypeSearch != null)
                tbxContactTypeSearch.Text = string.Empty;
            gvContactTypes.EditIndex = -1;
            gvContactTypes.PageIndex = 0;
            BindContactTypesGrid();
        }

        protected void tbxContactTypeSearch_TextChanged(object sender, EventArgs e)
        {
            btnContactTypeGo_Click(sender, e);
        }

        protected void gvContactTypes_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvContactTypes.PageIndex = e.NewPageIndex;
            BindContactTypesGrid();
        }

        protected void gvContactTypes_Sorting(object sender, GridViewSortEventArgs e)
        {
            ViewState["ContactTypesSortExpression"] = e.SortExpression;
            BindContactTypesGrid();
        }

        protected void gvContactTypes_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvContactTypes.EditIndex = e.NewEditIndex;
            BindContactTypesGrid();
            upnlContactTypes?.Update();
        }

        protected void gvContactTypes_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvContactTypes.EditIndex = -1;
            BindContactTypesGrid();
        }

        protected void gvContactTypes_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int contactTypeId = Convert.ToInt32(gvContactTypes.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvContactTypes.Rows[e.RowIndex];

                var tbxDesc = (TextBox)row.FindControl("ContactTypeDescTextBox");
                var tbxNotes = (TextBox)row.FindControl("ContactTypeNotesTextBox");
                if (!ContactTypesRepository.HasDriverCollectionOnlyColumn())
                {
                    SetLookupStatus("Collection only could not be saved. The contact type column is missing on this database.", true);
                    return;
                }

                var contactType = new ContactType
                {
                    ContactTypeID = contactTypeId,
                    ContactTypeDesc = tbxDesc?.Text ?? string.Empty,
                    Notes = tbxNotes?.Text ?? string.Empty,
                    DriverCollectionOnly = PostedCollectionOnly(row, "cbxCtCollectionOnlyEdit", "hdnCtCollectionOnly")
                };

                new ContactTypesRepository().Update(contactType);

                gvContactTypes.EditIndex = -1;
                BindContactTypesGrid();
                upnlContactTypes?.Update();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error updating contact type: " + ex.Message;
            }
        }

        protected void gvContactTypes_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType == DataControlRowType.DataRow
                && (e.Row.RowState & DataControlRowState.Edit) != 0)
            {
                WireCollectionOnly(e.Row, "cbxCtCollectionOnlyEdit", "hdnCtCollectionOnly");
            }
            else if (e.Row.RowType == DataControlRowType.Footer)
            {
                WireCollectionOnly(e.Row, "cbxCtCollectionOnlyFooter", "hdnCtCollectionOnlyFooter");
            }
        }

        /// <summary>Keep a hidden 1/0 in step with the tick. The checkbox itself often does not post from this grid.</summary>
        private static void WireCollectionOnly(GridViewRow row, string checkId, string hiddenId)
        {
            var cbx = row.FindControl(checkId) as CheckBox;
            var hdn = row.FindControl(hiddenId) as HiddenField;
            if (cbx == null || hdn == null)
                return;
            cbx.Attributes["onclick"] =
                "var h=document.getElementById('" + hdn.ClientID + "');if(h)h.value=this.checked?'1':'0';";
        }

        /// <summary>
        /// A ticked box posts its name. This grid's edit checkbox often does not, so the hidden field (set on click) is the value that is saved.
        /// </summary>
        private bool PostedCollectionOnly(GridViewRow row, string checkId, string hiddenId)
        {
            var cbx = row?.FindControl(checkId) as CheckBox;
            if (FormPosted(cbx))
                return true;

            var hdn = row?.FindControl(hiddenId) as HiddenField;
            if (hdn != null)
            {
                string posted = Request.Form[hdn.UniqueID];
                if (posted == null)
                    posted = FormValueEnding(hdn.ID);
                if (posted != null)
                    return posted == "1" || posted.Equals("true", StringComparison.OrdinalIgnoreCase);
            }

            return cbx != null && cbx.Checked;
        }

        private bool FormPosted(Control control)
        {
            if (control == null)
                return false;
            if (Request.Form[control.UniqueID] != null)
                return true;
            return FormValueEnding(control.ID) != null;
        }

        private string FormValueEnding(string controlId)
        {
            if (string.IsNullOrEmpty(controlId) || Request?.Form == null)
                return null;
            string suffix = "$" + controlId;
            foreach (string key in Request.Form)
            {
                if (key != null && key.EndsWith(suffix, StringComparison.Ordinal))
                    return Request.Form[key];
            }
            return null;
        }

        protected void gvContactTypes_RowCreated(object sender, GridViewRowEventArgs e)
        {
            GridPager.BuildPager(gvContactTypes, e.Row);
        }

        protected void gvContactTypes_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (!e.CommandName.Equals("Insert"))
                return;
            try
            {
                if (gvContactTypes.FooterRow == null)
                    return;

                var tbxDesc = (TextBox)gvContactTypes.FooterRow.FindControl("ContactTypeDescTextBox");
                var tbxNotes = (TextBox)gvContactTypes.FooterRow.FindControl("ContactTypeNotesTextBox");

                var contactType = new ContactType
                {
                    ContactTypeDesc = tbxDesc?.Text ?? string.Empty,
                    Notes = tbxNotes?.Text ?? string.Empty,
                    DriverCollectionOnly = PostedCollectionOnly(gvContactTypes.FooterRow, "cbxCtCollectionOnlyFooter", "hdnCtCollectionOnlyFooter")
                };

                new ContactTypesRepository().Insert(contactType);
                BindContactTypesGrid();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error adding contact type: " + ex.Message;
            }
        }

        private void BindPackagingGrid()
        {
            try
            {
                var repo = new ItemPackagingsRepository();
                string sortBy = ViewState["PackagingSortExpression"] as string ?? "ItemPackagingDesc";
                var packagings = repo.GetAll(sortBy);

                string searchFilter = tbxPackagingSearch != null
                    ? tbxPackagingSearch.Text.Trim()
                    : string.Empty;
                if (!string.IsNullOrEmpty(searchFilter))
                {
                    packagings = packagings.Where(p =>
                        p.ItemPackagingDesc != null
                        && p.ItemPackagingDesc.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                        .ToList();
                }

                gvPackaging.DataSource = packagings;
                gvPackaging.DataBind();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error loading packaging: " + ex.Message, true);
            }
        }

        protected void btnPackagingGo_Click(object sender, EventArgs e)
        {
            gvPackaging.EditIndex = -1;
            gvPackaging.PageIndex = 0;
            BindPackagingGrid();
        }

        protected void btnPackagingReset_Click(object sender, EventArgs e)
        {
            if (tbxPackagingSearch != null)
                tbxPackagingSearch.Text = string.Empty;
            gvPackaging.EditIndex = -1;
            gvPackaging.PageIndex = 0;
            BindPackagingGrid();
        }

        protected void tbxPackagingSearch_TextChanged(object sender, EventArgs e)
        {
            btnPackagingGo_Click(sender, e);
        }

        private void BindInvoiceTypesGrid()
        {
            try
            {
                var repo = new InvoiceTypesRepository();
                string sortBy = ViewState["InvoiceTypesSortExpression"] as string ?? "InvoiceTypeDesc";
                var invoiceTypes = repo.GetAll(sortBy);

                // Textbox ViewState is authoritative after search (same as Items tab).
                string searchFilter = tbxInvoiceTypeSearch != null
                    ? tbxInvoiceTypeSearch.Text.Trim()
                    : string.Empty;
                if (!string.IsNullOrEmpty(searchFilter))
                {
                    invoiceTypes = invoiceTypes.Where(t =>
                        t.InvoiceTypeDesc != null
                        && t.InvoiceTypeDesc.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                        .ToList();
                }

                gvInvoiceTypes.DataSource = invoiceTypes;
                gvInvoiceTypes.DataBind();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error loading invoice types: " + ex.Message, true);
            }
        }

        protected void btnInvoiceTypeGo_Click(object sender, EventArgs e)
        {
            gvInvoiceTypes.EditIndex = -1;
            gvInvoiceTypes.PageIndex = 0;
            BindInvoiceTypesGrid();
            gvInvoiceTypesUpdatePanel?.Update();
        }

        protected void btnInvoiceTypeReset_Click(object sender, EventArgs e)
        {
            if (tbxInvoiceTypeSearch != null)
                tbxInvoiceTypeSearch.Text = string.Empty;
            gvInvoiceTypes.EditIndex = -1;
            gvInvoiceTypes.PageIndex = 0;
            BindInvoiceTypesGrid();
            gvInvoiceTypesUpdatePanel?.Update();
        }

        protected void tbxInvoiceTypeSearch_TextChanged(object sender, EventArgs e)
        {
            btnInvoiceTypeGo_Click(sender, e);
        }

        private void BindPaymentTermsGrid()
        {
            try
            {
                var repo = new PaymentTermsRepository();
                string sortBy = ViewState["PaymentTermsSortExpression"] as string ?? "PaymentTermDesc";
                var terms = repo.GetAll(sortBy);

                string searchFilter = tbxPaymentTermSearch != null
                    ? tbxPaymentTermSearch.Text.Trim()
                    : string.Empty;
                if (!string.IsNullOrEmpty(searchFilter))
                {
                    terms = terms.Where(t =>
                        t.PaymentTermDesc != null
                        && t.PaymentTermDesc.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                        .ToList();
                }

                gvPaymentTerms.DataSource = terms;
                gvPaymentTerms.DataBind();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error loading payment terms: " + ex.Message, true);
            }
        }

        protected void btnPaymentTermGo_Click(object sender, EventArgs e)
        {
            gvPaymentTerms.EditIndex = -1;
            gvPaymentTerms.PageIndex = 0;
            BindPaymentTermsGrid();
        }

        protected void btnPaymentTermReset_Click(object sender, EventArgs e)
        {
            if (tbxPaymentTermSearch != null)
                tbxPaymentTermSearch.Text = string.Empty;
            gvPaymentTerms.EditIndex = -1;
            gvPaymentTerms.PageIndex = 0;
            BindPaymentTermsGrid();
        }

        protected void tbxPaymentTermSearch_TextChanged(object sender, EventArgs e)
        {
            btnPaymentTermGo_Click(sender, e);
        }

        private void BindPriceLevelsGrid()
        {
            try
            {
                var repo = new PriceLevelsRepository();
                string sortBy = ViewState["PriceLevelsSortExpression"] as string ?? "PriceLevelDesc";
                var levels = repo.GetAll(sortBy);

                string searchFilter = tbxPriceLevelSearch != null
                    ? tbxPriceLevelSearch.Text.Trim()
                    : string.Empty;
                if (!string.IsNullOrEmpty(searchFilter))
                {
                    levels = levels.Where(l =>
                        l.PriceLevelDesc != null
                        && l.PriceLevelDesc.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                        .ToList();
                }

                gvPriceLevels.DataSource = levels;
                gvPriceLevels.DataBind();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error loading price levels: " + ex.Message, true);
            }
        }

        protected void btnPriceLevelGo_Click(object sender, EventArgs e)
        {
            gvPriceLevels.EditIndex = -1;
            gvPriceLevels.PageIndex = 0;
            BindPriceLevelsGrid();
        }

        protected void btnPriceLevelReset_Click(object sender, EventArgs e)
        {
            if (tbxPriceLevelSearch != null)
                tbxPriceLevelSearch.Text = string.Empty;
            gvPriceLevels.EditIndex = -1;
            gvPriceLevels.PageIndex = 0;
            BindPriceLevelsGrid();
        }

        protected void tbxPriceLevelSearch_TextChanged(object sender, EventArgs e)
        {
            btnPriceLevelGo_Click(sender, e);
        }

        protected void gvPeople_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvPeople.PageIndex = e.NewPageIndex;
            BindPeopleGrid();
        }

        protected void gvPeople_Sorting(object sender, GridViewSortEventArgs e)
        {
            ViewState["PeopleSortExpression"] = e.SortExpression;
            BindPeopleGrid();
        }

        protected void gvEquipment_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvEquipment.PageIndex = e.NewPageIndex;
            BindEquipmentGrid();
        }

        protected void gvEquipment_Sorting(object sender, GridViewSortEventArgs e)
        {
            ViewState["EquipTypesSortExpression"] = e.SortExpression;
            BindEquipmentGrid();
        }

        protected void gvEquipment_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvEquipment.EditIndex = e.NewEditIndex;
            BindEquipmentGrid();
        }

        protected void gvEquipment_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvEquipment.EditIndex = -1;
            BindEquipmentGrid();
        }

        protected void gvEquipment_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int equipTypeId = Convert.ToInt32(gvEquipment.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvEquipment.Rows[e.RowIndex];

                var tbxName = (TextBox)row.FindControl("EquipTypeNameTextBox");
                var tbxDesc = (TextBox)row.FindControl("EquipTypeDescTextBox");

                var equipType = new EquipType
                {
                    EquipTypeID = equipTypeId,
                    EquipTypeName = tbxName?.Text ?? "",
                    EquipTypeDescription = tbxDesc?.Text ?? ""
                };

                var repo = new EquipTypesRepository();
                repo.Update(equipType);

                gvEquipment.EditIndex = -1;
                BindEquipmentGrid();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error updating equipment type: " + ex.Message;
            }
        }

        protected void gvPackaging_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvPackaging.PageIndex = e.NewPageIndex;
            BindPackagingGrid();
        }

        protected void gvPackaging_Sorting(object sender, GridViewSortEventArgs e)
        {
            ViewState["PackagingSortExpression"] = e.SortExpression;
            BindPackagingGrid();
        }

        protected void gvPackaging_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvPackaging.EditIndex = e.NewEditIndex;
            BindPackagingGrid();
            if (upnlPackaging != null)
                upnlPackaging.Update();
        }

        protected void gvPackaging_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvPackaging.EditIndex = -1;
            BindPackagingGrid();
        }

        protected void gvPackaging_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int packagingId = Convert.ToInt32(gvPackaging.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvPackaging.Rows[e.RowIndex];

                var tbxDesc = (TextBox)row.FindControl("TextBoxDescription");
                var tbxNotes = (TextBox)row.FindControl("TextBoxAdditionalNotes");
                var tbxBGColour = (TextBox)row.FindControl("TextBoxBGColour");
                var tbxColour = (TextBox)row.FindControl("TextBoxColour");
                var tbxSymbol = (TextBox)row.FindControl("TextBoxSymbol");

                if (!TryNormalizeHexColour(tbxBGColour?.Text, out string bgColour)
                    || !TryNormalizeHexColour(tbxColour?.Text, out string colour))
                {
                    e.Cancel = true;
                    SetLookupStatus("Colours must be hex values like #FF0000 (or leave blank).", true);
                    return;
                }

                var packaging = new ItemPackaging
                {
                    ItemPackagingID = packagingId,
                    ItemPackagingDesc = tbxDesc?.Text ?? "",
                    AdditionalNotes = tbxNotes?.Text ?? "",
                    BGColour = bgColour,
                    Colour = string.IsNullOrEmpty(colour) ? null : colour,
                    Symbol = tbxSymbol?.Text ?? ""
                };

                var repo = new ItemPackagingsRepository();
                repo.Update(packaging);

                gvPackaging.EditIndex = -1;
                BindPackagingGrid();
                SetLookupStatus("Packaging updated.", false);
            }
            catch (Exception ex)
            {
                e.Cancel = true;
                SetLookupStatus("Error updating packaging: " + ex.Message, true);
                AppLogger.WriteLog(SystemConstants.LogTypes.System,
                    "Lookups packaging update failed: " + ex.Message);
            }
        }

        /// <summary>
        /// HTML hex for packaging colours (#RRGGBB) — DeliverySheet applies BGColour
        /// directly as background-color on item spans.
        /// Blank input → empty string (valid). Invalid input → false.
        /// </summary>
        private static bool TryNormalizeHexColour(string text, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(text))
                return true;

            string value = text.Trim().TrimStart('#').Trim();
            if (value.Length == 0)
                return true;

            // Legacy Access RGB int stored as digits (e.g. 16711680) → #RRGGBB
            if (int.TryParse(value, out int rgbInt) && value.All(char.IsDigit))
            {
                normalized = "#" + (rgbInt & 0xFFFFFF).ToString("X6");
                return true;
            }

            if (value.Length == 3)
            {
                // #RGB → #RRGGBB
                value = string.Concat(value[0], value[0], value[1], value[1], value[2], value[2]);
            }
            else if (value.Length == 8)
            {
                // Strip leading alpha if present (AARRGGBB → RRGGBB)
                value = value.Substring(2);
            }

            if (value.Length != 6)
                return false;

            foreach (char c in value)
            {
                bool hexDigit = (c >= '0' && c <= '9')
                    || (c >= 'a' && c <= 'f')
                    || (c >= 'A' && c <= 'F');
                if (!hexDigit)
                    return false;
            }

            normalized = "#" + value.ToUpperInvariant();
            return true;
        }

        private static string NormalizeHexColour(string text)
        {
            return TryNormalizeHexColour(text, out string normalized) ? normalized : string.Empty;
        }

        private static bool IsBlankOrHex(string text)
        {
            return TryNormalizeHexColour(text, out _);
        }

        protected void gvInvoiceTypes_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvInvoiceTypes.PageIndex = e.NewPageIndex;
            gvInvoiceTypes.EditIndex = -1;
            BindInvoiceTypesGrid();
            gvInvoiceTypesUpdatePanel?.Update();
        }

        protected void gvInvoiceTypes_Sorting(object sender, GridViewSortEventArgs e)
        {
            ViewState["InvoiceTypesSortExpression"] = e.SortExpression;
            gvInvoiceTypes.EditIndex = -1;
            BindInvoiceTypesGrid();
            gvInvoiceTypesUpdatePanel?.Update();
        }

        protected void gvInvoiceTypes_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvInvoiceTypes.EditIndex = e.NewEditIndex;
            BindInvoiceTypesGrid();
            gvInvoiceTypesUpdatePanel?.Update();
        }

        protected void gvInvoiceTypes_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvInvoiceTypes.EditIndex = -1;
            BindInvoiceTypesGrid();
            gvInvoiceTypesUpdatePanel?.Update();
        }

        protected void gvInvoiceTypes_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int invoiceTypeId = Convert.ToInt32(gvInvoiceTypes.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvInvoiceTypes.Rows[e.RowIndex];

                var tbxDesc = (TextBox)row.FindControl("InvoiceTypeDescTextBox");
                var cbxEnabled = (CheckBox)row.FindControl("EnabledCheckBox");
                var tbxNotes = (TextBox)row.FindControl("NotesTextBox");
                var tbxPillLabel = (TextBox)row.FindControl("PillLabelTextBox");
                var tbxPillColour = (TextBox)row.FindControl("PillColourTextBox");
                var tbxPillIcon = (TextBox)row.FindControl("PillIconTextBox");

                if (!OrderFlagPill.IsValidColour(tbxPillColour?.Text))
                {
                    SetLookupStatus("Pill colour must be #rgb, #rrggbb or a colour name (e.g. purple).", true);
                    gvInvoiceTypesUpdatePanel?.Update();
                    return;
                }

                var invoiceType = new InvoiceType
                {
                    InvoiceTypeID = invoiceTypeId,
                    InvoiceTypeDesc = tbxDesc?.Text ?? "",
                    Enabled = cbxEnabled != null && cbxEnabled.Checked,
                    Notes = tbxNotes?.Text ?? "",
                    PillLabel = tbxPillLabel?.Text?.Trim(),
                    PillColour = tbxPillColour?.Text?.Trim(),
                    PillIcon = tbxPillIcon?.Text?.Trim()
                };

                var repo = new InvoiceTypesRepository();
                repo.Update(invoiceType);

                gvInvoiceTypes.EditIndex = -1;
                BindInvoiceTypesGrid();
                SetLookupStatus("Invoice type updated.", false);
                gvInvoiceTypesUpdatePanel?.Update();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error updating invoice type: " + ex.Message, true);
                gvInvoiceTypesUpdatePanel?.Update();
            }
        }

        protected void gvInvoiceTypes_RowDeleting(object sender, GridViewDeleteEventArgs e)
        {
            try
            {
                int invoiceTypeID = Convert.ToInt32(gvInvoiceTypes.DataKeys[e.RowIndex].Value);
                new InvoiceTypesRepository().Delete(invoiceTypeID);
                gvInvoiceTypes.EditIndex = -1;
                BindInvoiceTypesGrid();
                SetLookupStatus("Invoice type deleted.", false);
                gvInvoiceTypesUpdatePanel?.Update();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error deleting invoice type: " + ex.Message, true);
                gvInvoiceTypesUpdatePanel?.Update();
            }
        }

        protected void gvInvoiceTypes_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow && e.Row.RowType != DataControlRowType.Footer)
                return;

            // TabContainer + nested UpdatePanel: full postback for row actions so
            // edit after search refreshes reliably (same approach as Items / Repair Statuses).
            var sm = ScriptManager.GetCurrent(Page);
            if (sm == null)
                return;

            foreach (string id in new[] { "btnInvUpdate", "btnInvCancel", "btnInvEdit", "btnInvDelete", "btnInvAdd" })
            {
                Control btn = e.Row.FindControl(id);
                if (btn != null)
                    sm.RegisterPostBackControl(btn);
            }
        }

        protected void gvPaymentTerms_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvPaymentTerms.PageIndex = e.NewPageIndex;
            BindPaymentTermsGrid();
        }

        protected void gvPaymentTerms_Sorting(object sender, GridViewSortEventArgs e)
        {
            ViewState["PaymentTermsSortExpression"] = e.SortExpression;
            BindPaymentTermsGrid();
        }

        protected void gvPaymentTerms_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvPaymentTerms.EditIndex = e.NewEditIndex;
            BindPaymentTermsGrid();
        }

        protected void gvPaymentTerms_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvPaymentTerms.EditIndex = -1;
            BindPaymentTermsGrid();
        }

        protected void gvPaymentTerms_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int paymentTermId = Convert.ToInt32(gvPaymentTerms.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvPaymentTerms.Rows[e.RowIndex];

                var tbxDesc = (TextBox)row.FindControl("PaymentTermDescTextBox");
                var tbxPaymentDays = (TextBox)row.FindControl("PaymentDaysTextBox");
                var tbxDayOfMonth = (TextBox)row.FindControl("DayOfMonthTextBox");
                var cbxUseDays = (CheckBox)row.FindControl("UseDaysCheckBox");
                var cbxEnabled = (CheckBox)row.FindControl("EnabledCheckBox");
                var tbxNotes = (TextBox)row.FindControl("NotesTextBox");

                var paymentTerm = new PaymentTerm
                {
                    PaymentTermID = paymentTermId,
                    PaymentTermDesc = tbxDesc?.Text ?? "",
                    PaymentDays = tbxPaymentDays != null && !string.IsNullOrEmpty(tbxPaymentDays.Text) ? (int?)Convert.ToInt32(tbxPaymentDays.Text) : null,
                    DayOfMonth = tbxDayOfMonth != null && !string.IsNullOrEmpty(tbxDayOfMonth.Text) ? (byte?)Convert.ToByte(tbxDayOfMonth.Text) : null,
                    UseDays = cbxUseDays != null && cbxUseDays.Checked,
                    Enabled = cbxEnabled == null || cbxEnabled.Checked,
                    Notes = tbxNotes?.Text ?? ""
                };

                var repo = new PaymentTermsRepository();
                repo.Update(paymentTerm);

                gvPaymentTerms.EditIndex = -1;
                BindPaymentTermsGrid();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error updating payment term: " + ex.Message;
            }
        }

        protected void gvPriceLevels_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvPriceLevels.PageIndex = e.NewPageIndex;
            BindPriceLevelsGrid();
        }

        protected void gvPriceLevels_Sorting(object sender, GridViewSortEventArgs e)
        {
            ViewState["PriceLevelsSortExpression"] = e.SortExpression;
            BindPriceLevelsGrid();
        }

        protected void gvPriceLevels_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvPriceLevels.EditIndex = e.NewEditIndex;
            BindPriceLevelsGrid();
        }

        protected void gvPriceLevels_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvPriceLevels.EditIndex = -1;
            BindPriceLevelsGrid();
        }

        protected void gvPriceLevels_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int priceLevelId = Convert.ToInt32(gvPriceLevels.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvPriceLevels.Rows[e.RowIndex];

                var tbxDesc = (TextBox)row.FindControl("PriceLevelDescTextBox");
                var tbxFactor = (TextBox)row.FindControl("PricingFactorTextBox");
                var cbxEnabled = (CheckBox)row.FindControl("EnabledCheckBox");
                var tbxNotes = (TextBox)row.FindControl("NotesTextBox");

                var priceLevel = new PriceLevel
                {
                    PriceLevelID = priceLevelId,
                    PriceLevelDesc = tbxDesc?.Text ?? "",
                    PricingFactor = tbxFactor != null && !string.IsNullOrEmpty(tbxFactor.Text) ? Convert.ToDouble(tbxFactor.Text) : 1.0,
                    Enabled = cbxEnabled != null && cbxEnabled.Checked,
                    Notes = tbxNotes?.Text ?? ""
                };

                var repo = new PriceLevelsRepository();
                repo.Update(priceLevel);

                gvPriceLevels.EditIndex = -1;
                BindPriceLevelsGrid();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error updating price level: " + ex.Message;
            }
        }

        private void BindRepairStatusesGrid(bool forceRefresh = false)
        {
            try
            {
                List<RepairStatus> statuses;
                
                // If we're in edit mode and not forcing refresh, reuse cached data to maintain row position
                if (!forceRefresh && gvRepairStatuses.EditIndex >= 0 && Session["RepairStatusesGridData"] != null)
                {
                    statuses = (List<RepairStatus>)Session["RepairStatusesGridData"];
                }
                else
                {
                    var repo = new RepairStatusesRepository();
                    string sortBy = ViewState["RepairStatusesSortExpression"] as string ?? "SortOrder";
                    statuses = repo.GetAll(sortBy);

                    string searchFilter = tbxRepairStatusSearch != null
                        ? tbxRepairStatusSearch.Text.Trim()
                        : string.Empty;
                    if (!string.IsNullOrEmpty(searchFilter))
                    {
                        statuses = statuses.Where(s =>
                            (s.RepairStatusDesc != null
                                && s.RepairStatusDesc.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                            || (s.StatusNote != null
                                && s.StatusNote.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0))
                            .ToList();
                    }
                    
                    // Cache the data for edit operations
                    Session["RepairStatusesGridData"] = statuses;
                }
                
                gvRepairStatuses.DataSource = statuses;
                gvRepairStatuses.DataBind();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error loading repair statuses: " + ex.Message, true);
            }
        }

        protected void btnRepairStatusGo_Click(object sender, EventArgs e)
        {
            gvRepairStatuses.EditIndex = -1;
            gvRepairStatuses.PageIndex = 0;
            BindRepairStatusesGrid(forceRefresh: true);
            upnlRepairStatuses?.Update();
        }

        protected void btnRepairStatusReset_Click(object sender, EventArgs e)
        {
            if (tbxRepairStatusSearch != null)
                tbxRepairStatusSearch.Text = string.Empty;
            gvRepairStatuses.EditIndex = -1;
            gvRepairStatuses.PageIndex = 0;
            BindRepairStatusesGrid(forceRefresh: true);
            upnlRepairStatuses?.Update();
        }

        protected void tbxRepairStatusSearch_TextChanged(object sender, EventArgs e)
        {
            btnRepairStatusGo_Click(sender, e);
        }

        private int ExecNonQuery(string sql, List<TrackerSQL.Classes.DBParameter> parameters)
        {
            using (var db = new TrackerSQL.Classes.TrackerSQLDb())
            {
                return db.ExecuteNonQuery(sql, parameters);
            }
        }

        protected void gvRepairStatuses_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvRepairStatuses.PageIndex = e.NewPageIndex;
            gvRepairStatuses.EditIndex = -1; // Exit edit mode when changing pages
            BindRepairStatusesGrid(forceRefresh: true);
            upnlRepairStatuses?.Update();
        }

        protected void gvRepairStatuses_Sorting(object sender, GridViewSortEventArgs e)
        {
            ViewState["RepairStatusesSortExpression"] = e.SortExpression;
            gvRepairStatuses.EditIndex = -1; // Exit edit mode when sorting
            BindRepairStatusesGrid(forceRefresh: true);
            upnlRepairStatuses?.Update();
        }

        protected void gvRepairStatuses_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvRepairStatuses.EditIndex = e.NewEditIndex;
            BindRepairStatusesGrid();
            upnlRepairStatuses?.Update();
        }

        protected void gvRepairStatuses_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvRepairStatuses.EditIndex = -1;
            // Force refresh when canceling to ensure clean state
            BindRepairStatusesGrid(forceRefresh: true);
            upnlRepairStatuses?.Update();
        }

        protected void gvRepairStatuses_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int id = Convert.ToInt32(gvRepairStatuses.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvRepairStatuses.Rows[e.RowIndex];

                var tbxStatusDesc = (TextBox)row.FindControl("tbxStatusDesc");
                var tbxStatusNote = (TextBox)row.FindControl("tbxStatusNote");
                var cbxEmailContact = (CheckBox)row.FindControl("cbxEmailContact");
                var tbxSortOrder = (TextBox)row.FindControl("tbxSortOrder");

                int sortOrder = 0;
                if (tbxSortOrder != null)
                    int.TryParse(tbxSortOrder.Text, out sortOrder);

                var status = new RepairStatus
                {
                    RepairStatusID = id,
                    RepairStatusDesc = tbxStatusDesc != null ? tbxStatusDesc.Text : string.Empty,
                    EmailContact = cbxEmailContact != null && cbxEmailContact.Checked,
                    SortOrder = sortOrder,
                    StatusNote = tbxStatusNote != null ? tbxStatusNote.Text : string.Empty
                };

                var sql = "UPDATE RepairStatusesTbl SET RepairStatusDesc=@d, EmailContact=@e, SortOrder=@s, StatusNote=@n WHERE RepairStatusID=@id";
                var p = new List<TrackerSQL.Classes.DBParameter>
                {
                    new TrackerSQL.Classes.DBParameter { ParamName = "@d", DataDbType = System.Data.DbType.String, DataValue = status.RepairStatusDesc },
                    new TrackerSQL.Classes.DBParameter { ParamName = "@e", DataDbType = System.Data.DbType.Boolean, DataValue = status.EmailContact ?? false },
                    new TrackerSQL.Classes.DBParameter { ParamName = "@s", DataDbType = System.Data.DbType.Int32, DataValue = status.SortOrder ?? 0 },
                    new TrackerSQL.Classes.DBParameter { ParamName = "@n", DataDbType = System.Data.DbType.String, DataValue = status.StatusNote ?? string.Empty },
                    new TrackerSQL.Classes.DBParameter { ParamName = "@id", DataDbType = System.Data.DbType.Int32, DataValue = status.RepairStatusID },
                };
                ExecNonQuery(sql, p);

                gvRepairStatuses.EditIndex = -1;
                // Force refresh after update to get latest data from database
                BindRepairStatusesGrid(forceRefresh: true);
                SetLookupStatus("Repair status updated.", false);
                upnlRepairStatuses?.Update();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Update failed: " + ex.Message, true);
            }
        }

        protected void gvRepairStatuses_RowDeleting(object sender, GridViewDeleteEventArgs e)
        {
            try
            {
                int id = Convert.ToInt32(gvRepairStatuses.DataKeys[e.RowIndex].Value);
                var sql = "DELETE FROM RepairStatusesTbl WHERE RepairStatusID=@id";
                var p = new List<TrackerSQL.Classes.DBParameter>
                {
                    new TrackerSQL.Classes.DBParameter { ParamName = "@id", DataDbType = System.Data.DbType.Int32, DataValue = id }
                };
                ExecNonQuery(sql, p);
                // Force refresh after delete to update the list
                BindRepairStatusesGrid(forceRefresh: true);
                SetLookupStatus("Repair status deleted.", false);
                upnlRepairStatuses?.Update();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Delete failed: " + ex.Message, true);
            }
        }

        protected void gvRepairStatuses_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (!string.Equals(e.CommandName, "Insert", StringComparison.OrdinalIgnoreCase))
                return;

            try
            {
                var tbxStatusDesc = (TextBox)gvRepairStatuses.FooterRow.FindControl("tbxStatusDescFooter");
                var tbxStatusNote = (TextBox)gvRepairStatuses.FooterRow.FindControl("tbxStatusNoteFooter");
                var cbxEmailContact = (CheckBox)gvRepairStatuses.FooterRow.FindControl("cbxEmailContactFooter");
                var tbxSortOrder = (TextBox)gvRepairStatuses.FooterRow.FindControl("tbxSortOrderFooter");

                int sortOrder = 0;
                if (tbxSortOrder != null)
                    int.TryParse(tbxSortOrder.Text, out sortOrder);

                var status = new RepairStatus
                {
                    RepairStatusDesc = tbxStatusDesc != null ? tbxStatusDesc.Text : string.Empty,
                    StatusNote = tbxStatusNote != null ? tbxStatusNote.Text : string.Empty,
                    EmailContact = cbxEmailContact != null && cbxEmailContact.Checked,
                    SortOrder = sortOrder
                };

                var sql = "INSERT INTO RepairStatusesTbl (RepairStatusDesc, EmailContact, SortOrder, StatusNote) VALUES (@d, @e, @s, @n)";
                var p = new List<TrackerSQL.Classes.DBParameter>
                {
                    new TrackerSQL.Classes.DBParameter { ParamName = "@d", DataDbType = System.Data.DbType.String, DataValue = status.RepairStatusDesc },
                    new TrackerSQL.Classes.DBParameter { ParamName = "@e", DataDbType = System.Data.DbType.Boolean, DataValue = status.EmailContact ?? false },
                    new TrackerSQL.Classes.DBParameter { ParamName = "@s", DataDbType = System.Data.DbType.Int32, DataValue = status.SortOrder ?? 0 },
                    new TrackerSQL.Classes.DBParameter { ParamName = "@n", DataDbType = System.Data.DbType.String, DataValue = status.StatusNote ?? string.Empty }
                };
                ExecNonQuery(sql, p);
                // Force refresh after insert to get new record from database
                BindRepairStatusesGrid(forceRefresh: true);
                SetLookupStatus("Repair status added.", false);
                upnlRepairStatuses?.Update();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Insert failed: " + ex.Message, true);
            }
        }

        protected void gvRepairStatuses_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow && e.Row.RowType != DataControlRowType.Footer)
                return;

            // TabContainer + nested UpdatePanel: force full postback for row actions so
            // edit/search/update reliably refresh (same approach as Packaging).
            var sm = ScriptManager.GetCurrent(Page);
            if (sm == null)
                return;

            foreach (string id in new[] { "btnUpdate", "btnCancel", "btnEdit", "btnDelete", "btnAdd" })
            {
                Control btn = e.Row.FindControl(id);
                if (btn != null)
                    sm.RegisterPostBackControl(btn);
            }
        }

        protected void gvItems_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (!e.CommandName.Equals("AddItem"))
                return;
            try
            {
                TextBox control1 = (TextBox)this.gvItems.FooterRow.FindControl("tbxItem");
                TextBox control2 = (TextBox)this.gvItems.FooterRow.FindControl("tbxSKU");
                CheckBox control3 = (CheckBox)this.gvItems.FooterRow.FindControl("cbxItemEnabled");
                TextBox control4 = (TextBox)this.gvItems.FooterRow.FindControl("tbxItemCharacteristics");
                TextBox control5 = (TextBox)this.gvItems.FooterRow.FindControl("tbxItemDetail");
                DropDownList control6 = (DropDownList)this.gvItems.FooterRow.FindControl("ddlServiceType");
                DropDownList control7 = (DropDownList)this.gvItems.FooterRow.FindControl("ddlReplacement");
                TextBox control8 = (TextBox)this.gvItems.FooterRow.FindControl("tbxItemShortName");
                DropDownList ddlSortOrder = (DropDownList)this.gvItems.FooterRow.FindControl("ddlSortOrder");
                TextBox control10 = (TextBox)this.gvItems.FooterRow.FindControl("tbxUnitsPerQty");
                DropDownList control11 = (DropDownList)this.gvItems.FooterRow.FindControl("ddlUnits");
                
                // Use Repository Pattern instead of SqlDataSource
                int sortOrder = 1;
                if (ddlSortOrder != null)
                    int.TryParse(ddlSortOrder.SelectedValue, out sortOrder);
                var newItem = new Item
                {
                    ItemDesc = control1.Text,
                    SKU = control2.Text,
                    ItemEnabled = control3.Checked,
                    ItemsCharacteritics = control4.Text,
                    ItemDetail = control5.Text,
                    ItemServiceTypeID = OptionalFkId(control6?.SelectedValue),
                    ReplacementItemID = OptionalFkId(control7?.SelectedValue),
                    ItemShortName = control8.Text,
                    SortOrder = sortOrder,
                    UnitsPerQty = Convert.ToDouble(control10.Text),
                    ItemUnitID = OptionalFkId(control11?.SelectedValue)
                };
                
                var repo = new ItemsRepository();
                repo.Insert(newItem);
                
                BindItemsGrid(); // Refresh grid
            }
            catch (Exception ex)
            {
                this.lblStatus.Text = "Error adding record: " + ex.Message;
            }
        }

        // Items Grid - Paging Event Handler
        protected void gvItems_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvItems.PageIndex = e.NewPageIndex;
            gvItems.EditIndex = -1; // Exit edit mode when changing pages
            BindItemsGrid(forceRefresh: true);
            upnlItems?.Update();
        }

        /// <summary>App-standard pager (Previous / squares / Next) — see Classes/GridPager.cs.</summary>
        protected void gvItems_RowCreated(object sender, GridViewRowEventArgs e)
        {
            GridPager.BuildPager(gvItems, e.Row);
        }

        protected void gvPeople_RowCreated(object sender, GridViewRowEventArgs e)
        {
            GridPager.BuildPager(gvPeople, e.Row);
        }

        protected void gvEquipment_RowCreated(object sender, GridViewRowEventArgs e)
        {
            GridPager.BuildPager(gvEquipment, e.Row);
        }

        protected void gvAreas_RowCreated(object sender, GridViewRowEventArgs e)
        {
            GridPager.BuildPager(gvAreas, e.Row);
        }

        protected void gvPackaging_RowCreated(object sender, GridViewRowEventArgs e)
        {
            GridPager.BuildPager(gvPackaging, e.Row);
        }

        protected void gvRepairStatuses_RowCreated(object sender, GridViewRowEventArgs e)
        {
            GridPager.BuildPager(gvRepairStatuses, e.Row);
        }

        private void BindAltAddressKindsGrid()
        {
            try
            {
                var repo = new AltAddressKindsRepository();
                List<AltAddressKind> rows = repo.GetAll();
                if (rows.Count == 0)
                    rows.Add(new AltAddressKind { KindCode = string.Empty, KindName = string.Empty, CountsTowardTracking = true, Enabled = true });
                gvAltAddressKinds.DataSource = rows;
                gvAltAddressKinds.DataBind();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Could not load alt address types: " + ex.Message, true);
            }
        }

        protected void gvAltAddressKinds_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvAltAddressKinds.EditIndex = e.NewEditIndex;
            BindAltAddressKindsGrid();
            upnlAltAddressKinds?.Update();
        }

        protected void gvAltAddressKinds_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvAltAddressKinds.EditIndex = -1;
            BindAltAddressKindsGrid();
            upnlAltAddressKinds?.Update();
        }

        protected void gvAltAddressKinds_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int id = Convert.ToInt32(gvAltAddressKinds.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvAltAddressKinds.Rows[e.RowIndex];
                AltAddressKind kind = ReadAltAddressKindFromRow(row, footer: false);
                kind.AltAddressKindID = id;
                if (!ValidateAltAddressKind(kind, out string error))
                {
                    SetLookupStatus(error, true);
                    return;
                }
                new AltAddressKindsRepository().Update(kind);
                AlternativeAddressKind.ResetCache();
                gvAltAddressKinds.EditIndex = -1;
                BindAltAddressKindsGrid();
                SetLookupStatus("Alternative address type updated.", false);
                upnlAltAddressKinds?.Update();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Update failed: " + ex.Message, true);
            }
        }

        protected void gvAltAddressKinds_RowDeleting(object sender, GridViewDeleteEventArgs e)
        {
            try
            {
                int id = Convert.ToInt32(gvAltAddressKinds.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvAltAddressKinds.Rows[e.RowIndex];
                var lblCode = row.FindControl("lblKindCode") as Label;
                string code = lblCode?.Text;
                var repo = new AltAddressKindsRepository();
                int used = repo.CountAddressesUsing(code);
                if (used > 0)
                {
                    SetLookupStatus("Cannot delete — " + used + " alternative address(es) still use this type. Disable it instead.", true);
                    return;
                }
                repo.Delete(id);
                AlternativeAddressKind.ResetCache();
                BindAltAddressKindsGrid();
                SetLookupStatus("Alternative address type deleted.", false);
                upnlAltAddressKinds?.Update();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Delete failed: " + ex.Message, true);
            }
        }

        protected void gvAltAddressKinds_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (!string.Equals(e.CommandName, "Insert", StringComparison.OrdinalIgnoreCase))
                return;
            try
            {
                AltAddressKind kind = ReadAltAddressKindFromRow(gvAltAddressKinds.FooterRow, footer: true);
                if (!ValidateAltAddressKind(kind, out string error))
                {
                    SetLookupStatus(error, true);
                    return;
                }
                new AltAddressKindsRepository().Insert(kind);
                AlternativeAddressKind.ResetCache();
                BindAltAddressKindsGrid();
                SetLookupStatus("Alternative address type added.", false);
                upnlAltAddressKinds?.Update();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Insert failed: " + ex.Message, true);
            }
        }

        protected void gvAltAddressKinds_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow && e.Row.RowType != DataControlRowType.Footer)
                return;
            var sm = ScriptManager.GetCurrent(Page);
            if (sm == null)
                return;
            foreach (string id in new[] { "btnUpdate", "btnCancel", "btnEdit", "btnDelete", "btnAdd" })
            {
                Control btn = e.Row.FindControl(id);
                if (btn != null)
                    sm.RegisterPostBackControl(btn);
            }
        }

        protected void gvAltAddressKinds_RowCreated(object sender, GridViewRowEventArgs e)
        {
            GridPager.BuildPager(gvAltAddressKinds, e.Row);
        }

        private static AltAddressKind ReadAltAddressKindFromRow(GridViewRow row, bool footer)
        {
            string suffix = footer ? "Footer" : string.Empty;
            var tbxCode = row.FindControl("tbxKindCode" + suffix) as TextBox;
            var tbxName = row.FindControl("tbxKindName" + suffix) as TextBox;
            var cbxTrack = row.FindControl("cbxCountsTowardTracking" + suffix) as CheckBox;
            var tbxSort = row.FindControl("tbxSortOrder" + suffix) as TextBox;
            var cbxOn = row.FindControl("cbxEnabled" + suffix) as CheckBox;
            int sort = 0;
            if (tbxSort != null)
                int.TryParse(tbxSort.Text, out sort);
            string name = tbxName?.Text?.Trim() ?? string.Empty;
            string code = SanitizeAltAddressKindCode(tbxCode?.Text, name);
            return new AltAddressKind
            {
                KindCode = code,
                KindName = name,
                CountsTowardTracking = cbxTrack == null || cbxTrack.Checked,
                SortOrder = sort,
                Enabled = cbxOn == null || cbxOn.Checked
            };
        }

        private static string SanitizeAltAddressKindCode(string code, string name)
        {
            string raw = (code ?? string.Empty).Trim();
            if (raw.Length == 0)
                raw = name ?? string.Empty;
            var chars = new List<char>();
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c))
                    chars.Add(c);
                if (chars.Count >= 20)
                    break;
            }
            return new string(chars.ToArray());
        }

        private static bool ValidateAltAddressKind(AltAddressKind kind, out string error)
        {
            error = null;
            if (kind == null || string.IsNullOrWhiteSpace(kind.KindName))
            {
                error = "Enter a type name.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(kind.KindCode))
            {
                error = "Enter a short code (letters/digits), e.g. Home.";
                return false;
            }
            return true;
        }

        private void BindSortOrdersGrid()
        {
            try
            {
                var list = GetSortOrdersRepo().GetAll("SortValue") ?? new List<ItemSortOrder>();
                gvSortOrders.DataSource = list;
                gvSortOrders.DataBind();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error loading sort orders: " + ex.Message, true);
            }
        }

        protected void gvSortOrders_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvSortOrders.EditIndex = e.NewEditIndex;
            BindSortOrdersGrid();
            upnlSortOrders?.Update();
        }

        protected void gvSortOrders_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvSortOrders.EditIndex = -1;
            BindSortOrdersGrid();
            upnlSortOrders?.Update();
        }

        protected void gvSortOrders_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int id = Convert.ToInt32(gvSortOrders.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvSortOrders.Rows[e.RowIndex];
                var tbxVal = (TextBox)row.FindControl("tbxSortValue");
                var tbxDesc = (TextBox)row.FindControl("tbxSortDesc");
                var cbx = (CheckBox)row.FindControl("cbxSortEnabled");
                int sortValue;
                int.TryParse(tbxVal != null ? tbxVal.Text : "0", out sortValue);
                GetSortOrdersRepo().Update(new ItemSortOrder
                {
                    SortOrderID = id,
                    SortValue = sortValue,
                    SortOrderDesc = tbxDesc != null ? tbxDesc.Text.Trim() : string.Empty,
                    IsEnabled = cbx != null && cbx.Checked
                });
                gvSortOrders.EditIndex = -1;
                BindSortOrdersGrid();
                upnlSortOrders?.Update();
                SetLookupStatus("Sort order saved.", false);
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error updating sort order: " + ex.Message, true);
            }
        }

        protected void gvSortOrders_RowDeleting(object sender, GridViewDeleteEventArgs e)
        {
            try
            {
                int id = Convert.ToInt32(gvSortOrders.DataKeys[e.RowIndex].Value);
                GetSortOrdersRepo().Delete(id);
                gvSortOrders.EditIndex = -1;
                BindSortOrdersGrid();
                upnlSortOrders?.Update();
                SetLookupStatus("Sort order deleted.", false);
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error deleting sort order: " + ex.Message, true);
            }
        }

        protected void gvSortOrders_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow && e.Row.RowType != DataControlRowType.Footer)
                return;
            var sm = ScriptManager.GetCurrent(Page);
            if (sm == null)
                return;
            foreach (string id in new[] { "btnSoUpdate", "btnSoCancel", "btnSoEdit", "btnSoDelete", "btnSoAdd" })
            {
                Control btn = e.Row.FindControl(id);
                if (btn != null)
                    sm.RegisterPostBackControl(btn);
            }
        }

        protected void gvSortOrders_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (!string.Equals(e.CommandName, "AddItem", StringComparison.Ordinal))
                return;
            try
            {
                if (gvSortOrders.FooterRow == null)
                    return;
                var tbxVal = (TextBox)gvSortOrders.FooterRow.FindControl("tbxSortValueFooter");
                var tbxDesc = (TextBox)gvSortOrders.FooterRow.FindControl("tbxSortDescFooter");
                var cbx = (CheckBox)gvSortOrders.FooterRow.FindControl("cbxSortEnabledFooter");
                int sortValue;
                if (tbxVal == null || !int.TryParse(tbxVal.Text, out sortValue))
                {
                    SetLookupStatus("Enter a numeric sort value.", true);
                    return;
                }
                GetSortOrdersRepo().Insert(new ItemSortOrder
                {
                    SortValue = sortValue,
                    SortOrderDesc = tbxDesc != null ? tbxDesc.Text.Trim() : string.Empty,
                    IsEnabled = cbx == null || cbx.Checked
                });
                gvSortOrders.EditIndex = -1;
                BindSortOrdersGrid();
                upnlSortOrders?.Update();
                SetLookupStatus("Sort order added.", false);
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error adding sort order: " + ex.Message, true);
            }
        }

        private void BindCouriersGrid()
        {
            try
            {
                GetCouriersRepo().EnsureExists();
                var list = GetCouriersRepo().GetAll("SortOrder") ?? new List<CourierService>();
                gvCouriers.DataSource = list;
                gvCouriers.DataBind();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error loading couriers: " + ex.Message, true);
            }
        }

        protected void gvCouriers_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvCouriers.EditIndex = e.NewEditIndex;
            BindCouriersGrid();
            upnlCouriers?.Update();
        }

        protected void gvCouriers_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvCouriers.EditIndex = -1;
            BindCouriersGrid();
            upnlCouriers?.Update();
        }

        protected void gvCouriers_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int id = Convert.ToInt32(gvCouriers.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvCouriers.Rows[e.RowIndex];
                var tbxCode = (TextBox)row.FindControl("tbxCsCode");
                var tbxName = (TextBox)row.FindControl("tbxCsName");
                var tbxUrl = (TextBox)row.FindControl("tbxCsUrl");
                var tbxUrlParam = (TextBox)row.FindControl("tbxCsUrlParam");
                var tbxFormats = (TextBox)row.FindControl("tbxCsFormats");
                var cbxDefault = (CheckBox)row.FindControl("cbxCsDefault");
                var cbxEnabled = (CheckBox)row.FindControl("cbxCsEnabled");
                var tbxSort = (TextBox)row.FindControl("tbxCsSort");
                int sort = 0;
                if (tbxSort != null)
                    int.TryParse(tbxSort.Text, out sort);

                string formats = tbxFormats?.Text?.Trim() ?? string.Empty;
                string formatError = WaybillFormat.Check(formats);
                if (formatError != null)
                {
                    SetLookupStatus("Waybill format not saved - " + formatError + ". " + WaybillFormat.Help, true);
                    return;
                }
                CourierService before = GetCouriersRepo().GetByIdSafe(id);

                GetCouriersRepo().Update(new CourierService
                {
                    CourierServiceID = id,
                    ServiceCode = tbxCode?.Text?.Trim(),
                    ServiceName = tbxName?.Text?.Trim(),
                    TrackingUrl = tbxUrl?.Text?.Trim(),
                    TrackingUrlParam = tbxUrlParam?.Text?.Trim(),
                    WaybillFormats = formats,
                    IsDefault = cbxDefault != null && cbxDefault.Checked,
                    IsEnabled = cbxEnabled == null || cbxEnabled.Checked,
                    SortOrder = sort
                });
                if (!string.Equals(before?.WaybillFormats ?? string.Empty, formats, StringComparison.Ordinal))
                    AppLogger.WriteLog(SystemConstants.LogTypes.System,
                        $"Courier {tbxCode?.Text?.Trim()} waybill formats changed from '{before?.WaybillFormats}' to '{formats}'");
                gvCouriers.EditIndex = -1;
                BindCouriersGrid();
                upnlCouriers?.Update();
                SetLookupStatus("Courier updated.", false);
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error updating courier: " + ex.Message, true);
            }
        }

        protected void gvCouriers_RowDeleting(object sender, GridViewDeleteEventArgs e)
        {
            try
            {
                int id = Convert.ToInt32(gvCouriers.DataKeys[e.RowIndex].Value);
                if (!GetCouriersRepo().Delete(id))
                {
                    SetLookupStatus("Could not delete (None cannot be deleted, or row missing).", true);
                    return;
                }
                gvCouriers.EditIndex = -1;
                BindCouriersGrid();
                upnlCouriers?.Update();
                SetLookupStatus("Courier deleted.", false);
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error deleting courier: " + ex.Message, true);
            }
        }

        protected void gvCouriers_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow && e.Row.RowType != DataControlRowType.Footer)
                return;
            var sm = ScriptManager.GetCurrent(Page);
            if (sm == null)
                return;
            foreach (string id in new[] { "btnCsUpdate", "btnCsCancel", "btnCsEdit", "btnCsDelete", "btnCsAdd" })
            {
                Control btn = e.Row.FindControl(id);
                if (btn != null)
                    sm.RegisterPostBackControl(btn);
            }
        }

        protected void gvCouriers_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (!string.Equals(e.CommandName, "AddItem", StringComparison.Ordinal))
                return;
            try
            {
                if (gvCouriers.FooterRow == null)
                    return;
                var tbxCode = (TextBox)gvCouriers.FooterRow.FindControl("tbxCsCodeFooter");
                var tbxName = (TextBox)gvCouriers.FooterRow.FindControl("tbxCsNameFooter");
                var tbxUrl = (TextBox)gvCouriers.FooterRow.FindControl("tbxCsUrlFooter");
                var tbxUrlParam = (TextBox)gvCouriers.FooterRow.FindControl("tbxCsUrlParamFooter");
                var tbxFormats = (TextBox)gvCouriers.FooterRow.FindControl("tbxCsFormatsFooter");
                var cbxDefault = (CheckBox)gvCouriers.FooterRow.FindControl("cbxCsDefaultFooter");
                var cbxEnabled = (CheckBox)gvCouriers.FooterRow.FindControl("cbxCsEnabledFooter");
                var tbxSort = (TextBox)gvCouriers.FooterRow.FindControl("tbxCsSortFooter");
                string code = tbxCode?.Text?.Trim() ?? string.Empty;
                string name = tbxName?.Text?.Trim() ?? string.Empty;
                if (code.Length == 0 || name.Length == 0)
                {
                    SetLookupStatus("Code and Name are required.", true);
                    return;
                }
                int sort = 100;
                if (tbxSort != null)
                    int.TryParse(tbxSort.Text, out sort);
                string formats = tbxFormats?.Text?.Trim() ?? string.Empty;
                string formatError = WaybillFormat.Check(formats);
                if (formatError != null)
                {
                    SetLookupStatus("Waybill format not saved - " + formatError + ". " + WaybillFormat.Help, true);
                    return;
                }

                GetCouriersRepo().Insert(new CourierService
                {
                    ServiceCode = code,
                    ServiceName = name,
                    TrackingUrl = tbxUrl?.Text?.Trim(),
                    TrackingUrlParam = tbxUrlParam?.Text?.Trim(),
                    WaybillFormats = formats,
                    IsDefault = cbxDefault != null && cbxDefault.Checked,
                    IsEnabled = cbxEnabled == null || cbxEnabled.Checked,
                    SortOrder = sort
                });
                gvCouriers.EditIndex = -1;
                BindCouriersGrid();
                upnlCouriers?.Update();
                SetLookupStatus("Courier added.", false);
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error adding courier: " + ex.Message, true);
            }
        }

        private void BindDriverOptionsGrid()
        {
            try
            {
                MobileApiSchemaInstaller.EnsureReady();
                gvDriverOptions.DataSource = new MobileApiRepository().GetDeliveryOptions(enabledOnly: false);
                gvDriverOptions.DataBind();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error loading delivery outcomes: " + ex.Message, true);
            }
        }

        protected void gvDriverOptions_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvDriverOptions.EditIndex = e.NewEditIndex;
            BindDriverOptionsGrid();
            upnlDriverOptions?.Update();
        }

        protected void gvDriverOptions_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvDriverOptions.EditIndex = -1;
            BindDriverOptionsGrid();
            upnlDriverOptions?.Update();
        }

        private static MobileDeliveryOption ReadDriverOption(Control row, string suffix)
        {
            var ddlOutcome = (DropDownList)row.FindControl("ddlDoOutcome" + suffix);
            var tbxText = (TextBox)row.FindControl("tbxDoText" + suffix);
            var cbxNeedsName = (CheckBox)row.FindControl("cbxDoNeedsName" + suffix);
            var cbxEnabled = (CheckBox)row.FindControl("cbxDoEnabled" + suffix);
            var cbxNotAtClient = (CheckBox)row.FindControl("cbxDoNotAtClient" + suffix);
            var tbxSort = (TextBox)row.FindControl("tbxDoSort" + suffix);
            int sort = 100;
            if (tbxSort != null)
                int.TryParse(tbxSort.Text, out sort);
            return new MobileDeliveryOption
            {
                Outcome = ddlOutcome?.SelectedValue == MobileDeliveryManager.OutcomeNotDelivered
                    ? MobileDeliveryManager.OutcomeNotDelivered
                    : MobileDeliveryManager.OutcomeDelivered,
                Text = tbxText?.Text?.Trim() ?? string.Empty,
                NeedsName = cbxNeedsName != null && cbxNeedsName.Checked,
                Enabled = cbxEnabled == null || cbxEnabled.Checked,
                NotAtClient = cbxNotAtClient != null && cbxNotAtClient.Checked
                    && ddlOutcome?.SelectedValue != MobileDeliveryManager.OutcomeNotDelivered,
                SortOrder = sort
            };
        }

        protected void gvDriverOptions_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                var option = ReadDriverOption(gvDriverOptions.Rows[e.RowIndex], string.Empty);
                option.Id = Convert.ToInt32(gvDriverOptions.DataKeys[e.RowIndex].Value);
                if (option.Text.Length == 0)
                {
                    SetLookupStatus("Enter the option text.", true);
                    return;
                }
                new MobileApiRepository().UpdateDeliveryOption(option);
                gvDriverOptions.EditIndex = -1;
                BindDriverOptionsGrid();
                upnlDriverOptions?.Update();
                SetLookupStatus("Delivery outcome updated.", false);
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error updating delivery outcome: " + ex.Message, true);
            }
        }

        protected void gvDriverOptions_RowDeleting(object sender, GridViewDeleteEventArgs e)
        {
            try
            {
                new MobileApiRepository().DeleteDeliveryOption(Convert.ToInt32(gvDriverOptions.DataKeys[e.RowIndex].Value));
                gvDriverOptions.EditIndex = -1;
                BindDriverOptionsGrid();
                upnlDriverOptions?.Update();
                SetLookupStatus("Delivery outcome deleted.", false);
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error deleting delivery outcome: " + ex.Message, true);
            }
        }

        protected void gvDriverOptions_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow && e.Row.RowType != DataControlRowType.Footer)
                return;
            var sm = ScriptManager.GetCurrent(Page);
            if (sm == null)
                return;
            foreach (string id in new[] { "btnDoUpdate", "btnDoCancel", "btnDoEdit", "btnDoDelete", "btnDoAdd" })
            {
                Control btn = e.Row.FindControl(id);
                if (btn != null)
                    sm.RegisterPostBackControl(btn);
            }
        }

        protected void gvDriverOptions_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (!string.Equals(e.CommandName, "AddItem", StringComparison.Ordinal) || gvDriverOptions.FooterRow == null)
                return;
            try
            {
                var option = ReadDriverOption(gvDriverOptions.FooterRow, "Footer");
                if (option.Text.Length == 0)
                {
                    SetLookupStatus("Enter the option text.", true);
                    return;
                }
                new MobileApiRepository().InsertDeliveryOption(option);
                gvDriverOptions.EditIndex = -1;
                BindDriverOptionsGrid();
                upnlDriverOptions?.Update();
                SetLookupStatus("Delivery outcome added.", false);
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error adding delivery outcome: " + ex.Message, true);
            }
        }

        // Items Grid - Sorting Event Handler
        protected void gvItems_Sorting(object sender, GridViewSortEventArgs e)
        {
            // Store sort expression in ViewState
            string expr = e.SortExpression;
            if (string.Equals(expr, "SortOrder", StringComparison.OrdinalIgnoreCase))
                expr = DefaultItemsSort;
            ViewState["ItemsSortExpression"] = expr;
            gvItems.EditIndex = -1; // Exit edit mode when sorting
            BindItemsGrid(forceRefresh: true);
            upnlItems?.Update();
        }

        protected void gvItems_RowEditing(object sender, GridViewEditEventArgs e)
        {
            // Enter edit mode against the exact filtered list that rendered the
            // clicked row. Rebinding from the repository first changes row indexes.
            gvItems.EditIndex = e.NewEditIndex;
            BindItemsGrid();
            upnlItems?.Update();
        }

        protected void gvItems_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvItems.EditIndex = -1;
            // Force refresh when canceling to ensure clean state
            BindItemsGrid(forceRefresh: true);
            upnlItems?.Update();
        }

        protected void gvItems_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int itemId = Convert.ToInt32(gvItems.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvItems.Rows[e.RowIndex];

                var tbxItem = (TextBox)row.FindControl("tbxEItem");
                var tbxSKU = (TextBox)row.FindControl("tbxESKU");
                var cbxItemEnabled = (CheckBox)row.FindControl("cbxItemEnabled");
                var tbxItemCharacteristics = (TextBox)row.FindControl("tbxItemCharacteristics");
                var tbxItemDetail = (TextBox)row.FindControl("tbxItemDetail");
                var ddlServiceType = (DropDownList)row.FindControl("ddlServiceType");
                var ddlReplacement = (DropDownList)row.FindControl("ddlReplacement");
                var tbxItemShortName = (TextBox)row.FindControl("tbxItemShortName");
                var ddlSortOrder = (DropDownList)row.FindControl("ddlSortOrder");
                var tbxUnitsPerQty = (TextBox)row.FindControl("tbxUnitsPerQtyr");
                var ddlUnits = (DropDownList)row.FindControl("ddlUnits");

                int sortOrder = 1;
                if (ddlSortOrder != null)
                    int.TryParse(ddlSortOrder.SelectedValue, out sortOrder);

                var item = new Item
                {
                    ItemID = itemId,
                    ItemDesc = tbxItem?.Text ?? "",
                    SKU = tbxSKU?.Text ?? "",
                    ItemEnabled = cbxItemEnabled != null && cbxItemEnabled.Checked,
                    ItemsCharacteritics = tbxItemCharacteristics?.Text ?? "",
                    ItemDetail = tbxItemDetail?.Text ?? "",
                    ItemServiceTypeID = OptionalFkId(ddlServiceType?.SelectedValue),
                    ReplacementItemID = OptionalFkId(ddlReplacement?.SelectedValue),
                    ItemShortName = tbxItemShortName?.Text ?? "",
                    SortOrder = sortOrder,
                    UnitsPerQty = tbxUnitsPerQty != null ? Convert.ToDouble(tbxUnitsPerQty.Text) : 1.0,
                    ItemUnitID = OptionalFkId(ddlUnits?.SelectedValue)
                };

                var repo = new ItemsRepository();
                repo.Update(item);

                gvItems.EditIndex = -1;
                // Force refresh after update to get latest data from database
                BindItemsGrid(forceRefresh: true);
                upnlItems?.Update();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error updating item: " + ex.Message;
            }
        }

        // Helper method to bind Items grid with repository pattern
        private void BindItemsGrid(bool forceRefresh = false)
        {
            try
            {
                var repo = new ItemsRepository();
                string sortBy = ViewState["ItemsSortExpression"] as string ?? DefaultItemsSort;
                List<Item> items = repo.GetAll(null);
                items = ApplyItemsSort(items, sortBy);

                // The textbox is part of ViewState and is the authoritative filter for
                // this page instance. Session-cached lists can be missing or stale after
                // an app recycle, which previously rebound edit mode to the full list.
                string searchFilter = tbxItemSearch != null
                    ? tbxItemSearch.Text.Trim()
                    : string.Empty;

                if (!string.IsNullOrEmpty(searchFilter))
                {
                    string normalizedFilter = searchFilter.Replace("%", "").Trim();
                    items = items.Where(i => ItemMatchesSearch(i, normalizedFilter)).ToList();
                }

                // Reset dropdown caches so each bind gets fresh lookup lists
                _itemUnitsCache = null;
                _itemServiceTypesCache = null;
                _replacementItemsCache = null;
                
                gvItems.DataSource = items;
                gvItems.DataBind();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error loading items: " + ex.Message;
            }
        }

        /// <summary>Match item name, SKU, short name, or ItemID (e.g. 634 / #634).</summary>
        private static bool ItemMatchesSearch(Item item, string filter)
        {
            if (item == null || string.IsNullOrEmpty(filter))
                return true;
            if (!string.IsNullOrEmpty(item.ItemDesc)
                && item.ItemDesc.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(item.SKU)
                && item.SKU.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(item.ItemShortName)
                && item.ItemShortName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            string idText = item.ItemID.ToString(CultureInfo.InvariantCulture);
            if (idText.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (filter.StartsWith("#", StringComparison.Ordinal)
                && idText.Equals(filter.Substring(1).Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        /// <summary>
        /// S/O is an int (1 Coffee … 15 Groups). Sorting in memory so 15 cannot
        /// appear before 1 the way it does with name order or a string sort.
        /// </summary>
        private static List<Item> ApplyItemsSort(List<Item> items, string sortBy)
        {
            if (items == null || items.Count == 0)
                return items ?? new List<Item>();

            string key = (sortBy ?? string.Empty).Trim();
            bool sortOrderFirst = string.IsNullOrEmpty(key)
                || key.StartsWith("SortOrder", StringComparison.OrdinalIgnoreCase);

            if (sortOrderFirst)
            {
                return items
                    .OrderBy(i => i.SortOrder ?? int.MaxValue)
                    .ThenBy(i => i.ItemDesc ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            if (key.StartsWith("ItemDesc", StringComparison.OrdinalIgnoreCase))
            {
                return items
                    .OrderBy(i => i.ItemDesc ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(i => i.SortOrder ?? int.MaxValue)
                    .ToList();
            }

            if (key.StartsWith("SKU", StringComparison.OrdinalIgnoreCase))
                return items.OrderBy(i => i.SKU ?? string.Empty, StringComparer.OrdinalIgnoreCase).ToList();
            if (key.StartsWith("ItemShortName", StringComparison.OrdinalIgnoreCase))
                return items.OrderBy(i => i.ItemShortName ?? string.Empty, StringComparer.OrdinalIgnoreCase).ToList();
            if (key.StartsWith("ItemEnabled", StringComparison.OrdinalIgnoreCase))
                return items.OrderByDescending(i => i.ItemEnabled ?? false).ThenBy(i => i.SortOrder ?? int.MaxValue).ToList();
            if (key.StartsWith("UnitsPerQty", StringComparison.OrdinalIgnoreCase))
                return items.OrderBy(i => i.UnitsPerQty ?? 0).ToList();
            if (key.StartsWith("ItemUnitID", StringComparison.OrdinalIgnoreCase))
                return items.OrderBy(i => i.ItemUnitID ?? 0).ToList();
            if (key.StartsWith("ItemServiceTypeID", StringComparison.OrdinalIgnoreCase))
                return items.OrderBy(i => i.ItemServiceTypeID ?? 0).ToList();
            if (key.StartsWith("ReplacementItemID", StringComparison.OrdinalIgnoreCase))
                return items.OrderBy(i => i.ReplacementItemID ?? 0).ToList();
            if (key.StartsWith("ItemsCharacteritics", StringComparison.OrdinalIgnoreCase))
                return items.OrderBy(i => i.ItemsCharacteritics ?? string.Empty, StringComparer.OrdinalIgnoreCase).ToList();
            if (key.StartsWith("ItemDetail", StringComparison.OrdinalIgnoreCase))
                return items.OrderBy(i => i.ItemDetail ?? string.Empty, StringComparer.OrdinalIgnoreCase).ToList();

            return items
                .OrderBy(i => i.SortOrder ?? int.MaxValue)
                .ThenBy(i => i.ItemDesc ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        protected void gvItems_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow &&
                e.Row.RowType != DataControlRowType.Footer)
                return;

            // TabContainer + nested UpdatePanel: full postback for row actions so
            // edit after search refreshes reliably (same approach as Repair Statuses).
            var sm = ScriptManager.GetCurrent(Page);
            if (sm != null)
            {
                foreach (string id in new[] { "btnUpdate", "btnCancel", "btnEdit", "btnAdd" })
                {
                    Control btn = e.Row.FindControl(id);
                    if (btn != null)
                        sm.RegisterPostBackControl(btn);
                }
            }

            var item = e.Row.DataItem as Item;
            BindItemsLookupDropdowns(e.Row, item);

            var sortDdl = e.Row.FindControl("ddlSortOrder") as DropDownList;
            if (sortDdl != null)
                GetSortOrdersRepo().FillDropDown(sortDdl, item != null ? item.SortOrder : 1);

            var sortLabel = e.Row.FindControl("lblSortOrder") as Label;
            if (sortLabel != null)
            {
                sortLabel.Text = item != null && item.SortOrder.HasValue
                    ? item.SortOrder.Value.ToString()
                    : string.Empty;
                sortLabel.ToolTip = GetSortOrdersRepo().Describe(item != null ? item.SortOrder : null);
            }

            var unitLabel = e.Row.FindControl("lblItemUnit") as Label;
            if (unitLabel != null)
            {
                ItemUnit unit = item?.ItemUnitID > 0
                    ? GetItemUnitsCache().FirstOrDefault(candidate =>
                        candidate.ItemUnitID == item.ItemUnitID.Value)
                    : null;

                unitLabel.Text = string.IsNullOrWhiteSpace(unit?.UnitOfMeasure)
                    ? "n/a"
                    : unit.UnitOfMeasure;
            }
        }

        private void BindItemsLookupDropdowns(GridViewRow row, Item item)
        {
            BindDropDown(
                row.FindControl("ddlUnits") as DropDownList,
                GetItemUnitsCache(),
                "UnitOfMeasure",
                "ItemUnitID",
                item?.ItemUnitID);

            BindDropDown(
                row.FindControl("ddlServiceType") as DropDownList,
                GetItemServiceTypesCache(),
                "ItemServiceTypeName",
                "ItemServiceTypeID",
                item?.ItemServiceTypeID);

            BindDropDown(
                row.FindControl("ddlReplacement") as DropDownList,
                GetReplacementItemsCache(),
                "ItemDesc",
                "ItemTypeID",
                item?.ReplacementItemID);
        }

        private static void BindDropDown<T>(
            DropDownList ddl,
            IList<T> data,
            string textField,
            string valueField,
            int? selectedId)
        {
            if (ddl == null)
                return;

            ddl.Items.Clear();
            ddl.Items.Add(new ListItem("n/a", "0"));
            ddl.DataTextField = textField;
            ddl.DataValueField = valueField;
            ddl.DataSource = data;
            ddl.DataBind();

            string value = (selectedId.HasValue && selectedId.Value > 0)
                ? selectedId.Value.ToString()
                : "0";
            var match = ddl.Items.FindByValue(value);
            ddl.ClearSelection();
            if (match != null)
                match.Selected = true;
            else
                ddl.Items.FindByValue("0").Selected = true;
        }

        private List<ItemUnit> GetItemUnitsCache()
        {
            if (_itemUnitsCache == null)
                _itemUnitsCache = new ItemUnitsRepository().GetAll("UnitOfMeasure") ?? new List<ItemUnit>();
            return _itemUnitsCache;
        }

        private List<ItemServiceType> GetItemServiceTypesCache()
        {
            if (_itemServiceTypesCache == null)
                _itemServiceTypesCache = new ItemServiceTypesRepository().GetAll("ItemServiceTypeName")
                    ?? new List<ItemServiceType>();
            return _itemServiceTypesCache;
        }

        private List<OrderItemLookup> GetReplacementItemsCache()
        {
            if (_replacementItemsCache == null)
            {
                // Canonical item lookup order: enabled first by SortOrder/description,
                // then disabled items prefixed with "_".
                _replacementItemsCache = new ItemsRepository().GetOrderItemLookups(null)
                    ?? new List<OrderItemLookup>();
            }
            return _replacementItemsCache;
        }

        /// <summary>Maps dropdown "n/a" (0) / empty to null for optional FK columns.</summary>
        private static int? OptionalFkId(string selectedValue)
        {
            if (string.IsNullOrWhiteSpace(selectedValue))
                return null;
            int id = Convert.ToInt32(selectedValue);
            return id > 0 ? (int?)id : null;
        }

        // Items Search - Go Button Handler
        protected void btnGo_Click(object sender, EventArgs e)
        {
            try
            {
                string searchTerm = tbxItemSearch.Text.Trim();
                if (string.IsNullOrEmpty(searchTerm))
                {
                    Session["SearchItemContains"] = "%"; // Show all
                }
                else
                {
                    Session["SearchItemContains"] = searchTerm;
                }
                
                gvItems.PageIndex = 0; // Reset to first page
                gvItems.EditIndex = -1; // Exit edit mode if active
                BindItemsGrid(forceRefresh: true); // Force refresh for new search
                upnlItems?.Update();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error searching: " + ex.Message;
            }
        }

        // Items Search - Reset Button Handler
        protected void btnReset_Click(object sender, EventArgs e)
        {
            try
            {
                tbxItemSearch.Text = string.Empty;
                Session["SearchItemContains"] = "%"; // Show all
                ViewState["ItemsSortExpression"] = DefaultItemsSort;
                gvItems.PageIndex = 0; // Reset to first page
                gvItems.EditIndex = -1; // Exit edit mode if active
                BindItemsGrid(forceRefresh: true); // Force refresh for reset
                upnlItems?.Update();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error resetting: " + ex.Message;
            }
        }

        // Items Search - TextBox TextChanged Handler
        protected void tbxItemSearch_TextChanged(object sender, EventArgs e)
        {
            // Trigger search when text changes
            btnGo_Click(sender, e);
        }

        // Areas Grid - Paging Event Handler
        protected void gvAreas_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvAreas.PageIndex = e.NewPageIndex;
            BindAreasGrid();
        }

        // Areas Grid - Sorting Event Handler
        protected void gvAreas_Sorting(object sender, GridViewSortEventArgs e)
        {
            ViewState["AreasSortExpression"] = e.SortExpression;
            BindAreasGrid();
        }

        protected void gvAreas_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvAreas.EditIndex = e.NewEditIndex;
            BindAreasGrid();
        }

        protected void gvAreas_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvAreas.EditIndex = -1;
            BindAreasGrid();
        }

        protected void gvAreas_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                int areaId = Convert.ToInt32(gvAreas.DataKeys[e.RowIndex].Value);
                GridViewRow row = gvAreas.Rows[e.RowIndex];

                var tbxAreaName = (TextBox)row.FindControl("tbxAreaName");
                var tbxAreaShortCode = (TextBox)row.FindControl("tbxAreaShortCode");

                var repo = new AreasRepository();
                var area = repo.GetById(areaId) ?? new Area { AreaID = areaId };
                area.AreaName = tbxAreaName?.Text ?? "";
                area.ShortCode = NormaliseAreaShortCode(tbxAreaShortCode);
                repo.Update(area);

                gvAreas.EditIndex = -1;
                BindAreasGrid();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error updating area: " + ex.Message;
            }
        }

        // Helper method to bind Cities grid with repository pattern
        private void BindAreasGrid()
        {
            try
            {
                var repo = new AreasRepository();
                string sortBy = ViewState["AreasSortExpression"] as string ?? "AreaName";
                
                var cities = repo.GetAll(sortBy);

                // Filter is always re-read from the textbox so edit row indexes
                // stay in sync with what is on screen (same approach as Items).
                string searchFilter = tbxAreaSearch != null
                    ? tbxAreaSearch.Text.Trim()
                    : string.Empty;

                if (!string.IsNullOrEmpty(searchFilter))
                {
                    cities = cities.Where(a => a.AreaName != null
                        && a.AreaName.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                        .ToList();
                }

                gvAreas.DataSource = cities;
                gvAreas.DataBind();
                ApplySelectedAreaRow();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error loading areas: " + ex.Message;
            }
        }

        protected void btnAreaGo_Click(object sender, EventArgs e)
        {
            gvAreas.EditIndex = -1;
            gvAreas.PageIndex = 0;
            BindAreasGrid();
        }

        protected void btnAreaReset_Click(object sender, EventArgs e)
        {
            if (tbxAreaSearch != null)
                tbxAreaSearch.Text = string.Empty;
            gvAreas.EditIndex = -1;
            gvAreas.PageIndex = 0;
            BindAreasGrid();
        }

        protected void tbxAreaSearch_TextChanged(object sender, EventArgs e)
        {
            // The search box also posts when a row button is clicked. Rebinding first
            // drops that Select, so the delivery days never load.
            if (AreasGridCausedPostBack())
                return;
            btnAreaGo_Click(sender, e);
        }

        private bool AreasGridCausedPostBack()
        {
            if (gvAreas == null || Request?.Form == null)
                return false;
            string gridId = gvAreas.UniqueID ?? string.Empty;
            if (gridId.Length == 0)
                return false;
            string target = Request.Form["__EVENTTARGET"] ?? string.Empty;
            if (target.IndexOf(gridId, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            foreach (string key in Request.Form.Keys)
            {
                if (key != null && key.StartsWith(gridId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        protected void gvPeople_RowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            try
            {
                GridViewRow row = gvPeople.Rows[e.RowIndex];

                var tbxPerson = (TextBox)row.FindControl("tbxPersonName");
                var tbxAbbreviation = (TextBox)row.FindControl("tbxAbbreviation");
                var cbxEnabled = (CheckBox)row.FindControl("cbxEnabled");
                var ddlDeliveryType = (DropDownList)row.FindControl("ddlDeliveryType");
                var ddlDayOfWeek = (DropDownList)row.FindControl("ddlDayOfWeek");
                var ddlSecurityNames = (DropDownList)row.FindControl("ddlSecurityNames");
                var cbxCollections = (CheckBox)row.FindControl("cbxHandsOverCollections");
                string deliveryType = DeliveryTypes.Normalise(ddlDeliveryType?.SelectedValue);

                var pPerson = new Person
                {
                    PersonID = Convert.ToInt32(gvPeople.DataKeys[e.RowIndex].Value),
                    PersonName = tbxPerson?.Text ?? "",
                    Abbreviation = tbxAbbreviation?.Text ?? "",
                    Enabled = cbxEnabled != null && cbxEnabled.Checked,
                    DeliveryType = deliveryType,
                    IsDispatched = deliveryType == DeliveryTypes.Courier,
                    HandsOverCollections = cbxCollections != null && cbxCollections.Checked,
                    NormalDeliveryDoW = ddlDayOfWeek != null ? (int?)Convert.ToInt32(ddlDayOfWeek.SelectedValue) : 0,
                    SecurityUsername = ddlSecurityNames != null ? ddlSecurityNames.SelectedValue : ""
                };

                // SAFEGUARD: if selected username no longer exists, force blank
                if (ddlSecurityNames != null && ddlSecurityNames.Items.FindByValue(pPerson.SecurityUsername) == null)
                {
                    pPerson.SecurityUsername = string.Empty;
                }

                var repo = new PersonsRepository();
                repo.Update(pPerson);

                gvPeople.EditIndex = -1;
                BindPeopleGrid();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error updating record: " + ex.Message;
            }
        }
        protected void gvPeople_RowEditing(object sender, GridViewEditEventArgs e)
        {
            try
            {
                gvPeople.EditIndex = e.NewEditIndex;
                BindPeopleGrid();
                upnlPeople.Update();
            }
            catch (Exception ex)
            {
                lblStatus.Text = $"RowEditing error: {ex.Message}";
            }
        }

        protected void gvPeople_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvPeople.EditIndex = -1;
            BindPeopleGrid();
        }

        private static void FillDeliveryTypeDropDown(DropDownList ddl, string selected)
        {
            if (ddl == null) return;
            ddl.Items.Clear();
            foreach (var item in DeliveryTypes.All)
                ddl.Items.Add(new ListItem(item.Value, item.Key));
            ddl.SelectedValue = DeliveryTypes.Normalise(selected);
        }

        protected void gvPeople_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType == DataControlRowType.Footer)
            {
                FillDeliveryTypeDropDown((DropDownList)e.Row.FindControl("ddlDeliveryType"), DeliveryTypes.Deliver);
                return;
            }
            if (e.Row.RowType != DataControlRowType.DataRow) return;

            FillDeliveryTypeDropDown((DropDownList)e.Row.FindControl("ddlDeliveryType"),
                DataBinder.Eval(e.Row.DataItem, "DeliveryType") as string);

            // ddlDayOfWeek is present in both ItemTemplate and EditItemTemplate.
            // If the bound NormalDeliveryDoW value is null/out of range, ASP.NET will throw
            // "SelectedValue is invalid" during binding. Force a safe value.
            var ddlDayOfWeek = (DropDownList)e.Row.FindControl("ddlDayOfWeek");
            if (ddlDayOfWeek != null)
            {
                var dowObj = DataBinder.Eval(e.Row.DataItem, "NormalDeliveryDoW");
                var dowValue = dowObj == null || dowObj == DBNull.Value ? "0" : dowObj.ToString();
                if (string.IsNullOrWhiteSpace(dowValue))
                    dowValue = "0";

                if (ddlDayOfWeek.Items.FindByValue(dowValue) != null)
                {
                    ddlDayOfWeek.SelectedValue = dowValue;
                }
                else
                {
                    // Out-of-range value. Default to 'Any Day'.
                    ddlDayOfWeek.SelectedValue = "0";
                }
            }

            bool isEdit = (e.Row.RowState & DataControlRowState.Edit) != 0;
            if (!isEdit) return;

            var ddl = (DropDownList)e.Row.FindControl("ddlSecurityNames");
            if (ddl == null) return;

            string current = (DataBinder.Eval(e.Row.DataItem, "SecurityUsername") as string ?? "").Trim();

            if (string.IsNullOrEmpty(current))
            {
                // Blank / n/a
                if (ddl.Items.FindByValue("") != null)
                    ddl.SelectedValue = "";
                return;
            }

            // Try exact match first
            var existing = ddl.Items.FindByValue(current);
            if (existing != null)
            {
                ddl.SelectedValue = current;
                return;
            }

            // Case-insensitive fallback
            ListItem caseInsensitive = null;
            foreach (ListItem li in ddl.Items)
            {
                if (string.Equals(li.Value, current, StringComparison.OrdinalIgnoreCase))
                {
                    caseInsensitive = li;
                    break;
                }
            }
            if (caseInsensitive != null)
            {
                ddl.SelectedValue = caseInsensitive.Value;
                return;
            }

            // Orphaned username ? inject a marker item
            ddl.Items.Insert(0, new ListItem(current + " (missing)", current));
            ddl.SelectedValue = current;
        }
        protected void gvPeople_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            try
            {
                if (e.CommandName.Equals("AddItem"))
                {
                     var personTbx = (TextBox)gvPeople.FooterRow.FindControl("tbxPersonName");
                    var abrvTbx = (TextBox)gvPeople.FooterRow.FindControl("tbxAbbreviation");
                    var enabledCbx = (CheckBox)gvPeople.FooterRow.FindControl("cbxEnabled");
                    var deliveryTypeDdl = (DropDownList)gvPeople.FooterRow.FindControl("ddlDeliveryType");
                    string newDeliveryType = DeliveryTypes.Normalise(deliveryTypeDdl?.SelectedValue);
                    var dowDdl = (DropDownList)gvPeople.FooterRow.FindControl("ddlDayOfWeek");
                    var userDdl = (DropDownList)gvPeople.FooterRow.FindControl("ddlSecurityNames");
                    var collectionsCbx = (CheckBox)gvPeople.FooterRow.FindControl("cbxHandsOverCollections");

                    if (personTbx == null || abrvTbx == null || enabledCbx == null || dowDdl == null || userDdl == null)
                    {
                        lblStatus.Text = "Footer controls missing.";
                        return;
                    }

                    var newPerson = new Person
                    {
                        PersonName = personTbx.Text,
                        Abbreviation = abrvTbx.Text,
                        Enabled = enabledCbx.Checked,
                        DeliveryType = newDeliveryType,
                        IsDispatched = newDeliveryType == DeliveryTypes.Courier,
                        HandsOverCollections = collectionsCbx != null && collectionsCbx.Checked,
                        NormalDeliveryDoW = Convert.ToInt32(dowDdl.SelectedValue),
                        SecurityUsername = userDdl.SelectedValue
                    };

                    // If user value not in list (shouldn't happen here, but safe)
                    if (userDdl.Items.FindByValue(newPerson.SecurityUsername) == null)
                        newPerson.SecurityUsername = string.Empty;

                    var repo = new PersonsRepository();
                    repo.Insert(newPerson);
                    BindPeopleGrid();
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Command error: " + ex.Message;
            }
        }
        

        protected void dvItems_ItemInserted(object sender, DetailsViewInsertedEventArgs e)
        {
            this.gvItems.FooterRow.Enabled = false;
            this.gvItems.DataBind();
        }

        protected void InsertItemButton_Click(object sender, EventArgs e)
        {
            this.gvItems.FooterRow.Enabled = true;
            this.gvItems.DataBind();
        }

        protected void gvEquipment_UpdateButton_Click(EventArgs e) => this.Response.Write("Do update");

        protected void sdsCities_Selecting(object sender, SqlDataSourceSelectingEventArgs e)
        {
        }

        protected void gvEquipment_SelectedIndexChanged(object sender, EventArgs e)
        {
        }

        protected void gvEquipment_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (!e.CommandName.Equals("Insert"))
                return;
            try
            {
                TextBox control1 = (TextBox)this.gvEquipment.FooterRow.FindControl("EquipTypeNameTextBox");
                TextBox control2 = (TextBox)this.gvEquipment.FooterRow.FindControl("EquipTypeDescTextBox");
                
                var equipType = new EquipType
                {
                    EquipTypeName = control1.Text,
                    EquipTypeDescription = control2.Text
                };
                
                var repo = new EquipTypesRepository();
                repo.Insert(equipType);
                
                this.gvEquipment.DataBind();
            }
            catch (Exception ex)
            {
                this.lblStatus.Text = "Error adding record: " + ex.Message;
            }
        }

        protected void odsEquipTypes_OnInserting(object source, ObjectDataSourceMethodEventArgs e)
        {
            IDictionary inputParameters = (IDictionary)e.InputParameters;
            
            var equipType = new EquipType
            {
                EquipTypeName = inputParameters[(object)"EquipTypeName"].ToString(),
                EquipTypeDescription = inputParameters[(object)"EquipTypeDesc"].ToString()
            };
            
            inputParameters.Clear();
            inputParameters.Add((object)"equipType", (object)equipType);
        }

        private void DoItemSearch()
        {
            string text = this.tbxItemSearch.Text;
            this.Session["SearchItemContains"] = !string.IsNullOrEmpty(text) ? (object)$"%{text}%" : (object)"%";
            // sdsItems removed (repository pattern enforced). Use the new search/bind pipeline.
            BindItemsGrid();
            this.upnlItems.Update();
        }

        // REMOVED: Duplicate tbxItemSearch_TextChanged - now defined earlier with new implementation
        // REMOVED: Duplicate btnGo_Click - now defined earlier with new implementation

        protected void gvPackaging_RowDataBound(object sender, GridViewRowEventArgs e)
        {
            if (e.Row.RowType != DataControlRowType.DataRow)
                return;

            // ColorPicker + UpdatePanel often fail to refresh after Update/Cancel.
            // Force a full postback for those buttons so edit mode exits reliably.
            var sm = ScriptManager.GetCurrent(Page);
            if (sm != null)
            {
                foreach (string id in new[] { "btnUpdate", "btnCancel", "btnAdd", "btnEdit" })
                {
                    Control btn = e.Row.FindControl(id);
                    if (btn != null)
                        sm.RegisterPostBackControl(btn);
                }
            }

            ItemPackaging dataItem = e.Row.DataItem as ItemPackaging;
            if (dataItem == null)
                return;

            bool isEdit = (e.Row.RowState & DataControlRowState.Edit) == DataControlRowState.Edit;
            if (isEdit)
                return; // Edit values come from Bind(...) — do not overwrite posted colour text.

            // Display mode: paint swatches from stored hex (keep-bg exempts hover repaint).
            ApplyHexSwatch(e.Row.Cells[3], dataItem.BGColour, e.Row.FindControl("LabelBGColour") as Label);
            ApplyHexSwatch(e.Row.Cells[4], dataItem.Colour, e.Row.FindControl("LabelColour") as Label);
        }

        private void ApplyHexSwatch(TableCell cell, string hexColour, Label label)
        {
            if (cell == null || string.IsNullOrWhiteSpace(hexColour))
                return;

            try
            {
                Color color = ColorTranslator.FromHtml(NormalizeHexColour(hexColour));
                if (label != null)
                    label.Text = NormalizeHexColour(hexColour);
                cell.BackColor = color;
                cell.CssClass = "keep-bg";
                int brightness = (int)(color.R * 0.299 + color.G * 0.587 + color.B * 0.114);
                cell.ForeColor = brightness > 128 ? Color.Black : Color.White;
            }
            catch (Exception ex)
            {
                this.lblStatus.Text = ex.Message;
            }
        }

        protected void gvPackaging_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (!e.CommandName.Equals("Insert") && !e.CommandName.Equals("AddItem"))
                return;
            try
            {
                TextBox controlDescription = (TextBox)this.gvPackaging.FooterRow.FindControl("TextBoxDescription");
                TextBox controlAdditionalNotes = (TextBox)this.gvPackaging.FooterRow.FindControl("TextBoxAdditionalNotes");
                TextBox controlBGColour = (TextBox)this.gvPackaging.FooterRow.FindControl("TextBoxBGColour");
                TextBox controlColour = (TextBox)this.gvPackaging.FooterRow.FindControl("TextBoxColour");
                TextBox controlSymbol = (TextBox)this.gvPackaging.FooterRow.FindControl("TextBoxSymbol");

                if (!TryNormalizeHexColour(controlBGColour?.Text, out string bgColour)
                    || !TryNormalizeHexColour(controlColour?.Text, out string colour))
                {
                    SetLookupStatus("Colours must be hex values like #FF0000 (or leave blank).", true);
                    return;
                }

                var packaging = new ItemPackaging
                {
                    ItemPackagingDesc = controlDescription.Text,
                    AdditionalNotes = controlAdditionalNotes.Text,
                    BGColour = bgColour,
                    Colour = string.IsNullOrEmpty(colour) ? null : colour,
                    Symbol = controlSymbol.Text
                };

                var repo = new ItemPackagingsRepository();
                repo.Insert(packaging);
                BindPackagingGrid();
                SetLookupStatus("Packaging added.", false);
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error adding record: " + ex.Message, true);
            }
        }

        // REMOVED: Duplicate btnReset_Click - now defined earlier with new implementation

        protected void gvAreas_OnRowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (string.Equals(e.CommandName, "Select", StringComparison.OrdinalIgnoreCase))
            {
                ShowAreaDaysForRow(e.CommandArgument);
                return;
            }
            if (!e.CommandName.Equals("AddArea"))
                return;
            try
            {
                TextBox control = (TextBox)this.gvAreas.FooterRow.FindControl("tbxAreaName");
                
                // Use Repository Pattern instead of SqlDataSource
                var newArea = new Area
                {
                    AreaName = control.Text,
                    ShortCode = NormaliseAreaShortCode((TextBox)this.gvAreas.FooterRow.FindControl("tbxAreaShortCode")),
                };
                
                var repo = new AreasRepository();
                repo.Insert(newArea);
                
                BindAreasGrid(); // Refresh grid
            }
            catch (Exception ex)
            {
                this.lblStatus.Text = "Error adding record: " + ex.Message;
            }
        }

        protected void gvAreas_OnSelectedIndexChanged(object sender, EventArgs e)
        {
            if (gvAreas.SelectedDataKey == null || gvAreas.SelectedDataKey.Value == null)
            {
                ShowAreaDaysForRow(gvAreas.SelectedIndex);
                return;
            }
            RememberSelectedArea(Convert.ToInt32(gvAreas.SelectedDataKey.Value), AreaNameFromRow(gvAreas.SelectedRow));
            gvAreaDays.EditIndex = -1;
            gvAreaDays.Visible = true;
            BindAreaDaysGrid();
        }

        private void ShowAreaDaysForRow(object rowIndexValue)
        {
            if (gvAreas.DataKeys == null || !int.TryParse(Convert.ToString(rowIndexValue), out int rowIndex))
                return;
            if (rowIndex < 0 || rowIndex >= gvAreas.DataKeys.Count)
                return;
            object key = gvAreas.DataKeys[rowIndex].Value;
            if (key == null)
                return;
            GridViewRow row = rowIndex < gvAreas.Rows.Count ? gvAreas.Rows[rowIndex] : null;
            RememberSelectedArea(Convert.ToInt32(key), AreaNameFromRow(row));
            gvAreas.SelectedIndex = rowIndex;
            gvAreaDays.EditIndex = -1;
            gvAreaDays.Visible = true;
            BindAreaDaysGrid();
        }

        private int SelectedAreaId
        {
            get => ViewState["LookupsSelectedAreaId"] as int? ?? 0;
            set => ViewState["LookupsSelectedAreaId"] = value;
        }

        private string SelectedAreaName
        {
            get => ViewState["LookupsSelectedAreaName"] as string ?? string.Empty;
            set => ViewState["LookupsSelectedAreaName"] = value;
        }

        private void RememberSelectedArea(int areaId, string areaName)
        {
            SelectedAreaId = areaId;
            SelectedAreaName = areaName ?? string.Empty;
            UpdateAreaDaysTitle();
        }

        private static string AreaNameFromRow(GridViewRow row)
        {
            if (row == null)
                return string.Empty;
            Label lbl = row.FindControl("lblAreaName") as Label;
            if (lbl != null && !string.IsNullOrWhiteSpace(lbl.Text))
                return lbl.Text.Trim();
            TextBox tbx = row.FindControl("tbxAreaName") as TextBox;
            return (tbx?.Text ?? string.Empty).Trim();
        }

        /// <summary>
        /// GridView SelectedIndex is a row on the current page. After paging it would
        /// highlight a different area. Keep the real AreaID and only mark the matching row.
        /// </summary>
        private void ApplySelectedAreaRow()
        {
            gvAreas.SelectedIndex = -1;
            if (SelectedAreaId <= 0 || gvAreas.DataKeys == null)
            {
                UpdateAreaDaysTitle();
                return;
            }

            for (int i = 0; i < gvAreas.Rows.Count; i++)
            {
                if (gvAreas.Rows[i].RowType != DataControlRowType.DataRow)
                    continue;
                object key = gvAreas.DataKeys[i].Value;
                if (key != null && Convert.ToInt32(key) == SelectedAreaId)
                {
                    gvAreas.SelectedIndex = i;
                    if (string.IsNullOrWhiteSpace(SelectedAreaName))
                        SelectedAreaName = AreaNameFromRow(gvAreas.Rows[i]);
                    break;
                }
            }

            UpdateAreaDaysTitle();
        }

        private void UpdateAreaDaysTitle()
        {
            if (litAreaDaysTitle == null)
                return;
            string name = SelectedAreaName.Trim();
            litAreaDaysTitle.Text = name.Length == 0
                ? "Delivery Days for Selected Area"
                : "Delivery Days for " + name + " Area";
        }

        private int CurrentSelectedAreaId()
        {
            if (SelectedAreaId > 0)
                return SelectedAreaId;
            if (gvAreas.SelectedDataKey?.Value == null)
                return 0;
            return Convert.ToInt32(gvAreas.SelectedDataKey.Value);
        }

        private void BindAreaDaysGrid()
        {
            try
            {
                int areaId = CurrentSelectedAreaId();
                if (areaId <= 0)
                {
                    gvAreaDays.Visible = false;
                    UpdateAreaDaysTitle();
                    return;
                }

                UpdateAreaDaysTitle();
                gvAreaDays.Visible = true;
                var repo = new AreaPrepDaysRepository();
                var filtered = repo.GetAll("DeliveryOrder, PrepDayOfWeekID")
                    .Where(x => x.AreaID == areaId)
                    .ToList();

                gvAreaDays.DataSource = filtered;
                gvAreaDays.DataBind();
                if (filtered.Count == 0)
                    lblStatus.Text = "No delivery days for this area yet — use Add Prep Day below.";
                else if (lblStatus.Text != null && lblStatus.Text.StartsWith("No delivery days", StringComparison.Ordinal))
                    lblStatus.Text = string.Empty;
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error loading area prep days: " + ex.Message;
            }
        }

        protected void btnAddAreaDay_Click(object sender, EventArgs e)
        {
            try
            {
                DropDownList control1 = FindControlRecursive(gvAreaDays, "ddlPreperationDoW") as DropDownList;
                TextBox control2 = FindControlRecursive(gvAreaDays, "tbxDeliveryDelay") as TextBox;

                if (control1 == null || control2 == null)
                {
                    lblStatus.Text = "Could not find delivery-day fields to add.";
                    return;
                }

                int areaId = CurrentSelectedAreaId();
                if (areaId <= 0)
                {
                    lblStatus.Text = "Select an area first.";
                    return;
                }

                var prepDay = new AreaPrepDays
                {
                    AreaID = areaId,
                    PrepDayOfWeekID = string.IsNullOrEmpty(control1.SelectedValue) ? (byte?)null : Convert.ToByte(control1.SelectedValue),
                    DeliveryDelayDays = string.IsNullOrEmpty(control2.Text) ? (short?)null : Convert.ToInt16(control2.Text),
                    DeliveryOrder = new AreaPrepDaysRepository().GetDeliveryOrderForNewPrepDay(areaId)
                };

                var sql = "INSERT INTO AreaPrepDaysTbl (AreaID, PrepDayOfWeekID, DeliveryDelayDays, DeliveryOrder) VALUES (@a, @p, @d, @o)";
                var p = new List<TrackerSQL.Classes.DBParameter>
                {
                    new TrackerSQL.Classes.DBParameter { ParamName = "@a", DataDbType = System.Data.DbType.Int32, DataValue = prepDay.AreaID },
                    new TrackerSQL.Classes.DBParameter { ParamName = "@p", DataDbType = System.Data.DbType.Byte, DataValue = (object)prepDay.PrepDayOfWeekID ?? DBNull.Value },
                    new TrackerSQL.Classes.DBParameter { ParamName = "@d", DataDbType = System.Data.DbType.Int16, DataValue = (object)prepDay.DeliveryDelayDays ?? DBNull.Value },
                    new TrackerSQL.Classes.DBParameter { ParamName = "@o", DataDbType = System.Data.DbType.Int16, DataValue = (object)prepDay.DeliveryOrder ?? DBNull.Value }
                };
                ExecNonQuery(sql, p);

                RefreshAreaPrepCalendar(areaId);
                BindAreaDaysGrid();
                this.upnlAreas.Update();
            }
            catch (Exception ex)
            {
                this.lblStatus.Text = "Error adding area prep day: " + ex.Message;
            }
        }

        protected void gvAreaDays_OnRowUpdating(object sender, GridViewUpdateEventArgs e)
        {
            // The actual update logic is in gvAreaDays_RowCommand
            // This method just needs to reset the EditIndex
            gvAreaDays.EditIndex = -1;
            BindAreaDaysGrid();
        }

        protected void gvAreaDays_RowEditing(object sender, GridViewEditEventArgs e)
        {
            gvAreaDays.EditIndex = e.NewEditIndex;
            BindAreaDaysGrid();
        }

        protected void gvAreaDays_RowCancelingEdit(object sender, GridViewCancelEditEventArgs e)
        {
            gvAreaDays.EditIndex = -1;
            BindAreaDaysGrid();
        }

        protected void gvAreaDays_RowDeleting(object sender, GridViewDeleteEventArgs e)
        {
            // The actual delete logic is handled in gvAreaDays_RowCommand
            // This method exists to satisfy the event binding
        }

        protected void gvAreaDays_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            try
            {
                if (e.CommandName.Equals("Update") || e.CommandName.Equals("AddAreaDays") || e.CommandName.Equals("AddItem"))
                {
                    GridViewRow gridViewRow = e.CommandName.Equals("Update") ? this.gvAreaDays.Rows[this.gvAreaDays.EditIndex] : this.gvAreaDays.FooterRow;
                    DropDownList control1 = (DropDownList)gridViewRow.FindControl("ddlPreperationDoW");
                    TextBox control2 = (TextBox)gridViewRow.FindControl("tbxDeliveryDelay");
                    var controlId = (HiddenField)gridViewRow.FindControl("AreaPrepDaysIDHidden");

                    int areaId = CurrentSelectedAreaId();
                    if (areaId <= 0)
                    {
                        lblStatus.Text = "Select an area first.";
                        return;
                    }

                    var prepDay = new AreaPrepDays
                    {
                        AreaID = areaId,
                        PrepDayOfWeekID = string.IsNullOrEmpty(control1.SelectedValue) ? (byte?)null : Convert.ToByte(control1.SelectedValue),
                        DeliveryDelayDays = string.IsNullOrEmpty(control2.Text) ? (short?)null : Convert.ToInt16(control2.Text)
                    };

                    if (e.CommandName.Equals("Update"))
                    {
                        prepDay.AreaPrepDaysID = controlId != null ? Convert.ToInt32(controlId.Value) : 0;
                        var sql = "UPDATE AreaPrepDaysTbl SET AreaID=@a, PrepDayOfWeekID=@p, DeliveryDelayDays=@d WHERE AreaPrepDaysID=@id";
                        var p = new List<TrackerSQL.Classes.DBParameter>
                        {
                            new TrackerSQL.Classes.DBParameter { ParamName = "@a", DataDbType = System.Data.DbType.Int32, DataValue = prepDay.AreaID },
                            new TrackerSQL.Classes.DBParameter { ParamName = "@p", DataDbType = System.Data.DbType.Byte, DataValue = (object)prepDay.PrepDayOfWeekID ?? DBNull.Value },
                            new TrackerSQL.Classes.DBParameter { ParamName = "@d", DataDbType = System.Data.DbType.Int16, DataValue = (object)prepDay.DeliveryDelayDays ?? DBNull.Value },
                            new TrackerSQL.Classes.DBParameter { ParamName = "@id", DataDbType = System.Data.DbType.Int32, DataValue = prepDay.AreaPrepDaysID },
                        };
                        ExecNonQuery(sql, p);
                    }
                    else
                    {
                        prepDay.DeliveryOrder = new AreaPrepDaysRepository().GetDeliveryOrderForNewPrepDay(areaId);
                        var sql = "INSERT INTO AreaPrepDaysTbl (AreaID, PrepDayOfWeekID, DeliveryDelayDays, DeliveryOrder) VALUES (@a, @p, @d, @o)";
                        var p = new List<TrackerSQL.Classes.DBParameter>
                        {
                            new TrackerSQL.Classes.DBParameter { ParamName = "@a", DataDbType = System.Data.DbType.Int32, DataValue = prepDay.AreaID },
                            new TrackerSQL.Classes.DBParameter { ParamName = "@p", DataDbType = System.Data.DbType.Byte, DataValue = (object)prepDay.PrepDayOfWeekID ?? DBNull.Value },
                            new TrackerSQL.Classes.DBParameter { ParamName = "@d", DataDbType = System.Data.DbType.Int16, DataValue = (object)prepDay.DeliveryDelayDays ?? DBNull.Value },
                            new TrackerSQL.Classes.DBParameter { ParamName = "@o", DataDbType = System.Data.DbType.Int16, DataValue = (object)prepDay.DeliveryOrder ?? DBNull.Value }
                        };
                        ExecNonQuery(sql, p);
                    }

                    this.gvAreaDays.EditIndex = -1;
                    RefreshAreaPrepCalendar(areaId);
                    BindAreaDaysGrid();
                    this.upnlAreas.Update();
                }
                else if (e.CommandName.Equals("Delete"))
                {
                    var controlId = (HiddenField)((Control)e.CommandSource).NamingContainer.FindControl("AreaPrepDaysIDHidden");
                    int id = controlId != null ? Convert.ToInt32(controlId.Value) : 0;
                    int areaId = CurrentSelectedAreaId();
                    var sql = "DELETE FROM AreaPrepDaysTbl WHERE AreaPrepDaysID=@id";
                    var p = new List<TrackerSQL.Classes.DBParameter>
                    {
                        new TrackerSQL.Classes.DBParameter { ParamName = "@id", DataDbType = System.Data.DbType.Int32, DataValue = id }
                    };
                    ExecNonQuery(sql, p);
                    RefreshAreaPrepCalendar(areaId);
                    BindAreaDaysGrid();
                    this.upnlAreas.Update();
                }
            }
            catch (Exception ex)
            {
                this.lblStatus.Text = "Error updating area prep days: " + ex.Message;
            }
        }

        private static void RefreshAreaPrepCalendar(int areaId)
        {
            if (areaId <= 0)
                return;
            try
            {
                new TrackerTools().RefreshNextPreparationDateForArea(areaId);
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.Orders,
                    "Lookups: refresh area prep dates failed for AreaID " + areaId + ": " + ex.Message);
            }
        }

        private void BindDeliveryDays()
        {
            if (ltrlDeliveryDays == null)
                return;

            try
            {
                ltrlDeliveryDays.Text = RenderDeliveryDays(new AreaWeekBoardManager().Build());
            }
            catch (Exception ex)
            {
                ltrlDeliveryDays.Text = string.Empty;
                SetLookupStatus("Error loading delivery days: " + ex.Message, true);
            }
        }

        /// <summary>Day shown: the one last picked, else today when it has deliveries, else the first day with deliveries.</summary>
        private int ResolveDeliveryDaysDay(AreaWeekBoard board)
        {
            if (int.TryParse(hdnDeliveryDaysDay?.Value, out int picked) && (picked == 0 || board.Days.Any(d => d.DayOfWeekID == picked)))
                return picked;

            int today = (int)DateTime.Today.DayOfWeek + 1;
            if (board.Days.Any(d => d.DayOfWeekID == today && d.Cards.Count > 0))
                return today;

            return (board.Days.FirstOrDefault(d => d.Cards.Count > 0) ?? board.Days.First()).DayOfWeekID;
        }

        private string RenderDeliveryDays(AreaWeekBoard board)
        {
            int activeDay = ResolveDeliveryDaysDay(board);
            hdnDeliveryDaysDay.Value = activeDay.ToString(CultureInfo.InvariantCulture);

            var html = new System.Text.StringBuilder();
            html.AppendFormat("<div class=\"delivery-days\" data-order-field=\"{0}\" data-day-field=\"{1}\" data-open-field=\"{2}\" data-open-button=\"{3}\" data-tabs=\"{4}\" data-areas-tab=\"{5}\">",
                hdnDeliveryDaysOrder.ClientID, hdnDeliveryDaysDay.ClientID, hdnOpenAreaId.ClientID, btnOpenArea.ClientID,
                tabcLookup.ClientID, tabcLookup.Tabs.IndexOf(tabpnlAreas));

            html.Append("<div class=\"delivery-days-picker\">");
            foreach (var day in board.Days)
            {
                string cssClass = "delivery-days-pick"
                    + (day.DayOfWeekID == activeDay ? " is-active" : string.Empty)
                    + (day.Cards.Count == 0 ? " is-empty" : string.Empty);
                string warning = day.PromiseGaps.Count > 0
                    ? "<span class=\"delivery-days-pick-warn\" title=\"Website promises not met on this day\">&#9888;</span>"
                    : string.Empty;
                html.AppendFormat("<button type=\"button\" class=\"{0}\" data-dow=\"{1}\">{2}<span class=\"delivery-days-pick-count\">{3}</span>{4}</button>",
                    cssClass, day.DayOfWeekID, day.DayName, day.Cards.Count, warning);
            }
            html.AppendFormat("<button type=\"button\" class=\"delivery-days-pick is-all{0}\" data-dow=\"0\" title=\"Every area in delivery order\">All areas"
                + "<span class=\"delivery-days-pick-count\">{1}</span></button>",
                activeDay == 0 ? " is-active" : string.Empty, board.AllAreas.Cards.Count);
            html.Append("</div>");

            if (board.Unassigned.Count > 0)
            {
                html.Append("<p class=\"delivery-days-note\"><strong>No delivery day:</strong> ")
                    .Append(string.Join(", ", board.Unassigned.Select(a => DeliveryDaysOpenLink(a.AreaID, a.AreaName))))
                    .Append(". These areas have no prep days, so they never appear on a delivery sheet.</p>");
            }

            bool canEditPromises = CanEditPromiseRules();
            foreach (var day in board.Days)
                RenderDeliveryDay(html, day, day.DayOfWeekID == activeDay, canEditPromises);
            RenderDeliveryDay(html, board.AllAreas, activeDay == 0, canEditPromises);

            html.Append("</div>");
            return html.ToString();
        }

        /// <summary>Delivery Promise Rules (System Tools) is for administrators only.</summary>
        private bool CanEditPromiseRules()
        {
            var user = Context?.User;
            return user != null && user.Identity != null && user.Identity.IsAuthenticated &&
                   (user.IsInRole("Administrators") || user.IsInRole("Admin"));
        }

        private static void RenderDeliveryDay(System.Text.StringBuilder html, AreaWeekDay day, bool active, bool canEditPromises)
        {
            bool allAreas = day.DayOfWeekID == 0;
            string dayName = allAreas ? "All areas" : AreaWeekBoardManager.FullDayName(day.DayOfWeekID);
            html.AppendFormat("<section class=\"delivery-days-day{0}\" data-dow=\"{1}\">", active ? " is-active" : string.Empty, day.DayOfWeekID);
            html.AppendFormat("<h4 class=\"delivery-days-title\">{0} <span>{1} area{2}</span></h4>",
                dayName, day.Cards.Count, day.Cards.Count == 1 ? string.Empty : "s");
            if (allAreas)
                html.Append("<p class=\"delivery-days-note\">Every area in delivery order. Each day lists its areas in this same order, "
                    + "so moving an area here moves it on all of its days.</p>");

            int position = 0;
            if (day.Cards.Count == 0)
            {
                html.AppendFormat("<p class=\"delivery-days-empty\">No areas are normally delivered on {0}.</p>", dayName);
            }
            else
            {
                html.AppendFormat("<ol class=\"delivery-days-list\" data-dow=\"{0}\">", day.DayOfWeekID);
                foreach (var card in day.Cards)
                    RenderDeliveryDaysRow(html, card, ++position, day.DayOfWeekID, dayName, allAreas, false, canEditPromises);
                html.Append("</ol>");
            }

            if (!allAreas && day.OffDayCards.Count > 0)
            {
                html.AppendFormat("<p class=\"delivery-days-offday-note\"><span class=\"delivery-days-offday-icon\">?</span> "
                    + "<strong>Not normally delivered on {0}.</strong> If one of these areas has a {0} delivery, it goes on the delivery sheet {1}in this order.",
                    dayName, day.Cards.Count > 0 ? "after the areas above, " : string.Empty);
                if (day.OffDayCards.Any(c => !string.IsNullOrEmpty(c.PromiseText)))
                    html.AppendFormat(" <span class=\"delivery-days-offday-promise\">Red: the website promises {0} delivery for that area. Add a prep day that delivers on {0} (click the area), or change the promise rule.</span>", dayName);
                html.Append("</p>");

                html.AppendFormat("<ol class=\"delivery-days-list is-offday\" data-dow=\"{0}\" data-group=\"off\" data-start=\"{1}\">", day.DayOfWeekID, position);
                foreach (var card in day.OffDayCards)
                    RenderDeliveryDaysRow(html, card, ++position, day.DayOfWeekID, dayName, false, true, canEditPromises);
                html.Append("</ol>");
            }

            var areasListed = new HashSet<int>(day.Cards.Concat(day.OffDayCards).Select(c => c.AreaID));
            var promisedWithoutPrepDays = day.PromiseGaps.Where(g => !areasListed.Contains(g.AreaID)).ToList();
            if (promisedWithoutPrepDays.Count > 0)
            {
                html.AppendFormat("<p class=\"delivery-days-note\">The website also promises {0} delivery for areas with no prep days: ", dayName);
                html.Append(string.Join(", ", promisedWithoutPrepDays.Select(g => DeliveryDaysOpenLink(g.AreaID, g.AreaName)
                    + (canEditPromises ? " (<a href=\"" + PromiseRulesUrl(g.AreaName) + "\" target=\"_blank\">promise rules</a>)" : string.Empty))));
                html.Append(".</p>");
            }

            html.Append("</section>");
        }

        /// <param name="offDay">Grey row: the area is not normally delivered on this day.</param>
        private static void RenderDeliveryDaysRow(System.Text.StringBuilder html, AreaWeekCard card, int position, int dayOfWeekId, string dayName,
            bool allAreas, bool offDay, bool canEditPromises)
        {
            bool promised = !string.IsNullOrEmpty(card.PromiseText);
            string cssClass = "delivery-days-row"
                + (card.DuplicateOnDay ? " is-duplicate" : string.Empty)
                + (offDay ? " is-offday" : string.Empty)
                + (offDay && promised ? " is-promise-gap" : string.Empty);
            string prep = allAreas || offDay
                ? "delivered " + (card.DeliveryDays.Count == 0 ? "never" : string.Join(", ", card.DeliveryDays.Select(AreaWeekBoardManager.DayName)))
                : string.Join("; ", card.Preps.Select(p => p.DeliveryDelayDays == 0
                    ? "prepped and delivered on " + dayName
                    : string.Format("prepped {0}, {1} day{2} to deliver", AreaWeekBoardManager.FullDayName(p.PrepDayOfWeekID),
                        p.DeliveryDelayDays, p.DeliveryDelayDays == 1 ? string.Empty : "s")));

            html.AppendFormat("<li class=\"{0}\" draggable=\"true\" data-id=\"{1}\">", cssClass, card.AreaID);
            html.Append("<span class=\"delivery-days-grip\" title=\"Drag to move\">&#8942;&#8942;</span>");
            html.AppendFormat("<span class=\"delivery-days-pos\">{0}</span>", position);
            if (offDay)
                html.AppendFormat("<span class=\"delivery-days-offday-icon\" title=\"Not normally delivered on {0}\">?</span>", dayName);
            html.Append(DeliveryDaysOpenLink(card.AreaID, card.AreaName));
            html.AppendFormat("<span class=\"delivery-days-prep\">{0}</span>", HttpUtility.HtmlEncode(prep));
            html.Append("<span class=\"delivery-days-tags\">");
            if (promised)
            {
                string promiseTitle = offDay
                    ? string.Format("The website promises {0} delivery for {1}, but none of this area's prep days deliver on {0}", dayName, card.PromiseText)
                    : string.Format("The website promises {0} delivery for {1}", dayName, card.PromiseText);
                string tagClass = offDay ? "delivery-days-tag is-promise-gap" : "delivery-days-tag is-promise";
                string tagText = offDay ? "website promises " + AreaWeekBoardManager.DayName(dayOfWeekId) : "on website";
                if (canEditPromises)
                    html.AppendFormat("<a class=\"{0}\" href=\"{1}\" target=\"_blank\" title=\"{2} — click to open its promise rules\">{3}</a>",
                        tagClass, PromiseRulesUrl(card.AreaName), HttpUtility.HtmlAttributeEncode(promiseTitle), HttpUtility.HtmlEncode(tagText));
                else
                    html.AppendFormat("<span class=\"{0}\" title=\"{1}\">{2}</span>",
                        tagClass, HttpUtility.HtmlAttributeEncode(promiseTitle), HttpUtility.HtmlEncode(tagText));
            }
            if (card.DuplicateOnDay)
                html.AppendFormat("<span class=\"delivery-days-tag is-error\" title=\"Two of this area's prep days deliver on {0}. Check its prep days.\">twice</span>", dayName);
            html.Append("</span>");
            html.Append("<span class=\"delivery-days-move\"><button type=\"button\" class=\"delivery-days-up\" title=\"Move up\">&#9650;</button>"
                + "<button type=\"button\" class=\"delivery-days-down\" title=\"Move down\">&#9660;</button></span>");
            html.Append("</li>");
        }

        private static string DeliveryDaysOpenLink(int areaId, string areaName)
        {
            return string.Format("<a href=\"#\" class=\"delivery-days-open\" data-area=\"{0}\" title=\"Edit this area's prep days\">{1}</a>",
                areaId, HttpUtility.HtmlEncode(areaName));
        }

        private static string PromiseRulesUrl(string areaName)
        {
            return HttpUtility.HtmlAttributeEncode("../Tools/DeliveryPromiseRules.aspx?q=" + HttpUtility.UrlEncode(areaName ?? string.Empty));
        }

        protected void btnDeliveryDaysSave_Click(object sender, EventArgs e)
        {
            string posted = hdnDeliveryDaysOrder?.Value ?? string.Empty;
            hdnDeliveryDaysOrder.Value = string.Empty;
            if (string.IsNullOrWhiteSpace(posted))
            {
                SetLookupStatus("No delivery order changes to save.", null);
                return;
            }

            try
            {
                var manager = new AreaWeekBoardManager();
                var savedDays = new List<string>();
                int savedAreas = 0;
                foreach (string dayPart in posted.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] pieces = dayPart.Split(':');
                    if (pieces.Length != 2)
                        continue;
                    bool offDay = pieces[0].EndsWith("off", StringComparison.Ordinal);
                    if (!int.TryParse(offDay ? pieces[0].Substring(0, pieces[0].Length - 3) : pieces[0], out int dayOfWeekId))
                        continue;

                    var ids = pieces[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => int.TryParse(s, out int id) ? id : 0)
                        .Where(id => id > 0)
                        .ToList();
                    int saved = manager.SaveDayOrder(dayOfWeekId, ids, offDay);
                    if (saved > 0)
                    {
                        savedAreas += saved;
                        savedDays.Add(dayOfWeekId == 0 ? "all areas"
                            : AreaWeekBoardManager.FullDayName(dayOfWeekId) + (offDay ? " (not normally delivered)" : string.Empty));
                    }
                }

                AppLogger.WriteLog(SystemConstants.LogTypes.System,
                    "Lookups: area delivery order saved from " + string.Join(", ", savedDays) + " (" + savedAreas + " areas moved).");
                SetLookupStatus(savedDays.Count == 0
                    ? "Nothing saved — the list may be out of date. Undo Changes to reload it."
                    : "Delivery order saved (" + string.Join(", ", savedDays) + "). Areas are renumbered 10, 20, 30 ... in that order.",
                    savedDays.Count == 0 ? (bool?)true : false);

                _areaDeliveryOrders = null;
                BindAreasGrid();
                if (gvAreaDays.Visible)
                    BindAreaDaysGrid();
                upnlAreas.Update();
            }
            catch (Exception ex)
            {
                SetLookupStatus("Error saving delivery order: " + ex.Message, true);
            }
        }

        protected void btnDeliveryDaysReset_Click(object sender, EventArgs e)
        {
            hdnDeliveryDaysOrder.Value = string.Empty;
            SetLookupStatus("Delivery days reloaded.", null);
        }

        /// <summary>Area link on the Delivery Days tab: select that area on the Areas tab and show its prep days.</summary>
        protected void btnOpenArea_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(hdnOpenAreaId?.Value, out int areaId) || areaId <= 0)
                return;

            if (tbxAreaSearch != null)
                tbxAreaSearch.Text = string.Empty;

            string sortBy = ViewState["AreasSortExpression"] as string ?? "AreaName";
            var areas = new AreasRepository().GetAll(sortBy);
            int index = areas.FindIndex(a => a.AreaID == areaId);
            if (index < 0)
                return;

            RememberSelectedArea(areaId, areas[index].AreaName);
            gvAreas.EditIndex = -1;
            gvAreas.PageIndex = index / gvAreas.PageSize;
            BindAreasGrid();
            gvAreaDays.EditIndex = -1;
            gvAreaDays.Visible = true;
            BindAreaDaysGrid();
            upnlAreas.Update();
        }

        private Dictionary<int, int?> _areaDeliveryOrders;

        /// <summary>Areas grid: the area's delivery order (set on the Delivery Days tab); blank when it has no prep days.</summary>
        public string GetAreaDeliveryOrderText(object areaId)
        {
            if (areaId == null || areaId == DBNull.Value || !int.TryParse(areaId.ToString(), out int id))
                return string.Empty;

            if (_areaDeliveryOrders == null)
                _areaDeliveryOrders = new AreaWeekBoardManager().GetAreaDeliveryOrders();

            return _areaDeliveryOrders.TryGetValue(id, out int? order) && order.HasValue
                ? order.Value.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
        }

        /// <summary>Areas grid: the area's own pill code, or the automatic one in grey when blank.</summary>
        public string GetAreaCodeHtml(object areaName, object shortCode)
        {
            string ownCode = shortCode == null || shortCode == DBNull.Value ? string.Empty : shortCode.ToString().Trim();
            if (ownCode.Length > 0)
                return HttpUtility.HtmlEncode(ownCode);

            string autoCode = AreaPill.Abbreviation(areaName == null || areaName == DBNull.Value ? string.Empty : areaName.ToString());
            return autoCode.Length == 0
                ? string.Empty
                : "<span class=\"area-code-auto\" title=\"Automatic code (edit the area to set your own)\">" + HttpUtility.HtmlEncode(autoCode) + "</span>";
        }

        private static string NormaliseAreaShortCode(TextBox box)
        {
            string code = (box?.Text ?? string.Empty).Trim();
            if (code.Length > 5)
                code = code.Substring(0, 5);
            return code.Length == 0 ? null : code;
        }

        public string GetPrepDayName(object prepDayOfWeekId)
        {
            if (prepDayOfWeekId == null || prepDayOfWeekId == DBNull.Value)
                return string.Empty;

            if (!int.TryParse(prepDayOfWeekId.ToString(), out int dayId) || dayId < 1 || dayId > 7)
                return string.Empty;

            string[] names =
            {
                "", "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"
            };
            return names[dayId];
        }

        public string GetDeliveryDay(string pPredDoW, string pDeliveryDelay)
        {
            int result1 = 0;
            int result2 = 0;
            if (!int.TryParse(pPredDoW, out result1))
                result1 = 1;
            if (!int.TryParse(pDeliveryDelay, out result2))
                result2 = 1;
            int num = result1 + result2;
            string[] strArray = new string[7]
            {"Sun",
                "Mon",
                "Tue",
                "Wed",
                "Thu",
                "Fri",
                "Sat"
            };
            if (num > 7)
                num -= 7;
            return strArray[num - 1];
        }

        protected void gvInvoiceTypes_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName.Equals("Edit") || e.CommandName.Equals("Update") || e.CommandName.Equals("Cancel"))
                return;

            if (e.CommandName.Equals("AddItem") || e.CommandName.Equals("Add") || e.CommandName.Equals("Insert"))
            {
                try
                {
                    GridViewRow namingContainer = (GridViewRow)((Control)e.CommandSource).NamingContainer;
                    if (namingContainer == null)
                        return;

                    TextBox controlTypeDesc = (TextBox)namingContainer.FindControl("InvoiceTypeDescTextBox");
                    if (controlTypeDesc == null || string.IsNullOrEmpty(controlTypeDesc.Text))
                    {
                        SetLookupStatus("Enter an invoice type description before adding.", true);
                        gvInvoiceTypesUpdatePanel?.Update();
                        return;
                    }

                    CheckBox controlEnabled = (CheckBox)namingContainer.FindControl("EnabledCheckBox");
                    TextBox controlNotes = (TextBox)namingContainer.FindControl("NotesTextBox");
                    TextBox controlPillLabel = (TextBox)namingContainer.FindControl("PillLabelTextBox");
                    TextBox controlPillColour = (TextBox)namingContainer.FindControl("PillColourTextBox");
                    TextBox controlPillIcon = (TextBox)namingContainer.FindControl("PillIconTextBox");

                    if (!OrderFlagPill.IsValidColour(controlPillColour?.Text))
                    {
                        SetLookupStatus("Pill colour must be #rgb, #rrggbb or a colour name (e.g. purple).", true);
                        gvInvoiceTypesUpdatePanel?.Update();
                        return;
                    }

                    var invoiceType = new InvoiceType
                    {
                        InvoiceTypeDesc = controlTypeDesc.Text,
                        Enabled = controlEnabled != null && controlEnabled.Checked,
                        Notes = controlNotes != null ? controlNotes.Text : string.Empty,
                        PillLabel = controlPillLabel?.Text?.Trim(),
                        PillColour = controlPillColour?.Text?.Trim(),
                        PillIcon = controlPillIcon?.Text?.Trim()
                    };

                    new InvoiceTypesRepository().Insert(invoiceType);
                    gvInvoiceTypes.EditIndex = -1;
                    BindInvoiceTypesGrid();
                    SetLookupStatus("Invoice type added.", false);
                    gvInvoiceTypesUpdatePanel?.Update();
                }
                catch (Exception ex)
                {
                    SetLookupStatus("Error adding invoice type: " + ex.Message, true);
                    gvInvoiceTypesUpdatePanel?.Update();
                }
            }
        }

        protected void gvPriceLevels_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            GridViewRow namingContainer = (GridViewRow)((Control)e.CommandSource).NamingContainer;
            if (namingContainer == null)
                return;
            TextBox controlDesc = (TextBox)namingContainer.FindControl("PriceLevelDescTextBox");
            if (controlDesc == null || string.IsNullOrEmpty(controlDesc.Text))
                return;
            
            TextBox controlFactor = (TextBox)namingContainer.FindControl("PricingFactorTextBox");
            CheckBox controlEnabled = (CheckBox)namingContainer.FindControl("EnabledCheckBox");
            TextBox controlNotes = (TextBox)namingContainer.FindControl("NotesTextBox");
            var controlID = (HiddenField)namingContainer.FindControl("hdnPriceLevelID");
            
            var priceLevel = new PriceLevel
            {
                PriceLevelID = controlID != null ? Convert.ToInt32(controlID.Value) : 0,
                PriceLevelDesc = controlDesc.Text,
                PricingFactor = controlFactor != null ? (double)Convert.ToSingle(controlFactor.Text) : 1.0,
                Enabled = controlEnabled != null && controlEnabled.Checked,
                Notes = controlNotes != null ? controlNotes.Text : string.Empty
            };
            
            var repo = new PriceLevelsRepository();
            
            if (e.CommandName.Equals("Add") || e.CommandName.Equals("Insert"))
                repo.Insert(priceLevel);
            else if (e.CommandName.Equals("Update"))
                repo.Update(priceLevel);
            else if (e.CommandName.Equals("Delete"))
                repo.Delete(priceLevel.PriceLevelID);
                
            BindPriceLevelsGrid();
        }

        protected void gvPaymentTerms_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            GridViewRow namingContainer = (GridViewRow)((Control)e.CommandSource).NamingContainer;
            if (namingContainer == null)
                return;
            var controlDesc = (TextBox)namingContainer.FindControl("PaymentTermDescTextBox");
            if (controlDesc == null || string.IsNullOrEmpty(controlDesc.Text))
                return;
            
            var controlPaymentDays = (TextBox)namingContainer.FindControl("PaymentDaysTextBox");
            var controlDayOfMonth = (TextBox)namingContainer.FindControl("DayOfMonthTextBox");
            var controlUseDays = (CheckBox)namingContainer.FindControl("UseDaysCheckBox");
            var controlEnabled = (CheckBox)namingContainer.FindControl("EnabledCheckBox");
            var controlNotes = (TextBox)namingContainer.FindControl("NotesTextBox");
            var controlPaymentTermID = (HiddenField)namingContainer.FindControl("PaymentTermIDHidden");
            
            var paymentTerm = new PaymentTerm
            {
                PaymentTermID = controlPaymentTermID != null ? Convert.ToInt32(controlPaymentTermID.Value) : 0,
                PaymentTermDesc = controlDesc.Text,
                PaymentDays = controlPaymentDays != null ? Convert.ToInt32(controlPaymentDays.Text) : 0,
                DayOfMonth = controlDayOfMonth != null ? Convert.ToInt32(controlDayOfMonth.Text) : 0,
                UseDays = controlUseDays != null && controlUseDays.Checked,
                Enabled = controlEnabled == null || controlEnabled.Checked,
                Notes = controlNotes != null ? controlNotes.Text : string.Empty
            };
            
            var repo = new PaymentTermsRepository();
            
            if (e.CommandName.Equals("Add") || e.CommandName.Equals("Insert"))
                repo.Insert(paymentTerm);
            else if (e.CommandName.Equals("Update"))
                repo.Update(paymentTerm);
            else if (e.CommandName.Equals("Delete"))
                repo.Delete(paymentTerm.PaymentTermID);
                
            BindPaymentTermsGrid();
        }

        private static Control FindControlRecursive(Control root, string id)
        {
            if (root == null || string.IsNullOrEmpty(id))
                return null;

            if (string.Equals(root.ID, id, StringComparison.Ordinal))
                return root;

            foreach (Control child in root.Controls)
            {
                Control found = FindControlRecursive(child, id);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}
