using PulseMvc.Models.Attributes;

namespace PulseMvc.Models;

[DbTable("Problems")]
public class Problem
{
    [DbKey]
    public string Id { get; set; } = "rep-" + Guid.NewGuid().ToString("N")[..6];
    public string UserId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "Health and wellbeing";
    public string Domain { get; set; } = "health"; // health, mind, study, finance, everyday
    public string Feeling { get; set; } = "Good"; // Low, Off, Okay, Good, Great
    public int Score { get; set; } = 8;
    public string TimeLabel { get; set; } = "Morning check-in";
    public string Tag { get; set; } = "Good";
    public string Status { get; set; } = "active"; // active, progress, resolved
    public string Impact { get; set; } = "Medium"; // High, Medium, Low
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd");
    public string UpdatedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd");

    [DbIgnore]
    public List<ProblemOccurrence> Occurrences { get; set; } = new();
    [DbIgnore]
    public List<ProblemTriedSolution> TriedSolutions { get; set; } = new();
}
