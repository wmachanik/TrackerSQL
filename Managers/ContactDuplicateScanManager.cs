using System;
using System.Collections.Generic;
using System.Text;
using TrackerSQL.Classes;
using TrackerSQL.Models;
using TrackerSQL.Repositories;

namespace TrackerSQL.Managers
{
    /// <summary>
    /// Groups existing contacts that share a company name, email, mobile number, or address.
    /// </summary>
    public class ContactDuplicateScanManager
    {
        private const int MaxGroups = 200;

        private static readonly HashSet<string> CompanySkip = new HashSet<string>(StringComparer.Ordinal)
        {
            "na", "none", "unknown", "test", "customer", "client", "cash", "tba", "temp",
            "xxx", "walk in", "walkin", "no name", "noname", "sundry"
        };

        private static readonly HashSet<string> AddressSkip = new HashSet<string>(StringComparer.Ordinal)
        {
            "collect", "collection", "counter", "shop", "office", "home", "tba", "unknown",
            "same", "as above", "see above", "n a", "na", "none", "tbc"
        };

        private readonly ContactDuplicateScanRepository _repo = new ContactDuplicateScanRepository();

        public ContactDuplicateScanResult Scan(ContactDuplicateScanOptions options)
        {
            var result = new ContactDuplicateScanResult
            {
                Groups = new List<ContactDuplicateGroup>()
            };

            if (options == null)
                options = new ContactDuplicateScanOptions();

            if (!options.MatchCompany && !options.MatchEmail && !options.MatchCell && !options.MatchAddress)
            {
                result.Error = "Choose at least one match: company name, email, cell number, or address.";
                return result;
            }

            List<ContactDuplicateScanRepository.ContactRow> contacts;
            List<ContactDuplicateScanRepository.DeliverToRow> deliverTo;
            List<ContactDuplicateScanRepository.ShippingRow> shipping;
            try
            {
                contacts = _repo.LoadContacts(options.IncludeDisabled);
                deliverTo = (options.MatchCell || options.MatchAddress)
                    ? _repo.LoadDeliverTo(options.IncludeDisabled)
                    : new List<ContactDuplicateScanRepository.DeliverToRow>();
                shipping = options.MatchAddress
                    ? _repo.LoadShipping(options.IncludeDisabled)
                    : new List<ContactDuplicateScanRepository.ShippingRow>();
            }
            catch (Exception ex)
            {
                AppLogger.WriteLog(SystemConstants.LogTypes.System,
                    "Contact duplicate scan failed: " + ex.Message);
                result.Error = "The duplicate scan could not read contacts. " + ex.Message;
                return result;
            }

            result.ContactsRead = contacts.Count;
            var byId = new Dictionary<int, ContactDuplicateScanRepository.ContactRow>();
            foreach (ContactDuplicateScanRepository.ContactRow row in contacts)
            {
                if (row != null && row.ContactID > 0 && !byId.ContainsKey(row.ContactID))
                    byId[row.ContactID] = row;
            }

            if (options.MatchCompany)
                result.CompanyGroups = AddKind(result, "Company", "Company name", CompanyBuckets(contacts));
            if (options.MatchEmail)
                result.EmailGroups = AddKind(result, "Email", "Email", EmailBuckets(contacts));
            if (options.MatchCell)
                result.CellGroups = AddKind(result, "Cell", "Cell number", CellBuckets(contacts, deliverTo, byId));
            if (options.MatchAddress)
                result.AddressGroups = AddKind(result, "Address", "Address", AddressBuckets(contacts, deliverTo, shipping, byId));

            result.Groups.Sort(CompareGroups);
            if (result.Groups.Count > MaxGroups)
            {
                result.Truncated = true;
                result.Groups.RemoveRange(MaxGroups, result.Groups.Count - MaxGroups);
            }

            return result;
        }

        private static int AddKind(ContactDuplicateScanResult result, string kind, string label, Dictionary<string, Bucket> buckets)
        {
            int added = 0;
            foreach (KeyValuePair<string, Bucket> pair in buckets)
            {
                if (pair.Value == null || pair.Value.Members.Count < 2)
                    continue;

                var members = new List<ContactDuplicateMember>(pair.Value.Members.Values);
                members.Sort(CompareMembers);
                result.Groups.Add(new ContactDuplicateGroup
                {
                    Kind = kind,
                    KindLabel = label,
                    SharedValue = string.IsNullOrWhiteSpace(pair.Value.Shared) ? pair.Key : pair.Value.Shared,
                    Members = members,
                    MergeNote = members.Count > 2
                        ? "Opens the first two contacts. Search the others from Merge Contacts."
                        : string.Empty
                });
                added++;
            }

            return added;
        }

        private static int CompareGroups(ContactDuplicateGroup a, ContactDuplicateGroup b)
        {
            int kind = KindOrder(a.Kind).CompareTo(KindOrder(b.Kind));
            if (kind != 0)
                return kind;
            int count = b.Count.CompareTo(a.Count);
            if (count != 0)
                return count;
            return string.Compare(a.SharedValue, b.SharedValue, StringComparison.OrdinalIgnoreCase);
        }

        private static int KindOrder(string kind)
        {
            if (kind == "Company") return 0;
            if (kind == "Email") return 1;
            if (kind == "Cell") return 2;
            if (kind == "Address") return 3;
            return 9;
        }

        private static int CompareMembers(ContactDuplicateMember a, ContactDuplicateMember b)
        {
            int enabled = (b.Enabled ? 1 : 0).CompareTo(a.Enabled ? 1 : 0);
            if (enabled != 0)
                return enabled;
            return a.ContactID.CompareTo(b.ContactID);
        }

        private static Dictionary<string, Bucket> CompanyBuckets(List<ContactDuplicateScanRepository.ContactRow> contacts)
        {
            var buckets = new Dictionary<string, Bucket>(StringComparer.Ordinal);
            foreach (ContactDuplicateScanRepository.ContactRow row in contacts)
            {
                string key = Compact(row.CompanyName);
                if (key.Length < 3 || CompanySkip.Contains(key))
                    continue;
                Add(buckets, key, row.CompanyName.Trim(), row, "Company name", row.CompanyName.Trim());
            }

            return buckets;
        }

        private static Dictionary<string, Bucket> EmailBuckets(List<ContactDuplicateScanRepository.ContactRow> contacts)
        {
            var buckets = new Dictionary<string, Bucket>(StringComparer.OrdinalIgnoreCase);
            foreach (ContactDuplicateScanRepository.ContactRow row in contacts)
            {
                AddEmail(buckets, row, row.EmailAddress, "Email");
                AddEmail(buckets, row, row.AltEmailAddress, "Alt email");
            }

            return buckets;
        }

        private static void AddEmail(Dictionary<string, Bucket> buckets, ContactDuplicateScanRepository.ContactRow row, string email, string where)
        {
            string key = EmailKey(email);
            if (key == null)
                return;
            Add(buckets, key, key, row, where, email.Trim());
        }

        private static Dictionary<string, Bucket> CellBuckets(
            List<ContactDuplicateScanRepository.ContactRow> contacts,
            List<ContactDuplicateScanRepository.DeliverToRow> deliverTo,
            Dictionary<int, ContactDuplicateScanRepository.ContactRow> byId)
        {
            var buckets = new Dictionary<string, Bucket>(StringComparer.Ordinal);
            foreach (ContactDuplicateScanRepository.ContactRow row in contacts)
            {
                AddCell(buckets, row, row.CellNumber, "Cell");
                AddCell(buckets, row, row.PhoneNumber, "Phone");
            }

            foreach (ContactDuplicateScanRepository.DeliverToRow alt in deliverTo)
            {
                if (alt == null || !byId.TryGetValue(alt.ContactID, out ContactDuplicateScanRepository.ContactRow row))
                    continue;
                AddCell(buckets, row, alt.CellNumber, "Deliver-to cell");
            }

            return buckets;
        }

        private static void AddCell(Dictionary<string, Bucket> buckets, ContactDuplicateScanRepository.ContactRow row, string raw, string where)
        {
            string key = CanonicalMobile(raw);
            if (key == null)
                return;
            Add(buckets, key, FormatMobile(key), row, where, (raw ?? string.Empty).Trim());
        }

        private static Dictionary<string, Bucket> AddressBuckets(
            List<ContactDuplicateScanRepository.ContactRow> contacts,
            List<ContactDuplicateScanRepository.DeliverToRow> deliverTo,
            List<ContactDuplicateScanRepository.ShippingRow> shipping,
            Dictionary<int, ContactDuplicateScanRepository.ContactRow> byId)
        {
            var buckets = new Dictionary<string, Bucket>(StringComparer.Ordinal);
            foreach (ContactDuplicateScanRepository.ContactRow row in contacts)
            {
                string shown = JoinAddress(row.BillingAddress, null, null, row.PostalCode);
                string key = AddressKey(row.BillingAddress, row.PostalCode);
                if (key == null)
                    continue;
                Add(buckets, key, shown, row, "Shipping", shown);
            }

            foreach (ContactDuplicateScanRepository.ShippingRow ship in shipping)
            {
                if (ship == null || !byId.TryGetValue(ship.ContactID, out ContactDuplicateScanRepository.ContactRow row))
                    continue;
                string postal = ShipPostal(ship.ShipAddr5, row.PostalCode);
                string street = JoinAddress(ship.ShipAddr1, ship.ShipAddr2, ship.ShipAddr3, ship.ShipAddr4);
                if (!string.IsNullOrWhiteSpace(ship.ShipAddr5) && postal != (ship.ShipAddr5 ?? string.Empty).Trim())
                    street = JoinAddress(street, ship.ShipAddr5, null, null);
                string shown = JoinAddress(street, null, null, postal);
                string key = AddressKey(street, postal);
                if (key == null)
                    continue;
                Add(buckets, key, shown, row, "Account shipping", shown);
            }

            foreach (ContactDuplicateScanRepository.DeliverToRow alt in deliverTo)
            {
                if (alt == null || !byId.TryGetValue(alt.ContactID, out ContactDuplicateScanRepository.ContactRow row))
                    continue;
                string shown = JoinAddress(alt.Address1, alt.Address2, alt.Address3, alt.PostalCode);
                string key = AddressKey(JoinAddress(alt.Address1, alt.Address2, alt.Address3, null), alt.PostalCode);
                if (key == null)
                    continue;
                Add(buckets, key, shown, row, "Deliver-to", shown);
            }

            return buckets;
        }

        private static void Add(
            Dictionary<string, Bucket> buckets,
            string key,
            string shared,
            ContactDuplicateScanRepository.ContactRow row,
            string where,
            string matched)
        {
            if (!buckets.TryGetValue(key, out Bucket bucket))
            {
                bucket = new Bucket { Shared = (shared ?? string.Empty).Trim() };
                buckets[key] = bucket;
            }

            if (!bucket.Members.TryGetValue(row.ContactID, out ContactDuplicateMember member))
            {
                string person = ((row.FirstName ?? string.Empty).Trim() + " " + (row.LastName ?? string.Empty).Trim()).Trim();
                member = new ContactDuplicateMember
                {
                    ContactID = row.ContactID,
                    CompanyName = string.IsNullOrWhiteSpace(row.CompanyName) ? "(no name)" : row.CompanyName.Trim(),
                    PersonName = person,
                    EmailAddress = FirstNonEmpty(row.EmailAddress, row.AltEmailAddress),
                    CellNumber = FirstNonEmpty(row.CellNumber, row.PhoneNumber),
                    BillingAddress = (row.BillingAddress ?? string.Empty).Trim(),
                    PostalCode = (row.PostalCode ?? string.Empty).Trim(),
                    Enabled = row.Enabled,
                    EnabledText = row.Enabled ? "Yes" : "No",
                    Where = where,
                    MatchedValue = (matched ?? string.Empty).Trim()
                };
                bucket.Members[row.ContactID] = member;
                return;
            }

            if (member.Where.IndexOf(where, StringComparison.OrdinalIgnoreCase) < 0)
                member.Where = member.Where + ", " + where;
        }

        private static string AddressKey(string address, string postal)
        {
            string compact = Compact(address);
            if (compact.Length == 0 || AddressSkip.Contains(compact))
                return null;

            string postalDigits = Digits(postal);
            if (postalDigits.Length >= 3)
            {
                if (compact.Length < 8)
                    return null;
                return compact + "|" + postalDigits;
            }

            if (compact.Length < 18)
                return null;
            return compact;
        }

        private static string EmailKey(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return null;
            string email = raw.Trim().ToLowerInvariant();
            int at = email.IndexOf('@');
            if (at < 1 || at > email.Length - 4)
                return null;
            if (email.IndexOf('.', at + 1) < 0)
                return null;
            if (email.IndexOf(' ') >= 0)
                return null;
            return email;
        }

        /// <summary>South African mobile as 0XXXXXXXXX, or null for landlines and short numbers.</summary>
        public static string CanonicalMobile(string raw)
        {
            List<string> keys = ContactDuplicateChecker.CellKeys(raw);
            string local = null;
            foreach (string key in keys)
            {
                if (key.Length == 10 && key[0] == '0')
                    local = key;
            }

            if (local == null)
            {
                foreach (string key in keys)
                {
                    if (key.Length == 11 && key.StartsWith("27", StringComparison.Ordinal))
                        local = "0" + key.Substring(2);
                }
            }

            if (local == null || local.Length != 10)
                return null;
            char second = local[1];
            if (second != '6' && second != '7' && second != '8')
                return null;
            return local;
        }

        public static string FormatMobile(string canonical)
        {
            if (string.IsNullOrEmpty(canonical) || canonical.Length != 10)
                return canonical ?? string.Empty;
            return canonical.Substring(0, 3) + " " + canonical.Substring(3, 3) + " " + canonical.Substring(6);
        }

        private static string Compact(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            var sb = new StringBuilder(raw.Length);
            bool pendingSpace = false;
            foreach (char c in raw.Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c))
                {
                    if (pendingSpace && sb.Length > 0)
                        sb.Append(' ');
                    pendingSpace = false;
                    sb.Append(c);
                }
                else if (char.IsWhiteSpace(c) || c == '-' || c == '/' || c == ',' || c == '.' || c == '\'' )
                {
                    pendingSpace = sb.Length > 0;
                }
            }

            return sb.ToString();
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

        private static string ShipPostal(string shipLine5, string contactPostal)
        {
            string line = (shipLine5 ?? string.Empty).Trim();
            string digits = Digits(line);
            if (digits.Length >= 3 && digits.Length >= line.Length - 1)
                return line;
            return (contactPostal ?? string.Empty).Trim();
        }

        private static string JoinAddress(string a, string b, string c, string postal)
        {
            var parts = new List<string>();
            AddPart(parts, a);
            AddPart(parts, b);
            AddPart(parts, c);
            AddPart(parts, postal);
            return string.Join(", ", parts);
        }

        private static void AddPart(List<string> parts, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;
            string trimmed = value.Trim().Replace("\r", " ").Replace("\n", " ");
            if (trimmed.Length > 0)
                parts.Add(trimmed);
        }

        private static string FirstNonEmpty(string a, string b)
        {
            if (!string.IsNullOrWhiteSpace(a))
                return a.Trim();
            if (!string.IsNullOrWhiteSpace(b))
                return b.Trim();
            return string.Empty;
        }

        private sealed class Bucket
        {
            public string Shared;
            public Dictionary<int, ContactDuplicateMember> Members = new Dictionary<int, ContactDuplicateMember>();
        }
    }
}
