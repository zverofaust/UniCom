namespace UniCom.Prototype
{
    // Reads and replaces one named { ... } block of a ship definition file without rewriting the rest,
    // so saving weapons or effects never touches a ship's stats.
    internal static class ShipFileText
    {
        public static string Block(string text, string key)
        {
            if (!Find(text, key, out int start, out int end)) return null;
            return text.Substring(start, end - start);
        }

        // Replaces the block, or adds it at the end of the file if there is none yet.
        public static string WithBlock(string text, string key, string json)
        {
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            string block = json.Replace("\r\n", "\n").Trim().Replace("\n", newline + "  ");
            if (Find(text, key, out int start, out int end))
                return text.Substring(0, start) + block + text.Substring(end);
            int close = text.LastIndexOf('}');
            string before = text.Substring(0, close).TrimEnd();
            string comma = before.EndsWith("{") ? "" : ",";
            return before + comma + newline + "  \"" + key + "\": " + block + newline + text.Substring(close);
        }

        // Finds the object belonging to a key of the file's outermost object.
        private static bool Find(string text, string key, out int start, out int end)
        {
            start = end = 0;
            if (text == null) return false;
            int depth = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']') depth--;
                else if (c == '"')
                {
                    int close = EndOfString(text, i);
                    bool matches = depth == 1 && close - i - 1 == key.Length && string.CompareOrdinal(text, i + 1, key, 0, key.Length) == 0;
                    i = close;
                    if (!matches) continue;
                    int colon = SkipSpace(text, close + 1);
                    if (colon >= text.Length || text[colon] != ':') continue;
                    int open = SkipSpace(text, colon + 1);
                    if (open >= text.Length || text[open] != '{') return false;
                    start = open;
                    end = EndOfObject(text, open) + 1;
                    return end > 0;
                }
            }
            return false;
        }

        private static int SkipSpace(string text, int i)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            return i;
        }

        private static int EndOfString(string text, int open)
        {
            for (int i = open + 1; i < text.Length; i++)
            {
                if (text[i] == '\\') i++;
                else if (text[i] == '"') return i;
            }
            return text.Length - 1;
        }

        private static int EndOfObject(string text, int open)
        {
            int depth = 0;
            for (int i = open; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"') i = EndOfString(text, i);
                else if (c == '{') depth++;
                else if (c == '}' && --depth == 0) return i;
            }
            return -1;
        }
    }
}
