'use client'

import { useMessage } from '@/src/components/contexts/messaging'
import {
  AzdoConnectionTeamMappingsRequest,
  AzdoWorkspaceTeamMappingRequest,
} from '@/src/services/api/wayd.schemas'
import {
  useGetAzdoConnectionTeamsQuery,
  useMapAzdoConnectionTeamsMutation,
} from '@/src/store/features/app-integration/azdo-integration-api'
import { useGetTeamOptionsQuery } from '@/src/store/features/organizations/team-api'
import { Flex, Form, Input, Modal, Select, Spin, Typography } from 'antd'
import { useEffect } from 'react'
import { useModalForm } from '@/src/hooks'

const { Item, List } = Form
const { Text } = Typography

export interface MapAzdoWorkspaceTeamsFormProps {
  connectionId: string
  workspaceId: string
  workspaceName: string
  onFormSave: () => void
  onFormCancel: () => void
}

interface AzdoTeamMapping {
  teamId: string
  teamName: string
  internalTeamId: string | null
}

interface MapAzdoWorkspaceTeamsFormValues {
  teamMappings: AzdoTeamMapping[]
}

const mapToRequestValues = (
  connectionId: string,
  workspaceId: string,
  values: MapAzdoWorkspaceTeamsFormValues,
): AzdoConnectionTeamMappingsRequest => {
  return {
    connectionId: connectionId,
    teamMappings: values.teamMappings.map(
      (team) =>
        ({
          workspaceId: workspaceId,
          teamId: team.teamId,
          internalTeamId: team.internalTeamId,
        }) as AzdoWorkspaceTeamMappingRequest,
    ),
  } as AzdoConnectionTeamMappingsRequest
}

const MapAzdoWorkspaceTeamsForm = ({
  connectionId,
  workspaceId,
  workspaceName,
  onFormSave,
  onFormCancel,
}: MapAzdoWorkspaceTeamsFormProps) => {
  const messageApi = useMessage()

  const {
    data: connectionTeamsData,
    isFetching: connectionTeamsFetching,
    error: connectionTeamsError,
  } = useGetAzdoConnectionTeamsQuery({
    connectionId: connectionId,
    workspaceId: workspaceId,
  })

  const {
    data: teamOptionsData,
    isFetching: teamOptionsFetching,
    error: teamOptionsError,
  } = useGetTeamOptionsQuery(true)

  const isReloading = connectionTeamsFetching || teamOptionsFetching

  const [mapConnectionTeamsMutation] = useMapAzdoConnectionTeamsMutation()

  const { form, isOpen, isValid, isSaving, handleOk, handleCancel } =
    useModalForm<MapAzdoWorkspaceTeamsFormValues>({
      onSubmit: async (values: MapAzdoWorkspaceTeamsFormValues) => {
        const request = mapToRequestValues(connectionId, workspaceId, values)
        await mapConnectionTeamsMutation(request).unwrap()
        messageApi.success('Successfully updated workspace team mappings.')
        return true
      },
      // A 422 names a mapping by its place in the request's list, which is
      // the form's list in the same order.
      fieldFor: (key) => {
        const match = /^teamMappings\[(\d+)\]\.(\w+)$/i.exec(key)
        if (!match) return undefined
        const field = match[2].charAt(0).toLowerCase() + match[2].slice(1)
        return ['teamMappings', Number(match[1]), field]
      },
      onComplete: onFormSave,
      onCancel: onFormCancel,
      errorMessage: 'An error occurred while updating workspace team mappings.',
      permission: 'Permissions.Connections.Update',
    })

  // A failed reload closes the dialog rather than leave the earlier list to
  // save over whatever the reload was for, or offer teams that never loaded.
  useEffect(() => {
    if (connectionTeamsError || teamOptionsError) {
      messageApi.error(
        connectionTeamsError
          ? 'Failed to load the Azure DevOps teams.'
          : 'Failed to load the Wayd teams.',
      )
      onFormCancel()
    }
  }, [connectionTeamsError, teamOptionsError, onFormCancel, messageApi])

  useEffect(() => {
    if (!connectionTeamsData) return
    form.setFieldsValue({
      teamMappings: connectionTeamsData
        .slice()
        .sort((a, b) => a.teamName.localeCompare(b.teamName))
        .map((team) => ({
          teamId: team.teamId,
          teamName: team.teamName,
          internalTeamId: team.internalTeamId,
        })),
    })
  }, [connectionTeamsData, form])

  return (
    <Modal
      title="Map Workspace Teams"
      open={isOpen}
      onOk={handleOk}
      // Saving sends the whole list, so not one seeded from a stale copy.
      okButtonProps={{
        disabled: !isValid || isReloading || !connectionTeamsData,
      }}
      okText="Save"
      confirmLoading={isSaving}
      onCancel={handleCancel}
      keyboard={false}
      destroyOnHidden
    >
      <Flex gap="small" vertical style={{ marginBottom: '15px' }}>
        <Text type="secondary">
          Map the Azure DevOps workspace teams to Wayd teams.
        </Text>
        <Text>Workspace: {workspaceName}</Text>
      </Flex>
      <Spin spinning={isReloading}>
        <Form
          form={form}
          size="small"
          layout="vertical"
          name="map-workspace-teams-form"
          disabled={isReloading}
        >
          <Item name="teamMappings">
            <List name="teamMappings">
              {(fields, { add, remove }) => (
                <>
                  {fields.map(({ key, name, ...restField }) => (
                    <div key={key}>
                      <Flex align="center" justify="space-between">
                        <Flex vertical style={{ width: '90%' }}>
                          <Flex gap="small">
                            <Item
                              {...restField}
                              name={[name, 'teamId']}
                              hidden={true}
                            >
                              <Input hidden={true} />
                            </Item>
                            <Item
                              {...restField}
                              style={{ width: '50%' }}
                              name={[name, 'teamName']}
                              rules={[{ required: true }]}
                            >
                              <Input disabled={true} />
                            </Item>
                            <Item
                              {...restField}
                              style={{ width: '50%' }}
                              name={[name, 'internalTeamId']}
                            >
                              <Select
                                allowClear
                                showSearch={{
                                  filterOption: (input, option) =>
                                    (option?.label ?? '')
                                      .toLowerCase()
                                      .includes(input.toLowerCase()),
                                }}
                                placeholder="Select a Team"
                                options={teamOptionsData}
                              />
                            </Item>
                          </Flex>
                        </Flex>
                      </Flex>
                    </div>
                  ))}
                </>
              )}
            </List>
          </Item>
        </Form>
      </Spin>
    </Modal>
  )
}

export default MapAzdoWorkspaceTeamsForm
