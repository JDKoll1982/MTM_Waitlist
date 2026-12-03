# Generic Request — plain-language review and suggestions

**What this is.** A review of the "generic" request flow as it exists in the code today, written in
everyday words, with suggestions for making it simpler for the person raising the request.

**Who it is for.** Whoever decides what to change next. No programming knowledge is needed for Part 1 to
Part 5. The last section is a map for whoever does the work.

**What this is not.** None of these suggestions are built, and nothing here is an approved design. Any
item you choose still needs the usual before/after design sign-off before anyone writes code.

---

## 1. How the request is raised today

There is no menu item and no green **+** for this flow. It is reached one way only: inside the work order
wizard, on **Select Work Center**, choosing a work centre card that is marked *generic*. The app then opens
this flow without saying so.

From there:

1. **Choose a category.** Clickable cards. Above them, when a job is running at that work centre, an offer:
   *"A job is running at this work center — Fill this request from job {number}?"* with **Fill the request**
   and **Start blank**.
2. **Choose an item.** Cards with a name, a caption and a detail line. Some items also ask their own
   question right here (a text box or a drop-down) and will not let the operator continue until answered.
3. **At most one further question**, decided by the chosen item:
   - *State the part* — type a number (searches as you type), confirm where the product is, pick a
     sequence, read "On hand"
   - *Choose dunnage* — a type, then a part
   - *State the scrap type*
   - *Find the die* — search by die or part number, tick one or more, one request per die
4. **Details** — one quantity box. Only shown when the item asked for none of the four things above and
   is not a coil or a flatstock.
5. **Review the request.** A read-only list of every answer. The button says **Raise the request**.
6. **Result.** "Request completed" / "Matching request already active" / "Request not submitted".

Every screen shares one frame: a heading, an explanation, the content, then **Back** on the left and
**Continue** on the right. When a read fails, the content is replaced by a message, the time of the
attempt, and **Try again**.

| | Screens | Rough clicks |
| --- | --- | --- |
| Shortest possible request | 4 (Category, Item, Review, Result) | 6 inside the flow |
| Longest seen (part item, job fill accepted) | 6 | 12–14 inside the flow |
| Dunnage / scrap / die request | 5 | 8–10 inside the flow |

---

## 2. What already works — keep these

- **One frame for every screen.** Back on the left, Continue on the right, never in a different place.
  This is better than the work order wizard, which moves its buttons around.
- **Continue is never a dead press.** It is greyed out until the screen has an answer, so a silent refusal
  is impossible.
- **Failed reads are honest.** The screen says what could not be read, when it tried, and offers
  **Try again** — and it does not pretend the answer is empty.
- **Two inline retries on the part screen** ("Read the sequences again", "Read the quantity again") keep
  the operator on the screen instead of sending them backwards.
- **Back keeps every answer**, and the review says so: *"Check every answer. Going back keeps what you
  already chose."*
- **Item cards carry a caption and a detail line**, so items can be told apart without opening them.

---

## 3. What makes it harder than it needs to be

### 3.1 There are no signposts at all

No app title, no step strip, no "3 of 5". The window's own header is blank on these screens because the
shared shell has no rule for this flow; the only heading is the one inside the page. The operator cannot
see how many questions are left, or whether the next press ends the request.

The other request flow *does* get a step strip on its screens — so the two flows disagree about whether a
person is allowed to know where they are.

### 3.2 Back drops the operator into the other flow without saying so

On the first question, **Back** does not return to a screen in this flow. It opens the **work order
wizard's** *Select Work Center* screen, in that flow's layout, with that flow's Cancel button.

Decision 5.1 confirms this route is the intended one — the flow is always entered from the other wizard —
so the fault is not the route but the silence: "back one step" changes which flow is on screen, and nothing
says so. The flow also carries its own work centre screen that nothing ever shows.

### 3.3 There is no Cancel

No screen in this flow offers one. To stop, the operator walks back to the work centre screen and presses
*that* flow's Cancel — which, by 3.2, is a different flow's button.

### 3.4 Only the item cards answer to a double-click

Category cards and die cards mark themselves on one click. Item cards mark on one click too — but they
*also* skip straight forward on a double-click. So the same quick double tap that merely re-marks a
category card leaves the item screen before Continue was ever pressed, while a single click that a person
expects to move on does nothing at all.

### 3.5 The screen talks in system words, not plant words

On screen today:

- *"Neither Infor Visual nor the WIP floor knows this part number. Check the number and try again."*
- Part type: *WIP* / *Finished Good* / *Outside Service*
- *"Sources: Infor Visual (own part), Infor Visual (requirement), WIP floor"*
- *"It is due at the end of the time its type allots."*

The three part-type names were confirmed on 3 December 2026 as the floor's own words, so they stay; what
still needs plain wording is **Infor Visual** and **WIP floor**. A handler reading "WIP floor" knows what it
means. A new operator, or someone from a different press, does not — and this is the one screen where being
understood decides whether the request is right.

### 3.6 "State the part" asks four questions at once

Find the part, say which part type it is (WIP / Finished Good / Outside Service), choose which sequence it
stands at, and check how much is on hand. It is the longest screen in the flow and the only one with three
possible failure points. When a part has exactly one possible sequence, the operator is still asked to
choose it.

### 3.7 "How many?" appears unpredictably

The quantity is asked on the Details screen — but Details is skipped whenever the item asked for a part,
dunnage, scrap or a die, and whenever the item is a coil or a flatstock. So the same question appears on
some requests and is taken from a read on others. Two operators raising the same item can see different
screens.

### 3.8 The job fill offer is asked before it says what it will do

*"Fill this request from job {number}?"* offers two buttons and no preview. The operator is asked to accept
a set of answers they cannot see, on the strength of a job number alone. (Once accepted, each filled value
is marked *"From job …"*, which is the right idea — it just arrives one decision too late.)

### 3.9 The result gives the operator nothing to quote

The result screen says "Request completed" and offers **Add Another Request** and **Return to Waitlist** —
but no reference. The operator cannot read back a number to a handler on the floor or check the request in
the list without hunting for it.

### 3.10 Leaving keeps the request; starting another does not

This is the "hidden draft" the decision list asks about, so in plain terms: **the half-finished request
lives only in the running app.** Everything typed so far is held in memory for as long as the window is
open. Nothing is written to the database, nothing appears on the Waitlist, and closing the app loses it.
Coming back to the flow in the same session finds the answers still there; "Add Another Request" and a
fresh launch both replace them without asking.

So it is *remembered*, not *saved*, and the operator has no way to see which of the two is happening.

---

## 4. Suggestions

All eleven suggestions were ticked and accepted on the marked-up copy, 3 December 2026. Two amendments came
with that acceptance and are built into the tables below: **I** now defaults the quantity to 1, and the
"Where it is" rewording of the part-type row is **dropped** — the three values are part types, not places.

### Quick wins (days, not weeks)

| # | Change | What the operator gets | Effort |
| --- | --- | --- | --- |
| A | **Give this flow the app title and a step strip built from its real steps** ("1 of 5 — Category"), shown on every screen. | The same signposting the other request flow already has. | Small |
| B | **Add "Cancel request" to every screen**, with a "your answers will be lost" confirm. | A one-click way out, in this flow, with this flow's words. | Small |
| C | **Keep Back on the other wizard's work centre screen, and make that hand-over obvious** — say on screen that this is the simpler request form. Delete the unused work centre page in this flow (decision 5.1). | Back means back, and nobody wonders why the app changed shape. | Small |
| D | **One card rule: single click selects, Continue advances.** Remove the double-click shortcut on items. | No accidental jumps, and no click that seems to do nothing. | Small |
| E | **Replace the system words with plant words**, keeping the system term only in brackets where it appears on a printed label: "not found on the floor or in the system", "station" instead of "sequence" if that is what the floor calls it. | Answers that can be checked against what the operator can see. | Small — wording only |
| F | **Show the reference on the result screen** and a "Find it in the Waitlist" action. | Something to write on the job packet. | Small |
| G | **Preview what job fill will take**: list the item, part, die and dunnage it will use, above the two buttons. | A decision that can be judged before it is made. | Small–medium |

### Bigger changes (worth planning)

| # | Change | What the operator gets | Effort |
| --- | --- | --- | --- |
| H | **Split "State the part" into two screens**: (1) find and accept the part, (2) where it is and how much is on hand — and skip (2) when the read already answered it. Auto-choose the sequence when only one exists. | The heaviest screen in the flow becomes two light ones, and the common case gets shorter. | Medium |
| I | **Ask "how many?" in one predictable place** — on the review screen as an editable row, for every request that needs it — and **default it to 1**. | The same question appears on the same screen every time, already answered for the usual single item. | Medium |
| J | **Show "Unfinished request — resume" on the Waitlist** instead of holding a hidden draft, and confirm before a new request replaces it. | Work in hand is visible and recoverable. | Medium |
| K | **Merge the review into the last question** as a summary panel, so the flow ends on one screen plus the result. | One fewer page load for every request. | Medium |

### Words to change on screen

| Today | Suggested |
| --- | --- |
| Neither Infor Visual nor the WIP floor knows this part number. | This part number was not found in the system or on the floor. Check the number and try again. |
| Stage — *Work in progress* / *Finished good* / *Not recorded* | **Part type** — *WIP* / *Finished Good* / *Not recorded*. Label only: the values are part types, not places (confirmed 3 December 2026), so they keep their names. |
| Product state — *Finished* / *Work in process* / *At outside service* | Same treatment: a part type, not a location. Keep the three answers, and name the question the way the floor names it. |
| Sources: Infor Visual (own part), … | Found in: System (own part), System (requirement), Floor |
| It is due at the end of the time its type allots. | Its due time is set by the item type. |
| Continue | Next (with "Raise the request" kept on the review screen) |

---

## 5. Decisions — where each one stands

Answered on the marked-up copy, 3 December 2026. Items 1 and 4 are settled. Items 2 and 3 are still open:
both were sent back with a question of their own, so they are rewritten here in the detail needed to answer
them, and the answer sheet at the end has a space for each.

### 5.1 Settled: entered from the other wizard, always

**Answered: "always from other".** This flow has no work centre screen of its own; it is always entered from
the work order wizard, and Back returns there. That settles suggestion **C**, and it narrows it: the trouble
was never the route, it was that the route is invisible. So C becomes *keep the route, make the hand-over
obvious* — the operator should be told they are now in this flow, and the unused
`GenericRequestWorkCenterPage` and its view model can be deleted rather than routed to.

### 5.2 Open: the half-finished request

**Sent back as: "what is it?"** Section 3.10 now explains it in plain terms: the answers are held in memory
while the window is open, never written down, invisible on the Waitlist, and lost when the app closes. The
question to answer is what should happen to it:

- surface it on the Waitlist as an unfinished request (**J**, already ticked), or
- leave it in memory as it is and simply say so on screen, or
- drop it when the operator leaves the flow, so the next request cannot inherit half of this one.

### 5.3 Open: how much system vocabulary is allowed

**Sent back as: "expand this question further".** Expanded, the question becomes a rule and a list. The rule:
every system word that reaches the screen gets one line, and each line gets one of three answers —
**keep**, **replace**, or **both** (plain word on the label, system word in brackets).

The list is on the **answer sheet at the end (section 8)**: Infor Visual, WIP floor, sequence,
requirement / own part, NCM, and the part-type names, one row each, with the sentence it appears in today,
a box to keep the word and a line to write the replacement. Answer it once there and use the same answer in
both request flows.

### 5.4 Settled: no request number on the result

**Answered: "no, just the request info".** The result screen keeps saying what happened without a reference
number. Suggestion **F** is therefore only about the second half of what it proposed — a "Find it in the
Waitlist" action, so the operator can go and look at the request rather than read a number back.

---

## 6. How to check a change

- `dotnet build MTM_Waitlist.sln`, then `dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj`. The step
  order is unit-tested; a change to which screens a request visits fails there rather than in the plant.
- Drive the real window with the `winui3-ui-automation` skill: open the work order wizard, choose a generic
  work centre, then walk one short request and one part request. Confirm the step strip, the Cancel button
  and the Back route are what this review says they should be. A build proves none of that.

---

## 7. Where the code is (for whoever does the work)

| Concern | File |
| --- | --- |
| Which screens a request visits, in order | `MTM_Waitlist.GenericRequest\Services\GenericRequestFlowRules.cs` |
| Step names | `MTM_Waitlist.GenericRequest\Contracts\GenericRequestStep.cs` |
| Moving between screens, and where Back goes | `Services\GenericRequestNavigator.cs` (`PageKeyFor`, `GoTo`, `StartAnother`) |
| The shared frame (Back / Continue / Try again) | `MTM_Waitlist.GenericRequest\Controls\GenericRequestStepFrame.xaml` and `GenericRequestStepViewModel.cs` |
| The screens | `MTM_Waitlist.GenericRequest\Views\GenericRequest*.xaml` (dunnage lives in `Module_GenericRequest\Views\`) |
| The words on screen | `MTM_Waitlist.GenericRequest\Strings\en-us\Resources.resw` |
| Entering the flow from a generic work centre | `MTM_Waitlist.Waitlist.NewRequest\ViewModels\NewRequestWorkCenterViewModel.cs` |
| Reads (Infor Visual shapes 7, 9, 10, 11, 12 and the internal stores) | `MTM_Waitlist.GenericRequest\Services\GenericRequestLiveStepData.cs`, `MTM_Waitlist.GenericRequest.Data\Services\*.cs` |
| Window header (no rule exists for this flow's screens) | `ViewModels\ShellViewModel.cs`, `OnNavigated` — the generic pages fall through to "no header" |

Two notes for the developer, not the operator:

- `GenericRequestWorkCenterPage` and its view model exist, but `PageKeyFor` routes the work centre step to
  the work order wizard's screen. Decision 5.1 keeps that route, so these two files are unused and can be
  deleted.
- The rule that clears answers below a changed work centre, category or item is written out three times
  (work centre, category, item view models) with the same field list. It is a good candidate for one
  helper before any of the changes above are attempted.

---

## 8. Answer sheet

Write here instead of on the review pages; only 5.2 and 5.3 are still open.

**Open decisions**

<!--sheet:tall-->
| Decision | Your answer | Notes |
| --- | --- | --- |
| **5.2** The half-finished request: show it on the Waitlist, leave it in memory, or drop it when the operator leaves? | | |

**System words (5.3)** — tick **Keep** to leave the word as it is, or write the replacement beside it. The
middle column is the sentence the word appears in today. Leave both blank to keep the word and put the plain
one in brackets.

<!--sheet:words-->
| Word on screen | What it means | Shown today as | Keep | Change to |
| --- | --- | --- | --- | --- |
| Infor Visual | the plant's business system | "Infor Visual is unreachable." / "Infor Visual (saved copy)" | <span class="cb"></span> | |
| WIP floor | the work-in-process stock on the floor | "Neither Infor Visual nor the WIP floor knows this part number." | <span class="cb"></span> | |
| Sequence | the operation step the part stands at | "Nothing is on hand at this sequence." / "choose the sequence it is standing at" | <span class="cb"></span> | |
| Requirement / own part | how the system accounts for the part | "Infor Visual (requirement)" / "Infor Visual (own part)" | <span class="cb"></span> | |
| NCM | non-conforming material | "This stock is non-conforming (NCM)." | <span class="cb"></span> | |
| Part types: WIP / Finished Good / Outside Service / Not recorded | what kind of part it is | "Stage: Work in progress / Finished good / Not recorded" / "Where is the product? Work in process / At outside service" | <span class="cb cb-on"></span> | |
| Any other word you have seen on these screens | | | <span class="cb"></span> | |

<!--pagebreak-->

**Anything else**

<!--sheet:notes-->
| Notes |
| --- |
| |

**Sign-off**

<!--sheet:sig-->
| Approved by | Role | Date | Signature |
| --- | --- | --- | --- |
| | | | |
