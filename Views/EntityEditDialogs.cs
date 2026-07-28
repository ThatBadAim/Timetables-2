using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NativeApp.Models;

namespace NativeApp.Views;

public static class EntityEditDialogs
{
    // --- Teacher Dialog ---
    public class TeacherEditDialog : Form
    {
        private TextBox _txtCode = null!;
        private TextBox _txtName = null!;
        private TextBox _txtDept = null!;
        private NumericUpDown _numMaxDay = null!;
        private NumericUpDown _numMaxWeek = null!;
        private Button _btnSave = null!;

        public Teacher TeacherResult { get; private set; }

        public TeacherEditDialog(Teacher? existing = null)
        {
            TeacherResult = existing ?? new Teacher();
            InitializeComponent(existing);
        }

        private void InitializeComponent(Teacher? existing)
        {
            this.Text = existing == null ? "Add Teacher" : "Edit Teacher";
            this.Size = new Size(360, 300);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;

            var lblCode = new Label { Text = "Code:", Location = new Point(20, 20), Width = 100 };
            _txtCode = new TextBox { Location = new Point(130, 18), Width = 190, Text = existing?.Code ?? "" };

            var lblName = new Label { Text = "Name:", Location = new Point(20, 55), Width = 100 };
            _txtName = new TextBox { Location = new Point(130, 53), Width = 190, Text = existing?.Name ?? "" };

            var lblDept = new Label { Text = "Qualifications:", Location = new Point(20, 90), Width = 100 };
            _txtDept = new TextBox { Location = new Point(130, 88), Width = 190, Text = existing != null ? string.Join(", ", existing.Qualifications.Select(q => q.SubjectId)) : "" };

            var lblMaxDay = new Label { Text = "Max Periods/Day:", Location = new Point(20, 125), Width = 110 };
            _numMaxDay = new NumericUpDown { Location = new Point(130, 123), Width = 190, Minimum = 1, Maximum = 10, Value = existing?.MaxPeriodsPerDay > 0 ? existing.MaxPeriodsPerDay : 5 };

            var lblMaxWeek = new Label { Text = "Max Periods/Wk:", Location = new Point(20, 160), Width = 110 };
            _numMaxWeek = new NumericUpDown { Location = new Point(130, 158), Width = 190, Minimum = 1, Maximum = 50, Value = existing?.MaxPeriodsPerWeek > 0 ? existing.MaxPeriodsPerWeek : 20 };

            _btnSave = new Button { Text = "Save", Location = new Point(140, 210), Width = 80, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Location = new Point(240, 210), Width = 80, DialogResult = DialogResult.Cancel };

            _btnSave.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_txtCode.Text) || string.IsNullOrWhiteSpace(_txtName.Text))
                {
                    MessageBox.Show("Teacher Code and Name cannot be empty.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    this.DialogResult = DialogResult.None;
                    return;
                }

                TeacherResult = TeacherResult with
                {
                    Id = string.IsNullOrEmpty(TeacherResult.Id) ? Guid.NewGuid().ToString() : TeacherResult.Id,
                    Code = _txtCode.Text.Trim().ToUpperInvariant(),
                    Name = _txtName.Text.Trim(),
                    Qualifications = _txtDept.Text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => new TeacherSubjectQualification { SubjectId = s.Trim(), Proficiency = ProficiencyLevel.Primary }).ToList(),
                    MaxPeriodsPerDay = (int)_numMaxDay.Value,
                    MaxPeriodsPerWeek = (int)_numMaxWeek.Value
                };
                this.DialogResult = DialogResult.OK;
            };

            this.Controls.AddRange(new Control[] { lblCode, _txtCode, lblName, _txtName, lblDept, _txtDept, lblMaxDay, _numMaxDay, lblMaxWeek, _numMaxWeek, _btnSave, btnCancel });
            this.AcceptButton = _btnSave;
        }
    }

    // --- Room Dialog ---
    public class RoomEditDialog : Form
    {
        private TextBox _txtCode = null!;
        private TextBox _txtName = null!;
        private NumericUpDown _numCapacity = null!;
        private ComboBox _cmbTag = null!;
        public Room RoomResult { get; private set; }

        public RoomEditDialog(Room? existing = null)
        {
            RoomResult = existing ?? new Room();
            InitializeComponent(existing);
        }

        private void InitializeComponent(Room? existing)
        {
            this.Text = existing == null ? "Add Room" : "Edit Room";
            this.Size = new Size(360, 250);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;

            var lblCode = new Label { Text = "Code:", Location = new Point(20, 20), Width = 100 };
            _txtCode = new TextBox { Location = new Point(130, 18), Width = 190, Text = existing?.Code ?? "" };

            var lblName = new Label { Text = "Name:", Location = new Point(20, 55), Width = 100 };
            _txtName = new TextBox { Location = new Point(130, 53), Width = 190, Text = existing?.Name ?? "" };

            var lblCap = new Label { Text = "Capacity:", Location = new Point(20, 90), Width = 100 };
            _numCapacity = new NumericUpDown { Location = new Point(130, 88), Width = 190, Minimum = 1, Maximum = 200, Value = existing?.Capacity > 0 ? existing.Capacity : 30 };

            var lblTag = new Label { Text = "Room Type:", Location = new Point(20, 125), Width = 100 };
            _cmbTag = new ComboBox { Location = new Point(130, 123), Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (RoomType rt in Enum.GetValues(typeof(RoomType))) _cmbTag.Items.Add(rt);
            if (existing != null && existing.Tags.Any()) _cmbTag.SelectedItem = existing.Tags.First();
            else _cmbTag.SelectedIndex = 0;

            var btnSave = new Button { Text = "Save", Location = new Point(140, 165), Width = 80, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Location = new Point(240, 165), Width = 80, DialogResult = DialogResult.Cancel };

            btnSave.Click += (s, e) =>
            {
                var selectedTag = (RoomType)_cmbTag.SelectedItem!;
                RoomResult = RoomResult with
                {
                    Id = string.IsNullOrEmpty(RoomResult.Id) ? Guid.NewGuid().ToString() : RoomResult.Id,
                    Code = _txtCode.Text.Trim(),
                    Name = _txtName.Text.Trim(),
                    Capacity = (int)_numCapacity.Value,
                    Tags = new List<RoomType> { selectedTag },
                    IsAvailable = true
                };
            };

            this.Controls.AddRange(new Control[] { lblCode, _txtCode, lblName, _txtName, lblCap, _numCapacity, lblTag, _cmbTag, btnSave, btnCancel });
            this.AcceptButton = btnSave;
        }
    }

    // --- Subject Dialog ---
    public class SubjectEditDialog : Form
    {
        private TextBox _txtCode = null!;
        private TextBox _txtName = null!;
        private TextBox _txtColor = null!;
        private ComboBox _cmbRequiredRoom = null!;
        public Subject SubjectResult { get; private set; }

        public SubjectEditDialog(Subject? existing = null)
        {
            SubjectResult = existing ?? new Subject();
            InitializeComponent(existing);
        }

        private void InitializeComponent(Subject? existing)
        {
            this.Text = existing == null ? "Add Subject" : "Edit Subject";
            this.Size = new Size(360, 250);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;

            var lblCode = new Label { Text = "Code:", Location = new Point(20, 20), Width = 100 };
            _txtCode = new TextBox { Location = new Point(130, 18), Width = 190, Text = existing?.Code ?? "" };

            var lblName = new Label { Text = "Name:", Location = new Point(20, 55), Width = 100 };
            _txtName = new TextBox { Location = new Point(130, 53), Width = 190, Text = existing?.Name ?? "" };

            var lblColor = new Label { Text = "Hex Color:", Location = new Point(20, 90), Width = 100 };
            _txtColor = new TextBox { Location = new Point(130, 88), Width = 130, Text = existing?.Color ?? "#3B82F6" };
            var btnPickColor = new Button { Text = "🎨", Location = new Point(265, 87), Width = 55, Height = 25 };

            btnPickColor.Click += (s, e) =>
            {
                using var cd = new ColorDialog();
                try { cd.Color = ColorTranslator.FromHtml(_txtColor.Text); } catch { }
                if (cd.ShowDialog() == DialogResult.OK)
                {
                    _txtColor.Text = $"#{cd.Color.R:X2}{cd.Color.G:X2}{cd.Color.B:X2}";
                }
            };

            var lblReq = new Label { Text = "Required Room:", Location = new Point(20, 125), Width = 100 };
            _cmbRequiredRoom = new ComboBox { Location = new Point(130, 123), Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (RoomType rt in Enum.GetValues(typeof(RoomType))) _cmbRequiredRoom.Items.Add(rt);
            _cmbRequiredRoom.Items.Insert(0, "(None)");

            if (existing?.RequiredRoomTag != null) _cmbRequiredRoom.SelectedItem = existing.RequiredRoomTag.Value;
            else _cmbRequiredRoom.SelectedIndex = 0;

            var btnSave = new Button { Text = "Save", Location = new Point(140, 165), Width = 80, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Location = new Point(240, 165), Width = 80, DialogResult = DialogResult.Cancel };

            btnSave.Click += (s, e) =>
            {
                string rawColor = _txtColor.Text.Trim();
                string validColor = "#3B82F6";
                try
                {
                    if (!string.IsNullOrEmpty(rawColor))
                    {
                        var parsed = ColorTranslator.FromHtml(rawColor);
                        if (!parsed.IsEmpty) validColor = rawColor;
                    }
                }
                catch
                {
                    validColor = "#3B82F6";
                }

                RoomType? reqTag = _cmbRequiredRoom.SelectedIndex > 0 ? (RoomType)_cmbRequiredRoom.SelectedItem! : null;
                SubjectResult = SubjectResult with
                {
                    Id = string.IsNullOrEmpty(SubjectResult.Id) ? Guid.NewGuid().ToString() : SubjectResult.Id,
                    Code = _txtCode.Text.Trim(),
                    Name = _txtName.Text.Trim(),
                    Color = validColor,
                    RequiredRoomTag = reqTag
                };
            };

            this.Controls.AddRange(new Control[] { lblCode, _txtCode, lblName, _txtName, lblColor, _txtColor, btnPickColor, lblReq, _cmbRequiredRoom, btnSave, btnCancel });
            this.AcceptButton = btnSave;
        }
    }

    // --- Class Group Dialog ---
    public class ClassGroupEditDialog : Form
    {
        private TextBox _txtYear = null!;
        private TextBox _txtName = null!;
        private NumericUpDown _numCount = null!;
        public ClassGroup ClassResult { get; private set; }

        public ClassGroupEditDialog(ClassGroup? existing = null)
        {
            ClassResult = existing ?? new ClassGroup();
            InitializeComponent(existing);
        }

        private void InitializeComponent(ClassGroup? existing)
        {
            this.Text = existing == null ? "Add Class Group" : "Edit Class Group";
            this.Size = new Size(360, 220);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;

            var lblYear = new Label { Text = "Year Group:", Location = new Point(20, 20), Width = 100 };
            _txtYear = new TextBox { Location = new Point(130, 18), Width = 190, Text = existing?.YearGroup ?? "Year 7" };

            var lblName = new Label { Text = "Class Name:", Location = new Point(20, 55), Width = 100 };
            _txtName = new TextBox { Location = new Point(130, 53), Width = 190, Text = existing?.Name ?? "" };

            var lblCount = new Label { Text = "Student Count:", Location = new Point(20, 90), Width = 100 };
            _numCount = new NumericUpDown { Location = new Point(130, 88), Width = 190, Minimum = 1, Maximum = 100, Value = existing?.StudentCount > 0 ? existing.StudentCount : 30 };

            var btnSave = new Button { Text = "Save", Location = new Point(140, 135), Width = 80, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Location = new Point(240, 135), Width = 80, DialogResult = DialogResult.Cancel };

            btnSave.Click += (s, e) =>
            {
                ClassResult = ClassResult with
                {
                    Id = string.IsNullOrEmpty(ClassResult.Id) ? Guid.NewGuid().ToString() : ClassResult.Id,
                    YearGroup = _txtYear.Text.Trim(),
                    Name = _txtName.Text.Trim(),
                    StudentCount = (int)_numCount.Value
                };
            };

            this.Controls.AddRange(new Control[] { lblYear, _txtYear, lblName, _txtName, lblCount, _numCount, btnSave, btnCancel });
            this.AcceptButton = btnSave;
        }
    }
}
