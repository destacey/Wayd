'use client'

import { useCallback, useEffect, useRef } from 'react'
import {
  HubConnectionBuilder,
  HubConnection,
  LogLevel,
} from '@microsoft/signalr'
import { getHubAuthToken } from '@/src/services/api-fetch'
import { isHubRefusal } from '@/src/services/hub-refusal'
import { store } from '@/src/store/store'
import {
  pokerSessionsApi,
  setCachedFocusedRound,
} from '@/src/store/features/planning/poker-sessions-api'
import { QueryTags } from '@/src/store/features/query-tags'

const API_BASE_URL = process.env.NEXT_PUBLIC_API_BASE_URL ?? ''

export interface PresenceParticipant {
  id: string
  name: string
  /** Absent when the account is not linked to an employee. */
  employeeId?: string
}

/**
 * Establishes a SignalR connection to the Planning Poker hub, invalidates the
 * session's RTK Query cache when a game event arrives, and tracks participant
 * presence.
 *
 * Falls back gracefully if the hub is not available (e.g., local dev without
 * SignalR configured); the page then shows no live updates.
 */
export function usePokerSessionConnection(
  sessionId: string | undefined,
  sessionKey: number | undefined,
  onPresenceChange?: (participants: PresenceParticipant[]) => void,
  onAccessRevoked?: () => void,
) {
  const connectionRef = useRef<HubConnection | null>(null)
  const presenceMapRef = useRef(new Map<string, PresenceParticipant>())
  const onPresenceChangeRef = useRef(onPresenceChange)
  const onAccessRevokedRef = useRef(onAccessRevoked)

  useEffect(() => {
    onPresenceChangeRef.current = onPresenceChange
  }, [onPresenceChange])

  useEffect(() => {
    onAccessRevokedRef.current = onAccessRevoked
  }, [onAccessRevoked])

  const emitPresence = () => {
    onPresenceChangeRef.current?.(Array.from(presenceMapRef.current.values()))
  }

  const invalidateSession = useCallback(() => {
    if (sessionKey === undefined) return
    store.dispatch(
      pokerSessionsApi.util.invalidateTags([
        { type: QueryTags.PokerSessionRound, id: sessionKey },
      ]),
    )
  }, [sessionKey])

  useEffect(() => {
    if (!sessionId) return

    let cancelled = false

    const connect = async () => {
      // Outside the try so a failure after start() can stop it: cleanup only
      // knows connectionRef, which is set once the join succeeds.
      let built: HubConnection | null = null
      try {
        const connection = new HubConnectionBuilder()
          .withUrl(`${API_BASE_URL}/hubs/planning-poker`, {
            // SignalR authenticates via the Wayd JWT, same as REST: the hub's
            // [Authorize] reads it off ?access_token= (OnMessageReceived in
            // Auth/Local/ConfigureServices.cs). The factory runs on every
            // connect, reconnect and authentication refresh; getHubAuthToken
            // shares the single-flight refresh with API requests.
            accessTokenFactory: getHubAuthToken,
            // In prod the negotiate redirects the browser to Azure SignalR
            // Service, which does not support credentialed CORS — with the
            // signalr default (withCredentials: true) its preflight response
            // has no Access-Control-Allow-Origin and the connect fails. Auth
            // is Bearer-only (accessTokenFactory above), no cookies needed.
            withCredentials: false,
          })
          .withAutomaticReconnect()
          // The hub closes a connection when the token it was made with expires.
          // Five minutes before that, the client sends a fresh token
          // (accessTokenFactory again) so the connection stays open; if a refresh
          // fails, the close at expiry reconnects and joins again.
          .withAuthenticationRefresh()
          .configureLogging(LogLevel.Warning)
          .build()
        built = connection

        // Game events refetch the session.
        const events = [
          'VoteSubmitted',
          'VoteWithdrawn',
          'VotesRevealed',
          'ConsensusSet',
          'RoundReset',
          'RoundPublicationChanged',
          'SessionUpdated',
          'SessionCompleted',
          'RoundAdded',
          'RoundRemoved',
          'RoundLabelUpdated',
          'RoundDescriptionUpdated',
          'MemberUpdated',
        ]
        for (const event of events) {
          connection.on(event, invalidateSession)
        }

        // A facilitator pointed the session at a round. The cache is written first so a
        // follower's screen moves with the facilitator's; the refetch then settles it
        // against any older read of the session still in flight.
        connection.on(
          'RoundFocused',
          (_sessionId: string, roundId: string | null) => {
            if (sessionKey === undefined) return
            setCachedFocusedRound(
              store.dispatch,
              store.getState(),
              sessionKey,
              roundId ?? undefined,
            )
            invalidateSession()
          },
        )

        // The server took this connection out of the session because the user lost access. Nothing
        // more will arrive, so stop it. A refetch would fail but leave the cached session showing,
        // so the page decides what to show instead.
        const revoke = () => {
          if (connectionRef.current === connection) connectionRef.current = null
          presenceMapRef.current.clear()
          emitPresence()
          connection.stop().catch(() => {})
          onAccessRevokedRef.current?.()
        }
        connection.on('AccessRevoked', revoke)

        // Presence events
        connection.on(
          'ParticipantList',
          (
            participants: { id: string; name: string; employeeId?: string }[],
          ) => {
            presenceMapRef.current.clear()
            for (const p of participants) {
              presenceMapRef.current.set(p.id, {
                id: p.id,
                name: p.name,
                employeeId: p.employeeId,
              })
            }
            emitPresence()
          },
        )

        connection.on(
          'ParticipantJoined',
          (participant: { id: string; name: string; employeeId?: string }) => {
            presenceMapRef.current.set(participant.id, {
              id: participant.id,
              name: participant.name,
              employeeId: participant.employeeId,
            })
            emitPresence()
          },
        )

        connection.on('ParticipantLeft', (data: { id: string }) => {
          presenceMapRef.current.delete(data.id)
          emitPresence()
        })

        // A reconnect gets a new connection id and the server drops the old one from the group, so
        // without re-joining the session looks live while receiving nothing. Refetch to catch up.
        connection.onreconnected(() => {
          if (cancelled) return
          connection
            .invoke('JoinSession', sessionId)
            .then(invalidateSession)
            .catch((error) => {
              // The hub refused the join: access went while the connection was
              // down, which is how an expired connection learns of it.
              if (isHubRefusal(error)) revoke()
              else
                console.warn(
                  'Planning Poker rejoin after reconnect failed:',
                  error,
                )
            })
        })

        await connection.start()

        if (cancelled) {
          await connection.stop()
          return
        }

        // Join the session group — triggers ParticipantList event
        await connection.invoke('JoinSession', sessionId)
        connectionRef.current = connection
      } catch (error) {
        // A refused JoinSession leaves a started, auto-reconnecting connection.
        await built?.stop().catch(() => {})
        // SignalR is optional — the page still works without live updates.
        console.warn(
          'Planning Poker SignalR connection failed, falling back to polling:',
          error,
        )
      }
    }

    connect()

    const presenceMap = presenceMapRef.current
    return () => {
      cancelled = true
      presenceMap.clear()
      const conn = connectionRef.current
      if (conn) {
        conn
          .invoke('LeaveSession', sessionId)
          .catch(() => {})
          .finally(() => conn.stop())
        connectionRef.current = null
      }
    }
  }, [sessionId, sessionKey, invalidateSession])
}
