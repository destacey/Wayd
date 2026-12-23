'use client'

import { LoadFailedAlert, loadFailed, PageTitle } from '@/src/components/common'
import {
  DragHandleCell,
  WaydGrid,
  type GridColumnContext,
  type RowReorderEvent,
} from '@/src/components/common/wayd-grid'
import {
  createActionsColumn,
  type ColumnDef,
} from '@/src/components/common/wayd-grid-core'
import { authorizePage, requireFeatureFlag } from '@/src/components/hoc'
import { useMessage } from '@/src/components/contexts/messaging'
import { useDocumentTitle } from '@/src/hooks'
import { BusinessOrganizationLevelLabelDto } from '@/src/services/api/wayd.schemas'
import {
  useGetBusinessOrganizationLevelLabelsQuery,
  useReorderBusinessOrganizationLevelLabelsMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import { apiErrorMessage } from '@/src/utils'
import { Button, Typography } from 'antd'
import { useState } from 'react'
import LevelLabelForm from './_components/level-label-form'
import useLevelLabelActions from './_components/use-level-label-actions'

const { Paragraph } = Typography

/**
 * What the company calls the levels of its structure, such as Division, in the
 * order they are offered. A label changes nothing about how the tree works.
 */
const BusinessLevelLabelsPage = () => {
  useDocumentTitle('Business Level Labels')
  const [openCreateForm, setOpenCreateForm] = useState(false)
  const messageApi = useMessage()

  // Inactive as well: a settings screen manages what a picker hides.
  const query = useGetBusinessOrganizationLevelLabelsQuery({
    includeInactive: true,
  })
  const { data: labels, isLoading, refetch } = query
  const [reorderLabels] = useReorderBusinessOrganizationLevelLabelsMutation()
  const { getActionItems, dialogs } = useLevelLabelActions()

  const columns = (
    context: GridColumnContext,
  ): ColumnDef<BusinessOrganizationLevelLabelDto, any>[] => [
    createActionsColumn<BusinessOrganizationLevelLabelDto>({
      getItems: getActionItems,
      ariaLabel: 'Label actions',
      size: 70,
      leading: (
        <DragHandleCell
          isDragEnabled={context.isDragEnabled}
          disabledTooltip="Clear sorting, filters, and search to reorder labels."
        />
      ),
    }),
    {
      id: 'order',
      accessorKey: 'order',
      header: 'Order',
      size: 90,
      enableColumnFilter: false,
    },
    { id: 'name', accessorKey: 'name', header: 'Name', size: 240 },
    {
      id: 'description',
      accessorKey: 'description',
      header: 'Description',
      size: 420,
    },
    {
      id: 'organizationCount',
      accessorKey: 'organizationCount',
      header: 'Organizations',
      size: 130,
      enableColumnFilter: false,
    },
    {
      id: 'isActive',
      accessorKey: 'isActive',
      header: 'Active',
      size: 100,
      meta: { columnType: 'yesNo' },
    },
  ]

  // The whole list travels, as the API requires; the grid allows dragging only
  // when nothing is sorted, filtered or searched.
  const onRowReorder = async (
    event: RowReorderEvent<BusinessOrganizationLevelLabelDto>,
  ) => {
    try {
      await reorderLabels(event.orderedData.map((c) => c.id)).unwrap()
    } catch (error) {
      messageApi.error(
        apiErrorMessage(
          error,
          'An error occurred while reordering the level labels',
        ),
      )
      refetch()
    }
  }

  return (
    <div className="page-gutters">
      <PageTitle
        title="Business Level Labels"
        actions={
          <Button onClick={() => setOpenCreateForm(true)}>Add Label</Button>
        }
      />
      <Paragraph type="secondary">
        What your company calls the levels of its business tree — Division,
        Business Unit, Department — in the order they are offered. A label only
        describes an organization. Deactivate one to stop offering it;
        organizations that have it keep it.
      </Paragraph>

      {!labels && loadFailed(query) ? (
        <LoadFailedAlert
          query={query}
          title="The level labels could not be loaded."
        />
      ) : (
        <WaydGrid
          columns={columns}
          data={labels ?? []}
          onRefresh={async () => {
            refetch()
          }}
          isLoading={isLoading}
          persistStateKey="settings-business-level-labels"
          csvFileName="business-level-labels"
          getRowId={(label: BusinessOrganizationLevelLabelDto) => label.id}
          onRowReorder={onRowReorder}
        />
      )}

      {dialogs}

      {openCreateForm && (
        <LevelLabelForm
          onFormComplete={() => setOpenCreateForm(false)}
          onFormCancel={() => setOpenCreateForm(false)}
        />
      )}
    </div>
  )
}

const BusinessLevelLabelsPageWithAuthorization = requireFeatureFlag(
  // Manage does not include View, which reading the labels needs.
  authorizePage(
    authorizePage(
      BusinessLevelLabelsPage,
      'Permission',
      'Permissions.BusinessOrganizations.View',
    ),
    'Permission',
    'Permissions.BusinessOrganizations.Manage',
  ),
  'business-organizations',
)

export default BusinessLevelLabelsPageWithAuthorization
