'use client'

import { PageTitle } from '@/src/components/common'
import { authorizePage, requireFeatureFlag } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import { useGetEnvironmentRolloutQuery } from '@/src/store/features/product-management/deployment-environments-api'
import {
  Alert,
  Button,
  Col,
  Empty,
  Result,
  Row,
  Skeleton,
  Switch,
  Space,
  Typography,
} from 'antd'
import { FC, useState } from 'react'
import { EnvironmentRolloutCard } from './_components'

const { Text } = Typography

const RolloutPage: FC = () => {
  useDocumentTitle('Delivery - Rollout')
  const [includeInactive, setIncludeInactive] = useState<boolean>(false)

  const {
    data: rollout,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetEnvironmentRolloutQuery({ includeInactive })

  const filters = (
    <Space>
      <Switch
        id="include-retired-environments"
        checked={includeInactive}
        onChange={setIncludeInactive}
        loading={isFetching}
      />
      <Text type="secondary">Show retired</Text>
    </Space>
  )

  return (
    <div className="page-gutters">
      <PageTitle title="Rollout" actions={filters} />

      <Alert
        type="info"
        showIcon
        title="What is running, not what happened last"
        description="Each entry is the latest deployment that succeeded and was not rolled back. A failed attempt leaves the version before it in place, so this can differ from the most recent row on the Deployments page — which is the point of having both."
        style={{ marginBottom: 16 }}
      />

      {/* Loading before the error: a Retry keeps the error until it settles. A
          failure is said plainly, never shown as no environments. */}
      {isLoading || (error && isFetching) ? (
        <Skeleton active />
      ) : error ? (
        <Result
          status="error"
          title="Failed to load the rollout"
          subTitle="Something went wrong fetching what each environment is running."
          extra={
            <Button type="primary" onClick={() => refetch()}>
              Retry
            </Button>
          }
        />
      ) : (rollout?.length ?? 0) === 0 ? (
        <Empty description="No environments have been defined." />
      ) : (
        <Row gutter={[16, 16]}>
          {rollout?.map((environment) => (
            <Col key={environment.id} xs={24} md={12} xl={8}>
              <EnvironmentRolloutCard environment={environment} />
            </Col>
          ))}
        </Row>
      )}
    </div>
  )
}

const RolloutPageWithAuthorization = requireFeatureFlag(
  authorizePage(RolloutPage, 'Permission', 'Permissions.Delivery.View'),
  'product-management',
)

export default RolloutPageWithAuthorization
