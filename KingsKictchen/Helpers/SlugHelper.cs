using System.Globalization;
using System.Text;

namespace KingsKitchen.Api.Helpers;

public static class SlugHelper
{
    /// <summary>"Vitapro Vortex 1500W Blender!" becomes "vitapro-vortex-1500w-blender". Accents are dropped.</summary>
    public static string Slugify(string text)
    {
        var decomposed = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        var lastWasDash = false;

        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;

            if (ch < 128 && char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                lastWasDash = false;
            }
            else if (!lastWasDash && sb.Length > 0)
            {
                sb.Append('-');
                lastWasDash = true;
            }
        }

        var slug = sb.ToString().Trim('-');
        return slug.Length > 140 ? slug[..140].Trim('-') : slug;
    }
}