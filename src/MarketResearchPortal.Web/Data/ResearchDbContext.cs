using MarketResearchPortal.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace MarketResearchPortal.Web.Data;

public sealed class ResearchDbContext(DbContextOptions<ResearchDbContext> options) : DbContext(options)
{
    public DbSet<SeniorityLevel> SeniorityLevels => Set<SeniorityLevel>();
    public DbSet<JobRole> JobRoles => Set<JobRole>();
    public DbSet<ResearchDomain> ResearchDomains => Set<ResearchDomain>();
    public DbSet<Questionnaire> Questionnaires => Set<Questionnaire>();
    public DbSet<QuestionnaireRoleTarget> QuestionnaireRoleTargets => Set<QuestionnaireRoleTarget>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionnaireQuestion> QuestionnaireQuestions => Set<QuestionnaireQuestion>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<Participant> Participants => Set<Participant>();
    public DbSet<Response> Responses => Set<Response>();
    public DbSet<Answer> Answers => Set<Answer>();
    public DbSet<InterviewNote> InterviewNotes => Set<InterviewNote>();
    public DbSet<Problem> Problems => Set<Problem>();
    public DbSet<ProblemEvidence> ProblemEvidence => Set<ProblemEvidence>();
    public DbSet<AnalysisResult> AnalysisResults => Set<AnalysisResult>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<SeniorityLevel>(e => { e.ToTable("SeniorityLevels"); e.HasKey(x => x.Code); e.Property(x => x.Code).HasMaxLength(40); e.Property(x => x.Title).HasMaxLength(80).IsRequired(); });
        b.Entity<JobRole>(e => { e.ToTable("JobRoles"); e.HasKey(x => x.Code); e.Property(x => x.Code).HasMaxLength(60); e.Property(x => x.Title).HasMaxLength(120).IsRequired(); e.Property(x => x.GroupCode).HasMaxLength(40).IsRequired(); });
        b.Entity<ResearchDomain>(e => {
            e.ToTable("ResearchDomains"); e.HasKey(x => x.Id); e.Property(x => x.Code).HasMaxLength(60).IsRequired(); e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Title).HasMaxLength(150).IsRequired(); e.Property(x => x.Description).HasMaxLength(500);
            e.HasOne(x => x.Parent).WithMany(x => x.Children).HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Questionnaire>(e => {
            e.ToTable("Questionnaires"); e.HasKey(x => x.Id); e.Property(x => x.Code).HasMaxLength(80).IsRequired(); e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Title).HasMaxLength(180).IsRequired(); e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.CreatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });
        b.Entity<QuestionnaireRoleTarget>(e => {
            e.ToTable("QuestionnaireRoleTargets"); e.HasKey(x => x.Id);
            e.HasOne(x => x.Questionnaire).WithMany(x => x.RoleTargets).HasForeignKey(x => x.QuestionnaireId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.JobRole).WithMany(x => x.QuestionnaireTargets).HasForeignKey(x => x.JobRoleCode).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SeniorityLevel).WithMany(x => x.QuestionnaireTargets).HasForeignKey(x => x.SeniorityCode).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.QuestionnaireId, x.JobRoleCode, x.SeniorityCode }).IsUnique();
        });
        b.Entity<Question>(e => {
            e.ToTable("Questions"); e.HasKey(x => x.Id); e.Property(x => x.Code).HasMaxLength(80).IsRequired(); e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.QuestionText).HasColumnType("longtext").IsRequired(); e.Property(x => x.HelpText).HasMaxLength(500);
            e.Property(x => x.AnswerType).HasConversion<string>().HasMaxLength(20); e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.ResearchObjective).HasMaxLength(500);
            e.HasOne(x => x.Domain).WithMany(x => x.Questions).HasForeignKey(x => x.DomainId).OnDelete(DeleteBehavior.SetNull);
        });
        b.Entity<QuestionnaireQuestion>(e => {
            e.ToTable("QuestionnaireQuestions"); e.HasKey(x => x.Id);
            e.HasOne(x => x.Questionnaire).WithMany(x => x.Questions).HasForeignKey(x => x.QuestionnaireId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Question).WithMany(x => x.Questionnaires).HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.QuestionnaireId, x.QuestionId }).IsUnique();
        });
        b.Entity<QuestionOption>(e => {
            e.ToTable("QuestionOptions"); e.HasKey(x => x.Id); e.Property(x => x.OptionValue).HasMaxLength(120).IsRequired(); e.Property(x => x.OptionLabel).HasMaxLength(180).IsRequired();
            e.HasOne(x => x.Question).WithMany(x => x.Options).HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Participant>(e => {
            e.ToTable("Participants"); e.HasKey(x => x.Id); e.Property(x => x.FullName).HasMaxLength(120).IsRequired(); e.Property(x => x.OrganizationName).HasMaxLength(160);
            e.Property(x => x.Industry).HasMaxLength(120); e.Property(x => x.PublicToken).HasMaxLength(32).IsFixedLength().IsRequired(); e.HasIndex(x => x.PublicToken).IsUnique();
            e.HasOne(x => x.JobRole).WithMany(x => x.Participants).HasForeignKey(x => x.JobRoleCode).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SeniorityLevel).WithMany(x => x.Participants).HasForeignKey(x => x.SeniorityCode).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Response>(e => {
            e.ToTable("Responses"); e.HasKey(x => x.Id); e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(x => x.Participant).WithMany(x => x.Responses).HasForeignKey(x => x.ParticipantId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Questionnaire).WithMany(x => x.Responses).HasForeignKey(x => x.QuestionnaireId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Answer>(e => {
            e.ToTable("Answers"); e.HasKey(x => x.Id); e.Property(x => x.AnswerText).HasColumnType("longtext");
            e.HasOne(x => x.Response).WithMany(x => x.Answers).HasForeignKey(x => x.ResponseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Question).WithMany(x => x.Answers).HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ResponseId, x.QuestionId }).IsUnique();
        });
        b.Entity<InterviewNote>(e => { e.ToTable("InterviewNotes"); e.HasKey(x => x.Id); e.Property(x => x.NoteText).HasColumnType("text").IsRequired(); e.HasOne(x => x.Response).WithMany(x => x.InterviewNotes).HasForeignKey(x => x.ResponseId).OnDelete(DeleteBehavior.Cascade); });
        b.Entity<Problem>(e => {
            e.ToTable("Problems"); e.HasKey(x => x.Id); e.Property(x => x.Title).HasMaxLength(240).IsRequired();
            e.Property(x => x.BuyerSupplierScope).HasConversion<string>().HasMaxLength(20); e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(x => x.Domain).WithMany(x => x.Problems).HasForeignKey(x => x.DomainId).OnDelete(DeleteBehavior.SetNull);
        });
        b.Entity<ProblemEvidence>(e => {
            e.ToTable("ProblemEvidence"); e.HasKey(x => x.Id); e.Property(x => x.EvidenceNote).HasMaxLength(800);
            e.HasOne(x => x.Problem).WithMany(x => x.Evidence).HasForeignKey(x => x.ProblemId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Answer).WithMany().HasForeignKey(x => x.AnswerId).OnDelete(DeleteBehavior.SetNull);
        });
        b.Entity<AnalysisResult>(e => { e.ToTable("AnalysisResults"); e.HasKey(x => x.Id); e.Property(x => x.AnalysisName).HasMaxLength(180).IsRequired(); e.Property(x => x.AnalysisJson).HasColumnType("json"); });
        b.Entity<AuditLog>(e => { e.ToTable("AuditLogs"); e.HasKey(x => x.Id); e.Property(x => x.Actor).HasMaxLength(120); e.Property(x => x.Action).HasMaxLength(120).IsRequired(); e.Property(x => x.EntityName).HasMaxLength(100); e.Property(x => x.EntityId).HasMaxLength(80); });
    }
}
