/** The host of a connected application's client id, which is a URL; the id itself if it does not parse. */
export const clientHost = (clientId: string): string => {
  try {
    return new URL(clientId).host || clientId
  } catch {
    return clientId
  }
}
