using System.Collections.Generic;

namespace TrackerSQL.Models
{
    public class ContactDuplicateScanOptions
    {
        public bool IncludeDisabled { get; set; }
        public bool MatchCompany { get; set; }
        public bool MatchEmail { get; set; }
        public bool MatchCell { get; set; }
        public bool MatchAddress { get; set; }
    }

    public class ContactDuplicateMember
    {
        public int ContactID { get; set; }
        public string CompanyName { get; set; }
        public string PersonName { get; set; }
        public string EmailAddress { get; set; }
        public string CellNumber { get; set; }
        public string BillingAddress { get; set; }
        public string PostalCode { get; set; }
        public bool Enabled { get; set; }
        public string EnabledText { get; set; }
        /// <summary>Which field on this contact produced the match (billing, deliver-to, alt email, phone).</summary>
        public string Where { get; set; }
        public string MatchedValue { get; set; }
        public string ContactUrl { get; set; }
    }

    public class ContactDuplicateGroup
    {
        public string Kind { get; set; }
        public string KindLabel { get; set; }
        public string SharedValue { get; set; }
        public string MergeUrl { get; set; }
        public string MergeNote { get; set; }
        public List<ContactDuplicateMember> Members { get; set; }
        public int Count { get { return Members == null ? 0 : Members.Count; } }
    }

    public class ContactDuplicateScanResult
    {
        public List<ContactDuplicateGroup> Groups { get; set; }
        public int ContactsRead { get; set; }
        public int CompanyGroups { get; set; }
        public int EmailGroups { get; set; }
        public int CellGroups { get; set; }
        public int AddressGroups { get; set; }
        public bool Truncated { get; set; }
        public string Error { get; set; }
    }
}
