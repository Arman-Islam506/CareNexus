namespace CareNexus.Models;

// All the numbers on the doctor's "My Insights" page for one month.
// Filled by InsightsService, shown by Views/Doctor/Insights.cshtml.
public class InsightsData
{
    public string Month { get; set; } = "";            // "2026-11"
    public string MonthTitle { get; set; } = "";       // "November 2026"
    public string PrevMonthTitle { get; set; } = "";   // "October 2026"
    public List<Option> MonthOptions { get; set; } = new List<Option>();

    // patients
    public int PatientsSeen { get; set; }
    public int PrevPatientsSeen { get; set; }
    public int? TrendPercent { get; set; }             // +12 = 12% more than last month
    public int AbsentCount { get; set; }
    public int? NoShowPercent { get; set; }
    public int? OnTimePercent { get; set; }

    // time with patients (from the assistant's timer)
    public double? AvgMinutes { get; set; }
    public int? Shortest { get; set; }
    public int? Longest { get; set; }
    public double TotalHours { get; set; }

    // money
    public int FeeIncome { get; set; }                 // collected by the assistant
    public int FeePatients { get; set; }               // how many paid a fee
    public int ManualIncome { get; set; }              // typed by the doctor
    public int Expense { get; set; }                   // typed by the doctor
    public int TotalIncome { get; set; }
    public int Net { get; set; }
    public int? ExpensePercent { get; set; }           // expense / income x 100

    // chart: patients per day
    public List<DayBar> Days { get; set; } = new List<DayBar>();
    public int MaxPerDay { get; set; }
    public int WorkedDays { get; set; }
    public double DailyAverage { get; set; }
    public string BusiestDay { get; set; } = "—";
    public double BusiestAverage { get; set; }

    public List<ChamberStat> Chambers { get; set; } = new List<ChamberStat>();
    public List<MoneyEntry> Entries { get; set; } = new List<MoneyEntry>();
}

// one bar of the "patients per day" chart
public class DayBar
{
    public int Day { get; set; }            // 1 .. 31
    public string Date { get; set; } = "";
    public int Count { get; set; }
    public bool HasChamber { get; set; }    // false = grey bar (no chamber that day)
}

// one row of the "By chamber" table
public class ChamberStat
{
    public string Title { get; set; } = "";
    public string DaysText { get; set; } = "";
    public int Patients { get; set; }
    public double? AvgMinutes { get; set; }
    public int? NoShowPercent { get; set; }
    public int Income { get; set; }
}
