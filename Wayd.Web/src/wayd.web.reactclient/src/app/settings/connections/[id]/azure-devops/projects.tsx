'use client'

import useAuth from '@/src/components/contexts/auth'
import { useMessage } from '@/src/components/contexts/messaging'
import {
  AzureDevOpsExistingWorkspaceDto,
  AzureDevOpsWorkProcessDto,
  AzureDevOpsWorkspaceDto,
} from '@/src/services/api/wayd.schemas'
import {
  useGetAzdoExistingWorkspacesQuery,
  useSetAzdoWorkspaceSyncMutation,
  useSyncAzdoConnectionOrganizationMutation,
} from '@/src/store/features/app-integration/azdo-integration-api'
import { caseInsensitiveCompare } from '@/src/components/common/wayd-grid'
import { apiErrorMessage } from '@/src/utils'
import { ExportOutlined } from '@ant-design/icons'
import {
  Alert,
  Button,
  Flex,
  Space,
  Switch,
  Table,
  TableColumnsType,
  Tag,
  Typography,
} from 'antd'
import Link from 'next/link'
import { useContext, useState } from 'react'
import { AzdoConnectionContext } from './connection-context'
import InitWorkspaceIntegrationForm from './init-workspace-integration-form'
import MapAzdoWorkspaceTeamsForm from './map-workspace-teams-form'
import TakeOverWorkspaceForm from './take-over-workspace-form'

const { Text } = Typography

interface AzdoProjectsProps {
  workProcesses: AzureDevOpsWorkProcessDto[]
  workspaces: AzureDevOpsWorkspaceDto[]
  /** False when the connection's credentials failed their last check; Azure DevOps can't be read then. */
  isValidConfiguration: boolean
}

interface ProjectRow {
  project: AzureDevOpsWorkspaceDto
  process: AzureDevOpsWorkProcessDto | undefined
  /** The Wayd workspace an earlier connection created for the project, when it is not set up here. */
  existing: AzureDevOpsExistingWorkspaceDto | undefined
}

/**
 * The organization's Azure DevOps projects, where an admin picks which ones to sync. Setting up a
 * project sets up its process too, so processes are shown here only for information.
 */
const AzdoProjects = ({
  workProcesses,
  workspaces,
  isValidConfiguration,
}: AzdoProjectsProps) => {
  const azdoConnection = useContext(AzdoConnectionContext)
  const { hasPermissionClaim } = useAuth()
  const canUpdate = hasPermissionClaim('Permissions.Connections.Update')
  const messageApi = useMessage()

  const [setUpProject, setSetUpProject] = useState<ProjectRow | null>(null)
  const [takeOverProject, setTakeOverProject] = useState<ProjectRow | null>(
    null,
  )
  const [teamsProject, setTeamsProject] =
    useState<AzureDevOpsWorkspaceDto | null>(null)
  // The requested sync state of each project whose switch was just flipped, held until the
  // reloaded project list shows it, so the switch neither snaps back nor stops spinning early.
  const [pendingSync, setPendingSync] = useState<Record<string, boolean>>({})

  const [setWorkspaceSync] = useSetAzdoWorkspaceSyncMutation()
  const [refreshProjects, { isLoading: isRefreshing }] =
    useSyncAzdoConnectionOrganizationMutation()
  const {
    data: checkedWorkspaces,
    isFetching: isCheckingExisting,
    isError: existingCheckFailed,
    refetch: recheckExisting,
  } = useGetAzdoExistingWorkspacesQuery(azdoConnection?.connectionId ?? '', {
    skip: !azdoConnection,
  })
  // Not the copy from before a failed recheck: a project it shows as free may have been set up since.
  const existingWorkspaces = existingCheckFailed ? undefined : checkedWorkspaces
  // Until the check answers, a project not set up here may already be in Wayd, where Set Up is refused.
  const existingKnown = !!existingWorkspaces && !isCheckingExisting

  const refresh = async () => {
    if (!azdoConnection) return
    try {
      await refreshProjects(azdoConnection.connectionId).unwrap()
      messageApi.success('Refreshed the projects from Azure DevOps.')
    } catch (error) {
      // Azure DevOps's reason for refusing (an expired token, say) is a 400.
      messageApi.error(
        apiErrorMessage(error, 'Failed to refresh the projects.'),
      )
    }
  }

  const rows: ProjectRow[] = workspaces
    .map((project) => ({
      project,
      process: workProcesses.find(
        (p) => p.externalId === project.workProcessId,
      ),
      existing: project.integrationState
        ? undefined
        : existingWorkspaces?.find(
            (w) => w.workspaceExternalId === project.externalId,
          ),
    }))
    .sort((a, b) => caseInsensitiveCompare(a.project.name, b.project.name))

  const toggleSync = async (
    project: AzureDevOpsWorkspaceDto,
    isEnabled: boolean,
  ) => {
    if (!azdoConnection) return
    const id = project.externalId
    setPendingSync((pending) => ({ ...pending, [id]: isEnabled }))
    try {
      await setWorkspaceSync({
        connectionId: azdoConnection.connectionId,
        workspaceExternalId: id,
        isEnabled,
      }).unwrap()
      await azdoConnection.reloadConnectionData()
      messageApi.success(
        isEnabled
          ? `${project.name} syncs again from the next work sync.`
          : `${project.name} is paused. Its work items stay in Wayd.`,
      )
    } catch (error) {
      messageApi.error(
        apiErrorMessage(error, `Failed to update ${project.name}.`),
      )
    } finally {
      setPendingSync((pending) =>
        Object.fromEntries(
          Object.entries(pending).filter(([key]) => key !== id),
        ),
      )
    }
  }

  const columns: TableColumnsType<ProjectRow> = [
    {
      title: 'Project',
      key: 'project',
      render: (_, { project }) => (
        <Flex vertical>
          <Space size={4}>
            <Text strong>{project.name}</Text>
            {azdoConnection?.organizationUrl && (
              <Link
                href={`${azdoConnection.organizationUrl}/${encodeURIComponent(project.name)}`}
                target="_blank"
                rel="noopener noreferrer"
                title="Open in Azure DevOps"
              >
                <ExportOutlined />
              </Link>
            )}
          </Space>
          {project.description && (
            <Text type="secondary">{project.description}</Text>
          )}
        </Flex>
      ),
    },
    {
      title: 'Process',
      key: 'process',
      render: (_, { process }) =>
        process ? (
          <Text>{process.name}</Text>
        ) : (
          <Text type="secondary">Unknown</Text>
        ),
    },
    {
      title: 'Sync',
      key: 'sync',
      render: (_, { project, existing }) => {
        if (existing) {
          const holder = existing.heldBy
            ? `${existing.heldBy.name}${existing.heldBy.isDeleted ? ' (deleted)' : ''}`
            : undefined
          return (
            <Flex vertical align="start" gap={2}>
              <Tag>In Wayd as {existing.workspaceKey}</Tag>
              <Text type="secondary">
                {existing.ownership === 'Owned'
                  ? 'Released to Wayd'
                  : holder
                    ? `Held by ${holder}`
                    : 'Held by no connection'}
              </Text>
            </Flex>
          )
        }
        if (!project.integrationState) return <Tag>Not set up</Tag>
        return project.integrationState.isActive ? (
          <Tag color="success">Syncing</Tag>
        ) : (
          <Tag color="warning">Paused</Tag>
        )
      },
    },
    {
      title: 'Actions',
      key: 'actions',
      align: 'right',
      render: (_, row) => {
        const { project, existing } = row
        if (existing) {
          return (
            <Button
              size="small"
              type="primary"
              disabled={!canUpdate || !existingKnown}
              onClick={() => setTakeOverProject(row)}
            >
              {existing.ownership === 'Owned' ? 'Adopt' : 'Take Over'}
            </Button>
          )
        }
        if (!project.integrationState) {
          return (
            <Button
              size="small"
              type="primary"
              loading={isCheckingExisting}
              disabled={!canUpdate || !existingKnown}
              onClick={() => setSetUpProject(row)}
            >
              Set Up
            </Button>
          )
        }
        return (
          <Space>
            <Button
              size="small"
              disabled={!canUpdate}
              onClick={() => setTeamsProject(project)}
            >
              Team Mappings
            </Button>
            <Switch
              size="small"
              checked={
                pendingSync[project.externalId] ??
                project.integrationState.isActive
              }
              loading={project.externalId in pendingSync}
              disabled={!canUpdate}
              onChange={(checked) => toggleSync(project, checked)}
              aria-label={`Sync ${project.name}`}
            />
          </Space>
        )
      },
    },
  ]

  const anySetUp = workspaces.some((w) => !!w.integrationState)

  return (
    <Flex vertical gap="middle">
      <Text>
        Choose the Azure DevOps projects to sync. Setting up a project also sets
        up its process in Wayd, and every sync keeps the process up to date.
      </Text>
      {workspaces.length === 0 ? (
        <Alert
          type="warning"
          showIcon
          title="No projects loaded yet."
          description="Load the organization's projects from Azure DevOps. The personal access token needs Work Items (Read) and Project and Team (Read)."
          action={
            canUpdate && (
              <Button
                size="small"
                loading={isRefreshing}
                disabled={!isValidConfiguration}
                title={
                  isValidConfiguration
                    ? undefined
                    : 'Fix the connection’s organization or personal access token first.'
                }
                onClick={refresh}
              >
                Refresh Projects
              </Button>
            )
          }
        />
      ) : (
        !anySetUp && (
          <Alert
            type="info"
            showIcon
            title="No projects are set up yet, so a sync has nothing to read."
          />
        )
      )}
      {existingCheckFailed && (
        <Alert
          type="error"
          showIcon
          title="Could not check which projects are already in Wayd."
          description="Projects can be set up or taken over once the check succeeds."
          action={
            <Button
              size="small"
              loading={isCheckingExisting}
              onClick={() => recheckExisting()}
            >
              Retry
            </Button>
          }
        />
      )}
      <Table<ProjectRow>
        size="small"
        rowKey={(row) => row.project.externalId}
        columns={columns}
        dataSource={rows}
        pagination={false}
        locale={{ emptyText: 'No projects found.' }}
      />
      {setUpProject && azdoConnection && (
        <InitWorkspaceIntegrationForm
          connectionId={azdoConnection.connectionId}
          externalId={setUpProject.project.externalId}
          workspaceName={setUpProject.project.name}
          newProcessName={
            setUpProject.process && !setUpProject.process.integrationState
              ? setUpProject.process.name
              : undefined
          }
          onFormSave={() => setSetUpProject(null)}
          onFormCancel={() => setSetUpProject(null)}
        />
      )}
      {takeOverProject?.existing && azdoConnection && (
        <TakeOverWorkspaceForm
          connectionId={azdoConnection.connectionId}
          projectName={takeOverProject.project.name}
          existing={takeOverProject.existing}
          onFormSave={() => setTakeOverProject(null)}
          onFormCancel={() => setTakeOverProject(null)}
        />
      )}
      {teamsProject && azdoConnection && (
        <MapAzdoWorkspaceTeamsForm
          connectionId={azdoConnection.connectionId}
          workspaceId={teamsProject.externalId}
          workspaceName={teamsProject.name}
          onFormSave={() => setTeamsProject(null)}
          onFormCancel={() => setTeamsProject(null)}
        />
      )}
    </Flex>
  )
}

export default AzdoProjects
