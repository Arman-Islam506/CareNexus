using System.Security.Claims;
using CareNexus.Models;
using CareNexus.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace CareNexus.Controllers;

// Only logged-in doctors can open these pages
[Authorize(Roles = Roles.Doctor)]
public class DoctorController : Controller
{
    private readonly Db _db;
    private readonly QueueService _queue;
    private readonly MedicineTracker _tracker;
    private readonly InsightsService _insights;

    public DoctorController(Db db, QueueService queue, MedicineTracker tracker, InsightsService insights)
    {
        _db = db;
        _queue = queue;
        _tracker = tracker;
        _insights = insights;
    }

    // the logged-in doctor's Id
    private string MyId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    }

    // ===================== TODAY'S PATIENTS =====================

    // /Doctor  or  /Doctor?date=2026-11-16&chamberId=...
    public IActionResult Index(string? chamberId, string? date)
    {
        string myId = MyId();
        string today = Clock.Today();

        // which day to show (today if no date or a wrong date)
        string day = today;
        if (Clock.IsDate(date)) day = date!;

        Chamber? chamber = _queue.PickChamber(myId, chamberId, day);
        ViewBag.Chamber = chamber;
        ViewBag.Chambers = _queue.ChambersOn(myId, day);
        ViewBag.Date = day;
        ViewBag.Upcoming = _queue.UpcomingDays(myId);
        ViewBag.TodayTotal = _queue.CollectionFor(myId, today);

        List<QueueRow> rows = new List<QueueRow>();
        if (chamber != null)
        {
            rows = _queue.BuildQueue(chamber, day);
        }
        return View(rows);
    }

    // ===================== PRESCRIPTION =====================

    [HttpGet]
    public IActionResult Prescription(string serialId)
    {
        Serial? serial = _db.GetSerial(serialId);
        if (serial == null || serial.DoctorId != MyId())
        {
            TempData["Error"] = "Serial not found.";
            return RedirectToAction("Index");
        }

        // load the old prescription if it exists, else start an empty one
        Prescription? prescription = _db.Prescriptions.Find(p => p.SerialId == serial.Id).FirstOrDefault();
        if (prescription == null)
        {
            prescription = new Prescription();
            prescription.SerialId = serial.Id!;
        }

        string patientId = serial.PatientId;
        string myId = MyId();

        ViewBag.Serial = serial;
        ViewBag.Patient = _db.GetUser(patientId);
        ViewBag.PreviousVisits = _db.Serials.CountDocuments(s => s.PatientId == patientId && s.DoctorId == myId
                                                              && s.Status == SerialStatus.Done);
        ViewBag.LatestReport = _db.LatestReportOf(patientId);   // the patient's last report check (or null)

        // NEW: how well the patient took the medicines of my LAST prescription
        string thisSerialId = serial.Id!;
        List<Prescription> older = _db.Prescriptions.Find(p => p.PatientId == patientId && p.DoctorId == myId
                                                            && p.SerialId != thisSerialId).ToList();
        Prescription? last = older.Where(p => p.Items.Count > 0).OrderByDescending(p => p.CreatedAt).FirstOrDefault();
        ViewBag.LastPrescription = last;
        ViewBag.LastScore = last != null ? _tracker.ScoreOf(last) : null;

        // NEW: medicine names I used before (suggested while typing)
        List<Prescription> mine = _db.Prescriptions.Find(p => p.DoctorId == myId).ToList();
        List<string> names = new List<string>();
        foreach (Prescription p in mine)
        {
            foreach (MedicineItem item in p.Items)
            {
                if (item.Name != "" && !names.Contains(item.Name)) names.Add(item.Name);
            }
        }
        names.Sort();
        ViewBag.MedicineNames = names;

        // an OLD prescription (before v21) has only text lines:
        // put each line in a row, so the doctor only has to set the doses
        ViewBag.IsOldStyle = false;
        if (prescription.Items.Count == 0 && prescription.Medicines.Trim() != "")
        {
            ViewBag.IsOldStyle = true;
            foreach (string line in prescription.Medicines.Split('\n'))
            {
                if (line.Trim() == "") continue;
                MedicineItem oldRow = new MedicineItem();
                oldRow.Name = line.Trim();
                prescription.Items.Add(oldRow);
            }
        }

        // a new prescription starts with 3 empty medicine rows
        if (prescription.Items.Count == 0)
        {
            for (int i = 0; i < 3; i++) prescription.Items.Add(new MedicineItem());
        }

        return View(prescription);
    }

    // safe way to read box number "i" of a form list (null or missing -> "")
    private static string At(string?[] values, int i)
    {
        if (i >= values.Length) return "";
        string? value = values[i];
        if (value == null) return "";
        return value.Trim();
    }

    // clean a dose box: "" -> "0", "1/2" or ".5" -> "½"
    private static string CleanDose(string text)
    {
        text = text.Trim();
        if (text == "") return "0";
        if (text == "1/2" || text == ".5" || text == "0.5") return "½";
        return text;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Prescription(string serialId, string diagnosis,
                                      string? advice, string? diet, string? followUp, string? followUpDate)
    {
        // the medicine rows: every row has boxes with the same names,
        // so the form sends lists. We read them straight from the form,
        // so empty boxes keep their place (row 1, row 2, row 3 ...).
        string?[] medName = Request.Form["medName"].ToArray();
        string?[] morning = Request.Form["morning"].ToArray();
        string?[] noon = Request.Form["noon"].ToArray();
        string?[] night = Request.Form["night"].ToArray();
        string?[] duration = Request.Form["duration"].ToArray();
        string?[] unit = Request.Form["unit"].ToArray();
        string?[] when = Request.Form["when"].ToArray();

        Serial? serial = _db.GetSerial(serialId);
        if (serial == null || serial.DoctorId != MyId())
        {
            TempData["Error"] = "Serial not found.";
            return RedirectToAction("Index");
        }

        // ---- read the medicine rows (empty rows are skipped) ----
        List<MedicineItem> items = new List<MedicineItem>();
        int rowCount = medName.Length;
        for (int i = 0; i < rowCount; i++)
        {
            string name = At(medName, i);
            if (name == "") continue;

            MedicineItem item = new MedicineItem();
            item.Name = name;
            item.Morning = CleanDose(At(morning, i));
            item.Noon = CleanDose(At(noon, i));
            item.Night = CleanDose(At(night, i));

            int days;
            int.TryParse(At(duration, i), out days);
            item.Duration = days;

            string u = At(unit, i);
            if (u != "days" && u != "weeks" && u != "months" && u != "continue") u = "days";
            item.Unit = u;

            string w = At(when, i);
            if (w != "After meal" && w != "Before meal") w = "—";
            item.When = w;

            items.Add(item);
        }

        if (string.IsNullOrWhiteSpace(diagnosis) || items.Count == 0)
        {
            TempData["Error"] = "Diagnosis and at least one medicine are required.";
            return RedirectToAction("Prescription", new { serialId });
        }

        Prescription? prescription = _db.Prescriptions.Find(p => p.SerialId == serial.Id).FirstOrDefault();
        bool isNew = prescription == null;

        if (prescription == null)
        {
            prescription = new Prescription();
            prescription.SerialId = serial.Id!;
            prescription.PatientId = serial.PatientId;
            prescription.DoctorId = serial.DoctorId;
            prescription.CreatedAt = Clock.NowText();
        }

        prescription.Diagnosis = diagnosis.Trim();
        prescription.Items = items;

        // also save the medicines as text lines (old pages + print use it)
        List<string> lines = new List<string>();
        foreach (MedicineItem item in items) lines.Add(item.ToLine());
        prescription.Medicines = string.Join("\n", lines);

        prescription.Advice = (advice ?? "").Trim();
        prescription.Diet = (diet ?? "").Trim();
        prescription.FollowUp = (followUp ?? "").Trim();
        prescription.FollowUpDate = Clock.IsDate(followUpDate) ? followUpDate! : "";

        if (isNew)
        {
            _db.Prescriptions.InsertOne(prescription);
        }
        else
        {
            _db.Prescriptions.ReplaceOne(p => p.Id == prescription.Id, prescription);
        }

        TempData["Success"] = "Prescription saved. The patient can see it now.";
        return RedirectToAction("Index", new { chamberId = serial.ChamberId, date = serial.Date });
    }

    // ===================== PATIENT HISTORY =====================

    // all serials with this doctor, search by patient ID, name, phone or email
    public IActionResult PatientHistory(string? search, string? from, string? to)
    {
        string myId = MyId();
        List<Serial> serials = _db.Serials.Find(s => s.DoctorId == myId).ToList();
        serials = serials.OrderByDescending(s => s.Date).ThenBy(s => s.SerialNo).ToList();

        List<QueueRow> rows = new List<QueueRow>();
        foreach (Serial s in serials)
        {
            // NEW: date filter (dates are saved like "2026-11-15", so we can compare the text)
            if (Clock.IsDate(from) && string.Compare(s.Date, from) < 0) continue;
            if (Clock.IsDate(to) && string.Compare(s.Date, to) > 0) continue;

            User? patient = _db.GetUser(s.PatientId);
            if (patient == null) continue;

            // search filter
            if (!string.IsNullOrWhiteSpace(search))
            {
                string text = search.Trim().ToLower();
                bool match = patient.LoginId == text
                          || patient.Name.ToLower().Contains(text)
                          || patient.Phone.Contains(text)
                          || patient.Email.ToLower().Contains(text);
                if (!match) continue;
            }

            QueueRow row = new QueueRow();
            row.Serial = s;
            row.PatientName = patient.Name;
            row.PatientLoginId = patient.LoginId;
            row.PatientPhone = patient.Phone;
            row.HasPrescription = _db.Prescriptions.CountDocuments(p => p.SerialId == s.Id) > 0;
            rows.Add(row);
        }

        ViewBag.Search = search;
        ViewBag.From = Clock.IsDate(from) ? from : null;
        ViewBag.To = Clock.IsDate(to) ? to : null;
        return View(rows);
    }

    // ===================== FOLLOW-UPS (NEW v21) =====================

    // /Doctor/FollowUps?date=2026-12-03
    // patients I asked to come back on that day + did they book a serial?
    public IActionResult FollowUps(string? date)
    {
        string myId = MyId();
        string today = Clock.Today();
        string day = Clock.IsDate(date) ? date! : today;

        List<Prescription> mine = _db.Prescriptions.Find(p => p.DoctorId == myId && p.FollowUpDate != "").ToList();

        // the 7 day buttons (today + 6 days) with how many are due
        List<Option> dayButtons = new List<Option>();
        for (int i = 0; i < 7; i++)
        {
            string d = Clock.DateText(Clock.Now().Date.AddDays(i));
            int count = mine.Count(p => p.FollowUpDate == d);
            dayButtons.Add(new Option { Value = d, Text = count.ToString() });
        }
        ViewBag.DayButtons = dayButtons;
        ViewBag.Date = day;

        // the rows for the chosen day
        List<FollowUpRow> rows = new List<FollowUpRow>();
        foreach (Prescription p in mine.Where(x => x.FollowUpDate == day))
        {
            User? patient = _db.GetUser(p.PatientId);
            if (patient == null) continue;

            Serial? visit = _db.GetSerial(p.SerialId);
            string visitDate = visit != null ? visit.Date : p.DayText();

            FollowUpRow row = new FollowUpRow();
            row.Prescription = p;
            row.PatientName = patient.Name;
            row.PatientLoginId = patient.LoginId;
            row.PatientPhone = patient.Phone;
            row.VisitDate = visitDate;

            // a serial with me AFTER that visit (not absent) = booked
            string patientId = p.PatientId;
            List<Serial> later = _db.Serials.Find(s => s.PatientId == patientId && s.DoctorId == myId).ToList();
            Serial? next = later.Where(s => string.Compare(s.Date, visitDate) > 0 && s.Status != SerialStatus.Absent)
                                .OrderBy(s => s.Date).ThenBy(s => s.SlotTime).FirstOrDefault();
            if (next != null)
            {
                row.Booked = true;
                row.BookedText = "Serial #" + next.SerialNo + " · " + Clock.NiceDate(next.Date) + " · " + Clock.AmPm(next.SlotTime);
                if (next.Status == SerialStatus.Done) row.BookedText = "Visited " + Clock.NiceDate(next.Date);
            }

            if (p.Items.Count > 0) row.MedicinePercent = _tracker.ScoreOf(p).Percent();
            rows.Add(row);
        }

        rows = rows.OrderBy(r => r.Booked).ThenBy(r => r.PatientName).ToList();   // not booked first
        return View(rows);
    }

    // ===================== MY INSIGHTS (NEW v21) =====================

    // /Doctor/Insights?month=2026-11
    public IActionResult Insights(string? month)
    {
        InsightsData data = _insights.Build(MyId(), month);
        ViewBag.Today = Clock.Today();
        return View(data);
    }

    // add an income or expense typed by the doctor
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult AddMoney(string kind, string type, string amount, string date, string? note, string? month)
    {
        int taka;
        bool amountOk = int.TryParse(amount, out taka) && taka > 0;

        if (!amountOk)
        {
            TempData["Error"] = "Please type an amount (Taka) bigger than 0.";
        }
        else if (!Clock.IsDate(date))
        {
            TempData["Error"] = "Please pick a date.";
        }
        else
        {
            MoneyEntry entry = new MoneyEntry();
            entry.DoctorId = MyId();
            entry.Kind = kind == "Income" ? "Income" : "Expense";
            entry.Type = string.IsNullOrWhiteSpace(type) ? "Other" : type.Trim();
            entry.Amount = taka;
            entry.Date = date;
            entry.Note = (note ?? "").Trim();
            entry.CreatedAt = Clock.NowText();
            _db.MoneyEntries.InsertOne(entry);

            TempData["Success"] = entry.Kind + " of " + Clock.Taka(taka) + " added.";
            month = date.Substring(0, 7);   // show the month of this entry
        }

        return RedirectToAction("Insights", new { month });
    }

    // delete one of MY entries
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteMoney(string id, string? month)
    {
        string myId = MyId();
        if (Db.IsValidId(id))
        {
            _db.MoneyEntries.DeleteOne(e => e.Id == id && e.DoctorId == myId);
            TempData["Success"] = "Entry deleted.";
        }
        return RedirectToAction("Insights", new { month });
    }

    // ===================== CHAMBER SCHEDULE =====================

    public IActionResult Schedule()
    {
        List<Chamber> chambers = _db.ChambersOf(MyId());
        return View(chambers);
    }

    // ===================== PATIENT'S REPORT CHECK =====================

    // the doctor can open a saved report check of HIS OWN patient (read-only, printable)
    public IActionResult PatientReport(string id)
    {
        ReportCheck? check = _db.GetReportCheck(id);
        if (check == null)
        {
            TempData["Error"] = "Report not found.";
            return RedirectToAction("Index");
        }

        // only if this patient has at least one serial with me
        string myId = MyId();
        string patientId = check.PatientId;
        bool isMyPatient = _db.Serials.CountDocuments(s => s.PatientId == patientId && s.DoctorId == myId) > 0;
        if (!isMyPatient)
        {
            TempData["Error"] = "This is not your patient.";
            return RedirectToAction("Index");
        }

        return View(check);
    }
}
