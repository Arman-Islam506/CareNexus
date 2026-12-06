namespace CareNexus.Models;

// Small helper classes for the medicine reminder and the "My Medicines" page.
// They are not saved in the database, they are only used to show the pages.

// One dose to take today, e.g. "Tab. Napa 500 mg" at Night
public class DoseRow
{
    public string PrescriptionId { get; set; } = "";
    public int ItemIndex { get; set; }
    public string Name { get; set; } = "";
    public string Dose { get; set; } = "";       // "1", "½", "2"
    public string When { get; set; } = "";       // "After meal"
    public string Slot { get; set; } = "";       // Morning / Noon / Night
    public bool Taken { get; set; }
    public string DaysLeft { get; set; } = "";   // "2 days left", "Last day today", "Ongoing"
}

// How well the patient took the medicines of one prescription
public class DoseScore
{
    public int Taken { get; set; }       // doses marked "taken"
    public int Due { get; set; }         // doses that should have been taken until now
    public int Missed { get; set; }      // past doses with no "taken" mark
    public string LastMissed { get; set; } = "";   // e.g. "28 Nov night"

    // 36 of 39 -> 92 (null = nothing due yet)
    public int? Percent()
    {
        if (Due == 0) return null;
        return (int)Math.Round(Taken * 100.0 / Due);
    }
}

// One medicine on the "My Medicines" page, with its calendar
public class MedicineCard
{
    public int ItemIndex { get; set; }
    public MedicineItem Item { get; set; } = new MedicineItem();
    public string StartDate { get; set; } = "";
    public string? EndDate { get; set; }          // null = continue
    public int DayNumber { get; set; }            // today is day 3 ...
    public int? TotalDays { get; set; }           // ... of 5 (null = continue)
    public int Taken { get; set; }
    public int Due { get; set; }

    // the dates shown as columns, e.g. "2026-11-26"
    public List<string> Dates { get; set; } = new List<string>();

    // for each time of day, one state per date:
    //   "y" = taken, "n" = missed, "p" = due today, "u" = upcoming
    public Dictionary<string, List<string>> Cells { get; set; } = new Dictionary<string, List<string>>();
}
