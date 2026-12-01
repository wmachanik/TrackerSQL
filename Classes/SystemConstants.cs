using System;

namespace TrackerSQL.Classes
{
    public static class SystemConstants
    {
        // Database specific constants
        public static class DatabaseConstants
        {
            public const int NumDecimalPoints = 3;
            public const string ConnectionStringName = "Tracker08ConnectionString";
            public const int InvalidID = -1;
            public const string InvalidIDStr = "-1";
            public const string NullDateStr = "1980/01/01";
            public static DateTime SystemMinDate = DateTime.Parse(NullDateStr).Date;

            /// <summary>Retries when SQL Server drops the network name or the pool is briefly exhausted.</summary>
            public const int TransientOpenAttempts = 3;
            public const int TransientOpenDelayMs = 250;

            /// <summary>SqlException numbers that mean the server was briefly unreachable (retry the open).</summary>
            public static readonly int[] TransientSqlErrorNumbers =
            {
                -2, 53, 64, 121, 233, 258,
                10053, 10054, 10060,
                40197, 40501, 4060, 40613,
                49918, 49919, 49920
            };
        }
        //formating constants
        public static class FormatConstants
        {
            public const string DateFormat = "dd/MM/yyyy";

            /// <summary>Display format for quantities (up to NumDecimalPoints, trailing zeros trimmed).</summary>
            public const string DigitFormat = "0.###";

            public static string FormatQuantity(double value)
            {
                return Math.Round(value, DatabaseConstants.NumDecimalPoints)
                    .ToString(DigitFormat, System.Globalization.CultureInfo.InvariantCulture);
            }

            /// <summary>Zero (or negative) line qty is treated as 1 when saving or sending to the driver app.</summary>
            public static double OrderLineQtyAtLeastOne(double qty) => qty <= 0 ? 1.0 : qty;
        }
        // Customer related constants
        public static class CustomerConstants
        {
            public const long SundryCustomerID = 9; // Default customer ID
            public const string SundryCustomerIDStr = "9";
            public const string SundryCustomerName = "ZZName";
            public const string SundryCustomerNamePrefix = "ZZ";
            public const long GeneralOrOtherCustomerID = 9; // Same as sundry
            public const string GeneralOrOtherCustomerIDStr = "9";
            public const int MaxReminders = 10;

        }

        // Customer Type constants
        public static class CustomerTypeConstants
        {
            public const int CoffeeAndMaintenance = 1;
            public const int ServiceContract = 2;
            public const int CoffeeOnly = 3;
            public const int Rental = 4;
            public const int OutrightPurchase = 5;
            public const int ServiceOnly = 6;
            public const int Other = 7;
            public const int GreenCoffeeOnly = 8;
            public const int InfoOnly = 9;
        }

        // Invoice / account type constants (InvoiceTypesTbl)
        public static class InvoiceTypeConstants
        {
            public const int Standard = 1;
            public const int DeliveryNote = 2;
            public const int DispatchNote = 3;

            /// <summary>
            /// Default account / invoice type for newly created contacts
            /// (Contact Details Insert and Woo bootstrap).
            /// </summary>
            public const int DefaultForNewContact = Standard;

            /// <summary>Default invoice type for newly created orders.</summary>
            public const int DefaultForNewOrder = Standard;
        }

        /// <summary>Recurring-order behaviour toggles (move to system settings DB later).</summary>
        public static class RecurringOrderConstants
        {
            /// <summary>
            /// When true, the contact is emailed (using MessageKeys.RecurringOrder texts) whenever
            /// a recurring order is added, updated, or disabled.
            /// </summary>
            public static readonly bool NotifyContactOnChange = true;

            /// <summary>Minimum pause length when the user chooses a number of weeks.</summary>
            public const int PauseMinWeeks = 1;

            /// <summary>Maximum pause length when the user chooses a number of weeks.</summary>
            public const int PauseMaxWeeks = 52;
        }

        /// <summary>Contacts Away reason codes (AwayReasonTbl.ReasonDesc).</summary>
        public static class AwayReasonConstants
        {
            public const string RecurringPause = "Recurring Pause";
        }

        // Delivery and Personnel constants
        public static class DeliveryConstants
        {
            public const int DefaultDeliveryPersonID = 3;
            public const string DefaultDeliveryPersonAbbr = "SQ";
            public const int CourierDeliveryID = 7;
            public const string CourierDeliveryIDStr = "Cour";
            public const int CollectionID = 10;
            public const string CollectionIDStr = "Cllct";
            public const int ParcelDispatchID = 5;
            public const string ParcelDispatchIDStr = "Prgo";

            /// <summary>
            /// Before this hour on a prep day, an order still uses that prep day.
            /// From this hour onward, the next prep day is used. Overridden by appSetting PrepDateRolloverHour.
            /// </summary>
            public const int PrepDateRolloverHour = 12;

            /// <summary>
            /// AreaPrepDaysTbl.PrepDayOfWeekID is 1=Sunday … 7=Saturday (index 0 unused).
            /// </summary>
            public static readonly string[] PrepDayNamesSundayFirst =
            {
                "", "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"
            };
        }

        /// <summary>Sales / agent defaults for new contacts (PeopleTbl abbreviation).</summary>
        public static class PersonConstants
        {
            public const string DefaultSalesAgentAbbr = "Q";
            public const string DefaultSalesAgentName = "Quaffee";
        }

        // Service Type constants
        public static class ServiceTypeConstants
        {
            public const int Clean = 1;
            public const int Coffee = 2;
            public const int Count = 3;
            public const int Descale = 4;
            public const int Filter = 5;
            public const int SwopCollect = 6;
            public const int SwopStart = 7;
            public const int SwopStop = 8;
            public const int SwopReturn = 9;
            public const int Service = 10;
            public const int OneWeekHoliday = 11;
            public const int TwoWeekHoliday = 12;
            public const int ThreeWeekHoliday = 13;
            public const int OneMonthHoliday = 14;
            public const int SixWeekHoliday = 15;
            public const int TwoMonthHoliday = 16;
            public const int NotApplicable = 17;
            public const int Maintenance = 18;
            public const int GreenBean = 19;
            public const int GroupItem = 21;

            // String versions
            public const string CleanStr = "1";
            public const string CoffeeStr = "2";
            public const string CountStr = "3";
            public const string DescaleStr = "4";
            public const string FilterStr = "5";
            public const string SwopCollectStr = "6";
            public const string SwopStartStr = "7";
            public const string SwopStopStr = "8";
            public const string SwopReturnStr = "9";
            public const string ServiceStr = "10";
        }

        // Item and Product constants
        public static class ItemConstants
        {
            public const int NotesSortOrder = 10;
            public const int GroupSortOrder = 15;
            public const int NoteItemTimeID = 100;
            public const int RepairCheckItemID = 36; // "Should this not rather be a repair?"
            public const string WhiteFilterSKU = "8ClarFltr";
            public const string BlueFilterSKU = "8ClarBlue";
            public const int WaterFilterPackagingID = 8;
            public const int BlueWaterFilterPackagingID = 9;
            public const int DefaultPackagingID = 0; // n/a packaging
        }

        // Business Logic constants
        public static class BusinessConstants
        {
            public const double TypicalAverageConsumption = 5.0;
            public const double TypicalCleanConsumption = 200.0;
            public const double TypicalDescaleConsumption = 500.0;
            public const double TypicalFilterConsumption = 300.0;
            public const int TypicalCupsPerKg = 100;
            public const int MaxRollingAverageValues = 6;
        }

        // Session Management constants
        public static class SessionConstants
        {
            public const string DataAccessError = "DataAccessError";
            public const string BoundCustomerID = "BoundCustomerID";
            public const string BoundOrderID = "BoundOrderID";
            public const string TempOrderHeaderId = "TempOrderHeaderId";
            public const string TempOrderId = "TempOrderId";
            public const string BoundDeliveryDate = "BoundDeliveryDate";
            public const string BoundNotes = "BoundNotes";
            public const string BoundOldDeliveryDate = "BoundOldDeliveryDate";
            public const string RunningOnMobile = "RunningOnMoble";
        }

        // UI and Display constants
        public static class UIConstants
        {
            public const string PORequiredText = "!!!PO required!!!";
            public const string PORequiredShort = "!!!";
            public const string RepairWarningText = "Should this not rather be a repair?";
            public const string PackingCheckText = "Please check packing setting";
            public const string LastOrderGroupNote = "last order used a group item, so next item in group selected.";
        }

        // Timeout and Performance constants
        public static class PerformanceConstants
        {
            public const int AsyncPostBackTimeout = 400; // milliseconds
            public const int TimerInterval = 500; // milliseconds
            public const int LogFileMaxLines = 5000;
        }

        // GridView Column constants (for pages that use magic numbers)
        public static class GridColumnConstants
        {
            // Repairs GridView columns
            public const int RepairContactNameCol = 4;
            public const int RepairJobCardCol = 5;
            public const int RepairEquipmentCol = 6;
            public const int RepairMachineSnCol = 7;
            public const int RepairFaultCol = 8;
            public const int RepairFaultDescCol = 9;
            public const int RepairOrderIdCol = 10;

            // Order GridView columns
            public const int OrderIDCol = 4;
            public const int BackgroundColorCol = 4;
        }

        // User-specific constants
        public static class UserConstants
        {
            public const string AdminUserName = "warren"; // User with special privileges
        }

        // URL Parameter constants
        public static class UrlParameterConstants
        {
            public const string CustomerID = "CoID";
            public const string CustomerName = "Name";
            public const string CompanyName = "CoName";
            public const string Email = "EMail";
            public const string LastOrder = "LastOrder";
            public const string SKU1 = "SKU1";
            public const string RepairID = "RepairID";
        }
        // Log categories for logging purposes
        public static class LogTypes
        {
            public const string Customers = "customers";
            public const string Repairs = "repairs";
            public const string Orders = "orders";
            public const string Recurring = "recurring";
            public const string SendCheckup = "sendcheckup";
            public const string ClientMail = "clientmail";
            public const string Email = "email";
            public const string Delivery = "delivery";
            public const string Login = "login";
            public const string System = "system";
            public const string Database = "database";
            public const string Woo = "woo";
        }

        public static class RepairConstants
        {
            public const string OrderNotesRepairStatusStartTag = "[RepairStatus:";
           // public const string OrderNoteRepairStatusDelimiter = ".";
            public const string OrderNoteRepairStatusTagEnd = "]";
            public const string DefaultEquipName = "unknown";
        }

        public static class EmailConstants
        {
            public const string DefaultContact = "Coffee Lover";
            public const string DefaultAdminEmail = "orders@quaffee.co.za";
        }
        public static class CheckupConstants
        {
            public const int ForceReminderDelayCount = 4;
            public const int MaxReminders = 7;
            public const int DefaultReminderWindowDays = 9;
            public const int DefaultMinimumMonthlyRecurringDays = 20;
        }

        /// <summary>Creating a contact that matches an existing email, mobile, or company name.</summary>
        public static class ContactDuplicateConstants
        {
            public const string ConfirmWord = "YES";
            public const int MinCellDigits = 9;
        }

        /// <summary>System Tools → Merge Contacts. History rows are re-pointed; prediction and shop membership stay put.</summary>
        public static class ContactMergeConstants
        {
            public const string OrdersTable = "OrdersTbl";
            public const string ItemUsageTable = "ContactsItemUsageTbl";
            public const string ServiceUsageTable = "ContactsItemSvcSummaryTbl";
            public const string RecurringOrdersTable = "RecurringOrdersTbl";
            public const int MaxSearchRows = 30;
            public const string AliasTable = "ContactMergeAliasTbl";
            public const string FieldAltEmail = "AltEmail";
            public const string FieldPostal = "Postal";
            public const string FieldPhone = "Phone";
            public const string FieldMobile = "Mobile";
            public const string FieldAddress = "Address";
            public const string ChoiceAddAlt = "add";
            public const string ChoiceKeepAlt = "keep-alt";
            public const string ChoiceRemember = "remember";
            public const string ChoiceKeepField = "keep";
            public const string ChoiceTakeField = "take";
        }

        /// <summary>Contact Details history tabs (recurring orders / repairs).</summary>
        public static class ContactHistoryConstants
        {
            // AppSettings key: how many months of repairs to show on the contact's Repairs tab
            public const string RepairHistoryMonthsSettingKey = "ContactRepairHistoryMonths";
            // Fallback default if setting missing or invalid
            public const int DefaultRepairHistoryMonths = 48;
        }

        public static class HolidayClosureConstants
        {
            // AppSettings key name
            public const string ImminentWindowDaysSettingKey = "HolidayClosureImminentDays";
            // Fallback default if setting missing or invalid
            public const int DefaultImminentWindowDays = 4;
        }

        /// <summary>System → Driver App (MobileApiSettingsTbl).</summary>
        public static class DriverAppConstants
        {
            /// <summary>
            /// When a driver delivery runs Order Done and the contact has just qualified,
            /// send the Quaffee Lovers welcome. On unless the office switches it off.
            /// SQLCommands-DriverGps-19.xml uses the same default (1).
            /// </summary>
            public const bool AutoInviteQuaffeeLoverDefault = true;
        }

        public static class WooCommerceConstants
        {
            /// <summary>Start of an import conflict when the Woo line has no SKU.</summary>
            public const string SkuMissingConflictPrefix = "SKU missing: ";
            /// <summary>Start of an import conflict when the Woo SKU has no Tracker item.</summary>
            public const string UnmappedSkuConflictPrefix = "Unmapped SKU: ";
        }

        /// <summary>App-relative page paths and query keys for NavigateUrl construction.</summary>
        public static class PageUrls
        {
            public const string RecurringOrders = "~/Pages/RecurringOrders.aspx";
            public const string RecurringOrderDetails = "~/Pages/RecurringOrderDetails.aspx";
            public const string RecurringOrderIdQueryKey = "RecurringOrderID";
            /// <summary>Legacy query key still accepted by RecurringOrderDetails.</summary>
            public const string LegacyRecurringOrderIdQueryKey = "ID";

            public static string RecurringOrderDetailsUrl(int recurringOrderId)
            {
                return RecurringOrderDetails + "?" + RecurringOrderIdQueryKey + "=" + recurringOrderId;
            }
        }
    }
}
