using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Startup.Models;

namespace MTM_Waitlist.Tests.Module_Startup.Models;

/// <summary>
/// The letters the sign-in offer's avatar stands for (FR-048): the card names the person in text, and the avatar
/// only has to look like a person at a glance, so it takes initials where it can and letters where it cannot.
/// </summary>
[TestClass]
public sealed class PreviousSignInTests
{
    [TestMethod]
    public void Model_PreviousSignInTests_Initials_UseTheFirstAndLastInitialOfATwoWordName()
        => Assert.AreEqual("JK", new PreviousSignIn("JOHNK", "John Koll").Initials);

    [TestMethod]
    public void Model_PreviousSignInTests_Initials_UseBothLettersOfAOneWordName()
        => Assert.AreEqual("AD", new PreviousSignIn("TEST.ADMIN", "Admin").Initials);

    [TestMethod]
    public void Model_PreviousSignInTests_Initials_FallBackToTheSignInNameWhenNoDisplayNameIsHeld()
        => Assert.AreEqual("JO", new PreviousSignIn("JOHNK", string.Empty).Initials);

    [TestMethod]
    public void Model_PreviousSignInTests_Initials_NeverThrowOnAMissingNameOrASingleLetter()
    {
        Assert.AreEqual(string.Empty, new PreviousSignIn(string.Empty, string.Empty).Initials);
        Assert.AreEqual("J", new PreviousSignIn("J", string.Empty).Initials, "a one-letter name gives a one-letter avatar");
    }

    [TestMethod]
    public void Model_PreviousSignInTests_Initials_UseTheLastWordOfAThreePartName()
        => Assert.AreEqual("JM", new PreviousSignIn("JOHNK", "John Alan MacLeod").Initials);
}
