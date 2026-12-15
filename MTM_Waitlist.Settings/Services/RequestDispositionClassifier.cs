using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Module_Settings.Services;

/// <summary>
/// Pure, config-driven classifier that derives an <see cref="RequestDisposition"/> (FG / WIP / NCM) from the
/// Infor Visual job + part + operation state for a work center's active setup job.
///
/// Type/Category refactor (2026-09-07). Infor Visual is a job-shop ERP: a Finished-Product part's
/// disposition is NOT a single user-set field — it is derived. The only Infor-specific knowledge is
/// the set of WORK_ORDER / OPERATION status codes, which are deliberately isolated in
/// <see cref="RequestDispositionStatusCodes"/> (see that class). Change the codes there when they are
/// confirmed against live data; this classifier logic stays stable.
///
/// Derivation priority (see file 14 Phase 6 research, and FR-092 for the unchanged production order):
///   1. Ncm — the stock occupies a non-conforming (NCM) location. It is decided from the <b>location</b> and
///      from nothing else, because NCM is a location state and not a production type (FR-093). It is checked
///      before the production arms so quarantined stock is never reported as Finished Goods or WIP.
///   2. WorkInProcess — an open operation remains after the job's own, so the part is still being made.
///   3. FinishedGoods — nothing follows the job's own operation and the part is one the plant sells (it has
///      customer-order lines). A part nothing buys exists only to feed another work order, so it stays work in
///      process even when the routing ends here. This is what the plant's tag print reads (research 2026-10-23),
///      and it is the only test that can name either type for a job that is still running — in-process stock is
///      never sitting at a shipping location yet, so the stock quantity is a confirmation, never the discriminator.
///   4. Unknown — no rule matched.
/// <para>
/// <b>There is no outside-service arm (IT, 2026-11-04).</b> The plant's tag application reviews the ops: the last
/// operation the work order still has to run prints the FG format and every other operation prints the WIP format,
/// and a WIP tag carries a "Next resource" line whose value is "Outside Service" when the work is subcontracted.
/// Outside service is therefore a resource name, never a fourth type, and a job routed to it classifies as
/// <see cref="RequestDisposition.WorkInProcess"/>. The routing signal itself is not lost: it still decides which
/// product pickup is offered, which is <see cref="DispositionInput.IsOutsideServiceWork"/>'s job and not this
/// classifier's.
/// </para>
/// <para>
/// The routing arms answer only when the read supplied them; a snapshot without them (the floor-stock half, or a
/// cached row written before the routing was read) falls through to the stock/quantity/status arms exactly as
/// before, so nothing regresses where the routing is unavailable.
/// </para>
/// </summary>
public static class RequestDispositionClassifier
{
    /// <summary>
    /// Snapshot of the fields needed to derive disposition. This keeps the classifier a pure function
    /// (no database access) so it is trivially unit-testable and can be fed by any disposition source.
    /// <para>
    /// There is deliberately no place for a part's recorded item type: FR-093 requires NCM to come from the
    /// location the stock occupies, never from the type the plant recorded against the part, so the classifier
    /// has nothing of that kind to read.
    /// </para>
    /// </summary>
    public readonly record struct DispositionInput(
        string? WorkOrderStatus,
        decimal FinishedGoodsQuantity,
        decimal OpenWorkOrderQuantity,
        bool HasOutsideVendorOperation,
        decimal NonConformingQuantity,
        string? NextOperationResourceId = null,
        bool? HasRemainingOperation = null,
        bool? HasCustomerDemand = null)
    {
        /// <summary>Whether a finished-goods (shipping) location holds stock for this part.</summary>
        public bool HasFinishedGoodsOnHand => FinishedGoodsQuantity > 0m;

        /// <summary>Whether open quantity remains on the work order / WIP inventory.</summary>
        public bool HasOpenWorkOrderQuantity => OpenWorkOrderQuantity > 0m;

        /// <summary>
        /// Whether the stock occupies a non-conforming (NCM) location. The quantity is the stock found at such
        /// a location, so a positive figure is the location signal itself rather than a second reading of it.
        /// </summary>
        public bool HasNonConformingStock => NonConformingQuantity > 0m;

        /// <summary>
        /// Whether the read supplied the job's routing — the operation that follows the one it is set up on.
        /// <see langword="false"/> on the floor-stock half and on a cached row written before the routing was
        /// read; the classifier then falls through to the stock/quantity/status arms.
        /// </summary>
        public bool HasRouting => HasRemainingOperation.HasValue;

        /// <summary>
        /// Whether an open operation remains <b>after</b> the job's own, so the part is still being made. The read
        /// decides this from the routing; it is not the caller's judgement.
        /// </summary>
        public bool HasRemainingWork => HasRemainingOperation == true;

        /// <summary>
        /// Whether nothing follows the job's own operation, so what it produces leaves the line. Whether that makes
        /// it a finished good or still work in process is <see cref="HasCustomerDemand"/>'s answer, not this one.
        /// </summary>
        public bool HasNoRemainingWork => HasRemainingOperation == false;

        /// <summary>
        /// Whether the part is one the plant sells — it has customer-order lines in Infor Visual.
        /// <para>
        /// This is what separates a finished good from work in process once nothing remains in the routing. A part
        /// the plant sells is the end product; a part nothing buys exists only to feed another work order, which is
        /// what work in process means. Confirmed live 2026-10-23: the press still running on `A0006376159` with 180
        /// customer-order lines is Finished Goods, while `T527094` with none is drawn by open `WO-073735` and is WIP.
        /// </para>
        /// </summary>
        public bool IsSoldPart => HasCustomerDemand == true;

        /// <summary>
        /// Whether the operation that follows the job's own is the plant's subcontracted one. Its
        /// <c>RESOURCE_ID</c> is the whole signal: Infor Visual routes subcontracted work to the
        /// <c>OUTSIDE_SERVICE</c> shop resource, which is what the plant's tag print reads (research 2026-10-23).
        /// </summary>
        public bool NextOperationIsOutsideService =>
            string.Equals(
                NextOperationResourceId?.Trim(),
                RequestDispositionStatusCodes.OutsideServiceResourceId,
                StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Whether the job has subcontracted work to collect, which is what offers the
        /// <c>pickup-outside-service</c> Item (FR-094). It reads the routing when the read supplied it and the
        /// operation's legacy vendor fields when it did not, and it is deliberately <b>not</b> a disposition: a job
        /// routed to outside service is work in process whose tag names the resource on its next-resource line
        /// (IT, 2026-11-04). The pickup is a workflow signal; the type comes from the routing's position.
        /// </summary>
        public bool IsOutsideServiceWork =>
            NextOperationIsOutsideService || (!HasRouting && HasOutsideVendorOperation);
    }

    /// <summary>Classifies a single part/job snapshot into a disposition.</summary>
    public static RequestDisposition Classify(DispositionInput input)
    {
        // 1. Non-conforming stock: the location it occupies is the whole signal, and such stock is never a
        //    production type — not Finished Goods and not WIP (FR-093).
        if (input.HasNonConformingStock)
        {
            return RequestDisposition.Ncm;
        }

        // 2. An operation remains after the job's own, so the part is still being made. A job whose next operation
        //    is the subcontracted one lands here too: its tag is a WIP tag naming "Outside Service" as the next
        //    resource, not a fourth type (IT, 2026-11-04).
        if (input.HasRemainingWork)
        {
            return RequestDisposition.WorkInProcess;
        }

        // 3. Nothing follows the job's own operation. Whether the product is a finished good or still work in
        //    process is decided by the part itself: a part the plant sells is the end product, and a part nothing
        //    buys exists only to feed another work order. Neither the operation's own completion nor the stock on
        //    hand settles this — a press still running on a sold part has already produced a finished good, and an
        //    in-process part never sits at a shipping location at all.
        if (input.HasNoRemainingWork)
        {
            return input.IsSoldPart ? RequestDisposition.FinishedGoods : RequestDisposition.WorkInProcess;
        }

        // 4. No routing was read: the stock, open quantity and status are all there is to go on.

        // Finished goods: closed work order + stock on hand at a shipping location.
        if (input.HasFinishedGoodsOnHand && !input.HasOpenWorkOrderQuantity && IsClosedStatus(input.WorkOrderStatus))
        {
            return RequestDisposition.FinishedGoods;
        }

        // Work in process: open quantity still on the order / WIP.
        if (input.HasOpenWorkOrderQuantity || IsOpenStatus(input.WorkOrderStatus))
        {
            return RequestDisposition.WorkInProcess;
        }

        return RequestDisposition.Unknown;
    }

    /// <summary>
    /// Classifies only the job's production state, ignoring non-conforming floor stock. NCM is a state of the
    /// stock's location rather than a production type (FR-093), so it must not suppress the product pickup the
    /// job itself still supports. An active job with work remaining stays Work In Process for its product pickup
    /// even when unrelated stock of the same part sits in an NCM location, while the NCM pickup is offered beside
    /// it from that location signal.
    /// </summary>
    public static RequestDisposition ClassifyProductState(DispositionInput input) =>
        Classify(input with { NonConformingQuantity = 0m });

    private static bool IsOpenStatus(string? status) =>
        !string.IsNullOrWhiteSpace(status) && RequestDispositionStatusCodes.OpenStatusCodes.Contains(status);

    private static bool IsClosedStatus(string? status) =>
        !string.IsNullOrWhiteSpace(status) && RequestDispositionStatusCodes.ClosedStatusCodes.Contains(status);
}
