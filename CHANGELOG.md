# TrackerSQL changelog

Release notes for shipped TrackerSQL versions. Newest first.

## 3.0.4.9 — 2026-12-07

**Quaffee Driver:** 0.5.14 (supplier pickup confirms Collected with no signature; an alternative address is still a signed delivery; the app offers a newer web or APK version once).

### Features

- **Contacts: search by Contact Type** — **Filter by → Contact Type** shows a list of contact types instead of the search box; choosing one lists those contacts straight away. New sortable **Contact Type** column.

### Fixed

- **Supplier is not a collection** — A new order for a supplier contact uses the delivery person stored on the contact. Collection stays for customers who collect from the shop.
- **Driver tracking** — Loading a delivery day no longer fails with "ORDER BY items must appear in the select list if SELECT DISTINCT is specified."
- **Publish missed SQL packs** — `SQLCommands-ClientMail-02.xml` (Send History table) and several GoLive / Archive packs were not in `TrackerSQL.csproj`, so Publish left them out. All `App_Data` SQL packs now publish.
- **Driver alt-address POD** — Orders with a deliver-to / alternative address no longer use the **Collected** flow, either when Delivered By was left as Collect (shop) or when the customer's contact type is Collection only (e.g. Supplier delivering on their behalf to Vredehoek Spar). The app shows **Delivered** with signature; Order Detail and save also move Collect off those orders onto the alt address driver (or area / system default).
- **Supplier tagging packs** — `SQLCommands-DriverGps-17.xml`, `-18.xml` and `SQLCommands-SupplierContacts-01.xml` (and GoLive copies) match exactly **Cape Coffee**, so **The Cape Coffee Co** (a client) is no longer re-tagged Supplier. DriverGps-17 also had a missing bracket that could tag every contact with no contact type as Supplier.

### Go-live notes

- Set live `Web.config` **`Version` → 3.0.4.9**. Publish `bin\TrackerSQL.dll`. Also publish `Pages/Contacts.aspx` (+ code-behind) and the updated `App_Data` supplier SQL packs if those contacts need retagging. `driver/` is Quaffee Driver **0.5.14** (hard-refresh `/driver/`). No new appSetting.

## 3.0.4.8 — 2026-12-01

**Quaffee Driver:** 0.5.14 (unchanged).

### Fixed

- **Areas lookup** — Searching for an area and then choosing it shows that area's delivery days.
- **Monthly recurring day** — A monthly order stays on the delivery day closest to its day of the month. It is not pulled into the previous month when that week still has a delivery day in the target month (the 1st stays on 1, 2 or 3 December, not 30 November).
- **Delivery day from the area prep table** — Weekly recurring orders and shop imports take the open prep day for when the order is placed. Before the cutoff on a prep day, that row is used (Constantia Monday is Monday delivery; Pinelands Monday before the cutoff is Tuesday). After the cutoff, or on a day that is not a prep day (a Friday run), the next prep day is used. The cutoff defaults to 12:00 and is set under System Preferences → Prep day cutoff (`PrepDateRolloverHour`). It was previously fixed at 14:00 and the hour was dropped before the check, so midday never moved the day.

### Go-live notes

- Publish `bin/`, `Classes/AreaPrepSlot.cs`, `Classes/TrackerTools.cs`, `Managers/CoffeeCheckupManager.cs`, `Managers/WooCommerceOrderImportManager.cs`, `Repositories/AreasRepository.cs`, `Tools/SystemPreferences.aspx` (+ code-behind), `Resources/Messages.resx`. Live `Web.config` **`Version` → 3.0.4.8**. Optional appSetting `PrepDateRolloverHour` (default 12). No new SQL pack. Recycle.

### 3.0.4.12 notes (included in 3.0.4.8)

**Quaffee Driver:** 0.5.14 (unchanged).

### Features

- **Duplicate contact warning** — Insert on Contact Details, Add Contact on a Woo order, and a Woo import that would create a contact now stop when the email, mobile, or company name already exists. Type YES to create it anyway, merge to fill blank fields on the existing contact, or ignore to leave it unchanged.

### Go-live notes

- Publish `bin/`, `Pages/ContactDetails.aspx` (+ code-behind), `Tools/WooOrderImport.aspx` (+ code-behind), `Managers/ContactDuplicateChecker.cs`, `Managers/WooCommerceOrderImportManager.cs`, `Repositories/ContactsRepository.cs`, `Resources/Messages.resx`. Live `Web.config` **`Version` → 3.0.4.8**. No new SQL pack. Recycle.

### 3.0.4.11 notes (included in 3.0.4.8)

**Quaffee Driver:** 0.5.14 (unchanged).

### Features

- **Merge Contacts choices** — After a search, the page asks which details to copy onto the contact that stays enabled: the other email as the alternative email, and the postal code, phone, mobile, and address when they differ. An email you do not copy is still remembered. A later shop order that uses that address matches the contact you kept, instead of creating a new one.

### Go-live notes

- Publish `bin/`, `Tools/MergeContacts.aspx` (+ code-behind), `Managers/ContactMergeManager.cs`, `Repositories/ContactMergeRepository.cs`, `Repositories/ContactsRepository.cs`, `Models/ContactMergeModels.cs`, `Managers/XmlSchemaCommandRunner.cs`, `App_Data/SQLCommands-ContactMerge-01.xml` (and the GoLive copy), `Resources/Messages.resx`. Live `Web.config` **`Version` → 3.0.4.8**. Recycle. The first merge creates `ContactMergeAliasTbl` when the XML is on the server. You can also run that pack in XML to SQL.

### 3.0.4.10 notes (included in 3.0.4.8)

**Quaffee Driver:** 0.5.14 (unchanged).

### Features

- **Merge Contacts** — System Tools (and System → System Tools) opens a page where you search for one or two contacts by name, email, phone, or ID. The contact with the latest order is selected to stay enabled; you can change that. Compare shows shared company, email, phone, person, and postal code, and calls out when the email addresses differ. Merge moves orders, item usage, cup usage, and recurring orders onto the contact that stays enabled, then disables the other and notes both records. Repairs, shop membership, and prediction dates stay where they are.

### Go-live notes

- Publish `bin/`, `Tools/MergeContacts.aspx` (+ code-behind), `Tools/SystemTools.aspx`, `Site.Master`, `Managers/ContactMergeManager.cs`, `Repositories/ContactMergeRepository.cs`, `Models/ContactMergeModels.cs`, `Resources/Messages.resx`. Live `Web.config` **`Version` → 3.0.4.8**. No new SQL pack. Recycle. Open System Tools → Merge Contacts, compare two IDs, and confirm the counts before merging.

### 3.0.4.9 notes (included in 3.0.4.8)

**Quaffee Driver:** 0.5.14 (unchanged).

### Features

- **Do Not Invite As Member** — Contact Details → Settings has a checkbox for one contact. When it is on, Order Done (office prompt and driver auto-invite) does not send the Quaffee Lovers welcome and does not grant the shop member role. They also drop off the invite list. **Force Member** on that page still can. Turning the checkbox off allows the next qualifying Order Done to ask again.

### Go-live notes

- Publish `bin/`, `Pages/ContactDetails.aspx` (+ code-behind), `Managers/QuaffeeLoversMembershipManager.cs`, `Managers/WooCommerceSchemaInstaller.cs`, `Managers/XmlSchemaCommandRunner.cs`, `Repositories/QuaffeeLoversGrantRepository.cs`, `Models/QuaffeeLoversGrant.cs`, `Models/QuaffeeLoversModels.cs`, `App_Data/SQLCommands-WooCommerce-08.xml` (and the GoLive copy), `Resources/Messages.resx`. Live `Web.config` **`Version` → 3.0.4.8**. Recycle (schema adds `QuaffeeLoversGrantTbl.ExcludeFromInvite`, default off). On a contact, tick **Do Not Invite As Member**, complete a qualifying order, and confirm there is no invite prompt and the shop role is unchanged.

### Earlier 3.0.4.8 notes

**Quaffee Driver:** 0.5.14 (unchanged). No new app build: the invite runs on the server when a delivery is saved.

### Features

- **Quaffee Lovers from a driver delivery** — When the driver’s delivery runs Order Done and the contact has just reached the shop-order count, Tracker sends the welcome and grants the member role. System → Driver App → **Quaffee Lovers** controls it. On by default. When it is off, they stay on the invite list. The office Order Done page still asks before sending. Email test mode is unchanged (welcome goes to the test mailbox; the live shop role is not changed). A later order does not send that test copy again.
- **Driver App settings on a phone** — The settings form stacks to one column, and the install cards no longer force the page wider than the screen.

### Go-live notes

- Publish `bin/`, `Tools/DriverApp.aspx` (+ code-behind), `Managers/MobileDeliveryManager.cs`, `Managers/MobileApiSettingsManager.cs`, `Managers/OrderFlagsSchemaInstaller.cs`, `Managers/XmlSchemaCommandRunner.cs`, `Repositories/MobileApiSettingsRepository.cs`, `Models/MobileApiModels.cs`, `App_Data/SQLCommands-DriverGps-19.xml` (and the GoLive copy), `Resources/Messages.resx`, `Styles/Site.css`, `Site.Master`. Live `Web.config` **`Version` → 3.0.4.8**. Recycle (schema adds `MobileApiSettingsTbl.AutoInviteQuaffeeLover`, default on). Complete a qualifying delivery from the app with Order Done on and confirm the welcome. Open System → Driver App on a phone and confirm the settings fit the screen.

## 3.0.4.7 — 2026-11-19

**Quaffee Driver:** 0.5.9 (unchanged).

### Bug fixes

- **Quaffee Lovers membership** — Tracker marks someone as a member only after the welcome email is sent **and** the shop member role is in place. Order Done no longer records eligibility as membership. The shop role is granted only after a real welcome send. While **Email test mode** is on, Tracker never changes the live shop role and never marks them as a member (the welcome copy goes to the test mailbox only). **Disable member** always asks Woo to remove the member role (Woo often only reports `customer`, so Tracker used to skip the shop update). Disable also clears the welcome flag so they can be invited again. The welcome email CCs **SysCCEmailAddress** (orders@).

### Go-live notes

- Publish `bin/` and `Managers/QuaffeeLoversMembershipManager.cs`. Live `Web.config` **`Version` → 3.0.4.7**. Recycle. On Contact Details, **Disable member** for anyone who was marked a member without a real welcome, then invite again.

## 3.0.4.6 — 2026-11-19

**Quaffee Driver:** 0.5.9 (unchanged).

### Features and fixes

- **Quaffee Lovers at Order Done** — Membership is counted from Woo-linked Tracker orders marked **Done**, not from import. Woo import no longer records an invite. After Done, a **blocking Yes/No popup** asks whether to send the welcome (OK invites, Cancel is Not Now); a full-screen modal covers the page until they choose. Eligibility is not stored as the shop member role. Contact Details shows imported vs completed Woo order counts and **Invite Member** until the welcome is sent. Driver complete still records eligibility for the invite list without sending email.
- **Order Done per user** — Temp Order Done rows store **CreatedBy**. Two staff can close different orders at the same time; Tracker only loads and deletes the temp header that user was working on.
- **Order flag schema (DriverGps-15)** — Adding `AltAddressKindsTbl.IsSundryDefault` is a separate SQL batch from the UPDATE that uses it, so SQL Server no longer fails with “Invalid column name IsSundryDefault” when the column is first created.

### Go-live notes

- Publish `bin/`, `Pages/OrderDone.aspx` (+ code-behind), `Managers/QuaffeeLoversMembershipManager.cs`, `Managers/OrderDoneManager.cs`, `Managers/TempOrderSession.cs`, `App_Data/SQLCommands-OrderDone-02.xml`, `Resources/Messages.resx`. Live `Web.config` **`Version` → 3.0.4.6**. Recycle (schema adds `TempOrdersHeaderTbl.CreatedBy`). Complete a second Woo-linked order at threshold 2 and confirm the Yes/No member invite. Two staff can Order Done at once.

## 3.0.4.5 — 2026-11-19

**Quaffee Driver:** 0.5.9 (unchanged).

### Features and fixes

- **Woo import dates** — New imports take **delivery/dispatch** from the area's website promise (e.g. Cape Town Friday) when a window matches, and **prep** from that area's prep days. Walk-in / ZZName uses the Woo shipping area, not the sundry contact. The area prep cache is refreshed so a newly added Friday slot is used immediately. Decision steps are written to `woo.log` (and a one-line summary on `orders.log`).
- **Woo import area move** — If the Woo shipping address has changed and now maps to a different area, the order (and the contact) use that new area’s dates. A staff-set area is kept when the address has not moved.
- **Woo import delivery vs Collection** — A Woo **delivery** order is never left on the contact’s Collection default; Delivered By becomes the area’s delivery person (and the contact default is updated).
- **Woo import change log** — Contact field diffs (including area and Delivered By) are always written to the contact Change Log after import, not only when the preview change list was non-empty.

### Go-live notes

- Publish `bin/`, `Managers/WooCommerceOrderImportManager.cs` (+ related managers/repos), `Classes/TrackerTools.cs`, `Resources/Messages.resx`. Live `Web.config` **`Version` → 3.0.4.5**. Recycle; import a Cape Town Woo order and check prep/delivery plus `App_Data/woo.log`.

## 3.0.4.4 — 2026-11-18

**Quaffee Driver:** 0.5.9 (unchanged).

### Features and fixes

- **Recurring order pause / skip** — **Recurring Order Details** → **Pause / Skip**: skip by weeks or resume date; shifts last-done and recalculates next dates; emails the contact; **Revert** undoes pause in DB. Optional **Contact Away** row (reason **Recurring Pause**, `SQLCommands-RecurringPause-01.xml`).
- **Layout** — Pause dialog uses a **How Long To Skip** panel; wider modal; date hint under the picker.

### Go-live notes

- Publish `bin/`, `Pages/RecurringOrderDetails.aspx` (+ code-behind), managers/repos, `Resources/Messages.resx`, `Styles/Site.css`, `App_Data/SQLCommands-RecurringPause-01.xml` (+ GoLive copy). Live `Web.config` **`Version` → 3.0.4.4**. Recycle; test pause, away list, and revert.

## 3.0.4.3 — 2026-11-17

**Quaffee Driver:** 0.5.9 (unchanged from 3.0.4.2).

### Features and fixes

- **Woo product pull grid** — Columns are a percentage of the panel (Svd and Impt stay narrow). Text stays on one line and ellipsizes. No horizontal scrollbar.
- **Order Detail** — Order type is hidden for supplier and collection-only contacts. Wait overlay uses a spinning coffee-bean mark and a real status message (not the deliver-to id).
- **XMLtoSQL** — File list defaults to newest date first, with a name sort toggle.

### Go-live notes

- Includes everything listed under **3.0.4.2** (that build was not published on its own).
- Publish the site, including `Styles/Site.css`, `Site.Master`, `Scripts/trackerWaitOverlay.js`, `images/animi/coffee-beans-spin.svg`, and `driver/`. Live `Web.config` **`Version` → 3.0.4.3**. Hard-refresh Woo Mapping after recycle.

## 3.0.4.2 — 2026-11-12

**Quaffee Driver:** 0.5.9.

### Features and fixes

- **Alt address schedule** — Prep and delivery dates use the **deliver-to address area** when an alternative address is selected on the order (not only the billing contact's area).
- **Supplier orders** — New orders for Collection-only contact types (e.g. Supplier) default **Delivered By** to Collection.
- **Supplier collections (driver)** — Stops ask **Is this collected?**; primary button is **Collected**; no signature/terms. Server accepts a simple Collected sync.
- **Driver phones** — Cell takes precedence over landline; numbers matching Driver App landline prefixes are treated as phone (not WhatsApp). Contact person name shown on the stop detail.

### Go-live notes

- Publish `bin/`, Order Detail, mobile managers/repos, rebuilt `driver/` (0.5.9) and `Downloads/QuaffeeDriver.json` (APK when shipped). Live `Web.config` **`Version` → 3.0.4.2**. Recycle; test alt-address dates, a supplier order → Collection, and Collected on the driver app.

## 3.0.4.1 — 2026-11-10

**Quaffee Driver:** 0.5.8 (unchanged).

### Features and fixes

- **Quaffee Lovers** — After N Woo-imported orders, grant the shop member role and send a welcome email. Settings on WooCommerce Mapping; invite tool (`Tools/QuaffeeLoversInvite.aspx`); Contact Details **Settings** tab with Check Woo, Invite, Force member, and Disable. Schema `SQLCommands-WooCommerce-06.xml` (`QuaffeeLoversGrantTbl`, settings columns, `WooContactInfoTbl` member flags).
- **Shop member roles** — WordPress mu-plugin (`Documentation/WooIntegration/wordpress-mu-plugin-tracker-user-roles.php`) grants/removes roles via Woo API keys (`wc-tracker/v1/users/roles`). Optional WP application-password fields in `SQLCommands-WooCommerce-07.xml`. **Verify shop login** on Woo Mapping and Contact Details. Member status reflects the **actual shop role**, not Tracker grant/email flags alone.
- **Contact Details** — Portal and Woo sections moved to **Settings** tab (first tab); Stati stay on the main form.
- **Portal** — Home shows a Quaffee Lovers member banner when the contact has the member role on the shop.
- **Supplier collections** — Contact type **Supplier** with **Collection only** (Lookups → Contact Types). Driver app can show supplier pickups (`SQLCommands-DriverGps-17.xml`, `-18.xml`). Optional data pack `SQLCommands-SupplierContacts-01.xml` tags known suppliers.

### Go-live notes

- Back up live OtterDb. Publish `bin/` and changed pages/managers. Upload `App_Data/SQLCommands-WooCommerce-06.xml`, `-07.xml`, `SQLCommands-DriverGps-17.xml`, `-18.xml`, and `SQLCommands-SupplierContacts-01.xml` (GoLive copies optional). Copy the WordPress mu-plugin to `wp-content/mu-plugins/` on the shop.
- Live `Web.config` **`Version` → 3.0.4.1** only. Recycle; check `/api/v1/ping`. Open Woo Mapping once (schema 06/07). Run **SupplierContacts-01** via XMLtoSQL if you want supplier contacts auto-tagged. Enable Quaffee Lovers; **Verify shop login** → Role grant API OK.

## 3.0.3.14 — 2026-11-10

**Quaffee Driver:** 0.5.8 (unchanged).

### Features and fixes

- **Woo import contact match** — Prefer enabled contacts, then disabled (so a disabled match like Karen Chilton is found). Gear-only orders only fall back to ZZName when no contact matches.
- **Woo import GPS** — New/updated contacts and ZZName alt addresses run `EnsureForContact` / `EnsureForDeliverToAddress` on import.
- **GPS accuracy** — Check uses the current (unsaved) address boxes; strip checkout junk such as `Company Name - …`; reject vague city-only matches when a postcode centroid exists (Salute / Section Street).
- **Delivery route StopKey** — Saved driver plans key by `(RouteDate, PersonID, ContactID, StopKey)` so ZZName and alternative addresses are separate stops (`SQLCommands-DriverGps-16.xml`). Office delivery-sheet drag-order normalises StopKey from today's orders (alt address id, not 0); plan join accepts legacy `StopKey 0` rows when the order uses a deliver-to address (Karen Chilton → Mark Chilton).
- **Blocking wait overlay** — Full-screen overlay on postbacks and partial postbacks so busy progress is visible site-wide (`Scripts/trackerWaitOverlay.js`, `Site.css`).
- **Send Client Mail history** — Batches logged in `ClientMailSendLogTbl` and shown as Send History (`SQLCommands-ClientMail-02.xml`).
- **Woo product map** — Match enabled Tracker SKUs before disabled / leading-underscore SKUs; copy the first variant's item onto unmatched siblings.

### Go-live notes
- Upload `bin/`, changed managers/repos/pages, `Scripts/trackerWaitOverlay.js`, `Site.Master`, `Styles/Site.css`, `Styles/MobileStaff.css`, `App_Data/SQLCommands-DriverGps-16.xml` and `SQLCommands-ClientMail-02.xml` if not already applied. Live `Web.config` **`Version` → 3.0.3.14** only. Recycle; drag an alt-address stop on the delivery sheet and confirm it stays put after save.


## 3.0.3.13 — development

- **Send Client Mail** — Three panels: message (default header includes `Dear [#FIRSTNAME#],`; greeting is edited in the header, not a separate tick), saved messages in `ClientMailTemplatesTbl`, a filter builder (And/Or, brackets, Last Item Type, Email Primary/All with Contains/Equals/Starts With and Does Not…), CSV export, 1-minute filter cookie, and Applying…/Sending… on the busy buttons. Test and send still use popups. Schema pack `SQLCommands-ClientMail-01.xml`.
- **Layout** — Delivery Sheet, Order Detail, Send Checkup, and Contacts last-order column pick up the same page-tone / CSS updates.

## 3.0.3.11 — 2026-11-01

**Quaffee Driver:** 0.5.8 (unchanged). **Release doc:** [Documentation/RELEASE-3.0.3.11.md](Documentation/RELEASE-3.0.3.11.md).

### Features and fixes
- **Alt Address Types lookup** — Lookups tab for alternative-address types (code, name, **Counts toward tracking**, sort, on/off). `SQLCommands-DriverGps-14.xml` / `-15.xml`. Unticked types skip usage / Next Coffee when Order Done (gift, on their behalf, **Ad hoc** / Sundry by default).
- **ZZName alternative addresses** — Recipient on Order Detail is **Standard** (notes, no GPS) or an alternative address (**New alternative…** popup, pencil to edit). ZZName guest sites use **Ad hoc** (stored as Sundry for accounting) with person name as the label and deliver-to, plus Created/Last used (`SQLCommands-DriverGps-13.xml`). Woo gear/ZZName (not collect) matches or creates that alt. Second order / Contact Details can **create a contact**; done Ad hoc orders move to that contact and tracked items (coffee, filter, and the other prediction types) become usage history so Next Coffee can be calculated. System Tools purges unused ZZName alts after 12 months. Walk-in collect-at-depot is not ZZName.
- **ZZName walk-in site** — address after `Name:` is the driver stop address (Navigate works). Area and a one-off GPS point live on the order (`WalkInAreaID` / lat / lng, schema pack `SQLCommands-DriverGps-12.xml`), never on contact 9. Order Detail shows Area for ZZName; sheet, driver app, and Driver tracking use it. **Open Order** / stop name open Order Detail, not the shared ZZName contact.
- **Schema packs** — the site and the mobile API check the database (the table or column the pack adds). They open the XML, in `App_Data` or `App_Data\Archive`, only when that object is missing. A restored database that already has the column does not need the file.
- **Woo import** — creating (or refreshing) a Tracker order writes `orders.log`: who imported it, Tracker order, contact, and the Woo order number / id.
- **Checkup holiday note** — the closure heads-up in the Send Checkup email is HTML again (`Heads-up` in italics), not literal `&lt;i&gt;` tags.
- **Default start time** — System Preferences → GPS & Drivers → Arrival times: expected times on the driver app and Driver tracking start from this clock (default 08:00) until the driver leaves the depot or delivers. The delivery log records when they actually start (`SQLCommands-DriverGps-11.xml`).
- **Change how a delivery was done** — Contact Details → Proof of Delivery: **Change** on a row to pick a different Delivery Outcome if the driver chose the wrong type. Does not undo Order Done.
- **Mobile Tracker link** — hamburger menu **Tracker Site**, and the driver app More page **Open Tracker**, go to the office site.
- **Mobile-friendly admin** — Delivery Outcomes, Delivery Promise Rules, and Lookups → Areas: tables fit a phone (no 600 px lock, larger tap targets, wrap on edit).
- **Area codes on Driver tracking** — the Area column uses the Lookups → Areas code (or the automatic abbreviation); full name is the tooltip. The driver sheet shows the same code. Stops with no GPS point are orange (list and legend).
- **Delivery Sheet area codes** — per-user **Show Area Codes** (on the sheet, and User Information) puts the area abbreviation next to the client.
- **Alternative address Save** — Contact Details → Save Address shows **Saving** and ignores a second click.
- **Order Done / gift or on behalf** — orders to a Gift or On their behalf alternative address do not write usage or move Next Coffee / filter dates.
- **Filter (and other non-coffee) predictions** — next date uses how often that item is actually delivered (ignore split deliveries under 14 days). Contact 466's filters every 2–3 months no longer land in 2027 because daily cups were ~0.1.
- **System Tools → Recalc Prediction Dates** — the same bulk run now updates Next Filter / Clean / Descale / Service as well as Next Coffee. Stale also includes a next filter more than 3 months after the last filter (untick Stale to redo everyone).
- **Lookups → Areas** — adding a second (or later) prep day for an area works (the Add button now inserts; it previously did nothing once the first day existed).
- **Delivery Sheet SQL** — `SELECT DISTINCT` sort uses **AreaName** / **ContactName** aliases (fixes error on ZZName/courier stops).
- **Lookups → Areas paging** — selected area stays correct across pages; panel title **Delivery Days for {area} Area**.
- **Contact Details ViewState** — session page state and lighter POD grid (contact 9 / large signatures); stale ViewState reloads instead of application error.
- **Order Detail Recipient** — row only when the contact has alternative addresses enabled (or ZZName), not for every order with an old deliver-to id.

### Go-live notes
- Upload `bin/`, pages/managers/repos/models, `App_Data/SQLCommands-DriverGps-12.xml` through `-15.xml` (+ GoLive copies), `Styles/Site.css`, `Site.Master`, `AddContact.png`. Live `Web.config` **`Version` → 3.0.3.11** only. Recycle; check `/api/v1/ping` and delivery sheet with a ZZName courier order.

## 3.0.3.10 — (merged into 3.0.3.11)

_See 3.0.3.11 above; version 3.0.3.10 was not shipped separately._

## 3.0.3.9 — 2026-10-28

### Features and fixes
- **Alternative delivery addresses (Contact Details)** — one **Mobile** number per site; address column truncates with ellipsis (full line on hover); GPS column shows badge only (coordinates on the pill tooltip, **Check** unchanged).
- **Quaffee Driver 0.5.8** — **Site contact** on deliver-to stops (call, WhatsApp, navigate); deliver-to sites for the day download with the sheet on Wi‑Fi (**Save everything on this phone**). Sheet uses deliver-to mobile when set.
- **Mobile API** — `GET /api/v1/delivery/deliver-to-sites`; schema pack `SQLCommands-DriverGps-10.xml` (`ContactDeliverToAddressTbl.CellNumber`, legacy `PhoneNumber` column retained for migration).

### Go-live notes
- Upload `bin/`, `Pages/ContactDetails.aspx` (+ code-behind), managers/repos/models, `App_Data/SQLCommands-DriverGps-10.xml`, rebuilt `driver/` (0.5.8) and `Downloads/QuaffeeDriver.json` (APK when you ship it). In live `Web.config` set `Version` to **3.0.3.9** only. Recycle the site; check `/api/v1/ping`.

## 3.0.3.8 — 2026-10-28

### Features and fixes
- **Quaffee Driver 0.5.7** — deliver-to orders show the **recipient** (not the billing contact) for “Received by” when the alternative address has no separate site label; **About** on More lists app version, server and latest Tracker APK version. Depot **alternative person** on collections unchanged from 0.5.6.
- **Order Entry** — **Order #** column and search by order number; **Order detail** shows Tracker order number in the subtitle and status bar.
- **Order detail** — manual **Woo link** refreshes the Woo row without a full page reload.
- **Orders log** — creating an order with a deliver-to recipient writes **Delivery on behalf** details to `orders.log`.

### Go-live notes
- Upload `bin/`, changed pages/managers, `App_Data/SQLCommands-DriverGps-09.xml` and `SQLCommands-WooCommerce-05.xml` if not already applied, rebuilt `driver/` (0.5.7) and `Downloads/QuaffeeDriver.json` (APK when you ship it). In live `Web.config` set `Version` to **3.0.3.8** only (merge secrets from your live template). Recycle the site; check `/api/v1/ping`.

## 3.0.3.7 — 2026-10-25

- **Delivery on behalf** — Contact Details: **Delivery on Behalf** flag and deliver-to addresses (short name, GPS). **Order Detail**: **Recipient** picker (main vs deliver-to), auto P/Order `ShortName-yyyyMMdd-n` when the same customer has more than one deliver-to order on a day (`-2`, `-3`, …). **Delivery sheet** and **driver app**: recipient-first names (`Vredehoek Spar [TCCC]` on lists; detail shows recipient + **Customer:** billing company); deliver-to address/GPS on sheet and mobile API; no duplicate “Deliver to:” in notes. Schema pack `SQLCommands-DriverGps-08.xml` (`ContactsTbl.DeliveryOnBehalf`, `ContactDeliverToAddressTbl`, `OrdersTbl.DeliverToAddressID`). Order/mobile lines with qty 0 are saved and sent as 1.

**Go live:** Upload `bin/`, `App_Data/SQLCommands-DriverGps-08.xml`, `Pages/OrderDetail.aspx` (+ `.cs`, `.designer`), `Pages/ContactDetails.aspx` (+ `.cs`), `Pages/DeliverySheet.aspx` (+ `.cs` if changed), `Managers/DeliveryOnBehalfManager.cs`, related repos/managers/models, the `driver/` folder (rebuilt web app). In live `Web.config` set `Version` to **3.0.3.7** only (merge your existing secrets/connection strings from `web.live.config`). **Recycle the site** (or touch `Web.config`) so start-up runs the schema pack; check `/api/v1/ping` and `App_Data/startup.log` for “Order flag schema ready”. Optional: **System Tools → XML to SQL** → run `SQLCommands-DriverGps-08.xml` once if start-up did not run.

## 3.0.3.5 — in progress

Not released yet. 3.0.3.4 went live on 2026-10-03.

### Features
- **Deliveries Waiting for Order Done is its own page** — **Deliveries → Waiting for Order Done** (also a card on **All delivery tools**; administrators). Same list and **Complete Now** as before, with a Refresh button. Opened from a red flag it highlights that order's row.
- **Depot collections in the driver app (Quaffee Driver 0.5.6)** — most clients who collect at the depot don't sign, but some must. **Lookups → People → Collections** marks who hands collections over (first run ticks our own drivers SQ, MX and WM, and anyone named Sisanda). Their app gets a third button next to **Mine** and **Everyone**: a hand (no words; "Collections at the depot" when held), with the day's orders delivered by a *Collect (shop)* person (the date list shows how many). Mine and Everyone have icons too (one person, several people) and show only the icons on a phone. Collections have no route, expected times or Change order. Opening one shows "Collection at the depot"; **Collected** preselects *Collected by the client*, so the client's name, the terms tick and the signature are ready, and the proof of delivery works as for a delivery. A collection never changes the client's GPS point or the driver's delivery order. People not ticked, and older apps, see no change.
- **Alternative person on depot collections (Quaffee Driver 0.5.6, Tracker 3.0.3.5)** — the sheet sends `altContactName` from the contact's **Alternative first / last name** on Contact Details. The capture screen offers chips for the main contact and the alternative person; the stop screen shows *Hand to: X or Y* when an alternative is set. When someone else collects at the depot and the alternative names are still blank, sync saves them once (`SetAltContactIfBlank`) and logs the change in **Contact change log** (source Driver App). Walk-ins (contact 9) are skipped; the main contact's name is never copied to alternative.
- **Red flag on the Delivery Sheet** — an order the driver delivered from the app that is still not done in Tracker shows a red flag next to the client: *Order Done failed*, *Items to follow: …* or *Left for the office* (orange *Being completed* while the background run is busy). Hover shows when and by whom it was delivered and the reason; clicking opens the Waiting for Order Done page on that order (non-administrators go to the order). Not shown on the printed sheet.

### Changes
- **System → Driver App settings tidied** — laid out like System Preferences (label on the left, setting and a short help line on the right) in three groups: *Completing Deliveries* (Order Done, proof of delivery email, link to Delivery Outcomes), *Signature and Terms* and *Notes and Calls*. The terms box uses the normal font, the email and landline boxes are a sensible width, and **Save settings** is at the bottom with when it was last saved. Page headings in Title Case. No setting changed.
- **Driver App page panels** — the waiting list moved to its own page; a *Deliveries From the App* panel links to it (with how many are waiting) and to Delivery Order. The phone set-up is in its own *Install the App on a Phone or Tablet* panel, with Android and "Any Phone, Including iPhone" side by side.

### Go-live notes
- Upload `bin/`, `Tools/DeliveriesAwaitingDone.aspx` (new), `Tools/DriverApp.aspx`, `Tools/Deliveries.aspx`, `Pages/Lookups.aspx`, `Site.Master` and `Styles/Site.css` (stylesheet version `20261003-05`, so browsers load the new one), `App_Data/SQLCommands-DriverGps-07.xml` (new; runs at start-up: `PeopleTbl.HandsOverCollections`), the `driver/` folder (web app 0.5.6) and `Downloads/QuaffeeDriver.apk` with `Downloads/QuaffeeDriver.json` (0.5.6; phones offer Update). In the live `Web.config` change only `Version` to 3.0.3.5.
- After the first start check **Lookups → People → Collections**: SQ, MX and WM are ticked. Sisanda needs a People row with her Tracker login under Username (Delivery Type *None*) and Collections ticked before her app shows collections.

## 3.0.3.4 — 2026-10-03

### Features
- **Driver deliveries no longer wait for Order Done** — when the driver app sends a delivery, Tracker saves the proof (with the GPS point and delivery order) and replies straight away (about 0.1–0.5 s instead of 5–15 s or more). Order Done, the Woo "Completed" update and the emails (proof of delivery, note to the office) then run in the background on the server, as the driver (logs show the driver's login). The proof's status goes *Pending* → *Completed* (or *Order Done failed*, or *already done*). Work cut off by an app restart is picked up at the next start, delivery upload or visit to **System → Driver App**. No new app or APK needed: the app already shows the server's reply as is.
- **System → Driver App → Deliveries Waiting for Order Done** (administrators) — every delivery from the app whose order is still not done in Tracker: still being completed, left for the office ("run Done" off), failed (with the reason), or with items to follow (link to the order). **Complete Now** runs Order Done for it again and shows the result; the proof of delivery is not emailed twice. Older deliveries saved before "run Done" was on show up here too, so the office can finish them in one click. Each retry is logged (Delivery log) with who asked.
- A Woo order that could not be marked Completed does not stop Order Done; the reason is kept in the proof's status message and the Woo log.

### Go-live notes
- Upload `bin/` and `Tools/DriverApp.aspx`. No schema change and no `Web.config` change other than `Version`.
- After the first start open **System → Driver App** and check **Deliveries Waiting for Order Done**: older driver deliveries whose order was never done are listed; use **Complete Now** for those that really were delivered, or finish them from the order as before.

## 3.0.3.3 — 2026-10-03

### Features
- **Route order by road driving times** — each driver's suggested order (Delivery Sheet, driver app, Delivery order) is now worked out on real road driving times from HeiGIT (openrouteservice matrix, the same HeiGIT key as the address lookups) instead of straight lines, so Table Mountain, the M3 / N2 and one-way streets count. Up to 13 stops the quickest order is found exactly; above that the nearest-stop route is improved by reversing stretches and moving one to three stops until nothing gets quicker. The driver's own order and the order they usually deliver in still come first, as before. On dev: Sibusiso's 30 Sep stops 99 → 95 minutes of driving, 1 Oct 122 → 118.
  - Each pair of points is fetched once (one call for the whole day's set of a driver, at most 59 points) and kept 180 days in `RoadLegTbl`, so regular clients cost nothing after the first time. At most 450 calls a day (HeiGIT's free plan allows 500).
  - **System Preferences → GPS & Drivers → Route Order → Road driving times** (on by default) shows today's calls and how many legs are kept. Without the HeiGIT key, when it is off, or when HeiGIT can't be reached, the route uses straight lines as before; after an error no call is made for 15 minutes (2 after the per-minute limit, until tomorrow after the daily limit). Each call and each pause is logged (Delivery / System log).
  - Expected arrival times are not changed (still straight line × 1.3 at the average speed, as in the driver app).
- **Driver deliveries run Order Done** — **System → Driver App → "Complete the order in Tracker (run Done) when the driver sends a delivery"** was off, so a delivery from the app only saved the proof: no cup count, usage, predictions, recurring order update or order done. The update turns it on once (later changes on that page are kept). Deliveries with items still to follow are still left for the office.
- **Order Done marks the Woo order Completed** — when Tracker finishes an order that came from Woo (Order Done page, Delivery Sheet Done or the driver app), the Woo order is set to Completed, so Woo sends the customer its "order complete" email. Courier and dispatch orders (waybill entered, "order dispatch" message, or delivered by a dispatch person such as Courier / Pargo) stay open with the waybill note, as before. Orders already completed, cancelled or refunded in Woo are left alone. Setting: **Tools → WooCommerce Mapping → General → Mark the Woo order Completed on Order Done** (on by default). The result shows in the Order Done message and the Woo log.

### Go-live notes
- Upload `bin/`, `Tools/SystemPreferences.aspx`, `Tools/WooCommerceMapping.aspx`, `App_Data/SQLCommands-DriverGps-06.xml` (new; runs at start-up: `GpsSettingsTbl.UseRoadTimes`, `RoadLegTbl`) and `App_Data/SQLCommands-OrderDone-01.xml` (new; runs at start-up: Woo setting column, turns on driver "run Done"). In the live `Web.config` change only `Version` to 3.0.3.3.
- After the first start, check **System → Driver App** shows "Complete the order in Tracker (run Done)…" ticked, and **WooCommerce Mapping → General** shows "Mark the Woo order Completed on Order Done" ticked.
- Live already has the HeiGIT key; check **System Preferences → GPS & Drivers → Route Order** shows "Calls today" after the first Delivery Sheet of the day.

## 3.0.3.2 — 2026-10-02

### Features
- **Depot: Set on map** — **System Preferences → GPS & Drivers → Set on map** opens a map popup (`Tools/DepotLocation.aspx`, administrators) with the depot pin: drag it or click the map, type or paste co-ordinates (or a Google Maps link), or search an address, then *Save depot point*. Road / Satellite with Azure Maps. Typing co-ordinates in *Depot address* and pressing *Save* also sets the point. Editing the address text alone no longer clears the point (it changes only with Set on map, typed co-ordinates or Look up depot). Changes go to the System log.
- **Driver app updates itself (Android)** — `npm run apk` now writes `Downloads/QuaffeeDriver.json` (version) next to the APK, and the app's lookups carry it (`settings.app`). When Tracker has a newer version, the app shows **Update** on the delivery list and under **More**: it asks for a download link (`GET /api/v1/app/download`, valid 30 minutes, signed with the site's machine key) and opens it in the phone's browser (`GET /api/v1/app/apk?t=…`, no Tracker sign-in needed in the browser), then the driver taps Install. **Tools → Driver App** shows the version. Works from 0.5.1 on; older apps are updated by downloading once from the Driver App page.
- **Delivery Sheet: drag to order a driver's stops** — open stops for our own drivers (not couriers or collections), today or later, have a ⠇ handle. Drag stops within a driver's group, then **Save order** (or **Cancel**) in the yellow bar. The order goes to the same route plan the driver app uses (`DeliveryRouteTbl`, `SetBy` = "user (office)"); stops already delivered keep their place. The driver's own order takes precedence: if the driver set their order in the app, saving asks first. The hint and a line per driver (who set the order and when, with **use the suggested order** to drop the plan) sit at the bottom of the sheet, with a link to **Delivery order**. The app shows the driver *"The office (user) set your order at …. You can still change it."* until they change it. Logged in the delivery log.
- **Tools → Delivery order is a live board** — per driver (own drivers first, then couriers / collections), the day's stops in route order with a status that changes as deliveries happen, as in the driver app: *Delivered HH:mm · how · received by*, *Not delivered HH:mm · reason*, *Collected by the client HH:mm*, *Done in Tracker*, **Next · about HH:mm** (highlighted) and *about HH:mm* for the rest. A summary line per driver (On route / All done / Not left the depot yet, "X of N done", last stop about HH:mm, when the phone was last seen, who set the order) and a progress bar. Opens on today and refreshes every minute; ◀ ▶, **Today**, a date and a driver filter for other days (past days show stops not captured in the app). The order the drivers really delivered in (visits) is still listed below.
- **Delivered and expected times** — the driver app shows *delivered HH:mm*, a Next marker and "about HH:mm" for the rest on its list, and Delivery order shows the same. The Delivery Sheet no longer shows route numbers or times (it stays a clean sheet), so the User Information option *Show route order and arrival times on the Delivery Sheet* is gone. Expected times start only once the driver is more than 300 m from the depot or has made a delivery, and chain from the latest of the last delivery and the last position: straight line × 1.3 at the *Average speed*, plus the *Minutes per stop* (System Preferences → GPS & Drivers). Stops with no GPS point use the average leg and show "~" / "roughly".
- **"Does the GPS point need updating?" on delivery** — when signing a delivery the driver app says how the phone's position compares with the client's point: matches, will set / replace / move it (looked-up or driver points), the hand-placed pin is kept (and flagged when far off), the phone is too rough, or the phone is far from the client. **Contact Details → Proof of Delivery** has a *GPS point* column with the same check (orange when it needs looking at). The mobile sheet now carries each stop's point (`gps`), `noGpsLearning` and `routeNote`; the lookups carry `settings.route` (speed, minutes per stop, depot, 300 m).

- **"Collected by the client" / "Dropped off by the supplier"** — new delivery outcomes for orders booked to a driver that the client collects (or a supplier drops off). **Lookups → Delivery Outcomes** has a new **Not at client** tick (on for both new options). A proof captured with such an option keeps the phone's position (where it was signed) but it never moves or sets the client's GPS point, never counts towards the driver's learned delivery order, and is not used as "where the driver was" for expected times. The driver app says so when the option is chosen, and its "far from the client" warning suggests these options. **Contact Details → Proof of Delivery** shows "not at the client … position not used", and **Driver tracking** shows the option (e.g. "Collected by the client") instead of "done". The server decides from the option text, so phones on older app versions are covered too. Schema pack `SQLCommands-DriverGps-04.xml` (runs at start-up): `MobileDeliveryOptionsTbl.NotAtClient`, `MobileDeliveryProofTbl.NotAtClient` and the two options.

- **Administration → Manage Users** — new **Type** column: *Staff* with the roles, or *Contact Portal* with a link to the contact. New **Last login** column: the latest of signing in to Tracker, to the Contact Portal and using the driver app ("· portal" / "· driver app"; "never (created …)"), in orange when older than 2 years. **Show** (All logins / Staff / Contact Portal / Not used for 2 years), a search on user name, email or company, sortable headers and 25 rows per page. A bar shows how many logins have not been used for 2 years, with **Show them** and **Delete N unused logins** (asks first; administrators and your own login are never included — delete those one by one from Manage). Deleting a user (here or **Delete User** on User Information) now also removes their preferences and Contact Portal link and revokes their driver app sign-ins; you can no longer delete the login you are signed in with. On User Information the option is now called **May see driver tracking** (lets a non-administrator open Deliveries → Driver tracking; administrators always can).

- **Terms on the driver app signature** — as on the old printed delivery sheet, the person signing now accepts our terms: above the signature the app shows the statement (*"I acknowledge receipt of the items listed … subject to Quaffee's standard terms and conditions available at quaffee.co.za"*) with a tick box and **Read the terms** (opens the terms page). A delivery with a signature can't be sent until the box is ticked and the signer's name is filled in under *Received by* (so the POD never says "no name given" next to a signature). The proof stores whether it was ticked and the exact wording shown (`TermsAccepted`, `TermsText`). **Tools → Driver App** has the wording and the terms link (empty = the defaults); the link must be a full web address.
- **Proof of delivery PDF** — the client is now emailed a **proof of delivery (PDF)** instead of a short note with the signature: order and PO number, delivered to (name, address), when and how, received by, driver, what was handed over (qty and delivered), anything still to follow, the terms with the tick (and who ticked it) and the link, and the signature. The **Email the client** setting on **Tools → Driver App** is now *Email the client the proof of delivery*. What was handed over is stored with the proof (`HandedOver`) so the PDF shows what the driver confirmed then, even if the order changes later.
- **Send the POD from Tracker** — **Contact Details → Proof of Delivery** has a **POD** column: **PDF** opens the proof of delivery, **Email** sends it to the client (or to the address typed above the list), with the orders address copied, and then shows *emailed d MMM HH:mm to …*. A *Terms* column shows *accepted* / *not ticked*. Walk-in clients (ZZName) get a *Walk-in* column and the email goes to the `[#email#]` in the order notes. The PDF is also at `Handlers/ProofOfDelivery.ashx?id=…` (staff see any proof; Contact Portal logins only their own). Schema pack `SQLCommands-DriverGps-05.xml` (runs at start-up): the proof's terms, handed-over and POD-sent columns and the Driver App terms settings.
- **Proof of Delivery on the Contact Portal** — clients can now open and download their own proof of delivery PDF in My Quaffee. **My Orders** has a *Proof of Delivery* column with **View** (opens the PDF in a new tab) and **Download** for delivered orders (the latest proof per order). **Order Details** has a *Proof of Delivery* section listing every delivered proof for the order (when, received by, View / Download). Not-delivered reports are not shown. A portal login asking for a proof that isn't its own gets "Proof of delivery not found." (tested with another contact's proof and a made-up number). Admins see the same in **View as** on the portal.

### Fixes
- **"Cannot have multiple items selected in a DropDownList" when adding the first item to a new order** — when the delivery person was changed from the contact's preferred one before adding the first item, the order was saved with the preferred person anyway and the page then crashed redrawing the list (the order and line were saved). The chosen delivery person is now used (the preference only fills in when the list is on n/a), and selecting a delivery person or contact clears the old selection first.
- **Walk-in (ZZName) stops in the driver app** — the stop showed "ZZName________"; it now shows the walk-in's name (the text before the `:` in the order notes) as the client and the address / goods after the `:` as the stop's notes, without the `[#…#]` tags. The office Delivery Sheet, driver notes to the office and the POD use the same rules (`SundryNotes`).
- **Walk-in email address** — the address was taken from the first `[#…#]` tag, so a payment tag such as `[#41405: Yoco]` before `[#name@mail#]` gave no or a wrong address. Only a tag holding an email address counts now.
- **Monthly recurring orders delivered early came round again** — a "day of month" line (e.g. the 1st) took the next date as that day in the month after the last delivery, so coffee delivered on 25 Sep for 1 Oct was due again on 1 Oct and a second order went out. A delivery now counts for the target day nearest to it (early ones for the coming month, late ones for the month just past, a tie for the past one) and the next date is the one after that: 25 Sep → next 1 Nov; 7 Sep → next 1 Oct as before. Same rule in the checkup, Order Done and the recurring order screens (`DateCalculator.NextMonthlyCycleAfter`).

### Housekeeping
- **Quaffee Driver 0.5.4** (APK versionCode 9): the Update button, times, Next marker, office order note, the GPS check on delivery, the "not at the client" note, the terms tick box and the signer's name required with a signature. The `/driver` web copy is rebuilt.
- PDFs are written by a small built-in writer (`Classes/SimplePdf.cs`, no new library).
- The mobile sheet ETag includes the route note, so a new office order note reaches the app.

### Go-live notes
- Upload `bin/`, `Tools/DepotLocation.aspx` (new), `Tools/SystemPreferences.aspx`, `Tools/DriverApp.aspx`, `Pages/DeliverySheet.aspx`, `Pages/ContactDetails.aspx`, `Pages/Lookups.aspx`, `Tools/DriverTracking.aspx`, `Tools/DeliveryOrder.aspx`, `Tools/Deliveries.aspx`, `Administration/UserInformation.aspx`, `Administration/ManageUsers.aspx`, `Site.Master`, `Print.master`, `Portal/Portal.Master`, `Portal/MyOrders.aspx`, `Portal/MyOrder.aspx`, `Pages/ContactLocation.aspx` (stylesheet version), `Styles/Site.css`, `Handlers/ProofOfDelivery.ashx` (new), `App_Data/SQLCommands-DriverGps-04.xml` and `App_Data/SQLCommands-DriverGps-05.xml` (new), the whole `driver/` folder and `Downloads/` (`QuaffeeDriver.apk` **and** `QuaffeeDriver.json`). In the live `Web.config` change only `Version` to 3.0.3.2. The DriverGps-04 and -05 packs run by themselves at start-up.
- After deploying, press **Calc Next Required** on **Orders → Recurring Orders** so stored next dates use the monthly fix (on dev only Ridwaan's lines moved, 1 Oct → 1 Nov). Delete any extra order it already made (Ridwaan's 2 Oct order).
- Drivers install 0.5.4 once from **Deliveries → Driver App**; later versions are offered by the app's Update button. Until a phone has 0.5.4 its deliveries have no terms tick (the PDF then prints the statement without a tick).
- Check the terms wording and link on **Tools → Driver App** and tick **Email the client the proof of delivery** if clients should get the PDF automatically.

## 3.0.3.1 — 2026-10-01

Includes the GPS delivery work, driver tracking and Quaffee Driver 0.5.0 on top of the order flags release prepared on 2026-09-29 (never deployed separately).

### Features
- **Contact Details → Proof of Delivery tab** — every delivery the driver app recorded for the contact: order, when, outcome, how it was delivered, who received it, signature, items not handed over, driver note, driver and a map link to where it was signed. Shown only when the contact has proofs.
- **Driver app "how it was delivered" list** — the list is configurable on **Lookups → Delivery Outcomes** (formerly *Driver Options*, now linked from **Tools → Driver App**). New option **Collected**, for when the driver collects something (no name asked by default).
- **Lookups → People → Delivery Type** replaces the *Dispatch* tick box: *Does deliveries* (our own driver), *Courier (waybill)* (Order Done asks for the courier company and waybill number, as Dispatch did; Contact Details shows the Courier list), *Collect (shop)* (customer collects from the shop) or *None*. First run: SQ, WM and MX → Does deliveries, Cllct → Collect, dispatch people → Courier. The column header tooltip explains each type.
- **Customer GPS locations** (step 1 of the GPS delivery plan) — contacts whose *Delivery By* person is a *Deliver* person get a GPS point looked up once from their address (HeiGIT openrouteservice; only the address, postcode and "South Africa" are sent). It is looked up again only when the address changes. It is looked up when the contact is saved, on the first order for one of our drivers, or in bulk on **Tools → Customer Locations**. Rough matches (suburb or postcode only) are marked *Needs checking*.
  - The contact's **area** is added to the lookup as the suburb when the address doesn't already name it (text in brackets and words like "surrounds" are dropped; "A / B" uses the first name). If that gives only a rough match, the plain address is tried as well and the better result is kept. The map popup search is prefilled the same way.
  - Automatic lookups only accept matches within 150 km of the depot (when the depot point is set), treat `;` in an address as a new line, and ignore province/country-level matches (the postcode point is used instead). This stops matches like "Claremont" → Clermont (KZN).
  - Addresses are tidied before the lookup: "c/o …", company names ending in (Pty) Ltd, shop / unit / flat / floor numbers and estate / complex / building names (when a street line is present) are left out. Up to three versions are tried (tidied with the area suburb, tidied, as typed) until one matches the address itself. The popup search is tidied the same way.
  - **Contact Details:** the GPS line shows the co-ordinates with a small status badge (filled tick = checked, outlined tick = looked up, "?" = needs checking); the geohash, where the point came from and the match are in the tooltip. The map popup is larger with no scroll bars, has a button panel (Save this pin, Look up again, Close), can be dragged by its title bar, and closes after *Save this pin*. Closing with a moved pin that is not saved asks: *Save and close*, *Close without saving* or *Keep editing*. The status badge sits next to the *GPS* caption.
  - **Tools → Customer Locations:** new **Look up rough ones again** button for the *Needs checking* list (pins placed by hand are never touched; a rough point that still can't be found is removed so the stop falls back to its area).
- **Route order uses GPS, not areas** — on the delivery sheet and in the driver app, each driver's stops for the day are put in driving order from the depot using their geohash points: always the nearest stop not visited yet, then crossings in the route are removed. Areas no longer decide the order. A contact without a point yet is placed at its area's busiest geohash cell; stops with neither (no point and no located contact in the area) go last in the old area order (Lookups → Delivery Days). Delivered stops keep their place so the numbers don't shift during the day.
  - **Learns the driver's own order** — every delivery sent from the driver app (delivered or not) records which stop of the day it was for that driver and contact (several orders at one stop count once; a delivery sent late is slotted in by its time). The suggested order then starts from where each driver usually delivers a contact (the last 10 visits before that day, the route's driver first), blended with the GPS route: one visit counts half, four visits 80%, ten visits 91%. Contacts never visited keep their GPS place, then the area order. A day never learns from itself, so stop numbers don't shift during the day; days with fewer than 3 stops are not learnt from. Proofs already received are counted once when the update first runs. Each visit is logged in the Delivery log ("Delivery order: driver 3 … was stop 2 of 8").
  - **Tools → Delivery order** (linked from **Tools → Driver App**) — the order deliveries were really made per day and driver: stop number, time (and a later visit the same day), contact, area, and where the stop sits in today's suggestion.
  - **Driver app:** stops are numbered 1, 2, 3… in route order in one *Route* list (*Everyone* has a heading per driver); the area is shown under each name. Phones need the new APK (older APKs still get the new order, but with area headings).
  - **Contact Details:** new *GPS* line under Packaging with **Check / change**: a map where the pin can be confirmed, dragged or looked up again. A saved pin is marked *Checked*.
- **System Preferences → GPS & Drivers** — new tab: geocoding key (stored in the database, never shown again), daily and per-minute lookup limits with today's count, map tiles (OpenStreetMap), depot address with *Look up depot*, driver tracking (on/off, interval, weekdays only, work hours, how long positions are kept) and arrival-time settings (average speed, minutes per stop, marker colour thresholds). Tracking and arrival times drive the Driver tracking page.
- **User Information** — two per-user options, both off by default: *Show route order and arrival times on the Delivery Sheet* and *Show driver tracking* (opens Deliveries → Driver tracking to non-administrators).
- **Azure Maps address lookups** — **System Preferences → GPS & Drivers → Lookup service** chooses HeiGIT (OpenStreetMap, free) or **Azure Maps** (much better at South African street addresses; 5,000 free lookups a month, then pay per 1,000). Each service has its own key (stored in the database, never shown again, with *Remove the saved key*) and its own daily count. Azure Maps results are limited to 150 km of the depot like HeiGIT's.
  - Azure Maps points are kept at most **180 days** (Microsoft's terms for results stored outside Azure). From 30 days before that date they are looked up again on the next order, contact save or batch, and a point past its date that could not be refreshed is removed (once a day). The GPS tooltip and popup show where each point came from and how long it is kept.
- **Driver app: position with each proof** — the app now sends where the phone was (and how accurate that was) with every delivered / not-delivered report. It starts listening when the capture screen opens and never holds up the driver if there is no fix or location is refused. Android asks for location permission once. Needs the new APK.
- **Tracker learns customer points from deliveries** — when a *Delivered* proof arrives with a phone fix of ±75 m or better:
  - no point yet, or a looked-up / postcode point → the driver's position becomes the point (*from the driver's phone*, no expiry, so the Azure 180-day rule no longer applies to it);
  - a later visit (6 hours or more apart) within 60 m of the driver point → the point is averaged and marked **Checked**; further away → the point moves to the new position;
  - pins placed by hand are never moved; if two visits in a row are more than 150 m away, the pin is flagged *Needs checking* (a later agreeing visit clears it);
  - the sundry contact is skipped. Each decision is written to the Customers log, and the Delivery log now records the GPS and accuracy of each proof.
- **No GPS for courier / collect contacts** — a contact whose own *Delivery By* person is a *Courier* (e.g. Pargo, Cour) or *Collect* person is never looked up automatically (not on contact save, not when an order for one of our drivers is captured, not in the open-orders batch), and phone positions from deliveries to them are not kept (logged). *Look up again* in the popup still works on request.
- **Azure Maps map** — **System Preferences → GPS & Drivers → Map** chooses OpenStreetMap or **Azure Maps** for the GPS popup. Azure Maps has a *Road / Satellite* switch (satellite with street names). The tiles come through Tracker (`Handlers/MapTile.ashx`, signed-in users only), so the Azure key never reaches the browser; at most 15,000 tiles a day (1,000 transactions), with today's count next to the setting. Without a saved key, or if Azure refuses the tiles, the popup shows OpenStreetMap. Map changes and tile failures (at most once a minute) go to the System log.
- **Look up depot** — the result now shows at the top of the GPS tab and next to the button (it used to appear at the bottom of the page).
- **Contact Details:** the "?" badge (needs checking) now lines up with the *GPS* caption like the tick does.
- **Deliveries & Areas** — new top menu **Deliveries** and page `Tools/Deliveries.aspx` (also a card on the home page) with everything for deliveries in one place: Delivery Sheet, Delivery order, Driver App, Move delivery date, Customer Locations, GPS & driver settings, and the Lookups tabs Areas, Delivery Days, People, Couriers, Delivery Outcomes and Packaging (each opens on its tab), plus Holiday closures. Driver App moved here from the System menu.
- **Driver sets the route order** — in the driver app (*Mine*), **Change order** shows the day's stops with ▲ ▼ buttons; **Save order** sends it to Tracker (`POST /api/v1/delivery/route`). That order then comes before the learned and GPS order, in the app and on the office Delivery Sheet, until the driver taps **Suggested order**. With no signal it is kept on the phone and sent when there is signal. Stored in the new `DeliveryRouteTbl`; each change is in the Delivery log. **Tools → Delivery order** has a *Driver's plan* column next to the order really delivered.
- **Packaging colours in the driver app** — the packaging's background colour from Tracker (Lookups → Packaging) is shown behind the pack name on the list and on the stop, as on the delivery sheet.
- **No WhatsApp for landlines** — **Tools → Driver App → Landline numbers start with** (default `021`; e.g. `021, 011, 087`). The app shows only *Call* for those numbers and offers WhatsApp on the cell instead. Numbers are matched the local way, so +27 21… and 0027 21… count as 021. Changes are in the System log.
- **Address lookups — trailing area name** — an address that already names its suburb ("20 Birchwood Lane, Tokai, 7945") is no longer sent with the area added after it ("…, Constantia"), which made the lookup read the area as the town and match far away. The area is added only when the address has no suburb, or tried later. The popup **Search** now also stays within 150 km of the depot, tries the address without its last place name ("Cape Town") and shows how far the result is from the depot (with a warning above 150 km).
- **Lookups on contact save are logged** — each lookup (found, rough or not found) goes to the Customers log with the point, the match and the text sent.
- **Driver tracking** (step 3 of the GPS plan) — new page **Deliveries → Driver tracking** (`Tools/DriverTracking.aspx`, for administrators and users with *Show driver tracking* on User Information): a map of today's drivers with their latest position (green within 15 minutes, orange within 30, red older, grey none today), status (*On route*, *Finished*, *Offline*, *No stops*), stops done and left and an estimated finish time. Clicking a driver shows the stops left, numbered in route order with straight lines between them and an arrival time each (straight-line distance × 1.3 at the average speed plus the minutes per stop, from the driver's last position or the depot). Refreshes every minute; data from `Handlers/DriverTrackingData.ashx`.
  - **Driver app 0.5.0** sends the phone's position every *ping interval* minutes, when the app is opened and (server side) with each delivery, only while tracking is on (System Preferences → GPS & Drivers), the driver is signed in and linked to a person, and inside the work days and hours. Android keeps sending with the screen off (a "Sharing your position" notification shows; plugin `@capacitor-community/background-geolocation`); the web copy only while it is open. Positions wait on the phone with no signal. **More** shows the driver what is shared and when (POPIA notice).
  - New API `POST /api/v1/location` (`{ points: [{ lat, lng, accuracy, at, source }] }`, at most 200 per call). Positions outside the work days and hours, in the future or more than a day old are refused. Stored in the new `DriverLocationPingTbl`; positions older than *keep positions for* days are deleted once a day.
- **Deliveries page and menu** — the cards use the coloured left border like the home page, headings are in normal mixed case ("Delivery sheet"), and the *Deliveries* menu has a **Settings** sub-menu (Areas, Delivery days, People, Couriers, Delivery outcomes, Packaging, GPS and driver settings, Holiday closures). *Driver tracking* is on the menu and the page.
- **Lookups → Delivery Outcomes** — the *Driver Options* tab is renamed; old `?tab=Driver Options` links still open it. **Collected** now asks for no name by default (new installs; existing rows are not changed).
- **Tools → Delivery order: pick any day** — the day is now a date box with ◀ ▶ (it used to list only days with app deliveries, so it was empty before the first one), plus links to the last days with deliveries.
- **No Show Area on Delivery Sheet** — the setting is gone from System Preferences → General and the sheet shows no area pill (`SysDataTbl.ShowAreaOnDeliverySheet` is created but not used).
- **Waybill format check** — each courier on **Lookups → Couriers** has a *Waybill format*: what its numbers usually look like (`@` a letter, `#` a digit, `?` a letter or digit, `*` anything, `{10}` ten of the one before, `+` one or more; several formats separated by `;`; empty = no check). Defaults: Pargo `PAR*`, Fastway `@?#{10}; #@#{10}` (e.g. NR0011828476, 2R0001467938), Courier Guy `@+` (letters only). When a waybill on **Order Done** or in **Order Detail → Update waybill** doesn't fit the courier, Tracker says what it expected and asks to tick *Yes, this waybill is right* and press the button again (changing the number asks again). Kept numbers are written to the Orders log; format changes to the System log. An invalid format is refused with a short explanation.
- **Order flags instead of changing the contact's account type** — a recurring (subscription) order no longer switches the contact's account invoice type to Delivery note / Dispatch note. The flag (Standard, Delivery note, Dispatch note, Gift, Cash receipt / already paid, Sample …) is now stored on the recurring order and on each order.
  - **Recurring Order Details:** new *Order Flag* list (new recurring orders start with the contact's account type). Orders the recurring order creates carry its flag.
  - **Order Detail:** new *Order Flag* list under P/Order. *Contact default (…)* uses the contact's account type; any other choice is saved on that order only. Changes show in the header change summary.
  - The popup that offered to change the contact's account type when a recurring order was added or disabled is gone. Disabling a recurring order now only asks whether to turn prediction back on.
- **Delivery sheet flag icons** — the order's flag shows as a small round icon beside the contact name (📝 Delivery note, 📦 Dispatch note, 🎁 Gift, 💵 Cash receipt, 🧪 Sample), replacing the `dN` / `d#` name prefixes. Hovering shows the full name (the icons are set in Lookups → Invoice Types). Print view shows the name only.
- **Lookups → Areas → Code** — a short code per area (up to 5 characters, shown as typed, e.g. Durban → `Dbn`); blank shows the automatic code in grey: names of two or more words use the first letter of each word, up to three (East London → `el`); one-word names keep their first letter, then the next consonants (Constantia → `cns`).
- **Lookups → Invoice Types** — new *Delivery Sheet Pill* column: label, colour (`#rrggbb` or a colour name) and icon (an emoji or a short code; Windows + . opens the emoji picker). With no icon the label is shown as a coloured pill; an empty label shows nothing.
- **Lookups → Delivery Days** — new tab where the area delivery order is set. The delivery sheet lists each driver's deliveries area by area in this order. Pick a day (Mon–Sun, with the number of areas) to see the areas delivered that day (prep day + delivery delay), one per line, in delivery order; *All areas* shows every area with its delivery days.
  - Drag areas (or use ▲ ▼) and click *Save Delivery Order* (*Undo Changes* discards them). Each area has **one** delivery order: moving an area on one day moves it on all of its days, and every area is renumbered 10, 20, 30…
  - Under each day's areas, the areas **not normally delivered** that day are listed in grey (with a ? marker), in delivery order. If one of them has a delivery that day it goes on the sheet after the day's own areas, in that order. Grey areas can be reordered among themselves.
  - Tags: *on website* (the Delivery Promise Rules promise this day for the area; admins can click it to open those rules), *twice* (two of the area's prep days deliver that day).
  - **Website promises not met:** a grey area that the Delivery Promise Rules promise for that day is shown in red with *website promises Mon* (the ordering window, e.g. "orders Thu 08:00 – Fri 13:00", is its tooltip; admins can click it to open the rules). Click the area to add a prep day instead. Days with such areas show ⚠. Areas with no prep days at all are listed at the top.
  - Clicking an area opens it on the Areas tab with its prep days.
- **Lookups → Areas** — new read-only *Dlvry Order* column (the area's delivery order). In the prep days list the order is shown but no longer typed in; a new prep day takes the area's order (or goes last for an area's first prep day).
- **Delivery Promise Rules** — `?q=` pre-fills the search (used by the Delivery Days links).

### Fixes
- **One delivery order per area** — an area's prep days could carry different delivery orders, and different areas could share a number, so the sheet mixed those areas' deliveries (falling back to company name). `SQLCommands-AreaDeliveryOrder-01.xml` fixes existing data once (ranked by each area's lowest order, then name; renumbered 10, 20, 30…) and Delivery Days keeps it consistent.
- **Deliveries on an area's unusual day** — the delivery sheet and the driver app list, per driver, the areas normally delivered that weekday first, then deliveries for other areas, both in area delivery order. Contacts with no area or whose area has no prep days come last (they used to be first on the sheet).

### Housekeeping
- Old migration SQL scripts and tooling removed from the project (archived outside the repository). Schema changes are documented in the `App_Data/SQLCommands-*.xml` packs (Hard Rule #0d).
- New schema pack `SQLCommands-DriverGps-01.xml` (PeopleTbl.DeliveryType, CustomerLocationTbl, GeoApiUsageTbl, GpsSettingsTbl, *Collected* option), run at start-up.
- New schema pack `SQLCommands-DriverGps-02.xml` (GpsSettingsTbl.AzureMapsKey, MapProvider; CustomerLocationTbl.ExpiresDate, DriverFixes, LastDriverFixAt; MobileDeliveryProofTbl.AccuracyM), run at start-up. Proofs still save if the pack has not run yet (accuracy is then left out). It also creates `DeliveryVisitTbl`, `DeliveryRouteTbl` and `MobileApiSettingsTbl.LandlinePrefixes` (the last also in `SQLCommands-MobileApi-01.xml`).
- New schema pack `SQLCommands-DriverGps-03.xml` (`DriverLocationPingTbl`), run at start-up.
- `SQLCommands-CourierServices-01.xml` adds `CourierServicesTbl.WaybillFormats` and fills the defaults where it is empty (also done automatically the first time couriers are used).
- **Quaffee Driver 0.5.0** (APK versionCode 5; 0.4.0–0.4.2 were test builds of this release): position with each proof, route order with ▲ ▼, packaging colours, no WhatsApp for landlines, driver tracking. Android project: `android.useLegacyBridge` (positions keep coming with the screen off) and foreground-service location / notification permissions. The `/driver` web copy is rebuilt.

### Go-live notes
- `SQLCommands-OrderFlags-01.xml` runs automatically at startup: it adds the pill columns (label, colour, icon) and the flag columns, and sets the flag on recurring orders and open orders from the contact's current account type (the old rule).
- `SQLCommands-AreaDeliveryOrder-01.xml` also runs at startup: it adds `SysDataTbl.ShowAreaOnDeliverySheet` (unused) and `AreasTbl.ShortCode` (area code), and gives every area one delivery order (only while areas have differing or shared numbers). Check the order on Lookups → Delivery Days → *All areas* after go-live.
- Then run **XMLtoSQL → `SQLCommands-OrderFlags-02-ResetContacts.xml`** once. It lists, then resets to Standard, the contacts whose account type is Delivery note / Dispatch note and who have an enabled recurring order, and adds a dated line to their notes. Without it their extra (non-recurring) orders keep defaulting to the note type.
- All three packs are also in `App_Data/GoLive/`.
- GPS and driver packs (`SQLCommands-DriverGps-01/02/03.xml`, `SQLCommands-CourierServices-01.xml`, `SQLCommands-MobileApi-01.xml`) also run at startup. The live set-up (Azure Maps key, depot point, customer locations, Collected "needs name", driver tracking, new APK, POPIA notice to drivers) is in `App_Data/GoLive/README-GOLIVE.txt` → *GPS & DRIVERS*.

## 3.0.3.0 — 2026-09-28 (live 2026-09-29)

### Deployment
- **Live address:** `https://tracker.quaffee.co.za` (primary; `https://quaffeetracker.co.za` serves the same site). `ApplicationBaseUrl` and the driver app's default server use it.
- **Config files and secrets:** real `Web.config`, `web.live.config` and `Web.Release.config` are no longer in git; sanitized `*.example` copies (every secret `mypassword`) are committed instead. See `Documentation/DEPLOYMENT_AND_CONFIG.md`. Secrets in older public commits must be rotated.
- **CORS** trimmed to the app's own origins (`https://localhost`, `capacitor://localhost`).
- New docs: `Documentation/MOBILE_API_AND_DRIVER_APP.md`, `Documentation/DEPLOYMENT_AND_CONFIG.md`; Hard Rule #0f (no secrets in git).

### Features
- **Mobile REST API for a delivery driver app** — JSON API at `/api/v1` (ASP.NET Web API 2, inside the Tracker site) for an Android / iPhone app. Drivers sign in with their Tracker login, which must be linked to a person in Lookups → People (Security Username). Administrators can sign in without being linked.
  - **Sign-in:** `POST auth/login` returns a long-lived device token (90 days, `MobileApi.TokenDays`), sent as `Authorization: Bearer <token>`. Only a hash of the token is stored. Signing in again on the same device replaces its old token; `POST auth/logout` revokes it, and administrators can list and revoke devices (`GET devices`, `POST devices/{id}/revoke`). `GET auth/me` returns the user and person.
  - **Delivery sheet offline:** `GET delivery/dates` and `GET delivery/sheet?date=&person=me|all|id` (the driver's own deliveries by default; they can open another driver's or everyone's to help out, and the request log notes it) return each stop with the contact person's name (for ZZName orders, the name from the order notes), phone, cell, address, area, notes, PO, items and any proof already captured, in delivery order.
  - **Proof of delivery, captured offline:** `POST delivery/sync` takes a batch of deliveries (received-by name, signature image, note, time, location, or Not Delivered). Each carries a phone-generated `clientRef`, so retrying a sync never records it twice. By default the proof is stored and the office completes the order; System → Driver App can run Order Done straight away instead. `GET delivery/proofs` and `GET delivery/proofs/{id}/signature` show what was captured.
  - **Repairs:** `GET repairs` (open only, by contact, or changed since a time), `GET repairs/{id}`, `POST repairs` (create; `clientRef` makes offline creates safe to retry) and `PUT repairs/{id}` (send only the fields that change). Saves follow Repair Detail: the related order is kept in step and the contact is emailed on a status change.
  - **Lookups and contacts:** `GET lookups` (repair statuses, faults, machine types, conditions, people, driver options) and `GET contacts?q=` / `GET contacts/{id}`.
  - **Driver options:** the choices the app offers when capturing a delivery ("Left at reception", "Handed to an assistant", "No signature obtained"; "Nobody there", "Rejected / refused" …) are edited in Lookups → Driver Options. "Needs name" makes the driver enter who received it or get a signature. The chosen option is stored with the proof (`Reason`).
  - **Items not handed over:** the driver ticks off what was handed over; anything short or to follow is stored with the proof (`MissingItems`), and such a delivery is never auto-completed, so the office can sort out the rest.
  - **Repairs on the sheet:** each stop lists its item lines with order line ids, marks repair (Service) lines, which are not handed over, and includes the repairs linked to the order (job card, machine, serial, fault, status).
  - **Data efficient:** replies are gzip-compressed (the sheet is about 7 KB, 2 KB on the wire), nulls are left out, and the sheet, dates, repairs and lookups carry an ETag, so the app gets a 304 with no body when nothing has changed. Phones may also gzip what they send.
  - **Security:** HTTPS is required except on the server itself (`MobileApi.RequireHttps`), and cross-origin calls are only accepted from the app origins in `MobileApi.CorsOrigins`. Tables are created automatically on first use (`SQLCommands-MobileApi-01.xml`).
  - **Request log:** every call is recorded (time, user, call, result, time taken, bytes each way, IP address, and a short note such as "Sign-in failed for 'x'" or "3 deliveries: 3 saved"). Only these facts are kept, never what was sent, so passwords, tokens and signatures are not logged. Kept for 30 days (`MobileApi.LogDays`; 0 turns it off). Administrators can read it with `GET log`.
- **Mobile API tester** — `Tools/ApiTester.aspx` (System Tools, administrators only).
  - A bar at the top always shows who the calls are being sent as, with a Sign out button.
  - Tabs: Sign in (like the phone, or with your web sign-in), Delivery sheet, Deliver an order (with a signature pad), Repairs, Contacts & lookups, Devices (list and revoke), Request log (filter by user or problems only, optional auto-refresh), and Settings & security (current settings, how the API is protected, and a Check API tables button).
  - Each reply shows the result, time taken, size downloaded (and compressed size) and the version (ETag), with an "only if changed" option to test 304s.
- **Lookups → Driver Options** — new tab to add, edit, hide or delete the delivery choices shown in the driver app.
- **Driver app on the website** — the Quaffee Driver app is also served from `/driver/` (built by TrackerDriver `npm run build:site`). Drivers open it on their phone and choose "Install app" / "Add to Home Screen"; it keeps working with no signal. `/driver` is anonymous in Web.config (the app signs in through the API) and uses `index.html` as its start page.
- **System → Driver App** (`Tools/DriverApp.aspx`, also a System Tools card and a Home page card) — download page for the Android app (`Downloads/QuaffeeDriver.apk`, built by TrackerDriver `npm run apk`) with install steps, plus the web app link. Web.config maps `.apk` to `application/vnd.android.package-archive`.
  - **Settings (administrators):** run Order Done when a driver sends a delivery; email the client a delivery confirmation; let drivers email their note to the office, and the office address for those notes (empty = `SysCCEmailAddress`). Stored in `MobileApiSettingsTbl`; until saved, "run Done" follows the old `MobileApi.AutoCompleteDeliveries` appSetting.
  - **Delivery confirmation email:** who received it, when, how it was delivered, what was delivered and what is still to follow, with the signature attached; copied to the orders address. ZZName orders use the address in the order notes. When Order Done also runs, its "delivered" email is skipped so the client gets one email.
  - **Driver notes to the office:** the driver can tick "Email this note to the office" (e.g. the client asked for a change); it is emailed with the client, order, PO and delivery details.
- **Driver app quantities** are rounded with Tracker's `NumDecimalPoints` (3) instead of 2.
- **Short deliveries:** the driver can enter the quantity actually handed over per item (`lines` on sync); the shortfall is stored as "1 × Kenya AA (1kg) (1 of 2 delivered)" and the delivery is left for the office.
- **Driver app list:** the Unconfirmed tag and the order number are no longer shown; the PO is shown instead when there is one.
- **Mobile API hardening:**
  - Too many failed sign-ins from one IP address (any usernames) pause sign-ins from there for 15 minutes with a 429 (`MobileApi.LoginFailuresPerIp`, default 10), on top of the normal lockout after 5 wrong passwords.
  - A phone not used for 30 days must sign in again (`MobileApi.TokenIdleDays`).
  - A token stops working within 5 minutes when its login is deactivated, locked, deleted or unlinked from its delivery person; the app is told why.
  - Each phone may make 120 calls a minute (`MobileApi.RequestsPerMinute`); more get a 429 with Retry-After.
  - Signatures and the proof list are administrators only, and signatures are never cached.
  - Every API reply is marked no-store (unless it carries an ETag), nosniff, no framing and no referrer; HTTPS replies send Strict-Transport-Security.
  - `X-Forwarded-Proto` is only trusted when `MobileApi.TrustForwardedProto` is true.
  - `/driver/` sends a Content-Security-Policy (only its own scripts, only calls to this site).
  - The ASP.NET version header is no longer sent.
  - The API Tester's Settings & security tab shows the new settings.
- **Driver app data status:** the top bar shows where the lists come from: Live (from Tracker), Updating (downloading), Offline or Phone copy (saved on the phone), or Wi-Fi only. The delivery and repair lists say "From Tracker …" or "Phone copy from … (why)".
- **Driver app mobile data options** (More): "Send deliveries and repairs using mobile data" and "Update lists using mobile data". When off, captured deliveries wait for Wi-Fi ("2 for Wi-Fi"; "Send now using mobile data" still works), and saved lists update only on Wi-Fi or when ⟳ is tapped. "Save everything on this phone" sends anything waiting and saves the day's deliveries (the driver's and everyone's), open repairs and lookups before leaving.

### Fixes
- Order Done can now run outside a web page session (needed for auto-completing deliveries from the API).

## 3.0.2.0 — 2026-09-25

### Features
- **Contact Portal** — contact-facing portal (shown to contacts as "My Quaffee") (`/Portal/`) for contact details, orders, recurring orders and repairs; admin invite from Contact Details; admin page `Tools/ContactPortalAdmin.aspx`. Schema pack `SQLCommands-ContactPortal-01.xml`. Portal header carries the Quaffee logo; portal home uses clickable dashboard cards (2 per row, incl. Change Password and Sign Out).
- **Contact Portal pages** — Title Case headings/menus (My Details, My Orders, My Repairs, My Recurring Orders); 4-column field layouts; full-width tables with green View buttons; status shown on orders, repairs and recurring orders; orders list shows every item on one line (cut off with "…" to fit, full list in the tooltip) and no order number; order detail shows Delivery / Dispatch Date, PO and item/packaging names (no IDs), plus Courier Details (courier, waybill and a Track Parcel link) once dispatched; repairs show machine, fault and status names; recurring shows last and next dates; Request A Change in its own panel on each page, with the Back button beside Submit Change Request and a subtitle pointing contacts to it. Fax and Extension removed from editable contact fields.
- **Portal reminder toggle** — My Details → Email Preferences has an on/off switch for checkup reminder emails (contact stays enabled; turning off notifies orders@; both directions are recorded in the Change Log). The switch is locked, with an explanation, while the contact has an active recurring order, because reminder and recurring calculations can conflict. Closing an account is via change request.
- **Portal next coffee and paging** — Home and My Orders show when the contact next needs coffee: the next recurring delivery date, or otherwise the next predicted coffee date (NextCoffeeBy, shown whether or not reminders are on). My Orders, My Repairs and My Recurring Orders show 10 rows per page.
- **Portal notifications to orders@** — orders@ is emailed when an invited contact activates the portal (sets their own password), as well as for change requests. Both emails link to the contact, and change-request emails also link to Contact Portal Admin. Every send is recorded in `system.log` (success, failure reason, or test-mode redirect).
- **Contact Details portal status** — the long portal description is now a short badge (*Not Linked* / *Invited* / *Active*) beside Reminders, with details in the tooltip.
- **Email portal blurb** — the raw URL after "request access here" / "Sign in here" is removed (the link remains), and the portal is named "Quaffee Customer Portal".
- **Portal Repeat My Last Order** — contacts can repeat their last order from the portal (`Portal/RepeatOrder.aspx`, via a green button in the next-coffee box on Home and My Orders).
  - The delivery / dispatch date comes from the contact's area schedule, the same as a new order in Order Detail.
  - There is a PO box (required when the account needs a PO) and an optional "Anything To Change?" text box.
  - The order is created unconfirmed, with the requested changes in the order notes. It is recorded in the Change Log and emailed to orders@ with links to the order and the contact.
  - The contact gets an acknowledgement email, not the "good news" confirmation. It says we will endeavour to supply the order as placed, but it may need to change depending on stock and availability. Staff send the normal confirmation from Order Detail once the order has been checked.
  - Not offered while the contact has an order that is not completed. The next-coffee box then shows "You have an order in progress" with a View My Order button, and the page itself redirects to that order.
- **Contact Details layout** — Alt Email sits under Cell. Delivery By, Agent and Courier are in that order, and Courier only appears when the delivery person is a dispatch person (Courier / Pargo). The Courier list sizes to its content.
- **Portal please-wait** — a Please wait overlay covers the portal while Submit Change Request, Save or the reminder switch is processing.
- **Portal link in repair status emails** — repair status emails now include the join / already-joined portal blurb.
- **Contact change log** — audit of contact edits (`SQLCommands-ContactChangeLog-01.xml`).
- **Single sign-in** — `Account/Login` is the one sign-in page for everyone: staff use their username, contacts their email, and the account's role decides where they land (Contact role to the portal, staff to Tracker). The only difference is registration: staff use Register (an administrator activates the account), contacts use `Portal/Login.aspx?request=1` to get a temporary password. Old links to `Portal/Login.aspx` forward to the sign-in page, and portal sign-out returns there.
- **Set your password straight from the email** — the temporary-password email now links to `Portal/ChangePassword.aspx?u=<email>`. It opens signed out with the email filled in; the contact enters the temporary password and a new one, and is signed in (orders@ still gets the activation email). The page states the password rules (6 characters, 1 symbol) up front instead of failing with an error.
- **Contact Portal admin** — the editable fields and the change requests are now separate panels, and fields show plain-English names (e.g. *First name*, *Alternate email address*). Change requests:
  - are paged (10 per page), with a filter for Open, Done, Rejected or All;
  - are never deleted: Done / Reject sets the status and keeps who resolved it and when;
  - take an optional note to the contact, and the contact is emailed the outcome (with the note and their original request);
  - are recorded in the contact's Change Log when resolved.
- **Disabled contacts in the portal** — a signed-in contact whose record is disabled sees an *Account Disabled* notice on every portal page. The next-coffee box offers Repeat My Last Order instead of a stale prediction, and staff emails for such orders flag that the contact is disabled.
- **Contacts list remembers the last search** — the Filter By field, the search text and the Enabled / Disabled / Both setting are kept in a browser cookie (90 days) and restored when the Contacts page is opened again. Reset clears the search but keeps the Enabled setting.
- **Portal access page** — the email box is wider, so full email addresses fit.
- **Portal order tracking for older waybills** — when a waybill has no courier saved (older ones only say "Courier"), the portal works out the courier from the carrier name, or else the contact's preferred / default courier (the same rule used when the waybill is captured), so Track Parcel appears.
- **Portal online shop order** — orders imported from WooCommerce show the shop order number on the portal order page. When the shop order belongs to a shop account (not a guest checkout), it links to that order in the contact's Quaffee shop account (*View In Online Shop*).
- **Contact Details** — Contact Portal status moved to the second column pair beside Reminders; "Last sent" takes one column.
- **Admin preview of the Contact Portal** — administrators get a *View in portal* button on Contact Details that opens the portal in a new tab as that contact (`Portal/ViewAs.aspx`). Every page shows exactly what the contact sees, with a blue *Admin Preview* banner and an *Exit Preview* option (returns to the contact). The preview is read-only: saving details, change requests, repeat orders, the reminder switch and Change Password are blocked, so nothing is saved or emailed in the contact's name. Each preview start is recorded in the Login log. `Portal/Web.config` now also allows the Administrators role (non-preview admins are sent back to Tracker).
- **"Contact" everywhere internally** — System Tools, the Contact Portal admin page, Contact Details, Change Log entries and the emails to orders@ now say *Contact Portal* instead of *Customer Portal*. Internally (staff screens, logs, Change Log, staff emails, code comments and staff/log messages in Messages.resx) it is always *Contact*; only text contacts themselves see uses the portal's public name.
- **Portal renamed "My Quaffee" for contacts** — the portal header, footer, access page, Home cards, Change Password, the invite / temporary-password / multi-account emails, the email-footer blurb, the order acknowledgement and the change-request outcome email now say *My Quaffee*. The Contact Portal admin page also has a *View in portal* link on each change request (admin preview).
- **Contact Portal layout** — like the main system, the page body is a white backdrop panel (98% of the window, was capped at 1100px) with the panels and grids in a 94% column inside it. My Orders shows each order's items on one line, cut off with "…" to fit (full list in the tooltip). *View in portal* on Contact Details is a standard-size brown button. System Tools' Contact Portal card uses the new `ContactPortalIcon.jpg`.
- **Choose contact on self-serve access** — when a requested email is on more than one enabled contact, the contact is emailed a list of those contacts with signed links (valid 24 hours). Following a link sends a temporary password for that contact and moves the portal login to it.
- **Contacts email search** — the Email filter now matches main or alt email.

### Fixes
- **Portal invite "role 'Contact' was not found"** — role creation now uses the migrated-schema `RoleId` fallback (shared `MembershipRoleManager`, also used by Manage Roles).
- **Contact Portal changes go to the contact Change Log** — reminder on/off, portal access granted (and login moved between contacts), password changes and change requests are recorded in the Change Log (source *Portal*) instead of contact Notes. The email-link opt-out is also recorded (source *Disable*). Contact field edits were already logged.
- **Delivery sheet logo size** — uses the new 80px `QuaffeeLogoSmallest.jpg` with space to its right; the opt-out page is fixed at 100px.
- **ZZName never invited** — sundry contacts (ID 9 or company starting "ZZ") are refused on every invite path and never get the portal email blurb.
- **Last Order with no history** — no longer inserts an `ItemID = 0` line (FK error) and no longer creates an empty order header first; shows a warning instead.
- **Default.aspx required no login** — removed the anonymous `<location path="Default.aspx">` rule (Web.config and sample/live configs); the home page now redirects to sign in.
- **Portal invite duplicate block** — admin invites are tied to the contact ID; other contacts sharing the email no longer block, and are listed with links to open them (disabled / has-login badges). Only an enabled contact already holding the login blocks; a disabled holder's login is moved over.
- **Contacts `?CompanyName=` filter** — quotes escaped in the list filter.

## 3.0.1.11 — 2026-09-16

### Features
- **Editable waybills after Order Done** — Order Detail shows waybill as display-only with a pencil; popup to correct number/courier, optional customer notify email (`Order.WaybillUpdated*`), and Woo customer note when linked.
- **Tracking welcome email** — New contacts (Contact Details insert and Woo create) that are tracking-enabled get a thank-you / checkup intro from Messages.resx with a Disable Client link.
- **Disable Client choices** — Clear options for reminders-only vs disable account entirely, with short explanations and matching success copy from Messages.resx.
- **Send Reminder on Contact Details** — Manual one-off checkup reminder (no order created); uses Messages.resx wording, updates reminder count/log after a successful send.
- **Duplicate waybill guard** — Order Done and waybill edit block reuse of the same tracking number + courier; warning names the previous customer and dispatch date.
- **Courier deep-link tracking** — `CourierServicesTbl.TrackingUrlParam` (e.g. Fastway `?l=`, Pargo `?code=`, Courier Guy `?ref=`). Emails and Order Detail link the waybill number when a param is set. Go-live pack: `App_Data/GoLive/SQLCommands-CourierServices-01.xml` (and `App_Data/SQLCommands-CourierServices-01.xml`).

### Fixes
- **Send Reminder SQL** — `GetCustomerTypicalItems` no longer uses illegal `SELECT DISTINCT` + `ORDER BY` on a non-selected column.
- **Send Reminder templates** — Manual reminder no longer depends on `SendCheckupEmailTextsTbl` column/name mismatches; content comes from Messages.resx.
- **SendCheckEmailTexts repository** — Legacy Access table name corrected to `SendCheckupEmailTextsTbl` (for the batch Send Coffee Checkup page).
- **Order Detail waybill UI** — Removed cluttered inline editors and the separate “track” label; number is the hyperlink when a deep-link param exists.
- **HtmlEditor toolbar** — Site.css exclusions so AjaxControlToolkit editor chrome is not crushed by global button styles (cache bust on Site.Master).

### Go-live notes
- Run **XMLtoSQL → `SQLCommands-CourierServices-01.xml`** (or open Lookups so `EnsureExists` seeds) to add `TrackingUrlParam` and refresh Fastway / Pargo / Courier Guy URLs.
- Deploy Messages.resx / rebuilt resources with the site.

## 3.0.1.10 — 2026-09-15

- People **IsDispatched**, Woo import polish, delivery-promise group labels (see git commit `9d5d452`).
