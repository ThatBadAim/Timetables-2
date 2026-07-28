using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NativeApp.Models;
using NativeApp.State;

namespace NativeApp.Views;

public class SetupWizard : Form
{
    private TabControl _wizardTabs = null!;
    private TabPage _tabCycle = null!;
    private TabPage _tabRooms = null!;
    private TabPage _tabStaff = null!;
    private TabPage _tabCurriculum = null!;

    private Button _btnNext = null!;
    private Button _btnPrev = null!;

    public SetupWizard()
    {
        InitializeComponent();
        BuildCyclePanel();
        BuildRoomsPanel();
        BuildStaffPanel();
        BuildCurriculumPanel();
    }

    private void InitializeComponent()
    {
        this.Text = "Timetable Setup Wizard";
        this.Size = new Size(800, 600);
        this.StartPosition = FormStartPosition.CenterParent;
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.MaximizeBox = false;

        _wizardTabs = new TabControl { Dock = DockStyle.Fill };
        _wizardTabs.Appearance = TabAppearance.FlatButtons;
        _wizardTabs.ItemSize = new Size(0, 1);
        _wizardTabs.SizeMode = TabSizeMode.Fixed;

        _tabCycle = new TabPage("1. Cycle & Time");
        _tabRooms = new TabPage("2. Rooms");
        _tabStaff = new TabPage("3. Staff");
        _tabCurriculum = new TabPage("4. Curriculum");

        _wizardTabs.TabPages.Add(_tabCycle);
        _wizardTabs.TabPages.Add(_tabRooms);
        _wizardTabs.TabPages.Add(_tabStaff);
        _wizardTabs.TabPages.Add(_tabCurriculum);

        var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 50 };

        _btnPrev = new Button { Text = "< Previous", Location = new Point(550, 10), Width = 100, Enabled = false };
        _btnPrev.Click += (s, e) => { if (_wizardTabs.SelectedIndex > 0) _wizardTabs.SelectedIndex--; UpdateButtons(); };

        _btnNext = new Button { Text = "Next >", Location = new Point(660, 10), Width = 100 };
        _btnNext.Click += (s, e) =>
        {
            if (_wizardTabs.SelectedIndex < _wizardTabs.TabCount - 1)
            {
                _wizardTabs.SelectedIndex++;
                UpdateButtons();
            }
            else
            {
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
        };

        pnlBottom.Controls.Add(_btnPrev);
        pnlBottom.Controls.Add(_btnNext);

        this.Controls.Add(_wizardTabs);
        this.Controls.Add(pnlBottom);
    }

    private void UpdateButtons()
    {
        _btnPrev.Enabled = _wizardTabs.SelectedIndex > 0;
        _btnNext.Text = _wizardTabs.SelectedIndex == _wizardTabs.TabCount - 1 ? "Finish" : "Next >";
    }

    private void BuildRoomsPanel()
    {
        var lblTitle = new Label { Text = "Step 2: Room & Facility Setup", Font = new Font(this.Font, FontStyle.Bold), Location = new Point(20, 20), AutoSize = true };

        var lblInfo = new Label { Text = "You can add your rooms here or import them from a CSV later in the main application.", Location = new Point(20, 50), AutoSize = true, ForeColor = Color.DimGray };

        var lblPlaceholder = new Label { Text = "(Room management UI placeholder. Use the main app for full CRUD.)", Location = new Point(20, 100), AutoSize = true, Font = new Font(this.Font, FontStyle.Italic) };

        _tabRooms.Controls.AddRange(new Control[] { lblTitle, lblInfo, lblPlaceholder });
    }

    private void BuildStaffPanel()
    {
        var lblTitle = new Label { Text = "Step 3: Staffing Setup", Font = new Font(this.Font, FontStyle.Bold), Location = new Point(20, 20), AutoSize = true };

        var lblInfo = new Label { Text = "You can add your staff here or import them from a CSV later in the main application.", Location = new Point(20, 50), AutoSize = true, ForeColor = Color.DimGray };

        var lblPlaceholder = new Label { Text = "(Staff management UI placeholder. Use the main app for full CRUD.)", Location = new Point(20, 100), AutoSize = true, Font = new Font(this.Font, FontStyle.Italic) };

        _tabStaff.Controls.AddRange(new Control[] { lblTitle, lblInfo, lblPlaceholder });
    }

    private void BuildCurriculumPanel()
    {
        var project = AppState.Instance.CurrentProject;
        if (project == null) return;

        var lblTitle = new Label { Text = "Step 4: Curriculum Requirements", Font = new Font(this.Font, FontStyle.Bold), Location = new Point(20, 20), AutoSize = true };

        var lblInfo = new Label { Text = "Define the number of periods each year group needs for each subject. You can edit advanced details (like preferred teachers) by double-clicking a cell later.", Location = new Point(20, 50), AutoSize = true, ForeColor = Color.DimGray };

        var dgvMatrix = new DataGridView
        {
            Location = new Point(20, 80),
            Size = new Size(740, 400),
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.CellSelect
        };

        dgvMatrix.Columns.Add("SubjectId", "Subject ID");
        dgvMatrix.Columns["SubjectId"]!.Visible = false;
        dgvMatrix.Columns.Add("SubjectName", "Subject");
        dgvMatrix.Columns["SubjectName"]!.ReadOnly = true;

        var distinctYears = project.ClassGroups.Select(c => c.YearGroup).Distinct().OrderBy(y => y).ToList();
        foreach (var year in distinctYears)
        {
            dgvMatrix.Columns.Add($"Year_{year}", year);
        }

        foreach (var subject in project.Subjects)
        {
            var rowValues = new List<object> { subject.Id, subject.Name };
            foreach (var year in distinctYears)
            {
                var reqs = project.CurriculumRequirements.Where(r => r.SubjectId == subject.Id && project.ClassGroups.Any(c => c.Id == r.ClassGroupId && c.YearGroup == year)).ToList();
                // Simplified assumption for the matrix view: requirements are consistent across all classes in a year group.
                if (reqs.Any())
                {
                    rowValues.Add(reqs.First().PeriodsPerWeek.ToString());
                }
                else
                {
                    rowValues.Add("");
                }
            }
            dgvMatrix.Rows.Add(rowValues.ToArray());
        }

        dgvMatrix.CellValueChanged += (s, e) =>
        {
             // Placeholder for cell value changed logic.
             // In a full implementation this would update project.CurriculumRequirements
             // parsing the year group from the column header, the subject from the row,
             // and setting the PeriodsPerWeek for all classes in that year group.

             // For the context of this diff/fix we are wiring up the basic dynamic structure.
             // Updating AppState would occur here.
        };

        _tabCurriculum.Controls.AddRange(new Control[] { lblTitle, lblInfo, dgvMatrix });
    }

    private void BuildCyclePanel()
    {
        var lblTitle = new Label { Text = "Step 1: Cycle & Time Structure", Font = new Font(this.Font, FontStyle.Bold), Location = new Point(20, 20), AutoSize = true };

        var lblCycleType = new Label { Text = "Cycle Type:", Location = new Point(20, 60), AutoSize = true };
        var cmbCycleType = new ComboBox { Location = new Point(120, 58), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
        cmbCycleType.Items.Add("One Week (e.g. Mon-Fri)");
        cmbCycleType.Items.Add("Two Week (A/B)");
        cmbCycleType.SelectedIndex = 0;

        var lblDays = new Label { Text = "Active Days:", Location = new Point(20, 100), AutoSize = true };
        var clbDays = new CheckedListBox { Location = new Point(120, 98), Width = 150, Height = 100 };
        string[] defaultDays = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        for (int i = 0; i < defaultDays.Length; i++)
        {
            clbDays.Items.Add(defaultDays[i], i < 5);
        }

        var lblInfo = new Label { Text = "(Further configuration for individual periods can be adjusted in the Settings menu later.)", Location = new Point(20, 220), AutoSize = true, ForeColor = Color.DimGray };

        _tabCycle.Controls.AddRange(new Control[] { lblTitle, lblCycleType, cmbCycleType, lblDays, clbDays, lblInfo });
    }
}
