using System;
using System.Collections.Generic;
using System.Data;
using TrackerSQL.Classes;
using TrackerSQL.Managers;
using TrackerSQL.Models;

namespace TrackerSQL.Repositories
{
    public class TempOrdersHeaderRepository : RepositoryBase<TempOrdersHeader>
    {
        private const string SelectColumnsLegacy =
            "TOHeaderID, ContactID, OrderDate, RoastDate AS PrepDate, RequiredByDate, ToBeDeliveredByID, Confirmed, Done, Notes";
        private const string SelectColumnsWithUser =
            SelectColumnsLegacy + ", CreatedBy";

        private static string SelectColumns =>
            HasCreatedByColumn() ? SelectColumnsWithUser : SelectColumnsLegacy;

        protected override string TableName => "TempOrdersHeaderTbl";
        protected override string KeyColumn => "TOHeaderID";

        protected override string CoreColumns => SelectColumns;

        public TempOrdersHeader GetFirst()
        {
            if (HasCreatedByColumn())
            {
                const string sqlUser = @"
                    SELECT TOP 1 " + SelectColumnsWithUser + @"
                    FROM TempOrdersHeaderTbl
                    WHERE CreatedBy = @CreatedBy
                    ORDER BY TOHeaderID DESC";
                using (var rdr = ExecReader(sqlUser, new List<DBParameter>
                {
                    new DBParameter
                    {
                        ParamName = "@CreatedBy",
                        DataValue = ContactChangeLogManager.CurrentUserName(),
                        DataDbType = DbType.String
                    }
                }))
                {
                    if (rdr != null && rdr.Read())
                        return DbMapper.Map<TempOrdersHeader>(rdr);
                }
                return null;
            }

            const string sql = "SELECT TOP 1 " + SelectColumnsLegacy + " FROM TempOrdersHeaderTbl ORDER BY TOHeaderID DESC";

            using (var rdr = ExecReader(sql))
            {
                if (rdr != null && rdr.Read())
                {
                    return DbMapper.Map<TempOrdersHeader>(rdr);
                }
            }

            return null;
        }

        public override TempOrdersHeader GetById(int headerId)
        {
            if (headerId <= 0) return null;

            string sql = "SELECT " + SelectColumns + " FROM TempOrdersHeaderTbl WHERE TOHeaderID = @TOHeaderID";
            var parameters = new List<DBParameter>
            {
                new DBParameter { ParamName = "@TOHeaderID", DataValue = headerId, DataDbType = DbType.Int32 }
            };

            using (var rdr = ExecReader(sql, parameters))
            {
                if (rdr != null && rdr.Read())
                {
                    return DbMapper.Map<TempOrdersHeader>(rdr);
                }
            }

            return null;
        }

        public int InsertHeader(TempOrdersHeader header)
        {
            return Insert(header);
        }

        public int GetCurrentHeaderId()
        {
            return GetCurrentHeaderIdForUser(ContactChangeLogManager.CurrentUserName());
        }

        public int GetCurrentHeaderIdForUser(string userName)
        {
            if (string.IsNullOrWhiteSpace(userName) || !HasCreatedByColumn())
            {
                const string sqlLegacy = "SELECT TOP 1 TOHeaderID FROM TempOrdersHeaderTbl ORDER BY TOHeaderID DESC";
                return ExecuteScalar<int>(sqlLegacy);
            }

            const string sql = @"
                SELECT TOP 1 TOHeaderID
                FROM TempOrdersHeaderTbl
                WHERE CreatedBy = @CreatedBy
                ORDER BY TOHeaderID DESC";
            return ExecuteScalar<int>(sql, new List<DBParameter>
            {
                new DBParameter { ParamName = "@CreatedBy", DataValue = userName.Trim(), DataDbType = DbType.String }
            });
        }

        public bool HeaderBelongsToUser(TempOrdersHeader header, string userName)
        {
            if (header == null)
                return false;
            if (string.IsNullOrWhiteSpace(header.CreatedBy) || string.IsNullOrWhiteSpace(userName))
                return true;
            return string.Equals(header.CreatedBy.Trim(), userName.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public void DeleteWorkflowForUser(string userName)
        {
            if (string.IsNullOrWhiteSpace(userName) || !HasCreatedByColumn())
                return;

            var p = new List<DBParameter>
            {
                new DBParameter { ParamName = "@CreatedBy", DataValue = userName.Trim(), DataDbType = DbType.String }
            };
            ExecNonQuery(@"
                DELETE FROM TempOrdersLinesTbl
                WHERE TOHeaderID IN (
                    SELECT TOHeaderID FROM TempOrdersHeaderTbl WHERE CreatedBy = @CreatedBy)", p);
            ExecNonQuery("DELETE FROM TempOrdersHeaderTbl WHERE CreatedBy = @CreatedBy", p);
        }

        public bool DeleteByHeaderId(int headerId)
        {
            if (headerId <= 0) return false;

            const string sql = "DELETE FROM TempOrdersHeaderTbl WHERE TOHeaderID = @TOHeaderID";
            var parameters = new List<DBParameter>
            {
                new DBParameter { ParamName = "@TOHeaderID", DataValue = headerId, DataDbType = DbType.Int32 }
            };

            return ExecNonQuery(sql, parameters) >= 0;
        }

        public bool DeleteAllRecords()
        {
            return ExecNonQuery("DELETE FROM TempOrdersHeaderTbl") >= 0;
        }

        public OrderDoneHeaderView GetOrderDoneHeaderView(int headerId)
        {
            if (headerId <= 0) return null;

            const string sql = @"
                SELECT c.CompanyName, h.ContactID AS CustomerID, h.RequiredByDate
                FROM TempOrdersHeaderTbl h
                INNER JOIN ContactsTbl c ON h.ContactID = c.ContactID
                WHERE h.TOHeaderID = @TOHeaderID";

            var parameters = new List<DBParameter>
            {
                new DBParameter { ParamName = "@TOHeaderID", DataValue = headerId, DataDbType = DbType.Int32 }
            };

            using (var rdr = ExecReader(sql, parameters))
            {
                if (rdr != null && rdr.Read())
                {
                    return new OrderDoneHeaderView
                    {
                        CompanyName = rdr["CompanyName"] == DBNull.Value ? string.Empty : rdr["CompanyName"].ToString(),
                        CustomerID = rdr["CustomerID"] == DBNull.Value ? 0 : Convert.ToInt32(rdr["CustomerID"]),
                        RequiredByDate = rdr["RequiredByDate"] == DBNull.Value ? DateTime.MinValue : Convert.ToDateTime(rdr["RequiredByDate"]).Date
                    };
                }
            }

            return null;
        }

        public override int Insert(TempOrdersHeader entity)
        {
            if (entity == null) throw new ArgumentNullException(nameof(entity));

            if (HasCreatedByColumn())
            {
                const string sql = @"
                INSERT INTO TempOrdersHeaderTbl
                (ContactID, OrderDate, RoastDate, RequiredByDate, ToBeDeliveredByID, Confirmed, Done, Notes, CreatedBy)
                VALUES
                (@ContactID, @OrderDate, @PrepDate, @RequiredByDate, @ToBeDeliveredByID, @Confirmed, @Done, @Notes, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";
                return ExecuteScalar<int>(sql, BuildParameters(entity, includeCreatedBy: true));
            }

            const string sqlLegacy = @"
                INSERT INTO TempOrdersHeaderTbl
                (ContactID, OrderDate, RoastDate, RequiredByDate, ToBeDeliveredByID, Confirmed, Done, Notes)
                VALUES
                (@ContactID, @OrderDate, @PrepDate, @RequiredByDate, @ToBeDeliveredByID, @Confirmed, @Done, @Notes);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";
            return ExecuteScalar<int>(sqlLegacy, BuildParameters(entity, includeCreatedBy: false));
        }

        private static bool? _hasCreatedBy;

        public static void ResetCreatedByColumnCache()
        {
            _hasCreatedBy = null;
        }

        public static bool HasCreatedByColumn()
        {
            if (_hasCreatedBy == true)
                return true;
            try
            {
                using (var db = new TrackerSQLDb())
                    _hasCreatedBy = db.ExecuteScalar<int>(@"
SELECT CASE WHEN COL_LENGTH(N'dbo.TempOrdersHeaderTbl', N'CreatedBy') IS NULL THEN 0 ELSE 1 END") == 1;
            }
            catch
            {
                _hasCreatedBy = false;
            }
            return _hasCreatedBy == true;
        }

        private static List<DBParameter> BuildParameters(TempOrdersHeader entity, bool includeCreatedBy)
        {
            var list = new List<DBParameter>
            {
                new DBParameter { ParamName = "@ContactID", DataValue = entity.ContactID, DataDbType = DbType.Int32 },
                new DBParameter { ParamName = "@OrderDate", DataValue = entity.OrderDate ?? (object)DBNull.Value, DataDbType = DbType.Date },
                new DBParameter { ParamName = "@PrepDate", DataValue = entity.PrepDate ?? (object)DBNull.Value, DataDbType = DbType.Date },
                new DBParameter { ParamName = "@RequiredByDate", DataValue = entity.RequiredByDate ?? (object)DBNull.Value, DataDbType = DbType.Date },
                new DBParameter { ParamName = "@ToBeDeliveredByID", DataValue = entity.ToBeDeliveredByID ?? (object)DBNull.Value, DataDbType = DbType.Int32 },
                new DBParameter { ParamName = "@Confirmed", DataValue = entity.Confirmed ?? (object)DBNull.Value, DataDbType = DbType.Boolean },
                new DBParameter { ParamName = "@Done", DataValue = entity.Done ?? (object)DBNull.Value, DataDbType = DbType.Boolean },
                new DBParameter { ParamName = "@Notes", DataValue = entity.Notes ?? (object)DBNull.Value, DataDbType = DbType.String }
            };
            if (includeCreatedBy)
            {
                string by = string.IsNullOrWhiteSpace(entity.CreatedBy)
                    ? ContactChangeLogManager.CurrentUserName()
                    : entity.CreatedBy.Trim();
                list.Add(new DBParameter { ParamName = "@CreatedBy", DataValue = by, DataDbType = DbType.String });
            }
            return list;
        }
    }
}
