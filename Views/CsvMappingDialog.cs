using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NativeApp.Models;

namespace NativeApp.Views;

public class CsvMappingDialog : Form
{
    private readonly List<string> _csvHeaders;
    private readonly List<string> _targetFields;
    private readonly Dictionary<string, ComboBox> _mappingComboMap = new();

    public List<CsvColumnMapping> ConfirmedMappings { get; private set; } = new();

    public CsvMappingDialog(List<string> csvHeaders, CsvTargetEntity targetEntity, List<CsvColumnMapping> suggestedMappings)
    {
        _csvHeaders = csvHeaders;
        _targetFields = GetTargetFieldsForEntity(targetEntity);

        InitializeComponent(suggestedMappings);
    }

    private static List<string> GetTargetFieldsForEntity(CsvTargetEntity entity)
    {
        return entity switch
        {
            CsvTargetEntity.Teachers => new List<string> { "Code", "Name", "Department", "MaxPeriodsPerDay", "MaxPeriodsPerWeek", "TargetPpaPeriods", "Email" },
            CsvTargetEntity.Rooms => new List<string> { "Code", "Name", "Capacity", "SpecialistTags" },
            CsvTargetEntity.Subjects => new List<string> { "Code", "Name", "Department", "Color", "RequiredRoomTag" },
            CsvTargetEntity.ClassGroups => new List<string> { "YearGroup", "Name", "StudentCount" },
            _ => new List<string>()
        };
    }

    private void InitializeComponent(List<CsvColumnMapping> suggestedMappings)
    {
        this.Text = "Confirm CSV Column Mapping";
        this.Size = new Size(460, 420);
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.StartPosition = FormStartPosition.CenterParent;
        this.MaximizeBox = false;

        var lblIntro = new Label { Text = "Match your CSV columns to the application fields below:", Location = new Point(15, 15), AutoSize = true, Font = new Font(this.Font, FontStyle.Bold) };
        this.Controls.Add(lblIntro);

        var pnlScroll = new Panel { Location = new Point(15, 45), Size = new Size(415, 290), AutoScroll = true, BorderStyle = BorderStyle.FixedSingle };

        int top = 10;
        foreach (var field in _targetFields)
        {
            var lblField = new Label { Text = field + ":", Location = new Point(10, top + 3), Width = 140 };
            var cmbHeader = new ComboBox { Location = new Point(160, top), Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };

            cmbHeader.Items.Add("(Do Not Import)");
            foreach (var h in _csvHeaders) cmbHeader.Items.Add(h);

            var match = suggestedMappings.FirstOrDefault(m => m.TargetField.Equals(field, StringComparison.OrdinalIgnoreCase));
            if (match != null && _csvHeaders.Contains(match.CsvHeader))
            {
                cmbHeader.SelectedItem = match.CsvHeader;
            }
            else
            {
                cmbHeader.SelectedIndex = 0;
            }

            pnlScroll.Controls.Add(lblField);
            pnlScroll.Controls.Add(cmbHeader);
            _mappingComboMap[field] = cmbHeader;

            top += 35;
        }

        this.Controls.Add(pnlScroll);

        var btnImport = new Button { Text = "Import Data", DialogResult = DialogResult.OK, Location = new Point(225, 345), Width = 100, Height = 30 };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(330, 345), Width = 90, Height = 30 };

        btnImport.Click += (s, e) =>
        {
            ConfirmedMappings.Clear();
            foreach (var kvp in _mappingComboMap)
            {
                if (kvp.Value.SelectedIndex > 0 && kvp.Value.SelectedItem is string selectedHeader)
                {
                    ConfirmedMappings.Add(new CsvColumnMapping
                    {
                        CsvHeader = selectedHeader,
                        TargetField = kvp.Key
                    });
                }
            }
        };

        this.Controls.Add(btnImport);
        this.Controls.Add(btnCancel);
    }
}
