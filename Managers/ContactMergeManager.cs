using System;
using System.Collections.Generic;
using System.Globalization;
using TrackerSQL.Classes;
using TrackerSQL.Models;
using TrackerSQL.Repositories;

namespace TrackerSQL.Managers
{
    public class ContactMergeManager
    {
        private readonly ContactsRepository _contacts = new ContactsRepository();
        private readonly ContactMergeRepository _merge = new ContactMergeRepository();

        public List<ContactMergeHit> Search(string first, string second) =>
            _merge.Search(first, second);

        public ContactMergePreview Compare(int keepId, int dropId)
        {
            var preview = new ContactMergePreview();
            string error = ValidatePair(keepId, dropId, out Contact keep, out Contact drop);
            if (error != null)
            {
                preview.Message = error;
                return preview;
            }

            preview.Keep = BuildSide(keep);
            preview.Disable = BuildSide(drop);
            preview.Reasons = BuildReasons(keep, drop);
            preview.Choices = BuildChoices(keep, drop);
            preview.Ok = true;
            return preview;
        }

        public ContactMergeResult Merge(int keepId, int dropId, string userName, IList<ContactMergeFieldChoice> choices)
        {
            var result = new ContactMergeResult();
            string error = ValidatePair(keepId, dropId, out Contact keep, out Contact drop);
            if (error != null)
            {
                result.Message = error;
                return result;
            }

            string when = TimeZoneUtils.Now().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string actor = string.IsNullOrWhiteSpace(userName) ? "system" : userName.Trim();
            string keepNote = MessageProvider.Format(MessageKeys.ContactMerge.NoteOnKept,
                DisplayName(drop), drop.ContactID, when, actor);
            string dropNote = MessageProvider.Format(MessageKeys.ContactMerge.NoteOnDisabled,
                DisplayName(keep), keep.ContactID, when, actor);

            result = _merge.MoveHistoryAndDisable(keepId, dropId, keepNote, dropNote);
            if (!result.Succeeded)
            {
                result.Message = "The merge did not finish.";
                return result;
            }

            ApplyChoices(keepId, drop, choices);
            _merge.RememberRetiredEmails(keepId, dropId, Emails(drop), actor);

            result.Message = MessageProvider.Format(MessageKeys.ContactMerge.Merged,
                result.OrdersMoved, result.ItemUsageMoved, result.ServiceUsageMoved, result.RecurringOrdersMoved,
                DisplayName(drop), DisplayName(keep));
            AppLogger.WriteLog(SystemConstants.LogTypes.Customers,
                "Merged contact " + dropId + " into " + keepId + ". " + result.Message, actor);
            return result;
        }

        private void ApplyChoices(int keepId, Contact drop, IList<ContactMergeFieldChoice> choices)
        {
            if (choices == null || choices.Count == 0)
                return;

            Contact keep = _contacts.GetById(keepId);
            if (keep == null)
                return;

            bool changed = false;
            foreach (ContactMergeFieldChoice choice in choices)
            {
                if (choice == null || string.IsNullOrEmpty(choice.Selected))
                    continue;
                if (choice.Key == SystemConstants.ContactMergeConstants.FieldPostal
                    && choice.Selected == SystemConstants.ContactMergeConstants.ChoiceTakeField)
                {
                    keep.PostalCode = drop.PostalCode;
                    changed = true;
                }
                else if (choice.Key == SystemConstants.ContactMergeConstants.FieldPhone
                    && choice.Selected == SystemConstants.ContactMergeConstants.ChoiceTakeField)
                {
                    keep.PhoneNumber = drop.PhoneNumber;
                    changed = true;
                }
                else if (choice.Key == SystemConstants.ContactMergeConstants.FieldMobile
                    && choice.Selected == SystemConstants.ContactMergeConstants.ChoiceTakeField)
                {
                    keep.CellNumber = drop.CellNumber;
                    changed = true;
                }
                else if (choice.Key == SystemConstants.ContactMergeConstants.FieldAddress
                    && choice.Selected == SystemConstants.ContactMergeConstants.ChoiceTakeField)
                {
                    keep.BillingAddress = drop.BillingAddress;
                    changed = true;
                }
                else if (choice.Key == SystemConstants.ContactMergeConstants.FieldAltEmail
                    && choice.Selected == SystemConstants.ContactMergeConstants.ChoiceAddAlt)
                {
                    string extra = EmailToOffer(keep, drop);
                    if (!string.IsNullOrWhiteSpace(extra))
                    {
                        keep.AltEmailAddress = extra;
                        changed = true;
                    }
                }
            }

            if (changed)
                _contacts.Update(keep);
        }

        private static List<ContactMergeFieldChoice> BuildChoices(Contact keep, Contact drop)
        {
            var list = new List<ContactMergeFieldChoice>();
            string extraEmail = EmailToOffer(keep, drop);
            if (extraEmail != null)
            {
                bool hasAlt = HasText(keep.AltEmailAddress) && !SameText(keep.AltEmailAddress, extraEmail);
                var email = new ContactMergeFieldChoice
                {
                    Key = SystemConstants.ContactMergeConstants.FieldAltEmail,
                    Label = "Alternative Email",
                    Selected = hasAlt
                        ? SystemConstants.ContactMergeConstants.ChoiceKeepAlt
                        : SystemConstants.ContactMergeConstants.ChoiceAddAlt
                };
                email.Options.Add(new ContactMergeOption
                {
                    Value = hasAlt
                        ? SystemConstants.ContactMergeConstants.ChoiceKeepAlt
                        : SystemConstants.ContactMergeConstants.ChoiceRemember,
                    Text = hasAlt ? keep.AltEmailAddress.Trim() : "None"
                });
                email.Options.Add(new ContactMergeOption
                {
                    Value = SystemConstants.ContactMergeConstants.ChoiceAddAlt,
                    Text = extraEmail
                });
                list.Add(email);
            }

            AddFieldChoice(list, SystemConstants.ContactMergeConstants.FieldPostal, "Postal Code", keep.PostalCode, drop.PostalCode);
            AddFieldChoice(list, SystemConstants.ContactMergeConstants.FieldPhone, "Phone", keep.PhoneNumber, drop.PhoneNumber);
            AddFieldChoice(list, SystemConstants.ContactMergeConstants.FieldMobile, "Mobile", keep.CellNumber, drop.CellNumber);
            AddFieldChoice(list, SystemConstants.ContactMergeConstants.FieldAddress, "Address", keep.BillingAddress, drop.BillingAddress);
            return list;
        }

        private static void AddFieldChoice(List<ContactMergeFieldChoice> list, string key, string label, string keepValue, string dropValue)
        {
            if (!HasText(dropValue) || SameText(keepValue, dropValue))
                return;

            var choice = new ContactMergeFieldChoice
            {
                Key = key,
                Label = label,
                Selected = HasText(keepValue)
                    ? SystemConstants.ContactMergeConstants.ChoiceKeepField
                    : SystemConstants.ContactMergeConstants.ChoiceTakeField
            };
            choice.Options.Add(new ContactMergeOption
            {
                Value = SystemConstants.ContactMergeConstants.ChoiceKeepField,
                Text = HasText(keepValue) ? Short(keepValue) : "None"
            });
            choice.Options.Add(new ContactMergeOption
            {
                Value = SystemConstants.ContactMergeConstants.ChoiceTakeField,
                Text = Short(dropValue)
            });
            list.Add(choice);
        }

        private static string EmailToOffer(Contact keep, Contact drop)
        {
            foreach (string email in Emails(drop))
            {
                if (!SameText(email, keep.EmailAddress) && !SameText(email, keep.AltEmailAddress))
                    return email.Trim();
            }
            return null;
        }

        private static string Short(string value)
        {
            string text = (value ?? string.Empty).Trim().Replace("\r", " ").Replace("\n", " ");
            return text.Length <= 80 ? text : text.Substring(0, 77) + "...";
        }

        private string ValidatePair(int keepId, int dropId, out Contact keep, out Contact drop)
        {
            keep = null;
            drop = null;
            int sundry = (int)SystemConstants.CustomerConstants.SundryCustomerID;
            if (keepId == sundry || dropId == sundry)
                return MessageProvider.Get(MessageKeys.ContactMerge.Sundry);
            if (keepId <= 0)
                return MessageProvider.Format(MessageKeys.ContactMerge.NotFound, keepId);
            if (dropId <= 0)
                return MessageProvider.Format(MessageKeys.ContactMerge.NotFound, dropId);
            if (keepId == dropId)
                return MessageProvider.Get(MessageKeys.ContactMerge.SameId);

            keep = _contacts.GetById(keepId);
            if (keep == null)
                return MessageProvider.Format(MessageKeys.ContactMerge.NotFound, keepId);
            drop = _contacts.GetById(dropId);
            if (drop == null)
                return MessageProvider.Format(MessageKeys.ContactMerge.NotFound, dropId);
            return null;
        }

        private ContactMergeSide BuildSide(Contact contact)
        {
            ContactMergeSide counts = _merge.CountHistory(contact.ContactID);
            counts.CompanyName = contact.CompanyName;
            counts.PersonName = PersonName(contact);
            counts.EmailAddress = contact.EmailAddress;
            counts.AltEmailAddress = contact.AltEmailAddress;
            counts.PhoneNumber = contact.PhoneNumber;
            counts.CellNumber = contact.CellNumber;
            counts.PostalCode = contact.PostalCode;
            counts.BillingAddress = contact.BillingAddress;
            counts.Enabled = contact.Enabled != false;
            return counts;
        }

        private static List<string> BuildReasons(Contact keep, Contact drop)
        {
            var reasons = new List<string>();
            if (SameText(keep.CompanyName, drop.CompanyName))
                reasons.Add(MessageProvider.Get(MessageKeys.ContactMerge.SameCompany));

            if (HasText(keep.EmailAddress) && SameText(keep.EmailAddress, drop.EmailAddress))
                reasons.Add(MessageProvider.Format(MessageKeys.ContactMerge.SameEmail, keep.EmailAddress.Trim()));
            else if (AltEmailMatch(keep, drop, out string alt))
                reasons.Add(MessageProvider.Format(MessageKeys.ContactMerge.EmailIsAlt, alt));
            else if (SharedEmail(keep, drop) != null)
                reasons.Add(MessageProvider.Format(MessageKeys.ContactMerge.SameEmail, SharedEmail(keep, drop)));
            else if (HasText(keep.EmailAddress) || HasText(drop.EmailAddress) || HasText(keep.AltEmailAddress) || HasText(drop.AltEmailAddress))
                reasons.Add(MessageProvider.Format(MessageKeys.ContactMerge.EmailsDiffer,
                    EmailList(keep), EmailList(drop)));

            string phone = SharedPhone(keep, drop);
            if (phone != null)
                reasons.Add(MessageProvider.Format(MessageKeys.ContactMerge.SamePhone, phone));

            string person = PersonName(keep);
            if (HasText(person) && SameText(person, PersonName(drop)))
                reasons.Add(MessageProvider.Format(MessageKeys.ContactMerge.SamePerson, person));

            if (HasText(keep.PostalCode) && SameText(keep.PostalCode, drop.PostalCode))
                reasons.Add(MessageProvider.Format(MessageKeys.ContactMerge.SamePostal, keep.PostalCode.Trim()));

            if (keep.Enabled == false && drop.Enabled != false)
                reasons.Add(MessageProvider.Get(MessageKeys.ContactMerge.KeptIsDisabled));

            if (reasons.Count == 0)
                reasons.Add(MessageProvider.Get(MessageKeys.ContactMerge.LittleInCommon));
            return reasons;
        }

        private static string SharedEmail(Contact a, Contact b)
        {
            foreach (string left in Emails(a))
            {
                foreach (string right in Emails(b))
                {
                    if (SameText(left, right))
                        return left.Trim();
                }
            }
            return null;
        }

        private static bool AltEmailMatch(Contact a, Contact b, out string shown)
        {
            shown = null;
            if (HasText(a.EmailAddress) && SameText(a.EmailAddress, b.AltEmailAddress))
            {
                shown = a.EmailAddress.Trim();
                return true;
            }
            if (HasText(b.EmailAddress) && SameText(b.EmailAddress, a.AltEmailAddress))
            {
                shown = b.EmailAddress.Trim();
                return true;
            }
            return false;
        }

        private static string SharedPhone(Contact a, Contact b)
        {
            foreach (string left in Phones(a))
            {
                foreach (string right in Phones(b))
                {
                    if (Digits(left) == Digits(right))
                        return left.Trim();
                }
            }
            return null;
        }

        private static IEnumerable<string> Emails(Contact c)
        {
            if (HasText(c.EmailAddress))
                yield return c.EmailAddress;
            if (HasText(c.AltEmailAddress))
                yield return c.AltEmailAddress;
        }

        private static IEnumerable<string> Phones(Contact c)
        {
            if (HasText(c.PhoneNumber))
                yield return c.PhoneNumber;
            if (HasText(c.CellNumber))
                yield return c.CellNumber;
        }

        private static string EmailList(Contact c)
        {
            var parts = new List<string>();
            if (HasText(c.EmailAddress))
                parts.Add(c.EmailAddress.Trim());
            if (HasText(c.AltEmailAddress))
                parts.Add(c.AltEmailAddress.Trim());
            return parts.Count == 0 ? "none" : string.Join(", ", parts);
        }

        private static string PersonName(Contact c)
        {
            string name = ((c.ContactFirstName ?? string.Empty) + " " + (c.ContactLastName ?? string.Empty)).Trim();
            return name;
        }

        public static string DisplayName(Contact c)
        {
            if (c == null)
                return string.Empty;
            if (!string.IsNullOrWhiteSpace(c.CompanyName))
                return c.CompanyName.Trim();
            string person = PersonName(c);
            return string.IsNullOrWhiteSpace(person) ? "Contact " + c.ContactID : person;
        }

        private static string Digits(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;
            var chars = new char[value.Length];
            int n = 0;
            foreach (char ch in value)
            {
                if (char.IsDigit(ch))
                    chars[n++] = ch;
            }
            return new string(chars, 0, n);
        }

        private static bool HasText(string value) => !string.IsNullOrWhiteSpace(value);

        private static bool SameText(string a, string b) =>
            HasText(a) && HasText(b) && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
