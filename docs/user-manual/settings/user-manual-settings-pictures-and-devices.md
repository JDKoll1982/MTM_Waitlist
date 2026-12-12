# Pictures, devices, diagnostics and part pictures

> **Overview.** This guide covers the settings that keep the application's pictures, the computers that may run it, and the support information it records. All of these are reached from **Settings**.

---

## 🖼️ Pictures

**Pictures** says which pictures the application shows, where they are kept, and the copies on this computer. The **Search settings** box filters the sections.

### Pictures the app shows

| Row | Action | What it changes |
| :--- | :--- | :--- |
| **Item pictures** | **Manage items** | Which picture each item shows, and what it shows when it has none. |
| **Work center pictures** | **Manage work centers** | The same for work centers. |
| **Part pictures** | **Open part pictures** | Opens the part picture page (below). |

Each manager lists its rows in groups. For each row you can:

* Read whether the picture is **Inherited** (taken from its parent type);
* Type a **Custom image path**, or use **Browse**;
* Choose **Reset** to go back to the inherited picture;
* Use the **Search** box, and the **Custom only** switch, to find a row.

> **Notes:**
> * A row whose custom image file is missing says so in a warning line.
> * **Reset all** clears every custom picture after asking you to confirm.

### Where the picture files are kept

These are the values every computer reads. Each row is a label, an explanation, a box, and **Browse…** where you are allowed to browse.

| Setting | Meaning |
| :--- | :--- |
| **Picture folder** | The folder every picture sits under. |
| **Dunnage picture root** | Where the dunnage pictures live, one folder per type and part. |
| **Hopper picture folder** | One file per size — Small, Medium, Large — as `.png`, `.jpg`, or `.jpeg`. A relative path is read under the picture folder. |
| **Lugger picture folder** | One file per lugger, named `Lugger01` to `Lugger99`. |
| **No picture image** | Drawn wherever an item, work center, or lugger has no picture of its own. |
| **Keep a replaced picture for (days)** | How long a replaced picture is kept before cleanup. |

Choose **Save storage settings** when you are done.

> **Rule:** A folder is needed in both folder boxes; the days value must be at least `1`.

### Copies on this computer

Pictures are copied to this computer when the application starts, so the waitlist reads them from local disk. Changed pictures are copied again and deleted ones are removed.

* **Cache pictures on this computer** — Switches the copy on or off.
* **Cache folder** — Where the copies are kept. **Browse…** picks another folder; **Save** records it.
* **Copy pictures now** (the **Copy now** button) — Copies them immediately.

---

## 💻 Devices

**Devices** is the registry of the computers that may run **MTM Waitlist** and what each is called on the floor.

1. Choose **Add** to register a computer, or select one and choose **Edit**.
2. In the computer dialog, fill in:
   * **Display Name** — what the computer is called on the floor (for example **John's Computer**);
   * **Computer Name** — the machine's own name (for example **johnspc**);
   * **MAC Address** — for example `00-11-22-33-44-55`;
   * **Location (optional)** — a line describing where it stands;
   * **Active** — whether the computer may run the application.
3. Choose the dialog's save action.
   > **Expected:** The computer appears in **Registered Computers**. A value the store refuses is explained in
   > the dialog and nothing is saved.

Each entry shows its **display name**, computer name, and MAC address. **Delete** removes a computer from the list; it is not offered for the computer you are using.

> **Permissions:** Only **Admin** and **Developer** roles can change this list.

---

## 🛠️ Diagnostics

**Diagnostics** holds the developer log, how much of it is kept, and the button that rebuilds the saved Infor Visual data.

* **Developer log** — The log panel, shown only to roles that may open it.
* **Keep entries at this level and above** — Choose a level and **Save log level**. The note explains that this applies to every computer and changes what is recorded from now on; recording is never switched off.
* **Refresh cached data** — Asks the service to rebuild the saved Infor Visual copy. **Plant Manager** and above only. A computer that is not pointed at the service is told so rather than failing.

---

## 📷 Part pictures

**Part pictures** finds a part and sets the picture that part shows.

1. In **Find one part**, choose the **System** (**Visual** or **WIP**), type the part number in **Part number**, and choose **Find part**.
2. The **Current part** card appears with the current picture, the part number, where it is stored, and **`This part has no picture yet.`** when there is none.
3. Choose **Set picture** (or **Replace picture**) and pick the file.
   > **Expected:** The picture is saved and **`Picture saved.`** confirms it.

### Additional information on this page

* **Change record** — What has been changed for this part, for example **`First picture set`** or **`Replaced`**, or **`Nothing has been changed for this part yet.`**
* **Parts with no picture** — Every part without one, with **Export list** writing a spreadsheet of the parts, their system, their folder, and where the picture would be stored.

> **Rules:** A part number must be typed before setting a picture, must be shorter than the store's limit, and its file name must not already belong to another part.

## ⚠️ Messages you may see

| Message | Where | What it means |
| :--- | :--- | :--- |
| **`Storage settings saved.`** | Pictures | The folders were written for every computer. |
| **`A folder is needed in both boxes before this can be saved.`** | Pictures | Fill in the picture folder and the other folder it asks for. |
| **`Keep a replaced picture for at least one day.`** | Pictures | Raise the days value to 1 or more. |
| **`This computer is configured with {…}, which is not what the other computers read. The value above is the one that is used.`** | Pictures | This computer's own copy disagreed; the plant value shown above is in force. |
| **`Storage settings saved. That image was not found, so the built-in no-picture image is drawn.`** | Pictures | The path saved, but the file is missing; place the file there or choose another. |
| **`The storage settings could not be read from the store.`** | Pictures | The section cannot show the plant values; tell IT. |
| **`Saved for every computer. Entries are kept at the level you chose and above.`** | Diagnostics | The log level changed for the whole plant. |
| **`Your role may not change what the log store keeps.`** | Diagnostics | A higher role has to change it. |
| **`Choose one of the levels in the list.`** | Diagnostics | The level box holds something that is not a level. |
| **`Unable to save that level.`** / **`Unable to save those settings.`** | Diagnostics / Pictures | The store refused; nothing changed. |
| **`Type a part number before setting a picture.`** | Part pictures | The part number box is empty. |
| **`Another part already uses that file name: {…}`** | Part pictures | Choose a different file name for the picture. |
| **`That part number is longer than the {…} characters the store allows.`** | Part pictures | Shorten the part number. |
| **`The picture store could not be read…`** | Part pictures | Try again; tell IT if it persists. |

---

> **Written from:** `Module_Settings/Views/PicturesSettingsPage.xaml`, `DevicesSettingsPage.xaml`, `DiagnosticsSettingsPage.xaml`, `PartPictureManagerPage.xaml`, `ImageOverrideEditorControl.xaml`, the matching view models, and the `Settings_*` resource entries.
