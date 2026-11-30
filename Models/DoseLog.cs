using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace CareNexus.Models;

// One dose the patient marked as "taken" (My Medicines).
// Example: patient 104 took "Tab. Napa 500 mg" on 2026-11-30 at Night.
// If there is no record for a past dose, that dose was missed.
[BsonIgnoreExtraElements]
public class DoseLog
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string PatientId { get; set; } = "";
    public string PrescriptionId { get; set; } = "";
    public int ItemIndex { get; set; }               // which medicine row (0 = first)
    public string MedicineName { get; set; } = "";
    public string Date { get; set; } = "";           // "2026-11-30"
    public string Slot { get; set; } = "";           // Morning / Noon / Night
    public string TakenAt { get; set; } = "";        // "2026-11-30 21:05:00"
}
