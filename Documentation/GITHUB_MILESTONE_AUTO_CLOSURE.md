# GitHub Milestone Auto-Closure

## Purpose

Automatically close a GitHub milestone after an issue assigned to it is closed, but only when GitHub confirms that no open issues or pull requests remain in that milestone.

The automation is generic and applies to every milestone in this repository. It does not target a specific milestone or milestone number.

## Trigger and permissions

The `.github/workflows/close-completed-milestones.yml` workflow listens for the `issues: [closed]` event.

It uses the repository-provided `github.token` with only the permissions needed for this operation:

- `contents: read` to check out the automation script.
- `issues: write` to read and update milestone state through the GitHub Issues API.

No personal access token or repository secret is required.

## Closure decision

The workflow passes the closed issue's milestone number to `.github/scripts/close-completed-milestone.sh`. The script:

1. Skips the event when the closed issue has no milestone.
2. Validates the milestone number and required runtime inputs.
3. Reads the milestone and skips it when it is already closed.
4. Retrieves every page of open issues assigned to the milestone.
5. Keeps the milestone open if any open issue or pull request remains.
6. Re-reads the milestone immediately before changing its state and checks both its state and GitHub's aggregate `open_issues` count.
7. Closes the milestone only when both checks confirm that it is still open and has no open items.
8. Fails without changing milestone state when an API request or response validation fails.

The operation is idempotent: already-closed milestones are left unchanged.

## Concurrency and race-condition safeguards

GitHub Actions concurrency is keyed by milestone number. Events for different milestones can proceed independently, while closure checks for the same milestone are serialized with `cancel-in-progress: false`.

Each execution reads current GitHub state rather than relying on the issue event's historical snapshot. A later queued execution therefore re-evaluates the latest milestone state. The script also performs a second milestone read immediately before the PATCH request to avoid closing a milestone when GitHub reports that open work appeared during the check.

GitHub does not provide an atomic operation that combines listing milestone issues with changing milestone state. The serialized workflow and final aggregate-count check minimize this race window; they cannot prevent a user from assigning a new issue in the brief interval between the final read and the PATCH request.

## Regression tests

`Tests/Scripts/test-close-completed-milestones.sh` exercises the no-milestone, already-closed, open-items, empty-milestone, and API-failure paths using a stubbed GitHub CLI. It is run by the repository automation safeguards workflow.

Run locally:

```bash
bash Tests/Scripts/test-close-completed-milestones.sh
```
