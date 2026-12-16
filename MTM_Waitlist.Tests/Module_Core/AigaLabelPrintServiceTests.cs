using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Services;

namespace MTM_Waitlist.Tests.Module_Core;

/// <summary>
/// The shrink-to-fit arithmetic behind the in-process label's Next Resource ID. The drawing half needs a XAML
/// host, so the size decision is proved here: it is what keeps a long resource id inside its pink highlight.
/// </summary>
[TestClass]
public sealed class AigaLabelPrintServiceTests
{
    private const double BoxWidth = 435.84;
    private const double ValueFontSize = 44.5;

    [TestMethod]
    public void Service_AigaLabelPrintServiceTests_NextFittedFontSize_LeavesTextThatAlreadyFitsAlone()
    {
        Assert.AreEqual(ValueFontSize, AigaLabelPrintService.NextFittedFontSize(180, BoxWidth, ValueFontSize));
        Assert.AreEqual(ValueFontSize, AigaLabelPrintService.NextFittedFontSize(BoxWidth, BoxWidth, ValueFontSize));
    }

    [TestMethod]
    public void Service_AigaLabelPrintServiceTests_NextFittedFontSize_ShrinksTextWiderThanItsBoxToAHalfPointStep()
    {
        // 481 wide at 44.5pt in a 435.84 wide box: 44.5 * 435.84 / 481 = 40.32, rounded down to 40.
        Assert.AreEqual(40.0, AigaLabelPrintService.NextFittedFontSize(481, BoxWidth, ValueFontSize));
    }

    [TestMethod]
    public void Service_AigaLabelPrintServiceTests_NextFittedFontSize_StepsDownEvenForAHairOfOverflow()
    {
        // A 0.3% overflow must step down: a size that rounded back to the current one would spin the measure loop.
        Assert.AreEqual(ValueFontSize - 0.5, AigaLabelPrintService.NextFittedFontSize(BoxWidth * 1.003, BoxWidth, ValueFontSize));
    }

    [TestMethod]
    public void Service_AigaLabelPrintServiceTests_NextFittedFontSize_NeverGoesBelowTheLegibilityFloor()
    {
        Assert.AreEqual(8, AigaLabelPrintService.NextFittedFontSize(8000, BoxWidth, ValueFontSize));
    }

    [TestMethod]
    public void Service_AigaLabelPrintServiceTests_NextFittedFontSize_LeavesDegenerateInputsAlone()
    {
        Assert.AreEqual(ValueFontSize, AigaLabelPrintService.NextFittedFontSize(double.NaN, BoxWidth, ValueFontSize));
        Assert.AreEqual(ValueFontSize, AigaLabelPrintService.NextFittedFontSize(600, double.NaN, ValueFontSize));
        Assert.AreEqual(ValueFontSize, AigaLabelPrintService.NextFittedFontSize(0, BoxWidth, ValueFontSize));
        Assert.AreEqual(ValueFontSize, AigaLabelPrintService.NextFittedFontSize(600, 0, ValueFontSize));
        Assert.AreEqual(8, AigaLabelPrintService.NextFittedFontSize(600, BoxWidth, 8));
    }
}
