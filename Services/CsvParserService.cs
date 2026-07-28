using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CsvHelper;
using CsvHelper.Configuration;
using System.Globalization;
using NativeApp.Models;

namespace NativeApp.Services;

public class CsvParseResult
{
    public List<string> Headers { get; set; } = new();
    public List<Dictionary<string, string>> Rows { get; set; } = new();
    public List<string> Errors { get; set; } = new();
}

public class TargetField
{
    public string Field { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public bool Required { get; set; }
}

public class CsvParserService
{
    private static readonly Dictionary<CsvTargetEntity, List<TargetField>> TARGET_FIELDS_MAP = new()
    {
        { CsvTargetEntity.Teachers, new List<TargetField>
            {
                new TargetField { Field = "Code", Label = "Staff Code / ID", Required = true },
                new TargetField { Field = "Name", Label = "Staff Name", Required = true },
                new TargetField { Field = "Email", Label = "Email Address", Required = false },
                new TargetField { Field = "Department", Label = "Department", Required = false },
                new TargetField { Field = "MaxPeriodsPerDay", Label = "Max Daily Periods", Required = false },
                new TargetField { Field = "MaxPeriodsPerWeek", Label = "Max Weekly Periods", Required = false }
            }
        },
        { CsvTargetEntity.Rooms, new List<TargetField>
            {
                new TargetField { Field = "Code", Label = "Room Code / Number", Required = true },
                new TargetField { Field = "Name", Label = "Room Name", Required = true },
                new TargetField { Field = "Capacity", Label = "Capacity", Required = false },
                new TargetField { Field = "Tags", Label = "Specialist Tags (comma-separated)", Required = false }
            }
        },
        { CsvTargetEntity.Subjects, new List<TargetField>
            {
                new TargetField { Field = "Code", Label = "Subject Code", Required = true },
                new TargetField { Field = "Name", Label = "Subject Name", Required = true },
                new TargetField { Field = "Department", Label = "Department", Required = false },
                new TargetField { Field = "Color", Label = "Hex Color Code", Required = false },
                new TargetField { Field = "RequiredRoomTag", Label = "Required Room Tag", Required = false }
            }
        },
        { CsvTargetEntity.ClassGroups, new List<TargetField>
            {
                new TargetField { Field = "Name", Label = "Class Group Name (e.g. 10-A)", Required = true },
                new TargetField { Field = "YearGroup", Label = "Year Group (e.g. Year 10)", Required = true },
                new TargetField { Field = "StudentCount", Label = "Student Count", Required = false }
            }
        }
    };

    public CsvParseResult ParseCsvText(string csvText)
    {
        var result = new CsvParseResult();
        try
        {
            using var reader = new StringReader(csvText);
            using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                MissingFieldFound = null,
                BadDataFound = null,
                HeaderValidated = null
            });

            csv.Read();
            csv.ReadHeader();
            result.Headers = csv.HeaderRecord?.ToList() ?? new List<string>();

            while (csv.Read())
            {
                var row = new Dictionary<string, string>();
                bool hasData = false;
                foreach (var header in result.Headers)
                {
                    if (csv.TryGetField(header, out string? value))
                    {
                        row[header] = value ?? "";
                        if (!string.IsNullOrWhiteSpace(value))
                        {
                            hasData = true;
                        }
                    }
                    else
                    {
                        row[header] = "";
                    }
                }
                if (hasData)
                {
                    result.Rows.Add(row);
                }
            }
        }
        catch (Exception ex)
        {
            result.Errors.Add($"Failed to parse CSV: {ex.Message}");
        }

        return result;
    }

    public List<CsvColumnMapping> AutoSuggestMappings(List<string> csvHeaders, CsvTargetEntity targetEntity)
    {
        var targetFields = TARGET_FIELDS_MAP[targetEntity];
        var mappings = new List<CsvColumnMapping>();

        foreach (var header in csvHeaders)
        {
            var cleanHeader = header.Trim().ToLowerInvariant();
            string matchedField = string.Empty;

            foreach (var target in targetFields)
            {
                var fieldKey = target.Field.ToLowerInvariant();
                var label = target.Label.ToLowerInvariant();

                if (cleanHeader == fieldKey ||
                    cleanHeader == label ||
                    cleanHeader.Contains(fieldKey) ||
                    label.Contains(cleanHeader) ||
                    (fieldKey == "code" && (cleanHeader.Contains("id") || cleanHeader.Contains("code"))) ||
                    (fieldKey == "name" && (cleanHeader.Contains("name") || cleanHeader.Contains("title") || cleanHeader.Contains("instructor"))))
                {
                    matchedField = target.Field;
                    break;
                }
            }

            mappings.Add(new CsvColumnMapping { CsvHeader = header, TargetField = matchedField });
        }

        return mappings;
    }

    public List<CsvValidationIssue> ValidateMappedRows(
        List<Dictionary<string, string>> rows,
        List<CsvColumnMapping> mappings,
        CsvTargetEntity targetEntity,
        HashSet<string> existingCodes)
    {
        var issues = new List<CsvValidationIssue>();
        var fieldRules = TARGET_FIELDS_MAP[targetEntity];
        var mappingMap = mappings
            .Where(m => !string.IsNullOrEmpty(m.TargetField))
            .GroupBy(m => m.TargetField, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().CsvHeader, StringComparer.OrdinalIgnoreCase);
        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            int rowNum = i + 1;

            foreach (var rule in fieldRules)
            {
                mappingMap.TryGetValue(rule.Field, out string? csvHeader);
                string value = (csvHeader != null && row.TryGetValue(csvHeader, out var val)) ? val.Trim() : "";

                if (rule.Required && string.IsNullOrEmpty(value))
                {
                    issues.Add(new CsvValidationIssue
                    {
                        Row = rowNum,
                        Field = rule.Field,
                        Severity = IssueSeverity.ERROR,
                        Message = $"Missing required field \"{rule.Label}\"",
                        Value = ""
                    });
                }

                if (rule.Field == "Code" || (targetEntity == CsvTargetEntity.ClassGroups && rule.Field == "Name"))
                {
                    if (!string.IsNullOrEmpty(value))
                    {
                        if (existingCodes.Contains(value) || seenCodes.Contains(value))
                        {
                            issues.Add(new CsvValidationIssue
                            {
                                Row = rowNum,
                                Field = rule.Field,
                                Severity = IssueSeverity.ERROR,
                                Message = $"Duplicate code \"{value}\" (already exists or repeated in CSV)",
                                Value = value
                            });
                        }
                        seenCodes.Add(value);
                    }
                }

                if ((rule.Field == "Capacity" || rule.Field == "StudentCount") && !string.IsNullOrEmpty(value))
                {
                    if (!int.TryParse(value, out int num) || num < 0)
                    {
                        issues.Add(new CsvValidationIssue
                        {
                            Row = rowNum,
                            Field = rule.Field,
                            Severity = IssueSeverity.WARNING,
                            Message = $"Invalid number format \"{value}\". Will default to 30.",
                            Value = value
                        });
                    }
                }
            }
        }

        return issues;
    }

    public CsvImportResult ProcessCsvImport(
        List<Dictionary<string, string>> rows,
        List<CsvColumnMapping> mappings,
        CsvTargetEntity targetEntity)
    {
        string GetValue(Dictionary<string, string> row, string targetField)
        {
            var mapping = mappings.FirstOrDefault(m => m.TargetField.Equals(targetField, StringComparison.OrdinalIgnoreCase));
            if (mapping != null && row.TryGetValue(mapping.CsvHeader, out string? val))
            {
                return val?.Trim() ?? string.Empty;
            }
            return string.Empty;
        }

        if (targetEntity == CsvTargetEntity.Teachers)
        {
            var teachers = rows.Select((row, index) => new Teacher
            {
                Id = $"teacher_csv_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{index}",
                Code = !string.IsNullOrEmpty(GetValue(row, "Code")) ? GetValue(row, "Code").ToUpperInvariant() : $"T{index + 1}",
                Name = !string.IsNullOrEmpty(GetValue(row, "Name")) ? GetValue(row, "Name") : "Unnamed Teacher",
                Email = string.IsNullOrEmpty(GetValue(row, "Email")) ? null : GetValue(row, "Email"),
                Qualifications = string.IsNullOrEmpty(GetValue(row, "Qualifications")) ? new List<TeacherSubjectQualification>() : GetValue(row, "Qualifications").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => new TeacherSubjectQualification { SubjectId = s.Trim(), Proficiency = ProficiencyLevel.Primary }).ToList(),
                MaxPeriodsPerDay = int.TryParse(GetValue(row, "MaxPeriodsPerDay"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int md) ? md : 5,
                MaxPeriodsPerWeek = int.TryParse(GetValue(row, "MaxPeriodsPerWeek"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int mw) ? mw : 25,
                TargetPpaPeriods = 5,
                Unavailability = new List<TeacherUnavailability>(),
                IsPartTime = false
            }).ToList();
            return new CsvImportResult { Teachers = teachers };
        }

        if (targetEntity == CsvTargetEntity.Rooms)
        {
            var rooms = rows.Select((row, index) =>
            {
                var rawTags = GetValue(row, "Tags");
                var tags = new List<RoomType>();
                if (!string.IsNullOrEmpty(rawTags))
                {
                    foreach (var tagStr in rawTags.Split(','))
                    {
                        if (Enum.TryParse(tagStr.Trim().Replace(" ", ""), true, out RoomType rType))
                        {
                            tags.Add(rType);
                        }
                    }
                }
                if (tags.Count == 0) tags.Add(RoomType.GeneralClassroom);

                return new Room
                {
                    Id = $"room_csv_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{index}",
                    Code = !string.IsNullOrEmpty(GetValue(row, "Code")) ? GetValue(row, "Code").ToUpperInvariant() : $"R{index + 1}",
                    Name = !string.IsNullOrEmpty(GetValue(row, "Name")) ? GetValue(row, "Name") : "Unnamed Room",
                    Capacity = int.TryParse(GetValue(row, "Capacity"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int cap) ? cap : 30,
                    Tags = tags,
                    IsAvailable = true
                };
            }).ToList();
            return new CsvImportResult { Rooms = rooms };
        }

        if (targetEntity == CsvTargetEntity.Subjects)
        {
            var subjects = rows.Select((row, index) =>
            {
                var code = !string.IsNullOrEmpty(GetValue(row, "Code")) ? GetValue(row, "Code").ToUpperInvariant() : $"SUB{index + 1}";
                var rawColor = GetValue(row, "Color");
                var color = "#3B82F6";
                if (!string.IsNullOrEmpty(rawColor))
                {
                    try
                    {
                        var parsed = System.Drawing.ColorTranslator.FromHtml(rawColor);
                        if (!parsed.IsEmpty) color = rawColor;
                    }
                    catch { }
                }
                var reqTagStr = GetValue(row, "RequiredRoomTag");
                RoomType? reqTag = null;
                if (Enum.TryParse(reqTagStr.Trim().Replace(" ", ""), true, out RoomType rt))
                {
                    reqTag = rt;
                }

                return new Subject
                {
                    Id = $"subject_csv_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{index}",
                    Code = code,
                    Name = !string.IsNullOrEmpty(GetValue(row, "Name")) ? GetValue(row, "Name") : "Unnamed Subject",
                    Department = string.IsNullOrEmpty(GetValue(row, "Department")) ? null : GetValue(row, "Department"),
                    Color = color,
                    PatternTexture = PatternTexture.None,
                    RequiredRoomTag = reqTag
                };
            }).ToList();
            return new CsvImportResult { Subjects = subjects };
        }

        if (targetEntity == CsvTargetEntity.ClassGroups)
        {
            var classes = rows.Select((row, index) => new ClassGroup
            {
                Id = $"class_csv_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{index}",
                Name = !string.IsNullOrEmpty(GetValue(row, "Name")) ? GetValue(row, "Name") : $"Class {index + 1}",
                YearGroup = !string.IsNullOrEmpty(GetValue(row, "YearGroup")) ? GetValue(row, "YearGroup") : "Year 7",
                StudentCount = int.TryParse(GetValue(row, "StudentCount"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int sc) ? sc : 28
            }).ToList();
            return new CsvImportResult { ClassGroups = classes };
        }

        return new CsvImportResult();
    }
}
