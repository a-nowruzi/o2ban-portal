public sealed class JobRoleOption
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
}

public sealed class QuestionnaireSummary
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
}

public sealed class QuestionItem
{
    public int Id { get; set; }
    public string QuestionText { get; set; } = "";
    public string AnswerType { get; set; } = "text";
    public bool IsRequired { get; set; }
}
public sealed class ParticipantForm
{
    public string FullName { get; set; } = "";
    public string? Organization { get; set; }
    public string Role { get; set; } = "";
    public string Seniority { get; set; } = "";
    public string? Industry { get; set; }
    public bool Consent { get; set; }
}
