/**
 * A team-like navigation object: a route key and, to tell teams apart from
 * teams-of-teams, an optional `type`. Only `type === 'Team'` is a plain team;
 * anything else (including a missing type) routes as a team-of-teams.
 */
export interface TeamUrlTarget {
  key: number | string
  type?: string
}

/**
 * Builds the app route for a team or team-of-teams. Every link to a team
 * (grids, details pages, cards) goes through here, so none re-derives the
 * Team vs Team-of-Teams branch.
 */
export const teamUrl = (team: TeamUrlTarget): string =>
  team.type === 'Team'
    ? `/organizations/teams/${team.key}`
    : `/organizations/team-of-teams/${team.key}`
