using System;
using System.Collections.Generic;
using System.Linq;

namespace MetacriticScore.Core
{
    /// <summary>
    /// Minimal game information required to look up scores.
    /// </summary>
    public sealed class GameScoreTarget
    {
        public GameScoreTarget(
            string id,
            string name,
            IEnumerable<string>? links = null,
            int? criticScore = null,
            int? communityScore = null,
            IEnumerable<string>? platforms = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? string.Empty;
            Links = (links ?? Enumerable.Empty<string>())
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToArray();
            Platforms = (platforms ?? Enumerable.Empty<string>())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToArray();
            CriticScore = criticScore;
            CommunityScore = communityScore;
        }

        public string Id { get; }

        public string Name { get; }

        public IReadOnlyList<string> Links { get; }

        public IReadOnlyList<string> Platforms { get; }

        public int? CriticScore { get; }

        public int? CommunityScore { get; }
    }
}
