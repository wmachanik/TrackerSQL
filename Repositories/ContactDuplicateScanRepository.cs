using System;
using System.Collections.Generic;
using System.Data;
using TrackerSQL.Classes;

namespace TrackerSQL.Repositories
{
    /// <summary>Contact and deliver-to rows used to look for duplicate people.</summary>
    public class ContactDuplicateScanRepository
    {
        public class ContactRow
        {
            public int ContactID { get; set; }
            public string CompanyName { get; set; }
            public string FirstName { get; set; }
            public string LastName { get; set; }
            public string EmailAddress { get; set; }
            public string AltEmailAddress { get; set; }
            public string CellNumber { get; set; }
            public string PhoneNumber { get; set; }
            public string BillingAddress { get; set; }
            public string PostalCode { get; set; }
            public bool Enabled { get; set; }
        }

        public class DeliverToRow
        {
            public int ContactID { get; set; }
            public string Address1 { get; set; }
            public string Address2 { get; set; }
            public string Address3 { get; set; }
            public string PostalCode { get; set; }
            public string CellNumber { get; set; }
        }

        /// <summary>Account shipping lines. Billing lines on the same table are not loaded.</summary>
        public class ShippingRow
        {
            public int ContactID { get; set; }
            public string ShipAddr1 { get; set; }
            public string ShipAddr2 { get; set; }
            public string ShipAddr3 { get; set; }
            public string ShipAddr4 { get; set; }
            public string ShipAddr5 { get; set; }
        }

        public List<ContactRow> LoadContacts(bool includeDisabled)
        {
            const string sql = @"
SELECT
    c.ContactID,
    c.CompanyName,
    c.ContactFirstName,
    c.ContactLastName,
    c.EmailAddress,
    c.AltEmailAddress,
    c.CellNumber,
    c.PhoneNumber,
    c.BillingAddress,
    c.PostalCode,
    c.Enabled
FROM dbo.ContactsTbl c
WHERE c.ContactID <> @Sundry
  AND (@IncludeDisabled = 1 OR ISNULL(c.Enabled, 1) = 1)";

            var rows = new List<ContactRow>();
            using (var db = new TrackerSQLDb())
            using (var r = db.ExecuteReader(sql, Params(includeDisabled)))
            {
                while (r != null && r.Read())
                {
                    rows.Add(new ContactRow
                    {
                        ContactID = Convert.ToInt32(r["ContactID"]),
                        CompanyName = Text(r, "CompanyName"),
                        FirstName = Text(r, "ContactFirstName"),
                        LastName = Text(r, "ContactLastName"),
                        EmailAddress = Text(r, "EmailAddress"),
                        AltEmailAddress = Text(r, "AltEmailAddress"),
                        CellNumber = Text(r, "CellNumber"),
                        PhoneNumber = Text(r, "PhoneNumber"),
                        BillingAddress = Text(r, "BillingAddress"),
                        PostalCode = Text(r, "PostalCode"),
                        Enabled = r["Enabled"] != DBNull.Value && Convert.ToBoolean(r["Enabled"])
                    });
                }
            }

            return rows;
        }

        public List<DeliverToRow> LoadDeliverTo(bool includeDisabled)
        {
            var rows = new List<DeliverToRow>();
            if (!ContactDeliverToAddressRepository.TableSeen())
                return rows;

            string cell = ContactDeliverToAddressRepository.HasPhoneColumns()
                ? "d.CellNumber"
                : "CAST(NULL AS nvarchar(40)) AS CellNumber";

            string sql = @"
SELECT d.ContactID, d.Address1, d.Address2, d.Address3, d.PostalCode, " + cell + @"
FROM dbo.ContactDeliverToAddressTbl d
INNER JOIN dbo.ContactsTbl c ON c.ContactID = d.ContactID
WHERE c.ContactID <> @Sundry
  AND ISNULL(d.Enabled, 1) = 1
  AND (@IncludeDisabled = 1 OR ISNULL(c.Enabled, 1) = 1)";

            using (var db = new TrackerSQLDb())
            using (var r = db.ExecuteReader(sql, Params(includeDisabled)))
            {
                while (r != null && r.Read())
                {
                    rows.Add(new DeliverToRow
                    {
                        ContactID = Convert.ToInt32(r["ContactID"]),
                        Address1 = Text(r, "Address1"),
                        Address2 = Text(r, "Address2"),
                        Address3 = Text(r, "Address3"),
                        PostalCode = Text(r, "PostalCode"),
                        CellNumber = Text(r, "CellNumber")
                    });
                }
            }

            return rows;
        }

        public List<ShippingRow> LoadShipping(bool includeDisabled)
        {
            const string sql = @"
SELECT a.ContactID, a.ShipAddr1, a.ShipAddr2, a.ShipAddr3, a.ShipAddr4, a.ShipAddr5
FROM dbo.ContactsAccInfoTbl a
INNER JOIN dbo.ContactsTbl c ON c.ContactID = a.ContactID
WHERE c.ContactID <> @Sundry
  AND (@IncludeDisabled = 1 OR ISNULL(c.Enabled, 1) = 1)";

            var rows = new List<ShippingRow>();
            using (var db = new TrackerSQLDb())
            using (var r = db.ExecuteReader(sql, Params(includeDisabled)))
            {
                while (r != null && r.Read())
                {
                    rows.Add(new ShippingRow
                    {
                        ContactID = Convert.ToInt32(r["ContactID"]),
                        ShipAddr1 = Text(r, "ShipAddr1"),
                        ShipAddr2 = Text(r, "ShipAddr2"),
                        ShipAddr3 = Text(r, "ShipAddr3"),
                        ShipAddr4 = Text(r, "ShipAddr4"),
                        ShipAddr5 = Text(r, "ShipAddr5")
                    });
                }
            }

            return rows;
        }

        private static List<DBParameter> Params(bool includeDisabled)
        {
            return new List<DBParameter>
            {
                new DBParameter
                {
                    ParamName = "@Sundry",
                    DataValue = (int)SystemConstants.CustomerConstants.SundryCustomerID,
                    DataDbType = DbType.Int32
                },
                new DBParameter
                {
                    ParamName = "@IncludeDisabled",
                    DataValue = includeDisabled ? 1 : 0,
                    DataDbType = DbType.Int32
                }
            };
        }

        private static string Text(IDataRecord r, string column)
        {
            object value = r[column];
            return value == null || value == DBNull.Value ? string.Empty : value.ToString();
        }
    }
}
