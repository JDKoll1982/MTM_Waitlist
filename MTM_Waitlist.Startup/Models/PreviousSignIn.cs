namespace MTM_Waitlist.Module_Startup.Models;

/// <summary>
/// One of the people offered on the sign-in stage: somebody who signed in on this computer before
/// (`contracts/sql-contracts.md` §2; FR-014, FR-048).
/// </summary>
/// <param name="SignInName">The sign-in name a choice fills in, which is the account's own name.</param>
/// <param name="DisplayName">The person's display name, so the card says who the name belongs to.</param>
/// <remarks>
/// It carries no credential of any kind, and that is the point rather than an omission: choosing somebody fills
/// in a user name and the PIN is still required, so nothing about this record can sign anybody in (FR-014).
/// </remarks>
public sealed record PreviousSignIn(string SignInName, string DisplayName)
{
    /// <summary>
    /// What the offered choice announces to assistive technology: the person it signs in as, and the sign-in name
    /// the choice fills in.
    /// </summary>
    /// <remarks>
    /// The choice draws a two-line stack of text and is not built from a string, so it derives no accessible name
    /// of its own and announced nothing at all before this.
    /// </remarks>
    public string ChoiceAutomationName => string.IsNullOrWhiteSpace(DisplayName)
        ? $"Sign in as {SignInName}"
        : $"Sign in as {DisplayName} ({SignInName})";

    /// <summary>
    /// The one or two letters the offer's avatar stands for, taken from the person's display name and falling back
    /// to the sign-in name when the store holds no display name.
    /// </summary>
    /// <remarks>
    /// A first and last initial when the name has two words, the first two letters when it has one, and the first
    /// letter alone when that is all there is. The avatar is decorative beside text that already names the person,
    /// so this never has to be unique and never replaces the name.
    /// </remarks>
    public string Initials
    {
        get
        {
            var source = (string.IsNullOrWhiteSpace(DisplayName) ? SignInName : DisplayName).Trim();

            var words = source.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            return words.Length switch
            {
                0 => string.Empty,
                1 => words[0].Length >= 2
                    ? words[0][..2].ToUpperInvariant()
                    : words[0].ToUpperInvariant(),
                _ => string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[^1][0])),
            };
        }
    }
}
