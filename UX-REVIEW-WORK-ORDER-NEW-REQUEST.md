# Work Order — New Request: plain-language review and suggestions

**What this is.** A review of the work order "New Request" wizard as it exists in the code today, written in
everyday words, with suggestions for making it simpler for the person standing at the press.

**Who it is for.** Whoever decides what to change next. No programming knowledge is needed to read Part 1
to Part 5. The last section is a map for whoever does the work.

**What this is not.** None of these suggestions are built. Nothing here is an approved design. Any item you
choose still needs the usual before/after design sign-off before anyone writes code.

---

## 1. How the request is raised today

The operator presses the green **+** on the Waitlist. From there:

1. **Select Work Center.** Picture cards for this computer's work centres, a search box, and an expandable
   list of the rest. Two warnings can appear: "No active setup job" and "Employee verification required".
2. **Choose Category.** Cards with a coil banner above them ("Current coil …").
3. **Choose Item.** Square picture cards, name only.
4. **Between one and two extra questions**, chosen by how the *item* is set up — not by anything the
   operator picks:
   - *Hopper Size* (Small / Medium / Large)
   - *Turn the Coil* (weight)
   - *Skids to Pick Up* (a number)
   - *Find the Part* (type a number, press Search, pick a match)
   - *Choose Die* (tick one or more, plus a die-shop question)
   - *Choose Dunnage* (with a "Use substitute…" escape)
   - *Choose Component*
   - *Additional details* (a short text box, or a list of answers)
5. **Confirm request.** One summary card, plus a coil block when the job carries a coil. **Submit**.
6. **Result.** "Request completed" / "Matching request already active" / "Request not submitted".

There are thirteen screens in total. Any one request uses five to eight of them.

| | Screens | Clicks |
| --- | --- | --- |
| Shortest possible request (item asks nothing) | 5 | 6 |
| Longest seen (die + wrong part) | 8 | 11 |
| Same request where a die list needs "Select all" | 8 | 12 |

---

## 2. What already works — keep these

- **Back never loses an answer.** Every question remembers what was typed or ticked when the operator
  returns to it.
- **The confirm screen says how many requests it will raise** when more than one die is chosen
  ("This will raise 4 requests — one for each die…").
- **The die screen can be answered in one action** — "Select all" then Continue.
- **Short items skip questions.** An item that asks nothing goes straight from Item to Confirm.

---

## 3. What makes it harder than it needs to be

### 3.1 The progress steps disappear on more than half the screens

The window's step strip shows six fixed labels — Work Center, Category, Item, Details, Confirm, Complete —
and it is only drawn on those six screens. On **Die, Choose Dunnage, Choose Component, Hopper Size,
Turn the Coil, Skids to Pick Up and Find the Part** the strip vanishes and the window title falls back to
just "New Request".

So the moment the operator reaches the questions that actually need concentration, the app stops telling
them where they are or how many questions are left.

### 3.2 Every screen asks its question a different way

| Screen | How you move on |
| --- | --- |
| Work Center, Category, Item, Dunnage, Component | Click a card — you are taken forward immediately |
| Die | Tick cards, then press **Continue** |
| Hopper, Turn the Coil, Skids, Find the Part | Answer, then press **Continue** |
| Additional details | **Press Enter.** There is no Continue button at all |

This is the single biggest source of "I'm stuck" and "wait, it moved". A card that jumps you forward on one
screen only marks itself on the next.

The **Additional details** screen is the worst case: it has Back and nothing else. If an operator types but
never presses Enter, the only visible button takes them backwards.

### 3.3 The step words don't match the questions

Six slots, labelled "Details" and "Confirm", for a flow that can ask four, five, six or seven questions in
any order. When a request asks "Which die?", the strip says **Details**. A strip that is sometimes wrong is
worse than no strip, because people learn to trust it.

### 3.4 There is no way out except Back

Only the **first** screen has a Cancel button. Everywhere after that there is Back. To abandon at the
confirm screen the operator presses Back five or six times. Nothing is stored until Submit, so leaving
through the app's menu takes the answers with the screen and says nothing about it.

### 3.5 The item cards hide the one thing that tells them apart

The Item screen shows a 150×150 card with a name that scrolls sideways to be read. Each item already has a
ready-made one-line explanation ("No further detail is needed for this item." / "This item asks for …") but
it is never drawn. On the neighbouring Category screen the cards *do* get a second line.

### 3.6 "Find the Part" only searches when told to

The operator types a number and presses **Search**. Nothing happens while typing. The other request flow
searches as you type, so the two behave differently for the same job.

### 3.7 A half-finished multi-die submission reports the wrong thing, and Retry raises the wrong number

With several dies chosen, Submit raises them one at a time. If the third fails, the first two stand, the
flow stops — and the result screen says **"Request not submitted"**, which is not true; two were raised.

**Retry** on that screen re-sends a *single* draft, so it can raise one more request and leave the
operator with a duplicate of the first die and no sign of the ones that failed. The operator also cannot
tell which dies landed.

### 3.8 A missing setup row is discovered three screens too late

If an item's stored setup is missing a question, the operator only finds out *after* choosing it — on the
question screen itself, which reads "…not configured yet. A supervisor needs to check it." They then have
to go Back, pick a different item, and start again. The check belongs where the item is chosen.

### 3.9 Some failures are silent

The Work Center list and the Category list both clear themselves to an empty screen when their read fails,
with no message. Other screens in the same flow do explain themselves in plain words. An empty page reads
as "there is nothing here", not "the connection failed".

### 3.10 A generic work centre silently swaps the app under the operator

Picking a work centre marked *generic* leaves this wizard and opens a different request flow — different
title, no step strip, different card behaviour, and the final button says "Raise the request" instead of
"Submit". Nothing on the card or the screen warns that this is about to happen.

### 3.11 Minor: the skid count answers itself

"# of Skids" arrives pre-filled with **1**, and an empty box is also read as 1. On a screen whose entire
question is that number, a default makes an accidental answer look deliberate.

---

## 4. Suggestions

Ordered by how much they give the operator for the effort. "Effort" is a rough guide only.

### Quick wins (days, not weeks)

| # | Change | What the operator gets | Effort |
| --- | --- | --- | --- |
| A | **Put a Continue button on every screen, and make a card click only *select*.** Keep Enter-to-continue as a bonus, never as the only way. | One rule everywhere: pick, then Continue. No hunting, no accidental jumps. | Small — one pattern, thirteen screens |
| B | **Let the step strip be built from the questions this request will actually ask**, using their own words (Work Center → Category → Item → *which die* → Confirm → Done). Show it on every screen of the flow. | The operator can see how many questions are left and what is coming. | Small–medium |
| C | **Add "Cancel request" to every screen** (with a "your answers will be lost" confirm), and warn before the menu takes them away with work in hand. | A way out in one click instead of six Backs. | Small |
| D | **Draw the item's one-line explanation on the item card**, and let the name wrap to two lines instead of scrolling. | Items can be told apart at a glance. | Small |
| E | **Search for the part as the operator types**, keeping Search as a fallback. | Fewer clicks; matches the other request flow. | Small |
| F | **When a multi-die submit fails, say which dies were raised and retry only the rest.** Change the heading to match ("2 of 4 requests raised"). | No duplicate requests, no silent gaps, an honest result screen. | Small–medium — highest value in this list |

### Bigger changes (worth planning)

| # | Change | What the operator gets | Effort |
| --- | --- | --- | --- |
| G | **Ask the item's follow-up question on the Item screen**, inline, under the chosen card — the way the other request flow already does. The extra screens (die, dunnage, hopper, coil, skids, part) stay as focused panels but stop being separate destinations when the answer is a single choice. | Two to three fewer screens per request for the common items, and the "not configured" dead end moves to where it can be handled. | Medium |
| H | **Check the item's setup when it is chosen**, and grey out (or explain) items that cannot be completed. | No dead ends three screens in. | Small if G is done |
| I | **Give the generic flow the same frame** — this wizard's title and step strip — and say so on the work centre card ("Simple request"). | The app stops changing shape underneath the operator. | Small if B lands first |
| J | **Review rather than confirm, on the same screen as the last answer.** A summary panel that slides in beside the last question, with Submit at the bottom. | One fewer page for every request. | Medium |
| K | **Keep the draft when the operator leaves**, shown as "Unfinished request" on the Waitlist. | Work in hand is no longer lost by an accidental Back to the menu. | Larger — needs a stored draft |

### Words to change on screen

- "Additional details" → the actual question ("What should we know about this request?")
- "Confirm request" stays, but move "This will raise N requests" above the button, where it is read.
- The seven "…not configured yet. A supervisor needs to check it." messages → one message, one place,
  shown on the Item screen.
- Remove the pre-filled 1 in "# of Skids"; show "1" only after the operator types or presses a stepper.

---

## 5. Decisions needed before any of this is built

1. **One interaction model.** Select-then-Continue everywhere (recommended), or click-to-advance
   everywhere? Both are defensible; having both is not.
2. **Does Back-and-leave keep the request?** Today it does not. Keeping it (K) changes what "new request"
   means on the Waitlist.
3. **Should the two request flows share one frame?** I recommend yes. It is the cheapest way to stop the
   app from appearing to change shape mid-request.
4. **Cancel wording.** "Cancel request" (this request only) versus "Start over" (clear answers, stay in the
   flow). Pick one meaning and use one word.

---

## 6. How to check a change

- `dotnet build MTM_Waitlist.sln`, then `dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj`.
  The flow rules are unit-tested, so a change to step order will fail loudly rather than quietly.
- Drive the real window with the `winui3-ui-automation` skill: press **+**, take the shortest path and the
  longest path, and confirm the step strip, the Continue button and the Cancel button are present where
  this review says they are missing. A build proves none of that.

---

## 7. Where the code is (for whoever does the work)

| Concern | File |
| --- | --- |
| Step order and the "which questions does this item ask" rules | `MTM_Waitlist.Waitlist.NewRequest\Services\NewRequestFlowRules.cs` |
| Step route names | `MTM_Waitlist.Waitlist.NewRequest\Models\NewRequestStepRoutes.cs` |
| Window title and step strip (the six fixed labels, and the pages that get none) | `ViewModels\ShellViewModel.cs`, `GetNewRequestStep` and `UpdateHeaderProgress`; drawn in `Module_Core\Views\ShellPage.xaml` |
| The thirteen screens | `Module_Waitlist\Views\NewRequest*.xaml` |
| Their behaviour | `MTM_Waitlist.Waitlist.NewRequest\ViewModels\*.cs` |
| Multi-die submit, the count message, and the job-changed guard | `NewRequestSummaryViewModel.cs` (submit loop, `AnnounceHowManyRequests`) |
| Result screen and its Retry | `NewRequestResultViewModel.cs` |
| Part search (Infor Visual) | `Services\PartMatchSearchService.cs` and `Database\InforVisual\Queues\Module_Waitlist\Queries\GetPartMatches.sql` |
| Generic work centre hand-off | `NewRequestWorkCenterViewModel.cs`, `_genericRequestLauncher.Launch(...)` |

Two notes for the developer, not the operator:

- The job-changed guard called from the confirm screen passes the work centre name where a job id is
  expected (`ValidateCurrentJobState(_state.WorkCenter, _state.WorkCenter)`). The real comparison happens
  just above it, so today it only ever re-tests for the "No active job" placeholder. It reads as leftover
  and should either be removed or given the job id.
- `LocalizeOrDefault` is copy-pasted into eight view models, and the part-picture lookup into three.
  Touching all thirteen screens is a good moment to fold them into one helper.
