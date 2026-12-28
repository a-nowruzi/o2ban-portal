namespace O2BAN.Portal.Models;
public class SurveySubmission
{
    public long Id { get; set; }
    public string ResponseCode { get; set; } = Guid.NewGuid().ToString("N");
    public string? OrganizationCode { get; set; }
    public string AnswersJson { get; set; } = "{}";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool ConsentToInterview { get; set; }
}