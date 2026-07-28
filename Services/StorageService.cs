using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using NativeApp.Models;

namespace NativeApp.Services;

public class StorageService
{
    private readonly string _dataDirectory;
    private readonly JsonSerializerOptions _jsonOptions;

    public StorageService()
    {
        _dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NativeTimetableApp");
        if (!Directory.Exists(_dataDirectory))
        {
            Directory.CreateDirectory(_dataDirectory);
        }

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        _jsonOptions.Converters.Add(new JsonStringEnumConverter());
    }

    private readonly System.Threading.SemaphoreSlim _saveSemaphore = new(1, 1);

    public class ProjectLoadResult
    {
        public TimetableProject? Project { get; set; }
        public bool FileExisted { get; set; }
        public bool ReadFailed { get; set; }
        public bool RecoveredFromBackup { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public async Task SaveProjectAsync(TimetableProject project, string filename = "project.json")
    {
        await _saveSemaphore.WaitAsync();
        string filePath = Path.Combine(_dataDirectory, filename);
        string tempFilePath = Path.Combine(_dataDirectory, $"project_{Guid.NewGuid():N}.tmp");

        try
        {
            using (var fileStream = File.Create(tempFilePath))
            {
                await JsonSerializer.SerializeAsync(fileStream, project, _jsonOptions);
            }

            // Atomic save
            if (File.Exists(filePath))
            {
                File.Replace(tempFilePath, filePath, filePath + ".bak");
            }
            else
            {
                File.Move(tempFilePath, filePath);
            }
        }
        catch (Exception ex)
        {
            if (File.Exists(tempFilePath))
            {
                try { File.Delete(tempFilePath); } catch { }
            }
            throw new InvalidOperationException($"Save failed: {ex.Message}", ex);
        }
        finally
        {
            _saveSemaphore.Release();
        }
    }

    public async Task<ProjectLoadResult> LoadProjectAsync(string filename = "project.json")
    {
        string filePath = Path.Combine(_dataDirectory, filename);
        string bakPath = filePath + ".bak";

        if (!File.Exists(filePath))
        {
            // Check if only .bak exists
            if (File.Exists(bakPath))
            {
                filePath = bakPath;
            }
            else
            {
                return new ProjectLoadResult { FileExisted = false };
            }
        }

        try
        {
            using var fileStream = File.OpenRead(filePath);
            var project = await JsonSerializer.DeserializeAsync<TimetableProject>(fileStream, _jsonOptions);
            return new ProjectLoadResult { Project = project, FileExisted = true, ReadFailed = project == null };
        }
        catch (Exception ex)
        {
            // Primary file read failed - attempt recovery from backup if main file was used
            if (File.Exists(bakPath) && filePath != bakPath)
            {
                try
                {
                    using var bakStream = File.OpenRead(bakPath);
                    var bakProject = await JsonSerializer.DeserializeAsync<TimetableProject>(bakStream, _jsonOptions);
                    if (bakProject != null)
                    {
                        return new ProjectLoadResult
                        {
                            Project = bakProject,
                            FileExisted = true,
                            ReadFailed = false,
                            RecoveredFromBackup = true,
                            ErrorMessage = $"Primary project file was corrupted. Successfully recovered from {filename}.bak."
                        };
                    }
                }
                catch { }
            }

            return new ProjectLoadResult
            {
                FileExisted = true,
                ReadFailed = true,
                ErrorMessage = $"Failed to read project file: {ex.Message}"
            };
        }
    }

    public async Task SaveSnapshotAsync(ProjectSnapshot snapshot)
    {
        string snapshotsDir = Path.Combine(_dataDirectory, "snapshots");
        if (!Directory.Exists(snapshotsDir)) Directory.CreateDirectory(snapshotsDir);

        string filename = $"snapshot_{snapshot.Id}.json";
        string filePath = Path.Combine(snapshotsDir, filename);

        using var stream = File.Create(filePath);
        await JsonSerializer.SerializeAsync(stream, snapshot, _jsonOptions);
    }

    public async Task<System.Collections.Generic.List<ProjectSnapshot>> LoadSnapshotsAsync()
    {
        var list = new System.Collections.Generic.List<ProjectSnapshot>();
        string snapshotsDir = Path.Combine(_dataDirectory, "snapshots");
        if (!Directory.Exists(snapshotsDir)) return list;

        foreach (var file in Directory.GetFiles(snapshotsDir, "*.json"))
        {
            try
            {
                using var stream = File.OpenRead(file);
                var snap = await JsonSerializer.DeserializeAsync<ProjectSnapshot>(stream, _jsonOptions);
                if (snap != null) list.Add(snap);
            }
            catch { }
        }

        return list.OrderByDescending(s =>
        {
            if (DateTimeOffset.TryParse(s.Timestamp, out var dto)) return dto;
            return DateTimeOffset.MinValue;
        }).ToList();
    }

    public Task DeleteSnapshotAsync(string snapshotId)
    {
        string snapshotsDir = Path.Combine(_dataDirectory, "snapshots");
        string filePath = Path.Combine(snapshotsDir, $"snapshot_{snapshotId}.json");
        if (File.Exists(filePath))
        {
            try { File.Delete(filePath); } catch { }
        }
        return Task.CompletedTask;
    }
}
