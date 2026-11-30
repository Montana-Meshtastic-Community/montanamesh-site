using System.ComponentModel.DataAnnotations;
using MimeKit;

namespace MontanaMesh.Web.Models;

public class ContactViewModel : IValidatableObject
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";

    [Required, StringLength(5000, MinimumLength = 10)]
    public string Message { get; set; } = "";

    public string? Website { get; set; }

    // Protected issue time of the rendered form; see ContactFormClock.
    public string? FormIssued { get; set; }

    internal const int MaxLinks = 2;

    // [EmailAddress] accepts some strings MimeKit cannot use as a Reply-To address.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CountLinks(Message) + CountLinks(Name) > MaxLinks)
        {
            yield return new ValidationResult(
                $"Please include no more than {MaxLinks} links.", [nameof(Message)]);
        }
        if (HasLettersButNoLatin(Message))
        {
            yield return new ValidationResult(
                "Please write your message in English so we can read it.", [nameof(Message)]);
        }

        if (string.IsNullOrWhiteSpace(Email)) yield break;

        // MimeKit decodes punycode domains, so compare only that one bare mailbox was parsed.
        var parsed = MailboxAddress.TryParse(Email, out var mailbox)
            && string.IsNullOrEmpty(mailbox.Name)
            && mailbox.Route.Count == 0;
        if (!parsed)
        {
            yield return new ValidationResult(
                "Enter one email address, like name@example.com, with no spaces or commas.",
                [nameof(Email)]);
        }
    }

    private static readonly System.Text.RegularExpressions.Regex LinkPattern = new(
        @"https?://\S+|(?<![/\w.])www\.\S+",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(200));

    private static int CountLinks(string? text) =>
        string.IsNullOrEmpty(text) ? 0 : LinkPattern.Count(text);

    // Spam in other scripts (Cyrillic, CJK, ...) is common; real messages here use Latin letters.
    private static bool HasLettersButNoLatin(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        var letters = text.Where(char.IsLetter).ToList();
        return letters.Count > 0 && !letters.Any(IsLatin);
    }

    private static bool IsLatin(char letter) =>
        letter is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '\u00C0' and <= '\u024F' or >= '\u1E00' and <= '\u1EFF';
}
