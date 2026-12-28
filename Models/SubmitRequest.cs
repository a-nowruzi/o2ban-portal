namespace O2BAN.Portal.Models;
public sealed class SubmitRequest
{
    public Dictionary<string, System.Text.Json.JsonElement> Answers { get; set; } = new();
    public string? OrganizationCode { get; set; }
}