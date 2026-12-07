# Data Model: One card per request shape

Nothing here is persisted. A shape and a card exist only while the item step is on screen, and neither is
written to the store. The stored request keeps exactly the fields it has today.

## Request shape

One of the six questions a request can ask. Decides which card is offered and which stored item code the
request ends up with.

| Attribute | Meaning |
| --- | --- |
| Title key | The resource key for the card title the requester reads. |
| Caption | The one line under the title saying what the card asks. |
| Question | What the next screen asks: a part, a die, a dunnage pair, a scrap type, a thing and a quantity, or a description. |
| Needs flags | Which of part, die, dunnage and scrap steps the request that follows requires. |
| Codes it produces | The stored item codes this shape can record, which is the evidence that no existing code is orphaned. |

**Shapes offered per category**

| Category | Shapes |
| --- | --- |
| Pickup | Part, Die, Dunnage, Scrap, Thing at this work centre, Other |
| Deliver | Part, Die, Dunnage, Thing at this work centre, Other |
| Other | Other |

**Validation rules**

- A shape is offered only when every code it can produce already exists in `RequestItemCatalog`. There is no
  shape whose outcome has no stored code.
- No two shapes offered by one category share a title.
- Every stored code that exists today is produced by exactly one shape on the category it belongs to.

## Card

What the requester clicks. A shape drawn once, carrying the draft values that choosing it sets.

| Field | Meaning |
| --- | --- |
| Title | The shape's title. |
| Caption | The shape's caption. |
| Detail | The smaller line a family card prints, such as the kind or the system. |
| Shape | Which of the six it is. |
| Part system | Set only by the Part card, as a first choice the part step may fall back from. |
| Thing | Set only by the Thing card: riser table, hopper, or a product and its kind. |
| Is wrong material | Set only by the Part card on Deliver. |

## Request item code *(existing)*

Unchanged. The same twenty-four values, produced by the same derivations. The only new input is the
wrong-material answer, which selects between two codes that already exist.

## Request draft *(existing)*

Unchanged in its stored shape. It gains the wrong-material answer and, for a draft raised before this
change, nothing else: the item code it already holds is what the shape match reads to find its card again.
