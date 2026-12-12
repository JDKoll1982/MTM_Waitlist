# MTM Waitlist — User Manual

> **Start here.** Each guide below covers one part of the application and is written for the people who use it on the shop floor, not for developers. The guides describe the screens as they appear today, using the application's own words.

---

## 📋 What the application is for

**MTM Waitlist** is the shop-floor application that holds the material-handling requests raised at a work center:

1. **Operators** raise a request when they need a part, die, dunnage, component, or hopper for their work center.
2. **Material handlers** see the request on the waitlist, accept it, work it, and complete it.
3. **Leads and administrators** set up work centers and configure the settings the floor depends on.

### Core tasks at a glance

| Job | Where it happens |
| :--- | :--- |
| **Sign in, or sign out** | The sign-in stage when the application starts, and the person badge in the title bar |
| **Raise a request** | The green **+** button on the waitlist |
| **Handle a request** | The waitlist list and a request's details |
| **Set up a work center, or change settings** | The navigation pane, and the **Settings** entry at its foot |

---

## 🔄 How the application gets its information

* **The application's own records are always live.**  
  The waitlist, people, settings, work centers, and setup history are read from the plant's database every time. Nothing on those screens is a demonstration copy.
* **Part and stock information comes from Infor Visual.**  
  When that system cannot be reached, the application shows the most recent saved copy and says so: a **`Cached data in use`** notice appears at the foot of the window with the age of the saved copy, and it clears by itself when Infor Visual answers again. A part whose stock came from the saved copy is labelled in its own stock window.
* **A screen that cannot read something says so.**  
  It names what failed and offers **Try again** rather than showing rows that are not real.

---

## 📚 User guides

| Guide | Read it when… |
| :--- | :--- |
| [Starting the application and signing in](sign-in/user-manual-sign-in-starting-the-app.md) | Nobody is signed in, the application asks to set up this computer, or the launch stopped |
| [Finding and handling requests on the waitlist](waitlist/user-manual-waitlist-finding-and-handling-requests.md) | You want to look at requests, accept one, give one back, complete or cancel one, filter or sort the list, or sign out |
| [A request's details, messages and part stock](waitlist/user-manual-waitlist-request-details-and-stock.md) | You want to read a request in full, send a message about it, read its history, or see where a part is stored |
| [Raising a request](new-request/user-manual-new-request-raising-a-request.md) | You need to ask for a part, die, dunnage, component, hopper, coil or other item for a job |
| [Raising a generic request](generic-request/user-manual-generic-request-raising-a-generic-request.md) | The work center is a generic one, or the request is for something outside a job's own list |
| [Setting up a work center](work-center-setup/user-manual-work-center-setup-pairing-dunnage.md) | A setup lead has to record what a part and operation are paired with, and their scrap type |
| [General settings, Administration and the lugger arrangement](settings/user-manual-settings-general-and-administration.md) | You are changing the theme, alerts or picture-click behaviour, opening the Administration entries, or managing luggers |
| [Operations settings](settings/user-manual-settings-operations.md) | You are a lead or administrator changing work centers, buildings, dunnage visibility, locations, session length or allotted minutes |
| [Users and permissions](settings/user-manual-settings-users-and-permissions.md) | You are adding a person, changing someone's role, or changing what a role may do |
| [Pictures, devices, diagnostics and part pictures](settings/user-manual-settings-pictures-and-devices.md) | You are changing pictures, registering a computer, or looking at diagnostics |
| [Reference: roles and permissions](reference/user-manual-reference-roles-and-permissions.md) | You need the full list of roles and what each permission allows |

---

## 📖 Words this manual uses

| Term | What it means here |
| :--- | :--- |
| **Work center** | Where the request is raised. The floor's own name for the station, such as a press or a work table. |
| **Local work centers** | The work centers the application shows for this computer, chosen in Settings. |
| **Request** | One line on the waitlist: what is needed, for which work center, and by whom. |
| **Item** | The kind of thing a request asks for — a part, a die, dunnage, a component, a hopper, a scrap type. |
| **Part** | The numbered material the shop tracks, with stock held at locations. |
| **Handler** | The material handler who accepted the request and is working it. |
| **Setup pair** | A part and operation, together with the dunnage assigned to that pair and the one scrap type saved beside it. |
| **Cached data** | A saved copy from Infor Visual, shown only while Infor Visual cannot be reached. It is labelled wherever it appears. |

---

## ⚠️ Common messages and what to do

| Message | What it means | What to do |
| :--- | :--- | :--- |
| **`Cached data in use`** | Infor Visual cannot be reached; part and stock information is a saved copy. | Carry on. The notice clears by itself when Infor Visual answers. |
| **`Database unavailable`** | The plant database cannot be reached. | Choose **Try again**. If it still fails, tell IT. |
| **`That user name and PIN do not match an account. Check both and try again.`** | The sign-in was refused. | Type both again. After repeated refusals a temporary PIN is locked — ask a lead or IT for a new one. |
| **`No Requests Right Now`** | The list is empty for the current filter and building. | Turn the filter off, choose another building, or add the first request. |

---

## ℹ️ Not covered yet

* **Screenshots:** These guides describe the screens and the words on them without embedded images.
* **Background services:** The internal service that keeps the saved Infor Visual copy up to date and the database deployment tool are for IT staff and are documented separately.

> **Note for maintainers:** Each guide ends with the screens it was written from, so a later edit can be checked against the application.
