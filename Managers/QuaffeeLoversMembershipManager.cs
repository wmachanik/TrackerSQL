using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TrackerSQL.Classes;
using TrackerSQL.Models;
using TrackerSQL.Repositories;

namespace TrackerSQL.Managers
{
    /// <summary>
    /// Quaffee Lovers: after N completed Woo-linked orders, staff can grant the shop member role and send a welcome email.
    /// Prompted on Order Done; also from Contact Details and the invite system tool. Import only refreshes counts.
    /// </summary>
    public class QuaffeeLoversMembershipManager
    {
        private readonly WooCommerceSettingsManager _settings = new WooCommerceSettingsManager();
        private readonly WooOrderInfoRepository _wooOrders = new WooOrderInfoRepository();
        private readonly WooContactInfoRepository _wooContacts = new WooContactInfoRepository();
        private readonly QuaffeeLoversGrantRepository _grants = new QuaffeeLoversGrantRepository();
        private readonly ContactsRepository _contacts = new ContactsRepository();
        private readonly QuaffeeLoversEmailManager _email = new QuaffeeLoversEmailManager();
        private readonly WooCommerceApiClient _api = new WooCommerceApiClient();

        public void EnsureReady()
        {
            new WooCommerceSchemaInstaller().EnsureSchema();
        }

        public bool IsFeatureEnabled()
        {
            EnsureReady();
            var s = _settings.GetSettings();
            return s != null && s.QuaffeeLoversEnabled && _settings.IsIntegrationEnabled();
        }

        public int GetOrderThreshold()
        {
            var s = _settings.GetSettings() ?? new WooCommerceSettings();
            int t = s.QuaffeeLoversOrderThreshold;
            return t > 0 ? t : 3;
        }

        public string GetTargetRole()
        {
            var s = _settings.GetSettings() ?? new WooCommerceSettings();
            string role = (s.QuaffeeLoversWooRole ?? "member").Trim();
            return string.IsNullOrEmpty(role) ? "member" : role;
        }

        public int CountWooOrders(int contactId) => _wooOrders.CountCompletedImportedOrdersForContact(contactId);

        public int CountImportedWooOrders(int contactId) => _wooOrders.CountImportedOrdersForContact(contactId);

        public QuaffeeLoversContactStatus GetContactStatus(int contactId)
        {
            var status = new QuaffeeLoversContactStatus
            {
                ContactID = contactId,
                FeatureEnabled = IsFeatureEnabled(),
                OrderThreshold = GetOrderThreshold(),
                TargetRole = GetTargetRole()
            };
            if (contactId <= 0)
                return status;

            Contact c = _contacts.GetById(contactId);
            if (c != null)
            {
                status.CompanyName = c.CompanyName;
                status.Email = PickEmail(c);
            }

            status.ImportedOrderCount = CountImportedWooOrders(contactId);
            status.WooOrderCount = CountWooOrders(contactId);
            status.ThresholdMet = status.WooOrderCount >= status.OrderThreshold;

            var grant = _grants.GetByContactId(contactId);
            var info = _wooContacts.GetByContactId(contactId);
            if (grant != null)
            {
                status.WelcomeEmailSentUtc = grant.WelcomeEmailSentUtc;
                status.RoleGrantedUtc = grant.RoleGrantedUtc;
                if (grant.WooCustomerId.HasValue && grant.WooCustomerId.Value > 0)
                {
                    status.WooCustomerId = grant.WooCustomerId.Value;
                    status.HasWooCustomer = true;
                }
                if (!string.IsNullOrWhiteSpace(grant.Notes) && grant.Notes.IndexOf("No Woo customer", StringComparison.OrdinalIgnoreCase) >= 0)
                    status.HasWooCustomer = false;
            }
            if (info != null)
            {
                if (info.WooCustomerId.HasValue && info.WooCustomerId.Value > 0)
                {
                    status.WooCustomerId = info.WooCustomerId.Value;
                    status.HasWooCustomer = true;
                }
            }
            status.AlreadyMemberOnWoo = grant != null && grant.AlreadyMemberOnWoo;
            status.ExcludeFromInvite = grant != null && grant.ExcludeFromInvite;
            status.QuaffeeLoversMember = IsRecordedMember(grant);
            status.ShopRole = ShopRoleForDisplay(grant, status.QuaffeeLoversMember, status.TargetRole);

            status.StatusLabel = BuildStatusLabel(status);
            status.StatusTooltip = BuildStatusTooltip(status);
            return status;
        }

        /// <summary>After a Woo order is imported — refresh completed-order counts only; invite at Order Done.</summary>
        public QuaffeeLoversProcessResult TryAfterOrderImported(int contactId, string matchEmail, long wooCustomerId,
            string updatedBy)
        {
            var result = new QuaffeeLoversProcessResult();
            if (contactId <= 0 || contactId == (int)SystemConstants.CustomerConstants.SundryCustomerID)
            {
                result.Message = "Not a regular contact.";
                return result;
            }

            EnsureReady();
            int count = CountWooOrders(contactId);
            result.WooOrderCount = count;
            int threshold = GetOrderThreshold();
            result.ThresholdMet = count >= threshold;

            var existing = _grants.GetByContactId(contactId);
            if (existing != null)
            {
                existing.WooOrderCount = count;
                if (!string.IsNullOrWhiteSpace(matchEmail))
                    existing.MatchEmail = matchEmail.Trim();
                _grants.Save(existing);
            }

            RefreshWooContactInfo(contactId, wooCustomerId, matchEmail, count, existing);
            result.Succeeded = true;
            result.Message = result.ThresholdMet
                ? count + " completed shop orders (at or above threshold " + threshold + ") — invite at Order Done."
                : count + " completed shop orders (threshold " + threshold + ").";
            return result;
        }

        /// <summary>
        /// After an order is marked Done. Counts completed Woo-linked orders, records eligibility,
        /// and sets OfferInvite so Order Done can prompt staff. Does not send the welcome email.
        /// A driver delivery that runs Order Done records the same eligibility. System → Driver App
        /// sends the welcome when auto-invite is on.
        /// </summary>
        public QuaffeeLoversProcessResult TryAfterOrderDone(int contactId, string userName)
        {
            var result = new QuaffeeLoversProcessResult();
            if (contactId <= 0 || contactId == (int)SystemConstants.CustomerConstants.SundryCustomerID)
            {
                result.Message = "Not a regular contact.";
                return result;
            }

            EnsureReady();
            int count = CountWooOrders(contactId);
            result.WooOrderCount = count;
            int threshold = GetOrderThreshold();
            result.ThresholdMet = count >= threshold;

            Contact contact = _contacts.GetById(contactId);
            string email = PickEmail(contact);
            var info = _wooContacts.GetByContactId(contactId);
            long wooCustomerId = info?.WooCustomerId ?? 0;
            var existing = _grants.GetByContactId(contactId);

            if (!IsFeatureEnabled())
            {
                RefreshWooContactInfo(contactId, wooCustomerId, email, count, existing);
                result.Message = count + " completed shop order(s).";
                return result;
            }

            if (existing != null && existing.ExcludeFromInvite)
            {
                existing.WooOrderCount = count;
                _grants.Save(existing);
                RefreshWooContactInfo(contactId, wooCustomerId, email, count, existing);
                result.AlreadyRecorded = true;
                result.Message = MessageProvider.Get(MessageKeys.QuaffeeLovers.InviteExcluded);
                AppLogger.WriteLog(SystemConstants.LogTypes.Woo,
                    string.Format(CultureInfo.InvariantCulture,
                        "Quaffee Lovers after Order Done contact {0}: completed={1}, threshold={2}, excluded=True",
                        contactId, count, threshold),
                    userName);
                return result;
            }

            if (existing != null && existing.DismissedUtc.HasValue)
            {
                existing.WooOrderCount = count;
                _grants.Save(existing);
                result.AlreadyRecorded = true;
                result.Message = "This contact was dismissed from the invite list.";
                return result;
            }

            if (!result.ThresholdMet)
            {
                result.Message = string.Format(CultureInfo.InvariantCulture,
                    "Needs {0} completed shop orders ({1} so far).", threshold, count);
                AppLogger.WriteLog(SystemConstants.LogTypes.Woo,
                    string.Format(CultureInfo.InvariantCulture,
                        "Quaffee Lovers after Order Done contact {0}: completed={1}, threshold={2}, offerInvite=False",
                        contactId, count, threshold),
                    userName);
                return result;
            }

            if (existing != null && existing.WelcomeEmailSentUtc.HasValue)
            {
                result.AlreadyRecorded = true;
                result.Succeeded = true;
                result.Message = "Welcome email already sent.";
                return result;
            }

            // Email test mode records the copy without WelcomeEmailSentUtc, so the next Order Done
            // would offer again. Keep that note and do not send another test copy.
            if (TestModeInviteAlreadyRecorded(existing))
            {
                existing.WooOrderCount = count;
                _grants.Save(existing);
                result.AlreadyRecorded = true;
                result.Succeeded = true;
                result.Message = existing.Notes;
                return result;
            }

            string roleOnShop = StoredShopRole(existing);
            RecordGrant(contactId,
                wooCustomerId > 0 ? wooCustomerId : (long?)null,
                email, count, roleOnShop, false, null, null, userName,
                notes: "Eligible after Order Done — invite from Order Done, Quaffee Lovers, or Contact Details.",
                existing);
            RefreshWooContactInfo(contactId, wooCustomerId, email, count, existing);

            result.OfferInvite = true;
            result.Succeeded = true;
            result.Message = MessageProvider.Format(
                MessageKeys.QuaffeeLovers.InvitePrompt, count, threshold);
            AppLogger.WriteLog(SystemConstants.LogTypes.Woo,
                string.Format(CultureInfo.InvariantCulture,
                    "Quaffee Lovers after Order Done contact {0}: completed={1}, threshold={2}, offerInvite=True",
                    contactId, count, threshold),
                userName);
            return result;
        }

        /// <summary>Contact Details — look up customer on the shop and refresh status.</summary>
        public QuaffeeLoversProcessResult TrySyncFromWoo(int contactId, string userName)
        {
            var result = new QuaffeeLoversProcessResult();
            if (contactId <= 0 || contactId == (int)SystemConstants.CustomerConstants.SundryCustomerID)
            {
                result.Message = "Not a regular contact.";
                return result;
            }

            EnsureReady();
            if (!_settings.IsIntegrationEnabled())
            {
                result.Message = "WooCommerce integration is not enabled.";
                return result;
            }

            if (!_settings.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out string credErr))
            {
                result.Message = credErr ?? "Woo API credentials are not available.";
                return result;
            }

            Contact contact = _contacts.GetById(contactId);
            string email = PickEmail(contact);
            if (string.IsNullOrWhiteSpace(email))
            {
                result.Message = "No email address to match a Woo customer.";
                return result;
            }

            int count = CountWooOrders(contactId);
            string targetRole = GetTargetRole();
            var existing = _grants.GetByContactId(contactId);

            var customer = _api.FindCustomerByEmail(creds, email, out string lookupDetail, new[] { targetRole });
            if (customer == null)
            {
                result.Message = lookupDetail ?? "No Woo customer with that email.";
                RecordGrant(contactId, null, email, count, existing?.WooRoleAtGrant ?? "customer", false,
                    existing?.RoleGrantedUtc, existing?.WelcomeEmailSentUtc, userName,
                    notes: result.Message, existing);
                RefreshWooContactInfo(contactId, 0, email, count, existing);
                return result;
            }

            result.FoundOnWoo = true;
            result.ShopRole = customer.RolesDisplay;
            bool alreadyMember = WooCommerceApiClient.CustomerHasRole(customer, targetRole);
            result.AlreadyMemberOnWoo = alreadyMember;
            result.WooOrderCount = count;
            result.ThresholdMet = count >= GetOrderThreshold();
            result.Succeeded = true;

            RecordGrant(contactId, customer.Id, email, count, customer.RolesDisplay, alreadyMember, existing?.RoleGrantedUtc,
                existing?.WelcomeEmailSentUtc, userName,
                notes: "Shop check: role " + (customer.RolesDisplay ?? "?") + ", target " + targetRole + ".", existing);

            RefreshWooContactInfo(contactId, customer.Id, email, count,
                new QuaffeeLoversGrant
                {
                    WooRoleAtGrant = customer.RolesDisplay,
                    AlreadyMemberOnWoo = alreadyMember,
                    WelcomeEmailSentUtc = existing?.WelcomeEmailSentUtc,
                    RoleGrantedUtc = existing?.RoleGrantedUtc
                });

            if (alreadyMember)
                result.Message = "On shop as \"" + result.ShopRole + "\" (has " + targetRole + " role).";
            else
                result.Message = "On shop as \"" + customer.RolesDisplay + "\" — not \"" + targetRole + "\" yet. "
                    + "You can still use Invite selected to grant the role.";
            return result;
        }

        /// <summary>
        /// Contact Details checkbox. When on, Order Done and the invite list do not send the welcome
        /// or grant the shop member role. Force Member on Contact Details still can.
        /// </summary>
        public string SetExcludeFromInvite(int contactId, bool exclude, string userName)
        {
            if (contactId <= 0 || contactId == (int)SystemConstants.CustomerConstants.SundryCustomerID)
                return "Not a regular contact.";

            EnsureReady();
            var grant = _grants.GetByContactId(contactId) ?? new QuaffeeLoversGrant
            {
                ContactID = contactId,
                RecordedBy = userName
            };
            grant.ExcludeFromInvite = exclude;
            grant.WooOrderCount = CountWooOrders(contactId);
            if (string.IsNullOrEmpty(grant.RecordedBy))
                grant.RecordedBy = userName;
            _grants.Save(grant);
            AppLogger.WriteLog(SystemConstants.LogTypes.Woo,
                "Quaffee Lovers exclude-from-invite " + (exclude ? "on" : "off") + " for contact " + contactId,
                userName);
            return MessageProvider.Get(exclude
                ? MessageKeys.QuaffeeLovers.InviteExcludedOn
                : MessageKeys.QuaffeeLovers.InviteExcludedOff);
        }

        /// <summary>Contact Details — invite when at threshold; always asks via UI confirm before this runs.</summary>
        public QuaffeeLoversProcessResult TryInviteIfEligible(int contactId, string userName)
        {
            Contact c = _contacts.GetById(contactId);
            long wooCustomerId = _wooContacts.GetByContactId(contactId)?.WooCustomerId ?? 0;
            return ProcessContact(contactId, c != null ? PickEmail(c) : null, wooCustomerId, userName,
                sendWelcomeIfNew: true, manualInvite: false);
        }

        /// <summary>Removes shop member role and clears Tracker membership flags.</summary>
        public QuaffeeLoversProcessResult TryDisableMember(int contactId, string userName)
        {
            var result = new QuaffeeLoversProcessResult();
            if (contactId <= 0 || contactId == (int)SystemConstants.CustomerConstants.SundryCustomerID)
            {
                result.Message = "Not a regular contact.";
                return result;
            }

            EnsureReady();
            if (!_settings.IsIntegrationEnabled())
            {
                result.Message = "WooCommerce integration is not enabled.";
                return result;
            }

            if (!_settings.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out string credErr))
            {
                result.Message = credErr ?? "Woo API credentials are not available.";
                return result;
            }

            Contact contact = _contacts.GetById(contactId);
            var existing = _grants.GetByContactId(contactId);
            string email = existing?.MatchEmail ?? PickEmail(contact);

            string targetRole = GetTargetRole();
            WooCommerceApiClient.WooCustomerDto customer = null;
            if (!string.IsNullOrWhiteSpace(email))
                customer = _api.FindCustomerByEmail(creds, email, out string _, new[] { targetRole });

            if (customer == null)
            {
                result.Message = "No Woo customer found for this contact.";
                return result;
            }

            bool lookedLikeMember = WooCommerceApiClient.CustomerHasRole(customer, targetRole)
                || (existing != null && (existing.AlreadyMemberOnWoo || existing.RoleGrantedUtc.HasValue
                    || IsMemberOnShop(existing.WooRoleAtGrant, targetRole)));

            _settings.TryGetWordPressRoleCredentials(out WooCommerceApiClient.WordPressRoleCredentials wpRoleCreds, out _);
            bool removed = _api.RemoveCustomerRole(creds, customer.Id, targetRole, email, wpRoleCreds, out string roleErr);

            var refreshed = _api.FindCustomerByEmail(creds, email, out string _, new[] { targetRole });
            bool stillMember = refreshed != null && WooCommerceApiClient.CustomerHasRole(refreshed, targetRole);
            if (stillMember || (!removed && lookedLikeMember))
            {
                result.Message = roleErr ?? "Could not remove the shop member role.";
                return result;
            }

            int count = CountWooOrders(contactId);
            var grant = existing ?? new QuaffeeLoversGrant { ContactID = contactId, RecordedBy = userName };
            grant.WooCustomerId = customer.Id;
            grant.MatchEmail = email;
            grant.WooOrderCount = count;
            grant.WooRoleAtGrant = "customer";
            grant.AlreadyMemberOnWoo = false;
            grant.RoleGrantedUtc = null;
            grant.WelcomeEmailSentUtc = null;
            grant.InviteSentUtc = null;
            grant.InviteSentBy = null;
            grant.Notes = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                + " Member disabled by " + userName
                + (lookedLikeMember || removed ? " (shop role set to customer)." : " (was not member on shop).");
            _grants.Save(grant);

            RefreshWooContactInfo(contactId, customer.Id, email, count, grant);

            result.Succeeded = true;
            result.Message = lookedLikeMember || removed
                ? "Shop role set to customer; membership cleared in Tracker."
                : "Not a member on the shop; Tracker membership flags cleared.";
            AppLogger.WriteLog("woo", "Quaffee Lovers disabled for contact " + contactId, userName);
            return result;
        }

        /// <summary>Contact Details — grant member + welcome (ignores order threshold).</summary>
        public QuaffeeLoversProcessResult TryForceGrantMember(int contactId, string userName) =>
            TryWelcomeContact(contactId, userName);

        /// <summary>Contact Details button — force welcome / grant.</summary>
        public QuaffeeLoversProcessResult TryWelcomeContact(int contactId, string userName)
        {
            Contact c = _contacts.GetById(contactId);
            long wooCustomerId = _wooContacts.GetByContactId(contactId)?.WooCustomerId ?? 0;
            return ProcessContact(contactId, c != null ? PickEmail(c) : null, wooCustomerId, userName,
                sendWelcomeIfNew: true, manualInvite: true);
        }

        public List<QuaffeeLoversInviteRow> ScanInviteCandidates() =>
            _grants.ListPendingInvites(GetOrderThreshold());

        /// <summary>Invite tool — look up each contact on Woo and refresh stored shop role / member flag.</summary>
        public QuaffeeLoversShopCheckResult RefreshShopRoles(IEnumerable<int> contactIds, string userName)
        {
            var result = new QuaffeeLoversShopCheckResult();
            if (contactIds == null)
                return result;

            if (!_settings.IsIntegrationEnabled())
            {
                result.Errors.Add("WooCommerce integration is not enabled.");
                return result;
            }

            if (!_settings.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials _, out string credErr))
            {
                result.Errors.Add(credErr ?? "Woo API credentials are not available.");
                return result;
            }

            string targetRole = GetTargetRole();
            foreach (int contactId in contactIds.Distinct())
            {
                if (contactId <= 0 || contactId == (int)SystemConstants.CustomerConstants.SundryCustomerID)
                    continue;

                result.Checked++;
                QuaffeeLoversProcessResult sync = TrySyncFromWoo(contactId, userName);
                if (!string.IsNullOrWhiteSpace(sync.Message) && !sync.FoundOnWoo && !sync.Succeeded)
                    result.Errors.Add(contactId + ": " + sync.Message);
                else if (!sync.FoundOnWoo)
                    result.NotOnShop++;
                else if (sync.AlreadyMemberOnWoo || WooCommerceApiClient.RoleIsMember(sync.ShopRole, targetRole))
                    result.AlreadyMember++;
                else
                    result.OnShopNotMember++;
            }

            return result;
        }

        public QuaffeeLoversProcessResult InviteContact(int contactId, string userName)
        {
            EnsureReady();
            var existing = _grants.GetByContactId(contactId);
            if (existing != null && existing.ExcludeFromInvite)
            {
                return new QuaffeeLoversProcessResult
                {
                    AlreadyRecorded = true,
                    Message = MessageProvider.Get(MessageKeys.QuaffeeLovers.InviteExcluded)
                };
            }

            return TryWelcomeContact(contactId, userName);
        }

        public void DismissContact(int contactId, string userName, string notes = null)
        {
            if (!QuaffeeLoversGrantRepository.TableSeen() || contactId <= 0)
                return;
            var grant = _grants.GetByContactId(contactId) ?? new QuaffeeLoversGrant { ContactID = contactId };
            grant.DismissedUtc = DateTime.UtcNow;
            grant.DismissedBy = userName;
            if (!string.IsNullOrWhiteSpace(notes))
                grant.Notes = notes.Trim();
            grant.WooOrderCount = CountWooOrders(contactId);
            _grants.Save(grant);
            AppLogger.WriteLog("woo", "Quaffee Lovers dismissed for contact " + contactId, userName);
        }

        private QuaffeeLoversProcessResult ProcessContact(int contactId, string matchEmail, long wooCustomerId,
            string userName, bool sendWelcomeIfNew, bool manualInvite)
        {
            var result = new QuaffeeLoversProcessResult();
            if (contactId <= 0 || contactId == (int)SystemConstants.CustomerConstants.SundryCustomerID)
            {
                result.Message = "Not a regular contact.";
                return result;
            }

            if (!IsFeatureEnabled())
            {
                result.Message = "Quaffee Lovers is turned off in WooCommerce setup.";
                return result;
            }

            EnsureReady();
            int count = CountWooOrders(contactId);
            result.WooOrderCount = count;
            int threshold = GetOrderThreshold();
            result.ThresholdMet = count >= threshold;

            string role = GetTargetRole();
            var existing = _grants.GetByContactId(contactId);
            if (existing != null && existing.ExcludeFromInvite && !manualInvite)
            {
                result.AlreadyRecorded = true;
                result.Message = MessageProvider.Get(MessageKeys.QuaffeeLovers.InviteExcluded);
                RefreshWooContactInfo(contactId, wooCustomerId, matchEmail, count, existing);
                return result;
            }

            if (existing != null && existing.DismissedUtc.HasValue && !manualInvite)
            {
                result.AlreadyRecorded = true;
                result.Message = "This contact was dismissed from the invite list.";
                RefreshWooContactInfo(contactId, wooCustomerId, matchEmail, count, existing);
                return result;
            }

            if (existing != null && !manualInvite && existing.WelcomeEmailSentUtc.HasValue
                && (existing.RoleGrantedUtc.HasValue || existing.AlreadyMemberOnWoo))
            {
                result.AlreadyRecorded = true;
                result.AlreadyMemberOnWoo = existing.AlreadyMemberOnWoo;
                result.Succeeded = true;
                result.Message = "Already a Quaffee Lovers member (welcome email sent).";
                RefreshWooContactInfo(contactId, wooCustomerId, matchEmail, count, existing);
                return result;
            }

            if (!result.ThresholdMet && !manualInvite)
            {
                result.Message = string.Format(CultureInfo.InvariantCulture,
                    "Needs {0} completed shop orders ({1} so far).", threshold, count);
                RefreshWooContactInfo(contactId, wooCustomerId, matchEmail, count, existing);
                return result;
            }

            if (!_settings.TryGetApiCredentials(out WooCommerceApiClient.ApiCredentials creds, out string credErr))
            {
                result.Message = credErr ?? "Woo API credentials are not available.";
                return result;
            }

            Contact contact = _contacts.GetById(contactId);
            string email = !string.IsNullOrWhiteSpace(matchEmail) ? matchEmail.Trim() : PickEmail(contact);
            if (string.IsNullOrWhiteSpace(email))
            {
                result.Message = "No email address to match a Woo customer.";
                return result;
            }

            var customer = _api.FindCustomerByEmail(creds, email, out string lookupDetail, new[] { role });
            if (customer == null)
            {
                result.Message = lookupDetail ?? "No Woo customer for that email.";
                RecordGrant(contactId, wooCustomerId > 0 ? wooCustomerId : (long?)null, email, count,
                    existing?.WooRoleAtGrant ?? "customer",
                    alreadyMember: false, roleGrantedUtc: existing?.RoleGrantedUtc,
                    welcomeSentUtc: existing?.WelcomeEmailSentUtc, userName,
                    notes: result.Message, existing);
                return result;
            }

            if (wooCustomerId <= 0)
                wooCustomerId = customer.Id;

            bool alreadyMember = WooCommerceApiClient.CustomerHasRole(customer, role);
            result.AlreadyMemberOnWoo = alreadyMember;
            string rolesOnShop = customer.RolesDisplay ?? "customer";

            DateTime? welcomeUtc = existing?.WelcomeEmailSentUtc;

            // Live shop must not gain the member role while local email is in test mode.
            if (ConfigHelper.GetBool("EmailTestMode", false))
            {
                if (sendWelcomeIfNew && !welcomeUtc.HasValue)
                    _email.SendWelcome(contact, count, out _);

                string testTo = ConfigHelper.GetString("EmailTestRecipient", "warren@machanik.com");
                result.Succeeded = true;
                result.Message = MessageProvider.Format(MessageKeys.QuaffeeLovers.InviteTestMode, testTo);
                RecordGrant(contactId, customer.Id, email, count, rolesOnShop, false, null, null, userName,
                    notes: result.Message, existing);
                RefreshWooContactInfo(contactId, customer.Id, email, count, existing);
                AppLogger.WriteLog(SystemConstants.LogTypes.Woo,
                    "Quaffee Lovers contact " + contactId + ": email test mode — shop role not changed, not marked as member.",
                    userName);
                return result;
            }

            if (sendWelcomeIfNew && !welcomeUtc.HasValue)
            {
                if (!_email.SendWelcome(contact, count, out string mailErr))
                {
                    result.Message = MessageProvider.Format(MessageKeys.QuaffeeLovers.InviteWelcomeFailed,
                        mailErr ?? "email could not be sent.");
                    RecordGrant(contactId, customer.Id, email, count, rolesOnShop, alreadyMember,
                        existing?.RoleGrantedUtc, null, userName, notes: result.Message, existing);
                    RefreshWooContactInfo(contactId, customer.Id, email, count, existing);
                    return result;
                }

                result.WelcomeEmailSent = true;
                welcomeUtc = DateTime.UtcNow;
            }

            DateTime? grantedAt = existing?.RoleGrantedUtc;
            if (!alreadyMember)
            {
                _settings.TryGetWordPressRoleCredentials(out WooCommerceApiClient.WordPressRoleCredentials wpRoleCreds, out _);
                if (_api.SetCustomerRole(creds, customer.Id, role, email, wpRoleCreds, out string grantDetail))
                {
                    result.RoleGranted = true;
                    grantedAt = DateTime.UtcNow;
                    alreadyMember = true;
                    result.AlreadyMemberOnWoo = true;
                    var refreshed = _api.FindCustomerByEmail(creds, email, out string _, new[] { role });
                    if (refreshed != null && !string.IsNullOrWhiteSpace(refreshed.RolesDisplay))
                        rolesOnShop = refreshed.RolesDisplay;
                    else
                        rolesOnShop = role;
                }
                else
                {
                    result.Message = welcomeUtc.HasValue
                        ? MessageProvider.Format(MessageKeys.QuaffeeLovers.InviteRoleFailedAfterWelcome,
                            grantDetail ?? "Could not set the Woo member role.")
                        : (grantDetail ?? "Could not set the Woo member role.");
                    RecordGrant(contactId, customer.Id, email, count, rolesOnShop, false, null, welcomeUtc, userName,
                        notes: result.Message, existing);
                    RefreshWooContactInfo(contactId, customer.Id, email, count,
                        new QuaffeeLoversGrant
                        {
                            WooRoleAtGrant = rolesOnShop,
                            AlreadyMemberOnWoo = false,
                            WelcomeEmailSentUtc = welcomeUtc,
                            RoleGrantedUtc = null
                        });
                    return result;
                }
            }

            RecordGrant(contactId, customer.Id, email, count, rolesOnShop, alreadyMember, grantedAt, welcomeUtc, userName,
                manualInvite ? "Manual invite from Contact Details or system tool." : "Invite after Order Done.",
                existing);

            result.Succeeded = welcomeUtc.HasValue && alreadyMember;
            result.AlreadyRecorded = result.Succeeded;
            if (string.IsNullOrEmpty(result.Message))
            {
                if (result.RoleGranted && result.WelcomeEmailSent)
                    result.Message = "Granted Quaffee Lovers member role and sent welcome email.";
                else if (alreadyMember && result.WelcomeEmailSent)
                    result.Message = "Already a member on the shop; sent welcome email.";
                else if (alreadyMember && welcomeUtc.HasValue)
                    result.Message = "Already a member on the shop; welcome email was already sent.";
                else
                    result.Message = "Granted Quaffee Lovers member role and sent welcome email.";
            }

            RefreshWooContactInfo(contactId, customer.Id, email, count,
                new QuaffeeLoversGrant
                {
                    WooRoleAtGrant = rolesOnShop,
                    AlreadyMemberOnWoo = alreadyMember,
                    WelcomeEmailSentUtc = welcomeUtc,
                    RoleGrantedUtc = grantedAt
                });

            AppLogger.WriteLog("woo",
                string.Format(CultureInfo.InvariantCulture,
                    "Quaffee Lovers contact {0}: orders={1}, granted={2}, alreadyMember={3}, welcome={4}",
                    contactId, count, result.RoleGranted, alreadyMember, result.WelcomeEmailSent),
                userName);
            WooCommerceUserLog.Write("Quaffee Lovers",
                "Contact " + contactId + ": " + result.Message, userName);

            return result;
        }

        private void RecordGrant(int contactId, long? wooCustomerId, string email, int count, string role,
            bool alreadyMember, DateTime? roleGrantedUtc, DateTime? welcomeSentUtc, string userName, string notes,
            QuaffeeLoversGrant existing)
        {
            var grant = existing ?? new QuaffeeLoversGrant { ContactID = contactId, RecordedBy = userName };
            grant.WooCustomerId = wooCustomerId;
            grant.MatchEmail = email;
            grant.WooOrderCount = count;
            grant.WooRoleAtGrant = role;
            grant.AlreadyMemberOnWoo = alreadyMember;
            grant.RoleGrantedUtc = roleGrantedUtc;
            grant.WelcomeEmailSentUtc = welcomeSentUtc;
            if (string.IsNullOrEmpty(grant.RecordedBy))
                grant.RecordedBy = userName;
            if (!string.IsNullOrWhiteSpace(notes))
                grant.Notes = notes.Trim();
            if (welcomeSentUtc.HasValue)
            {
                grant.InviteSentUtc = welcomeSentUtc;
                grant.InviteSentBy = userName;
            }
            else
            {
                grant.InviteSentUtc = null;
                grant.InviteSentBy = null;
            }
            _grants.Save(grant);
        }

        private void RefreshWooContactInfo(int contactId, long wooCustomerId, string email, int count,
            QuaffeeLoversGrant grantHint)
        {
            bool member = IsRecordedMember(grantHint);
            _wooContacts.UpsertImportStats(contactId,
                wooCustomerId > 0 ? wooCustomerId : (long?)null,
                email, count, member, DateTime.UtcNow);
        }

        /// <summary>
        /// Tracker membership starts only after the welcome email is sent, and only if the shop
        /// member role is also in place. Eligibility or a shop role without the welcome is not membership.
        /// </summary>
        private static bool TestModeInviteAlreadyRecorded(QuaffeeLoversGrant existing)
        {
            if (existing == null || existing.WelcomeEmailSentUtc.HasValue || string.IsNullOrWhiteSpace(existing.Notes))
                return false;
            string template = MessageProvider.Get(MessageKeys.QuaffeeLovers.InviteTestMode) ?? string.Empty;
            int token = template.IndexOf("{0}", StringComparison.Ordinal);
            string prefix = token > 0 ? template.Substring(0, token) : template;
            return prefix.Length > 0 && existing.Notes.StartsWith(prefix, StringComparison.Ordinal);
        }

        private static bool IsRecordedMember(QuaffeeLoversGrant grant)
        {
            return grant != null
                && grant.WelcomeEmailSentUtc.HasValue
                && (grant.RoleGrantedUtc.HasValue || grant.AlreadyMemberOnWoo);
        }

        private string StoredShopRole(QuaffeeLoversGrant grant)
        {
            string target = GetTargetRole();
            if (grant != null && !string.IsNullOrWhiteSpace(grant.WooRoleAtGrant)
                && (!IsMemberOnShop(grant.WooRoleAtGrant, target) || IsRecordedMember(grant)))
                return grant.WooRoleAtGrant.Trim();
            return "customer";
        }

        private static string ShopRoleForDisplay(QuaffeeLoversGrant grant, bool isMember, string targetRole)
        {
            if (grant != null && !string.IsNullOrWhiteSpace(grant.WooRoleAtGrant))
                return grant.WooRoleAtGrant.Trim();
            return isMember ? targetRole : "customer";
        }

        /// <summary>True only when the shop role string includes the configured member role.</summary>
        public static bool IsMemberOnShop(string shopRole, string targetRole) =>
            WooCommerceApiClient.RoleIsMember(shopRole, targetRole);

        private static string PickEmail(Contact contact)
        {
            if (contact == null)
                return null;
            if (!string.IsNullOrWhiteSpace(contact.EmailAddress))
                return contact.EmailAddress.Trim();
            if (!string.IsNullOrWhiteSpace(contact.AltEmailAddress))
                return contact.AltEmailAddress.Trim();
            return null;
        }

        private static string BuildStatusLabel(QuaffeeLoversContactStatus s)
        {
            if (!s.FeatureEnabled)
                return string.Empty;
            if (s.QuaffeeLoversMember)
                return "Member";
            if (s.ExcludeFromInvite)
                return "Not Invited";
            if (s.WelcomeEmailSentUtc.HasValue && s.HasWooCustomer != false)
                return "Welcome sent";
            if (s.HasWooCustomer == false)
                return "Not on shop";
            if (!s.ThresholdMet)
                return s.WooOrderCount + "/" + s.OrderThreshold;
            return "Eligible";
        }

        private static string BuildStatusTooltip(QuaffeeLoversContactStatus s)
        {
            var lines = new List<string>();
            if (!s.FeatureEnabled)
                return string.Empty;
            lines.Add(s.ImportedOrderCount + " Woo-imported order(s); "
                + s.WooOrderCount + " completed; threshold " + s.OrderThreshold + ".");
            if (s.ExcludeFromInvite)
                lines.Add("Do Not Invite As Member is on. Order Done will not send the welcome or grant the shop role. Force Member on this page still can.");
            if (!string.IsNullOrWhiteSpace(s.Email))
                lines.Add("Match email: " + s.Email);
            if (s.HasWooCustomer == true)
            {
                lines.Add("Woo customer" + (s.WooCustomerId.HasValue ? " #" + s.WooCustomerId.Value : "") + ".");
                if (!string.IsNullOrWhiteSpace(s.ShopRole))
                    lines.Add("Shop role: " + s.ShopRole + " (target: " + s.TargetRole + ").");
            }
            else if (s.HasWooCustomer == false)
                lines.Add("No Woo customer for this email yet — use Check Woo.");
            if (s.QuaffeeLoversMember)
            {
                if (s.AlreadyMemberOnWoo && !s.RoleGrantedUtc.HasValue)
                    lines.Add("Was already a member on the shop.");
                if (s.RoleGrantedUtc.HasValue)
                    lines.Add("Member role granted " + s.RoleGrantedUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm") + ".");
                if (s.WelcomeEmailSentUtc.HasValue)
                    lines.Add("Welcome email sent " + s.WelcomeEmailSentUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm") + ".");
            }
            else
            {
                if (s.AlreadyMemberOnWoo)
                    lines.Add("The shop already has the member role, but the welcome email has not been sent — they are not marked as a member in Tracker yet.");
                if (s.RoleGrantedUtc.HasValue)
                    lines.Add("Tracker recorded a grant attempt but the shop does not show the "
                        + s.TargetRole + " role — use Check Woo or Force member.");
                if (s.WelcomeEmailSentUtc.HasValue)
                    lines.Add("Welcome email was sent " + s.WelcomeEmailSentUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                        + " but they are not a member on the shop yet.");
                if (s.ThresholdMet && s.FeatureEnabled && !s.ExcludeFromInvite)
                    lines.Add("Eligible — invite after Order Done, or use Check Woo, Invite member, or Force member.");
            }
            return string.Join(Environment.NewLine, lines);
        }
    }
}
