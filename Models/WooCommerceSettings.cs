using System;

namespace TrackerSQL.Models
{
    /// <summary>
    /// WooCommerce integration settings (companion singleton). Secrets stored encrypted.
    /// </summary>
    public class WooCommerceSettings
    {
        public int SettingsID { get; set; } = 1;
        public string StoreBaseUrl { get; set; }
        public string AdminBaseUrl { get; set; }
        public string ConsumerKeyEncrypted { get; set; }
        public string ConsumerSecretEncrypted { get; set; }
        public bool IntegrationEnabled { get; set; }
        public bool WizardCompleted { get; set; }
        public DateTime? LastConnectionTestUtc { get; set; }
        public bool? LastConnectionTestOk { get; set; }
        public DateTime? LastItemsSyncUtc { get; set; }
        public DateTime? LastOrdersSyncUtc { get; set; }
        public string LastOrdersSyncOrderNumber { get; set; }
        public DateTime? LastContactsSyncUtc { get; set; }
        public bool PushEnabledStateToWoo { get; set; } = true;
        public string DisableScopeDefault { get; set; } = "MappedOnly";
        public bool PullStockQtyEnabled { get; set; }
        public string CategoryFilterMode { get; set; } = "All";
        public string GuestCheckoutContactMode { get; set; } = "ZZName";
        public string DispatchDeliveryPersonIds { get; set; } = "5,7";
        public bool TrackingNumberRequired { get; set; } = true;
        public string DispatchedWooStatus { get; set; } = "processing";
        public bool AutoCompleteOnWooCompleted { get; set; }
        /// <summary>When postcode is not in any configured range (order import).</summary>
        public int? DefaultImportAreaID { get; set; }
        /// <summary>Include province/state in semicolon billing address on import.</summary>
        public bool ImportAddressIncludeProvince { get; set; }
        /// <summary>Include country in semicolon billing address on import.</summary>
        public bool ImportAddressIncludeCountry { get; set; }
        /// <summary>Drop repeated suburb/city tokens (e.g. Claremont; Claremont).</summary>
        public bool ImportAddressDeduplicateSuburb { get; set; } = true;
        /// <summary>When delivery area name contains Cape Town, remove standalone Cape Town tokens.</summary>
        public bool ImportAddressStripCapeTown { get; set; } = true;
        /// <summary>Title-case imported billing address lines.</summary>
        public bool ImportAddressTitleCase { get; set; } = true;
        /// <summary>
        /// When true, confirmation email also writes expected delivery date as a private Woo order note.
        /// </summary>
        public bool WriteExpectedDeliveryToWoo { get; set; }
        /// <summary>Replace +27 with 0 on imported phone numbers.</summary>
        public bool ImportPhoneReplacePlus27 { get; set; } = true;
        /// <summary>Format SA phones as aaa bbb-cccc.</summary>
        public bool ImportPhoneFormatSa { get; set; } = true;
        /// <summary>
        /// Tracker ItemsTbl.ItemID for the Notes line added when Woo SKUs are written to order notes.
        /// </summary>
        public int? ImportNotesItemID { get; set; }
        /// <summary>
        /// When Woo has a company and the matched contact name differs:
        /// UpdateName = rename contact company; CareOfPrefix = keep name, prefix billing with "c/o Company;".
        /// </summary>
        public string ImportCompanyNameMode { get; set; } = "CareOfPrefix";
        /// <summary>SkuOnly or SkuAndName for gear/unmapped lines written to order Notes.</summary>
        public string ImportNoteLineFormat { get; set; } = "SkuAndName";
        /// <summary>
        /// Obsolete — replaced by ImportNotePartOrder. Kept for older DBs until migrated.
        /// </summary>
        public string ImportZzNameNoteLayout { get; set; } = "NameGearAddressMeta";
        /// <summary>
        /// Comma-separated order of note parts for all Woo imports (skip when unavailable):
        /// Name, Gear, Address, WooPay, Email, CustomerNote, ContactCreated.
        /// </summary>
        public string ImportNotePartOrder { get; set; } =
            "Name,Gear,Address,WooPay,Email,CustomerNote,ContactCreated";
        /// <summary>When false (default), Order Done stores waybill on the order UI / WooOrderInfo only — not in Notes.</summary>
        public bool AppendTrackingToOrderNotes { get; set; }
        /// <summary>
        /// On opening Woo Order Import (when no session preview): None, SinceLastSync (default), Today, or ThisWeek (last 7 days).
        /// </summary>
        public string ImportAutoPullMode { get; set; } = "SinceLastSync";
        /// <summary>Comma-separated words; Woo shipping method title containing any → Collect (shop) on import.</summary>
        public string ImportCollectShippingKeywords { get; set; } = "collect,buiten";
        /// <summary>
        /// When true (default), opening New Order checks Woo for orders newer than the max imported Woo ID.
        /// </summary>
        public bool CheckNewOrdersOnNewOrder { get; set; } = true;
        /// <summary>
        /// When true (default), Order Done (office or driver app) sets the Woo order to Completed.
        /// Courier / dispatch orders stay open (waybill note only).
        /// </summary>
        public bool CompleteWooOrderOnDone { get; set; } = true;
        /// <summary>When true, staff are prompted to invite qualifying contacts after N completed Woo-linked orders.</summary>
        public bool QuaffeeLoversEnabled { get; set; }
        /// <summary>Completed Woo-linked Tracker orders (Done) before an invite is offered. Default 3.</summary>
        public int QuaffeeLoversOrderThreshold { get; set; } = 3;
        /// <summary>WooCommerce customer role slug on the shop (default member).</summary>
        public string QuaffeeLoversWooRole { get; set; } = "member";
        /// <summary>WordPress admin username used with an application password to grant/remove customer roles.</summary>
        public string WordPressRoleGrantUsername { get; set; }
        /// <summary>Encrypted WordPress application password for role changes (not the WC REST key).</summary>
        public string WordPressRoleGrantAppPasswordEncrypted { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string UpdatedBy { get; set; }
    }
}
