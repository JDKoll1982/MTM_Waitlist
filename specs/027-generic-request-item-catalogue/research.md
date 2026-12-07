# Research: One card per request shape

## Decision: the shape list lives in the generic flow, the catalogue does not change

**Rationale**: `RequestItemCatalog` is the stored vocabulary. Its twenty-four rows are matched one-for-one
by `waitlist_request_item_configs` seeds (`RequestItemConfigSeedAlignmentTests` asserts the two sets are
equal), they are counted by `RequestItemCatalogTests`, and the work-order New Request picker reads the same
display names. Deleting rows to reduce cards would break all three and shrink a vocabulary the queue still
prints. What has to change is only what the item step offers, so a new model in
`MTM_Waitlist.GenericRequest/Models` holds the six shapes per category and the codes each produces.

**Alternatives considered**: trimming `RequestItemCatalog` to six rows. Rejected: it is a stored format
change that would need a seed migration, would break two audit suites, and would relabel the work-order
picker, which this feature does not touch.

## Decision: the finished product belongs on the Thing card, not the Part card

**Rationale**: the proposal's own mapping sends all four product codes to the Thing card and leaves the
Part card to the materials whose number decides the kind. Products still need a number, a sequence and an
on-hand reading, which only the part step collects, so choosing a product on the Thing card continues to
that step with the kind already decided. That keeps the handler's line and the stored code exactly as they
are today and removes the second, contradictory path where a product could also be reached from Part.

**Alternatives considered**: keeping the product kinds on the Part card and leaving the Thing card with
only a riser table and a hopper. Rejected: it contradicts the mapping the request was written from.

## Decision: Deliver keeps five cards, with no Scrap and no product entry on Thing

**Rationale**: `GenericRequestPartKind.ItemCodeFor` returns a product code only for Pickup, and Deliver has
no scrape item at all. Offering a shape whose outcome the direction cannot store would mean inventing a
code, which FR-010 forbids.

**Alternatives considered**: offering Scrap on Deliver and deriving a new code. Rejected: a new stored
value with no seeded configuration row makes the whole item step report unavailable.

## Decision: one Part card, and the number itself finds its system

**Rationale**: `IGenericRequestPartData.ReadCompletionsAsync` already documents that a term the asked system
does not hold is asked of the other one before the answer is that nothing matched, and the part view model
already passes `Draft.PartSystem ?? GenericRequestPartSystem.Visual`. So a single Part card needs no system
choice: it passes the recorded system and the existing fallback finds the number.

**Alternatives considered**: a Visual/WIP toggle on the part page. Rejected: it is the choice the card
collapse set out to remove, and the seam already does the work without asking.

## Decision: the wrong-material correction is an answer on the Part card

**Rationale**: `deliver-wrong-coil` and `deliver-wrong-flatstock` already exist as stored codes with pinned
first lines. Making them a question on the Part card means adding one field to the draft, not a new code,
and the part step's existing kind derivation picks the right one of the two.

**Alternatives considered**: leaving both as their own cards. Rejected: they are two of the twenty cards
this feature exists to remove, and the request names them as a question on Part.

## Decision: quantity stays where it is asked today

**Rationale**: `GenericRequestFlowRules.BuildOrder` skips the details step for dunnage, scrap and die, and
`GenericRequestDraft` stores no quantity for them. Those shapes do not record a quantity today, so the
reduction to six cards does not add one; the Thing and Other cards keep reaching the details step for it.

**Alternatives considered**: adding a quantity to every card. Rejected: it changes the stored request and
the handler's line for three shapes the request did not ask about.

## Decision: shape cards are synthesized after the configuration gate

**Rationale**: `ReadItemsAsync` reports the whole step as unavailable if any offered definition has no
configuration row. Shape cards are built in the view model from the rows that already passed that gate, so
no card can trigger the unavailable state, and no new seed row is needed.

**Alternatives considered**: moving the filter and the gate into the data seam. Rejected: it puts a
presentation decision in the data layer and loosens a check the step depends on.

## Decision: a resumed draft is matched by shape, not only by code

**Rationale**: selection currently matches `Draft.ItemCode` and falls back to the inventoried-goods group
match. A draft saved before this change can hold any of the twenty-four codes, including the four product
codes and the two wrong-material codes, so the resume path needs a shape predicate to find the card that
now owns that code.

**Alternatives considered**: matching only on the code and letting an old draft open with no card selected.
Rejected: FR-015 and the edge case both require an old request to open showing what it recorded.
