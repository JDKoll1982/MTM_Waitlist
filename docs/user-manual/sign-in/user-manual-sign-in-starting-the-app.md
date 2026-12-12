# Starting the application and signing in

> **Overview.** This guide covers everything between opening **MTM Waitlist** and reaching the waitlist: the launch screen, signing in, setting up a computer, and what to do when the launch stops.

---

## ✅ Before you start

* **Credentials:** Know your **user name** or your **four-digit employee number**, and your **PIN**.
* **First-time users:** If this is your first time, a lead or IT gives you a **temporary PIN**; you choose your own the first time you sign in.
* **Connection check:** The application checks your account and this computer's registration in the plant database. If that database cannot be reached, the launch says so rather than letting you in.

---

## 🚀 Open the application

1. Open **MTM Waitlist**.
2. The launch screen appears with the company mark, the application name and version, a status line naming what it is doing, a progress bar, and a percentage.
   > **Expected:** The launch moves on by itself. Its **Close** button, or the window's close box, stops the launch and ends the application.

---

## 🔐 Sign in

1. On the **Sign in** screen, type your user name, or your four-digit employee number, in **User name or employee number**.
   > **Expected:** **Continue** becomes available once something is typed.
2. Choose **Continue**, or press `Enter`.
   > **Expected:** The PIN stage appears, and the cursor is already in the PIN box.
3. Type your PIN in **PIN**, then choose **Sign in**, or press `Enter`.
   > **Expected:** The launch carries on and the waitlist opens.

### If your name is offered on the right

The **Signed in here before** column lists people who have signed in on this computer, most recent first. Choosing a person fills in their user name only — the PIN is still required. That is why the PIN box is where the cursor lands.

### What the messages mean

| Message | What to do |
| :--- | :--- |
| **`Type your user name.`** | The user name box is empty. |
| **`Now type your PIN.`** | The PIN box is empty. |
| **`Type your user name and your PIN.`** | One of the two is missing. |
| **`That user name and PIN do not match an account. Check both and try again.`** | Check both, then try again. |
| **`This account's temporary PIN has been refused five times, so it is refused until a new PIN is set. Ask your lead or the IT Department to issue a new temporary PIN.`** | Ask a lead or IT for a new temporary PIN. |
| **`The store could not be reached, so the sign-in could not be confirmed. Try again shortly.`** | Wait a moment and try again. If it persists, tell IT. |
| **`Who signed in here before could not be read. Type your user name. Your PIN is still required.`** | The list is unavailable; signing in still works when you type your user name. |

> **Note:** A refusal is shown in a strip of its own at the bottom of the screen, so it never covers the boxes you are typing in.

### What happens after you sign in

Signing in is the first step of the launch, not the last. After your PIN is accepted, the launch screen
comes back and the application still checks, in order:

* the **roles** your account holds,
* your **credential** itself,
* whether your **session** can begin, and
* whether **this computer** is set up and allowed to run the application.

Only when all of them pass does the waitlist open. If one of them fails, the application says which one and
offers what can be done about it, rather than opening a page you would not be allowed to use.

### How long you stay signed in

A session lasts for the length set on this computer (Settings → Operations → **How long a sign-in lasts**).
A change to that length applies to the next sign-in, not to the session already running.

---

## 🆕 Special sign-in situations

### First sign-in: you are not set up for the waitlist yet

If the plant system knows you but the waitlist has no account for you, the form is replaced by a set-up panel.

1. Check the **Employee number** and the name taken from the plant system, and correct the first and last name if they are wrong.
2. Choose a PIN in **Choose a PIN**, then type it again in **Type the PIN again**.
3. Choose **Create my account**.
   > **Expected:** Your account is created and the sign-in carries on. Your account starts at the lowest level; ask IT for more if your job needs it.
4. Choose **Back** to return to the sign-in form instead.

### You signed in with a temporary PIN

When a temporary PIN is accepted, the **Choose a new PIN** stage appears before anything else.

1. Type your new PIN in **New PIN**, then again in **Type the new PIN again**.
2. Choose **Set the new PIN**.
   > **Expected:** The launch carries on.

> **PIN rule:** The new PIN must be at least four characters, and both boxes must match.

---

## 🛠️ Computer & connection setup (IT / Developers)

### This computer has not been set up yet

A computer that has never been registered shows **Set up this computer**. It needs a person with **Developer** or **IT Department** authority.

1. Sign in with the Developer or IT Department user name and PIN, then choose **Sign in and unlock setup**.
   > **Expected:** The registration form appears.
2. Fill in **This computer's name**, **Where this computer stands**, and **Building this workstation belongs to**.
3. Choose **Save this computer**.
   > **Expected:** The computer is registered and the launch carries on.

> **Note:** Closing this window, pressing `Escape`, or giving up the sign-in ends the launch and closes the application; it says which of those happened.

### This computer has no connection details yet

A computer that has not been pointed at the plant records shows **Connect this computer**.

1. In **Records store**, fill in the **Host**, **Port**, **User name**, and **Password**.
2. If this computer does not use Infor Visual, tick **This computer does not use Infor Visual**. Otherwise fill in the Infor Visual **Host**, **Database**, **User name**, and **Password**.
3. Choose **Check and continue**.
   > **Expected:** The connection is checked. A problem is stated beside the form.

---

## ⚠️ The launch stopped

If the launch cannot carry on, **The launch stopped** appears. It names what stopped the launch and offers the actions that could remove it.

| Action | What it does |
| :--- | :--- |
| **Try again** | Runs the launch again, when trying again could work. |
| **Restore defaults** | Resets this computer's own settings — its name, where it stands, or a setting it could not read — after asking you to confirm with **Restore**. |
| **Close** | Ends the application. |

---

## 🚪 Signing out & leaving

### Signing out

1. In the title bar, choose the person badge showing your name.
2. Choose **Sign out**.
   > **Expected:** The application returns to the sign-in screen for the next person.

If signing out cannot be completed, a **Sign out** dialog states why.

### Leaving before you sign in

The window's close box stops the launch and ends the application, and says so on the screen first. Nothing is left signed in.

---

> **Written from:** `Module_Startup/Views/SplashPage.xaml`, `SignInPage.xaml`, `SetUpPanel.xaml`, `MachineSetupPage.xaml`, `ConnectionSetupPage.xaml`, `BlockedStatePage.xaml`, and the matching view models and `Strings/en-us/Resources.resw` entries (`Startup_*`).
