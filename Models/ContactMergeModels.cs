using System;
using System.Collections.Generic;

namespace TrackerSQL.Models
{
    [Serializable]
    public class ContactMergeHit
    {
        public int ContactID { get; set; }
        public string CompanyName { get; set; }
        public string PersonName { get; set; }
        public string EmailAddress { get; set; }
        public bool Enabled { get; set; }
        public int OrderCount { get; set; }
        public DateTime? LastOrderDate { get; set; }

        public string EnabledText => Enabled ? "Yes" : "No";

        public string LastOrderText =>
            LastOrderDate.HasValue ? LastOrderDate.Value.ToString("yyyy-MM-dd") : "—";

        public string ChoiceText
        {
            get
            {
                string name = string.IsNullOrWhiteSpace(CompanyName) ? PersonName : CompanyName;
                if (string.IsNullOrWhiteSpace(name))
                    name = "Contact " + ContactID;
                return name.Trim() + " (ID " + ContactID + ") — latest order " + LastOrderText;
            }
        }
    }

    public class ContactMergeSide
    {
        public int ContactID { get; set; }
        public string CompanyName { get; set; }
        public string PersonName { get; set; }
        public string EmailAddress { get; set; }
        public string AltEmailAddress { get; set; }
        public string PhoneNumber { get; set; }
        public string CellNumber { get; set; }
        public string PostalCode { get; set; }
        public string BillingAddress { get; set; }
        public bool Enabled { get; set; }
        public int OrderCount { get; set; }
        public int ItemUsageCount { get; set; }
        public int ServiceUsageCount { get; set; }
        public int RecurringOrderCount { get; set; }
    }

    public class ContactMergePreview
    {
        public bool Ok { get; set; }
        public string Message { get; set; }
        public ContactMergeSide Keep { get; set; }
        public ContactMergeSide Disable { get; set; }
        public List<string> Reasons { get; set; } = new List<string>();
        public List<ContactMergeFieldChoice> Choices { get; set; } = new List<ContactMergeFieldChoice>();
    }

    [Serializable]
    public class ContactMergeFieldChoice
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public string Selected { get; set; }
        public List<ContactMergeOption> Options { get; set; } = new List<ContactMergeOption>();
    }

    [Serializable]
    public class ContactMergeOption
    {
        public string Value { get; set; }
        public string Text { get; set; }
    }

    public class ContactMergeResult
    {
        public bool Succeeded { get; set; }
        public string Message { get; set; }
        public int OrdersMoved { get; set; }
        public int ItemUsageMoved { get; set; }
        public int ServiceUsageMoved { get; set; }
        public int RecurringOrdersMoved { get; set; }
    }
}
