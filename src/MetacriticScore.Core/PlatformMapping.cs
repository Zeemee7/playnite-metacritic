namespace MetacriticScore.Core
{
    /// <summary>
    /// Maps a Playnite platform name to a Metacritic platform identifier. A missing
    /// Metacritic platform means that the Playnite platform is left unmapped.
    /// </summary>
    public sealed class PlatformMapping
    {
        public string PlaynitePlatform { get; set; } = string.Empty;

        public string? MetacriticPlatform { get; set; }
    }
}
