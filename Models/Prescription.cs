using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace CareNexus.Models;

// A prescription written by the doctor for one serial.
// The patient can see and print it.
[BsonIgnoreExtraElements]
public class Prescription
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string SerialId { get; set; } = "";
    public string PatientId { get; set; } = "";
    public string DoctorId { get; set; } = "";
    public string CreatedAt { get; set; } = "";      // "2026-11-15 10:05:00"

    public string Diagnosis { get; set; } = "";

    // NEW (v21): medicines as rows (name + morning/noon/night + days).
    // Reminders and the medicine tracker read these rows.
    public List<MedicineItem> Items { get; set; } = new List<MedicineItem>();

    // OLD: medicines as text, one per line.
    // Old prescriptions only have this. New ones fill it too (made from the rows),
    // so every old page that shows "Medicines" still works.
    public string Medicines { get; set; } = "";

    public string Advice { get; set; } = "";
    public string Diet { get; set; } = "";           // NEW: food / diet advice
    public string FollowUp { get; set; } = "";       // follow-up note, e.g. "Bring CBC report"
    public string FollowUpDate { get; set; } = "";   // NEW: "2026-12-03" (empty = no follow-up)

    // the day the prescription was written: "2026-11-15"
    public string DayText()
    {
        if (CreatedAt.Length < 10) return "";
        return CreatedAt.Substring(0, 10);
    }
}

// One medicine row of a prescription.
// Example: Tab. Napa 500 mg | 1 | 1 | 1 | 5 days | After meal
[BsonIgnoreExtraElements]
public class MedicineItem
{
    public string Name { get; set; } = "";
    public string Morning { get; set; } = "0";       // "0" = skip, "1" = one, "½" = half, "2" = two
    public string Noon { get; set; } = "0";
    public string Night { get; set; } = "0";
    public int Duration { get; set; }                // 5
    public string Unit { get; set; } = "days";       // days / weeks / months / continue
    public string When { get; set; } = "After meal"; // After meal / Before meal / —

    // the 3 times of day, in order
    public static readonly string[] SlotNames = { "Morning", "Noon", "Night" };

    // the dose for one time of day, e.g. Dose("Night") -> "1"
    public string Dose(string slot)
    {
        if (slot == "Morning") return Morning;
        if (slot == "Noon") return Noon;
        if (slot == "Night") return Night;
        return "0";
    }

    // must the patient take something at this time of day?
    public bool HasSlot(string slot)
    {
        string dose = Dose(slot).Trim();
        return dose != "" && dose != "0";
    }

    // the times of day this medicine is taken, e.g. ["Morning", "Night"]
    public List<string> Slots()
    {
        List<string> list = new List<string>();
        foreach (string slot in SlotNames)
        {
            if (HasSlot(slot)) list.Add(slot);
        }
        return list;
    }

    // "1+0+1"
    public string DoseText()
    {
        return Morning + "+" + Noon + "+" + Night;
    }

    // how many days the course lasts (null = "continue", no end)
    public int? TotalDays()
    {
        if (Unit == "continue") return null;
        if (Duration < 1) return null;
        if (Unit == "weeks") return Duration * 7;
        if (Unit == "months") return Duration * 30;
        return Duration;
    }

    // "5 days", "2 weeks", "Continue"
    public string DurationText()
    {
        if (Unit == "continue" || Duration < 1) return "Continue";
        string unit = Unit;
        if (Duration == 1) unit = unit.TrimEnd('s');     // "1 day", "1 week"
        return Duration + " " + unit;
    }

    // one line of text, used for the old "Medicines" field:
    // "Tab. Napa 500 mg — 1+1+1, After meal, 5 days"
    public string ToLine()
    {
        string line = Name + " — " + DoseText();
        if (When != "" && When != "—") line = line + ", " + When;
        line = line + ", " + DurationText();
        return line;
    }
}
