# Changelog

## [2.0.0] - 2026-12-18

### Added

- Persisted HUMAN context validation and tenant-membership enforcement.
- Tenant-scoped RBAC role assignments, permission evaluation and authorization safeguards.
- Provider-specific EF Core migration packages for PostgreSQL, SQL Server and MySQL.
- Reusable HostAuth hosting and executable project foundations, with implementation scope documented separately.

### Changed

- Authentication uses locally provisioned username/email and password credentials.
- `PasswordHash` remains nullable to preserve existing passwordless accounts; accounts without a hash cannot authenticate until credentials are provisioned through an authorized workflow.
- Package metadata, architecture documentation, functional design and integration-test coverage were updated for version 2.0.0.

### Compatibility

- Existing users, actors, tenant memberships, RBAC records and audit events remain part of the current identity model.

## [Unreleased]

No unreleased changes are recorded.
