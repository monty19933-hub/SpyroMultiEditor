using Spyro.Editor.Core.Objectives;

/// <summary>What the Guidebook's or the Atlas's row routine drew, in words: "x,y,picture found/placed" for each kind.</summary>
static class GuidebookRow
{
    /// <summary>The row expected: its left edge, its top, how far apart the kinds are and their counts (null: not there).</summary>
    public static string Text(GuidebookIcons.Place place, int left, int y, int step, string? dragons, string? others, bool small = false)
    {
        string? One(int kind, string? count, int x) => count == null ? null : $"{x},{y},{place.Corner + 32 * kind:X8} {(small ? "small " : "")}{count}";
        return string.Join(" | ", new[] { One(0, dragons, left), One(1, others, dragons == null ? left : left + step) }.OfType<string>());
    }

    /// <summary>The row drawn: every picture is a plain 40-byte quad of its sheet's size in the frame's own drawing room, linked
    /// once, with its count at its place beside it. A small one is two thirds the size on screen, from the same picture.</summary>
    public static string Read(IEnumerable<(uint At, uint A0, int A1, int A2, string Text)> calls, Func<uint, uint> word, uint cursor, uint frame, uint link, uint text, int numberY, int smallNumberY = -1)
    {
        List<string> row = [];
        string picture = "";
        bool small = false;
        uint next = frame;
        foreach (var c in calls)
        {
            if (c.At == link)
            {
                uint p = c.A0, corner = word(p + 8), uv = word(p + 12), page = word(p + 20);
                small = smallNumberY >= 0 && word(p + 16) == corner + GuidebookIcons.SmallWidth;
                int width = small ? GuidebookIcons.SmallWidth : GuidebookIcons.Width, height = small ? GuidebookIcons.SmallHeight : GuidebookIcons.Height;
                bool quad = p == next && word(p) == 0x09000000 && word(p + 4) == 0x2D000000
                    && word(p + 16) == corner + width && word(p + 24) == corner + (height << 16) && word(p + 32) == corner + width + (height << 16)
                    && (page & 0xFFFF) == (uv & 0xFFFF) + GuidebookIcons.Width && (page & 0xFF) > (uv & 0xFF)
                    && word(p + 28) == uv + (GuidebookIcons.Height << 8) && word(p + 36) == page + (GuidebookIcons.Height << 8);
                picture = $"{corner & 0xFFFF},{corner >> 16},{(quad ? uv : 0):X8}";
                next += 40;
            }
            else if (c.At == text)
            {
                if (picture == "") row.Add($"{c.A1},{c.A2}:{c.Text}");
                else
                {
                    var at = picture.Split(',');
                    bool beside = c.A1 == int.Parse(at[0]) + (small ? GuidebookIcons.SmallNumberX : GuidebookIcons.NumberX)
                        && c.A2 == int.Parse(at[1]) + (small ? smallNumberY : numberY);
                    row.Add($"{picture} {(small ? "small " : "")}{(beside ? "" : "away: ")}{c.Text}");
                }
                picture = "";
            }
        }
        if (cursor != next) row.Add("the frame's drawing room does not end after the pictures");
        return string.Join(row.Any(r => r.Contains(':')) ? " " : " | ", row);
    }
}
