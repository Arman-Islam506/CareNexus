using System.Globalization;
using CareNexus.Models;
using MongoDB.Driver;

namespace CareNexus.Services;

// Medicine reminders + tracker.
// It reads the medicine rows of a prescription (no AI, no text reading):
//   Tab. Napa 500 mg | 1 | 1 | 1 | 5 days
//   -> take it Morning, Noon and Night, from the prescription day for 5 days.
// When the patient presses "Mark taken" we save a DoseLog.
// A past dose without a DoseLog = missed.
public class MedicineTracker
{
    private readonly Db _db;

    public MedicineTracker(Db db)
    {
        _db = db;
    }

    // ---------- dates of one medicine ----------

    // the last day of a medicine, e.g. "2026-11-30" (null = "continue", no end)
    public static string? EndDate(Prescription p, MedicineItem item)
    {
        int? days = item.TotalDays();
        if (days == null) return null;
        if (!Clock.IsDate(p.DayText())) return null;

        DateTime start = Clock.ParseDate(p.DayText());
        return Clock.DateText(start.AddDays(days.Value - 1));
    }

    // must this medicine be taken on this date?
    public static bool RunsOn(Prescription p, MedicineItem item, string date)
    {
        if (!Clock.IsDate(p.DayText())) return false;
        if (string.Compare(date, p.DayText()) < 0) return false;    // before the prescription

        string? end = EndDate(p, item);
        if (end != null && string.Compare(date, end) > 0) return false;   // course finished

        return true;
    }

    // ---------- which prescriptions are active ----------

    // The medicines a patient takes now come from the newest prescription of each doctor.
    // (A new prescription from the same doctor replaces the old one.)
    public List<Prescription> ActivePrescriptions(string patientId)
    {
        List<Prescription> all = _db.Prescriptions.Find(p => p.PatientId == patientId).ToList();
        all = all.OrderByDescending(p => p.CreatedAt).ToList();

        List<Prescription> result = new List<Prescription>();
        List<string> doctorsSeen = new List<string>();

        foreach (Prescription p in all)
        {
            if (doctorsSeen.Contains(p.DoctorId)) continue;   // an older one from the same doctor
            doctorsSeen.Add(p.DoctorId);

            if (p.Items.Count > 0) result.Add(p);   // old text-only prescriptions have no reminders
        }
        return result;
    }

    // ---------- taken doses ----------

    // a short text key for one dose, e.g. "674a...|0|2026-11-30|Night"
    public static string Key(string prescriptionId, int itemIndex, string date, string slot)
    {
        return prescriptionId + "|" + itemIndex + "|" + date + "|" + slot;
    }

    // all doses this patient marked as taken (as keys, so we can check them fast)
    public HashSet<string> TakenKeys(string patientId)
    {
        List<DoseLog> logs = _db.DoseLogs.Find(d => d.PatientId == patientId).ToList();

        HashSet<string> keys = new HashSet<string>();
        foreach (DoseLog log in logs)
        {
            keys.Add(Key(log.PrescriptionId, log.ItemIndex, log.Date, log.Slot));
        }
        return keys;
    }

    // ---------- today's list (patient dashboard) ----------

    public List<DoseRow> TodayDoses(string patientId)
    {
        string today = Clock.Today();
        HashSet<string> taken = TakenKeys(patientId);
        List<DoseRow> rows = new List<DoseRow>();

        foreach (Prescription p in ActivePrescriptions(patientId))
        {
            for (int i = 0; i < p.Items.Count; i++)
            {
                MedicineItem item = p.Items[i];
                if (!RunsOn(p, item, today)) continue;

                // "2 days left" / "Last day today" / "Ongoing"
                string daysLeft = "Ongoing";
                string? end = EndDate(p, item);
                if (end != null)
                {
                    int left = (Clock.ParseDate(end) - Clock.ParseDate(today)).Days;
                    if (left == 0) daysLeft = "Last day today";
                    else if (left == 1) daysLeft = "1 day left";
                    else daysLeft = left + " days left";
                }

                foreach (string slot in item.Slots())
                {
                    DoseRow row = new DoseRow();
                    row.PrescriptionId = p.Id!;
                    row.ItemIndex = i;
                    row.Name = item.Name;
                    row.Dose = item.Dose(slot);
                    row.When = item.When;
                    row.Slot = slot;
                    row.DaysLeft = daysLeft;
                    row.Taken = taken.Contains(Key(p.Id!, i, today, slot));
                    rows.Add(row);
                }
            }
        }
        return rows;
    }

    // ---------- score (patient + doctor) ----------

    // counts taken / missed doses of one prescription, from its first day until today
    public DoseScore ScoreOf(Prescription p)
    {
        DoseScore score = new DoseScore();
        if (p.Items.Count == 0 || !Clock.IsDate(p.DayText())) return score;

        string today = Clock.Today();
        HashSet<string> taken = TakenKeys(p.PatientId);

        for (int i = 0; i < p.Items.Count; i++)
        {
            MedicineItem item = p.Items[i];
            CountItem(p, item, i, today, taken, score);
        }
        return score;
    }

    // adds the doses of one medicine to the score
    private static void CountItem(Prescription p, MedicineItem item, int index, string today,
                                  HashSet<string> taken, DoseScore score)
    {
        DateTime day = Clock.ParseDate(p.DayText());
        DateTime lastDay = Clock.ParseDate(today);

        string? end = EndDate(p, item);
        if (end != null && string.Compare(end, today) < 0) lastDay = Clock.ParseDate(end);

        while (day <= lastDay)
        {
            string date = Clock.DateText(day);
            foreach (string slot in item.Slots())
            {
                bool isTaken = taken.Contains(Key(p.Id!, index, date, slot));

                if (date == today)
                {
                    // today only counts if already taken (the day is not over yet)
                    if (isTaken)
                    {
                        score.Due++;
                        score.Taken++;
                    }
                }
                else
                {
                    score.Due++;
                    if (isTaken)
                    {
                        score.Taken++;
                    }
                    else
                    {
                        score.Missed++;
                        score.LastMissed = day.ToString("dd MMM", CultureInfo.InvariantCulture) + " " + slot.ToLower();
                    }
                }
            }
            day = day.AddDays(1);
        }
    }

    // ---------- "My Medicines" page ----------

    // one card per medicine, with a calendar of up to 21 days
    public List<MedicineCard> CardsOf(Prescription p)
    {
        List<MedicineCard> cards = new List<MedicineCard>();
        if (!Clock.IsDate(p.DayText())) return cards;

        string today = Clock.Today();
        HashSet<string> taken = TakenKeys(p.PatientId);

        for (int i = 0; i < p.Items.Count; i++)
        {
            MedicineItem item = p.Items[i];
            if (item.Slots().Count == 0) continue;

            MedicineCard card = new MedicineCard();
            card.ItemIndex = i;
            card.Item = item;
            card.StartDate = p.DayText();
            card.EndDate = EndDate(p, item);
            card.TotalDays = item.TotalDays();

            // day number (today is "day 3 of 5")
            string upTo = today;
            if (card.EndDate != null && string.Compare(card.EndDate, today) < 0) upTo = card.EndDate;
            card.DayNumber = (Clock.ParseDate(upTo) - Clock.ParseDate(card.StartDate)).Days + 1;
            if (card.DayNumber < 0) card.DayNumber = 0;

            // taken / due for this medicine only
            DoseScore score = new DoseScore();
            CountItem(p, item, i, today, taken, score);
            card.Taken = score.Taken;
            card.Due = score.Due;

            // all dates of the course ("continue" = until 3 days after today)
            string last = card.EndDate ?? Clock.DateText(Clock.ParseDate(today).AddDays(3));
            List<string> allDates = new List<string>();
            DateTime d = Clock.ParseDate(card.StartDate);
            while (d <= Clock.ParseDate(last))
            {
                allDates.Add(Clock.DateText(d));
                d = d.AddDays(1);
            }

            // long courses: show only 21 days around today
            int maxColumns = 21;
            if (allDates.Count > maxColumns)
            {
                int todayIndex = allDates.IndexOf(today);
                if (todayIndex < 0)
                {
                    todayIndex = string.Compare(today, card.StartDate) < 0 ? 0 : allDates.Count - 1;
                }
                int startIndex = todayIndex - 14;
                if (startIndex < 0) startIndex = 0;
                if (startIndex + maxColumns > allDates.Count) startIndex = allDates.Count - maxColumns;
                allDates = allDates.GetRange(startIndex, maxColumns);
            }
            card.Dates = allDates;

            // the state of every box
            foreach (string slot in item.Slots())
            {
                List<string> states = new List<string>();
                foreach (string date in card.Dates)
                {
                    bool isTaken = taken.Contains(Key(p.Id!, i, date, slot));
                    if (isTaken) states.Add("y");                                   // taken
                    else if (string.Compare(date, today) > 0) states.Add("u");      // upcoming
                    else if (date == today) states.Add("p");                        // due today
                    else states.Add("n");                                           // missed
                }
                card.Cells[slot] = states;
            }

            cards.Add(card);
        }
        return cards;
    }
}
