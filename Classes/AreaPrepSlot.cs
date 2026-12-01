using System;
using System.Collections.Generic;
using System.Linq;
using TrackerSQL.Models;

namespace TrackerSQL.Classes
{
    /// <summary>
    /// Next prep day for an order placed at a given time.
    /// Before the cutoff on a prep day, that prep day is still open.
    /// After the cutoff, or on a day that is not a prep day, the following prep day is used.
    /// </summary>
    public static class AreaPrepSlot
    {
        public const string AppSettingKey = "PrepDateRolloverHour";

        public static int CutoffHour
        {
            get
            {
                int hour = ConfigHelper.GetInt(AppSettingKey, SystemConstants.DeliveryConstants.PrepDateRolloverHour);
                if (hour < 0 || hour > 23)
                    hour = SystemConstants.DeliveryConstants.PrepDateRolloverHour;
                return hour;
            }
        }

        /// <summary>First calendar day whose prep slot is still open at <paramref name="orderedAt"/>.</summary>
        public static DateTime AnchorDate(DateTime orderedAt)
        {
            if (orderedAt.Hour >= CutoffHour)
                return orderedAt.Date.AddDays(1);
            return orderedAt.Date;
        }

        /// <summary>
        /// <paramref name="rules"/> use .NET day-of-week (0 = Sunday … 6 = Saturday).
        /// </summary>
        public static bool TryNext(IEnumerable<PrepRule> rules, DateTime orderedAt, out DateTime prep, out DateTime delivery)
        {
            prep = DateTime.MinValue;
            delivery = DateTime.MinValue;
            List<PrepRule> list = rules?
                .Where(r => r != null && r.PrepDayOfWeekID >= 0 && r.PrepDayOfWeekID <= 6)
                .ToList();
            if (list == null || list.Count == 0)
                return false;

            DateTime cursor = AnchorDate(orderedAt);
            for (int i = 0; i < 7; i++)
            {
                DateTime day = cursor.AddDays(i).Date;
                int dow = (int)day.DayOfWeek;
                PrepRule rule = list.FirstOrDefault(r => r.PrepDayOfWeekID == dow);
                if (rule == null)
                    continue;
                int delay = rule.DeliveryDelayDays;
                if (delay < 0)
                    delay = 0;
                prep = day;
                delivery = day.AddDays(delay);
                return true;
            }

            return false;
        }
    }
}
