using System;
using System.Collections.Generic;
using System.Linq;
using NativeApp.Models;
using NativeApp.Services;
using Xunit;

namespace NativeApp.Tests;

public class CoreLogicTests
{
    private readonly ClashDetector _clashDetector = new();
    private readonly CsvParserService _csvParserService = new();
    private readonly AutoSchedulerService _autoSchedulerService = new();

    private TimetableProject CreateSampleProject()
    {
        return new TimetableProject
        {
            Meta = new ProjectMeta { SchoolName = "Test School", AcademicYear = "2026" },
            Cycle = new CycleConfig
            {
                Type = CycleType.OneWeek,
                DaysPerWeek = 5,
                DayNames = new List<string> { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" },
                Periods = new List<PeriodSlot>
                {
                    new PeriodSlot { Id = 1, Name = "P1", StartTime = "09:00", EndTime = "10:00" },
                    new PeriodSlot { Id = 2, Name = "P2", StartTime = "10:00", EndTime = "11:00" }
                }
            },
            Teachers = new List<Teacher>
            {
                new Teacher { Id = "T1", Code = "JDO", Name = "John Doe", Qualifications = new List<TeacherSubjectQualification> { new TeacherSubjectQualification { SubjectId = "S1", Proficiency = ProficiencyLevel.Primary } }, MaxPeriodsPerDay = 5, MaxPeriodsPerWeek = 20 }
            },
            Rooms = new List<Room>
            {
                new Room { Id = "R1", Code = "LAB1", Name = "Science Lab 1", Capacity = 30, Tags = new List<RoomType> { RoomType.ScienceLab } }
            },
            Subjects = new List<Subject>
            {
                new Subject { Id = "S1", Code = "SCI", Name = "Science", Department = "Science", Color = "#3B82F6", RequiredRoomTag = RoomType.ScienceLab }
            },
            ClassGroups = new List<ClassGroup>
            {
                new ClassGroup { Id = "C1", YearGroup = "Year 7", Name = "7A", StudentCount = 25 },
                new ClassGroup { Id = "C2", YearGroup = "Year 7", Name = "7B", StudentCount = 25 }
            },
            CurriculumRequirements = new List<CurriculumRequirement>
            {
                new CurriculumRequirement { Id = "CR1", ClassGroupId = "C1", SubjectId = "S1", PeriodsPerWeek = 1 },
                new CurriculumRequirement { Id = "CR2", ClassGroupId = "C2", SubjectId = "S1", PeriodsPerWeek = 1 }
            },
            Assignments = new List<LessonAssignment>()
        };
    }

    [Fact]
    public void TestTeacherDoubleBooking_DetectsHardClash()
    {
        var project = CreateSampleProject();
        project.Assignments.Add(new LessonAssignment { Id = "A1", SubjectId = "S1", TeacherId = "T1", ClassGroupId = "C1", RoomId = "R1", DayId = 0, PeriodId = 1 });
        project.Assignments.Add(new LessonAssignment { Id = "A2", SubjectId = "S1", TeacherId = "T1", ClassGroupId = "C2", RoomId = "R1", DayId = 0, PeriodId = 1 });

        var clashes = _clashDetector.DetectClashes(project);
        Assert.Contains(clashes, c => c.Type == ClashType.TEACHER_DOUBLE_BOOKED && c.Severity == ClashSeverity.HARD);
    }

    [Fact]
    public void TestAutoScheduler_DoesNotDoubleBookMultipleClasses()
    {
        var project = CreateSampleProject();
        var (updatedProject, result) = _autoSchedulerService.RunAutoSchedule(project);

        Assert.True(result.AssignmentsCreated >= 2);
        var clashes = _clashDetector.DetectClashes(updatedProject);
        Assert.DoesNotContain(clashes, c => c.Severity == ClashSeverity.HARD);
    }

    [Fact]
    public void TestCsvParser_ParsesValidCsvRows()
    {
        string csvText = "Code,Name,Department\nT1,John Doe,Science\nT2,Jane Smith,Maths";
        var parsed = _csvParserService.ParseCsvText(csvText);

        Assert.Empty(parsed.Errors);
        Assert.Equal(2, parsed.Rows.Count);
        Assert.Equal("Code", parsed.Headers[0]);
    }
}
