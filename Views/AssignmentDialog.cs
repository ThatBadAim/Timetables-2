using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NativeApp.Models;
using NativeApp.State;
using NativeApp.Services;

namespace NativeApp.Views;

public class AssignmentDialog : Form
{
    private readonly ClashDetector _clashDetector = new();

    private ComboBox _cmbDay = null!;
    private ComboBox _cmbPeriod = null!;
    private ComboBox _cmbSubject = null!;
    private ComboBox _cmbTeacher = null!;
    private ComboBox _cmbClassGroup = null!;
    private ComboBox _cmbRoom = null!;
    private ComboBox _cmbWeekCycle = null!;
    private CheckBox _chkIsLocked = null!;
    private Label _lblFeasibility = null!;
    private Button _btnSave = null!;
    private Button _btnCancel = null!;

    public string SubjectId => (_cmbSubject.SelectedItem as Subject)?.Id ?? string.Empty;
    public string TeacherId => (_cmbTeacher.SelectedItem as Teacher)?.Id ?? string.Empty;
    public string ClassGroupId => (_cmbClassGroup.SelectedItem as ClassGroup)?.Id ?? string.Empty;
    public string? RoomId => (_cmbRoom.SelectedItem as Room)?.Id;
    public WeekCycleOption WeekCycle => (_cmbWeekCycle.SelectedItem as WeekCycleOption?) ?? WeekCycleOption.ALL;
    public bool IsLocked => _chkIsLocked.Checked;

    public int DayId => _cmbDay.SelectedIndex >= 0 ? _cmbDay.SelectedIndex : 0;
    public int PeriodId => (_cmbPeriod.SelectedItem as PeriodSlot)?.Id ?? 1;

    private readonly string? _existingAssignmentId;

    public AssignmentDialog(int dayId, int periodId, LessonAssignment? existingAssignment = null)
    {
        _existingAssignmentId = existingAssignment?.Id;

        InitializeComponent();
        PopulateDropdowns(dayId, periodId, existingAssignment);
        ValidatePlacement();
    }

    private void InitializeComponent()
    {
        this.Text = _existingAssignmentId == null ? "Assign Lesson Slot" : "Edit Lesson Assignment";
        this.Size = new Size(440, 440);
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.MaximizeBox = false;
        this.MinimizeBox = false;
        this.StartPosition = FormStartPosition.CenterParent;

        int labelWidth = 110;
        int controlWidth = 270;
        int topOffset = 15;
        int spacing = 35;

        // Day & Period Selectors
        var lblDay = new Label { Text = "Day:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _cmbDay = new ComboBox { Location = new Point(140, topOffset), Width = controlWidth, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbDay.SelectedIndexChanged += (s, e) => ValidatePlacement();

        topOffset += spacing;
        var lblPeriod = new Label { Text = "Period Slot:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _cmbPeriod = new ComboBox { Location = new Point(140, topOffset), Width = controlWidth, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbPeriod.SelectedIndexChanged += (s, e) => ValidatePlacement();

        // Subject
        topOffset += spacing;
        var lblSubject = new Label { Text = "Subject:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _cmbSubject = new ComboBox { Location = new Point(140, topOffset), Width = controlWidth, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbSubject.SelectedIndexChanged += (s, e) => ValidatePlacement();

        // Teacher
        topOffset += spacing;
        var lblTeacher = new Label { Text = "Teacher:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _cmbTeacher = new ComboBox { Location = new Point(140, topOffset), Width = controlWidth, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbTeacher.SelectedIndexChanged += (s, e) => ValidatePlacement();

        // Class Group
        topOffset += spacing;
        var lblClass = new Label { Text = "Class Group:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _cmbClassGroup = new ComboBox { Location = new Point(140, topOffset), Width = controlWidth, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbClassGroup.SelectedIndexChanged += (s, e) => ValidatePlacement();

        // Room
        topOffset += spacing;
        var lblRoom = new Label { Text = "Room (Optional):", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _cmbRoom = new ComboBox { Location = new Point(140, topOffset), Width = controlWidth, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbRoom.SelectedIndexChanged += (s, e) => ValidatePlacement();

        // Week Cycle
        topOffset += spacing;
        var lblCycle = new Label { Text = "Week Cycle:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _cmbWeekCycle = new ComboBox { Location = new Point(140, topOffset), Width = controlWidth, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbWeekCycle.SelectedIndexChanged += (s, e) => ValidatePlacement();

        // Lock position checkbox
        topOffset += spacing;
        _chkIsLocked = new CheckBox { Text = "🔒 Lock Lesson Position (Auto-Scheduler will not move)", Location = new Point(140, topOffset), Width = controlWidth, AutoSize = true };

        // Feasibility Indicator Label
        topOffset += 30;
        _lblFeasibility = new Label
        {
            Location = new Point(20, topOffset),
            Width = 390,
            Height = 30,
            TextAlign = ContentAlignment.MiddleCenter,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font(this.Font, FontStyle.Bold)
        };

        // Buttons
        topOffset += 40;
        _btnSave = new Button { Text = "Save", DialogResult = DialogResult.OK, Location = new Point(220, topOffset), Width = 90 };
        _btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(320, topOffset), Width = 90 };

        this.Controls.Add(lblDay);
        this.Controls.Add(_cmbDay);
        this.Controls.Add(lblPeriod);
        this.Controls.Add(_cmbPeriod);
        this.Controls.Add(lblSubject);
        this.Controls.Add(_cmbSubject);
        this.Controls.Add(lblTeacher);
        this.Controls.Add(_cmbTeacher);
        this.Controls.Add(lblClass);
        this.Controls.Add(_cmbClassGroup);
        this.Controls.Add(lblRoom);
        this.Controls.Add(_cmbRoom);
        this.Controls.Add(lblCycle);
        this.Controls.Add(_cmbWeekCycle);
        this.Controls.Add(_chkIsLocked);
        this.Controls.Add(_lblFeasibility);
        this.Controls.Add(_btnSave);
        this.Controls.Add(_btnCancel);

        this.AcceptButton = _btnSave;
        this.CancelButton = _btnCancel;
    }

    private void PopulateDropdowns(int initialDayId, int initialPeriodId, LessonAssignment? existing)
    {
        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        foreach (var day in project.Cycle.DayNames) _cmbDay.Items.Add(day);
        if (initialDayId >= 0 && initialDayId < _cmbDay.Items.Count) _cmbDay.SelectedIndex = initialDayId;
        else if (_cmbDay.Items.Count > 0) _cmbDay.SelectedIndex = 0;

        _cmbPeriod.DisplayMember = "Name";
        foreach (var p in project.Cycle.Periods.Where(p => !p.IsBreakOrLunch)) _cmbPeriod.Items.Add(p);

        var targetPeriod = project.Cycle.Periods.FirstOrDefault(p => p.Id == initialPeriodId) ?? _cmbPeriod.Items.OfType<PeriodSlot>().FirstOrDefault();
        if (targetPeriod != null && _cmbPeriod.Items.Contains(targetPeriod)) _cmbPeriod.SelectedItem = targetPeriod;
        else if (_cmbPeriod.Items.Count > 0) _cmbPeriod.SelectedIndex = 0;

        _cmbSubject.DisplayMember = "Name";
        foreach (var s in project.Subjects) _cmbSubject.Items.Add(s);

        _cmbTeacher.DisplayMember = "Name";
        foreach (var t in project.Teachers) _cmbTeacher.Items.Add(t);

        _cmbClassGroup.DisplayMember = "Name";
        foreach (var c in project.ClassGroups) _cmbClassGroup.Items.Add(c);

        _cmbRoom.DisplayMember = "Code";
        _cmbRoom.Items.Add("(No Room)");
        foreach (var r in project.Rooms) _cmbRoom.Items.Add(r);

        _cmbWeekCycle.Items.Add(WeekCycleOption.ALL);
        _cmbWeekCycle.Items.Add(WeekCycleOption.A);
        _cmbWeekCycle.Items.Add(WeekCycleOption.B);

        if (existing != null)
        {
            var selSubj = project.Subjects.FirstOrDefault(s => s.Id == existing.SubjectId);
            if (selSubj != null) _cmbSubject.SelectedItem = selSubj;

            var selTeacher = project.Teachers.FirstOrDefault(t => t.Id == existing.TeacherId);
            if (selTeacher != null) _cmbTeacher.SelectedItem = selTeacher;

            var selClass = project.ClassGroups.FirstOrDefault(c => c.Id == existing.ClassGroupId);
            if (selClass != null) _cmbClassGroup.SelectedItem = selClass;

            var selRoom = project.Rooms.FirstOrDefault(r => r.Id == existing.RoomId);
            if (selRoom != null) _cmbRoom.SelectedItem = selRoom;
            else _cmbRoom.SelectedIndex = 0;

            _cmbWeekCycle.SelectedItem = existing.WeekCycle;
            _chkIsLocked.Checked = existing.IsLocked ?? false;
        }
        else
        {
            if (_cmbSubject.Items.Count > 0) _cmbSubject.SelectedIndex = 0;
            if (_cmbTeacher.Items.Count > 0) _cmbTeacher.SelectedIndex = 0;
            if (_cmbClassGroup.Items.Count > 0) _cmbClassGroup.SelectedIndex = 0;
            if (_cmbRoom.Items.Count > 0) _cmbRoom.SelectedIndex = 0;
            _cmbWeekCycle.SelectedIndex = 0;
        }
    }

    private void ValidatePlacement()
    {
        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        string subjId = SubjectId;
        string tId = TeacherId;
        string cId = ClassGroupId;
        string? rId = RoomId;
        WeekCycleOption cycle = WeekCycle;
        int day = DayId;
        int period = PeriodId;

        if (string.IsNullOrEmpty(subjId) || string.IsNullOrEmpty(tId) || string.IsNullOrEmpty(cId))
        {
            _lblFeasibility.Text = "Please select Subject, Teacher, and Class.";
            _lblFeasibility.BackColor = Color.LightGray;
            _btnSave.Enabled = false;
            return;
        }

        var result = _clashDetector.TestSlotPlacement(
            project, subjId, tId, cId, rId, day, period, cycle, _existingAssignmentId
        );

        if (result == SlotPlacementFeasibility.Clash)
        {
            _lblFeasibility.Text = "🔴 HARD CLASH: Teacher, Room, or Class double-booked!";
            _lblFeasibility.BackColor = Color.LightCoral;
            _btnSave.Enabled = false;
        }
        else if (result == SlotPlacementFeasibility.Warning)
        {
            _lblFeasibility.Text = "🟡 WARNING: Soft constraint warning (room capacity/mismatch).";
            _lblFeasibility.BackColor = Color.LightYellow;
            _btnSave.Enabled = true;
        }
        else
        {
            _lblFeasibility.Text = "🟢 FEASIBLE: No clashes detected.";
            _lblFeasibility.BackColor = Color.LightGreen;
            _btnSave.Enabled = true;
        }
    }
}
