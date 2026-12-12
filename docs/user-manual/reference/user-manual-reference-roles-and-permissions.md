# Reference: roles and permissions

> **Overview.** This reference lists the roles the application offers and what each permission allows. It is the detail behind the **Permissions** page; the steps for changing a person's permissions are in [Users and permissions](../settings/user-manual-settings-users-and-permissions.md).

---

## 👤 Roles

A person has **exactly one role**. The roles are:

* **Developer**
* **IT Department**
* **Plant Manager**
* **Production Lead**
* **Setup Lead**
* **Material Handler Lead**
* **Material Handler**
* **Production**
* **Setup**

> **Note:** A role carries a set of permissions. The **Permissions** page shows a permission that comes from the role as a **circle**, and one set for the person as a **filled square**. What each role starts with is held in the store, so read the matrix rather than assuming it.

---

## 🛡️ Permission areas and what they allow

The **Permissions** page has one card per area, in this order:

### 📋 Requests

| Permission | What it allows |
| :--- | :--- |
| **Handle requests** | Accept, complete, and give back a request. |

### 🔄 Cache

| Permission | What it allows |
| :--- | :--- |
| **Refresh the cache through the service** | Call the service host's cache-refresh API. |

### ⚙️ Settings

| Permission | What it allows |
| :--- | :--- |
| **Hot work centres** | Manage the Local work centres shown for this computer. |
| **Buildings** | Add a building to the plant's list, or rename one that exists. |
| **Ignored locations** | Manage the locations ignored in inventory lists. |
| **Edit ignored locations** | Change the plant-wide list of locations to hide. Everyone may still read it. |
| **Session length** | Change how long a sign-in lasts. |
| **Allowed minutes per item** | Change how many minutes each item is allowed. |
| **Part pictures** | Manage the pictures shown for a part. |
| **Storage paths** | Change where the application keeps its pictures and its key files. |
| **Defect types** | Manage the defect-type catalogue. |
| **Computer registry** | Manage the registered computers. |
| **Machine configuration** | Set up this machine and save its configuration. |
| **Developer log panel** | Read the application's log entries in Settings. |
| **Pull a cache refresh** | Ask for a cache refresh from the Settings screen. |
| **Lugger arrangement** | Manage the luggers and the scrap types each one takes. |

### 🔧 Setup

| Permission | What it allows |
| :--- | :--- |
| **Work-centre setup** | Set up a work centre. |
| **Quick Add dunnage** | Add dunnage types and parts without leaving the setup workflow. |

### 🔐 Administration

| Permission | What it allows |
| :--- | :--- |
| **Manage people** | Open the user list, and create, correct, or switch off a person. |
| **Reset a PIN** | Issue a new temporary PIN for a person. |
| **Manage permissions** | Open the permissions page and change what one person may do. |

---

## 🚫 Rules that are not permissions

Some rules apply whoever you are:

* You cannot deactivate the account you are signed in as.
* You cannot reset the PIN of the account you are signed in as.
* You cannot give somebody a role above your own, and you cannot change a person whose role is above your own — their row is read-only, with the reason stated.
* The **Manage permissions** permission cannot be removed from yourself on this page; the cell says it cannot be changed here because it is the permission that opens the page.

---

## 📍 Where the application asks for them

| Permission | Screens and actions that use it |
| :--- | :--- |
| **Handle requests** | The **Accept**, **Give back**, and **Complete** buttons on a waitlist card |
| **Work-centre setup** | **New Work Center** and saving a setup |
| **Quick Add dunnage** | Adding dunnage types and parts from inside the setup workflow. The permission is in the catalogue; whether a screen offers the action depends on the setup build in use |
| **Manage people**, **Reset a PIN**, **Manage permissions** | The **Administration** entries and the person's page |
| **Part pictures**, **Storage paths** | The **Pictures** page and the part picture page |
| **Computer registry** | **Devices** |
| **Developer log panel**, **Pull a cache refresh** | **Diagnostics** |

---

> **Written from:** `Strings/en-us/Resources.resw` (`Role_*`, `Permission_*`), `Module_Settings/Views/PermissionsPage.xaml`, `EditUserPage.xaml`, the matching view models, and the permission keys used by the feature screens.
