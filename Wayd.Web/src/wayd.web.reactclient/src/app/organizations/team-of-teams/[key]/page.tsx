'use client'

import { MenuProps, Spin } from 'antd'
import dynamic from 'next/dynamic'
import { createElement, use, useState } from 'react'
import RisksGrid, {
  RisksGridProps,
} from '@/src/components/common/planning/risks-grid'
import { useDocumentTitle } from '@/src/hooks/use-document-title'
import { useFeatureFlag } from '@/src/hooks'
import { toApiResponseError } from '@/src/utils/problem-details'
import { KpiSubjectTypes } from '@/src/store/features/common/kpis-api'
import {
  EditTeamForm,
  TeamMembershipsGrid,
} from '@/src/app/organizations/_components'
import TeamMembersGrid from '@/src/app/organizations/teams/_components/team-members-grid'
import TeamCapacity from '@/src/app/organizations/_components/team-capacity/team-capacity'
import AddTeamMemberForm from '@/src/app/organizations/teams/_components/add-team-member-form'
import useAuth from '@/src/components/contexts/auth'
import {
  useGetTeamOfTeamsActivitiesQuery,
  useGetTeamOfTeamsDetailsQuery,
  useGetTeamOfTeamsMembershipsQuery,
  useGetTeamOfTeamsOperatingModelsQuery,
  useGetTeamOfTeamsRisksQuery,
  useLazyGetTeamOfTeamsActivitiesQuery,
} from '@/src/store/features/organizations/team-api'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { authorizePage } from '@/src/components/hoc'
import {
  notFound,
  usePathname,
  useRouter,
  useSearchParams,
} from 'next/navigation'
import {
  ChangeRecordOwnerButton,
  RecordOwnerSection,
} from '@/src/app/organizations/_components/ownership'
import { OwnershipSubjectTypes } from '@/src/store/features/organizations/record-owners-api'
import TeamOfTeamDetailsLoading from './loading'
import TeamOfTeamsOverview from './_components/team-of-teams-overview'
import TeamOfTeamsDependenciesSection from './_components/team-of-teams-dependencies-section'
import TeamFacts from '@/src/app/organizations/teams/[key]/_components/team-facts'
import { CreateTeamMembershipForm } from '@/src/app/organizations/_components'
import { InactiveTag, PageActions } from '@/src/components/common'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import type { ItemType } from 'antd/es/menu/interface'
import DeactivateTeamOfTeamsForm from '@/src/app/organizations/_components/deactivate-team-of-teams-form'
import TeamOfTeamsOperatingModelsGrid from './_components/team-of-teams-operating-models-grid'
import SetTeamOfTeamsOperatingModelForm from './_components/set-team-of-teams-operating-model-form'
import TeamProducts from '@/src/app/product-management/products/_components/team-products'
import ManageTeamProductsButton from '@/src/app/product-management/products/_components/manage-team-products-button'
import useCanViewTeamProducts from '@/src/app/product-management/products/_components/use-can-view-team-products'

const WorkDistributionReport = dynamic(
  () =>
    import('@/src/components/common/work/work-distribution').then((mod) => ({
      default: mod.WorkDistributionReport,
    })),
  { ssr: false, loading: () => <Spin /> },
)

const DependencyAnalysisReport = dynamic(
  () =>
    import('@/src/components/common/work/dependency-analysis').then((mod) => ({
      default: mod.DependencyAnalysisReport,
    })),
  { ssr: false, loading: () => <Spin /> },
)

const CapacityReport = dynamic(
  () => import('@/src/app/organizations/_components/capacity-report'),
  { ssr: false, loading: () => <Spin /> },
)

const KpiScorecard = dynamic(
  () => import('@/src/components/common/kpi/scorecard/kpi-scorecard'),
  { ssr: false, loading: () => <Spin /> },
)

enum TeamOfTeamsTabs {
  Overview = 'overview',
  Scorecard = 'scorecard',
  RiskManagement = 'risk-management',
  Dependencies = 'dependencies',
  Products = 'products',
  TeamMemberships = 'team-memberships',
  Ownership = 'ownership',
  Members = 'members',
  Capacity = 'capacity',
  Activities = 'activities',
  OperatingModelHistory = 'operating-model-history',
  WorkDistribution = 'work-distribution',
  DependencyAnalysis = 'dependency-analysis',
  CapacityReport = 'capacity-report',
}

const TeamOfTeamsDetailsPage = (props: {
  params: Promise<{ key: string }>
}) => {
  const { key } = use(props.params)
  const teamKey = Number(key)

  const { isEnabled: capacityEnabled } = useFeatureFlag(
    'team-capacity-management',
  )
  const { isEnabled: kpisEnabled } = useFeatureFlag('kpis')
  const { isEnabled: ownershipEnabled } = useFeatureFlag(
    'business-organizations',
  )

  useDocumentTitle('Team of Teams Details')

  // The active section lives in the URL (?section=), owned by RecordLayout.
  // Read here only to gate the queries that load lazily.
  const searchParams = useSearchParams()
  const activeTab = (searchParams.get('section') ??
    TeamOfTeamsTabs.Overview) as TeamOfTeamsTabs
  const [openCreateTeamMembershipForm, setOpenCreateTeamMembershipForm] =
    useState<boolean>(false)
  const [openAddMemberForm, setOpenAddMemberForm] = useState<boolean>(false)
  const [openDeactivateTeamForm, setOpenDeactivateTeamForm] =
    useState<boolean>(false)
  const [openSetOperatingModelForm, setOpenSetOperatingModelForm] =
    useState<boolean>(false)
  // Expensive sections do not fetch until open — including on arrival via a
  // deep link, since this reads the URL. No visited-latch: RTK Query caches by
  // args, so returning to a section serves the cached result.
  const risksQueryEnabled = activeTab === TeamOfTeamsTabs.RiskManagement
  const teamMembershipsQueryEnabled =
    activeTab === TeamOfTeamsTabs.TeamMemberships
  const [includeClosedRisks, setIncludeClosedRisks] = useState<boolean>(false)

  const { hasClaim } = useAuth()
  const canUpdateTeam = hasClaim('Permission', 'Permissions.Teams.Update')
  const canViewProducts = useCanViewTeamProducts()
  const canManageTeamMemberships = hasClaim(
    'Permission',
    'Permissions.Teams.ManageTeamMemberships',
  )

  const [isEditOpen, setIsEditOpen] = useState<boolean>(false)
  const {
    data: team,
    error,
    refetch: refetchTeam,
  } = useGetTeamOfTeamsDetailsQuery(teamKey)
  const teamNotFound = toApiResponseError(error)?.status === 404
  // A team cached before the flag was turned off still names its owner.
  const showsOwnership = ownershipEnabled && !!team?.owner
  const pathname = usePathname()
  const router = useRouter()

  // Overview's metric tiles link through to the section each one summarises.
  const goToSection = (sectionId: string) =>
    router.replace(`${pathname}?section=${sectionId}`, { scroll: false })

  const teamMembershipsQuery = useGetTeamOfTeamsMembershipsQuery(
    { teamId: team?.id ?? '', enabled: teamMembershipsQueryEnabled },
    { skip: !team?.id || !teamMembershipsQueryEnabled },
  )

  const risksQuery = useGetTeamOfTeamsRisksQuery(
    {
      id: team?.id ?? '',
      includeClosed: includeClosedRisks,
      enabled: risksQueryEnabled,
    },
    { skip: !team?.id || !risksQueryEnabled },
  )

  const activitiesQuery = useGetTeamOfTeamsActivitiesQuery(
    { idOrKey: team?.id ?? '', page: 1, pageSize: ACTIVITY_LOG_PAGE_SIZE },
    { skip: !team?.id || activeTab !== TeamOfTeamsTabs.Activities },
  )
  const [fetchActivityLogPage] = useLazyGetTeamOfTeamsActivitiesQuery()

  // Capacity and the date reports count today in the team of teams' own time zone.
  const operatingModelsQuery = useGetTeamOfTeamsOperatingModelsQuery(
    team?.id ?? '',
    {
      skip:
        !team?.id ||
        (activeTab !== TeamOfTeamsTabs.Capacity &&
          activeTab !== TeamOfTeamsTabs.CapacityReport &&
          activeTab !== TeamOfTeamsTabs.WorkDistribution &&
          activeTab !== TeamOfTeamsTabs.DependencyAnalysis),
    },
  )
  const currentTimeZone = operatingModelsQuery.data?.find(
    (m) => m.isCurrent,
  )?.timeZone

  const activityLog = useActivityLog({
    idOrKey: team?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `team-of-teams-${team?.code ?? teamKey}-activity`,
  })

  const onIncludeClosedRisksChanged = (includeClosed: boolean) => {
    setIncludeClosedRisks(includeClosed)
  }

  const actionsMenuItems: MenuProps['items'] = (() => {
    const items: ItemType[] = []

    if (canUpdateTeam) {
      items.push({
        key: 'edit',
        label: 'Edit',
        onClick: () => setIsEditOpen(true),
      })

      if (team?.isActive === true) {
        items.push({
          key: 'deactivate',
          label: 'Deactivate',
          onClick: () => setOpenDeactivateTeamForm(true),
        })
      }
    }

    if (
      team?.isActive === true &&
      (canUpdateTeam || canManageTeamMemberships)
    ) {
      const teamManagementChildren: ItemType[] = []

      if (canUpdateTeam) {
        teamManagementChildren.push({
          key: 'add-member',
          label: 'Add Member',
          onClick: () => setOpenAddMemberForm(true),
        })
      }

      if (canManageTeamMemberships) {
        teamManagementChildren.push({
          key: 'add-team-membership',
          label: 'Add Team Membership',
          onClick: () => setOpenCreateTeamMembershipForm(true),
        })
      }

      items.push({ type: 'divider', key: 'divider-team-management' })
      items.push({
        type: 'group',
        label: 'Team Management',
        children: teamManagementChildren,
      })
    }

    if (canUpdateTeam) {
      items.push({ type: 'divider', key: 'divider-operating-model' })
      items.push({
        type: 'group',
        label: 'Operating Model',
        children: [
          {
            key: 'set-operating-model',
            label: 'Set Operating Model',
            title: 'Sets a new operating model for the team of teams',
            onClick: () => setOpenSetOperatingModelForm(true),
          },
        ],
      })
    }

    return items
  })()
  const renderSectionContent = (activeTab: TeamOfTeamsTabs) => {
    switch (activeTab) {
      case TeamOfTeamsTabs.Overview:
        return (
          <TeamOfTeamsOverview team={team!} onNavigateToSection={goToSection} />
        )
      case TeamOfTeamsTabs.Products:
        return canViewProducts ? <TeamProducts teamId={team!.id} /> : null
      case TeamOfTeamsTabs.RiskManagement:
        return createElement(RisksGrid, {
          risks: risksQuery.data ?? [],
          updateIncludeClosed: onIncludeClosedRisksChanged,
          isLoadingRisks: risksQuery.isLoading,
          refreshRisks: risksQuery.refetch,
          newRisksAllowed: true,
          teamId: team?.id,
          hideTeamColumn: true,
          persistStateKey: 'team-of-teams-risks',
        } as RisksGridProps)
      case TeamOfTeamsTabs.TeamMemberships:
        return createElement(TeamMembershipsGrid, {
          teamId: team?.id ?? '',
          teamMemberships: teamMembershipsQuery.data,
          isLoading: teamMembershipsQuery.isLoading,
          refetch: teamMembershipsQuery.refetch,
          teamType: 'Team of Teams',
        })
      case TeamOfTeamsTabs.Ownership:
        return showsOwnership ? (
          <RecordOwnerSection
            subject={{
              subjectType: OwnershipSubjectTypes.Team,
              subjectId: team!.id,
            }}
          />
        ) : null
      case TeamOfTeamsTabs.Dependencies:
        return team ? (
          <TeamOfTeamsDependenciesSection
            teamOfTeamsId={team.id}
            teamOfTeamsKey={team.key}
          />
        ) : null
      case TeamOfTeamsTabs.Scorecard:
        return kpisEnabled && team ? (
          <KpiScorecard
            subject={{ subjectType: KpiSubjectTypes.Team, subjectId: team.id }}
          />
        ) : null
      case TeamOfTeamsTabs.Members:
        return (
          <TeamMembersGrid teamId={team?.id ?? ''} teamType="TeamOfTeams" />
        )
      // Like the reports below, it reads its default range once, so it waits for the zone.
      case TeamOfTeamsTabs.Capacity:
        if (!capacityEnabled) return null
        return operatingModelsQuery.isLoading ? (
          <Spin />
        ) : (
          <TeamCapacity
            key={currentTimeZone}
            team={{
              id: team!.id,
              name: team!.name,
              isActive: team!.isActive,
            }}
            teamType="TeamOfTeams"
            timeZone={currentTimeZone}
          />
        )
      case TeamOfTeamsTabs.Activities:
        return <ActivityLogTimeline {...activityLog.timelineProps} />
      case TeamOfTeamsTabs.OperatingModelHistory:
        return (
          <TeamOfTeamsOperatingModelsGrid
            teamId={team!.id}
            canUpdate={canUpdateTeam}
          />
        )
      // The reports read their default range once, so they wait for the zone and start afresh when it changes.
      case TeamOfTeamsTabs.WorkDistribution:
        return operatingModelsQuery.isLoading ? (
          <Spin />
        ) : (
          <WorkDistributionReport
            key={currentTimeZone}
            teamType="team-of-teams"
            teamCode={team!.code}
            timeZone={currentTimeZone}
          />
        )
      case TeamOfTeamsTabs.DependencyAnalysis:
        return operatingModelsQuery.isLoading ? (
          <Spin />
        ) : (
          <DependencyAnalysisReport
            key={currentTimeZone}
            teamType="team-of-teams"
            teamCode={team!.code}
            timeZone={currentTimeZone}
          />
        )
      case TeamOfTeamsTabs.CapacityReport:
        if (!capacityEnabled) return null
        return operatingModelsQuery.isLoading ? (
          <Spin />
        ) : (
          <CapacityReport
            key={currentTimeZone}
            teamId={team!.id}
            teamType="TeamOfTeams"
            timeZone={currentTimeZone}
          />
        )
      default:
        return null
    }
  }

  const sections: RecordSection[] = [
    { id: TeamOfTeamsTabs.Overview, label: 'Overview' },
    ...(kpisEnabled
      ? [{ id: TeamOfTeamsTabs.Scorecard, label: 'Scorecard' }]
      : []),
    ...(canViewProducts
      ? [{ id: TeamOfTeamsTabs.Products, label: 'Products' }]
      : []),
    { id: TeamOfTeamsTabs.RiskManagement, label: 'Risks' },
    { id: TeamOfTeamsTabs.Dependencies, label: 'Dependencies' },
    { id: TeamOfTeamsTabs.Members, label: 'Members' },
    ...(capacityEnabled
      ? [{ id: TeamOfTeamsTabs.Capacity, label: 'Capacity' }]
      : []),
    { id: TeamOfTeamsTabs.TeamMemberships, label: 'Team Memberships' },
    ...(showsOwnership
      ? [{ id: TeamOfTeamsTabs.Ownership, label: 'Ownership' }]
      : []),
    { id: TeamOfTeamsTabs.Activities, label: 'Activity' },
  ]

  const reports: RecordSection[] = [
    {
      id: TeamOfTeamsTabs.WorkDistribution,
      label: 'Work Distribution',
      // The report renders its own title alongside its controls.
      hideHeading: true,
    },
    {
      id: TeamOfTeamsTabs.DependencyAnalysis,
      label: 'Dependency Analysis',
      hideHeading: true,
    },
    ...(capacityEnabled
      ? [
          {
            id: TeamOfTeamsTabs.CapacityReport,
            label: 'Capacity Report',
            hideHeading: true,
          },
        ]
      : []),
    {
      id: TeamOfTeamsTabs.OperatingModelHistory,
      label: 'Operating Model History',
    },
  ]

  const onCreateTeamMembershipFormClosed = (wasSaved: boolean) => {
    setOpenCreateTeamMembershipForm(false)
    if (wasSaved) {
      refetchTeam()
    }
  }

  const onDeactivateTeamFormClosed = (wasSaved: boolean) => {
    setOpenDeactivateTeamForm(false)
    if (wasSaved) {
      refetchTeam()
    }
  }

  if (teamNotFound) {
    return notFound()
  }

  // Sections dereference `team` directly, and RecordLayout renders the active
  // section immediately — including on a deep link straight into one, which
  // arrives before the query resolves. Hold the page until the record loads
  // rather than making every section null-safe.
  if (!team) {
    return <TeamOfTeamDetailsLoading />
  }

  const teamName = !team
    ? undefined
    : team.isActive
      ? team?.name
      : `${team?.name} (Inactive)`

  return (
    <>
      <RecordLayout
        sections={sections}
        reports={reports}
        defaultSection={TeamOfTeamsTabs.Overview}
        record={{
          name: teamName,
          subtitle: 'Team of Teams Details',
          // Teams and teams-of-teams share one list — getTeams merges both
          // and the grid has a Type column. There is no
          // /organizations/team-of-teams route to link back to.
          parent: { label: 'Teams', href: '/organizations/teams' },
          // The code, not the numeric key: it is what people say out loud, and the
          // numeric key is carried in the record facts rail.
          recordKey: team.code,
          tags: <InactiveTag isActive={team.isActive ?? false} />,
          actions: <PageActions actionItems={actionsMenuItems} />,
        }}
        facts={<TeamFacts team={team} hasChildTeams />}
        sectionActions={
          activeTab === TeamOfTeamsTabs.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : activeTab === TeamOfTeamsTabs.Products && canViewProducts ? (
            <ManageTeamProductsButton teamId={team!.id} teamName={team.name} />
          ) : activeTab === TeamOfTeamsTabs.Ownership && showsOwnership ? (
            <ChangeRecordOwnerButton
              subject={{
                subjectType: OwnershipSubjectTypes.Team,
                subjectId: team.id,
              }}
            />
          ) : undefined
        }
      >
        {(section) => renderSectionContent(section as TeamOfTeamsTabs)}
      </RecordLayout>
      {isEditOpen && team && canUpdateTeam && (
        <EditTeamForm
          team={team}
          open={isEditOpen}
          onClose={() => setIsEditOpen(false)}
        />
      )}
      {openCreateTeamMembershipForm && (
        <CreateTeamMembershipForm
          teamId={team!.id!}
          teamType={'Team of Teams'}
          onFormCreate={() => onCreateTeamMembershipFormClosed(true)}
          onFormCancel={() => onCreateTeamMembershipFormClosed(false)}
        />
      )}
      {openDeactivateTeamForm && (
        <DeactivateTeamOfTeamsForm
          team={team!}
          onFormComplete={() => onDeactivateTeamFormClosed(true)}
          onFormCancel={() => onDeactivateTeamFormClosed(false)}
        />
      )}
      {openSetOperatingModelForm && (
        <SetTeamOfTeamsOperatingModelForm
          teamId={team.id}
          onFormComplete={() => setOpenSetOperatingModelForm(false)}
          onFormCancel={() => setOpenSetOperatingModelForm(false)}
        />
      )}
      {openAddMemberForm && team?.isActive && (
        <AddTeamMemberForm
          teamId={team.id!}
          teamType="TeamOfTeams"
          onFormComplete={() => setOpenAddMemberForm(false)}
          onFormCancel={() => setOpenAddMemberForm(false)}
        />
      )}
    </>
  )
}

const TeamOfTeamsDetailsPageWithAuthorization = authorizePage(
  TeamOfTeamsDetailsPage,
  'Permission',
  'Permissions.Teams.View',
)

export default TeamOfTeamsDetailsPageWithAuthorization
