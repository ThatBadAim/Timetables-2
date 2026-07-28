using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NativeApp.State;
using NativeApp.Models;

namespace NativeApp.Views;

public class AnalyticsView : UserControl
{
    private DataGridView _dgvTeacherLoad = null!;
    private DataGridView _dgvRoomUsage = null!;

    private SplitContainer _splitContainer = null!;

    private readonly System.ComponentModel.PropertyChangedEventHandler _appStatePropertyHandler;

    public AnalyticsView()
    {
        _appStatePropertyHandler = (s, e) =>
        {
            if (e.PropertyName == nameof(AppState.CurrentProject))
            {
                RefreshAnalytics();
            }
        };
        InitializeComponent();
        InitializeDataBindings();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (this.Height > 200)
        {
            try { _splitContainer.SplitterDistance = this.Height / 2; } catch { }
        }
    }

    private void InitializeComponent()
    {
        this.Dock = DockStyle.Fill;

        _splitContainer = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal
        };

        var pnlTeacherHeader = new Panel { Dock = DockStyle.Top, Height = 35 };
        var lblTeacherHeader = new Label { Text = "📊 Teacher Workload & PPA Utilization Analysis", Font = new Font(this.Font, FontStyle.Bold), AutoSize = true, Location = new Point(10, 8) };
        pnlTeacherHeader.Controls.Add(lblTeacherHeader);

        _dgvTeacherLoad = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };

        _splitContainer.Panel1.Controls.Add(_dgvTeacherLoad);
        _splitContainer.Panel1.Controls.Add(pnlTeacherHeader);

        var pnlRoomHeader = new Panel { Dock = DockStyle.Top, Height = 35 };
        var lblRoomHeader = new Label { Text = "🏫 Room Occupancy & Specialist Capability Metrics", Font = new Font(this.Font, FontStyle.Bold), AutoSize = true, Location = new Point(10, 8) };
        pnlRoomHeader.Controls.Add(lblRoomHeader);

        _dgvRoomUsage = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };

        _splitContainer.Panel2.Controls.Add(_dgvRoomUsage);
        _splitContainer.Panel2.Controls.Add(pnlRoomHeader);

        this.Controls.Add(_splitContainer);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            AppState.Instance.PropertyChanged -= _appStatePropertyHandler;
        }
        base.Dispose(disposing);
    }

    private void InitializeDataBindings()
    {
        AppState.Instance.PropertyChanged += _appStatePropertyHandler;
        RefreshAnalytics();
    }

    public void RefreshAnalytics()
    {
        if (InvokeRequired)
        {
            Invoke(new Action(RefreshAnalytics));
            return;
        }

        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        int totalSlots = project.Cycle.DayNames.Count * project.Cycle.Periods.Count(p => !p.IsBreakOrLunch);

        // Teacher Workload Data
        var teacherStats = project.Teachers.Select(t =>
        {
            int teachingCount = project.Assignments.Count(a => a.TeacherId == t.Id);
            int maxWk = t.MaxPeriodsPerWeek > 0 ? t.MaxPeriodsPerWeek : 25;
            int ppa = Math.Max(0, maxWk - teachingCount);
            double utilPct = Math.Min(100.0, Math.Round((double)teachingCount / maxWk * 100, 1));
            string status = teachingCount > maxWk ? "⚠️ OVERLOADED" : ppa < t.TargetPpaPeriods ? "⚠️ LOW PPA" : "🟢 NORMAL";

            return new
            {
                Code = t.Code,
                Name = t.Name,
                Qualifications = string.Join(", ", t.Qualifications.Select(q => $"{project.Subjects.FirstOrDefault(s => s.Id == q.SubjectId)?.Name ?? "Unknown"} ({q.Proficiency})")),
                AssignedPeriods = teachingCount,
                MaxWeeklyPeriods = maxWk,
                RemainingPPA = ppa,
                WorkloadUtil = $"{utilPct}%",
                Status = status
            };
        }).ToList();

        _dgvTeacherLoad.DataSource = null;
        _dgvTeacherLoad.DataSource = teacherStats;

        // Room Occupancy Data
        var roomStats = project.Rooms.Select(r =>
        {
            int usedSlots = project.Assignments.Count(a => a.RoomId == r.Id);
            double occPct = totalSlots > 0 ? Math.Round((double)usedSlots / totalSlots * 100, 1) : 0;
            string tagsStr = string.Join(", ", r.Tags);

            return new
            {
                Code = r.Code,
                Name = r.Name,
                Capacity = r.Capacity,
                SpecialistTags = tagsStr,
                AssignedLessons = usedSlots,
                OccupancyRate = $"{occPct}%"
            };
        }).ToList();

        _dgvRoomUsage.DataSource = null;
        _dgvRoomUsage.DataSource = roomStats;
    }
}
