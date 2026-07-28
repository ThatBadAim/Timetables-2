using System;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using NativeApp.Models;

namespace NativeApp.Services;

public class ExportService
{
    private static readonly Regex HexColorRegex = new(@"^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

    public string GenerateHtmlReport(TimetableProject project)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'/><title>School Timetable Master</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("body { font-family: 'Segoe UI', Arial, sans-serif; margin: 20px; color: #1f2937; }");
        sb.AppendLine("h1 { color: #1e3a8a; }");
        sb.AppendLine("table { border-collapse: collapse; width: 100%; margin-bottom: 30px; }");
        sb.AppendLine("th, td { border: 1px solid #d1d5db; padding: 10px; text-align: center; }");
        sb.AppendLine("th { background-color: #f3f4f6; font-weight: bold; }");
        sb.AppendLine(".break { background-color: #e5e7eb; color: #6b7280; font-style: italic; }");
        sb.AppendLine(".block { padding: 6px; border-radius: 4px; color: #fff; font-weight: bold; margin: 2px; }");
        sb.AppendLine("</style></head><body>");

        string schoolName = WebUtility.HtmlEncode(project.Meta.SchoolName);
        string academicYear = WebUtility.HtmlEncode(project.Meta.AcademicYear);

        sb.AppendLine($"<h1>Timetable Master - {schoolName}</h1>");
        sb.AppendLine($"<p>Academic Year: {academicYear} | Generated: {DateTime.Now:g}</p>");

        var days = project.Cycle.DayNames;
        var periods = project.Cycle.Periods;

        bool isTwoWeek = project.Cycle.Type == CycleType.TwoWeek;

        foreach (var teacher in project.Teachers)
        {
            string teacherName = WebUtility.HtmlEncode(teacher.Name);
            string teacherCode = WebUtility.HtmlEncode(teacher.Code);

            sb.AppendLine($"<h2>Teacher Schedule: {teacherName} ({teacherCode})</h2>");

            var cyclesToRender = isTwoWeek ? new[] { WeekCycleOption.A, WeekCycleOption.B } : new[] { WeekCycleOption.ALL };

            foreach (var currentCycle in cyclesToRender)
            {
                if (isTwoWeek) sb.AppendLine($"<h3>Week {currentCycle}</h3>");

                sb.AppendLine("<table><tr><th>Time / Day</th>");
                foreach (var day in days) sb.AppendLine($"<th>{WebUtility.HtmlEncode(day)}</th>");
                sb.AppendLine("</tr>");

                var teacherAssignments = project.Assignments.Where(a => a.TeacherId == teacher.Id && (a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == currentCycle)).ToList();

                int periodCounter = 1;
                foreach (var period in periods)
                {
                    string periodName = period.IsBreakOrLunch ? WebUtility.HtmlEncode(period.Name) : $"Period {periodCounter++}";
                    string periodTime = WebUtility.HtmlEncode($"{period.StartTime}-{period.EndTime}");

                    sb.AppendLine($"<tr><td><strong>{periodName}</strong><br/><small>{periodTime}</small></td>");

                    if (period.IsBreakOrLunch)
                    {
                        sb.AppendLine($"<td colspan='{days.Count}' class='break'>{periodName}</td>");
                    }
                    else
                    {
                        for (int dayIdx = 0; dayIdx < days.Count; dayIdx++)
                        {
                            var cellAssignments = teacherAssignments.Where(a => a.DayId == dayIdx && a.PeriodId == period.Id).ToList();
                            sb.AppendLine("<td>");
                            foreach (var a in cellAssignments)
                            {
                                var subject = project.Subjects.FirstOrDefault(s => s.Id == a.SubjectId);
                                var cls = project.ClassGroups.FirstOrDefault(c => c.Id == a.ClassGroupId);
                                var room = project.Rooms.FirstOrDefault(r => r.Id == a.RoomId);

                                string color = subject?.Color ?? "#3B82F6";
                                if (!HexColorRegex.IsMatch(color)) color = "#3B82F6";

                                string subjName = WebUtility.HtmlEncode(subject?.Name ?? "Subject");
                                string clsName = WebUtility.HtmlEncode(cls?.Name ?? "?");
                                string roomCode = WebUtility.HtmlEncode(room?.Code ?? "?");

                                sb.AppendLine($"<div class='block' style='background-color:{color};'>{subjName}<br/><small>{clsName} ({roomCode})</small></div>");
                            }
                            sb.AppendLine("</td>");
                        }
                    }
                    sb.AppendLine("</tr>");
                }
                sb.AppendLine("</table>");
            }
        }
        sb.AppendLine("</div>");

        // STUDENT VIEW
        sb.AppendLine("<div id='Student' class='tabcontent'>");
        foreach (var clsGroup in project.ClassGroups.OrderBy(c => c.YearGroup).ThenBy(c => c.Name))
        {
            string className = WebUtility.HtmlEncode(clsGroup.Name);
            string yearName = WebUtility.HtmlEncode(clsGroup.YearGroup);

            sb.AppendLine($"<h2>Class Schedule: {className} ({yearName})</h2>");

            var cyclesToRender = isTwoWeek ? new[] { WeekCycleOption.A, WeekCycleOption.B } : new[] { WeekCycleOption.ALL };

            foreach (var currentCycle in cyclesToRender)
            {
                if (isTwoWeek) sb.AppendLine($"<h3>Week {currentCycle}</h3>");

                sb.AppendLine("<table><tr><th>Time / Day</th>");
                foreach (var day in days) sb.AppendLine($"<th>{WebUtility.HtmlEncode(day)}</th>");
                sb.AppendLine("</tr>");

                var classAssignments = project.Assignments.Where(a => a.ClassGroupId == clsGroup.Id && (a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == currentCycle)).ToList();

                int periodCounter = 1;
                foreach (var period in periods)
                {
                    string periodName = period.IsBreakOrLunch ? WebUtility.HtmlEncode(period.Name) : $"Period {periodCounter++}";
                    string periodTime = WebUtility.HtmlEncode($"{period.StartTime}-{period.EndTime}");
                    sb.AppendLine($"<tr><td><strong>{periodName}</strong><br/><small>{periodTime}</small></td>");

                    if (period.IsBreakOrLunch)
                    {
                        sb.AppendLine($"<td colspan='{days.Count}' class='break'>{periodName}</td>");
                    }
                    else
                    {
                        for (int dayIdx = 0; dayIdx < days.Count; dayIdx++)
                        {
                            var cellAssignments = classAssignments.Where(a => a.DayId == dayIdx && a.PeriodId == period.Id).ToList();
                            sb.AppendLine("<td>");
                            foreach (var a in cellAssignments)
                            {
                                var subject = project.Subjects.FirstOrDefault(s => s.Id == a.SubjectId);
                                var teacher = project.Teachers.FirstOrDefault(t => t.Id == a.TeacherId);
                                var room = project.Rooms.FirstOrDefault(r => r.Id == a.RoomId);
                                string color = subject?.Color ?? "#3B82F6";
                                if (!HexColorRegex.IsMatch(color)) color = "#3B82F6";

                                string subjName = WebUtility.HtmlEncode(subject?.Name ?? "Subject");
                                string teacherCode = WebUtility.HtmlEncode(teacher?.Code ?? "?");
                                string roomCode = WebUtility.HtmlEncode(room?.Code ?? "?");
                                sb.AppendLine($"<div class='block' style='background-color:{color};'>{subjName}<br/><small>{teacherCode} ({roomCode})</small></div>");
                            }
                            sb.AppendLine("</td>");
                        }
                    }
                    sb.AppendLine("</tr>");
                }
                sb.AppendLine("</table>");
            }
        }
        sb.AppendLine("</div>");

        // ROOM VIEW
        sb.AppendLine("<div id='Room' class='tabcontent'>");
        foreach (var room in project.Rooms.OrderBy(r => r.Code))
        {
            string roomCode = WebUtility.HtmlEncode(room.Code);
            string roomName = WebUtility.HtmlEncode(room.Name);

            sb.AppendLine($"<h2>Room Schedule: {roomCode} - {roomName}</h2>");

            var cyclesToRender = isTwoWeek ? new[] { WeekCycleOption.A, WeekCycleOption.B } : new[] { WeekCycleOption.ALL };

            foreach (var currentCycle in cyclesToRender)
            {
                if (isTwoWeek) sb.AppendLine($"<h3>Week {currentCycle}</h3>");

                sb.AppendLine("<table><tr><th>Time / Day</th>");
                foreach (var day in days) sb.AppendLine($"<th>{WebUtility.HtmlEncode(day)}</th>");
                sb.AppendLine("</tr>");

                var roomAssignments = project.Assignments.Where(a => a.RoomId == room.Id && (a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == currentCycle)).ToList();

                int periodCounter = 1;
                foreach (var period in periods)
                {
                    string periodName = period.IsBreakOrLunch ? WebUtility.HtmlEncode(period.Name) : $"Period {periodCounter++}";
                    string periodTime = WebUtility.HtmlEncode($"{period.StartTime}-{period.EndTime}");
                    sb.AppendLine($"<tr><td><strong>{periodName}</strong><br/><small>{periodTime}</small></td>");

                    if (period.IsBreakOrLunch)
                    {
                        sb.AppendLine($"<td colspan='{days.Count}' class='break'>{periodName}</td>");
                    }
                    else
                    {
                        for (int dayIdx = 0; dayIdx < days.Count; dayIdx++)
                        {
                            var cellAssignments = roomAssignments.Where(a => a.DayId == dayIdx && a.PeriodId == period.Id).ToList();
                            sb.AppendLine("<td>");
                            foreach (var a in cellAssignments)
                            {
                                var subject = project.Subjects.FirstOrDefault(s => s.Id == a.SubjectId);
                                var teacher = project.Teachers.FirstOrDefault(t => t.Id == a.TeacherId);
                                var cls = project.ClassGroups.FirstOrDefault(c => c.Id == a.ClassGroupId);
                                string color = subject?.Color ?? "#3B82F6";
                                if (!HexColorRegex.IsMatch(color)) color = "#3B82F6";

                                string subjName = WebUtility.HtmlEncode(subject?.Name ?? "Subject");
                                string teacherCode = WebUtility.HtmlEncode(teacher?.Code ?? "?");
                                string clsName = WebUtility.HtmlEncode(cls?.Name ?? "?");
                                sb.AppendLine($"<div class='block' style='background-color:{color};'>{subjName}<br/><small>{clsName} ({teacherCode})</small></div>");
                            }
                            sb.AppendLine("</td>");
                        }
                    }
                    sb.AppendLine("</tr>");
                }
                sb.AppendLine("</table>");
            }
        }
        sb.AppendLine("</div>");

        sb.AppendLine("<script>");
        sb.AppendLine("function openTab(evt, tabName) {");
        sb.AppendLine("  var i, tabcontent, tablinks;");
        sb.AppendLine("  tabcontent = document.getElementsByClassName('tabcontent');");
        sb.AppendLine("  for (i = 0; i < tabcontent.length; i++) { tabcontent[i].style.display = 'none'; }");
        sb.AppendLine("  tablinks = document.getElementsByClassName('tablinks');");
        sb.AppendLine("  for (i = 0; i < tablinks.length; i++) { tablinks[i].className = tablinks[i].className.replace(' active', ''); }");
        sb.AppendLine("  document.getElementById(tabName).style.display = 'block';");
        sb.AppendLine("  evt.currentTarget.className += ' active';");
        sb.AppendLine("}");
        sb.AppendLine("document.getElementById('defaultOpen').click();");
        sb.AppendLine("</script>");

        sb.AppendLine("</body></html>");
        return sb.ToString();
    }

    public void ExportToHtmlFile(TimetableProject project)
    {
        string safeSchoolName = project.Meta.SchoolName;
        foreach (char c in Path.GetInvalidFileNameChars()) safeSchoolName = safeSchoolName.Replace(c, '_');

        using var sfd = new SaveFileDialog
        {
            Filter = "HTML Files (*.html)|*.html",
            FileName = $"Timetable_{safeSchoolName.Replace(" ", "_")}.html"
        };

        if (sfd.ShowDialog() == DialogResult.OK)
        {
            try
            {
                string html = GenerateHtmlReport(project);
                File.WriteAllText(sfd.FileName, html, Encoding.UTF8);
                MessageBox.Show($"Exported master timetable to {Path.GetFileName(sfd.FileName)}!", "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to export file: {ex.Message}", "Export Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    public void ShowPrintPreview(TimetableProject project)
    {
        using var pd = new PrintDocument();
        pd.DocumentName = $"Timetable - {project.Meta.SchoolName}";

        int currentTeacherIndex = 0;

        pd.BeginPrint += (s, e) =>
        {
            currentTeacherIndex = 0;
        };

        pd.PrintPage += (s, e) =>
        {
            var g = e.Graphics;
            if (g == null) return;

            using var fontTitle = new Font("Segoe UI", 14, FontStyle.Bold);
            using var fontHeader = new Font("Segoe UI", 10, FontStyle.Bold);
            using var fontBody = new Font("Segoe UI", 9, FontStyle.Regular);

            float y = e.MarginBounds.Top;
            float maxY = e.MarginBounds.Bottom;

            g.DrawString($"Timetable Report: {project.Meta.SchoolName}", fontTitle, Brushes.Black, e.MarginBounds.Left, y);
            y += 30;
            g.DrawString($"Academic Year: {project.Meta.AcademicYear} | Date: {DateTime.Now:d}", fontBody, Brushes.Gray, e.MarginBounds.Left, y);
            y += 25;
            g.DrawLine(Pens.Black, e.MarginBounds.Left, y, e.MarginBounds.Right, y);
            y += 15;

            while (currentTeacherIndex < project.Teachers.Count)
            {
                var teacher = project.Teachers[currentTeacherIndex];
                var teacherAssignments = project.Assignments.Where(a => a.TeacherId == teacher.Id).ToList();

                float blockHeight = 45 + (teacherAssignments.Count * 18);
                if (y + blockHeight > maxY && y > e.MarginBounds.Top + 100)
                {
                    e.HasMorePages = true;
                    return;
                }

                var qualifications = string.Join(", ", teacher.Qualifications.Select(q => $"{project.Subjects.FirstOrDefault(s => s.Id == q.SubjectId)?.Name ?? "Unknown"}"));
                g.DrawString($"• Teacher: {teacher.Name} ({teacher.Code}) - Quals: {qualifications}", fontHeader, Brushes.MidnightBlue, e.MarginBounds.Left, y);
                y += 22;

                if (!teacherAssignments.Any())
                {
                    g.DrawString("  (No assigned lessons)", fontBody, Brushes.DimGray, e.MarginBounds.Left + 15, y);
                    y += 18;
                }
                else
                {
                    bool isTwoWeek = project.Cycle.Type == CycleType.TwoWeek;
                    var cyclesToRender = isTwoWeek ? new[] { WeekCycleOption.A, WeekCycleOption.B } : new[] { WeekCycleOption.ALL };

                    foreach (var currentCycle in cyclesToRender)
                    {
                        var cycleAssignments = teacherAssignments.Where(a => a.WeekCycle == WeekCycleOption.ALL || a.WeekCycle == currentCycle).ToList();
                        if (isTwoWeek && cycleAssignments.Any())
                        {
                            g.DrawString($"  Week {currentCycle}:", fontHeader, Brushes.Black, e.MarginBounds.Left + 15, y);
                            y += 18;
                        }

                        foreach (var a in cycleAssignments)
                        {
                            var subject = project.Subjects.FirstOrDefault(s => s.Id == a.SubjectId);
                            var cls = project.ClassGroups.FirstOrDefault(c => c.Id == a.ClassGroupId);
                            var room = project.Rooms.FirstOrDefault(r => r.Id == a.RoomId);
                            string dayName = a.DayId < project.Cycle.DayNames.Count ? project.Cycle.DayNames[a.DayId] : $"Day {a.DayId + 1}";

                            var period = project.Cycle.Periods.FirstOrDefault(p => p.Id == a.PeriodId);
                            int periodNumber = project.Cycle.Periods.Where(p => !p.IsBreakOrLunch && p.Id <= a.PeriodId).Count();
                            string periodText = period?.IsBreakOrLunch == true ? period.Name : $"Period {periodNumber}";

                            g.DrawString($"    - {dayName} {periodText}: {subject?.Name ?? "Subj"} | Class: {cls?.Name ?? "?"} | Room: {room?.Code ?? "?"}", fontBody, Brushes.Black, e.MarginBounds.Left + 15, y);
                            y += 18;
                        }
                    }
                }

                y += 10;
                currentTeacherIndex++;
            }

            e.HasMorePages = false;
        };

        using var previewDlg = new PrintPreviewDialog { Document = pd, Width = 850, Height = 650 };
        previewDlg.ShowDialog();
    }
}
