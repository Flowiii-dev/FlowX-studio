namespace flowX.Models;

public sealed class PresetEntry
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string FilePath { get; init; }
    public required bool IsBuiltIn { get; init; }
    public string Badge => IsBuiltIn ? "BUILT IN" : "MY PRESET";
}
