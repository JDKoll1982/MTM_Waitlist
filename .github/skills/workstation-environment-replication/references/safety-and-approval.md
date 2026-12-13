# Safety and approval boundaries

## Source phase: authorized without approval

Read-only inventory; reading configuration for sanitization; creating files inside repository-root `Sonicqube_Setup/`; downloading official installers into `Sonicqube_Setup/Installers/`; hashing and inspecting downloaded files; parsing newly authored scripts.

## Source phase: never perform

Installer execution, package installation, software changes, settings changes, PATH/registry changes, credential creation, sign-in, or writes outside `Sonicqube_Setup/`.

## Destination phase

Read-only inventory is permitted. A prepared package may document the intended installation/configuration, but actual installation or configuration on the destination requires the destination owner’s authorization. The scripts require explicit `-Apply` and approved manifest/map rows. Use `ShouldProcess` and confirm per operation.

## Sensitive material

Never echo, copy, log, serialize, or hash credential values. Hashing an installer is useful; hashing a secret is still handling a secret and is not needed. If a configuration cannot be safely sanitized with confidence, exclude it and document the manual recreation step.

## Logging

Logs may include command names, version outputs, product IDs, file paths, and validation statuses. Do not include command lines containing credentials, secret environment values, or authentication headers. Keep logs in the package's `Logs/` folder.
