'use client'

import { useDocumentTitle } from '@/src/hooks'
import { usePokerSessionConnection } from '@/src/hooks/use-poker-session-connection'
import { authorizePage, requireFeatureFlag } from '@/src/components/hoc'
import useAuth from '@/src/components/contexts/auth'
import useTheme from '@/src/components/contexts/theme'
import { useMessage } from '@/src/components/contexts/messaging'
import { apiErrorMessage } from '@/src/utils'
import {
  useGetPokerSessionQuery,
  useCompletePokerSessionMutation,
  useAddPokerRoundMutation,
  useFocusPokerRoundMutation,
  useRemovePokerRoundMutation,
  useSubmitPokerVoteMutation,
  useWithdrawPokerVoteMutation,
} from '@/src/store/features/planning/poker-sessions-api'
import { useGetIntakeDeskQuery } from '@/src/store/features/demand-management/demand-management-api'
import { useGetProfileQuery } from '@/src/store/features/user-management/profile-api'
import { Button, Divider, Drawer, Flex, Grid, Tag } from 'antd'
import {
  DownloadOutlined,
  EditOutlined,
  LinkOutlined,
  LockOutlined,
  TeamOutlined,
} from '@ant-design/icons'
import { Visibility } from '@/src/services/api/wayd.schemas'
import { downloadCsvWithTimestamp, generateCsv } from '@/src/utils/csv-utils'
import { notFound, useParams } from 'next/navigation'
import { CSSProperties, FC, useState } from 'react'
import { PresenceParticipant } from '@/src/hooks/use-poker-session-connection'
import { PresenceAvatars } from '@/src/components/common'
import { RecordShell } from '@/src/components/common/record'
import styles from './_components/poker-session.module.css'
import {
  EditPokerSessionForm,
  EstimationCardDeck,
  FollowFacilitatorSwitch,
  LobbyParticipants,
  ParticipantCards,
  PokerLobbyState,
  PokerReviewView,
  ResultsPanel,
  RoundLabelHeader,
  SessionMembersDrawer,
  SessionMembershipBar,
  SessionSidebar,
  VotingActions,
} from './_components'
import { buildExportRows, EXPORT_HEADERS } from './_components/session-export'
import AddDeskRequestsButton, {
  hostDeskId,
} from './_components/add-desk-requests-button'
import { sessionParent, worksDesk } from './_components/session-parent'
import { shownRound } from './_components/shown-round'
import PokerSessionDetailsLoading from './loading'

const { useBreakpoint } = Grid

interface PokerCssVars extends CSSProperties {
  '--poker-bg': string
  '--poker-border': string
  '--poker-text': string
  '--poker-text-secondary': string
  '--poker-muted': string
  '--poker-primary': string
  '--poker-primary-bg': string
  '--poker-success': string
  '--poker-active-bg': string
  '--poker-hover-bg': string
  '--poker-warning': string
  '--poker-radius-lg': string
}

const PokerSessionDetailPage: FC = () => {
  const { key } = useParams<{ key: string }>()
  useDocumentTitle(`Poker Session ${key}`)

  const { token } = useTheme()
  const screens = useBreakpoint()
  const isMobile = !screens.md
  const messageApi = useMessage()
  const { user } = useAuth()
  const currentEmployeeId = user?.employeeId ?? undefined
  const { data: session, isLoading } = useGetPokerSessionQuery(key)
  // Facilitators and poker administrators run the session; the server decides who they are.
  const canManage = session?.canManage ?? false
  const { data: profile } = useGetProfileQuery()
  // The desk hosting the session, read only to name it in the trail back.
  const deskId = session ? hostDeskId(session) : undefined
  const { data: hostDesk } = useGetIntakeDeskQuery(deskId ?? '', {
    skip: !deskId,
  })
  // Whoever works the desk gets links back to it and to its requests; an invited voter reads text.
  const worksHostDesk = worksDesk(hostDesk, currentEmployeeId)

  const [connectedParticipants, setConnectedParticipants] = useState<
    PresenceParticipant[]
  >([])

  // Real-time updates via SignalR (falls back to polling above)
  // Skip connection for completed sessions — no live updates needed.
  const isSessionActive = session?.status === 'Active'
  // The user lost access while in the session. The cached session would stay on screen, so show what a
  // fresh load now shows.
  const [accessRevoked, setAccessRevoked] = useState(false)
  usePokerSessionConnection(
    isSessionActive ? session?.id : undefined,
    isSessionActive ? session?.key : undefined,
    setConnectedParticipants,
    () => {
      messageApi.warning('You no longer have access to this session.')
      setAccessRevoked(true)
    },
  )

  const [completeSession, { isLoading: isCompleting }] =
    useCompletePokerSessionMutation()
  const [addRound] = useAddPokerRoundMutation()
  const [focusRound] = useFocusPokerRoundMutation()
  const [removeRound] = useRemovePokerRoundMutation()
  const [submitVote, { isLoading: isSubmitting }] = useSubmitPokerVoteMutation()
  const [withdrawVote, { isLoading: isWithdrawing }] =
    useWithdrawPokerVoteMutation()

  const [selectedRoundId, setSelectedRoundId] = useState<string | undefined>()
  // A participant's own choice, for this visit. Whoever runs the session always
  // follows it, so several facilitators stay on the same round.
  const [following, setFollowing] = useState(true)
  const isFollowing = isSessionActive && (canManage || following)
  const [openEditForm, setOpenEditForm] = useState(false)
  const [openMembers, setOpenMembers] = useState(false)
  const [mobileSidebarOpen, setMobileSidebarOpen] = useState(false)

  const handleComplete = async () => {
    if (!session) return
    try {
      const response = await completeSession({
        id: session.id,
        key: session.key,
      })
      if (response.error) throw response.error
      messageApi.success('Session completed.')
    } catch (error) {
      messageApi.error(apiErrorMessage(error, 'Failed to complete session.'))
    }
  }

  const handleRemoveRound = async (roundId: string) => {
    if (!session) return
    try {
      const response = await removeRound({
        sessionId: session.id,
        roundId,
        sessionKey: session.key,
      })
      if (response.error) throw response.error
      if (selectedRoundId === roundId) {
        setSelectedRoundId(undefined)
      }
    } catch (error) {
      messageApi.error(apiErrorMessage(error, 'Failed to remove round.'))
    }
  }

  const handleCopyInviteLink = () => {
    navigator.clipboard.writeText(window.location.href)
    messageApi.success('Invite link copied to clipboard.')
  }

  const rounds = session?.rounds ?? []
  const activeRound = shownRound(rounds, {
    following: isFollowing,
    focusedRoundId: session?.focusedRoundId,
    selectedRoundId,
  })

  // Whoever runs an active session selects for everyone following; anyone else
  // selects for themselves, which stops them following.
  const handleSelectRound = async (roundId: string) => {
    if (!session) return
    if (!isSessionActive || !canManage) {
      setSelectedRoundId(roundId)
      setFollowing(false)
      return
    }
    if (roundId === session.focusedRoundId) return
    const response = await focusRound({
      sessionId: session.id,
      sessionKey: session.key,
      roundId,
    })
    if (response.error) {
      messageApi.error('Failed to show the round to the session.')
    }
  }

  const handleConsensusSet = async () => {
    if (!session) return
    const hasNextVotingRound = rounds.some(
      (r) => r.id !== activeRound?.id && r.status === 'Voting',
    )
    if (!hasNextVotingRound) {
      try {
        await addRound({
          sessionId: session.id,
          sessionKey: session.key,
          request: { label: '' },
        })
      } catch {
        // non-critical — the round list will still refresh via SignalR/polling
      }
    }
    setSelectedRoundId(undefined)
  }

  // Stopping keeps the round on screen rather than jumping to an earlier pick;
  // starting again forgets that pick.
  const handleFollowingChange = (follow: boolean) => {
    setSelectedRoundId(follow ? undefined : activeRound?.id)
    setFollowing(follow)
  }

  // Determine center column view mode
  const centerViewMode = !activeRound
    ? ('lobby' as const)
    : activeRound.status === 'Accepted'
      ? ('review' as const)
      : ('active' as const)

  const members = session?.members ?? []
  const myMember = currentEmployeeId
    ? members.find((m) => m.employee.id === currentEmployeeId)
    : undefined
  // Presence knows people by account; members are employees, which presence carries too.
  const votingEmployeeIds = new Set(
    members.filter((m) => m.isVoting).map((m) => m.employee.id),
  )
  const facilitatorEmployeeIds = new Set(
    (session?.facilitators ?? []).map((f) => f.id),
  )
  const isVoter = (p: PresenceParticipant) =>
    !!p.employeeId && votingEmployeeIds.has(p.employeeId)

  // Merge connected participants with voters from the active round so that
  // votes from disconnected users still appear. Only members who are voting
  // count toward who the round is waiting on: not those who turned voting off,
  // nor anyone connected who has not joined.
  const roundParticipants = (() => {
    const map = new Map<string, { id: string; name: string }>()
    for (const p of connectedParticipants) {
      if (isVoter(p)) map.set(p.id, p)
    }
    if (activeRound) {
      for (const vote of activeRound.votes ?? []) {
        if (vote.participant && !map.has(vote.participant.id)) {
          map.set(vote.participant.id, {
            id: vote.participant.id,
            name: vote.participant.name!,
          })
        }
      }
    }
    return Array.from(map.values())
  })()

  // Derive the current user's vote from the API data
  const selectedVote = (() => {
    if (!activeRound || !profile?.id) return undefined
    const myVote = activeRound.votes?.find(
      (v) => v.participant?.id === profile.id,
    )
    return myVote?.value || undefined
  })()

  const handleVote = async (value: string) => {
    if (!session || !activeRound) return
    try {
      if (selectedVote === value) {
        const response = await withdrawVote({
          sessionId: session.id,
          roundId: activeRound.id,
          sessionKey: session.key,
        })
        if (response.error) throw response.error
      } else {
        const response = await submitVote({
          sessionId: session.id,
          roundId: activeRound.id,
          sessionKey: session.key,
          request: { value },
        })
        if (response.error) throw response.error
      }
    } catch (error) {
      messageApi.error(apiErrorMessage(error, 'Failed to submit vote.'))
    }
  }

  if (isLoading) {
    return <PokerSessionDetailsLoading />
  }

  if (!session || accessRevoked) {
    return notFound()
  }

  const isActive = session.status === 'Active'

  const cssVars: PokerCssVars = {
    '--poker-bg': token.colorBgContainer,
    '--poker-border': token.colorBorderSecondary,
    '--poker-text': token.colorText,
    '--poker-text-secondary': token.colorTextSecondary,
    '--poker-muted': token.colorTextTertiary,
    '--poker-primary': token.colorPrimary,
    '--poker-primary-bg': token.colorPrimaryBg,
    '--poker-success': token.colorSuccess,
    '--poker-active-bg': token.controlItemBgActive,
    '--poker-hover-bg': token.controlItemBgHover,
    '--poker-warning': token.colorWarning,
    '--poker-radius-lg': `${token.borderRadiusLG}px`,
  }

  const sessionStatusColor: Record<string, string> = {
    Active: 'processing',
    Completed: 'success',
  }

  const pageTitleTags = (
    <Flex align="center" gap={8} wrap>
      <Tag color={sessionStatusColor[session.status]}>{session.status}</Tag>
      {session.visibility === Visibility.Private && (
        <Tag icon={<LockOutlined />} style={{ margin: 0 }}>
          Private
        </Tag>
      )}
      {session.estimationScale?.name && (
        <Tag style={{ margin: 0 }}>{session.estimationScale.name}</Tag>
      )}
    </Flex>
  )

  const exportRows = buildExportRows(rounds)
  const handleExportCsv = () => {
    const csv = generateCsv(EXPORT_HEADERS, exportRows)
    downloadCsvWithTimestamp(csv, `poker-session-${session.key}`)
  }

  const pageTitleActions = (
    <Flex align="center" gap={8} wrap>
      {canManage && (
        <Button icon={<EditOutlined />} onClick={() => setOpenEditForm(true)}>
          Edit
        </Button>
      )}
      <Button icon={<TeamOutlined />} onClick={() => setOpenMembers(true)}>
        Participants ({members.length})
      </Button>
      {isActive && (
        <Button icon={<LinkOutlined />} onClick={handleCopyInviteLink}>
          Copy Invite Link
        </Button>
      )}
      {exportRows.length > 0 && (
        <Button icon={<DownloadOutlined />} onClick={handleExportCsv}>
          Export CSV
        </Button>
      )}
      {/* Presence lives above the session sidebar, not here — see
          ConnectedParticipants. */}
    </Flex>
  )

  return (
    <RecordShell
      record={{
        name: session.name,
        recordKey: String(session.key),
        subtitle: 'Planning Poker',
        parent: sessionParent(
          session.host,
          hostDesk,
          worksHostDesk,
        ),
        tags: pageTitleTags,
        actions: pageTitleActions,
      }}
    >
      <div className={styles.pageContainer} style={cssVars}>
        <div className={styles.presenceRow}>
          <Flex align="center" justify="space-between" gap={12} wrap>
            {isActive ? (
              <Flex align="center" gap={16} wrap>
                <SessionMembershipBar
                  session={session}
                  member={myMember}
                  canJoin={!!currentEmployeeId}
                />
                {!canManage && (
                  <FollowFacilitatorSwitch
                    following={following}
                    onChange={handleFollowingChange}
                  />
                )}
              </Flex>
            ) : (
              <span />
            )}
            <PresenceAvatars participants={connectedParticipants} />
          </Flex>
        </div>
        <div
          className={`${styles.pageLayout} ${isMobile ? styles.pageLayoutMobile : ''}`}
        >
          <div className={styles.centerColumn}>
            {centerViewMode === 'lobby' && (
              <>
                <PokerLobbyState
                  isActive={isActive}
                  canManage={canManage}
                  sessionId={session.id}
                  sessionKey={session.key}
                />
                {/* The sidebar that offers this is not shown until a round exists. */}
                {isActive && canManage && (
                  <Flex justify="center" style={{ paddingTop: 12 }}>
                    <AddDeskRequestsButton session={session} />
                  </Flex>
                )}
              </>
            )}

            {centerViewMode === 'active' && activeRound && (
              <Flex
                vertical
                gap={16}
                align="center"
                // Bottom only: RecordShell frames the page and the presence row
                // sits above, so top padding here just doubles the gap.
                style={{ paddingBottom: isMobile ? 12 : 24 }}
              >
                <RoundLabelHeader
                  round={activeRound}
                  sessionId={session.id}
                  sessionKey={session.key}
                  canManage={canManage && isActive}
                  linkSubject={worksHostDesk}
                />

                <div className={styles.votingCardPanel}>
                  <ParticipantCards
                    participants={roundParticipants}
                    votes={activeRound.votes}
                    isRevealed={
                      activeRound.status === 'Revealed' ||
                      activeRound.status === 'Accepted'
                    }
                  />

                  <VotingActions
                    round={activeRound}
                    sessionId={session.id}
                    sessionKey={session.key}
                    estimationScaleValues={
                      session.estimationScaleVersion?.values.map(
                        (v) => v.value,
                      ) ?? []
                    }
                    canManage={canManage && isActive}
                    onConsensusSet={handleConsensusSet}
                  />
                </div>

                {(activeRound.status === 'Revealed' ||
                  activeRound.status === 'Accepted') && (
                  <ResultsPanel votes={activeRound.votes} />
                )}

                {/* Joining is explained by the membership bar. */}
                {activeRound.status === 'Voting' &&
                  myMember?.isVoting === false && (
                    <span className={styles.yourEstimateLabel}>
                      You are not voting. Turn on Voting to estimate.
                    </span>
                  )}

                {activeRound.status === 'Voting' && myMember?.isVoting && (
                  <>
                    <Divider style={{ margin: '8px 0' }}>
                      <span className={styles.yourEstimateLabel}>
                        Your Estimate
                      </span>
                    </Divider>
                    <EstimationCardDeck
                      values={
                        session.estimationScaleVersion?.values.map(
                          (v) => v.value,
                        ) ?? []
                      }
                      selectedValue={selectedVote}
                      onSelect={handleVote}
                      disabled={isSubmitting || isWithdrawing}
                    />
                  </>
                )}
              </Flex>
            )}

            {centerViewMode === 'review' && activeRound && (
              <PokerReviewView
                round={activeRound}
                sessionId={session.id}
                sessionKey={session.key}
                canManage={canManage && isActive}
                canPublish={canManage}
                linkSubject={worksHostDesk}
                consensusIsCard={
                  session.estimationScaleVersion?.values.find(
                    (v) => v.value === activeRound.consensusEstimate,
                  )?.isEstimate === false
                }
                participants={roundParticipants}
              />
            )}

            {isMobile && centerViewMode !== 'lobby' && (
              <div style={{ padding: '12px 0' }}>
                <Button block onClick={() => setMobileSidebarOpen(true)}>
                  Session Timeline
                </Button>
              </div>
            )}
          </div>

          {isMobile ? (
            <>
              {centerViewMode === 'lobby' && isActive && (
                <LobbyParticipants
                  participants={connectedParticipants}
                  facilitatorEmployeeIds={facilitatorEmployeeIds}
                  votingEmployeeIds={votingEmployeeIds}
                  canManage={canManage}
                  isActive={isActive}
                  onComplete={handleComplete}
                  isCompleting={isCompleting}
                />
              )}
              <Drawer
                title="Session Timeline"
                placement="bottom"
                size="70vh"
                onClose={() => setMobileSidebarOpen(false)}
                open={mobileSidebarOpen}
                styles={{ body: { padding: 0 } }}
              >
                <SessionSidebar
                  session={session}
                  selectedRoundId={activeRound?.id}
                  onSelectRound={(roundId) => {
                    handleSelectRound(roundId)
                    setMobileSidebarOpen(false)
                  }}
                  onRemoveRound={handleRemoveRound}
                  onComplete={handleComplete}
                  isCompleting={isCompleting}
                  canManage={canManage}
                  isActive={isActive}
                  inline
                />
              </Drawer>
            </>
          ) : (
            <div className={styles.sidebarColumn}>
              {centerViewMode === 'lobby' && isActive ? (
                <LobbyParticipants
                  participants={connectedParticipants}
                  facilitatorEmployeeIds={facilitatorEmployeeIds}
                  votingEmployeeIds={votingEmployeeIds}
                  canManage={canManage}
                  isActive={isActive}
                  onComplete={handleComplete}
                  isCompleting={isCompleting}
                />
              ) : centerViewMode !== 'lobby' ? (
                <SessionSidebar
                  session={session}
                  selectedRoundId={activeRound?.id}
                  onSelectRound={handleSelectRound}
                  onRemoveRound={handleRemoveRound}
                  onComplete={handleComplete}
                  isCompleting={isCompleting}
                  canManage={canManage}
                  isActive={isActive}
                />
              ) : null}
            </div>
          )}
        </div>
        {openEditForm && (
          <EditPokerSessionForm
            sessionKey={session.key}
            onFormUpdate={() => setOpenEditForm(false)}
            onFormCancel={() => setOpenEditForm(false)}
          />
        )}
        <SessionMembersDrawer
          session={session}
          open={openMembers}
          onClose={() => setOpenMembers(false)}
        />
      </div>
    </RecordShell>
  )
}

const PokerSessionDetailPageWithAuthorization = requireFeatureFlag(
  authorizePage(
    PokerSessionDetailPage,
    'Permission',
    'Permissions.PokerSessions.View',
  ),
  'planning-poker',
)

export default PokerSessionDetailPageWithAuthorization
