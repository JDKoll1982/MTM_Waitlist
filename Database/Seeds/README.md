# Seeds, split by deployment

A seed is reference data the application expects to find. One folder per seed, each holding `create.sql` and
`rollback.sql`. The folder a seed sits in decides **when it may run**, and that is the only thing the split means.

| Folder | Runs into | May it empty a table? |
| --- | --- | --- |
| `Clean/<seed>/` | A database being created — one that holds no tables yet | Yes. That is what it is for. |
| `Migrate/<seed>/` | Any database, including one that already holds data | No. It inserts only what is missing. |

## Clean seeds

A clean seed shapes the starting state of a brand-new store. `Clean/seed_dev_masked_baseline` empties the role
catalogue, the people, their role assignments and the settings table, then writes a known baseline. That is correct
on a database being created and destructive on a live one, so the deployment tool offers it **only** when the
chosen database holds no tables. On a store that already holds data it is reported as skipped, in one line.

Start over is a clean install by definition — it drops and recreates the database — so it runs the clean seeds
first and the migrate seeds after them.

## Migrate seeds

A migrate seed is brought to a store that already holds data. None of them may truncate: they insert only what is
missing, so a second run changes nothing and an operator's own rows survive. The deployment tool also runs each one
at most once per database, recorded in `deployment_seed_ledger`.

## Adding a seed

Put it in `Migrate/` unless it exists to reset a store being created from nothing. Then:

1. Write `create.sql` and `rollback.sql`, both opening with `USE mtm_waitlist;` like every other artifact.
2. Rebuild the aggregates — `AllSeeds.sql` for the whole clean install, `Migrate/AllMigrateSeeds.sql` for the
   subset an existing store receives. `DatabaseAggregateRegistrationTests` fails until both list the new seed.
3. Update `Database/Bootstrap/update_table_descriptions.sql` if the seed changes what a table holds.

`DeploymentTreeAuditTests` enforces both halves of the rule: no `Migrate` seed may contain `TRUNCATE`, and a
`Clean` seed that contains none belongs in `Migrate` instead.
