using System.Globalization;
using CareNexus.Services;

namespace CareNexus.Models;

// The follow-up status of one visit (used on the patient's "My Doctors" pages)
public static class FollowUpStatus
{
    public const string None = "None";           // the doctor gave no follow-up date
    public const string Upcoming = "Upcoming";   // the date is still ahead
    public const string Kept = "Kept";           // patient came on time (up to 3 days late is fine)
    public const string Late = "Late";           // patient came, but more than 3 days late
    public const string Missed = "Missed";       // date passed and the patient never came back
}

// One finished visit with a doctor, plus what happened with its follow-up
public class VisitRow
{
    public Serial Visit { get; set; } = new Serial();
    public Prescription? Prescription { get; set; }      // null if the doctor wrote none

    public string Status { get; set; } = FollowUpStatus.None;
    public string? CameBackOn { get; set; }              // date of the next visit, e.g. "2026-11-28"

    // text for the badge, e.g. "Kept · visited 28 Nov"
    public string StatusText()
    {
        if (Status == FollowUpStatus.Kept) return "Kept · visited " + ShortDate(CameBackOn);
        if (Status == FollowUpStatus.Late) return "Late · came " + ShortDate(CameBackOn);
        if (Status == FollowUpStatus.Missed) return "Missed";
        if (Status == FollowUpStatus.Upcoming) return "Upcoming";
        return "No follow-up";
    }

    // colour of the badge (classes are in healthcare.css)
    public string CssClass()
    {
        if (Status == FollowUpStatus.Kept) return "status status-done";
        if (Status == FollowUpStatus.Late) return "status status-low";
        if (Status == FollowUpStatus.Missed) return "status status-missed";
        if (Status == FollowUpStatus.Upcoming) return "status status-upcoming";
        return "status";
    }

    private static string ShortDate(string? date)
    {
        if (date == null || date.Length < 10) return "";
        return Clock.ParseDate(date).ToString("dd MMM", CultureInfo.InvariantCulture);
    }
}

// Everything about one doctor the patient has visited
public class MyDoctorSummary
{
    public User Doctor { get; set; } = new User();
    public List<VisitRow> Visits { get; set; } = new List<VisitRow>();   // newest first

    public int FollowUpsGiven { get; set; }
    public int FollowUpsKept { get; set; }
    public int FollowUpsLateOrMissed { get; set; }

    public Prescription? NextFollowUp { get; set; }   // an upcoming follow-up (or null)
    public Serial? BookedForFollowUp { get; set; }    // a serial already booked with this doctor (or null)

    public string FirstVisit()
    {
        return Visits.Count == 0 ? "" : Visits[Visits.Count - 1].Visit.Date;
    }

    public string LastVisit()
    {
        return Visits.Count == 0 ? "" : Visits[0].Visit.Date;
    }
}
