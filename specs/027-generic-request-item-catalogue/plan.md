# Implementation Plan: One card per request shape

**Feature**: `027-generic-request-item-catalogue` | **Spec**: [spec.md](./spec.md)

## Summary

The item step stops drawing one card per catalogue row and draws one card per request shape. The
catalogue itself does not shrink: all twenty-four rows keep their ids, their seeded configuration and
their stored codes, so the queue, reports and handler screens are untouched. A new shape list, owned
by the generic flow, says which of the six shapes each category offers and which stored item code each
card produces. The item view model builds its cards from that list instead of from the rows, and the
existing code derivations (the part number's kind, the thing chosen, the direction) fill in the code as
they already do.

## Project Structure

```text
MTM_Waitlist.GenericRequest/
  Models/
    GenericRequestItemShapes.cs          new - the six shapes, per category, and the codes each produces
    GenericRequestItemShape.cs           new - one shape: title key, caption, question, needs flags
    GenericRequestItemOption.cs          changed - one factory per shape card
    GenericRequestItemCardText.cs        changed - the six titles and captions
    GenericRequestPartKind.cs            changed - wrong-material derivation
    GenericRequestDraft.cs               changed - the wrong-material answer
  ViewModels/
    GenericRequestItemViewModel.cs       changed - build cards from shapes, not rows
    GenericRequestPartViewModel.cs       changed - honour the wrong-material question
  Services/
    GenericRequestLiveStepData.cs        changed - only materials reach the Part card
  Strings/en-us/Resources.resw           changed - item step intro, shape titles and captions
MTM_Waitlist.Tests/
  Module_GenericRequest/
    GenericRequestItemViewModelTests.cs          changed - counts, order, titles
    GenericRequestItemShapeTests.cs              new - shapes per category, no repeated titles
    GenericRequestPartViewModelTests.cs          changed - wrong-material derivation
```

**Structure Decision**: the shape list is a model in `MTM_Waitlist.GenericRequest` and never in
`MTM_Waitlist.Settings`, because `RequestItemCatalog` is the stored vocabulary shared with the
work-order picker and must not change.

## Call paths

```calls item step draws its cards
  LoadCoreAsync() @ MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs:171
-   AddInventoriedGoodsCards() @ MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs:219
+   BuildCards() **new** @ MTM_Waitlist.GenericRequest/Models/GenericRequestItemShapes.cs
~   Options.Add() @ MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs:193
```
note: the shape list decides the cards; the configuration gate upstream is untouched.

```calls a card records what the draft should say
  SelectFromItem() @ MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs:156
~   CommitToDraft() @ MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs:234
~   RecordPartSystem() @ MTM_Waitlist.GenericRequest/ViewModels/GenericRequestItemViewModel.cs:281
```
note: a shape card sets its needs flags and leaves the item code to be derived, exactly as the group cards do today.

```calls the part step derives the stored code
  CommitToDraft() @ MTM_Waitlist.GenericRequest/ViewModels/GenericRequestPartViewModel.cs:761
+   ItemCodeFor(isWrongMaterial) @ MTM_Waitlist.GenericRequest/Models/GenericRequestPartKind.cs:93
```
note: the wrong-material answer is the only new input; every other code comes from the part number and the direction.

## Screens

```screen item Choose an item
title: Choose an item
text: Six things a request can be about. (changed) (1)
row:
  field: Part (new) (2)
  field: Die (changed)
  field: Dunnage (changed)
row:
  field: Thing at this work centre (new) (3)
  field: Scrap (changed)
  field: Other (changed)
button: Continue (changed)
```
1: **One line, six answers.** The intro states the count and the question instead of naming a single item.
2: **The part card.** One card for coil, flatstock and component; the number decides which one.
3: **The thing card.** Riser table, hopper, and on Pickup the finished product with its kind.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Spec-First, Verified Delivery | PASS - built from `spec.md` and verified by the tests listed below. |
| II. Live Data Integrity | PASS - no sample data, no toggle; the store reads are unchanged. |
| III. Stored-Procedure-First | PASS - no new statement, no new procedure; the shape list is not persisted. |
| IV. MCP-First, Grounded Decisions | PASS - no new platform API, so the WinUI and .NET behaviour used here is already established in this codebase. |
| V. WinUI 3 Platform Conformance | PASS - resource-key strings with a fallback, existing GridView and card template. |
| VI. Evidence-Based Verification Gates | PASS - see Verification; no task is closed unbuilt or unverified. |
| VII. Readable, End-User-Facing Delivery | PASS - every string the requester reads is a resource entry with approved wording as its fallback. |
