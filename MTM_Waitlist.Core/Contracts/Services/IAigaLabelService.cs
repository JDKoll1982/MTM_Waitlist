using MTM_Waitlist.Module_Core.Models;

namespace MTM_Waitlist.Module_Core.Contracts.Services;

/// <summary>
/// Decides which AIGA production label a pickup can print and runs the label prompt and print flow.
/// </summary>
public interface IAigaLabelService
{
    /// <summary>
    /// Resolves the part's connected operation from the request context and Infor Visual, then chooses the
    /// finished or in-process label. Returns an unavailable resolution instead of throwing when no label applies.
    /// </summary>
    Task<AigaLabelResolution> ResolveAsync(AigaLabelContext context, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens the label prompt with the resolved values prefilled, asks for the load quantity, and prints the
    /// chosen label through the Windows print dialog. Returns false when nothing was printed.
    /// </summary>
    Task<bool> ShowPrintPromptAsync(AigaLabelResolution resolution, CancellationToken cancellationToken = default);
}
