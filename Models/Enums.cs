using System.Text.Json.Serialization;

namespace NativeApp.Models;

public enum RoomType
{
    GeneralClassroom,
    ScienceLab,
    ITSuite,
    DesignTechWorkshop,
    Gymnasium,
    ArtStudio,
    MusicRoom,
    LectureHall
}

public enum WeekCycleOption
{
    ALL,
    A,
    B
}

public enum PatternTexture
{
    Dots,
    Stripes,
    Grid,
    Diagonal,
    None
}

public enum CycleType
{
    OneWeek,
    TwoWeek
}

public enum ClashSeverity
{
    HARD,
    SOFT
}

public enum ClashType
{
    TEACHER_DOUBLE_BOOKED,
    ROOM_DOUBLE_BOOKED,
    CLASS_DOUBLE_BOOKED,
    TEACHER_UNAVAILABLE,
    SPECIALIST_ROOM_MISMATCH,
    TEACHER_MAX_PERIODS_EXCEEDED,
    PPA_DEFICIT,
    UNMET_CURRICULUM,
    ROOM_CAPACITY_EXCEEDED,
    NON_PRIMARY_SUBJECT
}

public enum CsvTargetEntity
{
    Teachers,
    Rooms,
    Subjects,
    ClassGroups
}

public enum IssueSeverity
{
    ERROR,
    WARNING
}

public enum SlotPlacementFeasibility
{
    Feasible,
    Warning,
    Clash
}

public enum ProficiencyLevel
{
    Primary,
    Secondary,
    Tertiary
}
