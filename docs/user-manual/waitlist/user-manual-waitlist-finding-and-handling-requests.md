# Finding and handling requests on the waitlist

> **Overview.** The waitlist is the list of requests raised at the work centers you can see. This guide covers finding a request, changing what the list shows, and the actions on a request card.

---

## 🖥️ The window at a glance

* **Title bar** — The application name, a **Search requests** box, and the building and person controls.
* **Navigation pane** — **Waitlist** and **Work Center Setup**, plus **Settings** at the foot.
* **Header** — The list heading, the local-work-centers switch, **Sort by**, the building selector, and your own badge.
* **List** — One card per request.
* **Foot of the window** — A **`Cached data in use`** notice while Infor Visual is unreachable, or a **`Database unavailable`** bar with **Try again**.

---

## 🔍 Find a request

1. Choose the building the requests belong to, using the building button in the header.
   > **Expected:** The heading reads **`Waitlist for "…"`** for that building, and the list reloads.
2. Type in **Search requests** in the title bar.
   > **Expected:** Suggestions appear from the current list as you type. Choosing one fills the box; pressing `Enter` opens the matching request. A search matches a request's title, status, requester, work center, or any of its field values.

---

## 🎛️ Filter & sort the list

### Show only this computer's work centers

* The **Local Work Centers** switch beside the heading limits the list to this computer's own work centers. When it is off, the label reads **All Requests**.
* Changing it reloads the list. The switch works with the keyboard like any other control.

### Change the order of the list

1. Choose **Sort by**.
2. Choose one of **Most urgent**, **Longest waiting**, **Press**, **Requested by**, or **Status**.
   > **Expected:** The current order is ticked in the menu and the list re-sorts immediately.

---

## 🪪 Read a card

Each card is one request, read left to right:

| Part of the card | What it shows |
| :--- | :--- |
| **Picture** | The part the request is about. Click it to enlarge; `Shift+click` also works. A small bell marks a request with a message you have not read. |
| **Work center** | The work center that raised the request, in large text under the picture. |
| **Status word** | The request's state. A handler's own condition replaces it while one is set. |
| **Time ring** | How much of the request's allotted time is left, or how long it took once finished, or how far over it is. |
| **Person** | The handler once the request is accepted; before that, the requester. |
| **Title line** | The category word and the request's own identifier (for example its part number). On a Deliver Component request the identifier is a link to where the part is stored. |
| **Cells** | The details that request's item declares. |
| **Action buttons** | Up to five square buttons, drawn only when the action is available to you. |

### What the cells' labels mean

| Label on the card | What it means |
| :--- | :--- |
| **Part** | The part the request is about. |
| **Sequence** | The operation the part is at. |
| **On hand** | How much is on hand, or **On hand (…)** when the figure is scoped to a location or system. |
| **`(Visual)`** | The part number comes from Infor Visual. |
| **`(WIP: Op 90)`** / **`(WIP)`** | The part number comes from the WIP floor, with the operation when there is one. |
| **`WIP floor`** / **`Infor Visual`** | The system a stock figure was read from. |
| **`Take To Die Shop`** / **`Located In Die Shop`** | The die shop state of a die. |
| **`No location recorded`** | A die has no stored location. |
| **`Unavailable`** | A lugger could not be resolved for the request. |

### What the status word can say

| Status word | What it means |
| :--- | :--- |
| **`Waiting`** | Raised and not yet accepted. |
| **`In Progress`** | Accepted by a handler. |
| **`Done`** | Completed. |
| **`Cancelled`** | Withdrawn. |
| **`Overdue`** | The request's allotted time has passed and it is still open. The whole status column takes the overdue colour. |
| **`Product Buried`**, **`Cant Find Product`**, **`Changing Forklift`**, **`Changing Propane`** | A condition the handler reported. The column takes the condition colour. |

> **Note:** A condition and **`Overdue`** are never shown together: the handler's condition wins while it is set.

### What the time ring can show

* **While the request is open** — The time left out of its allotted time, counting down, with the amount left inside the ring.
* **Once it is finished** — How long it took.
* **Once it is overdue** — How far over it has gone.
* **When the item sets no allowed time** — The request is given the standard 15 minutes, and the page labels that figure as the default so the ring's scale is never a guess.

---

## ⚡ Act on a request

The buttons on the right of a card appear only when the action is possible for that request and for you. Every button names its action in its tooltip and to a screen reader.

| Button | When it appears | What it does |
| :--- | :--- | :--- |
| **Accept request** | The request is waiting and you may handle it | Takes the request; you become its handler. |
| **Cancel request** | You raised it and it is still waiting, or you are its handler | Opens **`Cancel this request?`** and withdraws the request once you confirm. |
| **Give back** | You are the handler and the request is open | Returns it to the waitlist for somebody else. |
| **Complete request** | You are the handler and the request is open | Marks the request finished. |
| **Open details** | The request is not a generic request | Opens the request's details page. |

> **Note:** A button that is not available is not drawn at all, rather than shown greyed out.

### Cancelling a request

1. Choose **Cancel request**.
   > **Expected:** **`Cancel this request?`** opens with **`This withdraws your request and takes it off the list. Give a reason so the floor knows why.`**
2. Type a **Reason (optional)**, then choose **Cancel request** to withdraw it, or **Keep request** to leave it alone.
   > **Expected:** A withdrawn request leaves the list and is recorded as cancelled.

### If an action is refused

The card stays as it was and the screen says why:

| Message | What it means |
| :--- | :--- |
| **`Another handler already took this request. Please choose a different one.`** | Somebody accepted it first. |
| **`That request is no longer on the list. Please choose a different one.`** | It was completed or withdrawn. |
| **`That request is not assigned to you, or it has already been finished.`** | Give back and Complete belong to the handler of an open request. |
| **`Only the person who raised a request can cancel it, and only while it is still waiting.`** | Cancelling belongs to the requester, before it is accepted. |
| **`That action could not be completed. The request is unchanged.`** | The store refused or could not be reached; try the action again. |

---

## 🏷️ Set a condition on your own request

The status word is interactive for the handler of an open request.

1. Choose the status word on a request you are handling.
   > **Expected:** **Choose a condition** opens, with the first choice already focused.
2. Choose one of **Product Buried**, **Cant Find Product**, **Changing Forklift**, or **Changing Propane**.
   > **Expected:** The condition becomes the card's status word, coloured as a handler condition, until it is cleared.

> **Note:** If you are not the handler, the status word cannot be opened — it only reports the state.

---

## 📭 Empty list & notices

### When the list is empty

**`No Requests Right Now`** appears with one of two messages:

* **`Tap the + button to add the first request for this Work Center.`** — The list really is empty for the current building.
* **`No requests are waiting at this computer's Local Work Centers. Turn the filter off to see every work center.`** — The local-work-centers switch is hiding them.

### Notices above the list

* **Lugger arrangement changes** appear one per change in an information bar above the list. Each bar can be closed; closing it records that it was read.
* **`Database unavailable`** appears while the plant database cannot be reached, with **Try again**.

---

## ➕ Add a request

Choose the round green **+** button at the bottom right (**Add Waitlist Item**). It starts a new request for the building you are viewing. See [Raising a request](../new-request/user-manual-new-request-raising-a-request.md).

---

## ⌨️ Move around with the keyboard

| Key | What it does |
| :--- | :--- |
| `Alt+Left` | Goes back to the previous page. |
| The keyboard's own **Back** (browser-back) key | Goes back to the previous page. |

---

## 🚪 Sign out

Choose the person badge in the title bar, then **Sign out**. The application returns to the sign-in screen.

---

> **Written from:** `Module_Core/Views/ShellPage.xaml`, `Services/ShellChrome.cs`, `Module_Core/ViewModels/ShellViewModel.cs`, `Module_Waitlist/Views/WaitlistViewPage.xaml`, `Module_Waitlist/Controls/WaitlistLineCardView.xaml`, `WaitlistStatusFlyout.xaml`, and the `Shell_*`, `Waitlist_*` and `Lugger_*` resource entries.
