using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using MITMConnect.Models;

namespace MITMConnect.Services
{
    public sealed class SettingsService : ISettingsService
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRunValueName = "MITMConnect";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private readonly string settingsFilePath;

        public AppSettings Settings { get; private set; }

        public SettingsService()
        {
            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "MITMConnect");
            Directory.CreateDirectory(appDataDir);
            settingsFilePath = Path.Combine(appDataDir, "settings.json");
            Settings = Load();
        }

        private AppSettings Load()
        {
            try
            {
                if (File.Exists(settingsFilePath))
                {
                    string json = File.ReadAllText(settingsFilePath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                    if (loaded != null)
                    {
                        return loaded;
                    }
                }
            }
            catch
            {
            }
            return new AppSettings();
        }

        public void Save()
        {
            string json = JsonSerializer.Serialize(Settings, JsonOptions);
            File.WriteAllText(settingsFilePath, json);
        }

        public void SaveQuietly()
        {
            try
            {
                Save();
            }
            catch
            {
            }
        }

        public void ApplyStartWithWindows(bool enable)
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
                if (key == null) return;

                if (enable)
                {
                    string? exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(exePath))
                    {
                        key.SetValue(AppRunValueName, $"\"{exePath}\"");
                    }
                }
                else
                {
                    key.DeleteValue(AppRunValueName, throwOnMissingValue: false);
                }
            }
            catch
            {
            }
        }
    }
}
