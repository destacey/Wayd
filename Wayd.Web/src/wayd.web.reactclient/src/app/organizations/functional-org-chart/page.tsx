'use client'

import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle, useFeatureFlag } from '@/src/hooks'
import { useState } from 'react'
import { PageTitle } from '@/src/components/common'
import { useGetFunctionalOrganizationChartQuery } from '@/src/store/features/organizations/team-api'
import { DatePicker, Select, Spin, Switch } from 'antd'
import { WaydOrganizationChart } from '@/src/components/common/organization-chart'
import useAuth from '@/src/components/contexts/auth'
import { OrganizationalChartTeamNode } from '../_components'
import dayjs from 'dayjs'
import { buildOrgChartGraph, ownersOf } from './org-chart-graph'

const FunctionalOrgChartPage: React.FC = () => {
  const [asOfDate, setAsOfDate] = useState<dayjs.Dayjs | null>(dayjs())
  const [chosenOwnerId, setChosenOwnerId] = useState<string>()
  const [groupByOwner, setGroupByOwner] = useState(false)
  const { hasPermissionClaim } = useAuth()
  const { isEnabled: showsOwner } = useFeatureFlag('business-organizations')

  useDocumentTitle('Functional Org Chart')

  const {
    data: orgChartData,
    isLoading,
    isError,
  } = useGetFunctionalOrganizationChartQuery(asOfDate?.toISOString(), {
    skip: !asOfDate,
  })

  const topUnits = orgChartData?.organization ?? []
  const owners = showsOwner ? ownersOf(topUnits) : []
  // Another date's chart may have no team the chosen one owns.
  const ownerId = owners.some(({ id }) => id === chosenOwnerId)
    ? chosenOwnerId
    : undefined
  const data = buildOrgChartGraph(topUnits, {
    ownerId,
    groupByOwner: showsOwner && groupByOwner,
    canOpenOwners: hasPermissionClaim('Permissions.BusinessOrganizations.View'),
  })

  if (isError) {
    return (
      <>
        <br />
        <PageTitle title="Functional Org Chart" />
        <div>Error loading org chart. Please try again later.</div>
      </>
    )
  }

  const actions = () => {
    return (
      <>
        {owners.length > 0 && (
          <>
            <Select
              aria-label="Business organization"
              value={ownerId}
              onChange={setChosenOwnerId}
              options={owners.map(({ id, name, code }) => ({
                value: id,
                label: `${name} (${code})`,
              }))}
              placeholder="All business organizations"
              allowClear
              showSearch={{ optionFilterProp: 'label' }}
              popupMatchSelectWidth={false}
              style={{ width: 240 }}
            />
            <Switch
              aria-label="Group by business organization"
              title="Group by business organization"
              checkedChildren="Grouped"
              unCheckedChildren="Group"
              checked={groupByOwner}
              onChange={setGroupByOwner}
            />
          </>
        )}
        <DatePicker
          value={asOfDate}
          placeholder="As of date"
          onChange={setAsOfDate}
          title="The as of date for the functional org chart."
        />
      </>
    )
  }

  return (
    <div className="page-gutters">
      <br />
      <PageTitle title="Functional Org Chart" actions={actions()} />
      <Spin
        spinning={isLoading}
        description="Loading functional org chart..."
        size="large"
      >
        {!isLoading && (
          <WaydOrganizationChart
            // The chart fits its view only when it is created.
            key={`${ownerId}-${groupByOwner}`}
            data={data}
            NodeComponent={OrganizationalChartTeamNode}
          />
        )}
      </Spin>
    </div>
  )
}

const FunctionalOrgChartPageWithAuthorization = authorizePage(
  FunctionalOrgChartPage,
  'Permission',
  'Permissions.Teams.View',
)

export default FunctionalOrgChartPageWithAuthorization
