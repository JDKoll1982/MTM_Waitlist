# Raising a request

> **Overview.** Use this guide when you need something for the job at your work center: a part, a die, dunnage, a component, a hopper, a coil weight, or a written request.

---

## ✅ Before you start

* **Active setup job required:** The work center must have an **active setup job**. A work center with no active job refuses the request and says **`No active setup job`** — tell a setup technician.
* **User confirmation:** The application may ask the plant system who you are. If it cannot confirm you, it says so and does not attribute the request.
* **Item-driven questions:** What the request asks for is decided by the item you choose, not by you: the item's own configuration decides which extra questions appear.

---

## ➕ Start a request

On the waitlist, choose the round green **+** button.
> **Expected:** The request opens at **Select Work Center**, and the header shows the six steps: **Work Center**, **Category**, **Item**, **Details**, **Confirm**, **Complete**.

---

## 1️⃣ Step 1 — Select Work Center

1. Choose the work center the request is for:
   * Type in **Search** to narrow the list by work center, work order, sequence, or part number.
   * **Show Other Work Centers** opens the rest of the plant's work centers.
2. Choose a work center card.
   > **Expected:** The category step opens for that work center.

Each card shows the work center's picture, its name, and its current job, part number, and last update. A **Generic** work center shows **Generic Work Center** and **`No job is assigned to this work center`**; choosing it starts a [generic request](../generic-request/user-manual-generic-request-raising-a-generic-request.md) instead of the steps below.

> **Note:** Choosing **Cancel** returns to the waitlist.

---

## 2️⃣ Step 2 — Choose Category

1. Read the current coil line above the categories if one appears.
2. Choose the category you need.
   > **Expected:** The item step opens. The categories offered are the ones this job actually has items for.
3. For **Other**, type a short description in the box on this step and choose **Continue** (or press `Enter`).
   > **Expected:** The **Confirm** step opens. The request is recorded as **Other** with your description as its answer, and the item and Details steps are skipped. The caution **`Answer the question above to continue.`** means the description is still needed.

Each card shows its glyph, its name, and how many options it holds.

### The four categories

| Category | What it is for |
| :--- | :--- |
| **Pickup** | Something the material handler brings to your work center. |
| **Deliver** | Something you are sending away from your work center. |
| **Assist** | Help with the work itself — for example a coil turn, or moving parts on or off a table. |
| **Other** | A request described in your own words, when nothing in the list fits. |

### The items you may see

The items under a category come from that job's own configuration. These are the items the application
knows by name:

| Category | Items |
| :--- | :--- |
| **Pickup** | **Coil or Flatstock**, **Die**, **Component**, **Finished Goods**, **Non-Conforming (NCM)**, **Work In Process (WIP)**, **Outside Service**, **Finished Product**, **Riser Table**, **Dunnage**, **Scrap**, **Pickup Hopper** |
| **Deliver** | **Coil**, **Riser Table**, **Hopper**, **Flatstock**, **Component**, **Die**, **Dunnage**, **Wrong Coil**, **Wrong Flatstock** |
| **Assist** | **Coil**, **Place Parts on Table**, **Remove Parts from Table** |
| **Other** | **Other** |

An item whose configuration is missing or unreadable stops on the item step with one of these messages, and
a supervisor needs to check it:

* **`This item isn't available right now. Its configuration is missing, so a supervisor needs to check it.`**
* **`No item is available for this request right now. A supervisor needs to check the item configuration.`**
* **`This item's configuration isn't readable, so a supervisor needs to check it before it can be requested.`**

---

## 3️⃣ Step 3 — Choose Item

1. Choose the item you need.
   > **Expected:** The next step is decided by that item:
   > * An extra question or list the item declares (a part, a die, dunnage, a component, a hopper size, a coil weight, skids) is asked first;
   > * Otherwise the **Details** step opens, or **Confirm** directly when the item asks nothing.

> **Note:** An item that cannot be used stops on this page and says why — for example that its question is not configured yet and a supervisor needs to check it.

> **Note:** The **Other** category does not open this step: its description is asked on the Category step.

---

## 🔍 Extra steps a request may ask

### Find the Part

1. Type the part number in **Part number** (for example **`MMC1000`**).
2. Choose **Search** or press `Enter`.
   > **Expected:** Matching parts are listed. Choose the one you need.
3. Choose **Continue**.
   > **Expected:** The request records the part number.

> **Note:** If the part search cannot answer, the number you typed is used as entered and the screen says so.

### Skids to Pick Up

1. In **# of Skids**, type how many skids must be picked up.
2. Choose **Continue**.

> **Rule:** The count must be a whole number.

### Choose Dunnage

1. Choose a dunnage card.
   > **Expected:** The choice is recorded and the flow moves on.
2. If the job has no dunnage saved, or you need something else, choose **Use substitute…** and click the part's card in the catalogue; the picker closes on that click and the part is added as the first card and can be chosen.

### Choose Die

This step is for one or more dies.

1. If the die goes to the die shop, tick **Does this die go to the die shop?** (the question reads **Is this die located at the die shop?** when the die is already there).
2. Choose one or more die cards — choosing a card selects it, it does not move on.
3. Use **Select all** when every die applies.
4. Choose **Continue**.
   > **Expected:** One request is raised for each die you chose, and the Confirm step says so before you submit.

> **Rule:** You must choose at least one die.

### Choose Component

1. Choose the component you need.
   > **Expected:** The part number is recorded and the flow moves on.

### Hopper Size

1. Choose **Small**, **Medium**, or **Large**.
   > **Expected:** A reference picture of the chosen size appears below the choices.
2. Choose **Continue**.

### Turn the Coil

1. Type the coil's weight in **Weight of Coil**.
2. Choose **Continue**.

> **Rule:** The weight must be a number greater than zero. The box starts empty on purpose: it is not filled from the job's average coil weight.

---

### Messages on these steps

| Step | Message | What to do |
| :--- | :--- | :--- |
| Find the Part | **`Type a part number to search for.`** | Type a number first. |
| Find the Part | **`Choose one of the parts listed, or search for the number you need.`** | Choose a listed part or search again. |
| Find the Part | **`The part search is not available right now. The number you typed will be used as entered.`** | Carry on; the typed number is used. |
| Find the Part | **`The part search could not be completed. The number you typed will be used as entered.`** | Carry on; the typed number is used. |
| Find the Part | **`This item's incorrect-part question is not configured yet. A supervisor needs to check it.`** | Tell a supervisor. |
| Skids to Pick Up | **`Enter how many skids are being picked up, as a whole number.`** | Type a whole number. |
| Choose Dunnage | **`This job has no dunnage saved on it. Use a substitute if you need one, or go back and choose a different item.`** | Use **Use substitute…**, or go back. |
| Choose Dunnage | **`The dunnage list could not be opened. Try again, or choose one of the parts listed here.`** | Try again. |
| Choose Die | **`Choose at least one die before continuing.`** | Select at least one die. |
| Choose Die | **`This job has no die saved on it, so there is no die to ask about. Go back and choose a different item.`** | Go back. |
| Choose Component | **`This job has no components saved on it, so there is no component to choose. Go back and choose a different item.`** | Go back. |
| Hopper Size | **`Choose a size before continuing.`** | Choose a size. |
| Hopper Size | **`This item's size question is not configured yet. A supervisor needs to check it.`** | Tell a supervisor. |
| Turn the Coil | **`Enter the weight of the coil as a number before continuing.`** | Type a number greater than zero. |
| Turn the Coil | **`This item's coil weight question is not configured yet. A supervisor needs to check it.`** | Tell a supervisor. |
| Additional details | **`Please enter between {min} and {max} characters.`** | Shorten or lengthen the answer. |
| Additional details | **`Please choose one of the listed options.`** | Choose a listed option. |
| Additional details | **`This item's answer options are not configured yet. A supervisor needs to check it.`** | Tell a supervisor. |

---

## 4️⃣ Step 4 — Additional details

What this step asks depends on the item:

* **A written answer:** Type it in the description box and press `Enter`, or choose **Back** to return.
* **A list of answers:** Choose one of the option cards. Choosing one records it and moves on.

The answer must be within the length the item allows, and one of the listed options where options are offered. An item whose options are not configured says so and asks you to tell a supervisor.

> **Note:** There is no **Continue** on this step: your answer is the way forward. **Back** returns to the previous step.

---

## 5️⃣ Step 5 — Confirm request

1. Read **Print Production Label** (shown only for a pickup of the finished product selected for the work center; coil, flatstock, component, die and dunnage pickups do not show it): **Label** names the label the part prints on, and the four tiles beside it show **Work Order**, **Operation (Sequence)**, and, when the job continues, **Next Operation** and **Next Resource ID**. **Print Label** (top-right of the card) opens the label prompt.
2. Read **Request summary**: **Work Center**, **Category**, **Item**, the part, and **Details** — one line per request that will be raised.
3. For a coil request, read the **Coil details** block.
4. If more than one request will be raised, read the notice **`This will raise N requests — one for each die you chose.`**
5. Choose **Submit**.
   > **Expected:** The request is written and the Complete step opens.

> **Job changed mid-request?** If the job changed while you were filling the request in, the request is refused with **`The selected work center no longer has an active setup job. Please restart the request against the current job.`** Start again from the work center.

> **Note:** **Back** returns to the previous step with everything you entered kept.

---

## 6️⃣ Step 6 — Complete

The step states one of three outcomes:

| Outcome | What it means | What you can do |
| :--- | :--- | :--- |
| **Request completed** | The request is on the waitlist. | **Add Another Request** starts a fresh request at the work center step; **Return to Waitlist** goes back to the list. |
| **Matching request already active** | The same request is already waiting, so nothing new was added. | **Return to Waitlist**. |
| **Request not submitted** | The request could not be written. | **Retry** tries again; **Close** returns to the waitlist. The message states the reason. |

---

## 🔒 What you cannot change

* The work center you started from.
* Which questions an item asks — that is the item's configuration, changed in Settings by a supervisor.
* The time the request is allowed. It is set per item in Settings.

---

> **Written from:** `Module_Waitlist/Views/NewRequest*Page.xaml` (Work Center, Job Type, Item, Part Search, Skid Count, Dunnage, Die, Component, Hopper, Coil Turn, Details, Summary, Result), the matching view models, `NewRequestFlowRules.cs`, and the `NewRequest_*` and `RequestItem_*` resource entries.
