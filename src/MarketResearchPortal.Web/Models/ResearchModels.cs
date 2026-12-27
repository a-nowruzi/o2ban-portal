namespace MarketResearchPortal.Web.Models;

public sealed class SeniorityLevel
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Participant> Participants { get; set; } = new List<Participant>();
    public ICollection<QuestionnaireRoleTarget> QuestionnaireTargets { get; set; } = new List<QuestionnaireRoleTarget>();
}

public sealed class JobRole
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string GroupCode { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Participant> Participants { get; set; } = new List<Participant>();
    public ICollection<QuestionnaireRoleTarget> QuestionnaireTargets { get; set; } = new List<QuestionnaireRoleTarget>();
}

public sealed class ResearchDomain
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public ResearchDomain? Parent { get; set; }
    public ICollection<ResearchDomain> Children { get; set; } = new List<ResearchDomain>();
    public ICollection<Question> Questions { get; set; } = new List<Question>();
    public ICollection<Problem> Problems { get; set; } = new List<Problem>();
}

public enum QuestionnaireStatus { Draft, Published, Archived }
public enum QuestionStatus { Active, Inactive }
public enum AnswerType { text, single, multiple, number, scale }
public enum ResponseStatus { InProgress, Submitted, Reviewed }
public enum ProblemScope { Buyer, Supplier, Both }
public enum ProblemStatus { Candidate, Validated, Rejected }

public sealed class Questionnaire
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int VersionNo { get; set; } = 1;
    public QuestionnaireStatus Status { get; set; } = QuestionnaireStatus.Draft;
    public int SortOrder { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public ICollection<QuestionnaireRoleTarget> RoleTargets { get; set; } = new List<QuestionnaireRoleTarget>();
    public ICollection<QuestionnaireQuestion> Questions { get; set; } = new List<QuestionnaireQuestion>();
    public ICollection<Response> Responses { get; set; } = new List<Response>();
}

public sealed class QuestionnaireRoleTarget
{
    public long Id { get; set; }
    public int QuestionnaireId { get; set; }
    public string JobRoleCode { get; set; } = "";
    public string? SeniorityCode { get; set; }
    public Questionnaire Questionnaire { get; set; } = null!;
    public JobRole JobRole { get; set; } = null!;
    public SeniorityLevel? SeniorityLevel { get; set; }
}

public sealed class Question
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public int? DomainId { get; set; }
    public string QuestionText { get; set; } = "";
    public string? HelpText { get; set; }
    public AnswerType AnswerType { get; set; } = AnswerType.text;
    public bool IsRequired { get; set; } = true;
    public QuestionStatus Status { get; set; } = QuestionStatus.Active;
    public string? ResearchObjective { get; set; }
    public ResearchDomain? Domain { get; set; }
    public ICollection<QuestionnaireQuestion> Questionnaires { get; set; } = new List<QuestionnaireQuestion>();
    public ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
    public ICollection<Answer> Answers { get; set; } = new List<Answer>();
}

public sealed class QuestionnaireQuestion
{
    public long Id { get; set; }
    public int QuestionnaireId { get; set; }
    public int QuestionId { get; set; }
    public int SortOrder { get; set; }
    public Questionnaire Questionnaire { get; set; } = null!;
    public Question Question { get; set; } = null!;
}

public sealed class QuestionOption
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public string OptionValue { get; set; } = "";
    public string OptionLabel { get; set; } = "";
    public int SortOrder { get; set; }
    public Question Question { get; set; } = null!;
}

public sealed class Participant
{
    public long Id { get; set; }
    public string FullName { get; set; } = "";
    public string? OrganizationName { get; set; }
    public string JobRoleCode { get; set; } = "";
    public string SeniorityCode { get; set; } = "";
    public string? Industry { get; set; }
    public DateTime ConsentAtUtc { get; set; }
    public string PublicToken { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public JobRole JobRole { get; set; } = null!;
    public SeniorityLevel SeniorityLevel { get; set; } = null!;
    public ICollection<Response> Responses { get; set; } = new List<Response>();
}

public sealed class Response
{
    public long Id { get; set; }
    public long ParticipantId { get; set; }
    public int QuestionnaireId { get; set; }
    public ResponseStatus Status { get; set; } = ResponseStatus.InProgress;
    public DateTime StartedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public Participant Participant { get; set; } = null!;
    public Questionnaire Questionnaire { get; set; } = null!;
    public ICollection<Answer> Answers { get; set; } = new List<Answer>();
    public ICollection<InterviewNote> InterviewNotes { get; set; } = new List<InterviewNote>();
}

public sealed class Answer
{
    public long Id { get; set; }
    public long ResponseId { get; set; }
    public int QuestionId { get; set; }
    public string? AnswerText { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Response Response { get; set; } = null!;
    public Question Question { get; set; } = null!;
}

public sealed class InterviewNote
{
    public long Id { get; set; }
    public long ResponseId { get; set; }
    public string NoteText { get; set; } = "";
    public bool IsPrivate { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public Response Response { get; set; } = null!;
}

public sealed class Problem
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int? DomainId { get; set; }
    public ProblemScope BuyerSupplierScope { get; set; } = ProblemScope.Both;
    public byte? FrequencyScore { get; set; }
    public byte? ImpactScore { get; set; }
    public byte? CostScore { get; set; }
    public byte? SolutionFitScore { get; set; }
    public ProblemStatus Status { get; set; } = ProblemStatus.Candidate;
    public ResearchDomain? Domain { get; set; }
    public ICollection<ProblemEvidence> Evidence { get; set; } = new List<ProblemEvidence>();
}

public sealed class ProblemEvidence
{
    public long Id { get; set; }
    public long ProblemId { get; set; }
    public long? AnswerId { get; set; }
    public string? EvidenceNote { get; set; }
    public Problem Problem { get; set; } = null!;
    public Answer? Answer { get; set; }
}

public sealed class AnalysisResult
{
    public long Id { get; set; }
    public string AnalysisName { get; set; } = "";
    public string? AnalysisJson { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class AuditLog
{
    public long Id { get; set; }
    public string? Actor { get; set; }
    public string Action { get; set; } = "";
    public string? EntityName { get; set; }
    public string? EntityId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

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
    public string? HelpText { get; set; }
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
