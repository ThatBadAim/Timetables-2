using System;
using System.Collections.Generic;
using System.Linq;
using NativeApp.Models;

namespace NativeApp.Services;

public class ClashDetector
{
    public bool IsCycleOverlap(WeekCycleOption cycle1, WeekCycleOption cycle2)
    {
        if (cycle1 == WeekCycleOption.ALL || cycle2 == WeekCycleOption.ALL) return true;
        return cycle1 == cycle2;
    }

    public List<ClashIssue> DetectClashes(TimetableProject project)
    {
        var issues = new List<ClashIssue>();
        var assignments = project.Assignments;
        var teacherMap = project.Teachers.ToDictionary(t => t.Id);
        var roomMap = project.Rooms.ToDictionary(r => r.Id);
        var subjectMap = project.Subjects.ToDictionary(s => s.Id);
        var classMap = project.ClassGroups.ToDictionary(c => c.Id);

        // Group assignments by (dayId, periodId)
        var slotMap = new Dictionary<string, List<LessonAssignment>>();
        foreach (var a in assignments)
        {
            var key = $"{a.DayId}_{a.PeriodId}";
            if (!slotMap.ContainsKey(key)) slotMap[key] = new List<LessonAssignment>();
            slotMap[key].Add(a);
        }

        // 1. Check Hard Clashes in same time slot
        foreach (var kvp in slotMap)
        {
            var slotAssignments = kvp.Value;
            var parts = kvp.Key.Split('_');
            var dayId = int.Parse(parts[0]);
            var periodId = int.Parse(parts[1]);

            for (int i = 0; i < slotAssignments.Count; i++)
            {
                for (int j = i + 1; j < slotAssignments.Count; j++)
                {
                    var a1 = slotAssignments[i];
                    var a2 = slotAssignments[j];

                    if (!IsCycleOverlap(a1.WeekCycle, a2.WeekCycle)) continue;

                    // Teacher double-booking
                    if (!string.IsNullOrEmpty(a1.TeacherId) && a1.TeacherId == a2.TeacherId)
                    {
                        teacherMap.TryGetValue(a1.TeacherId, out var teacher);
                        issues.Add(new ClashIssue
                        {
                            Id = $"hard_teacher_{a1.Id}_{a2.Id}",
                            Severity = ClashSeverity.HARD,
                            Type = ClashType.TEACHER_DOUBLE_BOOKED,
                            Message = $"Teacher {teacher?.Name ?? a1.TeacherId} is double-booked.",
                            AssignmentIds = new List<string> { a1.Id, a2.Id },
                            DayId = dayId,
                            PeriodId = periodId,
                            WeekCycle = a1.WeekCycle,
                            EntityName = teacher?.Name
                        });
                    }

                    // Room double-booking
                    if (!string.IsNullOrEmpty(a1.RoomId) && a1.RoomId == a2.RoomId)
                    {
                        roomMap.TryGetValue(a1.RoomId, out var room);
                        issues.Add(new ClashIssue
                        {
                            Id = $"hard_room_{a1.Id}_{a2.Id}",
                            Severity = ClashSeverity.HARD,
                            Type = ClashType.ROOM_DOUBLE_BOOKED,
                            Message = $"Room {room?.Code ?? a1.RoomId} is double-booked.",
                            AssignmentIds = new List<string> { a1.Id, a2.Id },
                            DayId = dayId,
                            PeriodId = periodId,
                            WeekCycle = a1.WeekCycle,
                            EntityName = room?.Code
                        });
                    }

                    // Class group double-booking
                    if (!string.IsNullOrEmpty(a1.ClassGroupId) && a1.ClassGroupId == a2.ClassGroupId)
                    {
                        classMap.TryGetValue(a1.ClassGroupId, out var cls);
                        issues.Add(new ClashIssue
                        {
                            Id = $"hard_class_{a1.Id}_{a2.Id}",
                            Severity = ClashSeverity.HARD,
                            Type = ClashType.CLASS_DOUBLE_BOOKED,
                            Message = $"Class Group {cls?.Name ?? a1.ClassGroupId} is double-booked.",
                            AssignmentIds = new List<string> { a1.Id, a2.Id },
                            DayId = dayId,
                            PeriodId = periodId,
                            WeekCycle = a1.WeekCycle,
                            EntityName = cls?.Name
                        });
                    }
                }
            }
        }

        // 2. Check Soft Clashes per assignment
        foreach (var assignment in assignments)
        {
            teacherMap.TryGetValue(assignment.TeacherId, out var teacher);
            Room? room = null;
            if (!string.IsNullOrEmpty(assignment.RoomId)) roomMap.TryGetValue(assignment.RoomId, out room);
            subjectMap.TryGetValue(assignment.SubjectId, out var subject);

            // Teacher Unavailability
            if (teacher != null && teacher.Unavailability != null)
            {
                bool isUnavailable = teacher.Unavailability.Any(u =>
                    u.DayId == assignment.DayId &&
                    u.PeriodId == assignment.PeriodId &&
                    IsCycleOverlap(u.WeekCycle, assignment.WeekCycle)
                );
                if (isUnavailable)
                {
                    issues.Add(new ClashIssue
                    {
                        Id = $"hard_unavail_{assignment.Id}",
                        Severity = ClashSeverity.HARD,
                        Type = ClashType.TEACHER_UNAVAILABLE,
                        Message = $"{teacher.Name} is marked as unavailable during this period.",
                        AssignmentIds = new List<string> { assignment.Id },
                        DayId = assignment.DayId,
                        PeriodId = assignment.PeriodId,
                        WeekCycle = assignment.WeekCycle,
                        EntityName = teacher.Name
                    });
                }
            }

            // Specialist Room Tag Mismatch
            if (subject != null && subject.RequiredRoomTag.HasValue)
            {
                if (room == null)
                {
                    issues.Add(new ClashIssue
                    {
                        Id = $"soft_noroom_{assignment.Id}",
                        Severity = ClashSeverity.SOFT,
                        Type = ClashType.SPECIALIST_ROOM_MISMATCH,
                        Message = $"{subject.Name} requires a \"{subject.RequiredRoomTag}\" but no room is assigned.",
                        AssignmentIds = new List<string> { assignment.Id },
                        DayId = assignment.DayId,
                        PeriodId = assignment.PeriodId,
                        WeekCycle = assignment.WeekCycle,
                        EntityName = subject.Name
                    });
                }
                else if (!room.Tags.Contains(subject.RequiredRoomTag.Value))
                {
                    issues.Add(new ClashIssue
                    {
                        Id = $"soft_roommismatch_{assignment.Id}",
                        Severity = ClashSeverity.SOFT,
                        Type = ClashType.SPECIALIST_ROOM_MISMATCH,
                        Message = $"Room {room.Code} does not have the required tag \"{subject.RequiredRoomTag}\" for {subject.Name}.",
                        AssignmentIds = new List<string> { assignment.Id },
                        DayId = assignment.DayId,
                        PeriodId = assignment.PeriodId,
                        WeekCycle = assignment.WeekCycle,
                        EntityName = room.Code
                    });
                }
            }

            // Room Capacity Exceeded Check
            if (room != null && room.Capacity > 0)
            {
                classMap.TryGetValue(assignment.ClassGroupId, out var cls);
                if (cls != null && cls.StudentCount > room.Capacity)
                {
                    issues.Add(new ClashIssue
                    {
                        Id = $"soft_roomcap_{assignment.Id}",
                        Severity = ClashSeverity.SOFT,
                        Type = ClashType.ROOM_CAPACITY_EXCEEDED,
                        Message = $"Room {room.Code} (Capacity: {room.Capacity}) cannot fit Class {cls.Name} ({cls.StudentCount} students).",
                        AssignmentIds = new List<string> { assignment.Id },
                        DayId = assignment.DayId,
                        PeriodId = assignment.PeriodId,
                        WeekCycle = assignment.WeekCycle,
                        EntityName = room.Code
                    });
                }
            }

            // Non-Primary Subject Check
            if (teacher != null && teacher.Qualifications != null && subject != null)
            {
                var qual = teacher.Qualifications.FirstOrDefault(q => q.SubjectId == subject.Id);
                if (qual != null && qual.Proficiency != ProficiencyLevel.Primary)
                {
                    issues.Add(new ClashIssue
                    {
                        Id = $"soft_nonprimary_{assignment.Id}",
                        Severity = ClashSeverity.SOFT,
                        Type = ClashType.NON_PRIMARY_SUBJECT,
                        Message = $"{teacher.Name} is teaching {subject.Name} as a {qual.Proficiency} subject.",
                        AssignmentIds = new List<string> { assignment.Id },
                        DayId = assignment.DayId,
                        PeriodId = assignment.PeriodId,
                        WeekCycle = assignment.WeekCycle,
                        EntityName = teacher.Name
                    });
                }
            }
        }

        // 3. Unmet Curriculum Requirements Check
        if (project.CurriculumRequirements != null)
        {
            foreach (var req in project.CurriculumRequirements)
            {
                int assignedCount = assignments.Count(a => a.ClassGroupId == req.ClassGroupId && a.SubjectId == req.SubjectId);
                if (assignedCount < req.PeriodsPerWeek)
                {
                    classMap.TryGetValue(req.ClassGroupId, out var cls);
                    subjectMap.TryGetValue(req.SubjectId, out var subj);
                    issues.Add(new ClashIssue
                    {
                        Id = $"soft_curriculum_{req.Id}",
                        Severity = ClashSeverity.SOFT,
                        Type = ClashType.UNMET_CURRICULUM,
                        Message = $"Class {cls?.Name ?? req.ClassGroupId} requires {req.PeriodsPerWeek} periods of {subj?.Name ?? req.SubjectId} (Currently assigned: {assignedCount}).",
                        AssignmentIds = new List<string>(),
                        DayId = 0,
                        PeriodId = 0,
                        WeekCycle = WeekCycleOption.ALL,
                        EntityName = cls?.Name ?? req.ClassGroupId
                    });
                }
            }
        }

        // Teacher Daily Max Periods Check
        bool isTwoWeek = project.Cycle.Type == CycleType.TwoWeek;

        foreach (var teacher in project.Teachers)
        {
            if (teacher.MaxPeriodsPerDay <= 0) continue;
            var teacherAssignments = assignments.Where(a => a.TeacherId == teacher.Id).ToList();

            var dayCountsA = new Dictionary<int, int>();
            var dayCountsB = new Dictionary<int, int>();

            foreach (var a in teacherAssignments)
            {
                if (a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == WeekCycleOption.A)
                {
                    if (!dayCountsA.ContainsKey(a.DayId)) dayCountsA[a.DayId] = 0;
                    dayCountsA[a.DayId]++;
                }
                if (a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == WeekCycleOption.B)
                {
                    if (!dayCountsB.ContainsKey(a.DayId)) dayCountsB[a.DayId] = 0;
                    dayCountsB[a.DayId]++;
                }
            }

            foreach (var kvp in dayCountsA)
            {
                if (kvp.Value > teacher.MaxPeriodsPerDay)
                {
                    var affected = teacherAssignments.Where(a => a.DayId == kvp.Key && (a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == WeekCycleOption.A)).ToList();
                    issues.Add(new ClashIssue
                    {
                        Id = $"hard_maxperiods_{teacher.Id}_A_{kvp.Key}",
                        Severity = ClashSeverity.HARD,
                        Type = ClashType.TEACHER_MAX_PERIODS_EXCEEDED,
                        Message = $"{teacher.Name} has {kvp.Value} teaching periods on Week A, day {kvp.Key + 1} (max allowed: {teacher.MaxPeriodsPerDay}).",
                        AssignmentIds = affected.Select(a => a.Id).ToList(),
                        DayId = kvp.Key,
                        PeriodId = null,
                        WeekCycle = WeekCycleOption.A,
                        EntityName = teacher.Name
                    });
                }
            }

            foreach (var kvp in dayCountsB)
            {
                if (kvp.Value > teacher.MaxPeriodsPerDay)
                {
                    var affected = teacherAssignments.Where(a => a.DayId == kvp.Key && (a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == WeekCycleOption.B)).ToList();
                    issues.Add(new ClashIssue
                    {
                        Id = $"hard_maxperiods_{teacher.Id}_B_{kvp.Key}",
                        Severity = ClashSeverity.HARD,
                        Type = ClashType.TEACHER_MAX_PERIODS_EXCEEDED,
                        Message = $"{teacher.Name} has {kvp.Value} teaching periods on Week B, day {kvp.Key + 1} (max allowed: {teacher.MaxPeriodsPerDay}).",
                        AssignmentIds = affected.Select(a => a.Id).ToList(),
                        DayId = kvp.Key,
                        PeriodId = null,
                        WeekCycle = WeekCycleOption.B,
                        EntityName = teacher.Name
                    });
                }
            }

            // 4. PPA Deficit Check
            if (teacher.TargetPpaPeriods > 0 && teacher.MaxPeriodsPerWeek > 0)
            {
                int totalA = teacherAssignments.Count(a => a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == WeekCycleOption.A);
                int totalB = teacherAssignments.Count(a => a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == WeekCycleOption.B);

                int maxTeaching = isTwoWeek ? Math.Max(totalA, totalB) : totalA;
                int actualPpa = teacher.MaxPeriodsPerWeek - maxTeaching;
                if (actualPpa < teacher.TargetPpaPeriods)
                {
                    issues.Add(new ClashIssue
                    {
                        Id = $"soft_ppa_{teacher.Id}",
                        Severity = ClashSeverity.SOFT,
                        Type = ClashType.PPA_DEFICIT,
                        Message = $"{teacher.Name} has only {actualPpa} PPA periods remaining (target: {teacher.TargetPpaPeriods}).",
                        AssignmentIds = teacherAssignments.Select(a => a.Id).ToList(),
                        DayId = null,
                        PeriodId = null,
                        WeekCycle = WeekCycleOption.ALL,
                        EntityName = teacher.Name
                    });
                }
            }
        }

        // Consolidate Duplicate Clash Issues (Item 20)
        var consolidated = issues
            .GroupBy(i => new { i.Type, Entity = i.EntityName ?? "", i.DayId, i.PeriodId, i.Severity })
            .Select(g =>
            {
                var first = g.First();
                if (g.Count() == 1) return first;

                var allAssignments = g.SelectMany(x => x.AssignmentIds).Distinct().ToList();
                return first with
                {
                    Message = $"{first.Message} (Affects {allAssignments.Count} assignments)",
                    AssignmentIds = allAssignments
                };
            }).ToList();

        return consolidated;
    }

    public SlotPlacementFeasibility TestSlotPlacement(
        TimetableProject project,
        string subjectId,
        string teacherId,
        string classGroupId,
        string? roomId,
        int dayId,
        int periodId,
        WeekCycleOption weekCycle,
        string? ignoreAssignmentId = null)
    {
        var candidateTeacher = project.Teachers.FirstOrDefault(t => t.Id == teacherId);
        var candidateRoom = roomId != null ? project.Rooms.FirstOrDefault(r => r.Id == roomId) : null;
        var candidateSubject = project.Subjects.FirstOrDefault(s => s.Id == subjectId);

        // Check Hard Clashes
        foreach (var a in project.Assignments)
        {
            if (ignoreAssignmentId != null && a.Id == ignoreAssignmentId) continue;
            if (a.DayId != dayId || a.PeriodId != periodId) continue;
            if (!IsCycleOverlap(a.WeekCycle, weekCycle)) continue;

            // Hard clash if teacher, room, or class group is booked
            if (a.TeacherId == teacherId) return SlotPlacementFeasibility.Clash;
            if (roomId != null && a.RoomId == roomId) return SlotPlacementFeasibility.Clash;
            if (a.ClassGroupId == classGroupId) return SlotPlacementFeasibility.Clash;
        }

        if (candidateTeacher != null && candidateTeacher.Unavailability != null)
        {
            bool isUnavail = candidateTeacher.Unavailability.Any(u =>
                u.DayId == dayId &&
                u.PeriodId == periodId &&
                IsCycleOverlap(u.WeekCycle, weekCycle)
            );
            if (isUnavail) return SlotPlacementFeasibility.Clash;
        }

        // Check daily max limit
        if (candidateTeacher != null && candidateTeacher.MaxPeriodsPerDay > 0)
        {
            int currentDayCount = project.Assignments.Count(a => a.TeacherId == teacherId && a.DayId == dayId && IsCycleOverlap(a.WeekCycle, weekCycle));
            if (currentDayCount >= candidateTeacher.MaxPeriodsPerDay) return SlotPlacementFeasibility.Clash;
        }

        // Check Soft Clashes
        bool hasSoftClash = false;

        if (candidateSubject != null && candidateSubject.RequiredRoomTag.HasValue)
        {
            if (candidateRoom == null || !candidateRoom.Tags.Contains(candidateSubject.RequiredRoomTag.Value))
            {
                hasSoftClash = true;
            }
        }

        if (candidateRoom != null && candidateRoom.Capacity > 0)
        {
            var candidateClass = project.ClassGroups.FirstOrDefault(c => c.Id == classGroupId);
            if (candidateClass != null && candidateClass.StudentCount > candidateRoom.Capacity)
            {
                hasSoftClash = true;
            }
        }

        if (candidateTeacher != null && candidateTeacher.Qualifications != null && candidateSubject != null)
        {
            var qual = candidateTeacher.Qualifications.FirstOrDefault(q => q.SubjectId == candidateSubject.Id);
            if (qual != null && qual.Proficiency != ProficiencyLevel.Primary)
            {
                hasSoftClash = true;
            }
        }

        return hasSoftClash ? SlotPlacementFeasibility.Warning : SlotPlacementFeasibility.Feasible;
    }
}
