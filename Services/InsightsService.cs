using System.Globalization;
using CareNexus.Models;
using MongoDB.Driver;

namespace CareNexus.Services;

// Works out the numbers for the doctor's "My Insights" page.
// Everything comes from data we already save:
//   Serials (status, timer start/end, fee) + Chambers + the doctor's MoneyEntries.
public class InsightsService
{
    private readonly Db _db;

    public InsightsService(Db db)
    {
        _db = db;
    }

    // "2026-11" -> "November 2026"
    public static string MonthTitle(DateTime firstDay)
    {
        return firstDay.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
    }

    // the doctor's serials in one month ("2026-11")
    private List<Serial> SerialsInMonth(string doctorId, string month)
    {
        List<Serial> all = _db.Serials.Find(s => s.DoctorId == doctorId).ToList();
        List<Serial> result = new List<Serial>();
        foreach (Serial s in all)
        {
            if (s.Date.StartsWith(month)) result.Add(s);
        }
        return result;
    }

    // percent helper: 3 of 50 -> 6   (null if total is 0)
    private static int? Percent(int part, int total)
    {
        if (total == 0) return null;
        return (int)Math.Round(part * 100.0 / total);
    }

    public InsightsData Build(string doctorId, string? month)
    {
        InsightsData data = new InsightsData();

        // ---------- which month ----------
        DateTime today = Clock.Now().Date;
        DateTime firstDay = new DateTime(today.Year, today.Month, 1);
        DateTime chosen;
        if (month != null && DateTime.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out chosen))
        {
            firstDay = chosen;
        }
        data.Month = firstDay.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        data.MonthTitle = MonthTitle(firstDay);
        data.PrevMonthTitle = MonthTitle(firstDay.AddMonths(-1));

        // dropdown: this month + the 5 months before it
        DateTime thisMonth = new DateTime(today.Year, today.Month, 1);
        for (int i = 0; i < 6; i++)
        {
            DateTime m = thisMonth.AddMonths(-i);
            data.MonthOptions.Add(new Option { Value = m.ToString("yyyy-MM", CultureInfo.InvariantCulture), Text = MonthTitle(m) });
        }

        // ---------- serials ----------
        List<Serial> serials = SerialsInMonth(doctorId, data.Month);
        List<Serial> done = serials.Where(s => s.Status == SerialStatus.Done).ToList();
        data.PatientsSeen = done.Count;
        data.AbsentCount = serials.Count(s => s.Status == SerialStatus.Absent);
        data.NoShowPercent = Percent(data.AbsentCount, data.PatientsSeen + data.AbsentCount);

        // compare with last month
        string prevMonth = firstDay.AddMonths(-1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
        data.PrevPatientsSeen = SerialsInMonth(doctorId, prevMonth).Count(s => s.Status == SerialStatus.Done);
        if (data.PrevPatientsSeen > 0)
        {
            data.TrendPercent = (int)Math.Round((data.PatientsSeen - data.PrevPatientsSeen) * 100.0 / data.PrevPatientsSeen);
        }

        // ---------- time with patients ----------
        List<int> minutes = new List<int>();
        int onTime = 0;
        int timed = 0;
        foreach (Serial s in done)
        {
            int? m = s.MinutesTaken();
            if (m != null) minutes.Add(m.Value);

            // on time = went in within 15 minutes of the booked time
            if (s.StartedAt != null && s.SlotTime != "")
            {
                timed++;
                DateTime booked = Clock.Combine(s.Date, s.SlotTime);
                DateTime started = Clock.ParseDateTime(s.StartedAt);
                if ((started - booked).TotalMinutes <= 15) onTime++;
            }
        }
        if (minutes.Count > 0)
        {
            data.AvgMinutes = Math.Round(minutes.Average(), 1);
            data.Shortest = minutes.Min();
            data.Longest = minutes.Max();
            data.TotalHours = Math.Round(minutes.Sum() / 60.0, 1);
        }
        data.OnTimePercent = Percent(onTime, timed);

        // ---------- money ----------
        foreach (Serial s in serials)
        {
            if (s.Fee != null && s.Fee.Value > 0)
            {
                data.FeeIncome += s.Fee.Value;
                data.FeePatients++;
            }
        }

        List<MoneyEntry> entries = _db.MoneyEntries.Find(e => e.DoctorId == doctorId).ToList();
        entries = entries.Where(e => e.Date.StartsWith(data.Month)).OrderByDescending(e => e.Date).ToList();
        data.Entries = entries;
        foreach (MoneyEntry e in entries)
        {
            if (e.Kind == "Income") data.ManualIncome += e.Amount;
            else data.Expense += e.Amount;
        }
        data.TotalIncome = data.FeeIncome + data.ManualIncome;
        data.Net = data.TotalIncome - data.Expense;
        data.ExpensePercent = Percent(data.Expense, data.TotalIncome);

        // ---------- patients per day ----------
        List<Chamber> chambers = _db.ChambersOf(doctorId);
        int daysInMonth = DateTime.DaysInMonth(firstDay.Year, firstDay.Month);
        Dictionary<string, int> perWeekday = new Dictionary<string, int>();
        Dictionary<string, int> weekdayWorked = new Dictionary<string, int>();

        for (int d = 1; d <= daysInMonth; d++)
        {
            DateTime date = new DateTime(firstDay.Year, firstDay.Month, d);
            DayBar bar = new DayBar();
            bar.Day = d;
            bar.Date = Clock.DateText(date);
            bar.Count = done.Count(s => s.Date == bar.Date);
            bar.HasChamber = chambers.Any(c => c.RunsOn(date));
            data.Days.Add(bar);

            if (bar.Count > 0)
            {
                data.WorkedDays++;
                string weekday = date.ToString("dddd", CultureInfo.InvariantCulture);
                if (!perWeekday.ContainsKey(weekday))
                {
                    perWeekday[weekday] = 0;
                    weekdayWorked[weekday] = 0;
                }
                perWeekday[weekday] += bar.Count;
                weekdayWorked[weekday] += 1;
            }
            if (bar.Count > data.MaxPerDay) data.MaxPerDay = bar.Count;
        }
        if (data.WorkedDays > 0) data.DailyAverage = Math.Round(data.PatientsSeen * 1.0 / data.WorkedDays, 1);

        // busiest weekday = most patients
        int best = 0;
        foreach (string weekday in perWeekday.Keys)
        {
            if (perWeekday[weekday] > best)
            {
                best = perWeekday[weekday];
                data.BusiestDay = weekday;
                data.BusiestAverage = Math.Round(perWeekday[weekday] * 1.0 / weekdayWorked[weekday], 1);
            }
        }

        // ---------- by chamber ----------
        foreach (Chamber c in chambers)
        {
            List<Serial> inChamber = serials.Where(s => s.ChamberId == c.Id).ToList();
            List<Serial> chamberDone = inChamber.Where(s => s.Status == SerialStatus.Done).ToList();
            int chamberAbsent = inChamber.Count(s => s.Status == SerialStatus.Absent);

            ChamberStat stat = new ChamberStat();
            stat.Title = c.Room == "" ? "Chamber" : c.Room;
            stat.DaysText = c.DaysText() + " · " + c.TimeText();
            stat.Patients = chamberDone.Count;
            stat.NoShowPercent = Percent(chamberAbsent, chamberDone.Count + chamberAbsent);
            stat.Income = inChamber.Sum(s => s.Fee ?? 0);

            List<int> chamberMinutes = new List<int>();
            foreach (Serial s in chamberDone)
            {
                int? m = s.MinutesTaken();
                if (m != null) chamberMinutes.Add(m.Value);
            }
            if (chamberMinutes.Count > 0) stat.AvgMinutes = Math.Round(chamberMinutes.Average(), 1);

            data.Chambers.Add(stat);
        }

        return data;
    }
}
