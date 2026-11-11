using System.Collections.Generic;

namespace BreakthroughGame
{
    /// <summary>One line of the engine's gui/presets.txt.</summary>
    public sealed class AgentPreset
    {
        public string Role;         // easy, medium, hard, watch_white, watch_black, preset
        public string Name;         // display name
        public string CanonicalId;  // the engine agent ID string, sent verbatim to the engine server
        public string Description;
    }

    /// <summary>Parses gui/presets.txt: lines of "role | name | canonical id | description", with # comments.</summary>
    public static class AgentPresets
    {
        public static List<AgentPreset> Parse(string text)
        {
            var result = new List<AgentPreset>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] f = line.Split('|');
                if (f.Length < 3) continue;
                result.Add(new AgentPreset
                {
                    Role = f[0].Trim(),
                    Name = f[1].Trim(),
                    CanonicalId = f[2].Trim(),
                    Description = f.Length > 3 ? f[3].Trim() : ""
                });
            }
            return result;
        }

        public static AgentPreset FindByRole(List<AgentPreset> presets, string role)
        {
            foreach (var p in presets) if (p.Role == role) return p;
            return null;
        }
    }
}
