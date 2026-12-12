# General settings, Administration and the lugger arrangement

> **Overview.** The **Settings** hub groups everything by who may change it: **General**, **Operations**, **Pictures**, **Devices**, **Diagnostics**, and **Administration**. Its search box filters the list by name. This guide covers the three groups that are not in the other settings guides: General, Administration, and the lugger arrangement behind it.

---

## ⚙️ General

**General** holds the things a person changes for themselves: how the application looks, whether a click enlarges a picture, and whether new-request alerts appear. It also says which version is running.

### 🎨 App Theme

Choose **Light**, **Dark**, or **Default**. **Default** follows the Windows setting. The current choice is named above the buttons (**Theme**), and changing it changes the application immediately — no restart.

### 🔍 Enlarge pictures

**Enlarge pictures on click** (on or off) decides whether clicking a picture opens it larger. It is on by default; turning it off leaves the pictures in place.

### 🔔 New Request Alerts

**Get notified when a new waitlist request is submitted for your work center.** The switch is **On** or **Off**.

> **Note:** Where the installation cannot deliver Windows notifications, the switch is unavailable and the page says so: **`This installation cannot deliver new-request notifications, so the alert setting is unavailable here.`**

### ℹ️ About

**About MTM Waitlist** shows the application's **App Version** and a one-line description of what it does.

---

## 🛡️ Administration

**Administration** is **Manage people and what they may do.** It holds three entries:

| Entry | What it opens |
| :--- | :--- |
| **Users** | **Find a person and open their account.** See [Users and permissions](user-manual-settings-users-and-permissions.md). |
| **Permissions** | **Change what one person may do, and see who holds a feature.** |
| **Lugger arrangement** | Manage the luggers and the scrap types each one takes. |

> **Note:** An entry your role cannot use is not shown.

---

## 🚛 Lugger arrangement

The **Lugger arrangement** page lists every lugger and what it is set to take. Each card shows the lugger's picture, its **name**, a status badge, the scrap types it takes, and the actions available to you.

### What the actions do

| Action | What it does |
| :--- | :--- |
| **Add lugger** | Creates a lugger, with a **Lugger name**. |
| **Rename** | Changes a lugger's name. |
| **Set status** | Changes whether the lugger is in use. A lugger set to **Do Not Use** needs a **Reason** — **`A reason is required when a lugger is set to Do Not Use.`** |
| **Assign scrap type** / **Unassign** | Chooses which scrap type a lugger takes, or takes it off. |
| **Make dump point** | Makes this lugger the dump point for the arrangement. |
| **Remove** | Removes the lugger. |
| **Try again** | Re-reads the arrangement after a failure. |

### What the messages mean

| Message | What to do |
| :--- | :--- |
| **`The lugger arrangement could not be read. Try again.`** | Check the plant database, then **Try again**. |
| **`That change could not be saved. The arrangement still shows what the store holds. Try the change again.`** | Nothing was changed; try the same change again. |
| **`That change was refused. Review the name and the reason, then try again.`** | A name was empty or already used, or a status change had no reason. |
| **`This change could not be saved because the waitlist store is missing part of the lugger arrangement. The database needs updating before the arrangement can be changed.`** | Tell IT; the database needs updating first. |

### What people see when the arrangement changes

Every change to the arrangement is announced on the waitlist in an information bar above the list, in plain words — for example:

* **`{lugger} was added.`**
* **`{lugger} was renamed to {name}.`**
* **`{lugger} changed from {old} to {new} for {scrap type}.`**
* **`{lugger} now takes {scrap type}.`**
* **`The dump point for {scrap type} moved from {old lugger} to {new lugger}.`**

> **Note:** Each bar can be closed after it has been read.

---

> **Written from:** `Module_Settings/Views/SettingsPage.xaml`, `GeneralSettingsPage.xaml`, `AdministrationSettingsPage.xaml`, `LuggerArrangementPage.xaml`, `LuggerEditorDialog.xaml`, `LuggerNameDialog.xaml`, `MTM_Waitlist.Settings/Administration/ViewModels/LuggerArrangementViewModel.cs`, and the `Settings_*`, `Administration_*` and `Lugger_*` resource entries.
