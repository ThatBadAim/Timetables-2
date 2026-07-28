using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using NativeApp.State;
using NativeApp.Models;
using NativeApp.Services;
using NativeApp.Views;
using System.Linq;
using System.Collections.Generic;

namespace NativeApp;

public class MainForm : Form
{
    private TabControl _tabControl = new();
    private TabPage _tabOverview = new();
    private TabPage _tabTeachers = new();
    private TabPage _tabRooms = new();
    private TabPage _tabSubjects = new();
    private TabPage _tabClasses = new();
    private TabPage _tabClashes = new();
    private TabPage _tabAnalytics = new();

    private TimetableGridView _timetableGrid = new();
    private AnalyticsView _analyticsView = new();
    private DataGridView _dgvTeachers = new();
    private DataGridView _dgvRooms = new();
    private DataGridView _dgvSubjects = new();
    private DataGridView _dgvClasses = new();
    private DataGridView _dgvClashes = new();

    private Label _lblStatus = new();
    private MenuStrip _menuStrip = new();
    private TextBox _txtGlobalSearch = null!;

    private readonly CsvParserService _csvParserService;
    private readonly AutoSchedulerService _autoSchedulerService;
    private readonly ExportService _exportService;

    public MainForm()
    {
        _csvParserService = new CsvParserService();
        _autoSchedulerService = new AutoSchedulerService();
        _exportService = new ExportService();

        InitializeComponent();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            await InitializeDataBindingsAsync();

            // Show setup wizard if this is a brand new empty project
            if (AppState.Instance.CurrentProject != null && AppState.Instance.CurrentProject.Meta.SchoolName == "Demo Secondary School" && AppState.Instance.CurrentProject.Meta.Version == 1)
            {
                using var wizard = new SetupWizard();
                wizard.ShowDialog(this);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Initialization Error: {ex.Message}", "Initialization Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void InitializeComponent()
    {
        this.Text = "Native Timetable App";
        this.Size = new Size(1150, 820);
        this.StartPosition = FormStartPosition.CenterScreen;

        // Menu
        var fileMenu = new ToolStripMenuItem("File");
        var importMenu = new ToolStripMenuItem("Import CSV");

        var importTeachersItem = new ToolStripMenuItem("Import Teachers", null, (s, e) => ImportCsv(CsvTargetEntity.Teachers));
        var importRoomsItem = new ToolStripMenuItem("Import Rooms", null, (s, e) => ImportCsv(CsvTargetEntity.Rooms));
        var importSubjectsItem = new ToolStripMenuItem("Import Subjects", null, (s, e) => ImportCsv(CsvTargetEntity.Subjects));
        var importClassesItem = new ToolStripMenuItem("Import Classes", null, (s, e) => ImportCsv(CsvTargetEntity.ClassGroups));

        importMenu.DropDownItems.AddRange(new ToolStripItem[] {
            importTeachersItem, importRoomsItem, importSubjectsItem, importClassesItem
        });

        var fileNewItem = new ToolStripMenuItem("New Project", null, (s, e) => NewProject());
        var fileOpenItem = new ToolStripMenuItem("Open Project...", null, async (s, e) => await OpenProject());
        var fileSaveItem = new ToolStripMenuItem("Save", null, async (s, e) => await SaveProject());
        var fileSaveAsItem = new ToolStripMenuItem("Save As...", null, async (s, e) => await SaveProjectAs());

        var saveSnapshotItem = new ToolStripMenuItem("Save Version Snapshot...", null, async (s, e) => await SaveSnapshotDialog());
        var restoreSnapshotItem = new ToolStripMenuItem("Restore Version Snapshot...", null, async (s, e) => await RestoreSnapshotDialog());
        var exportHtmlItem = new ToolStripMenuItem("Export Master HTML Report...", null, (s, e) => ExportHtml());
        var printPreviewItem = new ToolStripMenuItem("Print Preview...", null, (s, e) => ShowPrintPreview());
        var exitItem = new ToolStripMenuItem("Exit", null, (s, e) => this.Close());

        var settingsItem = new ToolStripMenuItem("School & Cycle Settings...", null, (s, e) => OpenSettingsDialog());

        fileMenu.DropDownItems.Add(fileNewItem);
        fileMenu.DropDownItems.Add(fileOpenItem);
        fileMenu.DropDownItems.Add(fileSaveItem);
        fileMenu.DropDownItems.Add(fileSaveAsItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(settingsItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(importMenu);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(exportHtmlItem);
        fileMenu.DropDownItems.Add(printPreviewItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(saveSnapshotItem);
        fileMenu.DropDownItems.Add(restoreSnapshotItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(exitItem);

        _menuStrip.Items.Add(fileMenu);

        var editMenu = new ToolStripMenuItem("Edit");
        var undoItem = new ToolStripMenuItem("Undo", null, (s, e) => AppState.Instance.Undo());
        editMenu.DropDownItems.Add(undoItem);
        editMenu.DropDownOpening += (s, e) => undoItem.Enabled = AppState.Instance.CanUndo;
        _menuStrip.Items.Add(editMenu);

        this.MainMenuStrip = _menuStrip;
        this.Controls.Add(_menuStrip);

        _tabControl = new TabControl { Dock = DockStyle.Fill };

        _tabOverview = new TabPage("Overview Timetable");
        _tabTeachers = new TabPage("Teachers");
        _tabRooms = new TabPage("Rooms");
        _tabSubjects = new TabPage("Subjects");
        _tabClasses = new TabPage("Classes");
        _tabClashes = new TabPage("Clashes & Warnings");
        _tabAnalytics = new TabPage("📊 Analytics & Workload");

        _timetableGrid = new TimetableGridView();
        _tabOverview.Controls.Add(_timetableGrid);

        _analyticsView = new AnalyticsView();
        _tabAnalytics.Controls.Add(_analyticsView);

        // Build Entity Tabs with Toolbars
        var tbTeachers = CreateToolbar(() => AddTeacher(), () => EditTeacher(), () => DeleteTeacher());
        _dgvTeachers = CreateDataGridView();
        _tabTeachers.Controls.Add(_dgvTeachers);
        _tabTeachers.Controls.Add(tbTeachers);
        tbTeachers.BringToFront();

        var tbRooms = CreateToolbar(() => AddRoom(), () => EditRoom(), () => DeleteRoom());
        _dgvRooms = CreateDataGridView();
        _tabRooms.Controls.Add(_dgvRooms);
        _tabRooms.Controls.Add(tbRooms);
        tbRooms.BringToFront();

        var tbSubjects = CreateToolbar(() => AddSubject(), () => EditSubject(), () => DeleteSubject());
        _dgvSubjects = CreateDataGridView();
        _tabSubjects.Controls.Add(_dgvSubjects);
        _tabSubjects.Controls.Add(tbSubjects);
        tbSubjects.BringToFront();

        var tbClasses = CreateToolbar(() => AddClassGroup(), () => EditClassGroup(), () => DeleteClassGroup());
        _dgvClasses = CreateDataGridView();
        _tabClasses.Controls.Add(_dgvClasses);
        _tabClasses.Controls.Add(tbClasses);
        tbClasses.BringToFront();

        // Clashes Tab
        var tbClashes = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(5) };
        var btnJumpClash = new Button { Text = "🎯 Jump to Selected Clash", Location = new Point(10, 6), Width = 180 };
        var btnRefreshClashes = new Button { Text = "🔄 Refresh Clashes", Location = new Point(200, 6), Width = 140 };
        var lblClashTip = new Label { Text = "(Double-click clash row to inspect in Overview grid)", AutoSize = true, Location = new Point(350, 12), ForeColor = Color.DimGray };

        btnJumpClash.Click += (s, e) => JumpToSelectedClash();
        btnRefreshClashes.Click += (s, e) => UpdateUI();

        tbClashes.Controls.Add(btnJumpClash);
        tbClashes.Controls.Add(btnRefreshClashes);
        tbClashes.Controls.Add(lblClashTip);

        _dgvClashes = CreateDataGridView();
        _dgvClashes.CellDoubleClick += DgvClashes_CellDoubleClick;
        _tabClashes.Controls.Add(_dgvClashes);
        _tabClashes.Controls.Add(tbClashes);
        tbClashes.BringToFront();

        _tabControl.TabPages.Add(_tabOverview);
        _tabControl.TabPages.Add(_tabTeachers);
        _tabControl.TabPages.Add(_tabRooms);
        _tabControl.TabPages.Add(_tabSubjects);
        _tabControl.TabPages.Add(_tabClasses);
        _tabControl.TabPages.Add(_tabClashes);
        _tabControl.TabPages.Add(_tabAnalytics);

        // Top Quick Action Strip below Menu
        var quickActionStrip = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(5, 2, 5, 2) };
        var btnQuickImport = new ToolStripButton("📥 Import CSV", null, (s, e) => ImportCsv(CsvTargetEntity.Teachers));
        var btnAutoSchedule = new ToolStripButton("🤖 Auto-Schedule", null, (s, e) => RunAutoSchedule());
        var btnExportHtml = new ToolStripButton("📄 Export HTML", null, (s, e) => ExportHtml());
        var btnPrint = new ToolStripButton("🖨️ Print Preview", null, (s, e) => ShowPrintPreview());
        var btnQuickSaveSnap = new ToolStripButton("💾 Save Snapshot", null, async (s, e) => await SaveSnapshotDialog());
        var btnQuickRestoreSnap = new ToolStripButton("↺ Restore Snapshot", null, async (s, e) => await RestoreSnapshotDialog());

        quickActionStrip.Items.Add(btnQuickImport);
        quickActionStrip.Items.Add(new ToolStripSeparator());
        quickActionStrip.Items.Add(btnAutoSchedule);
        quickActionStrip.Items.Add(new ToolStripSeparator());
        quickActionStrip.Items.Add(btnExportHtml);
        quickActionStrip.Items.Add(btnPrint);
        quickActionStrip.Items.Add(new ToolStripSeparator());
        quickActionStrip.Items.Add(btnQuickSaveSnap);
        quickActionStrip.Items.Add(btnQuickRestoreSnap);

        // Search Input Box in ToolStrip
        var lblSearch = new ToolStripLabel("  🔍 Search:");
        _txtGlobalSearch = new TextBox { Width = 140 };

        var searchTimer = new System.Windows.Forms.Timer { Interval = 300 };
        searchTimer.Tick += (s, e) =>
        {
            searchTimer.Stop();
            _timetableGrid.SearchQuery = _txtGlobalSearch.Text.Trim();
        };

        _txtGlobalSearch.TextChanged += (s, e) =>
        {
            searchTimer.Stop();
            searchTimer.Start();
        };

        var hostSearch = new ToolStripControlHost(_txtGlobalSearch);
        quickActionStrip.Items.Add(lblSearch);
        quickActionStrip.Items.Add(hostSearch);

        // Status Label
        _lblStatus = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 30,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.LightGray
        };

        this.Controls.Add(_tabControl);
        this.Controls.Add(quickActionStrip);
        this.Controls.Add(_lblStatus);
    }

    private Panel CreateToolbar(Action onAdd, Action onEdit, Action onDelete)
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(5) };
        var btnAdd = new Button { Text = "+ Add", Location = new Point(10, 6), Width = 75 };
        var btnEdit = new Button { Text = "✏️ Edit", Location = new Point(95, 6), Width = 75 };
        var btnDelete = new Button { Text = "🗑️ Delete", Location = new Point(180, 6), Width = 75 };

        btnAdd.Click += (s, e) => onAdd();
        btnEdit.Click += (s, e) => onEdit();
        btnDelete.Click += (s, e) => onDelete();

        panel.Controls.Add(btnAdd);
        panel.Controls.Add(btnEdit);
        panel.Controls.Add(btnDelete);
        return panel;
    }

    private DataGridView CreateDataGridView()
    {
        return new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };
    }

    private async System.Threading.Tasks.Task InitializeDataBindingsAsync()
    {
        AppState.Instance.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(AppState.CurrentProject) ||
                e.PropertyName == nameof(AppState.Clashes) ||
                e.PropertyName == nameof(AppState.LastSaveError) ||
                e.PropertyName == nameof(AppState.LastLoadMessage) ||
                e.PropertyName == nameof(AppState.IsDirty))
            {
                UpdateUI();
            }
        };

        await AppState.Instance.InitializeAsync();
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (InvokeRequired)
        {
            Invoke(new Action(UpdateUI));
            return;
        }

        if (!string.IsNullOrEmpty(AppState.Instance.LastSaveError))
        {
            _lblStatus.Text = $"⚠️ Save Warning: {AppState.Instance.LastSaveError}";
            _lblStatus.BackColor = Color.LightCoral;
        }
        else if (!string.IsNullOrEmpty(AppState.Instance.LastLoadMessage))
        {
            _lblStatus.Text = $"⚠️ Notice: {AppState.Instance.LastLoadMessage}";
            _lblStatus.BackColor = Color.LightYellow;
        }

        var project = AppState.Instance.CurrentProject;
        if (project != null)
        {
            var clashes = AppState.Instance.Clashes;
            if (string.IsNullOrEmpty(AppState.Instance.LastSaveError) && string.IsNullOrEmpty(AppState.Instance.LastLoadMessage))
            {
                string dirtyMark = AppState.Instance.IsDirty ? "*" : "";
                _lblStatus.Text = $"Project: {project.Meta.SchoolName}{dirtyMark} | Active Clashes: {clashes.Count}";
                _lblStatus.BackColor = Color.LightGray;
            }

            _dgvTeachers.DataSource = null;
            _dgvTeachers.DataSource = project.Teachers.Select(t => new TeacherRowViewModel
            {
                Code = t.Code,
                Name = t.Name,
                Qualifications = string.Join(", ", t.Qualifications.Select(q => $"{project.Subjects.FirstOrDefault(s => s.Id == q.SubjectId)?.Name ?? "Unknown"} ({q.Proficiency})")),
                MaxPeriodsPerDay = t.MaxPeriodsPerDay,
                MaxPeriodsPerWeek = t.MaxPeriodsPerWeek,
                TargetPpaPeriods = t.TargetPpaPeriods,
                RawTeacher = t
            }).ToList();
            if (_dgvTeachers.Columns["RawTeacher"] != null) _dgvTeachers.Columns["RawTeacher"]!.Visible = false;

            _dgvRooms.DataSource = null;
            _dgvRooms.DataSource = project.Rooms.Select(r => new RoomRowViewModel
            {
                Code = r.Code,
                Name = r.Name,
                Capacity = r.Capacity,
                SpecialistCapabilities = string.Join(", ", r.Tags),
                RawRoom = r
            }).ToList();
            if (_dgvRooms.Columns["RawRoom"] != null) _dgvRooms.Columns["RawRoom"]!.Visible = false;

            _dgvSubjects.DataSource = null;
            _dgvSubjects.DataSource = project.Subjects.Select(s => new SubjectRowViewModel
            {
                Code = s.Code,
                Name = s.Name,
                Department = s.Department ?? "General",
                Color = s.Color,
                RequiredRoomTag = s.RequiredRoomTag?.ToString() ?? "None",
                RawSubject = s
            }).ToList();
            if (_dgvSubjects.Columns["RawSubject"] != null) _dgvSubjects.Columns["RawSubject"]!.Visible = false;

            _dgvClasses.DataSource = null;
            _dgvClasses.DataSource = project.ClassGroups.Select(c => new ClassRowViewModel
            {
                YearGroup = c.YearGroup,
                Name = c.Name,
                StudentCount = c.StudentCount,
                RawClassGroup = c
            }).ToList();
            if (_dgvClasses.Columns["RawClassGroup"] != null) _dgvClasses.Columns["RawClassGroup"]!.Visible = false;

            _dgvClashes.DataSource = null;
            _dgvClashes.DataSource = clashes.Select(c => new ClashRowViewModel
            {
                Severity = c.Severity.ToString(),
                Type = c.Type.ToString(),
                Message = c.Message,
                Entity = c.EntityName ?? "-",
                Day = c.DayId.HasValue && c.DayId.Value < project.Cycle.DayNames.Count ? project.Cycle.DayNames[c.DayId.Value] : "All Days",
                Period = c.PeriodId.HasValue && c.PeriodId.Value > 0 ? $"Period {c.PeriodId.Value}" : "All Day",
                RawClash = c
            }).ToList();

            if (_dgvClashes.Columns["RawClash"] != null)
                _dgvClashes.Columns["RawClash"]!.Visible = false;
        }
    }

    private void OpenSettingsDialog()
    {
        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        using var dlg = new SettingsDialog(project);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            AppState.Instance.UpdateProject(dlg.ProjectResult);
            MessageBox.Show("School & Cycle Settings updated successfully!", "Settings Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void RunAutoSchedule()
    {
        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        var (updatedProject, res) = _autoSchedulerService.RunAutoSchedule(project);
        if (res.AssignmentsCreated > 0)
        {
            AppState.Instance.UpdateProject(updatedProject);
        }

        string msg = $"Auto-Scheduler Complete!\n\n• Assignments Created: {res.AssignmentsCreated}\n• Soft Warnings: {res.WarningsEncountered}\n\n" + string.Join("\n", res.LogMessages.Take(10));
        MessageBox.Show(msg, "Auto-Scheduler Result", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void NewProject()
    {
        if (AppState.Instance.IsDirty)
        {
            var res = MessageBox.Show("You have unsaved changes. Create new project anyway?", "Unsaved Changes", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (res != DialogResult.Yes) return;
        }

        // Initialize empty project
        var project = new TimetableProject
        {
            Meta = new ProjectMeta
            {
                Id = Guid.NewGuid().ToString(),
                SchoolName = "New Project",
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
            }
        };

        AppState.Instance.UpdateProject(project);
    }

    private async System.Threading.Tasks.Task OpenProject()
    {
        if (AppState.Instance.IsDirty)
        {
            var res = MessageBox.Show("You have unsaved changes. Open another project anyway?", "Unsaved Changes", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (res != DialogResult.Yes) return;
        }

        using var ofd = new OpenFileDialog { Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*", Title = "Open Project" };
        if (ofd.ShowDialog() == DialogResult.OK)
        {
            var content = File.ReadAllText(ofd.FileName);
            try
            {
                var project = System.Text.Json.JsonSerializer.Deserialize<TimetableProject>(content);
                if (project != null)
                {
                    AppState.Instance.UpdateProject(project);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to open project: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async System.Threading.Tasks.Task SaveProject()
    {
        await AppState.Instance.SaveStateAsync();
        MessageBox.Show("Project saved successfully.", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async System.Threading.Tasks.Task SaveProjectAs()
    {
        using var sfd = new SaveFileDialog { Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*", Title = "Save Project As..." };
        if (sfd.ShowDialog() == DialogResult.OK)
        {
            var project = AppState.Instance.CurrentProject;
            if (project != null)
            {
                var content = System.Text.Json.JsonSerializer.Serialize(project, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(sfd.FileName, content);
                MessageBox.Show("Project exported successfully.", "Saved As", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }

    private void ExportHtml()
    {
        var project = AppState.Instance.CurrentProject;
        if (project == null) return;
        _exportService.ExportToHtmlFile(project);
    }

    private void ShowPrintPreview()
    {
        var project = AppState.Instance.CurrentProject;
        if (project == null) return;
        _exportService.ShowPrintPreview(project);
    }

    private void DgvClashes_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0) return;
        JumpToSelectedClash();
    }

    private void JumpToSelectedClash()
    {
        if (_dgvClashes.SelectedRows.Count == 0) return;
        if (_dgvClashes.SelectedRows[0].DataBoundItem is ClashRowViewModel vm && vm.RawClash != null)
        {
            var clash = vm.RawClash;
            _tabControl.SelectedTab = _tabOverview;
            var project = AppState.Instance.CurrentProject;
            var firstAssignment = project?.Assignments.FirstOrDefault(a => clash.AssignmentIds.Contains(a.Id));
            _timetableGrid.HighlightSlot(clash.DayId ?? 0, clash.PeriodId ?? 1, firstAssignment?.TeacherId);
        }
    }

    // --- Entity CRUD Operations ---
    private void AddTeacher()
    {
        using var dlg = new EntityEditDialogs.TeacherEditDialog();
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            var project = AppState.Instance.CurrentProject;
            if (project == null) return;

            var newTeachers = new List<Teacher>(project.Teachers) { dlg.TeacherResult };
            AppState.Instance.UpdateProject(project with { Teachers = newTeachers });
        }
    }

    private void EditTeacher()
    {
        if (_dgvTeachers.SelectedRows.Count == 0) return;
        var selected = (_dgvTeachers.SelectedRows[0].DataBoundItem as TeacherRowViewModel)?.RawTeacher;
        if (selected == null) return;

        using var dlg = new EntityEditDialogs.TeacherEditDialog(selected);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            var project = AppState.Instance.CurrentProject;
            if (project == null) return;

            var newTeachers = project.Teachers.Select(t => t.Id == selected.Id ? dlg.TeacherResult : t).ToList();
            AppState.Instance.UpdateProject(project with { Teachers = newTeachers });
        }
    }

    private void DeleteTeacher()
    {
        if (_dgvTeachers.SelectedRows.Count == 0) return;
        var selected = (_dgvTeachers.SelectedRows[0].DataBoundItem as TeacherRowViewModel)?.RawTeacher;
        if (selected == null) return;

        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        int affectedLessons = project.Assignments.Count(a => a.TeacherId == selected.Id);
        string warning = affectedLessons > 0
            ? $"Delete teacher '{selected.Name}'?\n\nWarning: This will permanently delete {affectedLessons} lessons taught by this teacher."
            : $"Delete teacher '{selected.Name}'?";

        if (MessageBox.Show(warning, "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
        {
            var newTeachers = project.Teachers.Where(t => t.Id != selected.Id).ToList();
            var newAssignments = project.Assignments.Where(a => a.TeacherId != selected.Id).ToList();
            AppState.Instance.UpdateProject(project with { Teachers = newTeachers, Assignments = newAssignments });
        }
    }

    private void AddRoom()
    {
        using var dlg = new EntityEditDialogs.RoomEditDialog();
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            var project = AppState.Instance.CurrentProject;
            if (project == null) return;

            var newRooms = new List<Room>(project.Rooms) { dlg.RoomResult };
            AppState.Instance.UpdateProject(project with { Rooms = newRooms });
        }
    }

    private void EditRoom()
    {
        if (_dgvRooms.SelectedRows.Count == 0) return;
        var selected = (_dgvRooms.SelectedRows[0].DataBoundItem as RoomRowViewModel)?.RawRoom;
        if (selected == null) return;

        using var dlg = new EntityEditDialogs.RoomEditDialog(selected);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            var project = AppState.Instance.CurrentProject;
            if (project == null) return;

            var newRooms = project.Rooms.Select(r => r.Id == selected.Id ? dlg.RoomResult : r).ToList();
            AppState.Instance.UpdateProject(project with { Rooms = newRooms });
        }
    }

    private void DeleteRoom()
    {
        if (_dgvRooms.SelectedRows.Count == 0) return;
        var selected = (_dgvRooms.SelectedRows[0].DataBoundItem as RoomRowViewModel)?.RawRoom;
        if (selected == null) return;

        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        int affectedLessons = project.Assignments.Count(a => a.RoomId == selected.Id);
        string warning = affectedLessons > 0
            ? $"Delete room '{selected.Code}'?\n\nWarning: This will unassign {affectedLessons} lessons currently scheduled in this room."
            : $"Delete room '{selected.Code}'?";

        if (MessageBox.Show(warning, "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
        {
            var newRooms = project.Rooms.Where(r => r.Id != selected.Id).ToList();
            var newAssignments = project.Assignments.Select(a => a.RoomId == selected.Id ? a with { RoomId = null } : a).ToList();
            AppState.Instance.UpdateProject(project with { Rooms = newRooms, Assignments = newAssignments });
        }
    }

    private void AddSubject()
    {
        using var dlg = new EntityEditDialogs.SubjectEditDialog();
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            var project = AppState.Instance.CurrentProject;
            if (project == null) return;

            var newSubjects = new List<Subject>(project.Subjects) { dlg.SubjectResult };
            AppState.Instance.UpdateProject(project with { Subjects = newSubjects });
        }
    }

    private void EditSubject()
    {
        if (_dgvSubjects.SelectedRows.Count == 0) return;
        var selected = (_dgvSubjects.SelectedRows[0].DataBoundItem as SubjectRowViewModel)?.RawSubject;
        if (selected == null) return;

        using var dlg = new EntityEditDialogs.SubjectEditDialog(selected);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            var project = AppState.Instance.CurrentProject;
            if (project == null) return;

            var newSubjects = project.Subjects.Select(s => s.Id == selected.Id ? dlg.SubjectResult : s).ToList();
            AppState.Instance.UpdateProject(project with { Subjects = newSubjects });
        }
    }

    private void DeleteSubject()
    {
        if (_dgvSubjects.SelectedRows.Count == 0) return;
        var selected = (_dgvSubjects.SelectedRows[0].DataBoundItem as SubjectRowViewModel)?.RawSubject;
        if (selected == null) return;

        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        int affectedLessons = project.Assignments.Count(a => a.SubjectId == selected.Id);
        string warning = affectedLessons > 0
            ? $"Delete subject '{selected.Name}'?\n\nWarning: This will permanently delete {affectedLessons} lessons scheduled for this subject."
            : $"Delete subject '{selected.Name}'?";

        if (MessageBox.Show(warning, "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
        {
            var newSubjects = project.Subjects.Where(s => s.Id != selected.Id).ToList();
            var newAssignments = project.Assignments.Where(a => a.SubjectId != selected.Id).ToList();
            AppState.Instance.UpdateProject(project with { Subjects = newSubjects, Assignments = newAssignments });
        }
    }

    private void AddClassGroup()
    {
        using var dlg = new EntityEditDialogs.ClassGroupEditDialog();
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            var project = AppState.Instance.CurrentProject;
            if (project == null) return;

            var newClasses = new List<ClassGroup>(project.ClassGroups) { dlg.ClassResult };
            AppState.Instance.UpdateProject(project with { ClassGroups = newClasses });
        }
    }

    private void EditClassGroup()
    {
        if (_dgvClasses.SelectedRows.Count == 0) return;
        var selected = (_dgvClasses.SelectedRows[0].DataBoundItem as ClassRowViewModel)?.RawClassGroup;
        if (selected == null) return;

        using var dlg = new EntityEditDialogs.ClassGroupEditDialog(selected);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            var project = AppState.Instance.CurrentProject;
            if (project == null) return;

            var newClasses = project.ClassGroups.Select(c => c.Id == selected.Id ? dlg.ClassResult : c).ToList();
            AppState.Instance.UpdateProject(project with { ClassGroups = newClasses });
        }
    }

    private void DeleteClassGroup()
    {
        if (_dgvClasses.SelectedRows.Count == 0) return;
        var selected = (_dgvClasses.SelectedRows[0].DataBoundItem as ClassRowViewModel)?.RawClassGroup;
        if (selected == null) return;

        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        int affectedLessons = project.Assignments.Count(a => a.ClassGroupId == selected.Id);
        string warning = affectedLessons > 0
            ? $"Delete class group '{selected.Name}'?\n\nWarning: This will permanently delete {affectedLessons} lessons scheduled for this class."
            : $"Delete class group '{selected.Name}'?";

        if (MessageBox.Show(warning, "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
        {
            var newClasses = project.ClassGroups.Where(c => c.Id != selected.Id).ToList();
            var newAssignments = project.Assignments.Where(a => a.ClassGroupId != selected.Id).ToList();
            AppState.Instance.UpdateProject(project with { ClassGroups = newClasses, Assignments = newAssignments });
        }
    }

    // --- Snapshot Management ---
    private async System.Threading.Tasks.Task SaveSnapshotDialog()
    {
        string label = Microsoft.VisualBasic.Interaction.InputBox("Enter a description/label for this snapshot:", "Save Version Snapshot", "Version Snapshot " + DateTime.Now.ToString("g"));
        if (!string.IsNullOrWhiteSpace(label))
        {
            await AppState.Instance.CreateSnapshotAsync(label);
            MessageBox.Show("Snapshot saved successfully!", "Snapshot Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async System.Threading.Tasks.Task RestoreSnapshotDialog()
    {
        var snapshots = await AppState.Instance.GetSnapshotsAsync();
        if (!snapshots.Any())
        {
            MessageBox.Show("No saved snapshots found.", "Restore Snapshot", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new Form { Text = "Manage / Restore Version Snapshots", Size = new Size(500, 360), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog };
        var lst = new ListBox { Dock = DockStyle.Fill, DisplayMember = "DisplayText" };

        void RefreshList()
        {
            var items = snapshots.Select(s =>
            {
                string displayTime = DateTimeOffset.TryParse(s.Timestamp, out var dto) ? dto.ToLocalTime().ToString("g") : s.Timestamp;
                return new { DisplayText = $"{displayTime} - {s.Label}", Snapshot = s };
            }).ToList();
            lst.DataSource = null;
            lst.DataSource = items;
            lst.DisplayMember = "DisplayText";
        }
        RefreshList();

        var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 45, Padding = new Padding(5) };
        var btnRestore = new Button { Text = "↺ Restore Selected", Location = new Point(10, 8), Width = 150, Height = 30 };
        var btnDelete = new Button { Text = "🗑️ Delete Selected", Location = new Point(170, 8), Width = 150, Height = 30 };
        var btnClose = new Button { Text = "Close", DialogResult = DialogResult.Cancel, Location = new Point(380, 8), Width = 90, Height = 30 };

        btnDelete.Click += async (s, e) =>
        {
            if (lst.SelectedItem == null) return;
            var dynamicItem = lst.SelectedItem;
            var prop = dynamicItem.GetType().GetProperty("Snapshot");
            var snap = prop?.GetValue(dynamicItem) as ProjectSnapshot;
            if (snap != null && MessageBox.Show($"Delete snapshot '{snap.Label}'?", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                await AppState.Instance.DeleteSnapshotAsync(snap.Id);
                snapshots = await AppState.Instance.GetSnapshotsAsync();
                RefreshList();
            }
        };

        btnRestore.Click += async (s, e) =>
        {
            if (lst.SelectedItem == null) return;
            var dynamicItem = lst.SelectedItem;
            var prop = dynamicItem.GetType().GetProperty("Snapshot");
            var snap = prop?.GetValue(dynamicItem) as ProjectSnapshot;
            if (snap != null && MessageBox.Show($"Are you sure you want to restore snapshot '{snap.Label}'?\nAn auto-backup of your current project will be created automatically.", "Confirm Snapshot Restore", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                await AppState.Instance.RestoreSnapshotAsync(snap);
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
                MessageBox.Show($"Restored snapshot '{snap.Label}'!", "Snapshot Restored", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        };

        pnlBottom.Controls.Add(btnRestore);
        pnlBottom.Controls.Add(btnDelete);
        pnlBottom.Controls.Add(btnClose);

        dlg.Controls.Add(lst);
        dlg.Controls.Add(pnlBottom);
        dlg.ShowDialog();
    }

    private void ImportCsv(CsvTargetEntity targetEntity)
    {
        using var openFileDialog = new OpenFileDialog
        {
            Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*",
            Title = $"Import {targetEntity}",
            CheckFileExists = true
        };

        if (openFileDialog.ShowDialog() == DialogResult.OK)
        {
            try
            {
                string csvText = File.ReadAllText(openFileDialog.FileName);
                var result = _csvParserService.ParseCsvText(csvText);

                if (result.Errors.Any())
                {
                    MessageBox.Show($"Errors occurred during parsing:\n{string.Join("\n", result.Errors)}", "Import Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var suggestedMappings = _csvParserService.AutoSuggestMappings(result.Headers, targetEntity);
                using var mapDlg = new CsvMappingDialog(result.Headers, targetEntity, suggestedMappings);
                if (mapDlg.ShowDialog() != DialogResult.OK) return;

                var mappings = mapDlg.ConfirmedMappings;
                var project = AppState.Instance.CurrentProject;
                if (project == null) return;

                var existingCodes = targetEntity switch
                {
                    CsvTargetEntity.Teachers => project.Teachers.Select(t => t.Code).ToHashSet(StringComparer.OrdinalIgnoreCase),
                    CsvTargetEntity.Rooms => project.Rooms.Select(r => r.Code).ToHashSet(StringComparer.OrdinalIgnoreCase),
                    CsvTargetEntity.Subjects => project.Subjects.Select(s => s.Code).ToHashSet(StringComparer.OrdinalIgnoreCase),
                    CsvTargetEntity.ClassGroups => project.ClassGroups.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase),
                    _ => new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
                };

                var issues = _csvParserService.ValidateMappedRows(result.Rows, mappings, targetEntity, existingCodes);

                if (issues.Any(i => i.Severity == IssueSeverity.ERROR))
                {
                    var errorMsgs = issues.Where(i => i.Severity == IssueSeverity.ERROR).Select(i => $"Row {i.Row}: {i.Message}");
                    MessageBox.Show($"Validation Errors:\n{string.Join("\n", errorMsgs)}", "Validation Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var parsedData = _csvParserService.ProcessCsvImport(result.Rows, mappings, targetEntity);

                bool updateExisting = false;
                if (issues.Any(i => i.Severity == IssueSeverity.WARNING && i.Message.Contains("already exists")))
                {
                    var resultDialog = MessageBox.Show(
                        "Some records already exist with the same Code/Name. Do you want to update them with the new data from the CSV?\n\nYes = Update existing records\nNo = Skip duplicates and append only new ones",
                        "Duplicate Records Detected", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

                    if (resultDialog == DialogResult.Cancel) return;
                    updateExisting = resultDialog == DialogResult.Yes;
                }

                var newProject = project with
                {
                    Teachers = new List<Teacher>(project.Teachers),
                    Rooms = new List<Room>(project.Rooms),
                    Subjects = new List<Subject>(project.Subjects),
                    ClassGroups = new List<ClassGroup>(project.ClassGroups)
                };

                if (targetEntity == CsvTargetEntity.Teachers && parsedData.Teachers != null)
                {
                    foreach(var t in parsedData.Teachers)
                    {
                        var idx = newProject.Teachers.FindIndex(x => x.Code.Equals(t.Code, StringComparison.OrdinalIgnoreCase));
                        if (idx >= 0)
                        {
                            if (updateExisting) newProject.Teachers[idx] = t with { Id = newProject.Teachers[idx].Id };
                        }
                        else newProject.Teachers.Add(t);
                    }
                }
                else if (targetEntity == CsvTargetEntity.Rooms && parsedData.Rooms != null)
                {
                    foreach(var r in parsedData.Rooms)
                    {
                        var idx = newProject.Rooms.FindIndex(x => x.Code.Equals(r.Code, StringComparison.OrdinalIgnoreCase));
                        if (idx >= 0)
                        {
                            if (updateExisting) newProject.Rooms[idx] = r with { Id = newProject.Rooms[idx].Id };
                        }
                        else newProject.Rooms.Add(r);
                    }
                }
                else if (targetEntity == CsvTargetEntity.Subjects && parsedData.Subjects != null)
                {
                    foreach(var s in parsedData.Subjects)
                    {
                        var idx = newProject.Subjects.FindIndex(x => x.Code.Equals(s.Code, StringComparison.OrdinalIgnoreCase));
                        if (idx >= 0)
                        {
                            if (updateExisting) newProject.Subjects[idx] = s with { Id = newProject.Subjects[idx].Id };
                        }
                        else newProject.Subjects.Add(s);
                    }
                }
                else if (targetEntity == CsvTargetEntity.ClassGroups && parsedData.ClassGroups != null)
                {
                    foreach(var c in parsedData.ClassGroups)
                    {
                        var idx = newProject.ClassGroups.FindIndex(x => x.Name.Equals(c.Name, StringComparison.OrdinalIgnoreCase));
                        if (idx >= 0)
                        {
                            if (updateExisting) newProject.ClassGroups[idx] = c with { Id = newProject.ClassGroups[idx].Id };
                        }
                        else newProject.ClassGroups.Add(c);
                    }
                }

                AppState.Instance.UpdateProject(newProject);
                MessageBox.Show($"{targetEntity} imported successfully!", "Import Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"An error occurred while importing: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
