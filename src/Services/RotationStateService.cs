using AiteProfiles.Core.Configuration;
using System;
using System.IO;
using System.Text.Json;

namespace AiteProfiles.Services;

public sealed class RotationStateService
{
    private readonly object _sync = new();
    private readonly string _statePath = Path.Combine(AppConfig.AppDataDir, "rotation_state.json");

    private bool _enabled;
    private string _lastProfileKey = string.Empty;

    public RotationStateService()
    {
        Restore();
    }

    public bool GetEnabled()
    {
        lock (_sync)
        {
            return _enabled;
        }
    }

    public string GetLastProfileKey()
    {
        lock (_sync)
        {
            return _lastProfileKey;
        }
    }

    public void SetEnabled(bool enabled)
    {
        lock (_sync)
        {
            _enabled = enabled;
            Persist();
        }
    }

    public void SetLastProfileKey(string profileKey)
    {
        lock (_sync)
        {
            _lastProfileKey = (profileKey ?? string.Empty).Trim();
            Persist();
        }
    }

    private void Restore()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_statePath))
                {
                    return;
                }

                var json = File.ReadAllText(_statePath);
                var state = JsonSerializer.Deserialize<RotationStateRecord>(json);
                if (state is null)
                {
                    return;
                }

                _enabled = state.Enabled;
                _lastProfileKey = state.LastProfileKey ?? string.Empty;
            }
            catch
            {
                _enabled = false;
                _lastProfileKey = string.Empty;
            }
        }
    }

    private void Persist()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_statePath)!);
            var json = JsonSerializer.Serialize(new RotationStateRecord
            {
                Enabled = _enabled,
                LastProfileKey = _lastProfileKey,
            });
            File.WriteAllText(_statePath, json);
        }
        catch
        {
            // best-effort persistence
        }
    }

    private sealed class RotationStateRecord
    {
        public bool Enabled { get; set; }
        public string LastProfileKey { get; set; } = string.Empty;
    }
}
