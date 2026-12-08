using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace CareNexus.Models;

// A patient's star rating (1 to 5) and short comment for a doctor.
// One review per patient per doctor. Writing again just updates the old one.
[BsonIgnoreExtraElements]
public class Review
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string DoctorId { get; set; } = "";
    public string PatientId { get; set; } = "";
    public int Stars { get; set; }                   // 1 to 5
    public string Comment { get; set; } = "";        // optional, max 500 letters
    public string CreatedAt { get; set; } = "";      // "2026-12-08 13:10:00"
    public string UpdatedAt { get; set; } = "";
}

// Average stars of one doctor, used on the doctor cards and the details page
public class DoctorRating
{
    public double Average { get; set; }    // e.g. 4.6
    public int Count { get; set; }         // number of reviews
    public int[] PerStar { get; set; } = new int[6];   // PerStar[5] = how many gave 5 stars ...

    // "4.6"
    public string AverageText()
    {
        return Average.ToString("0.0");
    }

    // width of the gold part of the stars, e.g. 4.6 stars -> "92%"
    public string FillPercent()
    {
        int percent = (int)Math.Round(Average / 5 * 100);
        return percent + "%";
    }

    // width of one bar in the "5 stars / 4 stars ..." chart
    public string BarPercent(int stars)
    {
        if (Count == 0) return "0%";
        int percent = (int)Math.Round(PerStar[stars] * 100.0 / Count);
        return percent + "%";
    }
}
