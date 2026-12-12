# Remediation playbook

Use this as a reasoning checklist, not as a rule to mechanically alter code.

## Security and secrets

- **Hardcoded secret / credential-like constant:** Determine whether it is a real credential, sentinel, protocol token, test fixture, or public constant. Search usages and configuration paths. Do not replace a harmless sentinel blindly. If a real credential is present, treat it as exposed, recommend rotation, move secret material to an approved secret store, and add safe validation. Never print the secret in the report.
- **Hardcoded IP/host:** Determine whether the value is environment-specific, a required protocol endpoint, a test fixture, or a production dependency. Prefer configuration and validation where appropriate; avoid moving required network settings into an insecure or user-editable location without controls.
- **Injection / unsafe query:** Trace all input sources and query construction. Prefer parameterized APIs, safe identifier allowlists for identifiers that cannot be parameterized, and explicit input validation. Add negative tests for malicious payloads.
- **Path traversal:** Normalize paths, constrain to an approved root, compare canonical paths using the correct platform semantics, and test `..`, rooted paths, alternate separators, symlinks/reparse points where relevant.
- **Authentication/authorization:** Verify authorization at the server/service boundary, not just by hiding UI. Test both allowed and denied paths.
- **Security hotspot:** Document assets, actors, trust boundaries, attacker control, threat scenarios, and mitigating controls. Do not classify as safe without examining the full flow.

## Reliability and correctness

- **Nullability:** Determine whether null is valid domain state. Prefer correct type annotations and invariant enforcement over null-forgiving operators. Add tests for valid null/empty/invalid inputs.
- **Cancellation token:** Trace the token from the public operation through every asynchronous call to IO/framework boundaries. Preserve caller cancellation semantics; don't substitute `CancellationToken.None` simply to silence a rule.
- **Timeout:** Set bounded timeouts appropriate to the operation and cancellation strategy. Avoid arbitrary tiny timeouts that create flaky production behavior.
- **Resource disposal:** Determine ownership, lifetime, concurrent use, and async disposal needs. Do not dispose shared resources still used by other operations.
- **Async API suggestion:** Confirm behavior, exception propagation, synchronization-context implications, and framework availability before replacing an API.
- **Tests without assertions:** Check whether the test verifies output through another mechanism, event, mock, or exception. Add a meaningful assertion only when the test genuinely fails to validate its contract.

## Performance

- Confirm the suspected hot path and frequency before changing algorithms or adding caching.
- Check memory lifetime, cache invalidation, concurrency, stale data, and disposal.
- Avoid introducing unbounded caches, background work, hidden synchronous waits, or unnecessary parallelism.
- Measure with representative workloads when the benefit is not self-evident.

## WinUI 3 / XAML

- Preserve UI-thread affinity for DependencyObject/UIElement operations.
- Verify dispatcher usage, page/window lifetime, event unsubscription, and cancellation on navigation/close.
- Preserve binding modes, x:Bind generated code behavior, resource lookup scope, theme resources, accessibility names, keyboard/focus behavior, and high-DPI behavior.
- Validate XAML compilation and the affected view/interaction, not just C# unit tests.
- Avoid replacing controls or changing visual structure for an unrelated code smell.

## Database and deployment code

- Preserve database version compatibility and transaction semantics.
- Never execute destructive migrations or deployment scripts as part of an automated fix without explicit approval.
- Prefer parameterized SQL for values. Identifiers require strict allowlisting/quoting and cannot usually be parameters.
- Validate rollback/error handling and connection/command timeouts.
- Do not log connection strings, passwords, tokens, or sensitive SQL parameters.
