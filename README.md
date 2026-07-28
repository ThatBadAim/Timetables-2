# Timetabling Desktop Application

A modern, native Windows desktop timetabling application built with C# 14 and .NET 10.

## 🚀 Features

- **Timetable Master Grid**: Full view options by Teacher, Room, and Class Group with drag-and-drop assignment repositioning.
- **Clash Detection Engine**: Real-time validation for teacher double-bookings, room conflicts, PPA deficits, room capacity violations, and unmet curriculum requirements.
- **Auto-Scheduler**: Constraint-aware timetable generator respecting teacher workloads, room tags, and locked assignments.
- **Version Snapshots & Safety**: Instant UTC-timestamped version snapshots with automatic safety backups before restore.
- **CSV Data Import**: Column mapping confirmation UI with validation and duplicate code detection.
- **Analytics & Workload**: Interactive teacher workload and room occupancy utilization metrics.
- **Master HTML Export & Multi-Page Printing**: Clean HTML reports and paginated GDI print previews.

## 🛠️ Build & Test

### Requirements
- .NET 10.0 SDK

### Commands
```powershell
# Build application
dotnet build

# Run unit test suite
dotnet test Tests/NativeApp.Tests.csproj

# Run application
dotnet run
```
