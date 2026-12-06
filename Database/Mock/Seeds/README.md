# Database/Mock/Seeds

File-per-artifact seed content for the `mtm_mock` cache database.

Rows written by a seed carry `is_seed_content = 1` so the read-status surface can tell
seeded content (never refreshed) from refreshed content.

Register every seed in `../AllSeeds.sql`.

| Seed | What it covers |
| --- | --- |
| `seed_visual_mirror_baseline` | A capture of shapes 1-7 from a live mirror. |
| `seed_generic_request_mirror` | Hand-authored content for shapes 9-12, the generic work centre request's part, sequence, state and die reads. |

The capture script enumerates shapes 1-7 only, so shapes 8-12 arrive without baseline rows; a later shape needs
either a capture-path update or a content seed like `seed_generic_request_mirror`. Shape 8 (`work_order_search`) has
no seed content today.

