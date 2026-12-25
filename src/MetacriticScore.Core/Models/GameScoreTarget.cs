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
        public GameScoreTarget(string id, string name, IEnumerable<string>? links = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? string.Empty;
            Links = (links ?? Enumerable.Empty<string>())
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToArray();
        }

        public string Id { get; }

        public string Name { get; }

        public IReadOnlyList<string> Links { get; }
    }
}
