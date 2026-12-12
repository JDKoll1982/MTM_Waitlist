# Users and permissions

> **Overview.** This guide covers the **Users** list, adding and editing a person, and the **Permissions** page where a role and a person's own permissions are set. Both pages live under **Settings**.

---

## 👥 Users

**Users** lists everyone in the store, including people who are switched off. The title counts them — for example **`12 people`**. **Back to Settings** returns to the hub.

### 🔍 Find a person

* Type in **Search** — it searches the sign-in name, name, employee number, and role.
* Choose a role in **Role** to narrow the list; the first option is **Every role**.
* When a filter is on, the page says **`A filter is applied, so some people are hidden.`** and offers **Show everyone**.

### 📋 Read the list

The columns are **Name**, **Sign-in name**, **Employee number**, **Role**, and **Active**. Choose a column heading to sort by it. A person's status reads **Active** or **Switched off**.

Use the footer to page through a long list: choose **Rows per page**, read **`1–20 of 96 people`** and **`Page 1 of 5`**, and use **Previous** and **Next**.

> **Notes:**
> * Opening a person's name opens their own page (see below).
> * If nobody matches, the page says **`Nobody matches your filter.`**; if there are no people at all, **`There are no people to show.`**; if the store cannot be read, it says so and offers **Try again** — nobody is hidden in that case.

### ➕ Add a person

1. Choose **Add a person**.
2. Fill in **Sign-in name**, **First name**, **Last name**, **Employee number**, and **Role**.
3. Choose **Save**.
   > **Expected:** The person is created and appears in the list.

> **Rules:** The employee number is exactly four digits, a sign-in name must not already be taken, and a first name, last name, and sign-in name are each at most `128` characters. You cannot give somebody a role above your own.

#### When the save is refused

| Message | What it means |
| :--- | :--- |
| **`Saved.`** | The change was written. |
| **`Check the details you entered and try again.`** | One of the fields is not acceptable. |
| **`Fill in every name field.`** | A name field is empty. |
| **`That sign-in name is already taken. Choose another one.`** | Pick a different sign-in name. |
| **`An employee number is exactly four digits.`** | Correct the employee number. |
| **`A sign-in name, a first name and a last name are each 128 characters at most.`** | Shorten the name. |
| **`You cannot give somebody a role above your own.`** | Choose a role at or below your own. |
| **`That person's role is above your own, so their account cannot be changed.`** | Their page is read-only to you. |
| **`That role is no longer in the role catalogue. Choose another one.`** | The role list changed; pick a current role. |
| **`The user store could not be reached. Your work has been kept. Try again.`** | Nothing was lost; try again when the store answers. |
| **`Saved. Hand the sign-in details over now: this PIN is shown once.`** | A new person or a reset produced a temporary PIN — hand it over. |

### ✏️ Edit a person

1. Choose the person's name.
2. Change what you need — **Sign-in name**, **First name**, **Last name**, **Employee number**, **Role**, and **Active**.
3. Choose **Save**.
   > **Expected:** The change is saved. **Discard changes** puts the fields back while there are unsaved changes.

The page also offers:

| Action | What it does |
| :--- | :--- |
| **Reset password** | Issues a temporary PIN for the person. It opens the PIN window so you can hand the PIN over. |
| **Deactivate** | Switches the account off. A switched-off person cannot sign in. |
| **Reactivate** | Switches the account back on. |

> **Restrictions:** You cannot deactivate or reset the account you are signed in as, and you cannot change a person whose role is above your own — the page shows it read-only and says why. If a person's record is missing, the page says so.

### 🔑 Hand over a temporary PIN

Resetting a password opens a window that shows the PIN once:

* **`Hand this over to the person now and do not keep a copy. They must set their own PIN at first sign-in.`**
* It shows **For**, **Sign-in name**, **Temporary PIN**, **Issued**, and **Issued by**.
* **`A second reset replaces this PIN, and this one stops working.`**
* **Print** prints it. The window has no ordinary close button: close it only after you have handed the PIN over.

---

## 🛡️ Permissions

**Permissions** has one card for each area of the application. People are the rows; each permission in that area is a column. The full list of roles and what each permission allows is in [Reference: roles and permissions](../reference/user-manual-reference-roles-and-permissions.md).

The legend at the top explains the marks:

| Mark | Meaning |
| :--- | :--- |
| **A filled square** | Allowed, and set for this person. |
| **A circle** | Allowed, and inherited from the person's role. |
| **A dot** | Changed, but not saved yet. |

### 📊 Read the matrix

Each area card — **Requests**, **Cache**, **Settings**, **Setup**, **Administration** — names its permissions across the top. Each row is one person: name, sign-in name, role, how many changes are waiting, and any reason the row cannot be changed.

### ⚙️ Change a permission

1. Choose a cell to switch it between allowed and not allowed.
   > **Expected:** A dot marks the change as not saved yet.
2. Repeat for every change.
3. Choose **Save changes** for that person.
   > **Expected:** A **Check what changes** dialog lists the changes; confirm to save or **Do not save** to go back.

### Rules you will see

* A person whose role is above your own can be read but not changed — **`This person's role is above your own, so you can read their permissions but not change them.`**
* The permission that opens this page cannot be changed here.
* **Undo** reverses unsaved changes. If a value was also changed by somebody else, the page asks whether to **Restore** it or **Keep moved value**.
* **`Nothing has changed yet.`** means there is nothing to save.

> **Notes:**
> * Below the matrix, **Who holds this** shows which people hold a chosen permission.
> * If you do not hold the permission to manage people, the page opens read-only and says so.

---

> **Written from:** `Module_Settings/Views/UserManagementPage.xaml`, `CreateUserPage.xaml`, `EditUserPage.xaml`, `PermissionsPage.xaml`, `PinRevealDialog.xaml`, the matching view models, and the `UserManagement_*`, `CreateUser_*`, `EditUser_*`, `Permissions_*` and `PinReveal_*` resource entries.
