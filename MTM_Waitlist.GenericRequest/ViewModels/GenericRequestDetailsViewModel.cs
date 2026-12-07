using CommunityToolkit.Mvvm.ComponentModel;

using Microsoft.UI.Xaml;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;

namespace MTM_Waitlist.GenericRequest.ViewModels;

/// <summary>
/// The details step: how many.
/// </summary>
/// <remarks>
/// <para>
/// A needed-by time was asked for here and is deliberately gone. Every request is due at the end of the allotment its
/// request type configures, exactly as the work-order flow does it: the store resolves that deadline from the item
/// and the request's own creation time when the flow leaves it unset (UrgencyDeadlineService). A hand-picked date
/// only overrode that figure, so the same item waited a different length of time depending on who raised it.
/// </para>
/// <para>
/// The description box is gone too: the step asked a handler a question nothing on the request needed answered, and
/// every request left it empty in practice. Nothing here writes a description any more, so the draft carries the one
/// it already had — none.
/// </para>
/// </remarks>
public sealed partial class GenericRequestDetailsViewModel : GenericRequestStepViewModel
{
    private readonly IGenericRequestStepData _data;

    public GenericRequestDetailsViewModel(IGenericRequestStepData data, IGenericRequestNavigator navigator)
        : base(navigator)
    {
        ArgumentNullException.ThrowIfNull(data);

        _data = data;
    }

    public override GenericRequestStep Step => GenericRequestStep.Details;

    public override string TitleKey => "GenericRequest_Details_Title.Text";

    public override string IntroKey => "GenericRequest_Details_Intro.Text";

    public override string EmptyKey => "GenericRequest_Details_Empty.Text";

    [ObservableProperty]
    public partial double Quantity { get; set; } = 1;

    /// <summary>
    /// Why the requester is bringing the material that should have been there. Asked only by the two wrong-material
    /// deliveries, which declare it as required.
    /// </summary>
    [ObservableProperty]
    public partial string Reason { get; set; } = string.Empty;

    /// <summary>
    /// How many skids the requester needs. Asked only by the four returning pickups, whose cards draw it as one of
    /// their two cells.
    /// </summary>
    [ObservableProperty]
    public partial string SkidCount { get; set; } = string.Empty;

    private static readonly string[] s_wrongMaterialItems = ["deliver-wrong-coil", "deliver-wrong-flatstock"];

    private static readonly string[] s_returningPickupItems =
        ["pickup-fg", "pickup-ncm", "pickup-wip", "pickup-outside-service"];

    /// <summary>Whether this request is one of the two wrong-material deliveries, which must give a reason.</summary>
    public bool AsksReason => Matches(s_wrongMaterialItems);

    /// <summary>Whether this request is one of the four returning pickups, whose card draws the skid count.</summary>
    public bool AsksSkidCount => Matches(s_returningPickupItems);

    public Visibility ReasonVisibility => AsksReason ? Visibility.Visible : Visibility.Collapsed;

    public Visibility SkidCountVisibility => AsksSkidCount ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// The reason is the one question here that the queue's own declaration marks required, so the step is not
    /// answered until it is given. The skid count is optional: the card draws the cell when it is answered and
    /// leaves it out when it is not, which is the same rule the board applies to every unreadable cell.
    /// </summary>
    protected override bool CanAnswer => !AsksReason || Reason.Trim().Length > 0;

    protected override async Task LoadCoreAsync()
    {
        var availability = await _data.ReadStepAvailabilityAsync(Step);

        Quantity = Draft.Quantity;
        Reason = Draft.Reason;
        SkidCount = Draft.SkidCount;

        Apply(availability);

        NotifyAnswerChanged();
    }

    protected override void CommitToDraft()
    {
        Draft.Quantity = Quantity;
        Draft.Reason = AsksReason ? Reason.Trim() : string.Empty;
        Draft.SkidCount = AsksSkidCount ? SkidCount.Trim() : string.Empty;
    }

    partial void OnReasonChanged(string value) => NotifyAnswerChanged();

    private bool Matches(IReadOnlyList<string> itemCodes) =>
        itemCodes.Any(code => string.Equals(code, Draft.ItemCode?.Trim(), StringComparison.OrdinalIgnoreCase));
}
