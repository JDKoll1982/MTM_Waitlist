# Tasks: One card per request shape

**Input**: [spec.md](./spec.md), [plan.md](./plan.md), [research.md](./research.md), [data-model.md](./data-model.md)
**Size**: normal

## Phase 1: Setup

None. The projects, the resource files and the test project all exist.

## Phase 2: Foundational

Blocks every story. Nothing here makes a card draw; it defines the shapes those cards come from.

**Wave 1 — independent (different files):**

- [x] **T001** [P] Add the shape type and the per-category shape list, including the stored codes each shape produces · `MTM_Waitlist.GenericRequest/Models/GenericRequestItemShape.cs`, `MTM_Waitlist.GenericRequest/Models/GenericRequestItemShapes.cs`
- [x] **T002** [P] Create the shape title and caption keys in the item card text resolver, with the approved wording as the fallback · `MTM_Waitlist.GenericRequest/Models/GenericRequestItemCardText.cs`
- [x] **T003** [P] Add the resource entries for the six titles, their captions, and the item step intro · `MTM_Waitlist.GenericRequest/Strings/en-us/Resources.resw`

**⟶ Wait for Wave 1 to finish, then:**

- [x] **T004** Add one card factory per shape, so a card carries its needs flags, caption and detail and names no item of its own · `MTM_Waitlist.GenericRequest/Models/GenericRequestItemOption.cs`
- [x] **T005** Give the three new card codes their glyphs so a dunnage card and a scrap card do not draw the goods glyph · `MTM_Waitlist.GenericRequest/Models/GenericRequestItemGlyphs.cs`

**Checkpoint**: the six shapes exist and can be turned into cards; nothing draws yet.

## Phase 3: User Story 1 - The requester picks a shape, not a synonym (P1)

Files: `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs`

### Tests

- [x] **T006** [P] [US1] Test that the Pickup item step offers six cards titled Part, Die, Dunnage, Scrap, Thing at this work centre and Other · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestItemShapeTests.cs`
- [x] **T007** [P] [US1] Test that Deliver offers five cards and Other offers one, and that no category's step shows two cards with the same title · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestItemShapeTests.cs`
- [x] **T008** [US1] Update the item-step tests that pin the old card count and card order · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestItemViewModelTests.cs`

### Implementation

**Wave 2 — independent (different files):**

- [x] **T009** [P] [US1] Build the step's cards from the shape list instead of the catalogue rows, and retire the two inventoried-goods cards · `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs`

**⟶ Wait for Wave 2 to finish, then:**

- [x] **T011** [US1] Match a resumed draft to its card by shape as well as by item code, so a draft holding any of the twenty-four codes finds the card that now owns it · `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs`

**Checkpoint**: the item step draws six, five or one card, and a draft reopens on the right one.

## Phase 4: User Story 2 - The part card reaches every material (P1)

Files: `MTM_Waitlist.GenericRequest/Models/GenericRequestPartKind.cs`, `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestPartViewModel.cs`, `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs`

### Tests

- [x] **T012** [P] [US2] Test that the Part card accepts a coil number and a component number and records the matching material code · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestPartViewModelTests.cs`
- [x] **T013** [P] [US2] Test that a product number stated on the Part card still records the product item, so the two routes to a product agree rather than conflict · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestPartViewModelTests.cs`
- [x] **T014** [P] [US2] Test that on Deliver the Part card's wrong-material answer records the wrong-coil or wrong-flatstock code · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestPartViewModelTests.cs`

### Implementation

**Wave 3 — independent (different files):**

- [x] **T015** [P] [US2] Restrict the part kind gate so a card that names no item accepts materials only, and add the wrong-material derivation to the existing code mapper · `MTM_Waitlist.GenericRequest/Models/GenericRequestPartKind.cs`
- [x] **T016** [P] [US2] Give the Part card no system choice: it passes the recorded system and relies on the existing cross-system fallback · `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs`
- [x] **T017** [P] [US2] Add the wrong-material answer to the draft and clear it when the category changes · `MTM_Waitlist.GenericRequest/Models/GenericRequestDraft.cs`, `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestCategoryViewModel.cs`

**⟶ Wait for Wave 3 to finish, then:**

- [x] **T018** [US2] Ask the wrong-material question on the part page and pass the answer through to the code derivation · `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestPartViewModel.cs`

**Checkpoint**: one Part card reaches every material, and Deliver's wrong-material correction is a question on it.

## Phase 5: User Story 3 - The stored request still says what it always said (P2)

Files: tests only. The stored codes, the catalogue rows and the seeds are not touched by this story.

### Tests

- [x] **T019** [P] [US3] Test that every requestable catalogue code is still produced by some shape on its category, and that the Assist items are produced by none · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestItemShapeTests.cs`
- [x] **T020** [P] [US3] Test that a request raised before the change, holding a product or wrong-material code, still opens with its card selected and reviews unchanged · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestItemViewModelTests.cs`
- [x] **T021** [P] [US3] Confirm the catalogue count, the per-category counts and the seed alignment tests still pass without an edit · `MTM_Waitlist.Tests/Module_Settings/RequestItemCatalogTests.cs`, `MTM_Waitlist.Tests/Module_Settings/Services/RequestItemConfigSeedAlignmentTests.cs`

**Checkpoint**: the store's vocabulary is provably unchanged.

## Phase 6: User Story 4 - A card asks only what its shape needs (P2)

Files: `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestDieViewModel.cs`, `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestDunnageViewModel.cs`

### Tests

- [x] **T022** [P] [US4] Test that the Die card starts with one die chosen and takes more when asked · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestDieViewModelTests.cs`
- [x] **T023** [P] [US4] Test that the Thing card on Pickup asks which kind for a finished product and only how many for a riser table or a hopper · `MTM_Waitlist.Tests/Module_GenericRequest/GenericRequestItemShapeTests.cs`

### Implementation

**Wave 4 — independent (different files):**

- [x] **T024** [P] [US4] Make the die step start with one die selected and keep several selectable · `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestDieViewModel.cs`
- [x] **T025** [P] [US4] Keep the dunnage step searchable and filtering rather than one long list · `MTM_Waitlist.GenericRequest/ViewModels/GenericRequestDunnageViewModel.cs`

**Checkpoint**: each card asks exactly its shape's question.

## Phase 7: Polish

- [x] **T026** Build the solution and run the generic-request and settings test suites, and confirm the item step shows every card without scrolling at the smallest supported window · `MTM_Waitlist.sln`

## Dependencies & Execution Order

Setup is empty. Foundational (wave 1 then wave 2) blocks every story. Each story's tests are written
first and fail until that story's implementation lands. Within a story the waves are ordered, and a
`[P]` task may be built in any order beside its wave.

- Foundational: wave 1 (T001-T003) then wave 2 (T004-T005).
- US1: tests (T006-T008), then wave 2 (T009), then T011. The item step's intro wording moved into T003, which
  already owns that resource file, so the wave after the tests is T009 alone.
- US2: tests (T012-T014), then wave 3 (T015-T017), then T018.
- US3: tests only (T019-T021), after US1 and US2 land.
- US4: tests (T022-T023), then wave 4 (T024-T025).
- Polish (T026) last.
