# Contract: the part-shaped data seam

**Feature**: 017 Generic Work Center — Stated Part, Sequences and Quantity
**Plan**: [plan.md](../plan.md) | **Research**: [research.md](../research.md) | **Data model**: [data-model.md](../data-model.md)

The part step asks three reads and nothing else. This contract fixes their names, their arguments
and their return shapes, so the screen, its live implementation and its test double cannot drift.

The step asks no question about where the part stands: the sequence cards were removed on 2026-12-07
because a floor card already names its operation and a part card states the part alone.

## 1. The seam

`MTM_Waitlist.GenericRequest/Contracts/IGenericRequestPartData.cs`

| Member | Argument | Returns |
| --- | --- | --- |
| `ReadCompletionsAsync` | `string term` | `Task<GenericRequestPartCompletions>` |
| `ReadQuantityAsync` | `string partNumber, string sequence` | `Task<GenericRequestQuantityReading>` |
| `ReadPartQuantityAsync` | `string partNumber` | `Task<GenericRequestQuantityReading>` |

Rules that hold for every member:

- A read never throws for an unreachable source. It reports `Unavailable` with the attempt time
  (FR-017). Only `OperationCanceledException` propagates.
- An `Unavailable` result carries no items, so nothing unverified can be accepted as a part, a
  sequence or a quantity (FR-017).
- An `Empty` result means the read succeeded and found nothing. It is not a failure and offers no
  retry.
- No member reads a mirror, a sample or a cached shape (FR-017, R1).

The wide `IGenericRequestStepData` from spec 015 is untouched by this seam. `GenericRequestLiveStepData`
forwards the part reads to this seam so a caller holding the wide interface reaches the same live
implementation (R7).

## 2. Row shapes

### `GenericRequestPartOption`

| Field | Type | Rule |
| --- | --- | --- |
| `PartNumber` | `string` | the accepted number |
| `Description` | `string` | empty when the source holds none |
| `Source` | `SequenceSource` | the system that supplied the row (FR-001) |

`QuantityOnHand` is the stock the supplying system holds for the row, which shape 9 carries on the same
read that finds the card. It was `0`-removed at one point in favour of a sequence-based read; the cards
carry it again (owner direction, 2026-12-07).

### `SequenceSource`

Still the value a part row, a reading and the draft use to name the system that supplied a fact. A
sequence now comes only from a floor card's operation, so a recorded sequence source is `WipFloor`.

## 3. `SequenceSource`

```text
VisualOwnPart       the part is the work order's own part in Infor Visual
VisualRequirement   the part appears as a requirement at an operation in Infor Visual
WipFloor            the WIP floor holds the part at that operation
```

## 4. `GenericRequestQuantityReading`

Three answers must stay distinguishable, so the reading carries a kind beside the presentation
(R8). It is not a `GenericRequestStepResult<decimal>`, because `Empty` there cannot say whether the
owner holds none or could not be read.

| Field | Type | Rule |
| --- | --- | --- |
| `Kind` | `GenericRequestQuantityKind` | `OnHand` when the presentation is `Populated`; meaningless otherwise |
| `Figure` | `decimal?` | units on hand, `0` where none; null when `Unavailable` |
| `AnsweredBy` | `SequenceSource?` | `WipFloor` or `VisualOwnPart` (the system, not the relation); null when `Unavailable` |
| `Stage` | `GenericRequestPartStage` | the stage the operation state gave at this read, which the review shows and the request records (FR-009, FR-016); `Unknown` for a part-wide reading |
| `NextResource` | `string` | the resource the part goes to after the operation it was read at, which is the line a WIP tag prints; empty for a part-wide reading and for the last operation |
| `Presentation` | `GenericRequestPresentation` | `Populated` for a successful read, `Unavailable` for a failed one (FR-017) |
| `AttemptedAtUtc` | `DateTimeOffset` | when the read was attempted |

Validation:

- `OnHand` carries a `Figure`, an `AnsweredBy` and the derived `Stage`. A figure of `0` is a fact, not an
  absence (FR-013).
- `Unavailable` carries neither, and the caller shows the attempt time with a retry (FR-017).

Factory members: `OnHand(figure, answeredBy, stage, attemptedAtUtc, nextResource = null)`,
`Unavailable(attemptedAtUtc)`.

## 5. `GenericRequestPartStage`

The requester no longer answers this; the quantity read derives it from the stated operation's state,
re-read at the moment of the reading (FR-009, FR-014, R4). A part-wide reading, which is what a part card
and a coil or flatstock produce, carries `Unknown`.

Two types, decided the way the plant's own tagging decides them (IT, 2026-11-04): review the
operations, and the **last operation the work order still has to run** produces the finished good;
every other operation is work in progress. Who owns the quantity is a separate question, settled by
the operation's state.

| Value | Derived from | Quantity owner |
| --- | --- | --- |
| `Wip` | any operation with something later still to run | the state: open reads the floor by part and sequence, closed reads Infor Visual by part number |
| `FinishedGood` | the last operation the work order still has to run | the state, as above |
| `Unknown` | Visual records no state for that sequence | the floor first, Visual by part number only when the floor holds none |

There is no `OutsideService` stage. Outside service is the name of a shop resource, and a WIP tag
names it on its **next resource** line; a part at outside service is work in progress like any
other, and its material is floor stock at an outside-service location.

`Unknown` is new. `Wip` and `FinishedGood` keep their names but are now derived from the operation's
position in the routing rather than from its status alone.

## 6. The draft

`GenericRequestDraft` gains `SequenceSource` (the joined source string, FR-016),
`PartStage` (now written by the reading, not by the requester) and `QuantityReading`. Changing the
part clears `Sequence`, `SequenceSource`, `PartStage` and `QuantityReading` (FR-008).

## 7. Live implementation

`MTM_Waitlist.GenericRequest.Data/Services/GenericRequestPartData.cs` implements the seam.

| Read | Infor Visual | WIP floor |
| --- | --- | --- |
| completions | `GetPartMatches.sql` (`PartNumber`, `Description`) | `GetWipInventoryPartMatches.sql` |
| quantity at an operation | `GetPartWarehouseQuantities.sql` (closed) and `GetPartSequenceState.sql` (state at read time) | `GetWipOperationQuantity.sql` (open) |
| quantity across the part | `GetPartWarehouseQuantities.sql` | `GetWipInventoryLocations.sql` |

The completion read asks both systems and keeps their answers apart. A read that one system could not
answer still returns the other's rows when it found any, and reports `Unavailable` only when neither
system answered.

`ReadQuantityAsync` is asked when the stated card names an operation, and `ReadPartQuantityAsync` when
it does not — which is every part card, every coil and every flatstock.

### `GenericRequestPartCompletions`

The step draws Infor Visual's parts on the left and the WIP floor's parts on the right, so the
completion answer holds the two reads rather than one merged list (owner direction, 2026-12-07).

| Field | Type | Rule |
| --- | --- | --- |
| `Visual` | `GenericRequestStepResult<GenericRequestPartOption>` | `GetPartMatches.sql`'s answer, drawn in the left column |
| `Wip` | `GenericRequestStepResult<GenericRequestPartOption>` | `GetWipInventoryPartMatches.sql`'s answer, drawn in the right column, one card per operation with that operation's stock |
| `IsVisualUnavailable` / `IsWipUnavailable` | `bool` | that system's own read failed |
| `IsUnavailable` | `bool` | both failed; the only case the step itself reports `Unavailable` |
| `Presentation` | `GenericRequestPresentation` | `Populated` whenever either system answered |
| `Count` | `int` | the two answers' rows together |

A number both systems hold is offered in **both** columns: the part master's entry and the floor's
record are two different parts to this plant, and each keeps the classification — or the absence of
one — that its own system gave it. Neither column is deduplicated against the other.

The WIP floor's column is finer than Visual's: it holds **one card per operation** the part is standing
at, because a sequence and an operation are the same thing in this flow. Each floor card carries:

| Field | Rule |
| --- | --- |
| `PartNumber` | the floor's number |
| `Operation` | the operation as the plant writes a sequence (`'20'`, not `'020'`), or empty when the floor's row names no usable operation and the part is offered without one |
| `Description` | the operation's own name as Infor Visual records it **for that part and operation** (shape 10's `Description`), and empty when Visual has no row for the pair |
| `QuantityOnHand` | the floor's stock for that part at that operation, summed over every location |

Every card states its on-hand figure, drawn as "On hand: 5". A Visual card's figure is the part's stock
summed over every location, which shape 9 carries as `WarehouseQuantity` on the same read that finds the
card; a floor card's figure is that part-at-operation total. Zero is a real answer and is drawn.

Taking a floor card that names an operation states the sequence with the part, so the requester does not
choose the same number twice. A card that names no operation withdraws any sequence stated before it.
A Visual card names one part and no operation.

**The step leaves on the click that answers it.** A card click is the requester's decision, so the step
advances when that click completes it — a floor card that carries the operation, and every other part
card, because nothing else is asked once the figure has been read. No Continue button is drawn beside
cards that leave by themselves. It is drawn only when a click cannot be the way on: the product's state
or the non-conforming and wrong-material statements are on screen, or a read failed and its own retry is
still the next step.
