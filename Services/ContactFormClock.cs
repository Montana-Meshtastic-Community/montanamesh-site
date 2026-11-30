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

    private readonly IDataProtector protector = provider.CreateProtector("MontanaMesh.Contact.FormIssued.v1");

    public string Issue() =>
        protector.Protect(time.GetUtcNow().ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture));

    /// <summary>True when the stamp is missing, forged, or newer than the minimum fill time.</summary>
    public bool IsTooFast(string? stamp)
    {
        if (string.IsNullOrEmpty(stamp)) return true;
        try
        {
            var issued = long.Parse(protector.Unprotect(stamp), CultureInfo.InvariantCulture);
            return time.GetUtcNow() - DateTimeOffset.FromUnixTimeMilliseconds(issued) < MinimumFillTime;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or OverflowException)
        {
            return true;
        }
    }
}
