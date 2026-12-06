using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace CareNexus.Models;

// Extra income or expense the doctor types in himself (My Insights page).
// Fees collected by the assistant are counted automatically, they are not saved here.
[BsonIgnoreExtraElements]
public class MoneyEntry
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string DoctorId { get; set; } = "";
    public string Kind { get; set; } = "Expense";    // "Expense" or "Income"
    public string Type { get; set; } = "";           // e.g. "Assistant payment", "Home visit"
    public int Amount { get; set; }                  // Taka
    public string Date { get; set; } = "";           // "2026-11-30"
    public string Note { get; set; } = "";
    public string CreatedAt { get; set; } = "";

    // the choices in the "Type" dropdown
    public static readonly string[] ExpenseTypes = { "Assistant payment", "Chamber rent", "Travel", "Equipment", "Other" };
    public static readonly string[] IncomeTypes = { "Home visit", "Online consultation", "Other" };
}
