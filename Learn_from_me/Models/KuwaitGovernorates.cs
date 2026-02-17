namespace OvensHug.Models
{
    /// <summary>
    /// Kuwait's 6 official governorates with their canonical names and aliases.
    /// </summary>
    public static class KuwaitGovernorates
    {
        /// <summary>
        /// Canonical names of Kuwait's 6 governorates.
        /// </summary>
        public static readonly string[] CanonicalNames =
        {
            "Capital",
            "Hawalli",
            "Farwaniya",
            "Ahmadi",
            "Jahra",
            "Mubarak Al-Kabeer"
        };

        /// <summary>
        /// Mapping of aliases/alternative names to canonical names (case-insensitive).
        /// </summary>
        private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
        {
            // Capital governorate aliases
            { "Capital", "Capital" },
            { "Al Asimah", "Capital" },
            { "Al-Asimah", "Capital" },
            { "Asimah", "Capital" },
            { "Kuwait City", "Capital" },
            { "Kuwait", "Capital" },
            
            // Hawalli aliases
            { "Hawalli", "Hawalli" },
            { "Hawally", "Hawalli" },
            
            // Farwaniya aliases
            { "Farwaniya", "Farwaniya" },
            { "Al Farwaniyah", "Farwaniya" },
            { "Al-Farwaniyah", "Farwaniya" },
            
            // Ahmadi aliases
            { "Ahmadi", "Ahmadi" },
            { "Al Ahmadi", "Ahmadi" },
            { "Al-Ahmadi", "Ahmadi" },
            
            // Jahra aliases
            { "Jahra", "Jahra" },
            { "Al Jahra", "Jahra" },
            { "Al-Jahra", "Jahra" },
            
            // Mubarak Al-Kabeer aliases
            { "Mubarak Al-Kabeer", "Mubarak Al-Kabeer" },
            { "Mubarak Al Kabeer", "Mubarak Al-Kabeer" },
            { "Mubarak", "Mubarak Al-Kabeer" },
            { "Mubarak Alkabeer", "Mubarak Al-Kabeer" }
        };

        /// <summary>
        /// Attempts to normalize a governorate name to its canonical form.
        /// </summary>
        /// <param name="input">The input governorate name.</param>
        /// <param name="canonical">The canonical name if found.</param>
        /// <returns>True if a valid governorate was found.</returns>
        public static bool TryGetCanonical(string? input, out string canonical)
        {
            canonical = string.Empty;
            if (string.IsNullOrWhiteSpace(input))
                return false;

            var trimmed = input.Trim();
            if (Aliases.TryGetValue(trimmed, out var found))
            {
                canonical = found;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Checks if the input is a valid Kuwait governorate.
        /// </summary>
        public static bool IsValid(string? input)
        {
            return TryGetCanonical(input, out _);
        }

        /// <summary>
        /// Gets the canonical name or throws if invalid.
        /// </summary>
        public static string GetCanonical(string input)
        {
            if (TryGetCanonical(input, out var canonical))
                return canonical;
            throw new ArgumentException($"Invalid governorate: {input}");
        }
    }
}
