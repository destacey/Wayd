'use client'

import { MenuProps, Spin } from 'antd'
import { createElement, use, useEffect, useState } from 'react'
import RisksGrid, {
  RisksGridProps,
} from '@/src/components/common/planning/risks-grid'
import { useDocumentTitle } from '@/src/hooks/use-document-title'
import { useFeatureFlag } from '@/src/hooks'
import { toApiResponseError } from '@/src/utils/problem-details'
import { KpiSubjectTypes } from '@/src/store/features/common/kpis-api'
import {
  MetricSubjectTypes,
  useGetMetricSetQuery,
} from '@/src/store/features/common/metrics-api'
import { TeamThroughputForecastReport } from '@/src/components/common/forecasting'
import useAuth from '@/src/components/contexts/auth'
import {
  useGetTeamActivitiesQuery,
  useLazyGetTeamActivitiesQuery,
  useGetTeamDetailsQuery,
  useGetTeamHasEverBeenScrumQuery,
  useGetTeamMembershipsQuery,
  useGetTeamRisksQuery,
} from '@/src/store/features/organizations/team-api'
import { authorizePage } from '@/src/components/hoc'
import {
  notFound,
  usePathname,
  useRouter,
  useSearchParams,
} from 'next/navigation'
import TeamDependencyManagement from '@/src/app/organizations/teams/_components/team-dependency-management'
import type { ItemType } from 'antd/es/menu/interface'
import { InactiveTag, PageActions } from '@/src/components/common'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import DeactivateTeamForm from '@/src/app/organizations/_components/deactivate-team-form'
import TeamSprints from '@/src/app/organizations/teams/_components/team-sprints'
import dynamic from 'next/dynamic'
import {
  SetTeamOperatingModelForm,
  TeamOperatingModelsGrid,
  EditTeamOperatingModelForm,
} from '@/src/app/organizations/teams/_components'
import { Methodology } from '@/src/services/api/wayd.schemas'
import {
  CreateTeamMembershipForm,
  EditTeamForm,
  TeamMembershipsGrid,
} from '@/src/app/organizations/_components'
import TeamMembersGrid from '@/src/app/organizations/teams/_components/team-members-grid'
import TeamCapacity from '@/src/app/organizations/_components/team-capacity/team-capacity'
import {
  ChangeRecordOwnerButton,
  RecordOwnerSection,
} from '@/src/app/organizations/_components/ownership'
import { OwnershipSubjectTypes } from '@/src/store/features/organizations/record-owners-api'
import TeamDetailsLoading from './loading'
import TeamOverview from './_components/team-overview'
import TeamFacts from '@/src/app/organizations/teams/[key]/_components/team-facts'
import AddTeamMemberForm from '@/src/app/organizations/teams/_components/add-team-member-form'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import TeamProducts from '@/src/app/product-management/products/_components/team-products'
import ManageTeamProductsButton from '@/src/app/product-management/products/_components/manage-team-products-button'
import useCanViewTeamProducts from '@/src/app/product-management/products/_components/use-can-view-team-products'

import {
  CYCLE_TIME_REPORT_START_PARAMS,
  parseCycleTimeReportStart,
} from '@/src/components/common/work/cycle-time-report.start'
import {
  parseMetricWindowStart,
  WINDOW_PARAM,
} from '@/src/components/common/work/team-metric-window.start'
import {
  MAX_SPRINT_WINDOW,
  MIN_SPRINT_WINDOW,
} from '@/src/components/common/work/sprint-metrics/team-sprint-metrics-formatting'
import {
  MAX_PERIOD_WINDOW,
  MIN_PERIOD_WINDOW,
} from '@/src/components/common/work/cadence-metrics/team-cadence-metrics-formatting'

// Where a metric card opens a report; they belong to that one visit.
const REPORT_START_PARAMS = [...CYCLE_TIME_REPORT_START_PARAMS, WINDOW_PARAM]

const CycleTimeReport = dynamic(
  () =>
    import('@/src/components/common/work/cycle-time-report').then((mod) => ({
      default: mod.CycleTimeReport,
    })),
  { ssr: false, loading: () => <Spin /> },
)

const BacklogHealthReport = dynamic(
  () =>
    import('@/src/components/common/work/backlog-health/backlog-health-report').then(
      (mod) => ({
        default: mod.BacklogHealthReport,
      }),
    ),
  { ssr: false, loading: () => <Spin /> },
)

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

const TeamSprintMetricsReport = dynamic(
  () =>
    import('@/src/components/common/work/sprint-metrics').then((mod) => ({
      default: mod.TeamSprintMetricsReport,
    })),
  { ssr: false, loading: () => <Spin /> },
)

const TeamCadenceMetricsReport = dynamic(
  () =>
    import('@/src/components/common/work/cadence-metrics').then((mod) => ({
      default: mod.TeamCadenceMetricsReport,
    })),
  { ssr: false, loading: () => <Spin /> },
)

const TeamBacklog = dynamic(
  () => import('@/src/app/organizations/teams/_components/team-backlog'),
  {
    ssr: false,
    loading: () => <Spin />,
  },
)

const KpiScorecard = dynamic(
  () => import('@/src/components/common/kpi/scorecard/kpi-scorecard'),
  { ssr: false, loading: () => <Spin /> },
)

enum TeamTabs {
  Overview = 'overview',
  Scorecard = 'scorecard',
  Backlog = 'backlog',
  Sprints = 'sprints',
  DependencyManagement = 'dependency-management',
  Products = 'products',
  RiskManagement = 'risk-management',
  TeamMemberships = 'team-memberships',
  Ownership = 'ownership',
  Members = 'members',
  Capacity = 'capacity',
  OperatingModelHistory = 'operating-model-history',
  CycleTimeReport = 'cycle-time-report',
  BacklogHealth = 'backlog-health',
  WorkDistribution = 'work-distribution',
  DependencyAnalysis = 'dependency-analysis',
  CapacityReport = 'capacity-report',
  ThroughputForecast = 'throughput-forecast',
  SprintMetrics = 'sprint-metrics',
  Velocity = 'velocity',
  Activities = 'activities',
}

const TeamDetailsPage = (props: { params: Promise<{ key: string }> }) => {
  const { key } = use(props.params)
  const teamKey = Number(key)

  const { isEnabled: forecastingEnabled } = useFeatureFlag(
    'delivery-forecasting',
  )
  const { isEnabled: capacityEnabled } = useFeatureFlag(
    'team-capacity-management',
  )
  const { isEnabled: kpisEnabled } = useFeatureFlag('kpis')
  const { isEnabled: ownershipEnabled } = useFeatureFlag(
    'business-organizations',
  )

  // The active section lives in the URL (?section=), owned by RecordLayout.
  // Read here only to enable the queries that load lazily on first visit.
  const searchParams = useSearchParams()
  const activeTab = (searchParams.get('section') ??
    TeamTabs.Overview) as TeamTabs

  const [openCreateTeamMembershipForm, setOpenCreateTeamMembershipForm] =
    useState<boolean>(false)
  const [openAddMemberForm, setOpenAddMemberForm] = useState<boolean>(false)
  const [openDeactivateTeamForm, setOpenDeactivateTeamForm] =
    useState<boolean>(false)
  const [openSetOperatingModelForm, setOpenSetOperatingModelForm] =
    useState<boolean>(false)
  const [openUpdateOperatingModelForm, setOpenUpdateOperatingModelForm] =
    useState<boolean>(false)
  const [includeClosedRisks, setIncludeClosedRisks] = useState<boolean>(false)
  const [configuringMetrics, setConfiguringMetrics] = useState<boolean>(false)

  // Expensive sections do not fetch until their section is open — including on
  // arrival via a deep link, since this reads the URL rather than a click.
  // No "have I visited this" latch is needed: RTK Query caches by args, so
  // returning to a section serves the cached result instead of refetching.
  const risksQueryEnabled = activeTab === TeamTabs.RiskManagement
  const teamMembershipsQueryEnabled = activeTab === TeamTabs.TeamMemberships
  const activitiesQueryEnabled = activeTab === TeamTabs.Activities

  const { hasPermissionClaim } = useAuth()
  const canUpdateTeam = hasPermissionClaim('Permissions.Teams.Update')
  const canViewProducts = useCanViewTeamProducts()
  const canManageTeamMemberships = hasPermissionClaim(
    'Permissions.Teams.ManageTeamMemberships',
  )

  const [isEditOpen, setIsEditOpen] = useState<boolean>(false)
  const {
    data: team,
    error,
    refetch: refetchTeam,
  } = useGetTeamDetailsQuery(teamKey)
  const teamNotFound = toApiResponseError(error)?.status === 404
  // A team cached before the flag was turned off still names its owner.
  const showsOwnership = ownershipEnabled && !!team?.owner
  const pathname = usePathname()
  const router = useRouter()
  const isScrumTeam = team?.operatingModel?.methodology === Methodology.Scrum
  // A Kanban team reports velocity by its cadence; a Scrum team's sprints are its cadence.
  const hasCadence = !!team?.operatingModel?.cadenceWeeks

  const { data: hasEverBeenScrum } = useGetTeamHasEverBeenScrumQuery(
    team?.id ?? '',
    {
      skip: !team?.id,
    },
  )

  // The same query the Overview's metrics read, so the two share one request;
  // only the set knows whether this user may change the team's metrics.
  const { data: metricSet } = useGetMetricSetQuery(
    { subjectType: MetricSubjectTypes.Team, subjectId: team?.id ?? '' },
    { skip: !team?.id },
  )

  const teamMembershipsQuery = useGetTeamMembershipsQuery(
    { teamId: team?.id ?? '', enabled: teamMembershipsQueryEnabled },
    { skip: !team?.id || !teamMembershipsQueryEnabled },
  )

  useDocumentTitle(`${team?.code ?? teamKey} - Team Details`)

  const risksQuery = useGetTeamRisksQuery(
    {
      id: team?.id ?? '',
      includeClosed: includeClosedRisks,
      enabled: risksQueryEnabled,
    },
    { skip: !team?.id || !risksQueryEnabled },
  )

  const activitiesQuery = useGetTeamActivitiesQuery(
    { idOrKey: team?.id ?? '', page: 1, pageSize: ACTIVITY_LOG_PAGE_SIZE },
    { skip: !team?.id || !activitiesQueryEnabled },
  )
  const [fetchActivityLogPage] = useLazyGetTeamActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: team?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `team-${team?.code ?? teamKey}-activity`,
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

    if (canUpdateTeam && team?.isActive === true) {
      const operatingModelChildren: ItemType[] = []

      if (team?.operatingModel) {
        operatingModelChildren.push({
          key: 'update-operating-model',
          label: 'Update Operating Model',
          title: 'Updates the current operating model for the team',
          onClick: () => setOpenUpdateOperatingModelForm(true),
        })
      }

      operatingModelChildren.push({
        key: 'set-operating-model',
        label: 'Set Operating Model',
        title: 'Sets a new operating model for the team',
        onClick: () => setOpenSetOperatingModelForm(true),
      })

      items.push({ type: 'divider', key: 'divider-operating-model' })
      items.push({
        type: 'group',
        label: 'Operating Model',
        children: operatingModelChildren,
      })
    }

    if (metricSet?.canManage) {
      items.push({ type: 'divider', key: 'divider-metrics' })
      items.push({
        type: 'group',
        label: 'Metrics',
        children: [
          {
            key: 'configure-metrics',
            label: 'Configure Metrics',
            title: 'Chooses the metrics shown on the Overview',
            // The drawer belongs to the Overview's metrics, so it opens there,
            // where a change shows as it is made.
            onClick: () => {
              if (activeTab !== TeamTabs.Overview)
                goToSection(TeamTabs.Overview)
              setConfiguringMetrics(true)
            },
          },
        ],
      })
    }

    // Reports are permanent entries in the rail's Reports group, so they are
    // not repeated here — the menu is for actions, not navigation.

    return items
  })()
  // Overview's metric tiles link through to the section each one summarises.
  // Extra parameters say how the section opens, such as a report's range.
  const goToSection = (sectionId: string, params?: Record<string, string>) =>
    router.replace(
      `${pathname}?${new URLSearchParams({ section: sectionId, ...params })}`,
      { scroll: false },
    )

  const renderSectionContent = (activeTab: TeamTabs) => {
    switch (activeTab) {
      case TeamTabs.Overview:
        return (
          <TeamOverview
            team={team!}
            hasEverBeenScrum={hasEverBeenScrum === true}
            onNavigateToSection={goToSection}
            capacityEnabled={capacityEnabled}
            configuringMetrics={configuringMetrics}
            onMetricsConfigured={() => setConfiguringMetrics(false)}
          />
        )
      case TeamTabs.Backlog:
        return (
          <TeamBacklog
            teamId={team!.id!}
            sizingMethod={team!.operatingModel?.sizingMethod}
          />
        )
      case TeamTabs.Sprints:
        return <TeamSprints teamId={team!.id!} />
      case TeamTabs.DependencyManagement:
        return <TeamDependencyManagement team={team!} />
      case TeamTabs.Products:
        return canViewProducts ? <TeamProducts teamId={team!.id!} /> : null
      case TeamTabs.RiskManagement:
        return createElement(RisksGrid, {
          risks: risksQuery.data ?? [],
          updateIncludeClosed: onIncludeClosedRisksChanged,
          isLoadingRisks: risksQuery.isLoading,
          refreshRisks: risksQuery.refetch,
          newRisksAllowed: true,
          teamId: team!.id!,
          hideTeamColumn: true,
          persistStateKey: 'team-risks',
        } as RisksGridProps)
      case TeamTabs.TeamMemberships:
        return createElement(TeamMembershipsGrid, {
          teamId: team!.id!,
          teamMemberships: teamMembershipsQuery.data,
          isLoading: teamMembershipsQuery.isLoading,
          refetch: teamMembershipsQuery.refetch,
          teamType: 'Team',
        })
      case TeamTabs.Ownership:
        return showsOwnership ? (
          <RecordOwnerSection
            subject={{
              subjectType: OwnershipSubjectTypes.Team,
              subjectId: team!.id,
            }}
          />
        ) : null
      case TeamTabs.OperatingModelHistory:
        return (
          <TeamOperatingModelsGrid
            teamId={team!.id!}
            canUpdate={canUpdateTeam}
          />
        )
      case TeamTabs.Scorecard:
        return kpisEnabled ? (
          <KpiScorecard
            subject={{ subjectType: KpiSubjectTypes.Team, subjectId: team!.id }}
          />
        ) : null
      case TeamTabs.Members:
        return <TeamMembersGrid teamId={team!.id!} teamType="Team" />
      case TeamTabs.Capacity:
        return capacityEnabled ? (
          <TeamCapacity
            team={{
              id: team!.id,
              name: team!.name,
              isActive: team!.isActive,
            }}
            teamType="Team"
            timeZone={team!.operatingModel?.timeZone}
            cadence={
              team!.operatingModel?.cadenceWeeks &&
              team!.operatingModel.cadenceAnchor
                ? {
                    weeks: team!.operatingModel.cadenceWeeks,
                    anchor: team!.operatingModel.cadenceAnchor,
                  }
                : undefined
            }
          />
        ) : null
      case TeamTabs.CycleTimeReport:
        return (
          <CycleTimeReport
            teamCode={team!.code}
            teamId={team!.id}
            timeZone={team!.operatingModel?.timeZone}
            start={parseCycleTimeReportStart(searchParams)}
          />
        )
      case TeamTabs.BacklogHealth:
        return <BacklogHealthReport teamCode={team!.code} />
      case TeamTabs.ThroughputForecast:
        return <TeamThroughputForecastReport teamCode={team!.code} />
      case TeamTabs.SprintMetrics:
        return (
          <TeamSprintMetricsReport
            teamId={team!.id!}
            velocityBySprints={isScrumTeam}
            start={parseMetricWindowStart(
              searchParams,
              MIN_SPRINT_WINDOW,
              MAX_SPRINT_WINDOW,
            )}
          />
        )
      case TeamTabs.Velocity:
        return (
          <TeamCadenceMetricsReport
            teamId={team!.id!}
            start={parseMetricWindowStart(
              searchParams,
              MIN_PERIOD_WINDOW,
              MAX_PERIOD_WINDOW,
            )}
          />
        )
      case TeamTabs.WorkDistribution:
        return (
          // A new zone changes the report's default range, which it reads once.
          <WorkDistributionReport
            key={team!.operatingModel?.timeZone}
            teamType="team"
            teamCode={team!.code}
            timeZone={team!.operatingModel?.timeZone}
          />
        )
      case TeamTabs.DependencyAnalysis:
        return (
          <DependencyAnalysisReport
            key={team!.operatingModel?.timeZone}
            teamType="team"
            teamCode={team!.code}
            timeZone={team!.operatingModel?.timeZone}
          />
        )
      case TeamTabs.CapacityReport:
        return capacityEnabled ? (
          <CapacityReport
            teamId={team!.id}
            teamType="Team"
            timeZone={team!.operatingModel?.timeZone}
            cadence={
              team!.operatingModel?.cadenceWeeks &&
              team!.operatingModel.cadenceAnchor
                ? {
                    weeks: team!.operatingModel.cadenceWeeks,
                    anchor: team!.operatingModel.cadenceAnchor,
                  }
                : undefined
            }
            hasSprints={hasEverBeenScrum === true}
          />
        ) : null
      case TeamTabs.Activities:
        return <ActivityLogTimeline {...activityLog.timelineProps} />
      default:
        return null
    }
  }

  // Sprints and Sprint Metrics mean something only for a team that has run Scrum;
  // a deep link to either otherwise lands on the default section, not an empty one.
  useEffect(() => {
    if (
      (activeTab === TeamTabs.Sprints ||
        activeTab === TeamTabs.SprintMetrics) &&
      hasEverBeenScrum === false
    ) {
      router.replace(pathname, { scroll: false })
    }
  }, [activeTab, hasEverBeenScrum, router, pathname])

  useEffect(() => {
    if (activeTab === TeamTabs.Velocity && team && !hasCadence) {
      router.replace(pathname, { scroll: false })
    }
  }, [activeTab, team, hasCadence, router, pathname])

  const sections: RecordSection[] = (() => {
    const items: RecordSection[] = [
      { id: TeamTabs.Overview, label: 'Overview' },
      ...(kpisEnabled ? [{ id: TeamTabs.Scorecard, label: 'Scorecard' }] : []),
      { id: TeamTabs.Backlog, label: 'Backlog' },
    ]
    if (hasEverBeenScrum === true) {
      items.push({ id: TeamTabs.Sprints, label: 'Sprints' })
    }
    items.push(
      { id: TeamTabs.DependencyManagement, label: 'Dependencies' },
      ...(canViewProducts
        ? [{ id: TeamTabs.Products, label: 'Products' }]
        : []),
      { id: TeamTabs.RiskManagement, label: 'Risks' },
      { id: TeamTabs.Members, label: 'Members' },
      ...(capacityEnabled
        ? [{ id: TeamTabs.Capacity, label: 'Capacity' }]
        : []),
      { id: TeamTabs.TeamMemberships, label: 'Team Memberships' },
      ...(showsOwnership
        ? [{ id: TeamTabs.Ownership, label: 'Ownership' }]
        : []),
      { id: TeamTabs.Activities, label: 'Activity' },
    )
    return items
  })()

  // Reports are a named group in the rail, addressable by URL like any other
  // section.
  const reports: RecordSection[] = [
    ...(hasEverBeenScrum === true
      ? [
          {
            id: TeamTabs.SprintMetrics,
            label: 'Sprint Metrics',
            hideHeading: true,
          },
        ]
      : []),
    ...(hasCadence
      ? [{ id: TeamTabs.Velocity, label: 'Velocity', hideHeading: true }]
      : []),
    {
      id: TeamTabs.CycleTimeReport,
      label: 'Cycle Time',
      // The report renders its own title alongside its controls.
      hideHeading: true,
    },
    {
      id: TeamTabs.BacklogHealth,
      label: 'Backlog Health',
      hideHeading: true,
    },
    {
      id: TeamTabs.WorkDistribution,
      label: 'Work Distribution',
      hideHeading: true,
    },
    {
      id: TeamTabs.DependencyAnalysis,
      label: 'Dependency Analysis',
      hideHeading: true,
    },
    ...(capacityEnabled
      ? [
          {
            id: TeamTabs.CapacityReport,
            label: 'Capacity Report',
            hideHeading: true,
          },
        ]
      : []),
    ...(forecastingEnabled
      ? [{ id: TeamTabs.ThroughputForecast, label: 'Throughput Forecast' }]
      : []),
    { id: TeamTabs.OperatingModelHistory, label: 'Operating Model History' },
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

  const onSetOperatingModelFormClosed = (wasSaved: boolean) => {
    setOpenSetOperatingModelForm(false)
    if (wasSaved) {
      refetchTeam()
    }
  }

  const onUpdateOperatingModelFormClosed = (wasSaved: boolean) => {
    setOpenUpdateOperatingModelForm(false)
    if (wasSaved) {
      refetchTeam()
    }
  }

  if (teamNotFound) {
    return notFound()
  }

  // Sections dereference `team` directly, and RecordLayout renders the active
  // section immediately — including on a deep link straight to ?section=backlog,
  // which arrives before the query resolves. Hold the whole page until the
  // record is loaded rather than making every section null-safe.
  if (!team) {
    return <TeamDetailsLoading />
  }

  return (
    <>
      <RecordLayout
        sections={sections}
        reports={reports}
        defaultSection={TeamTabs.Overview}
        startParams={REPORT_START_PARAMS}
        record={{
          name: team.name,
          subtitle: 'Team Details',
          parent: { label: 'Teams', href: '/organizations/teams' },
          // The code, not the numeric key — it is what people say out loud,
          // and the numeric key is carried in the record facts rail.
          recordKey: team.code,
          tags: <InactiveTag isActive={team.isActive ?? false} />,
          actions: <PageActions actionItems={actionsMenuItems} />,
        }}
        sectionActions={
          activeTab === TeamTabs.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : activeTab === TeamTabs.Products && canViewProducts ? (
            <ManageTeamProductsButton teamId={team!.id!} teamName={team.name} />
          ) : activeTab === TeamTabs.Ownership && showsOwnership ? (
            <ChangeRecordOwnerButton
              subject={{
                subjectType: OwnershipSubjectTypes.Team,
                subjectId: team.id,
              }}
            />
          ) : undefined
        }
        facts={<TeamFacts team={team} operatingModel={team.operatingModel} />}
      >
        {(section) => renderSectionContent(section as TeamTabs)}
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
          teamType={'Team'}
          onFormCreate={() => onCreateTeamMembershipFormClosed(true)}
          onFormCancel={() => onCreateTeamMembershipFormClosed(false)}
        />
      )}
      {openDeactivateTeamForm && (
        <DeactivateTeamForm
          team={team!}
          onFormComplete={() => onDeactivateTeamFormClosed(true)}
          onFormCancel={() => onDeactivateTeamFormClosed(false)}
        />
      )}
      {openSetOperatingModelForm && team && (
        <SetTeamOperatingModelForm
          teamId={team.id}
          onFormComplete={() => onSetOperatingModelFormClosed(true)}
          onFormCancel={() => onSetOperatingModelFormClosed(false)}
        />
      )}
      {openUpdateOperatingModelForm && team?.operatingModel && (
        <EditTeamOperatingModelForm
          teamId={team.id}
          operatingModelId={team.operatingModel.id}
          onFormComplete={() => onUpdateOperatingModelFormClosed(true)}
          onFormCancel={() => onUpdateOperatingModelFormClosed(false)}
        />
      )}
      {openAddMemberForm && team?.isActive && (
        <AddTeamMemberForm
          teamId={team.id!}
          teamType="Team"
          onFormComplete={() => setOpenAddMemberForm(false)}
          onFormCancel={() => setOpenAddMemberForm(false)}
        />
      )}
    </>
  )
}

const TeamDetailsPageWithAuthorization = authorizePage(
  TeamDetailsPage,
  'Permission',
  'Permissions.Teams.View',
)

export default TeamDetailsPageWithAuthorization
