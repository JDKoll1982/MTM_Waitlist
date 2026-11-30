namespace MTM_Waitlist.Module_Waitlist.ViewModels;

/// <summary>
/// One listed answer, shaped for the shared part-picture card: the card needs a title, a picture to draw, a chosen
/// flag and two automation ids, and an answer the configuration declares has no picture of its own.
/// </summary>
public sealed class AnswerOptionCard
{
    public AnswerOptionCard(string answer, bool isSelected)
    {
        Answer = answer ?? string.Empty;
        IsSelected = isSelected;
        AutomationId = $"NewRequestDetailsPage_AnswerCard_{Answer}";
        ImageAutomationId = $"NewRequestDetailsPage_AnswerCardImage_{Answer}";
    }

    /// <summary>The answer this card stands for, which is what choosing it selects.</summary>
    public string Answer { get; }

    /// <summary>The card's label: the answer's own words.</summary>
    public string Title => Answer;

    /// <summary>The picture the card draws: the one shared no-image picture, never a blank space.</summary>
    public string ImagePath => MTM_Waitlist.Module_Shared.Helpers.ImagePicturePolicy.NoImagePath;

    /// <summary>Whether this is the answer currently chosen, which draws the card's selection outline.</summary>
    public bool IsSelected { get; }

    /// <summary>The card's automation id.</summary>
    public string AutomationId { get; }

    /// <summary>The card's picture box automation id.</summary>
    public string ImageAutomationId { get; }
}
