using CareNexus.Models;
using MongoDB.Driver;

namespace CareNexus.Services;

// Builds the patient's "My Doctors" pages:
// which doctors the patient saw, how many visits, and whether each follow-up was kept.
//
// A visit = a serial with status "Done".
// Follow-up rules for a visit whose prescription has a follow-up date:
//   - came back to the same doctor before the date, or up to 3 days after it -> Kept
//   - the date is still ahead                                               -> Upcoming
//   - came back, but more than 3 days after the date                        -> Late
//   - the date passed and the patient never came back                       -> Missed
public class VisitHistoryService
{
    public const int GraceDays = 3;   // "on time" still counts up to 3 days late

    private readonly Db _db;

    public VisitHistoryService(Db db)
    {
        _db = db;
    }

    // one summary per doctor, the doctor seen most recently first
    public List<MyDoctorSummary> MyDoctors(string patientId)
    {
        List<Serial> doneVisits = _db.Serials
            .Find(s => s.PatientId == patientId && s.Status == SerialStatus.Done)
            .ToList();

        // the list of different doctors in those visits
        List<string> doctorIds = new List<string>();
        foreach (Serial s in doneVisits)
        {
            if (!doctorIds.Contains(s.DoctorId)) doctorIds.Add(s.DoctorId);
        }

        List<MyDoctorSummary> result = new List<MyDoctorSummary>();
        foreach (string doctorId in doctorIds)
        {
            MyDoctorSummary? summary = ForDoctor(patientId, doctorId);
            if (summary != null) result.Add(summary);
        }

        // most recent visit first
        return result.OrderByDescending(r => r.LastVisit()).ToList();
    }

    // the full history with one doctor (null if that doctor doesn't exist anymore)
    public MyDoctorSummary? ForDoctor(string patientId, string doctorId)
    {
        User? doctor = _db.GetUser(doctorId);
        if (doctor == null || doctor.Role != Roles.Doctor) return null;

        string today = Clock.Today();

        // all finished visits with this doctor, oldest first
        List<Serial> visits = _db.Serials
            .Find(s => s.PatientId == patientId && s.DoctorId == doctorId && s.Status == SerialStatus.Done)
            .ToList()
            .OrderBy(s => s.Date).ThenBy(s => s.SlotTime)
            .ToList();

        // the prescriptions written for those visits
        List<Prescription> prescriptions = _db.Prescriptions
            .Find(p => p.PatientId == patientId && p.DoctorId == doctorId)
            .ToList();

        MyDoctorSummary summary = new MyDoctorSummary();
        summary.Doctor = doctor;

        for (int i = 0; i < visits.Count; i++)
        {
            VisitRow row = new VisitRow();
            row.Visit = visits[i];
            row.Prescription = prescriptions.FirstOrDefault(p => p.SerialId == visits[i].Id);

            // the next visit with the same doctor (if there is one)
            if (i + 1 < visits.Count)
            {
                row.CameBackOn = visits[i + 1].Date;
            }

            string followUpDate = row.Prescription != null ? row.Prescription.FollowUpDate : "";
            if (followUpDate != "")
            {
                row.Status = FindStatus(followUpDate, row.CameBackOn, today);
                summary.FollowUpsGiven = summary.FollowUpsGiven + 1;

                if (row.Status == FollowUpStatus.Kept) summary.FollowUpsKept = summary.FollowUpsKept + 1;
                if (row.Status == FollowUpStatus.Late || row.Status == FollowUpStatus.Missed)
                {
                    summary.FollowUpsLateOrMissed = summary.FollowUpsLateOrMissed + 1;
                }
                if (row.Status == FollowUpStatus.Upcoming) summary.NextFollowUp = row.Prescription;
            }

            summary.Visits.Add(row);
        }

        // newest visit first on the page
        summary.Visits.Reverse();

        // is a serial already booked with this doctor? (today or later, not finished)
        summary.BookedForFollowUp = _db.Serials
            .Find(s => s.PatientId == patientId && s.DoctorId == doctorId)
            .ToList()
            .Where(s => string.Compare(s.Date, today) >= 0)
            .Where(s => s.Status == SerialStatus.Waiting || s.Status == SerialStatus.Present || s.Status == SerialStatus.InRoom)
            .OrderBy(s => s.Date)
            .FirstOrDefault();

        return summary;
    }

    // decides Kept / Upcoming / Late / Missed for one follow-up date
    private static string FindStatus(string followUpDate, string? cameBackOn, string today)
    {
        DateTime due = Clock.ParseDate(followUpDate);
        DateTime lastOkDay = due.AddDays(GraceDays);

        if (cameBackOn != null)
        {
            DateTime came = Clock.ParseDate(cameBackOn);
            if (came <= lastOkDay) return FollowUpStatus.Kept;   // on time (or early)
        }

        if (string.Compare(followUpDate, today) >= 0) return FollowUpStatus.Upcoming;

        if (cameBackOn != null) return FollowUpStatus.Late;      // came, but late
        return FollowUpStatus.Missed;                            // never came back
    }

    // "in 4 days" / "today" / "tomorrow" / "4 days ago"
    public static string DaysFromToday(string date)
    {
        int days = (int)(Clock.ParseDate(date) - Clock.ParseDate(Clock.Today())).TotalDays;
        if (days == 0) return "today";
        if (days == 1) return "tomorrow";
        if (days > 1) return "in " + days + " days";
        if (days == -1) return "yesterday";
        return (-days) + " days ago";
    }
}
