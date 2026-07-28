using System;
using System.Collections.Generic;
using System.Linq;
using NativeApp.Models;

namespace NativeApp.Services;

public class AutoSchedulerResult
{
    public int AssignmentsCreated { get; set; }
    public int WarningsEncountered { get; set; }
    public List<string> LogMessages { get; set; } = new();
}

public class AutoSchedulerService
{
    private readonly ClashDetector _clashDetector = new();

    public (TimetableProject UpdatedProject, AutoSchedulerResult Result) RunAutoSchedule(TimetableProject project)
    {
        var result = new AutoSchedulerResult();
        // Keep locked assignments intact, allow un-locked or new assignments to accumulate
        var currentAssignments = new List<LessonAssignment>(project.Assignments);

        var days = project.Cycle.DayNames;
        var periods = project.Cycle.Periods.Where(p => !p.IsBreakOrLunch).ToList();

        if (!project.Teachers.Any() || !project.Subjects.Any() || !project.ClassGroups.Any() || !periods.Any())
        {
            result.LogMessages.Add("Auto-scheduler requires at least 1 Teacher, 1 Subject, 1 Class Group, and 1 active Period.");
            return (project, result);
        }

        // Build list of Curriculum Requirements: use project.CurriculumRequirements if present, else build 1 period per (class, subject)
        var requirements = new List<CurriculumRequirement>(project.CurriculumRequirements);
        if (!requirements.Any())
        {
            foreach (var c in project.ClassGroups)
            {
                foreach (var s in project.Subjects)
                {
                    requirements.Add(new CurriculumRequirement
                    {
                        ClassGroupId = c.Id,
                        SubjectId = s.Id,
                        PeriodsPerWeek = 2
                    });
                }
            }
        }

        var unplacedLessons = new List<string>();

        // We need to place lessons one by one, and if we can't place it, backtrack
        // Since backtracking can be complex, we will implement a basic depth-first search approach here
        // for placing remaining lessons.
        var lessonsToPlace = new List<(CurriculumRequirement Req, ClassGroup Cls, Subject Subj)>();

        foreach (var req in requirements)
        {
            var cls = project.ClassGroups.FirstOrDefault(c => c.Id == req.ClassGroupId);
            var subject = project.Subjects.FirstOrDefault(s => s.Id == req.SubjectId);
            if (cls == null || subject == null) continue;

            int currentCount = currentAssignments.Count(a => a.ClassGroupId == cls.Id && a.SubjectId == subject.Id);
            int needed = req.PeriodsPerWeek - currentCount;

            for (int k = 0; k < needed; k++)
            {
                lessonsToPlace.Add((req, cls, subject));
            }
        }

        bool Solve(int index)
        {
            if (index >= lessonsToPlace.Count)
                return true; // All placed!

            var (req, cls, subject) = lessonsToPlace[index];

            // Potential teachers: preferred, then by proficiency (Primary -> Secondary -> Tertiary)
            var possibleTeachers = new List<Teacher>();
            if (!string.IsNullOrEmpty(req.PreferredTeacherId))
            {
                var prefTeacher = project.Teachers.FirstOrDefault(t => t.Id == req.PreferredTeacherId);
                if (prefTeacher != null) possibleTeachers.Add(prefTeacher);
            }

            var validTeachers = project.Teachers
                .Where(t => t.Id != req.PreferredTeacherId && t.Qualifications != null && t.Qualifications.Any(q => q.SubjectId == subject.Id))
                .ToList();

            var sortedTeachers = validTeachers.OrderBy(t =>
            {
                var qual = t.Qualifications.FirstOrDefault(q => q.SubjectId == subject.Id);
                return qual != null ? (int)qual.Proficiency : 999;
            });

            possibleTeachers.AddRange(sortedTeachers);

            // If no qualified teachers, add a fallback
            if (!possibleTeachers.Any())
            {
                var anyTeacher = project.Teachers.FirstOrDefault();
                if (anyTeacher != null) possibleTeachers.Add(anyTeacher);
            }

            // Potential rooms
            var possibleRooms = new List<Room>();
            if (subject.RequiredRoomTag.HasValue)
            {
                possibleRooms.AddRange(project.Rooms.Where(r => r.Tags.Contains(subject.RequiredRoomTag.Value) && r.Capacity >= cls.StudentCount));
            }
            possibleRooms.AddRange(project.Rooms.Where(r => (!subject.RequiredRoomTag.HasValue || !r.Tags.Contains(subject.RequiredRoomTag.Value)) && r.Capacity >= cls.StudentCount));

            if (!possibleRooms.Any())
            {
                var anyRoom = project.Rooms.FirstOrDefault();
                if (anyRoom != null) possibleRooms.Add(anyRoom);
            }

            foreach (var teacher in possibleTeachers)
            {
                foreach (var room in possibleRooms)
                {
                    for (int dayIdx = 0; dayIdx < days.Count; dayIdx++)
                    {
                        for (int periodIdx = 0; periodIdx < periods.Count; periodIdx++)
                        {
                            var period = periods[periodIdx];

                            bool slotHasLock = currentAssignments.Any(a => a.DayId == dayIdx && a.PeriodId == period.Id && (a.IsLocked ?? false) && (a.ClassGroupId == cls.Id || a.TeacherId == teacher.Id));
                            if (slotHasLock) continue;

                            var workingProject = project with { Assignments = currentAssignments };
                            var feasibility = _clashDetector.TestSlotPlacement(
                                workingProject, subject.Id, teacher.Id, cls.Id, room.Id, dayIdx, period.Id, WeekCycleOption.ALL
                            );

                            if (feasibility != SlotPlacementFeasibility.Clash)
                            {
                                var newAssignment = new LessonAssignment
                                {
                                    Id = $"auto_{Guid.NewGuid():N}",
                                    SubjectId = subject.Id,
                                    TeacherId = teacher.Id,
                                    ClassGroupId = cls.Id,
                                    RoomId = room.Id,
                                    DayId = dayIdx,
                                    PeriodId = period.Id,
                                    WeekCycle = WeekCycleOption.ALL,
                                    IsLocked = false
                                };

                                currentAssignments.Add(newAssignment);
                                result.AssignmentsCreated++;
                                if (feasibility == SlotPlacementFeasibility.Warning) result.WarningsEncountered++;

                                if (Solve(index + 1))
                                {
                                    result.LogMessages.Add($"Assigned {subject.Name} for {cls.Name} with {teacher.Name} (Day {dayIdx + 1}, {period.Name}).");
                                    return true;
                                }

                                // Backtrack
                                currentAssignments.Remove(newAssignment);
                                result.AssignmentsCreated--;
                                if (feasibility == SlotPlacementFeasibility.Warning) result.WarningsEncountered--;
                            }
                        }
                    }
                }
            }

            // If we can't place it, we log the shortfall and continue trying to place the others (skip this one)
            unplacedLessons.Add($"{subject.Name} for {cls.Name}");
            return Solve(index + 1);
        }

        Solve(0);

        var updatedProject = project with { Assignments = currentAssignments };
        if (result.AssignmentsCreated == 0 && !result.LogMessages.Any())
        {
            result.LogMessages.Add("All curriculum requirements are fully satisfied or no open feasible slots were found.");
        }
        else
        {
            result.LogMessages.Add($"{result.AssignmentsCreated} of {lessonsToPlace.Count} lessons placed.");
            if (unplacedLessons.Any())
            {
                result.LogMessages.Add($"Unplaced: {string.Join(", ", unplacedLessons)}");
            }
        }

        return (updatedProject, result);
    }
}
