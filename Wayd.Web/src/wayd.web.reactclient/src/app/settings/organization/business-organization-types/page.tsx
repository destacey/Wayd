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
import { BusinessOrganizationTypeDto } from '@/src/services/api/wayd.schemas'
import {
  useGetBusinessOrganizationTypesQuery,
  useReorderBusinessOrganizationTypesMutation,
} from '@/src/store/features/organizations/business-organizations-api'
import { apiErrorMessage } from '@/src/utils'
import { Button, Typography } from 'antd'
import { useState } from 'react'
import OrganizationTypeForm from './_components/organization-type-form'
import useOrganizationTypeActions from './_components/use-organization-type-actions'

const { Paragraph } = Typography

/**
 * The kinds of organization in the business tree, such as Division, in the order
 * they are offered. A type changes nothing about how the tree works.
 */
const BusinessOrganizationTypesPage = () => {
  useDocumentTitle('Business Organization Types')
  const [openCreateForm, setOpenCreateForm] = useState(false)
  const messageApi = useMessage()

  // Inactive as well: a settings screen manages what a picker hides.
  const query = useGetBusinessOrganizationTypesQuery({
    includeInactive: true,
  })
  const { data: organizationTypes, isLoading, refetch } = query
  const [reorderTypes] = useReorderBusinessOrganizationTypesMutation()
  const { getActionItems, dialogs } = useOrganizationTypeActions()

  const columns = (
    context: GridColumnContext,
  ): ColumnDef<BusinessOrganizationTypeDto, any>[] => [
    createActionsColumn<BusinessOrganizationTypeDto>({
      getItems: getActionItems,
      ariaLabel: 'Type actions',
      size: 70,
      leading: (
        <DragHandleCell
          isDragEnabled={context.isDragEnabled}
          disabledTooltip="Clear sorting, filters, and search to reorder types."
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
    event: RowReorderEvent<BusinessOrganizationTypeDto>,
  ) => {
    try {
      await reorderTypes(event.orderedData.map((c) => c.id)).unwrap()
    } catch (error) {
      messageApi.error(
        apiErrorMessage(
          error,
          'An error occurred while reordering the organization types',
        ),
      )
      refetch()
    }
  }

  return (
    <div className="page-gutters">
      <PageTitle
        title="Business Organization Types"
        actions={
          <Button onClick={() => setOpenCreateForm(true)}>Add Type</Button>
        }
      />
      <Paragraph type="secondary">
        The kinds of organization in your business tree, such as Division,
        Business Unit or Function, in the order they are offered. Organizations
        on the same level can have different types. Deactivate one to stop
        offering it; organizations that have it keep it.
      </Paragraph>

      {!organizationTypes && loadFailed(query) ? (
        <LoadFailedAlert
          query={query}
          title="The organization types could not be loaded."
        />
      ) : (
        <WaydGrid
          columns={columns}
          data={organizationTypes ?? []}
          onRefresh={async () => {
            refetch()
          }}
          isLoading={isLoading}
          persistStateKey="settings-business-organization-types"
          csvFileName="business-organization-types"
          getRowId={(organizationType: BusinessOrganizationTypeDto) =>
            organizationType.id
          }
          onRowReorder={onRowReorder}
        />
      )}

      {dialogs}

      {openCreateForm && (
        <OrganizationTypeForm
          onFormComplete={() => setOpenCreateForm(false)}
          onFormCancel={() => setOpenCreateForm(false)}
        />
      )}
    </div>
  )
}

const BusinessOrganizationTypesPageWithAuthorization = requireFeatureFlag(
  // Manage does not include View, which reading the types needs.
  authorizePage(
    authorizePage(
      BusinessOrganizationTypesPage,
      'Permission',
      'Permissions.BusinessOrganizations.View',
    ),
    'Permission',
    'Permissions.BusinessOrganizations.Manage',
  ),
  'business-organizations',
)

export default BusinessOrganizationTypesPageWithAuthorization
