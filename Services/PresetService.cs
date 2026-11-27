using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using flowX.Models;

namespace flowX.Services;

public sealed class PresetService
{
    private readonly string _userDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "Presets");
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true, WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    public PresetService() => Directory.CreateDirectory(_userDirectory);

    public IReadOnlyList<PresetEntry> LoadAll()
    {
        var entries = new List<PresetEntry>();
        var builtIn = Path.Combine(AppContext.BaseDirectory, "Packs", "Crosshairs");
        if (Directory.Exists(builtIn))
            foreach (var file in Directory.EnumerateFiles(builtIn, "*.json").OrderBy(Path.GetFileName))
                TryAdd(entries, file, true);
        foreach (var file in Directory.EnumerateFiles(_userDirectory, "*.json").OrderBy(Path.GetFileName))
            TryAdd(entries, file, false);
        return entries;
    }

    public CrosshairConfig Read(PresetEntry entry)
    {
        var json = File.ReadAllText(entry.FilePath);
        var config = JsonSerializer.Deserialize<CrosshairConfig>(json, JsonOptions) ?? throw new InvalidDataException("The preset file is empty.");
        Validate(config);
        return config;
    }

    public PresetEntry SaveUserPreset(CrosshairConfig config, string name, string? existingPath = null)
    {
        name = SanitizeName(name);
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("Enter a preset name.");
        var path = existingPath is not null && existingPath.StartsWith(_userDirectory, StringComparison.OrdinalIgnoreCase)
            ? existingPath : Path.Combine(_userDirectory, name + ".json");
        if (File.Exists(path) && !string.Equals(path, existingPath, StringComparison.OrdinalIgnoreCase))
            throw new IOException("A preset with that name already exists.");
        var copy = config.Clone();
        copy.Name = name;
        File.WriteAllText(path, JsonSerializer.Serialize(copy, JsonOptions));
        return new PresetEntry { Name = name, Description = copy.Description, FilePath = path, IsBuiltIn = false };
    }

    public PresetEntry Import(string path)
    {
        var config = JsonSerializer.Deserialize<CrosshairConfig>(File.ReadAllText(path), JsonOptions) ?? throw new InvalidDataException("The JSON file did not contain a preset.");
        Validate(config);
        var name = SanitizeName(config.Name);
        if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(path);
        config.Name = name;
        var destination = Path.Combine(_userDirectory, name + ".json");
        var suffix = 2;
        while (File.Exists(destination)) destination = Path.Combine(_userDirectory, $"{name} ({suffix++}).json");
        config.Name = Path.GetFileNameWithoutExtension(destination);
        File.WriteAllText(destination, JsonSerializer.Serialize(config, JsonOptions));
        return new PresetEntry { Name = config.Name, Description = config.Description, FilePath = destination, IsBuiltIn = false };
    }

    public void Export(CrosshairConfig config, string path) => File.WriteAllText(path, JsonSerializer.Serialize(config, JsonOptions));

    public void Delete(PresetEntry entry)
    {
        if (entry.IsBuiltIn || !entry.FilePath.StartsWith(_userDirectory, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Built-in presets cannot be deleted.");
        File.Delete(entry.FilePath);
    }

    public string Rename(PresetEntry entry, string name, CrosshairConfig config)
    {
        if (entry.IsBuiltIn || !entry.FilePath.StartsWith(_userDirectory, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Built-in presets cannot be renamed.");
        name = SanitizeName(name);
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("Enter a preset name.");
        var destination = Path.Combine(_userDirectory, name + ".json");
        if (!string.Equals(destination, entry.FilePath, StringComparison.OrdinalIgnoreCase) && File.Exists(destination))
            throw new IOException("A preset with that name already exists.");
        var copy = config.Clone();
        copy.Name = name;
        File.WriteAllText(destination, JsonSerializer.Serialize(copy, JsonOptions));
        if (!string.Equals(destination, entry.FilePath, StringComparison.OrdinalIgnoreCase)) File.Delete(entry.FilePath);
        return destination;
    }

    public static void Validate(CrosshairConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.Name)) throw new InvalidDataException("The preset needs a name.");
        if (!IsColor(config.Color) || !IsColor(config.OutlineColor) || !IsColor(config.CenterDotColor)) throw new InvalidDataException("One or more preset colors are invalid.");
        if (config.LineLength is < 0 or > 80 || config.Thickness is < 1 or > 16 || config.CenterGap is < 0 or > 40)
            throw new InvalidDataException("The preset contains values outside the supported range.");
    }

    private void TryAdd(List<PresetEntry> entries, string path, bool builtIn)
    {
        try
        {
            var config = JsonSerializer.Deserialize<CrosshairConfig>(File.ReadAllText(path), JsonOptions);
            if (config is null) return;
            Validate(config);
            entries.Add(new PresetEntry { Name = config.Name, Description = config.Description, FilePath = path, IsBuiltIn = builtIn });
        }
        catch { /* One damaged preset should not prevent the rest of the library loading. */ }
    }

    private static bool IsColor(string value) => value.Length == 9 && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);
    private static string SanitizeName(string name) => string.Join("", name.Trim().Where(c => !Path.GetInvalidFileNameChars().Contains(c))).Trim();
}


