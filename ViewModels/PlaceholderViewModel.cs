namespace flowX.ViewModels;

public sealed class PlaceholderViewModel(string section, string description)
{
    public string Title => section switch { "Cursor" => "Cursor Studio", "Scope" => "Scope Studio", _ => "Gallery Hub" };
    public string Description { get; } = description;
    public string Icon => section switch { "Cursor" => "⌖", "Scope" => "◎", _ => "▦" };
    public string Tagline => section switch { "Cursor" => "POINTER LAB", "Scope" => "SIGHT DESIGN", _ => "LOADOUT LIBRARY" };
    public string CardTitle => section switch { "Cursor" => "Make every movement yours", "Scope" => "A clearer picture at range", _ => "Your next setup starts here" };
    public string CardText => section switch { "Cursor" => "Cursor packs, movement trails, and desktop profiles are planned for a future flowX release.", "Scope" => "Design variable zoom reticles, rings, and range marks in a dedicated sight workspace.", _ => "A curated space for crosshair packs, creator collections, and saved loadouts." };
}
