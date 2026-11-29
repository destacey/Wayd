'use client'

import { LifecycleStatusTag, PageActions } from '@/src/components/common'
import { FollowOwnerTypes } from '@/src/store/features/common/follows-api'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle, useFeatureFlag } from '@/src/hooks'
import { ProjectForecastReport } from '@/src/components/common/forecasting'
import {
  useGetProjectActivitiesQuery,
  useGetProjectQuery,
  useGetProjectWorkItemsQuery,
  useLazyGetProjectActivitiesQuery,
} from '@/src/store/features/ppm/projects-api'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { Alert, Button, Flex, MenuProps, Spin, Tooltip } from 'antd'
import type { ItemType } from 'antd/es/menu/interface'
import dynamic from 'next/dynamic'
import { notFound, useRouter, useSearchParams } from 'next/navigation'
import { Suspense, use, useState } from 'react'
import {
  ChangeProjectKeyForm,
  ChangeProjectProgramForm,
  ChangeProjectStatusForm,
  CreateProjectHealthCheckForm,
  DeleteProjectForm,
  EditProjectForm,
  ProjectHealthCheckTag,
  ProjectStatusHistoryModal,
  RevertProjectStatusForm,
} from '@/src/app/ppm/projects/_components'
import AssignProjectLifecycleForm from '@/src/app/ppm/projects/_components/assign-project-lifecycle-form'
import ChangeProjectLifecycleForm from '@/src/app/ppm/projects/_components/change-project-lifecycle-form'
import AddProjectWorkItemsForm from '@/src/app/ppm/projects/_components/add-project-work-items-form'
import { ProjectStatusAction } from '@/src/app/ppm/projects/_components/change-project-status-form'
import ProjectDetailsLoading from './loading'
import ProjectDefinition from './_components/project-definition'
import ProjectDiscussion from './_components/project-discussion'
import ProjectFacts from './_components/project-facts'
import ProjectIntakeRequests from './_components/project-intake-requests'
import ProjectOverview from './_components/project-overview'
import { canActOnPpmRecord } from '../../_components/ppm-authorization'
import { KpiSubjectTypes } from '@/src/store/features/common/kpis-api'
import ProjectTaskMetricsInline from '@/src/app/ppm/projects/_components/project-task-metrics-inline'

const ProjectPlan = dynamic(
  () => import('@/src/app/ppm/projects/_components/project-plan'),
  { ssr: false, loading: () => <Spin /> },
)

const ProjectTeamGrid = dynamic(
  () => import('@/src/app/ppm/projects/_components/project-team-grid'),
  { ssr: false, loading: () => <Spin /> },
)

const ProjectWorkItemsViewManager = dynamic(
  () =>
    import('@/src/app/ppm/projects/_components/project-work-items-view-manager'),
  { ssr: false, loading: () => <Spin /> },
)

const ProjectHealthReport = dynamic(
  () => import('./_components/project-health-report'),
  { ssr: false, loading: () => <Spin /> },
)

const ProjectDeliverables = dynamic(
  () => import('./_components/project-deliverables'),
  { ssr: false, loading: () => <Spin /> },
)

const KpiScorecard = dynamic(
  () => import('@/src/components/common/kpi/scorecard/kpi-scorecard'),
  { ssr: false, loading: () => <Spin /> },
)

enum ProjectSections {
  Overview = 'overview',
  Discussion = 'discussion',
  Definition = 'definition',
  Deliverables = 'deliverables',
  Scorecard = 'scorecard',
  Team = 'team',
  Plan = 'plan',
  WorkItems = 'work-items',
  Requests = 'requests',
  Activities = 'activities',
  HealthReport = 'health-report',
  Forecast = 'forecast',
}

const getReports = (forecastingEnabled: boolean): RecordSection[] => [
  { id: ProjectSections.HealthReport, label: 'Health Report' },
  ...(forecastingEnabled
    ? [{ id: ProjectSections.Forecast, label: 'Forecast' }]
    : []),
]

enum ProjectAction {
  Edit = 'Edit',
  AssignLifecycle = 'Assign Lifecycle',
  ChangeLifecycle = 'Change Lifecycle',
  ChangeProgram = 'Change Program',
  ChangeKey = 'Change Key',
  Delete = 'Delete',
  Approve = 'Approve',
  Activate = 'Activate',
  Complete = 'Complete',
  Cancel = 'Cancel',
  RevertStatus = 'Revert Status',
}

const ProjectDetailsPage = (props: { params: Promise<{ key: string }> }) => {
  const { key: projectKey } = use(props.params)

  const { isEnabled: forecastingEnabled } = useFeatureFlag(
    'delivery-forecasting',
  )
  const { isEnabled: demandManagementEnabled } =
    useFeatureFlag('demand-management')
  const { isEnabled: kpisEnabled } = useFeatureFlag('kpis')

  const [openEditProjectForm, setOpenEditProjectForm] = useState<boolean>(false)
  const [openChangeProgramForm, setOpenChangeProgramForm] =
    useState<boolean>(false)
  const [openChangeKeyForm, setOpenChangeKeyForm] = useState<boolean>(false)
  const [openApproveProjectForm, setOpenApproveProjectForm] =
    useState<boolean>(false)
  const [openActivateProjectForm, setOpenActivateProjectForm] =
    useState<boolean>(false)
  const [openCompleteProjectForm, setOpenCompleteProjectForm] =
    useState<boolean>(false)
  const [openCancelProjectForm, setOpenCancelProjectForm] =
    useState<boolean>(false)
  const [openDeleteProjectForm, setOpenDeleteProjectForm] =
    useState<boolean>(false)
  const [openAssignLifecycleForm, setOpenAssignLifecycleForm] =
    useState<boolean>(false)
  const [openChangeLifecycleForm, setOpenChangeLifecycleForm] =
    useState<boolean>(false)
  const [openCreateHealthCheckForm, setOpenCreateHealthCheckForm] =
    useState<boolean>(false)
  const [openStatusHistory, setOpenStatusHistory] = useState<boolean>(false)
  const [openAddDeliverableForm, setOpenAddDeliverableForm] = useState(false)
  const [openAddWorkItemsForm, setOpenAddWorkItemsForm] = useState(false)
  const [openRevertStatusForm, setOpenRevertStatusForm] =
    useState<boolean>(false)

  const router = useRouter()

  const { hasPermissionClaim } = useAuth()
  const canUpdateProject = hasPermissionClaim('Permissions.Projects.Update')
  const canDeleteProject = hasPermissionClaim('Permissions.Projects.Delete')
  const canManageProjectWorkItems = hasPermissionClaim(
    'Permissions.Projects.ManageProjectWorkItems',
  )

  // The active section lives in the URL, owned by RecordLayout. Read here only
  // to hold back the work items query, which is the expensive one.
  const searchParams = useSearchParams()
  const activeSection = (searchParams.get('section') ??
    ProjectSections.Overview) as ProjectSections

  const {
    data: projectData,
    isLoading,
    isFetching: isFetchingProject,
    refetch: refetchProject,
  } = useGetProjectQuery(projectKey)

  // Managing a project needs the Update permission AND delivery leadership on it — project, program, or
  // portfolio Owner/Manager, or the PPM administrator grant. The server computes the membership half
  // (canManageProject) so the UI cannot drift from the rule the aggregate enforces.
  const canManageProject = canActOnPpmRecord(
    canUpdateProject,
    projectData?.canManageProject,
  )

  // Deleting takes the same leadership, paired with its own claim rather than
  // Update's.
  const canDelete = canActOnPpmRecord(
    canDeleteProject,
    projectData?.canManageProject,
  )

  // Deliverables take the same leadership as the project's details, and a
  // completed or canceled project's deliverables are fixed.
  const canManageDeliverables =
    canManageProject &&
    projectData?.status.name !== 'Completed' &&
    projectData?.status.name !== 'Canceled'

  useDocumentTitle(`${projectData?.name ?? projectKey} - Project Details`)

  const {
    data: workItemsData,
    isLoading: workItemsDataIsLoading,
    refetch: refetchWorkItemsData,
  } = useGetProjectWorkItemsQuery(projectData?.id ?? '', {
    skip: !projectData?.id || activeSection !== ProjectSections.WorkItems,
  })

  const activitiesQuery = useGetProjectActivitiesQuery(
    {
      idOrKey: projectData?.id ?? '',
      page: 1,
      pageSize: ACTIVITY_LOG_PAGE_SIZE,
    },
    {
      skip: !projectData?.id || activeSection !== ProjectSections.Activities,
    },
  )
  const [fetchActivityLogPage] = useLazyGetProjectActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: projectData?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `project-${projectData?.key ?? projectKey}-activity`,
  })

  const missingDates = projectData?.start === null || projectData?.end === null
  const missingLifecycle = !projectData?.projectLifecycle

  const actionsMenuItems: MenuProps['items'] = (() => {
    const currentStatus = projectData?.status.name
    const availableActions =
      currentStatus === 'Proposed'
        ? !missingDates && !missingLifecycle
          ? [
              ProjectAction.Edit,
              ProjectAction.Delete,
              ProjectAction.Approve,
              ProjectAction.Activate,
              ProjectAction.Cancel,
            ]
          : missingLifecycle
            ? [ProjectAction.Edit, ProjectAction.Delete, ProjectAction.Cancel]
            : [
                ProjectAction.Edit,
                ProjectAction.Delete,
                ProjectAction.Approve,
                ProjectAction.Cancel,
              ]
        : currentStatus === 'Approved'
          ? !missingDates
            ? [ProjectAction.Edit, ProjectAction.Activate, ProjectAction.Cancel]
            : [ProjectAction.Edit, ProjectAction.Cancel]
          : currentStatus === 'Active'
            ? [ProjectAction.Edit, ProjectAction.Complete, ProjectAction.Cancel]
            : []

    // TODO: Implement On Hold status

    const items: ItemType[] = []
    if (canManageProject && availableActions.includes(ProjectAction.Edit)) {
      items.push({
        key: 'edit',
        label: ProjectAction.Edit,
        onClick: () => setOpenEditProjectForm(true),
      })
    }
    if (canManageProject) {
      items.push({
        key: 'change-program',
        label: ProjectAction.ChangeProgram,
        onClick: () => setOpenChangeProgramForm(true),
      })
      items.push({
        key: 'change-key',
        label: ProjectAction.ChangeKey,
        onClick: () => setOpenChangeKeyForm(true),
      })
      if (currentStatus !== 'Canceled') {
        if (!projectData?.projectLifecycle) {
          items.push({
            key: 'assign-lifecycle',
            label: ProjectAction.AssignLifecycle,
            onClick: () => setOpenAssignLifecycleForm(true),
          })
        } else {
          items.push({
            key: 'change-lifecycle',
            label: ProjectAction.ChangeLifecycle,
            onClick: () => setOpenChangeLifecycleForm(true),
          })
        }
      }
    }

    if (canDelete && availableActions.includes(ProjectAction.Delete)) {
      items.push({
        key: 'delete',
        label: ProjectAction.Delete,
        danger: true,
        onClick: () => setOpenDeleteProjectForm(true),
      })
    }

    // Server-decided, so this cannot offer a transition the aggregate would reject.
    const canRevertStatus =
      canManageProject && (projectData?.backwardStatusTargets?.length ?? 0) > 0

    if (
      canManageProject &&
      (availableActions.includes(ProjectAction.Approve) ||
        availableActions.includes(ProjectAction.Activate) ||
        availableActions.includes(ProjectAction.Complete) ||
        availableActions.includes(ProjectAction.Cancel) ||
        canRevertStatus)
    ) {
      items.push({ key: 'manage-divider', type: 'divider' })
    }

    if (canManageProject && availableActions.includes(ProjectAction.Approve)) {
      items.push({
        key: 'approve',
        label: ProjectAction.Approve,
        onClick: () => setOpenApproveProjectForm(true),
      })
    }

    if (canManageProject && availableActions.includes(ProjectAction.Activate)) {
      items.push({
        key: 'activate',
        label: ProjectAction.Activate,
        onClick: () => setOpenActivateProjectForm(true),
      })
    }

    if (canManageProject && availableActions.includes(ProjectAction.Complete)) {
      items.push({
        key: 'complete',
        label: ProjectAction.Complete,
        onClick: () => setOpenCompleteProjectForm(true),
      })
    }

    if (canManageProject && availableActions.includes(ProjectAction.Cancel)) {
      items.push({
        key: 'cancel',
        label: ProjectAction.Cancel,
        onClick: () => setOpenCancelProjectForm(true),
      })
    }

    if (canRevertStatus) {
      items.push({
        key: 'revert-status',
        label: ProjectAction.RevertStatus,
        onClick: () => setOpenRevertStatusForm(true),
      })
    }

    items.push({ key: 'other-divider', type: 'divider' })

    items.push({
      key: 'status-history',
      label: 'Status History',
      onClick: () => setOpenStatusHistory(true),
    })

    return items
  })()

  const onEditProjectFormClosed = (wasSaved: boolean) => {
    setOpenEditProjectForm(false)
    if (wasSaved) refetchProject()
  }

  const onAssignLifecycleFormClosed = (wasSaved: boolean) => {
    setOpenAssignLifecycleForm(false)
    if (wasSaved) refetchProject()
  }

  const onChangeLifecycleFormClosed = (wasSaved: boolean) => {
    setOpenChangeLifecycleForm(false)
    if (wasSaved) refetchProject()
  }

  const onChangeProgramFormClosed = (wasSaved: boolean) => {
    setOpenChangeProgramForm(false)
    if (wasSaved) refetchProject()
  }

  const onChangeKeyFormClosed = (wasSaved: boolean, newKey?: string) => {
    setOpenChangeKeyForm(false)
    if (wasSaved) {
      if (newKey && newKey !== projectData?.key) {
        router.push(`/ppm/projects/${newKey}`)
        return
      }
      refetchProject()
    }
  }

  const onApproveProjectFormClosed = (wasSaved: boolean) => {
    setOpenApproveProjectForm(false)
    if (wasSaved) refetchProject()
  }

  const onActivateProjectFormClosed = (wasSaved: boolean) => {
    setOpenActivateProjectForm(false)
    if (wasSaved) refetchProject()
  }

  const onCompleteProjectFormClosed = (wasSaved: boolean) => {
    setOpenCompleteProjectForm(false)
    if (wasSaved) refetchProject()
  }

  const onCancelProjectFormClosed = (wasSaved: boolean) => {
    setOpenCancelProjectForm(false)
    if (wasSaved) refetchProject()
  }

  const onRevertStatusFormClosed = (wasSaved: boolean) => {
    setOpenRevertStatusForm(false)
    if (wasSaved) refetchProject()
  }

  const onDeleteProjectFormClosed = (wasDeleted: boolean) => {
    setOpenDeleteProjectForm(false)
    if (wasDeleted) router.push('/ppm/projects')
  }

  const onCreateHealthCheckFormClosed = (wasSaved: boolean) => {
    setOpenCreateHealthCheckForm(false)
    if (wasSaved) refetchProject()
  }

  if (isLoading) {
    return <ProjectDetailsLoading />
  }

  if (!projectData) {
    return notFound()
  }

  // Plan needs a lifecycle to lay stages out against, so it appears only once
  // one is assigned.
  const sections: RecordSection[] = [
    { id: ProjectSections.Overview, label: 'Overview' },
    { id: ProjectSections.Definition, label: 'Definition' },
    { id: ProjectSections.Deliverables, label: 'Deliverables' },
    ...(kpisEnabled
      ? [{ id: ProjectSections.Scorecard, label: 'Scorecard' }]
      : []),
    // Draws its own heading, with its counts and filters beside it.
    { id: ProjectSections.Discussion, label: 'Discussion', hideHeading: true },
    { id: ProjectSections.Team, label: 'Team' },
    ...(projectData.projectLifecycle
      ? [{ id: ProjectSections.Plan, label: 'Plan' }]
      : []),
    { id: ProjectSections.WorkItems, label: 'Work Items' },
    ...(demandManagementEnabled
      ? [{ id: ProjectSections.Requests, label: 'Requests' }]
      : []),
    { id: ProjectSections.Activities, label: 'Activity' },
  ]

  // Closed statuses are included because revert targets depend on the lifecycle and dates too — a
  // project cancelled from Proposed has neither, and without this the Revert Status action is absent
  // with nothing explaining why.
  const showSetupWarnings =
    projectData.status.name === 'Proposed' ||
    projectData.status.name === 'Approved' ||
    projectData.status.name === 'Completed' ||
    projectData.status.name === 'Canceled'

  const setupWarnings = !showSetupWarnings ? null : (
    <>
      {missingDates && (
        <Alert
          title="Project Dates are required before activating."
          type="warning"
          showIcon
        />
      )}
      {missingLifecycle && (
        <Alert
          title="A Project Lifecycle is required before approving."
          type="warning"
          showIcon
        />
      )}
    </>
  )

  const renderSection = (section: ProjectSections) => {
    switch (section) {
      case ProjectSections.Discussion:
        return <ProjectDiscussion project={projectData} />
      case ProjectSections.Definition:
        return <ProjectDefinition project={projectData} />
      case ProjectSections.Deliverables:
        return (
          <ProjectDeliverables
            project={projectData}
            canManage={canManageDeliverables}
            canLinkTasks={canManageProject}
            projectRefreshing={isFetchingProject}
            addRequested={openAddDeliverableForm}
            onAddClosed={() => setOpenAddDeliverableForm(false)}
            showIntakeRequests={demandManagementEnabled}
          />
        )
      case ProjectSections.Scorecard:
        return kpisEnabled ? (
          <KpiScorecard
            subject={{
              subjectType: KpiSubjectTypes.Project,
              subjectId: projectData.id,
            }}
          />
        ) : null
      case ProjectSections.Team:
        return <ProjectTeamGrid projectIdOrKey={projectKey} />
      case ProjectSections.Plan:
        return (
          <ProjectPlan
            project={projectData}
            canManageTasks={canManageProject}
            canUpdateAssignedTasks={canUpdateProject}
          />
        )
      case ProjectSections.WorkItems:
        return (
          <ProjectWorkItemsViewManager
            workItems={workItemsData ?? []}
            isLoading={workItemsDataIsLoading}
            refetch={refetchWorkItemsData}
            hideProjectColumn={true}
            projectId={projectData.id}
            canManageWorkItems={canManageProjectWorkItems}
          />
        )
      case ProjectSections.Requests:
        return demandManagementEnabled ? (
          <ProjectIntakeRequests projectId={projectData.id} />
        ) : null
      case ProjectSections.Activities:
        return <ActivityLogTimeline {...activityLog.timelineProps} />
      case ProjectSections.HealthReport:
        return <ProjectHealthReport projectId={projectData.id} />
      case ProjectSections.Forecast:
        return <ProjectForecastReport projectKey={projectData.key} />
      default:
        return (
          <Flex vertical gap="middle">
            {setupWarnings}
            <ProjectOverview project={projectData} />
          </Flex>
        )
    }
  }

  return (
    <>
      <RecordLayout
        sections={sections}
        reports={getReports(forecastingEnabled)}
        defaultSection={ProjectSections.Overview}
        record={{
          name: projectData.name,
          recordKey: projectData.key,
          parent: { label: 'Projects', href: '/ppm/projects' },
          subtitle: 'Project Details',
          tags: (
            <Flex gap="small" align="center" wrap>
              <Tooltip title="View status history">
                <span
                  role="button"
                  tabIndex={0}
                  style={{ cursor: 'pointer' }}
                  onClick={() => setOpenStatusHistory(true)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter' || e.key === ' ') {
                      e.preventDefault()
                      setOpenStatusHistory(true)
                    }
                  }}
                >
                  <LifecycleStatusTag status={projectData.status} />
                </span>
              </Tooltip>
              <ProjectHealthCheckTag
                healthCheck={projectData.healthCheck}
                projectId={projectData.id}
              />
            </Flex>
          ),
          follow: {
            ownerType: FollowOwnerTypes.Project,
            ownerId: projectData.id,
          },
          actions: (
            <>
              {/* Recording health is the recurring action on a live project,
                  so it sits out of the menu. Same gate as the menu item it
                  replaces: the permission alone cannot record one. */}
              {canManageProject && (
                <Button onClick={() => setOpenCreateHealthCheckForm(true)}>
                  Create Health Check
                </Button>
              )}
              <PageActions actionItems={actionsMenuItems} />
            </>
          ),
        }}
        facts={<ProjectFacts project={projectData} />}
        sectionActions={
          activeSection === ProjectSections.Deliverables &&
          canManageDeliverables ? (
            <Button
              size="small"
              disabled={isFetchingProject}
              onClick={() => setOpenAddDeliverableForm(true)}
            >
              Add Deliverable
            </Button>
          ) : activeSection === ProjectSections.Plan ? (
            <ProjectTaskMetricsInline projectKey={projectKey} />
          ) : activeSection === ProjectSections.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : activeSection === ProjectSections.WorkItems &&
            canManageProjectWorkItems ? (
            <Button size="small" onClick={() => setOpenAddWorkItemsForm(true)}>
              Add Work Items
            </Button>
          ) : null
        }
      >
        {(section) => renderSection(section as ProjectSections)}
      </RecordLayout>

      {openAddWorkItemsForm && (
        <AddProjectWorkItemsForm
          projectId={projectData.id}
          existingWorkItemIds={new Set(workItemsData?.map((w) => w.id))}
          onFormComplete={() => setOpenAddWorkItemsForm(false)}
          onFormCancel={() => setOpenAddWorkItemsForm(false)}
        />
      )}
      {openEditProjectForm && (
        <EditProjectForm
          projectKey={projectData.key}
          onFormComplete={() => onEditProjectFormClosed(true)}
          onFormCancel={() => onEditProjectFormClosed(false)}
        />
      )}
      {openChangeProgramForm && (
        <ChangeProjectProgramForm
          project={projectData}
          onFormComplete={() => onChangeProgramFormClosed(true)}
          onFormCancel={() => onChangeProgramFormClosed(false)}
        />
      )}
      {openChangeKeyForm && (
        <ChangeProjectKeyForm
          projectKey={projectData.key}
          onFormComplete={(newKey) => onChangeKeyFormClosed(true, newKey)}
          onFormCancel={() => onChangeKeyFormClosed(false)}
        />
      )}
      {openApproveProjectForm && (
        <ChangeProjectStatusForm
          project={projectData}
          statusAction={ProjectStatusAction.Approve}
          onFormComplete={() => onApproveProjectFormClosed(true)}
          onFormCancel={() => onApproveProjectFormClosed(false)}
        />
      )}
      {openActivateProjectForm && (
        <ChangeProjectStatusForm
          project={projectData}
          statusAction={ProjectStatusAction.Activate}
          onFormComplete={() => onActivateProjectFormClosed(true)}
          onFormCancel={() => onActivateProjectFormClosed(false)}
        />
      )}
      {openCompleteProjectForm && (
        <ChangeProjectStatusForm
          project={projectData}
          statusAction={ProjectStatusAction.Complete}
          onFormComplete={() => onCompleteProjectFormClosed(true)}
          onFormCancel={() => onCompleteProjectFormClosed(false)}
        />
      )}
      {openCancelProjectForm && (
        <ChangeProjectStatusForm
          project={projectData}
          statusAction={ProjectStatusAction.Cancel}
          onFormComplete={() => onCancelProjectFormClosed(true)}
          onFormCancel={() => onCancelProjectFormClosed(false)}
        />
      )}
      {openRevertStatusForm && (
        <RevertProjectStatusForm
          project={projectData}
          onFormComplete={() => onRevertStatusFormClosed(true)}
          onFormCancel={() => onRevertStatusFormClosed(false)}
        />
      )}
      {openDeleteProjectForm && (
        <DeleteProjectForm
          project={projectData}
          onFormComplete={() => onDeleteProjectFormClosed(true)}
          onFormCancel={() => onDeleteProjectFormClosed(false)}
        />
      )}
      {openAssignLifecycleForm && (
        <AssignProjectLifecycleForm
          project={projectData}
          onFormComplete={() => onAssignLifecycleFormClosed(true)}
          onFormCancel={() => onAssignLifecycleFormClosed(false)}
        />
      )}
      {openChangeLifecycleForm && (
        <ChangeProjectLifecycleForm
          project={projectData}
          onFormComplete={() => onChangeLifecycleFormClosed(true)}
          onFormCancel={() => onChangeLifecycleFormClosed(false)}
        />
      )}
      {openCreateHealthCheckForm && (
        <CreateProjectHealthCheckForm
          projectId={projectData.id}
          onFormCreate={() => onCreateHealthCheckFormClosed(true)}
          onFormCancel={() => onCreateHealthCheckFormClosed(false)}
        />
      )}
      <ProjectStatusHistoryModal
        projectId={projectData.id}
        isOpen={openStatusHistory}
        onClose={() => setOpenStatusHistory(false)}
      />
    </>
  )
}

// useSearchParams suspends a prerendered route up to the nearest boundary. In
// development routes render on demand, so a missing one only fails the
// production build.
const ProjectDetailsPageWithSuspense = (props: {
  params: Promise<{ key: string }>
}) => (
  <Suspense fallback={<ProjectDetailsLoading />}>
    <ProjectDetailsPage {...props} />
  </Suspense>
)

const ProjectDetailsPageWithAuthorization = authorizePage(
  ProjectDetailsPageWithSuspense,
  'Permission',
  'Permissions.Projects.View',
)

export default ProjectDetailsPageWithAuthorization
