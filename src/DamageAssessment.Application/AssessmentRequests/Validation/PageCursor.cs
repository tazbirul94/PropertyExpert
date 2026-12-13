using System.Buffers.Text;
using System.Globalization;
using System.Text;

namespace DamageAssessment.Application.AssessmentRequests.Validation;

/// <summary>
/// The position of the last item of a page: its creation time and id, the sort key of the list (Plan decision 10). Opaque on the wire:
/// base64url of <c>{ticks}.{id}</c>. The next page is "strictly older than this position", so new requests, which sort before it, never
/// shift a page that is still to come.
/// </summary>
public readonly record struct PageCursor(DateTimeOffset CreatedAtUtc, Guid Id)
{
    public string Encode() =>
        Base64Url.EncodeToString(Encoding.ASCII.GetBytes($"{CreatedAtUtc.UtcTicks.ToString(CultureInfo.InvariantCulture)}.{Id:D}"));

    public static bool TryDecode(string text, out PageCursor cursor)
    {
        cursor = default;
        byte[] bytes;
        try
        {
            bytes = Base64Url.DecodeFromChars(text);
        }
        catch (FormatException) // the Try... variant throws it too: its Try only covers a too-small buffer
        {
            return false;
        }

        var parts = Encoding.ASCII.GetString(bytes).Split('.');
        if (parts.Length != 2
            || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            || ticks > DateTime.MaxValue.Ticks
            || !Guid.TryParseExact(parts[1], "D", out var id))
        {
            return false;
        }

        cursor = new PageCursor(new DateTimeOffset(ticks, TimeSpan.Zero), id);
        return true;
    }
}
