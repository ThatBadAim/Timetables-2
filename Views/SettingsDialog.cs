using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NativeApp.Models;
using NativeApp.State;

namespace NativeApp.Views;

public class SettingsDialog : Form
{
    private TextBox _txtSchoolName = null!;
    private TextBox _txtAcademicYear = null!;
    private ComboBox _cmbCycleType = null!;
    private NumericUpDown _numDaysPerWeek = null!;
    private ListBox _lstPeriods = null!;

    public TimetableProject ProjectResult { get; private set; }

    public SettingsDialog(TimetableProject project)
    {
        ProjectResult = project;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        this.Text = "School & Cycle Configuration";
        this.Size = new Size(520, 480);
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.StartPosition = FormStartPosition.CenterParent;
        this.MaximizeBox = false;

        int labelWidth = 130;
        int inputWidth = 320;
        int topOffset = 20;
        int spacing = 35;

        // School Name
        var lblSchool = new Label { Text = "School Name:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _txtSchoolName = new TextBox { Location = new Point(160, topOffset), Width = inputWidth, Text = ProjectResult.Meta.SchoolName };

        // Academic Year
        topOffset += spacing;
        var lblYear = new Label { Text = "Academic Year:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _txtAcademicYear = new TextBox { Location = new Point(160, topOffset), Width = inputWidth, Text = ProjectResult.Meta.AcademicYear };

        // Cycle Type
        topOffset += spacing;
        var lblType = new Label { Text = "Cycle Type:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _cmbCycleType = new ComboBox { Location = new Point(160, topOffset), Width = inputWidth, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbCycleType.Items.Add(CycleType.OneWeek);
        _cmbCycleType.Items.Add(CycleType.TwoWeek);
        _cmbCycleType.SelectedItem = ProjectResult.Cycle.Type;

        // Days Per Week
        topOffset += spacing;
        var lblDays = new Label { Text = "Days Per Week:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _numDaysPerWeek = new NumericUpDown { Location = new Point(160, topOffset), Width = 120, Minimum = 1, Maximum = 7, Value = Math.Clamp(ProjectResult.Cycle.DaysPerWeek, 1, 7) };

        // Periods List
        topOffset += spacing;
        var lblPeriods = new Label { Text = "Period Slots:", Location = new Point(20, topOffset + 3), Width = labelWidth };
        _lstPeriods = new ListBox { Location = new Point(160, topOffset), Width = inputWidth, Height = 140 };
        RefreshPeriodsList();

        // Buttons
        topOffset += 160;
        var btnSave = new Button { Text = "Save Settings", DialogResult = DialogResult.OK, Location = new Point(280, topOffset), Width = 100, Height = 32 };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(395, topOffset), Width = 85, Height = 32 };

        btnSave.Click += (s, e) =>
        {
            int daysCount = (int)_numDaysPerWeek.Value;
            var defaultDayNames = new List<string> { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
            var activeDays = defaultDayNames.Take(daysCount).ToList();

            var updatedMeta = ProjectResult.Meta with
            {
                SchoolName = _txtSchoolName.Text.Trim(),
                AcademicYear = _txtAcademicYear.Text.Trim(),
                UpdatedAt = DateTime.UtcNow.ToString("O"),
                Version = ProjectResult.Meta.Version + 1
            };

            var updatedCycle = ProjectResult.Cycle with
            {
                Type = (CycleType)_cmbCycleType.SelectedItem!,
                DaysPerWeek = daysCount,
                DayNames = activeDays
            };

            ProjectResult = ProjectResult with
            {
                Meta = updatedMeta,
                Cycle = updatedCycle
            };
        };

        this.Controls.Add(lblSchool);
        this.Controls.Add(_txtSchoolName);
        this.Controls.Add(lblYear);
        this.Controls.Add(_txtAcademicYear);
        this.Controls.Add(lblType);
        this.Controls.Add(_cmbCycleType);
        this.Controls.Add(lblDays);
        this.Controls.Add(_numDaysPerWeek);
        this.Controls.Add(lblPeriods);
        this.Controls.Add(_lstPeriods);
        this.Controls.Add(btnSave);
        this.Controls.Add(btnCancel);
    }

    private void RefreshPeriodsList()
    {
        _lstPeriods.Items.Clear();
        foreach (var p in ProjectResult.Cycle.Periods)
        {
            string label = p.IsBreakOrLunch ? $"[BREAK] {p.Name} ({p.StartTime}-{p.EndTime})" : $"{p.Name} ({p.StartTime}-{p.EndTime})";
            _lstPeriods.Items.Add(label);
        }
    }
}
