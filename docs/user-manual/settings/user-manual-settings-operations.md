# Operations settings

> **Overview.** The **Operations** settings are the ones a lead changes for the floor: which work centers this computer shows, the plant's buildings, which dunnage types are visible, locations left out of stock totals, how long a sign-in lasts, and how many minutes each item is allowed.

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

## 📦 Dunnage Type Visibility

Chooses which MTM Receiving Application dunnage types are visible in this application.

* **Shown Dunnage Types** — Each card has **Hide**.
* **Hidden Dunnage Types** — Each card has **Show**.

> **Permissions:** The same roles that maintain local work centers change this.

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

## 🔗 What each setting changes elsewhere

| Setting | Where you see its effect |
| :--- | :--- |
| **Local Work Centers** | The work-center cards in **Raising a request**, the **Work Center Setup** cards, and the **Local Work Centers** switch on the waitlist. |
| **Buildings** | The building selector in the header, the heading **Waitlist for "…"**, and the building each work center and computer names. |
| **Dunnage Type Visibility** | The dunnage types offered in the request and setup flows. |
| **Ignored Infor Visual Locations** | The inventory lists and totals on a request's page, which leave those locations out. |
| **How long a sign-in lasts** | When a person is asked to sign in again. |
| **Max Allotted Time** | The time ring and the **Overdue** status on every request for that item; new requests use the new figure. |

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
