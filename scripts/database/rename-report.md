# Rename report — non-plural table names

Generated 2026-12-05T01:40:51Z in `dry-run` mode.

the artifact tree yields 65 tables; 37 of them have a plural target that differs from today's name; 28 are already plural or are not count nouns and are left alone.

## Counts

| Class | Hits | Action |
| --- | --- | --- |
| `sql-artifact` | 1126 | `rename` |
| `code` | 80 | `rename` |
| `config` | 42 | `rename` |
| `doc-reference` | 251 | `rename` |
| `doc-prose` | 1 | `report-only` |
| `unclassified` | 0 | `stop` |

`complete`: **true** — a report is complete only when nothing is `unclassified`.

## Tables

| Table | Target | References |
| --- | --- | --- |
| `auth_roles_catalog` | `auth_roles_catalogs` | 200 |
| `auth_user_management_audit` | `auth_user_management_audits` | 54 |
| `config_images_locations_history` | `config_images_locations_histories` | 67 |
| `config_settings_history` | `config_settings_histories` | 63 |
| `core_buildings_catalog` | `core_buildings_catalogs` | 31 |
| `core_buildings_history` | `core_buildings_histories` | 9 |
| `core_computers_registry` | `core_computers_registries` | 162 |
| `mock_master_tables_registry` | `mock_master_tables_registries` | 4 |
| `seed_username_case_backup` | `seed_username_case_backups` | 24 |
| `setup_job_history` | `setup_job_histories` | 16 |
| `setup_work_centers_catalog` | `setup_work_centers_catalogs` | 69 |
| `visual_die_search_result` | `visual_die_search_results` | 20 |
| `visual_die_search_result_stage` | `visual_die_search_result_stages` | 17 |
| `visual_disposition_input_result` | `visual_disposition_input_results` | 65 |
| `visual_disposition_input_result_stage` | `visual_disposition_input_result_stages` | 48 |
| `visual_employee_by_number_result` | `visual_employee_by_number_results` | 34 |
| `visual_employee_by_number_result_stage` | `visual_employee_by_number_result_stages` | 24 |
| `visual_inventory_locations_result` | `visual_inventory_locations_results` | 33 |
| `visual_inventory_locations_result_stage` | `visual_inventory_locations_result_stages` | 21 |
| `visual_operation_sequences_result` | `visual_operation_sequences_results` | 28 |
| `visual_operation_sequences_result_stage` | `visual_operation_sequences_result_stages` | 20 |
| `visual_part_matches_result` | `visual_part_matches_results` | 21 |
| `visual_part_matches_result_stage` | `visual_part_matches_result_stages` | 17 |
| `visual_part_sequence_state_result` | `visual_part_sequence_state_results` | 18 |
| `visual_part_sequence_state_result_stage` | `visual_part_sequence_state_result_stages` | 17 |
| `visual_part_sequences_result` | `visual_part_sequences_results` | 18 |
| `visual_part_sequences_result_stage` | `visual_part_sequences_result_stages` | 17 |
| `visual_part_warehouse_quantities_result` | `visual_part_warehouse_quantities_results` | 29 |
| `visual_part_warehouse_quantities_result_stage` | `visual_part_warehouse_quantities_result_stages` | 23 |
| `visual_subordinate_parts_result` | `visual_subordinate_parts_results` | 28 |
| `visual_subordinate_parts_result_stage` | `visual_subordinate_parts_result_stages` | 20 |
| `visual_work_order_lookup_result` | `visual_work_order_lookup_results` | 63 |
| `visual_work_order_lookup_result_stage` | `visual_work_order_lookup_result_stages` | 36 |
| `visual_work_order_search_result` | `visual_work_order_search_results` | 25 |
| `visual_work_order_search_result_stage` | `visual_work_order_search_result_stages` | 23 |
| `waitlist_requests_audit` | `waitlist_requests_audits` | 22 |
| `waitlist_requests_queue` | `waitlist_requests_queues` | 114 |

## Ordinary-word uses (reported, never rewritten)

A person reads every row below and confirms the name is ordinary English rather than a reference. This is the audit step 9.1 requires before `--apply` may run.

| # | Table | Where | Context |
| --- | --- | --- | --- |
| 1 | `core_computers_registry` | `specs/001-module-mock-visual-fallback/tasks.md:905` | Task: "Create core_computers_registry SPs + wire ComputerRegistryService"                                (T092) |

## Undecided references (a person must classify these)

| # | Table | Where | Context |
| --- | --- | --- | --- |

## Applying

1. Audit this report reference by reference, starting with the ordinary-word uses above.
2. Prove the tool on a scratch database: rename it, deploy through `Database/DeployDatabase.cmd`, run the full suite, compare the store, restore it.
3. Record that proof for this report: `python scripts/database/rename-tables.py --record-scratch-proof "what the scratch run showed"`.
4. Only then `--apply`, and deploy through the same command.
