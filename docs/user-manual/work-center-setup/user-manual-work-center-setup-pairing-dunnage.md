# Setting up a work center

> **Overview.** A setup records what a work center is running: the work order, the part, the operation, the dunnage that operation uses, and the one scrap type that goes with it. This guide walks the setup from the work center to the saved result.

---

## 🔗 What a setup pair is

A **setup pair** is a part and operation together with:

* The **dunnage** parts assigned to that pair, and
* The **one scrap type** saved beside it.

> **Note:** Choosing a different part clears the operation and its dunnage. Choosing a different operation loads that pair's saved dunnage and scrap type.

## 🧭 How the setup is laid out

The header above the page names the seven stages a setup passes through: **Work Center**, **Work Order**,
**Part**, **Operation**, **Dunnage & Scrap**, **Review**, **Result**.

Beneath that, the application counts five working steps and states how far through them the setup is:

| Step | Progress |
| :--- | :--- |
| Work center | **Step 1/5 · 20% complete** |
| Work order | **Step 2/5 · 40% complete** |
| Part | **Step 3/5 · 60% complete** |
| Operation | **Step 4/5 · 80% complete** |
| Dunnage & Scrap | **Step 5/5 · 100% complete** |

The part and operation steps are skipped when the work order page already offers their tiles and you pick
one there: both routes end at **Dunnage & Scrap** with the same part and operation recorded.

---

## 1️⃣ Step 1 — Select Work Center

1. Find the work center:
   * Type in **Search** to narrow by work center, work order, sequence, or part number;
   * **Show Other Work Centers** opens the rest of the plant's work centers.
2. Choose the work center card, then choose **Continue** — or double-click the card.
   > **Expected:** The work order step opens.

From a card you can also:

* Choose **View History** to see what was set up there before;
* Right-click the card (or use its own menu) to **Edit** or **Remove** it;
* Choose **New Work Center** to add one, if your role allows it.

> **Notes:**
> * A **Generic** work center cannot be set up: **Continue** explains why.
> * **Refresh** re-reads the cards. **`Choose a workstation to continue.`** means nothing is selected yet.

---

## 2️⃣ Step 2 — Start Setup: the work order

1. Type the work order in **Work Order** — for example `76951`, `076951`, or `WO-076951` — then choose **Search**.
   > **Expected:** The header card fills in with the work order and its selected part.
2. If you do not know the number, choose the magnifier (**Find a work order**) and search the open work orders.

### Find a Work Order

1. Narrow the list with **Work order**, **Part number**, and **Customer** (for example `0752`, `WO-0752`, or `752`; any part of a part number; a customer name).
2. Choose **Search**, or press `Enter`.
   > **Expected:** The open work orders are listed with **Work order**, **Part**, **Customer**, **Work center**, **Status**, and **Want date**.
3. Choose a row — double-click it, or select it and choose **Use Work Order**.
   > **Expected:** The number goes into the Work Order box and the page looks it up.

> **Note:** Leaving all three filters empty lists every open work order. **Use Work Order** stays disabled until a row is selected.

### Matching parts and available operations

After a successful search:

* **Matching parts** appears when the work order has more than one part. Choose the part you are setting up.
* **Available operations** lists the sequences you can set up. Choosing one goes straight to **Dunnage & Scrap**.

When the work order has only one part, it is chosen for you.

> **Messages:** **`Enter a valid work order with 5 or 6 digits …`**, **`No parts were found for this work order.`**, **`The lookup service is currently unavailable. Please try again.`**

---

## 🧩 Steps for part and operation (when you are taken through them)

* **Part** — Choose the part from **Matching parts**, then **Continue**. (**`Choose a part to continue.`**)
* **Operation** — Choose the sequence from **Available operations**, then **Continue**. (**`Choose an operation to continue.`** If none are found: **`No operations were found for the selected part.`**)

---

## 📦 Step — Dunnage & Scrap

The top of the page repeats what you are setting up: **WORK CENTER**, **WORK ORDER**, **PART NUMBER**, **SEQUENCE**.

1. Choose the scrap type in **SCRAP TYPE** — the plant's scrap types plus **No Scrap**. If the one you need is missing, use the **+** button (**Add scrap type**) to add it. The **Check Work Order** button reads the scrap name off the work order's subordinate parts and offers the type (see below).
   > **Expected:** **Continue** becomes available once a scrap decision is made.
2. Add dunnage with **Add Dunnage**.
   > **Expected:** **Search Dunnage Parts by Image** opens.
3. In that window, find the part by picture or with the filter, then click the part's card.
   > **Expected:** The card selects that part, the window closes, and the part is added to **Current Dunnage** under its name and part number. Any dunnage parts linked to it are added with it, and the status line names them.
4. Repeat for every dunnage part this operation uses. **Remove** takes one off the list.
5. Choose **Continue**.
   > **Expected:** The review step opens.

> **Notes:**
> * **Clear All** removes every dunnage assignment for this part and operation, after asking you to confirm.
> * If you continue with no dunnage, the application asks **`Continue without dunnage?`** — choose **Yes** to carry on or **No** to go back.
> * **Linked parts** (for example **40 x 48 Skids** linked to **Short Gaylords (>36 Inches)**) come in automatically
>   whenever their source part is added, here or from the work order notes check. The link is one way; a linked
>   part stays in **Current Dunnage** if the source is removed, and is removed with its own **Remove**.
>   **Leads and above** set the links in **Settings → Operations → Linked Non-Inventoried Items**.

### Check the work order notes for dunnage

**Check Work Order Notes** on the **Current Dunnage** card reads the selected operation's note and the work
order-level note and lists every dunnage part the notes might be asking for, one row per part. The scan matches
the parts' own part numbers, waitlist names and dunnage types, plus any aliases configured for them.

1. Choose **Check Work Order Notes**.
   > **Expected:** **Work Order Notes** opens with one row per possible part: its name and part number, its type, and a **View notes** button.
2. Choose **View notes** on a row.
   > **Expected:** The notes open with the work order notes in the top card and the operation note in the card below, with the text the suggestion was derived from highlighted.
3. Tick the parts that really name the dunnage for this job.
4. Choose **Add Selected**.
   > **Expected:** The ticked parts are added to **Current Dunnage** (each part once). **Cancel** adds nothing.

> **Notes:**
> * If no part matches, the window says so rather than adding anything. A note that calls a part something the
>   catalogue does not use (for example, **HALF gaylord** for **Short Gaylords**) needs an alias before the scan
>   can find it.
> * **Aliases** are managed in **Settings → Operations → Dunnage Note Aliases** by Admin and Developer roles.
>   The aliases the plant's recent work orders use (HALF gaylord, 24x15x7 tote, 12x12x6 double wall, Generac Crate,
>   VB00006, Cardboard Divider, Steel Band, Nylon Band, and more) ship with the receiving store.
> * A ticked part also brings in any dunnage parts linked to it (**Settings → Operations → Linked Non-Inventoried Items**).

### Check the work order for a scrap name

**Check Work Order** on the **SCRAP TYPE** card reads the subordinate parts of every operation of the work order
and names the scrap type each one states: the part's scrap type field (USER 8, for example `Scrap = Skeleton`) and
its material description (USER 10, for example `Aluminum 5052-H32`).

1. Choose **Check Work Order**.
   > **Expected:** **Scrap names on this work order** opens with one row per subordinate part that names a scrap type: the scrap type, the part, its sequence and the field the name was read from.
2. Pick the line for the right scrap type, then choose **Use Scrap Type**.
   > **Expected:** The **SCRAP TYPE** picker is set to that type.

> **Notes:**
> * When the setup is saved (**Confirm**), the chosen scrap type is written against every operation of the part,
>   so opening another sequence of the same part loads the same scrap type.
> * A scrap type added with **+** (Add scrap type) is searched too. If the subordinate parts name no scrap type,
>   the page says **`No scrap name was found on the work order's subordinate parts.`**

### Inside the dunnage search window

**Search Dunnage Parts by Image** shows the plant's dunnage catalogue as pictures, which is how dunnage is
recognised on the floor.

* The filter reads **`Search by part number, name, or details`**, and only the pictures matching it are shown.
* A part with no picture says **`Image preview unavailable`** rather than showing an empty frame.
* Click the part's card to choose it: the click selects the part and closes the window. **Cancel** adds
  nothing.

---

## 👀 Step — Review Setup

1. Check **Job context**: **Work Order**, **Part**, **Sequence**.
2. Check **Subordinate Parts** — the components, packaging, and tooling this operation consumes, grouped by category with each part's **Location** and **On Hand** (dies do not show a quantity). A **WIP** group names the work order's own part coming from the previous operation, because the part flows from operation to operation; the first production operation and the die shop (sequence 5) show no WIP.
   * A WIP row also names its **Operation** — the previous production operation the part comes from (operation and sequence are the same thing at the plant) — and its **On Hand** is the WIP floor's stock for the part, not Infor Visual's finished-goods figure. When the floor holds none, the row reads **`Unassigned`** and **0**.
   * When the WIP floor holds the part in more than one location, the Location reads **`Multiple`**; choose it to open the same locations window the waitlist cards open, listing each location and its quantity.
   * A part whose operation makes finished goods (a work order whose last operation is an in-house operation, on its last operation) keeps Infor Visual's location and on hand and names no operation. A work order whose last operation is the **outside service** operation is outside service at every sequence, so its part never reads as finished goods.
3. Check **Dunnage & Scrap** — the assigned dunnage and the **Scrap type** (or **Not recorded**).
4. Choose **Confirm** to save, or **Edit** to go back.
   > **Expected:** The result page opens.

> **Replacing an active job:** If the work center already runs a job, the buttons change to **Cancel** and **Replace**, with **`Work center '…' already has an active setup. Replace it?`** Choosing **Replace** saves this setup in place of the old one.

---

## ✅ Result

**Success** or **Failure** is stated with a message. A failure also states its reason.

* **Start Over** begins a fresh setup at the work center step.
* **Return to Waitlist** goes back to the waitlist.

---

## 🕒 Work Center History

From a work center card, choose **View History** to see **Work Center History** for that work center and building. It lists **Date**, **Action**, **Work Order**, **Part Number**, and **Sequence**, newest first. **Refresh** re-reads it; **Back** returns to the work centers.

> **Note:** If the history cannot be read, the page says **`Setup history is unavailable right now. Use Refresh to try again.`**

---

## ⚠️ Messages you may see

| Message | Where | What to do |
| :--- | :--- | :--- |
| **`Choose a workstation to continue.`** | Work center step | Choose a work center first. |
| **`Enter a valid work order with 5 or 6 digits (for example 76951, 076951, or WO-076951).`** | Work order step | Correct the number. |
| **`No parts were found for this work order.`** | Work order step | Check the work order, or search for it with **Find a work order**. |
| **`The lookup service is currently unavailable. Please try again.`** | Work order step | Wait a moment and search again. |
| **`Select a work order first.`** | Find a Work Order | Choose a row before **Use Work Order**. |
| **`No open work orders match those filters.`** | Find a Work Order | Widen or clear the filters. |
| **`The work orders could not be read just now. Try again.`** | Find a Work Order | Try again; tell IT if it persists. |
| **`Choose a part to continue.`** / **`Choose an operation to continue.`** | Part / Operation steps | Choose a row first. |
| **`No operations were found for the selected part.`** | Operation step | Choose a different part, or check the work order. |
| **`Setup save failed. Please review the reason and try again.`** | Result | Read the failure reason shown beneath it. |

## 🔐 Who can do this

* Choosing a work center and saving a setup needs the setup permission your role holds.
* **New Work Center** needs the work-center management permission; without it the button is unavailable.
* **Add scrap type** is limited to the roles that maintain dunnage types.

---

> **Written from:** `Module_Setup/Views/SetupWorkCenterPage.xaml`, `SetupWorkOrderPage.xaml`, `SetupWorkOrderSearchDialog.xaml`, `SetupPartSelectionPage.xaml`, `SetupSequenceSelectionPage.xaml`, `SetupDunnageTypePage.xaml`, `SetupDunnageImageSearchDialog.xaml`, `SetupReviewPage.xaml`, `SetupCompletionPage.xaml`, `SetupWorkCenterHistoryPage.xaml`, the matching view models, and the `Setup_*` resource entries.
