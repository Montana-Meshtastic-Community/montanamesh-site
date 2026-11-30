using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace MontanaMesh.Web.Services;

/// <summary>
/// Stamps each rendered contact form with a tamper-proof issue time. Spam bots fetch
/// the form and post it back within a second or two; people take longer to type.
/// </summary>
public sealed class ContactFormClock(IDataProtectionProvider provider, TimeProvider time)
{
    public static readonly TimeSpan MinimumFillTime = TimeSpan.FromSeconds(4);
    // Bounds how long one fetched stamp can be replayed.
    public static readonly TimeSpan MaximumAge = TimeSpan.FromHours(6);

    private readonly IDataProtector protector = provider.CreateProtector("MontanaMesh.Contact.FormIssued.v1");

    public string Issue() =>
        protector.Protect(time.GetUtcNow().ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture));

    /// <summary>True when the stamp is missing, forged, expired, or newer than the minimum fill time.</summary>
    public bool IsTooFast(string? stamp) => Age(stamp) is not { } age || age < MinimumFillTime || age > MaximumAge;

    /// <summary>
    /// The stamp to render again: the visitor's own when it is genuine and unexpired, so a
    /// form re-shown after a validation or delivery error can be resent at once.
    /// </summary>
    public string Reissue(string? stamp) => Age(stamp) is { } age && age <= MaximumAge ? stamp! : Issue();

    private TimeSpan? Age(string? stamp)
    {
        if (string.IsNullOrEmpty(stamp)) return null;
        try
        {
            var issued = long.Parse(protector.Unprotect(stamp), CultureInfo.InvariantCulture);
            return time.GetUtcNow() - DateTimeOffset.FromUnixTimeMilliseconds(issued);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or OverflowException)
        {
            return null;
        }
    }
}
