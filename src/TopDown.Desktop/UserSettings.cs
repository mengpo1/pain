using System.Text.Json;
using TopDown.Content.Json;

namespace TopDown.Desktop;

/// <summary>Per-player preferences saved in the user folder (never in the content folders).</summary>
public sealed class UserSettings
{
    public string? Language { get; set; }
    public string Profile { get; set; } = "action";
    public string? Modifier { get; set; }
    public float MasterVolume { get; set; } = 0.8f;
    public float MusicVolume { get; set; } = 0.6f;
    public float AmbienceVolume { get; set; } = 0.8f;
    public float EffectsVolume { get; set; } = 0.9f;
    public float UiVolume { get; set; } = 0.7f;
    public bool Fullscreen { get; set; }
    public int WindowWidth { get; set; } = 1280;
    public int WindowHeight { get; set; } = 720;
    public bool VSync { get; set; } = true;
    public float ScreenShake { get; set; } = 1f;
    /// <summary>
    /// Flashing effects (the backdrop strobing on kills). On by default, so existing settings files keep
    /// what they had; players sensitive to flashing lights turn it off, independently of the shake.
    /// </summary>
    public bool Flashes { get; set; } = true;
    /// <summary>
    /// ACTION-03/E4: how much of the red that grows with the danger of a floor struggle is shown (0 to 1; prototype packs
    /// only). The E3 heartbeat, edges and tremor keep their own controls (Y, screen shake).
    /// </summary>
    public float StressRed { get; set; } = 1f;
    /// <summary>
    /// ACTION-04/E2: difficulty level chosen per content profile (profile id → level name). A profile missing here plays at
    /// Normal; profiles without a difficulty.json never read nor write it. See <see cref="DifficultySelection"/>.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Dictionary<string, string> Difficulty { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The file's view of <see cref="Difficulty"/>: written only when a choice was made, so that the profiles without a
    /// catalog never get a "difficulty" key; null when read ("difficulty": null) means no choice.
    /// </summary>
    [System.Text.Json.Serialization.JsonPropertyName("difficulty")]
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? DifficultyFile
    {
        get => Difficulty.Count == 0 ? null : Difficulty;
        set => Difficulty = value is null ? new Dictionary<string, string>(StringComparer.Ordinal) : new Dictionary<string, string>(value, StringComparer.Ordinal);
    }
    /// <summary>Multiplies the content's camera zoom.</summary>
    public float Zoom { get; set; } = 1f;
    /// <summary>Action name → bindings ("W", "Mouse:Left"…). Missing actions keep their defaults.</summary>
    public Dictionary<string, List<string>> Bindings { get; set; } = new();

    public static UserSettings Load(string path)
    {
        if (!File.Exists(path)) return new UserSettings();
        try
        {
            string json = File.ReadAllText(path);
            var options = new JsonSerializerOptions(ContentJson.Options) { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Skip };
            return JsonSerializer.Deserialize<UserSettings>(json, options) ?? new UserSettings();
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            Log.Warning($"Settings file '{path}' is invalid ({exception.Message}); defaults are used.");
            return new UserSettings();
        }
    }

    public void Save(string path)
    {
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(this, ContentJson.Options));
        }
        catch (IOException exception)
        {
            Log.Warning($"Cannot save settings to '{path}': {exception.Message}");
        }
    }
}
