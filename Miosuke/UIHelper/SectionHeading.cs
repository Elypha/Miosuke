using Dalamud.Interface.ManagedFontAtlas;

namespace Miosuke.UiHelper;

internal static class SectionHeading
{
    public static void Draw(string title, ref bool expanded, IFontHandle? headingFont, string? date = null, bool isNew = false)
    {
        var em = ImGui.GetFontSize();
        var dateWidth = date == null ? 0 : ImGui.CalcTextSize(date).X;
        var newWidth = isNew ? ImGui.CalcTextSize("New").X : 0;
        var width = Math.Max(1, ImGui.GetContentRegionAvail().X);
        var origin = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        var indent = MathF.Round(em * 1.25f);
        var gap = MathF.Round(em * 0.5f);
        var labelWidth = Math.Max(1, width - indent);
        var top = origin + new Vector2(indent, MathF.Round(em * 0.3f));
        var metadataWidth = newWidth + dateWidth + (newWidth > 0 && dateWidth > 0 ? gap : 0);
        var dateX = origin.X + MathF.Max(0, width - dateWidth);
        float newX, newY, dateY;

        using (headingFont?.Push())
        {
            var fontSize = ImGui.GetFontSize();
            var label = ImGui.CalcTextSize(title, false, labelWidth);
            var height = Math.Max(label.Y, em);
            var labelY = top.Y + MathF.Round((height - label.Y) / 2);
            newX = top.X + label.X + gap;
            newY = dateY = top.Y + MathF.Round((height - em) / 2);
            if (metadataWidth > 0 && label.X + gap + metadataWidth > labelWidth)
            {
                newX = top.X;
                newY = dateY = top.Y + height;
                height += em;
                if (isNew && date != null && metadataWidth > labelWidth)
                {
                    dateY += em;
                    height += em;
                }
            }

            var size = new Vector2(width, height + 2 * (top.Y - origin.Y));
            if (ImGui.InvisibleButton("##heading", size)) expanded = !expanded;
            if (!ImGui.IsItemVisible()) return;
            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                draw.AddRectFilled(origin, origin + size, ImGui.GetColorU32(Ui.ColourCyan with { W = 0.07f }), gap / 2);
            }

            var colour = ImGui.GetColorU32(Ui.ColourCyan);
            var centre = new Vector2(origin.X + indent / 2, labelY + fontSize / 2);
            var r = MathF.Round(em * 0.25f);
            var a = expanded ? new Vector2(-r, -r * 0.6f) : new Vector2(-r * 0.6f, -r);
            var b = expanded ? new Vector2(r, -r * 0.6f) : new Vector2(r, 0);
            var c = expanded ? new Vector2(0, r) : new Vector2(-r * 0.6f, r);
            draw.AddTriangleFilled(centre + a, centre + b, centre + c, colour);
            draw.AddText(ImGui.GetFont(), fontSize, new Vector2(top.X, labelY), colour, title, labelWidth);
        }

        if (isNew)
            draw.AddText(new Vector2(newX, newY), ImGui.GetColorU32(Ui.ColourAccentLight), "New");
        if (date != null)
            draw.AddText(new Vector2(dateX, dateY), ImGui.GetColorU32(Ui.ColourWhite3), date);
    }
}
