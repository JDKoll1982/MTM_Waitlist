# Database/Mock/Seeds

File-per-artifact seed content for the `mtm_mock` cache database.

Rows written by a seed carry `is_seed_content = 1` so the read-status surface can tell
seeded content (never refreshed) from refreshed content.

Register every seed in `../AllSeeds.sql`.

| Seed | What it covers |
| --- | --- |
| `seed_visual_mirror_baseline` | A capture of shapes 1-7 from a live mirror. |
| `seed_generic_request_mirror` | Hand-authored content for shapes 9-12, the generic work centre request's part, sequence, state and die reads. |
| `seed_work_order_search_mirror` | Hand-authored content for shape 8 (the "Find a Work Order" dialog) and shape 3 (sign-in by employee number), so both workflows can be exercised off the plant network. |

The capture script enumerates shapes 1-7 only, so shapes 8-12 arrive without baseline rows; a later shape needs
either a capture-path update or a content seed like `seed_generic_request_mirror` and
`seed_work_order_search_mirror`. Every shape a workflow reads now has rows.

