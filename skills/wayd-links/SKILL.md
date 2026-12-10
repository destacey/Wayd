---
name: wayd-links
description: Read before calling the Wayd MCP tools named Links_*. Guides agents keeping the web links on a Wayd record via the Wayd MCP server — a team, a planning interval or one of its objectives, a risk, a portfolio, program, project or strategic initiative, an incident or a sprint — listing them, adding one, renaming it or changing its address, and removing it. Use when the user asks where a record's documents, dashboards or pages are, or wants a link added to, changed on or removed from one.
---

# Wayd Links

The link tools are in the `links` toolset. They work on any record that keeps links, named by two parameters:

| Record | `ownerType` | `ownerId` |
| --- | --- | --- |
| Team or team of teams | `organization.team` | The team's UUID (see the `wayd-teams` skill) |
| Planning interval | `planning.planning-interval` | The planning interval's UUID (see the `wayd-pi` skill) |
| Planning interval objective | `planning.planning-interval-objective` | The objective's UUID (see the `wayd-pi` skill) |
| Risk | `planning.risk` | The risk's UUID (see the `wayd-teams` skill) |
| Portfolio, program, project | `ppm.portfolio`, `ppm.program`, `ppm.project` | The record's UUID (see the `wayd-ppm` skill) |
| Strategic initiative | `ppm.strategic-initiative` | The initiative's UUID (see the `wayd-ppm` skill) |
| Incident | `product.incident` | The incident's UUID (`Incidents_GetIncident`, see the `wayd-incidents` skill) |
| Sprint | `work.sprint` | The sprint's UUID (see the `wayd-work` skill) |

`ownerId` is always the UUID, never the key: look the record up first. An `ownerType` that cannot carry links returns 400. A record that does not exist, or that the caller cannot read, returns 404 — never 403 — so treat 404 as "not visible to you" and say so rather than retrying.

## Before any change

Adding, changing and removing a link are changes: everyone who can read the record sees its links. Tell the user the record, the link's name and address, and for a change or removal the link as it is now, and wait for their go-ahead. Reads need no confirmation.

## Reading

- `Links_GetLinks` returns the record's links in name order and `canManage`, whether the caller may change them. When `canManage` is false, do not offer a change: it will be refused with 403.
- `Links_GetLink` returns one link by its `linkId`, and 404 when that link is on another record.

## Changing

- **Add** with `Links_AddLink`: a `name` (up to 128 characters) and a full `url` starting with `http://` or `https://`. It returns the new link's id. A record can hold two links with the same name or address, so check the list first rather than adding a duplicate.
- **Change** with `Links_UpdateLink`, sending both `name` and `url`, including the one that stays.
- **Remove** with `Links_RemoveLink`. It cannot be undone: the record's history notes the removal, but restoring the link means adding it again.

Changing a record's links needs what changing the record itself needs: its update permission (manage, for a planning interval objective); for a project, program or portfolio, delivery leadership on it or above it and an account linked to an employee as well, and never on an archived portfolio; for a sprint, membership of its team or team of teams, which the Iterations Administer permission waives — and a sprint whose team is not mapped to a Wayd team takes no change from anyone; for an incident, an account linked to an employee. A read-only token changes nothing. `canManage` already answers all of this for the caller, so rely on it rather than working the rules out.

An incident's link changes also appear on its timeline (`Incidents_GetTimelineLinkEntries`).
