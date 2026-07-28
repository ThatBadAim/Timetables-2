using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using NativeApp.Models;
using NativeApp.Services;
using System.Text.Json;

namespace NativeApp.State;

public class AppState : INotifyPropertyChanged
{
    private static readonly Lazy<AppState> _instance = new(() => new AppState());
    public static AppState Instance => _instance.Value;

    private readonly StorageService _storageService;
    private readonly ClashDetector _clashDetector;

    private readonly Stack<string> _undoStack = new();
    private bool _isRestoringUndo = false;

    private bool _isDirty;
    public bool IsDirty
    {
        get => _isDirty;
        set
        {
            if (_isDirty == value) return;
            _isDirty = value;
            OnPropertyChanged(nameof(IsDirty));
        }
    }

    public bool CanUndo => _undoStack.Count > 0;

    public event PropertyChangedEventHandler? PropertyChanged;

    private TimetableProject? _currentProject;
    public TimetableProject? CurrentProject
    {
        get => _currentProject;
        private set
        {
            if (_currentProject != value)
            {
                if (_currentProject != null && !_isRestoringUndo)
                {
                    _undoStack.Push(JsonSerializer.Serialize(_currentProject));
                    OnPropertyChanged(nameof(CanUndo));
                }

                _currentProject = value;
                OnPropertyChanged();
                UpdateClashes();
                IsDirty = true;
            }
        }
    }

    private List<ClashIssue> _clashes = new();
    public List<ClashIssue> Clashes
    {
        get => _clashes;
        private set
        {
            if (_clashes != value)
            {
                _clashes = value;
                OnPropertyChanged();
            }
        }
    }

    private AppState()
    {
        _storageService = new StorageService();
        _clashDetector = new ClashDetector();
    }

    public string? LastSaveError { get; private set; }
    public string? LastLoadMessage { get; private set; }

    public async Task InitializeAsync()
    {
        var loadResult = await _storageService.LoadProjectAsync();

        if (loadResult.FileExisted)
        {
            if (loadResult.ReadFailed)
            {
                LastLoadMessage = loadResult.ErrorMessage ?? "CRITICAL: Project file exists but could not be read. Auto-seed disabled to preserve original file.";
                OnPropertyChanged(nameof(LastLoadMessage));
                return;
            }

            CurrentProject = loadResult.Project;
            if (loadResult.RecoveredFromBackup)
            {
                LastLoadMessage = loadResult.ErrorMessage;
                OnPropertyChanged(nameof(LastLoadMessage));
            }
        }
        else
        {
            // Initialize with default sample project ONLY when no file exists on disk
            var defaultTeachers = new List<Teacher>
            {
                new Teacher { Id = "T1", Code = "JDO", Name = "John Doe", Qualifications = new List<TeacherSubjectQualification> { new TeacherSubjectQualification { SubjectId = "S1", Proficiency = ProficiencyLevel.Primary } }, MaxPeriodsPerDay = 5, MaxPeriodsPerWeek = 20 },
                new Teacher { Id = "T2", Code = "JSM", Name = "Jane Smith", Qualifications = new List<TeacherSubjectQualification> { new TeacherSubjectQualification { SubjectId = "S2", Proficiency = ProficiencyLevel.Primary } }, MaxPeriodsPerDay = 5, MaxPeriodsPerWeek = 20 },
                new Teacher { Id = "T3", Code = "RJA", Name = "Robert Jackson", Qualifications = new List<TeacherSubjectQualification> { new TeacherSubjectQualification { SubjectId = "S3", Proficiency = ProficiencyLevel.Primary } }, MaxPeriodsPerDay = 5, MaxPeriodsPerWeek = 20 }
            };

            var defaultRooms = new List<Room>
            {
                new Room { Id = "R1", Code = "LAB1", Name = "Science Lab 1", Capacity = 30, Tags = new List<RoomType> { RoomType.ScienceLab }, IsAvailable = true },
                new Room { Id = "R2", Code = "M101", Name = "Maths Room 101", Capacity = 32, Tags = new List<RoomType> { RoomType.GeneralClassroom }, IsAvailable = true },
                new Room { Id = "R3", Code = "E201", Name = "English Room 201", Capacity = 28, Tags = new List<RoomType> { RoomType.GeneralClassroom }, IsAvailable = true }
            };

            var defaultSubjects = new List<Subject>
            {
                new Subject { Id = "S1", Code = "SCI", Name = "Science", Department = "Science", Color = "#3B82F6", RequiredRoomTag = RoomType.ScienceLab },
                new Subject { Id = "S2", Code = "MTH", Name = "Mathematics", Department = "Mathematics", Color = "#10B981" },
                new Subject { Id = "S3", Code = "ENG", Name = "English", Department = "English", Color = "#F59E0B" }
            };

            var defaultClasses = new List<ClassGroup>
            {
                new ClassGroup { Id = "C1", YearGroup = "Year 7", Name = "7A", StudentCount = 28 },
                new ClassGroup { Id = "C2", YearGroup = "Year 7", Name = "7B", StudentCount = 27 },
                new ClassGroup { Id = "C3", YearGroup = "Year 8", Name = "8A", StudentCount = 30 }
            };

            var defaultAssignments = new List<LessonAssignment>
            {
                new LessonAssignment { Id = "A1", SubjectId = "S1", TeacherId = "T1", ClassGroupId = "C1", RoomId = "R1", DayId = 0, PeriodId = 1, WeekCycle = WeekCycleOption.ALL },
                new LessonAssignment { Id = "A2", SubjectId = "S2", TeacherId = "T2", ClassGroupId = "C2", RoomId = "R2", DayId = 0, PeriodId = 2, WeekCycle = WeekCycleOption.ALL },
                new LessonAssignment { Id = "A3", SubjectId = "S3", TeacherId = "T3", ClassGroupId = "C3", RoomId = "R3", DayId = 1, PeriodId = 1, WeekCycle = WeekCycleOption.ALL },
                new LessonAssignment { Id = "A4", SubjectId = "S1", TeacherId = "T1", ClassGroupId = "C2", RoomId = "R1", DayId = 1, PeriodId = 2, WeekCycle = WeekCycleOption.ALL },
                new LessonAssignment { Id = "A5", SubjectId = "S2", TeacherId = "T2", ClassGroupId = "C1", RoomId = "R2", DayId = 2, PeriodId = 1, WeekCycle = WeekCycleOption.ALL }
            };

            CurrentProject = new TimetableProject
            {
                Meta = new ProjectMeta
                {
                    Id = Guid.NewGuid().ToString(),
                    SchoolName = "Demo Secondary School",
                    AcademicYear = DateTime.Now.Year.ToString(),
                    CreatedAt = DateTime.UtcNow.ToString("O"),
                    UpdatedAt = DateTime.UtcNow.ToString("O"),
                    Version = 1
                },
                Cycle = new CycleConfig
                {
                    Type = CycleType.OneWeek,
                    DaysPerWeek = 5,
                    DayNames = new List<string> { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" },
                    Periods = new List<PeriodSlot>
                    {
                        new PeriodSlot { Id = 1, Name = "Period 1", StartTime = "09:00", EndTime = "10:00" },
                        new PeriodSlot { Id = 2, Name = "Period 2", StartTime = "10:00", EndTime = "11:00" },
                        new PeriodSlot { Id = 3, Name = "Break", StartTime = "11:00", EndTime = "11:20", IsBreakOrLunch = true },
                        new PeriodSlot { Id = 4, Name = "Period 3", StartTime = "11:20", EndTime = "12:20" },
                        new PeriodSlot { Id = 5, Name = "Period 4", StartTime = "12:20", EndTime = "13:20" },
                        new PeriodSlot { Id = 6, Name = "Lunch", StartTime = "13:20", EndTime = "14:10", IsBreakOrLunch = true },
                        new PeriodSlot { Id = 7, Name = "Period 5", StartTime = "14:10", EndTime = "15:10" }
                    }
                },
                Teachers = defaultTeachers,
                Rooms = defaultRooms,
                Subjects = defaultSubjects,
                ClassGroups = defaultClasses,
                Assignments = defaultAssignments
            };
            await SaveStateAsync();
        }
    }

    public void UpdateProject(TimetableProject newProject)
    {
        CurrentProject = newProject;
        _ = SaveStateAsync();
    }

    public void AddAssignment(LessonAssignment assignment)
    {
        if (CurrentProject != null)
        {
            CurrentProject.Assignments.Add(assignment);
            OnPropertyChanged(nameof(CurrentProject));
            UpdateClashes();
            _ = SaveStateAsync();
        }
    }

    public void RemoveAssignment(string assignmentId)
    {
        if (CurrentProject != null)
        {
            var assignment = CurrentProject.Assignments.Find(a => a.Id == assignmentId);
            if (assignment != null)
            {
                CurrentProject.Assignments.Remove(assignment);
                OnPropertyChanged(nameof(CurrentProject));
                UpdateClashes();
                _ = SaveStateAsync();
            }
        }
    }

    private void UpdateClashes()
    {
        if (CurrentProject != null)
        {
            Clashes = _clashDetector.DetectClashes(CurrentProject);
        }
    }

    public async Task SaveStateAsync()
    {
        if (CurrentProject != null)
        {
            try
            {
                LastSaveError = null;
                await _storageService.SaveProjectAsync(CurrentProject);
                IsDirty = false;
            }
            catch (Exception ex)
            {
                LastSaveError = ex.Message;
            }
            OnPropertyChanged(nameof(LastSaveError));
        }
    }

    public async Task CreateSnapshotAsync(string label)
    {
        if (CurrentProject == null) return;
        var snapshot = new ProjectSnapshot
        {
            Id = Guid.NewGuid().ToString(),
            Timestamp = DateTimeOffset.UtcNow.ToString("O"),
            Label = label,
            Project = CurrentProject
        };
        await _storageService.SaveSnapshotAsync(snapshot);
    }

    public async Task<List<ProjectSnapshot>> GetSnapshotsAsync()
    {
        return await _storageService.LoadSnapshotsAsync();
    }

    public async Task DeleteSnapshotAsync(string snapshotId)
    {
        await _storageService.DeleteSnapshotAsync(snapshotId);
    }

    public async Task RestoreSnapshotAsync(ProjectSnapshot snapshot)
    {
        if (CurrentProject != null)
        {
            // Auto-snapshot current state before performing restore for safety
            await CreateSnapshotAsync($"Auto-Backup before restoring '{snapshot.Label}'");
        }

        CurrentProject = snapshot.Project;
        await SaveStateAsync();
    }

    public void Undo()
    {
        if (!CanUndo) return;

        var previousStateJson = _undoStack.Pop();
        var previousState = JsonSerializer.Deserialize<TimetableProject>(previousStateJson);
        if (previousState != null)
        {
            _isRestoringUndo = true;
            UpdateProject(previousState);
            _isRestoringUndo = false;
            OnPropertyChanged(nameof(CanUndo));
        }
    }

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
