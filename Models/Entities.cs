using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NativeApp.Models;

public record Room
{
    public string Id { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int Capacity { get; init; }

    public List<RoomType> Tags { get; init; } = new();
    public bool IsAvailable { get; init; }
}

public record TeacherUnavailability
{
    public int DayId { get; init; }
    public int PeriodId { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public WeekCycleOption WeekCycle { get; init; }
}

public record TeacherSubjectQualification
{
    public string SubjectId { get; init; } = string.Empty;
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ProficiencyLevel Proficiency { get; init; }
}

public record Teacher
{
    public string Id { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Email { get; init; }
    public List<TeacherSubjectQualification> Qualifications { get; init; } = new();
    public int MaxPeriodsPerDay { get; init; }
    public int MaxPeriodsPerWeek { get; init; }
    public int TargetPpaPeriods { get; init; }
    public List<TeacherUnavailability> Unavailability { get; init; } = new();
    public bool IsPartTime { get; init; }
}

public record Subject
{
    public string Id { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Department { get; init; }
    public string Color { get; init; } = string.Empty;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PatternTexture PatternTexture { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public RoomType? RequiredRoomTag { get; init; }
}

public record ClassGroup
{
    public string Id { get; init; } = string.Empty;
    public string YearGroup { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int StudentCount { get; init; }
    public string? HomeRoomId { get; init; }
}

public record PeriodSlot
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string StartTime { get; init; } = string.Empty;
    public string EndTime { get; init; } = string.Empty;
    public bool IsBreakOrLunch { get; init; }
}

public record CycleConfig
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public CycleType Type { get; init; }
    public int DaysPerWeek { get; init; } = 5;
    public List<string> DayNames { get; init; } = new();
    public List<PeriodSlot> Periods { get; init; } = new();
}

public record LessonAssignment
{
    public string Id { get; init; } = string.Empty;
    public string SubjectId { get; init; } = string.Empty;
    public string TeacherId { get; init; } = string.Empty;
    public string ClassGroupId { get; init; } = string.Empty;
    public string? RoomId { get; init; }
    public int DayId { get; init; }
    public int PeriodId { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public WeekCycleOption WeekCycle { get; init; }
    public bool? IsLocked { get; init; }
}

public record ProjectMeta
{
    public string Id { get; init; } = string.Empty;
    public string SchoolName { get; init; } = string.Empty;
    public string AcademicYear { get; init; } = string.Empty;
    public int Version { get; init; }
    public string CreatedAt { get; init; } = string.Empty;
    public string UpdatedAt { get; init; } = string.Empty;
}

public record CurriculumRequirement
{
    public string Id { get; init; } = Guid.NewGuid().ToString();
    public string ClassGroupId { get; init; } = string.Empty;
    public string SubjectId { get; init; } = string.Empty;
    public int PeriodsPerWeek { get; init; } = 1;
    public string? PreferredTeacherId { get; init; }
}

public record TimetableProject
{
    public ProjectMeta Meta { get; init; } = new();
    public CycleConfig Cycle { get; init; } = new();
    public List<Subject> Subjects { get; init; } = new();
    public List<Room> Rooms { get; init; } = new();
    public List<Teacher> Teachers { get; init; } = new();
    public List<ClassGroup> ClassGroups { get; init; } = new();
    public List<CurriculumRequirement> CurriculumRequirements { get; init; } = new();
    public List<LessonAssignment> Assignments { get; init; } = new();
}

public record ClashIssue
{
    public string Id { get; init; } = string.Empty;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ClashSeverity Severity { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ClashType Type { get; init; }
    public string Message { get; init; } = string.Empty;
    public List<string> AssignmentIds { get; init; } = new();
    public int? DayId { get; init; }
    public int? PeriodId { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public WeekCycleOption WeekCycle { get; init; }
    public string? EntityName { get; init; }
}

public record ProjectSnapshot
{
    public string Id { get; init; } = string.Empty;
    public string Timestamp { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public TimetableProject Project { get; init; } = new();
}

public class CsvImportResult
{
    public List<Teacher>? Teachers { get; set; }
    public List<Room>? Rooms { get; set; }
    public List<Subject>? Subjects { get; set; }
    public List<ClassGroup>? ClassGroups { get; set; }
}

public record CsvColumnMapping
{
    public string CsvHeader { get; init; } = string.Empty;
    public string TargetField { get; init; } = string.Empty;
}

public record CsvValidationIssue
{
    public int Row { get; init; }
    public string Field { get; init; } = string.Empty;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public IssueSeverity Severity { get; init; }
    public string Message { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
}

// Strongly-Typed DGV Row View Models
public class ClashRowViewModel
{
    public string Severity { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Entity { get; set; } = string.Empty;
    public string Day { get; set; } = string.Empty;
    public string Period { get; set; } = string.Empty;
    public ClashIssue RawClash { get; set; } = null!;
}

public class TeacherRowViewModel
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Qualifications { get; set; } = string.Empty;
    public int MaxPeriodsPerDay { get; set; }
    public int MaxPeriodsPerWeek { get; set; }
    public int TargetPpaPeriods { get; set; }
    public Teacher RawTeacher { get; set; } = null!;
}

public class RoomRowViewModel
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string SpecialistCapabilities { get; set; } = string.Empty;
    public Room RawRoom { get; set; } = null!;
}

public class SubjectRowViewModel
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string RequiredRoomTag { get; set; } = string.Empty;
    public Subject RawSubject { get; set; } = null!;
}

public class ClassRowViewModel
{
    public string YearGroup { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int StudentCount { get; set; }
    public ClassGroup RawClassGroup { get; set; } = null!;
}

public class SnapshotRowViewModel
{
    public string DisplayText { get; set; } = string.Empty;
    public ProjectSnapshot Snapshot { get; set; } = null!;
}
