using System;
using System.Collections.Generic;
using System.Data;
using TrackerSQL.Classes;
using TrackerSQL.Managers;
using TrackerSQL.Models;

namespace TrackerSQL.Repositories
{
    public class ContactMergeRepository
    {
        public List<ContactMergeHit> Search(string first, string second)
        {
            var hits = new List<ContactMergeHit>();
            string a = (first ?? string.Empty).Trim();
            string b = (second ?? string.Empty).Trim();
            if (a.Length == 0 && b.Length == 0)
                return hits;
            if (a.Length == 0)
            {
                a = b;
                b = string.Empty;
            }

            int max = SystemConstants.ContactMergeConstants.MaxSearchRows;
            string match = @"
                    c.CompanyName LIKE {0} ESCAPE '\'
                    OR (ISNULL(c.ContactFirstName, N'') + N' ' + ISNULL(c.ContactLastName, N'')) LIKE {0} ESCAPE '\'
                    OR ISNULL(c.EmailAddress, N'') LIKE {0} ESCAPE '\'
                    OR ISNULL(c.AltEmailAddress, N'') LIKE {0} ESCAPE '\'
                    OR ISNULL(c.PhoneNumber, N'') LIKE {0} ESCAPE '\'
                    OR ISNULL(c.CellNumber, N'') LIKE {0} ESCAPE '\'
                    OR CAST(c.ContactID AS nvarchar(20)) = {1}";

            string where = "(" + string.Format(match, "@Like1", "@Exact1") + ")";
            if (b.Length > 0)
                where += " OR (" + string.Format(match, "@Like2", "@Exact2") + ")";

            string sql = @"
SELECT TOP (" + max.ToString(System.Globalization.CultureInfo.InvariantCulture) + @")
    c.ContactID,
    c.CompanyName,
    LTRIM(RTRIM(ISNULL(c.ContactFirstName, N'') + N' ' + ISNULL(c.ContactLastName, N''))) AS PersonName,
    c.EmailAddress,
    c.Enabled,
    ISNULL(o.OrderCount, 0) AS OrderCount,
    o.LastOrder
FROM dbo.ContactsTbl c
OUTER APPLY (
    SELECT COUNT(*) AS OrderCount,
           MAX(COALESCE(OrderDate, RequiredByDate)) AS LastOrder
    FROM dbo.OrdersTbl
    WHERE ContactID = c.ContactID
) o
WHERE c.ContactID <> @Sundry
  AND (" + where + @")
ORDER BY CASE WHEN o.LastOrder IS NULL THEN 1 ELSE 0 END, o.LastOrder DESC, c.CompanyName";

            var ps = new List<DBParameter>
            {
                P("@Sundry", (int)SystemConstants.CustomerConstants.SundryCustomerID),
                P("@Like1", "%" + EscapeLike(a) + "%"),
                P("@Exact1", a)
            };
            if (b.Length > 0)
            {
                ps.Add(P("@Like2", "%" + EscapeLike(b) + "%"));
                ps.Add(P("@Exact2", b));
            }

            using (var db = new TrackerSQLDb())
            using (var r = db.ExecuteReader(sql, ps))
            {
                while (r != null && r.Read())
                {
                    hits.Add(new ContactMergeHit
                    {
                        ContactID = Convert.ToInt32(r["ContactID"]),
                        CompanyName = r["CompanyName"] as string,
                        PersonName = r["PersonName"] as string,
                        EmailAddress = r["EmailAddress"] as string,
                        Enabled = r["Enabled"] != DBNull.Value && Convert.ToBoolean(r["Enabled"]),
                        OrderCount = Convert.ToInt32(r["OrderCount"]),
                        LastOrderDate = r["LastOrder"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["LastOrder"])
                    });
                }
            }

            return hits;
        }

        public ContactMergeSide CountHistory(int contactId)
        {
            var side = new ContactMergeSide { ContactID = contactId };
            if (contactId <= 0)
                return side;

            const string sql = @"
SELECT
    (SELECT COUNT(*) FROM dbo.OrdersTbl WHERE ContactID = @Id) AS Orders,
    (SELECT COUNT(*) FROM dbo.ContactsItemUsageTbl WHERE ContactID = @Id) AS Items,
    (SELECT COUNT(*) FROM dbo.ContactsItemSvcSummaryTbl WHERE ContactID = @Id) AS Cups,
    (SELECT COUNT(*) FROM dbo.RecurringOrdersTbl WHERE ContactID = @Id) AS Recurring";

            using (var db = new TrackerSQLDb())
            using (var r = db.ExecuteReader(sql, IdParam(contactId)))
            {
                if (r != null && r.Read())
                {
                    side.OrderCount = Convert.ToInt32(r["Orders"]);
                    side.ItemUsageCount = Convert.ToInt32(r["Items"]);
                    side.ServiceUsageCount = Convert.ToInt32(r["Cups"]);
                    side.RecurringOrderCount = Convert.ToInt32(r["Recurring"]);
                }
            }

            return side;
        }

        public ContactMergeResult MoveHistoryAndDisable(int keepId, int dropId, string keepNote, string dropNote)
        {
            string orders = SystemConstants.ContactMergeConstants.OrdersTable;
            string items = SystemConstants.ContactMergeConstants.ItemUsageTable;
            string cups = SystemConstants.ContactMergeConstants.ServiceUsageTable;
            string recurring = SystemConstants.ContactMergeConstants.RecurringOrdersTable;

            string sql = @"
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRAN;
    DECLARE @Orders int = 0, @Items int = 0, @Cups int = 0, @Recurring int = 0;

    UPDATE dbo." + orders + @" SET ContactID = @Keep WHERE ContactID = @Drop;
    SET @Orders = @@ROWCOUNT;
    UPDATE dbo." + items + @" SET ContactID = @Keep WHERE ContactID = @Drop;
    SET @Items = @@ROWCOUNT;
    UPDATE dbo." + cups + @" SET ContactID = @Keep WHERE ContactID = @Drop;
    SET @Cups = @@ROWCOUNT;
    UPDATE dbo." + recurring + @" SET ContactID = @Keep WHERE ContactID = @Drop;
    SET @Recurring = @@ROWCOUNT;

    UPDATE dbo.ContactsTbl
    SET Enabled = 0, Notes = @DropNote + ISNULL(Notes, N'')
    WHERE ContactID = @Drop;

    UPDATE dbo.ContactsTbl
    SET Notes = @KeepNote + ISNULL(Notes, N'')
    WHERE ContactID = @Keep;

    COMMIT;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
END CATCH
SELECT @Orders AS OrdersMoved, @Items AS ItemsMoved, @Cups AS CupsMoved, @Recurring AS RecurringMoved;";

            var ps = new List<DBParameter>
            {
                P("@Keep", keepId),
                P("@Drop", dropId),
                P("@KeepNote", keepNote ?? string.Empty),
                P("@DropNote", dropNote ?? string.Empty)
            };

            var result = new ContactMergeResult();
            using (var db = new TrackerSQLDb())
            using (var r = db.ExecuteReader(sql, ps))
            {
                if (r != null && r.Read())
                {
                    result.Succeeded = true;
                    result.OrdersMoved = Convert.ToInt32(r["OrdersMoved"]);
                    result.ItemUsageMoved = Convert.ToInt32(r["ItemsMoved"]);
                    result.ServiceUsageMoved = Convert.ToInt32(r["CupsMoved"]);
                    result.RecurringOrdersMoved = Convert.ToInt32(r["RecurringMoved"]);
                }
            }

            return result;
        }

        private static List<DBParameter> IdParam(int contactId) =>
            new List<DBParameter> { P("@Id", contactId) };

        private static DBParameter P(string name, object value) =>
            new DBParameter { ParamName = name, DataValue = value ?? DBNull.Value, DataDbType = value is int ? DbType.Int32 : DbType.String };

        public int FindKeptContactIdByEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || !AliasTableSeen())
                return 0;

            const string sql = @"
SELECT TOP 1 KeptContactID
FROM dbo.ContactMergeAliasTbl
WHERE LTRIM(RTRIM(EmailAddress)) = @Email
ORDER BY AliasID DESC";

            using (var db = new TrackerSQLDb())
            {
                object id = db.ExecuteScalar<object>(sql, new List<DBParameter> { P("@Email", email.Trim()) });
                if (id == null || id == DBNull.Value)
                    return 0;
                return Convert.ToInt32(id);
            }
        }

        public void RememberRetiredEmails(int keepId, int dropId, IEnumerable<string> emails, string userName)
        {
            EnsureAliasTable();
            string table = SystemConstants.ContactMergeConstants.AliasTable;
            using (var db = new TrackerSQLDb())
            {
                db.ExecuteNonQuery(
                    "UPDATE dbo." + table + " SET KeptContactID = @Keep WHERE KeptContactID = @Drop",
                    new List<DBParameter> { P("@Keep", keepId), P("@Drop", dropId) });
            }

            if (emails == null)
                return;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in emails)
            {
                string email = (raw ?? string.Empty).Trim();
                if (email.Length == 0 || !seen.Add(email))
                    continue;
                if (FindKeptContactIdByEmail(email) == keepId)
                    continue;

                using (var db = new TrackerSQLDb())
                {
                    db.ExecuteNonQuery(@"
INSERT INTO dbo." + table + @" (KeptContactID, RetiredContactID, EmailAddress, MergedBy)
VALUES (@Keep, @Drop, @Email, @By)",
                        new List<DBParameter>
                        {
                            P("@Keep", keepId),
                            P("@Drop", dropId),
                            P("@Email", email),
                            P("@By", userName ?? string.Empty)
                        });
                }
            }
        }

        private static bool? _aliasSeen;

        private static bool AliasTableSeen()
        {
            if (_aliasSeen == true)
                return true;
            try
            {
                using (var db = new TrackerSQLDb())
                {
                    object n = db.ExecuteScalar<object>(
                        "SELECT CASE WHEN OBJECT_ID(N'dbo.ContactMergeAliasTbl', N'U') IS NULL THEN 0 ELSE 1 END");
                    _aliasSeen = n != null && n != DBNull.Value && Convert.ToInt32(n) == 1;
                }
            }
            catch
            {
                return false;
            }

            return _aliasSeen == true;
        }

        private static void EnsureAliasTable()
        {
            XmlSchemaCommandRunner.RunFiles(new[] { "SQLCommands-ContactMerge-01.xml" }, out string error);
            _aliasSeen = null;
            if (!string.IsNullOrEmpty(error))
                throw new InvalidOperationException(error);
        }

        private static string EscapeLike(string value)
        {
            return (value ?? string.Empty)
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_")
                .Replace("[", "\\[");
        }
    }
}
