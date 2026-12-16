# Operations settings

> **Overview.** The **Operations** settings are the ones a lead changes for the floor: which work centers this computer shows, the plant's buildings, locations left out of stock totals, how long a sign-in lasts, and how many minutes each item is allowed.

Open **Settings** from the foot of the navigation pane, then **Operations**.

> **Tip:** The **Search settings** box filters the sections shown. Each section is a panel that opens and closes; a section you are not allowed to change still opens, and says who may change it.

---

## 📍 Local Work Centers

Sets which work centers this computer shows on the waitlist and in the request flows.

1. Choose the **Computer** you are setting up.
2. Use the **Building** switch to show every building (off) or only the chosen computer's building (on). Choose the **Building** to draw work centers from while the switch is off; the last entry shows every building.
3. Move work centers between the two lists:
   * **Local Work Centers** — Each entry has **Unpin**, which removes it from this computer.
   * **Other Workcenters** — Each entry has **Pin**, which adds it.
4. Read the status line for the result.

> **Permissions:** Only **Admin** and **lead** roles can change these lists. Everyone can read them.

---

## 🏭 Buildings

The plant's buildings. A work center and a computer both name one, so renaming a building updates every row that named it.

1. Choose **Edit** beside a building to rename it.
2. To add one, type the name in **Building name**, choose **Save**, or choose **New** to start an empty row.

> **Permissions:** Only the roles that maintain buildings can change them.

---

## 🚫 Ignored Infor Visual Locations

Locations left out of inventory lists and totals — for example `WC`, `NCM`, `V-WC`, `NCM-VITS`, `SHIP`.

* The **Ignored locations** list shows the codes; **Remove** deletes one.
* Type a new code in **Add location code (for example WC)** and choose **Add**.

> **Permissions:** Everyone can read the list; changing it is limited to the **IT team**.

---

## ⏱️ How long a sign-in lasts

How long a person stays signed in on one computer, in minutes. A change applies to the next sign-in, not to a session already running.

1. Type the minutes in **Session length (minutes)** — `15` to `1440`, in steps of `15`.
2. Choose **Save session length**.
   > **Expected:** The status line confirms the save.

> **Permissions:** Changing this is limited to the **IT team**.

---

## ⏳ Max Allotted Time

How long each item has before a request for it is considered overdue, beside the average its completed requests have actually taken.

| Column | What it shows |
| :--- | :--- |
| **Item** | The item the minutes apply to. |
| **Configured minutes** | The minutes currently set, and the box to change them (`1` to `1440`, steps of `5`). |
| **Observed average** | How long that item's completed requests have actually taken, or **`No completed requests yet`**. |

> **Permissions & errors:** **Plant Manager** and above can edit; everyone else can view. If the values cannot be read, the section says so rather than showing zeroes.

The **Configured minutes** cell also says where its number came from: **configured** for a figure somebody set,
and **default** for the standard one applied when the item configures none. Rows save one at a time; a refused
save names the item and the reason.

---

## 🔗 Linked Non-Inventoried Items

Links one non-inventoried dunnage part to the parts that should come with it in **Work Center Setup**. When a
setup tech adds the chosen part, every part linked to it is added to the job as well. The link is one way and
only one hop: adding a linked part on its own does not add the part that links to it, and a part linked to a
linked part is not followed.

1. Under **1. Choose the dunnage part**, type a part's number, name or category (for example `Short Gaylords` or `skids`) in **Dunnage part** and choose it from the list.
   > **Expected:** The part becomes the source; its part number fills the box, the parts that can be linked appear on the left with a counter of how many are linked, and the parts already linked to it appear as cards on the right.
2. Under **2. Tick the parts that come with it**, type in the search box above the table to narrow it; the search reads the part's name, its part number and its category (typing `skids` lists every part in the skids category). Each row has a box, the part's waitlist name and its category; a linked row is highlighted in blue.
   * Tick a box to link that part to the source: the link is saved at once and the part's card appears on the right.
   * Clear a box to remove that link.
3. **Linked to …** — each linked part has a card with its name and category and a trash-can button that removes the link.
4. The footer at the bottom states the relationship in a sentence: which parts are added with the chosen part when it is added in Setup.

> **Permissions:** Leads and above can change links — Setup Lead, Production Lead, Material Handler Lead, Plant Manager, the IT team and Developer. Everyone else does not see the panel.

> **Notes:** Only dunnage parts marked as waitlist items (the ones with a waitlist name) are listed. The linked
> part is pulled in as an ordinary dunnage item for the pair: it stays when the source is removed and is
> removed by hand.

---

## 🔗 What each setting changes elsewhere

| Setting | Where you see its effect |
| :--- | :--- |
| **Local Work Centers** | The work-center cards in **Raising a request**, the **Work Center Setup** cards, and the **Local Work Centers** switch on the waitlist. |
| **Buildings** | The building selector in the header, the heading **Waitlist for "…"**, and the building each work center and computer names. |
| **Ignored Infor Visual Locations** | The inventory lists and totals on a request's page, which leave those locations out. |
| **How long a sign-in lasts** | When a person is asked to sign in again. |
| **Max Allotted Time** | The time ring and the **Overdue** status on every request for that item; new requests use the new figure. |
| **Linked Non-Inventoried Items** | **Current Dunnage** in **Work Center Setup**: picking the source part, or the notes scan adding it, also adds the parts linked to it. |

## ⚠️ Messages you may see

| Message | What it means |
| :--- | :--- |
| **`The session length was saved, and applies to the next sign-in.`** | Saved; the running session keeps its old length. |
| **`The session length could not be saved, so the previous value is still in force.`** | Nothing changed; try again. |
| **`The session length can only be changed by an account authorised to change it. Nothing was saved.`** | Your role cannot change it. |
| **`The plant-wide list of ignored locations can only be changed by an account authorised to edit it. Nothing was saved.`** | Changing the list belongs to the IT team. |
| **`The allotted minutes could not be read from the store, so nothing is shown. Retry once the store is reachable.`** | The table is empty because the read failed. |
| **`No items are configured yet.`** | There is nothing to set minutes for. |
| **`Unable to save '{item}': {reason}`** | That one row was refused; the reason follows it. |

---

> **Written from:** `Module_Settings/Views/OperationsSettingsPage.xaml`, `Module_Settings/ViewModels/SettingsViewModel.cs`, and the `Settings_*` resource entries.
