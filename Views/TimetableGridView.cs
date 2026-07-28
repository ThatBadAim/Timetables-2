using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NativeApp.State;
using NativeApp.Models;
using NativeApp.Services;

namespace NativeApp.Views;

public enum ViewModeOption
{
    ByTeacher,
    ByRoom,
    ByClassGroup
}

public class TimetableGridView : UserControl
{
    private TableLayoutPanel _gridPanel = null!;
    private ComboBox _cmbViewMode = null!;
    private ComboBox _cmbTargetFilter = null!;
    private ComboBox _cmbCycleFilter = null!;
    private readonly Font _headerFont = new(SystemFonts.DefaultFont, FontStyle.Bold);
    private readonly Font _cellFont = new(SystemFonts.DefaultFont.FontFamily, 8);
    private readonly ClashDetector _clashDetector = new();

    private int? _highlightDay;
    private int? _highlightPeriod;
    private string _searchQuery = string.Empty;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            _searchQuery = value ?? string.Empty;
            RenderGrid();
        }
    }


    private void InitializeComponent()
    {
        this.Dock = DockStyle.Fill;

        var topPanel = new Panel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(5) };

        var lblView = new Label { Text = "View Mode:", AutoSize = true, Location = new Point(10, 12) };
        _cmbViewMode = new ComboBox { Location = new Point(85, 10), Width = 110, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbViewMode.Items.AddRange(new object[] { "By Teacher", "By Room", "By Class Group" });
        _cmbViewMode.SelectedIndex = 0;
        _cmbViewMode.SelectedIndexChanged += (s, e) =>
        {
            UpdateTargetFilter();
            RenderGrid();
        };

        _cmbTargetFilter = new ComboBox { Location = new Point(205, 10), Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbTargetFilter.SelectedIndexChanged += (s, e) => RenderGrid();

        var lblCycle = new Label { Text = "Cycle:", AutoSize = true, Location = new Point(375, 12) };
        _cmbCycleFilter = new ComboBox { Location = new Point(420, 10), Width = 95, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbCycleFilter.Items.AddRange(new object[] { "All Cycles", "Week A", "Week B" });
        _cmbCycleFilter.SelectedIndex = 0;
        _cmbCycleFilter.SelectedIndexChanged += (s, e) => RenderGrid();

        var btnAssign = new Button { Text = "+ Assign Lesson", Location = new Point(525, 8), Width = 125, Height = 26, BackColor = Color.LightSteelBlue, FlatStyle = FlatStyle.System };
        btnAssign.Click += (s, e) => OpenAssignDialog(0, 1, null);

        var lblTip = new Label { Text = "(Drag & drop or double-click to edit)", AutoSize = true, Location = new Point(660, 13), ForeColor = Color.DimGray };

        topPanel.Controls.Add(lblView);
        topPanel.Controls.Add(_cmbViewMode);
        topPanel.Controls.Add(_cmbTargetFilter);
        topPanel.Controls.Add(lblCycle);
        topPanel.Controls.Add(_cmbCycleFilter);
        topPanel.Controls.Add(btnAssign);
        topPanel.Controls.Add(lblTip);

        _gridPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
            AutoScroll = true
        };

        this.Controls.Add(_gridPanel);
        this.Controls.Add(topPanel);
        topPanel.BringToFront();
    }

    private readonly System.ComponentModel.PropertyChangedEventHandler _appStatePropertyHandler;

    public TimetableGridView()
    {
        _appStatePropertyHandler = (s, e) =>
        {
            if (e.PropertyName == nameof(AppState.CurrentProject))
            {
                UpdateTargetFilter();
                RenderGrid();
            }
        };
        InitializeComponent();
        InitializeDataBindings();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            AppState.Instance.PropertyChanged -= _appStatePropertyHandler;
            _headerFont.Dispose();
            _cellFont.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeDataBindings()
    {
        AppState.Instance.PropertyChanged += _appStatePropertyHandler;
        UpdateTargetFilter();
        RenderGrid();
    }

    public void HighlightSlot(int dayId, int periodId, string? teacherId = null)
    {
        _highlightDay = dayId;
        _highlightPeriod = periodId;

        if (!string.IsNullOrEmpty(teacherId))
        {
            _cmbViewMode.SelectedIndex = 0;
            UpdateTargetFilter();
            var match = _cmbTargetFilter.Items.OfType<FilterItem>().FirstOrDefault(i => i.Id == teacherId);
            if (match != null) _cmbTargetFilter.SelectedItem = match;
        }

        RenderGrid();
    }

    private class FilterItem
    {
        public string? Id { get; set; }
        public string DisplayText { get; set; } = string.Empty;
        public override string ToString() => DisplayText;
    }

    private void UpdateTargetFilter()
    {
        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        var selectedId = (_cmbTargetFilter.SelectedItem as FilterItem)?.Id;
        _cmbTargetFilter.Items.Clear();

        var mode = (ViewModeOption)_cmbViewMode.SelectedIndex;

        if (mode == ViewModeOption.ByTeacher)
        {
            _cmbTargetFilter.Items.Add(new FilterItem { Id = null, DisplayText = "(All Teachers)" });
            foreach (var t in project.Teachers) _cmbTargetFilter.Items.Add(new FilterItem { Id = t.Id, DisplayText = $"{t.Name} ({t.Code})" });
        }
        else if (mode == ViewModeOption.ByRoom)
        {
            _cmbTargetFilter.Items.Add(new FilterItem { Id = null, DisplayText = "(All Rooms)" });
            foreach (var r in project.Rooms) _cmbTargetFilter.Items.Add(new FilterItem { Id = r.Id, DisplayText = $"{r.Code} - {r.Name}" });
        }
        else if (mode == ViewModeOption.ByClassGroup)
        {
            _cmbTargetFilter.Items.Add(new FilterItem { Id = null, DisplayText = "(All Classes)" });
            foreach (var c in project.ClassGroups) _cmbTargetFilter.Items.Add(new FilterItem { Id = c.Id, DisplayText = $"{c.YearGroup} {c.Name}" });
        }

        var match = _cmbTargetFilter.Items.OfType<FilterItem>().FirstOrDefault(i => i.Id == selectedId);
        if (match != null) _cmbTargetFilter.SelectedItem = match;
        else if (_cmbTargetFilter.Items.Count > 0) _cmbTargetFilter.SelectedIndex = 0;
    }

    private void RenderGrid()
    {
        if (InvokeRequired)
        {
            Invoke(new Action(RenderGrid));
            return;
        }

        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        var mode = (ViewModeOption)_cmbViewMode.SelectedIndex;
        var selectedFilterId = (_cmbTargetFilter.SelectedItem as FilterItem)?.Id;

        _gridPanel.SuspendLayout();
        try
        {
            DisposeControlTree(_gridPanel);
            _gridPanel.RowStyles.Clear();
            _gridPanel.ColumnStyles.Clear();

            var days = project.Cycle.DayNames;
            var periods = project.Cycle.Periods;

            if (days.Count == 0 || periods.Count == 0) return;

            _gridPanel.ColumnCount = days.Count + 1;
            _gridPanel.RowCount = periods.Count + 1;

            _gridPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            for (int i = 0; i < days.Count; i++) _gridPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / days.Count));

            // Fix Item 19: Use fixed Absolute height (~75px) so AutoScroll works when grid exceeds viewport
            _gridPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            for (int i = 0; i < periods.Count; i++) _gridPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 75));

            // Headers
            _gridPanel.Controls.Add(new Label { Text = "Time / Day", TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, Font = _headerFont }, 0, 0);

            for (int i = 0; i < days.Count; i++)
                _gridPanel.Controls.Add(new Label { Text = days[i], TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, Font = _headerFont }, i + 1, 0);

            for (int i = 0; i < periods.Count; i++)
                _gridPanel.Controls.Add(new Label { Text = $"{periods[i].Name}\n{periods[i].StartTime}-{periods[i].EndTime}", TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, Font = _headerFont }, 0, i + 1);

            // Filter assignments based on Mode and Selection
            var assignments = project.Assignments;

            if (selectedFilterId != null)
            {
                if (mode == ViewModeOption.ByTeacher) assignments = assignments.Where(a => a.TeacherId == selectedFilterId).ToList();
                else if (mode == ViewModeOption.ByRoom) assignments = assignments.Where(a => a.RoomId == selectedFilterId).ToList();
                else if (mode == ViewModeOption.ByClassGroup) assignments = assignments.Where(a => a.ClassGroupId == selectedFilterId).ToList();
            }

            if (_cmbCycleFilter.SelectedIndex == 1) assignments = assignments.Where(a => a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == WeekCycleOption.A).ToList();
            else if (_cmbCycleFilter.SelectedIndex == 2) assignments = assignments.Where(a => a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == WeekCycleOption.B).ToList();

            for (int dayIdx = 0; dayIdx < days.Count; dayIdx++)
            {
                for (int periodIdx = 0; periodIdx < periods.Count; periodIdx++)
                {
                    var period = periods[periodIdx];
                    var cellAssignments = assignments.Where(a => a.DayId == dayIdx && a.PeriodId == period.Id).ToList();

                    int targetDay = dayIdx;
                    int targetPeriod = period.Id;

                    var cellPanel = new Panel
                    {
                        Dock = DockStyle.Fill,
                        Margin = new Padding(0),
                        AllowDrop = !period.IsBreakOrLunch
                    };

                    if (!period.IsBreakOrLunch)
                    {
                        // OLE Drag Drop (Item 18)
                        cellPanel.DragEnter += (s, e) =>
                        {
                            if (e.Data != null && e.Data.GetDataPresent(typeof(LessonAssignment)))
                                e.Effect = DragDropEffects.Move;
                        };

                        cellPanel.DragDrop += (s, e) =>
                        {
                            if (e.Data != null && e.Data.GetData(typeof(LessonAssignment)) is LessonAssignment dragged)
                            {
                                var feasibility = _clashDetector.TestSlotPlacement(
                                    AppState.Instance.CurrentProject!, dragged.SubjectId, dragged.TeacherId, dragged.ClassGroupId, dragged.RoomId, targetDay, targetPeriod, dragged.WeekCycle, dragged.Id
                                );

                                if (feasibility != SlotPlacementFeasibility.Clash)
                                {
                                    var updated = dragged with { DayId = targetDay, PeriodId = targetPeriod };
                                    AppState.Instance.RemoveAssignment(dragged.Id);
                                    AppState.Instance.AddAssignment(updated);
                                }
                                else
                                {
                                    MessageBox.Show("Cannot drop lesson into conflicting slot (HARD CLASH).", "Move Rejected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                }
                            }
                        };
                    }

                    if (period.IsBreakOrLunch)
                    {
                        cellPanel.BackColor = Color.LightGray;
                        var lbl = new Label { Text = period.Name, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, ForeColor = Color.DimGray, Font = _headerFont };
                        cellPanel.Controls.Add(lbl);
                    }
                    else
                    {
                        if (!cellAssignments.Any())
                        {
                            cellPanel.DoubleClick += (s, e) => OpenAssignDialog(targetDay, targetPeriod, null);
                        }

                        bool isSlotHighlighted = _highlightDay == dayIdx && _highlightPeriod == period.Id;

                        foreach (var a in cellAssignments)
                        {
                            var subject = project.Subjects.FirstOrDefault(s => s.Id == a.SubjectId);
                            var teacher = project.Teachers.FirstOrDefault(t => t.Id == a.TeacherId);
                            var cls = project.ClassGroups.FirstOrDefault(c => c.Id == a.ClassGroupId);
                            var room = project.Rooms.FirstOrDefault(r => r.Id == a.RoomId);

                            var clash = AppState.Instance.Clashes.FirstOrDefault(c => c.AssignmentIds.Contains(a.Id));

                            Color bgColor = Color.FromArgb(229, 231, 235);
                            try
                            {
                                if (!string.IsNullOrWhiteSpace(subject?.Color))
                                    bgColor = ColorTranslator.FromHtml(subject.Color);
                            }
                            catch { }

                            if (clash != null)
                            {
                                // Do not tint the whole cell yellow for PPA variance, leave it up to the summary
                                if (clash.Type != ClashType.PPA_DEFICIT)
                                {
                                    bgColor = clash.Severity == ClashSeverity.HARD ? Color.LightCoral : Color.LightYellow;
                                }
                            }

                            // Search query match highlight
                            bool isSearchMatch = !string.IsNullOrWhiteSpace(_searchQuery) &&
                                                 ((subject?.Name.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ?? false) ||
                                                  (teacher?.Name.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ?? false) ||
                                                  (cls?.Name.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ?? false) ||
                                                  (room?.Code.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ?? false));

                            if (isSearchMatch) bgColor = Color.Yellow;

                            DockStyle blockDock = cellAssignments.Count == 1 ? DockStyle.Fill : DockStyle.Top;
                            int blockHeight = cellAssignments.Count == 1 ? 0 : Math.Max(25, 65 / cellAssignments.Count);

                            var block = new Panel
                            {
                                BackColor = isSlotHighlighted ? Color.Orange : bgColor,
                                Dock = blockDock,
                                Height = blockHeight,
                                Margin = new Padding(1),
                                BorderStyle = BorderStyle.FixedSingle
                            };

                            string lockIcon = (a.IsLocked ?? false) ? "🔒 " : "";
                            string infoText = mode switch
                            {
                                ViewModeOption.ByTeacher => $"{lockIcon}{subject?.Name ?? "Subj"}\n{cls?.Name ?? "?"}\nRoom: {room?.Code ?? "?"}",
                                ViewModeOption.ByRoom => $"{lockIcon}{subject?.Name ?? "Subj"}\n{teacher?.Code ?? "T"}\nClass: {cls?.Name ?? "?"}",
                                _ => $"{lockIcon}{subject?.Name ?? "Subj"}\n{teacher?.Code ?? "T"}\nRoom: {room?.Code ?? "?"}"
                            };

                            var lblInfo = new Label
                            {
                                Text = infoText,
                                TextAlign = ContentAlignment.MiddleCenter,
                                Dock = DockStyle.Fill,
                                Font = _cellFont
                            };

                            var cms = new ContextMenuStrip();
                            var currentAssignment = a;
                            cms.Items.Add("Edit Assignment...", null, (cs, ce) => OpenAssignDialog(targetDay, targetPeriod, currentAssignment));
                            cms.Items.Add("Clear Assignment", null, (cs, ce) => AppState.Instance.RemoveAssignment(currentAssignment.Id));

                            block.ContextMenuStrip = cms;
                            lblInfo.ContextMenuStrip = cms;

                            // MouseDown Drag Initiation with Thresholds (Fix Item 16)
                            Point dragStartPoint = Point.Empty;
                            bool isDragging = false;

                            void OnMouseDown(object? sender, MouseEventArgs e)
                            {
                                if (e.Button == MouseButtons.Left)
                                {
                                    dragStartPoint = e.Location;
                                    isDragging = false;
                                }
                            }

                            void OnMouseMove(object? sender, MouseEventArgs e)
                            {
                                if (e.Button == MouseButtons.Left && !isDragging)
                                {
                                    int dx = Math.Abs(e.Location.X - dragStartPoint.X);
                                    int dy = Math.Abs(e.Location.Y - dragStartPoint.Y);
                                    if (dx > SystemInformation.DragSize.Width || dy > SystemInformation.DragSize.Height)
                                    {
                                        isDragging = true;
                                        ((Control)sender!).DoDragDrop(currentAssignment, DragDropEffects.Move);
                                    }
                                }
                            }

                            block.MouseDown += OnMouseDown;
                            block.MouseMove += OnMouseMove;
                            lblInfo.MouseDown += OnMouseDown;
                            lblInfo.MouseMove += OnMouseMove;

                            block.DoubleClick += (s, e) => OpenAssignDialog(targetDay, targetPeriod, currentAssignment);
                            lblInfo.DoubleClick += (s, e) => OpenAssignDialog(targetDay, targetPeriod, currentAssignment);

                            block.Controls.Add(lblInfo);
                            cellPanel.Controls.Add(block);
                        }

                        // Cell Overflow Indicator
                        if (cellAssignments.Count > 3)
                        {
                            var lblOverflow = new Label
                            {
                                Text = $"+{cellAssignments.Count - 3} more...",
                                TextAlign = ContentAlignment.MiddleCenter,
                                Dock = DockStyle.Bottom,
                                Height = 15,
                                Font = new Font(SystemFonts.DefaultFont.FontFamily, 7, FontStyle.Italic),
                                ForeColor = Color.Gray,
                                BackColor = Color.Transparent
                            };
                            cellPanel.Controls.Add(lblOverflow);
                            lblOverflow.BringToFront();
                        }
                    }

                    _gridPanel.Controls.Add(cellPanel, dayIdx + 1, periodIdx + 1);
                }
            }
        }
        finally
        {
            _gridPanel.ResumeLayout(true);
        }
    }

    private static void DisposeControlTree(Control parent)
    {
        foreach (Control child in parent.Controls.Cast<Control>().ToList())
        {
            DisposeControlTree(child);
            if (child.ContextMenuStrip != null)
            {
                child.ContextMenuStrip.Dispose();
                child.ContextMenuStrip = null;
            }
            child.Dispose();
        }
        parent.Controls.Clear();
    }

    private void OpenAssignDialog(int dayId, int periodId, LessonAssignment? existing)
    {
        using var dlg = new AssignmentDialog(dayId, periodId, existing);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            var assignment = new LessonAssignment
            {
                Id = existing?.Id ?? Guid.NewGuid().ToString(),
                SubjectId = dlg.SubjectId,
                TeacherId = dlg.TeacherId,
                ClassGroupId = dlg.ClassGroupId,
                RoomId = dlg.RoomId,
                DayId = dlg.DayId,
                PeriodId = dlg.PeriodId,
                WeekCycle = dlg.WeekCycle,
                IsLocked = dlg.IsLocked
            };

            if (existing != null) AppState.Instance.RemoveAssignment(existing.Id);
            AppState.Instance.AddAssignment(assignment);
        }
    }
}
