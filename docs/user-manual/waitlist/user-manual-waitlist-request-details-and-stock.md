# A request's details, messages and part stock

> **Overview.** This guide covers the request details page, the message box and history on it, and the part stock window.

---

## 📄 Open a request's details

On the waitlist, choose **Open details** on the request's card.
> **Expected:** The request's own page opens, with the request at the top and its details below.

> **Note:** The details page is for reading and for writing a message. Accepting, giving back, completing, and cancelling stay on the list card.

---

## 🖥️ What the request page shows

| Section | What it shows |
| :--- | :--- |
| **Header** | The request's picture and the raising work center's picture — click either to enlarge — the request title, **Requested By**, **Work Center**, and **Remaining Time** with the allotted time beside it, coloured as the time runs down. |
| **Request Details** | The answers that request's item declared, one section per item. If a section could not be read, it states the problem and offers **Retry**. |
| **Inventory by Location** | One row per part number and stock location with the quantity on hand, sorted by **Part #**, **Location**, or **Quantity (lb)** — the three buttons re-sort the rows. |
| **Message** | A box to send a short message about the request. |
| **Request history** | **Who said what, and when** — every event recorded for the request. |

> **Note:** If there is nothing to show, the page says **`Nothing to show`**.

### The smaller sections

* **Item details** — the extra answers the request's item carries, shown as labelled values. A request filled
  from a running job also says **`Filled from job`**, so the source of its answers is visible.
* **Message** — the box described below; it belongs to the request, not to you, so everybody who opens the
  request sees what was sent.
* **Request history** — **`Who said what, and when.`**; if nothing has been recorded it says
  **`Nothing has been recorded against this request yet.`**

### What the history records

| Line | What happened |
| :--- | :--- |
| **`Accepted this request.`** | A handler took the request. |
| **`Completed this request.`** | A handler finished it. |
| **`Released this request back to the open list.`** | A handler gave it back. |
| **`System`** as the actor | The application recorded the event on the system's behalf rather than a person's. |

---

## 💬 Send a message

1. In **Message**, type a short message about the request.
2. Choose **Send message**.
   > **Expected:** The message is added to the request's history and the box reports that it was sent.

> **Notes:**
> * If there was nothing to send, or the message could not be sent, the box says so instead of clearing silently.
> * A message is never sent twice by pressing the button twice for the same text: the application reports that it is already on the request.

| What the box says | What it means |
| :--- | :--- |
| **`Message sent.`** | The message is on the request and in its history. |
| **`There is nothing to send yet.`** | The box is empty. |
| **`That message is already on the request.`** | The same text was already sent; nothing was added twice. |
| **`The message could not be sent. The request is unchanged.`** | The store refused or could not be reached; try again. |

---

## 🔃 Sort the inventory list

Choose **Part #**, **Location**, or **Quantity (lb)** above the inventory rows.
> **Expected:** The rows are re-sorted by that column. The choice changes only the view, not the stock records.

---

## 📦 See where a part is stored (part stock window)

The part stock window is reachable from a **Deliver Component** request: on the card, the part number in the title line is a link.

1. Choose the part number in the card's title line.
   > **Expected:** **Part stock** opens.
2. Read the window:
   * The **part number** at the top, selectable so it can be copied;
   * A source label — **WIP App**, **Infor Visual**, or **Infor Visual (saved copy)**;
   * A note stating when a saved copy is being shown, and how old it is;
   * A **Location** and **Quantity** table, one row per stock location;
   * **Total on hand**.
3. Choose **Close** when you are done.

> **Note:** If the part has no stock recorded, the window says so. If the stock could not be read at all, it says that instead and does not invent a quantity.

---

## 🔄 When part information is a saved copy

When Infor Visual cannot be reached, part and stock information comes from the most recent saved copy:

* The window labels it **Infor Visual (saved copy)** and names the time it was saved;
* The **`Cached data in use`** notice sits at the foot of the window while it applies;
* The notice clears by itself when Infor Visual answers again — nothing has to be reloaded by hand.

---

> **Written from:** `Module_Waitlist/Views/WaitlistViewDetailPage.xaml`, `PartStockDialog.xaml`, and the `Waitlist_Detail_*`, `Waitlist_Note.*`, `Waitlist_Card_PartStockLink.*` and `PartStock_Dialog.*` resource entries.
