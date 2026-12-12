/**
 * Whether a failed hub invocation was refused by the hub itself, as a join is
 * for a record the user can no longer see, rather than lost to the connection
 * or an unexpected server error. ASP.NET Core passes a `HubException`'s type
 * and message to the client and hides any other exception's.
 */
export function isHubRefusal(error: unknown): boolean {
  return error instanceof Error && error.message.includes('HubException:')
}
