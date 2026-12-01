using System;
using System.Collections.Generic;
using System.Text;
using System.Web;
using TrackerSQL.Classes;
using TrackerSQL.Models;
using TrackerSQL.Repositories;

namespace TrackerSQL.Managers
{
    /// <summary>Existing contacts that share a company name, email, or mobile with a contact about to be created.</summary>
    public sealed class ContactDuplicateSet
    {
        public List<Contact> Company { get; set; }
        public List<Contact> Email { get; set; }
        public List<Contact> Cell { get; set; }

        public bool Any
        {
            get
            {
                return (Company != null && Company.Count > 0)
                    || (Email != null && Email.Count > 0)
                    || (Cell != null && Cell.Count > 0);
            }
        }

        public Contact MergeTarget
        {
            get { return Prefer(Email) ?? Prefer(Cell) ?? Prefer(Company); }
        }

        private static Contact Prefer(List<Contact> hits)
        {
            if (hits == null)
                return null;

            Contact disabled = null;
            foreach (Contact contact in hits)
            {
                if (contact == null || contact.ContactID <= 0)
                    continue;
                if (contact.ContactID == SystemConstants.CustomerConstants.SundryCustomerID)
                    continue;
                if (contact.Enabled != false)
                    return contact;
                if (disabled == null)
                    disabled = contact;
            }

            return disabled;
        }
    }

    public sealed class ContactDuplicateChecker
    {
        private readonly ContactsRepository _contacts = new ContactsRepository();

        public ContactDuplicateSet Find(string company, string email, string altEmail, string cell, int? excludeContactId)
        {
            int sundry = (int)SystemConstants.CustomerConstants.SundryCustomerID;
            return new ContactDuplicateSet
            {
                Company = Without(excludeContactId, sundry, _contacts.FindByCompanyNameExact(company, excludeContactId)),
                Email = Without(excludeContactId, sundry, _contacts.FindByAnyEmailExact(email, altEmail)),
                Cell = Without(excludeContactId, sundry, _contacts.FindByCellDigits(CellKeys(cell), excludeContactId))
            };
        }

        public static bool IsConfirmed(string typed)
        {
            return string.Equals(
                (typed ?? string.Empty).Trim(),
                SystemConstants.ContactDuplicateConstants.ConfirmWord,
                StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Digit forms to compare, including a South African 0 / 27 prefix swap. Empty when too short.</summary>
        public static List<string> CellKeys(string raw)
        {
            var keys = new List<string>();
            string digits = Digits(raw);
            if (digits.Length < SystemConstants.ContactDuplicateConstants.MinCellDigits)
                return keys;

            keys.Add(digits);
            if (digits.StartsWith("27", StringComparison.Ordinal) && digits.Length > 2)
                AddKey(keys, "0" + digits.Substring(2));
            else if (digits.StartsWith("0", StringComparison.Ordinal) && digits.Length > 1)
                AddKey(keys, "27" + digits.Substring(1));
            return keys;
        }

        public static string WarningHtml(ContactDuplicateSet set, string company)
        {
            var sb = new StringBuilder();
            if (set == null)
                return string.Empty;

            bool earlier = false;
            if (set.Company != null && set.Company.Count > 0)
            {
                sb.Append("<p>")
                    .Append(HttpUtility.HtmlEncode(MessageProvider.Format(MessageKeys.ContactDuplicate.CompanyExists, company ?? string.Empty)))
                    .Append("</p><ul>");
                AppendItems(sb, set.Company);
                sb.Append("</ul>");
                earlier = true;
            }

            AppendGroup(sb, set.Email, earlier
                ? MessageKeys.ContactDuplicate.AlsoEmail
                : MessageKeys.ContactDuplicate.EmailUsed);
            if (set.Email != null && set.Email.Count > 0)
                earlier = true;

            AppendGroup(sb, set.Cell, earlier
                ? MessageKeys.ContactDuplicate.AlsoCell
                : MessageKeys.ContactDuplicate.CellUsed);

            sb.Append("<p>")
                .Append(HttpUtility.HtmlEncode(MessageProvider.Get(MessageKeys.ContactDuplicate.Choices)))
                .Append("</p>");
            return sb.ToString();
        }

        private static void AppendGroup(StringBuilder sb, List<Contact> hits, string messageKey)
        {
            if (hits == null || hits.Count == 0)
                return;
            sb.Append("<p>")
                .Append(HttpUtility.HtmlEncode(MessageProvider.Get(messageKey)))
                .Append("</p><ul>");
            AppendItems(sb, hits);
            sb.Append("</ul>");
        }

        private static void AppendItems(StringBuilder sb, List<Contact> hits)
        {
            int shown = 0;
            foreach (Contact contact in hits)
            {
                if (shown >= 8)
                    break;
                string name = contact == null || string.IsNullOrWhiteSpace(contact.CompanyName)
                    ? "(no name)"
                    : contact.CompanyName.Trim();
                string enabled = contact != null && contact.Enabled == false ? " [disabled]" : string.Empty;
                int id = contact != null ? contact.ContactID : 0;
                sb.Append("<li>")
                    .Append(HttpUtility.HtmlEncode(name + " (ID " + id + ")" + enabled))
                    .Append("</li>");
                shown++;
            }

            if (hits.Count > 8)
                sb.Append("<li>…and ").Append(hits.Count - 8).Append(" more</li>");
        }

        private static List<Contact> Without(int? excludeContactId, int sundryId, List<Contact> hits)
        {
            var list = new List<Contact>();
            if (hits == null)
                return list;
            foreach (Contact contact in hits)
            {
                if (contact == null || contact.ContactID <= 0)
                    continue;
                if (contact.ContactID == sundryId)
                    continue;
                if (excludeContactId.HasValue && contact.ContactID == excludeContactId.Value)
                    continue;
                list.Add(contact);
            }
            return list;
        }

        private static void AddKey(List<string> keys, string key)
        {
            if (key.Length >= SystemConstants.ContactDuplicateConstants.MinCellDigits && !keys.Contains(key))
                keys.Add(key);
        }

        private static string Digits(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return string.Empty;
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                if (c >= '0' && c <= '9')
                    sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
