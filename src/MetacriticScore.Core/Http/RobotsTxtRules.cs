using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MetacriticScore.Core
{
    /// <summary>
    /// Minimal robots.txt parser following RFC 9309 group selection, longest-match precedence
    /// and Allow-over-Disallow tie breaking.
    /// </summary>
    public sealed class RobotsTxtRules
    {
        private readonly List<Rule> rules;

        private RobotsTxtRules(List<Rule> rules)
        {
            this.rules = rules;
        }

        public static RobotsTxtRules Parse(string? content, string productToken = "*")
        {
            var groups = new List<Group>();
            Group? currentGroup = null;
            var hasDirectives = false;

            if (!string.IsNullOrEmpty(content))
            {
                var lines = content!.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                foreach (var rawLine in lines)
                {
                    var commentIndex = rawLine.IndexOf('#');
                    var line = (commentIndex >= 0 ? rawLine.Substring(0, commentIndex) : rawLine).Trim();
                    if (line.Length == 0)
                    {
                        continue;
                    }

                    var separatorIndex = line.IndexOf(':');
                    if (separatorIndex <= 0)
                    {
                        continue;
                    }

                    var field = line.Substring(0, separatorIndex).Trim().ToLowerInvariant();
                    var value = line.Substring(separatorIndex + 1).Trim();

                    if (field == "user-agent")
                    {
                        if (currentGroup == null || hasDirectives)
                        {
                            currentGroup = new Group();
                            groups.Add(currentGroup);
                            hasDirectives = false;
                        }

                        if (value.Length > 0)
                        {
                            currentGroup.UserAgents.Add(value.ToLowerInvariant());
                        }
                    }
                    else if (field == "allow" || field == "disallow")
                    {
                        if (currentGroup == null)
                        {
                            continue;
                        }

                        hasDirectives = true;
                        if (value.Length == 0)
                        {
                            continue;
                        }

                        currentGroup.Rules.Add(new Rule(field == "allow", value));
                    }
                    else if (field == "crawl-delay")
                    {
                        hasDirectives = true;
                    }
                }
            }

            var token = (productToken ?? "*").ToLowerInvariant();
            var selected = new List<Rule>();
            var specific = new List<Rule>();
            var wildcard = new List<Rule>();
            foreach (var group in groups)
            {
                if (group.UserAgents.Contains(token))
                {
                    specific.AddRange(group.Rules);
                }

                if (group.UserAgents.Contains("*"))
                {
                    wildcard.AddRange(group.Rules);
                }
            }

            selected.AddRange(specific.Count > 0 ? specific : wildcard);
            return new RobotsTxtRules(selected);
        }

        public bool IsAllowed(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return true;
            }

            Rule? best = null;
            foreach (var rule in rules)
            {
                if (!rule.Regex.IsMatch(path))
                {
                    continue;
                }

                if (best == null ||
                    rule.Length > best.Length ||
                    (rule.Length == best.Length && rule.Allow && !best.Allow))
                {
                    best = rule;
                }
            }

            return best == null || best.Allow;
        }

        private sealed class Group
        {
            public List<string> UserAgents { get; } = new List<string>();

            public List<Rule> Rules { get; } = new List<Rule>();
        }

        private sealed class Rule
        {
            public Rule(bool allow, string pattern)
            {
                Allow = allow;
                Pattern = pattern;
                Length = pattern.Length;
                Regex = Compile(pattern);
            }

            public bool Allow { get; }

            public string Pattern { get; }

            public int Length { get; }

            public Regex Regex { get; }

            private static Regex Compile(string pattern)
            {
                var anchored = pattern.EndsWith("$", StringComparison.Ordinal);
                var body = anchored ? pattern.Substring(0, pattern.Length - 1) : pattern;
                var builder = new StringBuilder("^");
                foreach (var character in body)
                {
                    if (character == '*')
                    {
                        builder.Append(".*");
                    }
                    else
                    {
                        builder.Append(Regex.Escape(character.ToString()));
                    }
                }

                if (anchored)
                {
                    builder.Append('$');
                }

                return new Regex(builder.ToString(), RegexOptions.Compiled);
            }
        }
    }
}
