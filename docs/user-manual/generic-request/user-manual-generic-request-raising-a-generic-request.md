# Raising a generic request

> **Overview.** A generic request is the request used at a **Generic** work center, or for something that is not part of a job's own list — a riser table, a hopper, banding, a scrap type, or something you describe yourself. Each step is drawn by the same frame: a heading, a one-line explanation, the choices, and **Back** and **Continue**.

---

## ➕ Start a generic request

1. On the waitlist, choose the round green **+** button.
2. Choose a work center marked **Generic**.
   > **Expected:** The generic request opens at **Choose a category**. It skips the normal request steps because there is no job to take answers from.

---

## 📂 Step — Choose a category

1. If **`A job is running at this work center`** appears, you may fill the request from that job:
   * **Fill the request** copies its details.
   * **Start blank** does not.
   * After filling, the line **`Filled from job …`** confirms it.
2. Choose a category card.
   > **Expected:** The item step opens. Changing the category later clears any answer you had given below it.
3. For the **Other** category, type a short description in the box. The caution **`Answer the question above to continue.`** means the description is still needed.
4. Choose **Continue** where the category asks for a description; other categories move on when you choose the card.

> **Note:** If the running job cannot be read, the offer says so, shows **Last attempt**, and offers **Try again**.

---

## 📦 Step — Choose an item

1. Choose what the request is about: **Part**, **Die**, **Non-Inventoried**, **Scrap**, **Thing at this work centre**, or **Other**.
2. If the item asks its own question, answer it in the text box or choose from the list, then choose **Continue**.
   > **Expected:** The step that item needs opens.

> **Note:** An item that asks nothing moves on when you choose its card.

### What each item card means

| Card | Description on the card | What the request asks next |
| :--- | :--- | :--- |
| **Part** | **a part, its sequence, how many** | State the part, then how many. |
| **Die** | **one die, or several** | Find the die. |
| **Non-Inventoried** | **Tables, risers, banding, etc.** | Choose the item from the catalogue. |
| **Scrap** | **one scrap type** | State the scrap type. |
| **Thing at this work centre** | **riser table, hopper** | Choose the thing, then its details. |
| **Other** | **described in your own words** | Answer the item's own question. |

A card may also carry an **Inventoried** badge and name where the part is held — **`Inventoried with:`** and
then **VISUAL** or **WIP App** — so you know which system the part's stock will come from.

When a card asks its own question, the caution **`Answer the question above to continue.`** means the answer
is still needed. A question with a list of answers is a drop-down; anything else is a text box, and pressing
`Enter` submits it.

---

## 🔍 Item-specific steps

### Step — State the part

1. Type the part number or description in the search box.
2. Tick **Show parts with no stock** if a part you know exists is missing from the list.
3. Tick **This stock is non-conforming (NCM)** when the material you are taking is non-conforming.
4. Read the two lists — **Infor Visual** and **WIP application** — each with its own count. If one cannot be reached, it says so and offers **Retry Infor Visual** or **Retry WIP application**.
5. Choose the part row you need.
   > **Expected:** The row is accepted and the request moves on, unless a confirmation is still needed.

* If you choose **This is the material that should have been here**, the next step asks what went wrong.
* If the quantity cannot be read, the details card says **`The quantity could not be read`** and offers **Read the quantity again**.

#### Messages you may see

| Message | What it means |
| :--- | :--- |
| **`Neither Infor Visual nor the WIP floor knows this part number. Check the number and try again.`** | No part matches. |
| **`Every matching part has no stock. Check Show parts with no stock to see them.`** | The matches exist but have nothing on hand. |
| **`N parts match`** | How many parts the search found. |
| **`Infor Visual could not be reached, so its parts are not listed. The WIP application's parts are still shown.`** | One source is down; the other's parts still work. |
| **`The WIP application could not be reached, so its parts are not listed. Infor Visual's parts are still shown.`** | The same, from the other side. |
| **`The quantity could not be read.`** | The detail card cannot state the stock; **Read the quantity again** retries it. |

The details card beside the part also shows its **Details** heading, the part number, **On hand** and the
description.

### Step — Choose Non-Inventoried Item (when the item is not inventoried)

1. Pick the **Item types** the request may draw from, then the **Items** that stand in for them.
2. Use the catalogue: choose a picture or type in its one-box filter, and use the pictures-only choice to narrow the list.
3. Choose the item you need.
   > **Expected:** **`Selected …`** confirms the part and **`From job …`** confirms its source.

> **Rule:** One item per request. Raise a second request for another item.

If the catalogue cannot be read, the step says **`The catalogue could not be read at {time}. Check the
connection and retry.`**; while it loads it says **`Loading the catalogue…`**, and an empty catalogue says
**`No items to offer.`**

### Step — State the scrap type

1. Choose the scrap type card the request needs.
   > **Expected:** The card is marked as chosen.
2. Choose **Continue**.

### Step — Find the die

1. Search by die number or by the part the die makes in the search box.
2. Choose every die the request needs — choosing a card selects it.
3. Choose **Continue**.
   > **Expected:** Every chosen die is recorded on the request.

> **Note:** The die cards show the die number, its description, and where it is stored. At least one die is needed.

---

## 📝 Step — Details

1. In **Skids Needed**, type how many of the item the request is for (at least `1`).
2. If the request is for material that should have been there, type the reason in the box, for example **`wrong gauge loaded on the press`**.
3. Choose **Continue**.

> **Note:** The reason is only asked for the items that require it. The step's own line explains the timing:
> **`Say how many of this item the request is for. It is due at the end of the time its type allots.`**

---

## 🧯 When a step cannot be read

Every generic step draws its own loading, empty and unavailable state inside the same frame, so a failure
never looks like an empty page:

| State | What it says |
| :--- | :--- |
| Loading | The step's normal shape, with its choices filling in. |
| Empty | The step's own sentence, for example **`This category has no items.`**, **`No part matches this item.`**, **`No scrap type is recorded.`** or **`No die in Infor Visual matches that search.`** |
| Unavailable | **`This step could not be read`**, the time of **`Last attempt`**, and **`Try again`** |

**Back** and **Continue** stay in the same place in every state.

---

## 👀 Step — Review the request

1. Read the **Request summary**. Rows appear only when they hold something: Work center, Category, Item, Your answer, Part, Sequence, Type and item, Scrap type, each die, Estimated minutes, Quantity, and Description.
2. Use **Copy** beside a part number when you need the number elsewhere.
3. Choose **Raise the request**.
   > **Expected:** The request is written and the result step opens. **Back** keeps everything you chose.

> **Note:** If the request is refused, the review stays with the reason and **Try again**.

---

## ✅ Result

| Outcome | What it means | What you can do |
| :--- | :--- | :--- |
| **Request completed** | The request is on the waitlist. | **Add Another Request**; **Return to Waitlist**. |
| **Matching request already active** | The same request is already waiting; nothing was added. | **Return to Waitlist**. |
| **Request not submitted** | The request could not be written. | **Retry**; **Close**. |

---

> **Written from:** `MTM_Waitlist.GenericRequest/Views/*.xaml`, `Controls/GenericRequestStepFrame.xaml`, the matching view models, and the `GenericRequest_*` resource entries.

