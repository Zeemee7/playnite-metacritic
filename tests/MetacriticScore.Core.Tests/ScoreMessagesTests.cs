using System;
using System.Linq;
using MetacriticScore.Core;
using Xunit;

namespace MetacriticScore.Core.Tests
{
    public class ScoreMessagesTests
    {
        [Fact]
        public void FormatGameNotFound_NamesGameAndExplainsLinkResolution()
        {
            var message = ScoreMessages.FormatGameNotFound("Hello Neighbor Alpha Version");

            Assert.Contains("'Hello Neighbor Alpha Version'", message);
            Assert.Contains("not found", message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Metacritic game URL", message);
            Assert.Contains("Links in Playnite", message);
        }

        [Fact]
        public void FormatGameNotFound_HandlesMissingName()
        {
            var message = ScoreMessages.FormatGameNotFound("   ");

            Assert.Contains("(unnamed game)", message);
        }

        [Fact]
        public void FormatNotFoundGames_ListsAllNamesWhenFew()
        {
            var message = ScoreMessages.FormatNotFoundGames(new[] { "Quake II (Original)", "The Talos Principle: Gold Edition" });

            Assert.Equal(
                "Not found on Metacritic: Quake II (Original), The Talos Principle: Gold Edition. " +
                ScoreMessages.NotFoundResolutionHint,
                message);
        }

        [Fact]
        public void FormatNotFoundGames_CapsLongListsAndKeepsHint()
        {
            var names = Enumerable.Range(1, 7).Select(index => $"Game {index}").ToList();

            var message = ScoreMessages.FormatNotFoundGames(names);

            Assert.Contains("Game 1", message);
            Assert.Contains("Game 5", message);
            Assert.DoesNotContain("Game 6", message);
            Assert.Contains("and 2 more", message);
            Assert.Contains(ScoreMessages.NotFoundResolutionHint, message);
        }

        [Fact]
        public void FormatNotFoundGames_ReturnsEmptyForNoGames()
        {
            Assert.Equal(string.Empty, ScoreMessages.FormatNotFoundGames(Array.Empty<string>()));
        }
    }
}
