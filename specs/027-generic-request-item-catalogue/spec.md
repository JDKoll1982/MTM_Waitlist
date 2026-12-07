# Feature Specification: One card per request shape

**Feature Branch**: `027-generic-request-item-catalogue`
**Created**: 2026-12-06
**Status**: Draft

## User Scenarios & Testing

### User Story 1 - The requester picks a shape, not a synonym (Priority: P1)

A person raising a generic request reaches the item step and sees six cards. Each card asks a
different question: a part, a die, dunnage, a scrap type, a thing at this work centre, or a
description in their own words. Today the same step shows eleven cards for a pickup, three of them
titled "Finished Product", two titled "Inventoried Goods", and the requester has to know which
internal stored code their request will become before they can begin. There is nothing to know:
the card they pick is the shape of the request, and the code is the system's business.

**Why this priority**: Every other improvement to this flow is limited by this step. While a single
outcome is reachable by four differently-named cards, the requester is asked to make a distinction
no handler acts on, and no amount of better drawing fixes that.

**Independent Test**: Open the item step for Pickup and count the cards. Six are offered, no two
carry the same title, and each one names a different question. Repeat for Deliver and for Other.

**Acceptance Scenarios**:

1. **Given** the item step for Pickup, **When** it draws, **Then** it offers exactly six cards:
   `Part`, `Die`, `Dunnage`, `Scrap`, `Thing at this work centre`, `Other`.
2. **Given** the item step for Deliver, **When** it draws, **Then** it offers exactly five cards:
   `Part`, `Die`, `Dunnage`, `Thing at this work centre`, `Other`.
3. **Given** the item step for Other, **When** it draws, **Then** it offers exactly one card: `Other`.
4. **Given** any category's item step, **When** all cards are listed, **Then** no two cards share a
   title.
5. **Given** the item step at the smallest supported window, **When** it draws, **Then** every card
   is visible without scrolling past the action bar.

---

### User Story 2 - The part card reaches every material (Priority: P1)

A person who needs a coil, a flatstock or a component picks one card called `Part`. They state the
number, its sequence and how many, and the request is about that part. They are not asked to know
that one number is looked up in Visual and another in the WIP app, and they are not shown two cards
with one name and no item behind them.

**Why this priority**: Two cards sharing the title "Inventoried Goods" and naming no item is the
single clearest defect in the step: the requester cannot tell them apart, so the choice is not a
choice.

**Independent Test**: From the item step, pick `Part`, state a part held in Visual, and complete
the request. Repeat with a part held in the WIP app. Both requests carry the part number and arrive
at the review step with the right kind recorded.

**Acceptance Scenarios**:

1. **Given** the `Part` card, **When** the requester states a coil or flatstock number, **Then** the
   part is found and the request records a part-kind outcome consistent with that number.
2. **Given** the `Part` card, **When** the requester states a component number, **Then** the part is
   found and the request records a component outcome.
3. **Given** a Deliver request, **When** the requester chooses `Part` and marks it as the wrong
   material, **Then** they are asked why it is wrong on the card's own question, and the request
   records the wrong-material outcome.
4. **Given** the `Part` card, **When** the requester states a number neither plant system holds,
   **Then** they are told it was not found and stay on the step with the number they typed.

---

### User Story 3 - The stored request still says what it always said (Priority: P2)

A handler opens the queue and sees a row identical in meaning to the rows raised before this
change. A report that counts requests by item code still finds its counts. A request raised last
week still reviews, prints and completes without being re-entered.

**Why this priority**: The catalogue is upstream of the queue, the handler's screen and the audit.
Collapsing cards must not collapse the stored vocabulary a handler's screen reads.

**Independent Test**: Raise one request for each shape, then open the handler's queue and the
review step. Every row carries a category, an item code, an answer and a quantity, and each existing
item code is still produced by some card.

**Acceptance Scenarios**:

1. **Given** a request raised through any card, **When** it reaches the queue, **Then** it carries a
   category, an item code, an answer and a quantity.
2. **Given** any item code that existed before this change, **When** the corresponding request is
   raised through its card, **Then** that same code is what the request records.
3. **Given** a request raised before this change, **When** it is opened, reviewed or completed,
   **Then** it displays and behaves exactly as it did before.

---

### User Story 4 - A card asks only what its shape needs (Priority: P2)

The `Die` card asks for dies, defaulting to one and allowing several when the requester says so. The
`Thing at this work centre` card offers a riser table, a hopper or a finished product, asks which
kind when it is a finished product, and asks how many. The `Scrap` card asks for a scrap type. No
card asks a question the request does not need, and none hides a list the size of every other
screen put together.

**Why this priority**: The shape is what the handler acts on. A card that asks more than its shape
needs reintroduces the choice this feature removes.

**Independent Test**: Open each card in turn and confirm the question asked matches the shape, and
that a request completed from it needs no further input on the review step.

**Acceptance Scenarios**:

1. **Given** the `Die` card, **When** it draws, **Then** it offers one die by default and a way to
   choose several.
2. **Given** the `Thing at this work centre` card on Pickup, **When** the requester chooses a
   finished product, **Then** they choose which kind and how many.
3. **Given** the `Thing at this work centre` card, **When** the requester chooses a riser table or a
   hopper, **Then** they are asked only how many.
4. **Given** the `Dunnage` card, **When** it asks for a type and then a part, **Then** the list can
   be searched or filtered rather than scrolled through whole.
5. **Given** the `Other` card, **When** the requester writes a description, **Then** the description
   and a quantity are recorded and nothing else is asked.

---

### Edge Cases

- A category whose catalogue holds no offerable shape answers with the existing "nothing offered"
  state rather than an empty grid.
- A part number whose kind changes between the two plant systems is resolved to one kind, and the
  review step states which, so the requester can correct it before submitting.
- A dunnage choice of one type and one part out of a very large list is reachable by search; a
  request resumed from a saved draft reselects the same type and part.
- `Other` accepts a description of any length the current step accepts, and a blank description is
  refused exactly as it is today.
- A request saved before this change that named an item whose card no longer exists still opens,
  showing what it recorded, and can be reviewed and submitted unchanged.
- Two requests for two dies and one request for two dies remain the same work to the handler.

## Requirements

### Functional Requirements

- **FR-001**: The item step MUST offer one card per request shape, not one card per catalogue row.
- **FR-002**: Exactly six shapes MUST exist: `Part`, `Die`, `Dunnage`, `Scrap`,
  `Thing at this work centre`, `Other`.
- **FR-003**: A category MUST offer only the shapes its own requests can produce: Pickup offers all
  six, Deliver offers five (no scrap), Other offers one.
- **FR-004**: The `Part` card MUST reach every material both plant systems hold, and no two cards on
  the step MAY share a title.
- **FR-005**: The wrong-material correction MUST be a question on the `Part` card, not a card of its
  own.
- **FR-006**: The `Die` card MUST offer one die by default and MUST allow several.
- **FR-007**: The `Thing at this work centre` card MUST offer every fixed thing the category can
  request: a riser table and a hopper, and on Pickup a finished product, asking which kind when the
  thing is a finished product, and how many.
- **FR-008**: Every card whose request needs a quantity MUST ask for it, and no card MAY ask a
  question its shape does not need. Dunnage, Die and Scrap keep today's behaviour and store no
  quantity.
- **FR-009**: Each stored request MUST still carry a category, an item code, an answer and a
  quantity, with the item code derived from the shape, the card, the part's kind and the direction,
  and never chosen from a list of synonyms.
- **FR-010**: Every item code that existed before this change MUST remain resolvable and producible,
  so queue rows, reports and handler screens written earlier keep working.
- **FR-011**: The three Assist catalogue items MUST remain in the catalogue and MUST remain
  unofferable by a generic request.
- **FR-012**: The review step MUST still list every answer and MUST keep the quantity editable.
- **FR-013**: Pickup and Deliver MUST remain distinct requests, not two names for one.
- **FR-014**: The `Other` card MUST record the description as the request's answer and MUST ask for
  a quantity.
- **FR-015**: A request resumed from a draft MUST select the card and answer that the draft recorded.
- **FR-016**: The item step MUST show every card without scrolling past the action bar at the
  smallest supported window size.

### Key Entities

- **Request shape**: One of the six questions a request can ask. Determines which card is offered,
  which question follows it, and which item code the request records.
- **Card**: The requester's choice on the item step. Carries a title, a question, and the shape and
  direction that decide the stored item code.
- **Request item code**: The stored vocabulary value a request carries. *(existing)* Unchanged in
  meaning and in the set of values available.
- **Request draft**: What the requester has answered so far. *(existing)* Gains no new stored field
  beyond what a card needs to be re-selected.

## Success Criteria

### Measurable Outcomes

- **SC-001**: The Pickup item step offers six cards where it offered eleven; Deliver offers five
  where it offered eight; Other offers one.
- **SC-002**: The number of distinct paths to "a quantity of a finished product" falls from four to
  one.
- **SC-003**: No two cards on any category's item step share a title.
- **SC-004**: Every item code that existed before the change is still produced by exactly one card.
- **SC-005**: A request raised before the change reviews, displays and completes with no
  re-entry.
- **SC-006**: Raising a pickup of a part takes five taps or fewer.
- **SC-007**: No card on the item step requires scrolling to reach at the smallest supported window
  size.

## Non-goals

- Removing the four finished-product codes from the catalogue, or deciding whether a handler acts
  differently on finished goods, work in process, outside-service stock and non-conforming stock.
- Adding a finished-product or a scrap outcome to Deliver, which has neither today.
- Turning the riser table and the hopper into ordinary part numbers.
- Changing the handler's queue screen, the printed request, or the audit.
- Changing the category step, the work-centre step, or any step after the item step beyond what the
  reduced card set requires.
- Rewriting requests already in the queue.

## Change-level rules

- No new dependency, and no new stored procedure unless a requirement cannot be met without one.
- The draft may gain a field so a card can be chosen again, but the queue payload keeps its shape and
  no stored code is added or removed.
- Every catalogue row that stops being offered keeps its stored code available for old rows.

## Verification plan

1. Open the item step for each of Pickup, Deliver and Other and count the cards. Confirm six, five
   and one, with no repeated titles.
2. Raise one request through each card and confirm each records the item code the old catalogue would
   have recorded for that same request.
3. Open a request raised before the change and confirm it still reviews and completes.
4. Shrink the window to the smallest supported size and confirm every card is reachable.

## Assumptions

- The plant does not yet know whether a handler acts differently on the four finished-product codes,
  so this change keeps all four codes and asks the kind on the `Thing at this work centre` card
  rather than deleting three of them. That keeps the queue contract intact and leaves the deletion
  as a later decision.
- A riser table and a hopper stay as their own entries on the `Thing at this work centre` card
  rather than becoming part numbers, because that change would need a part number for each.
- The wrong-material correction is asked on the `Part` card only for Deliver, where those requests
  live today.
- The `Part` card still reaches both plant systems; how the number is matched to the system holding
  it is a design decision for the plan, not a change to what the requester is asked.
- No report or audit is known to key on a code that would disappear, so the derived codes reuse the
  existing ones.
- The finished product belongs on the `Thing at this work centre` card, not on `Part`, because the
  proposal's own mapping sends all four product codes there and leaves `Part` to the materials whose
  number decides the kind. The product's number, sequence and on-hand reading are still collected on
  the existing part step, so the handler's line and the stored code do not change.
- The catalogue keeps all twenty-four rows. What changes is what the item step offers, not what the
  store can hold, so every stored code and every seeded configuration row stays as it is.
- Deliver has no finished-product and no scrap outcome today, so its `Thing at this work centre` card
  offers a riser table and a hopper and its item step offers no `Scrap` card.
- Requests already in the queue are left exactly as they are; the mapping reads both ways.

## Verbatim Constraints

- Card titles, exactly: `Part`, `Die`, `Dunnage`, `Scrap`, `Thing at this work centre`, `Other`.
- Item step prompt, exactly: `Six things a request can be about.`
- The three Assist item ids stay as they are and stay unoffered: `assist-coil-turn`,
  `assist-table-place`, `assist-table-remove`.
- The existing item ids stay resolvable: `pickup-coil`, `pickup-die`, `pickup-component`,
  `pickup-fg`, `pickup-ncm`, `pickup-wip`, `pickup-outside-service`, `pickup-riser-table`,
  `pickup-dunnage`, `pickup-scrap`, `pickup-hopper`, `deliver-coil`, `deliver-riser-table`,
  `deliver-hopper`, `deliver-flatstock`, `deliver-component`, `deliver-die`, `deliver-dunnage`,
  `deliver-wrong-coil`, `deliver-wrong-flatstock`, `other`.
