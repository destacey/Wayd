'use client'

import { CycleTimeMetric, MetricCard } from '@/src/components/common/metrics'
import { caseInsensitiveCompare } from '@/src/components/common/wayd-grid'
import LoadFailedAlert, {
  loadFailed,
} from '@/src/components/common/load-failed-alert'
import { EmployeeDetailsDto } from '@/src/services/api/wayd.schemas'
import { teamUrl } from '@/src/utils'
import { toApiResponseError } from '@/src/utils/problem-details'
import {
  useGetDirectReportsQuery,
  useGetEmployeeWorkSummaryQuery,
} from '@/src/store/features/organizations/employee-api'
import { useGetEmployeeTeamMembershipsQuery } from '@/src/store/features/organization/team-members-api'
import { Card, Col, Flex, Row, Skeleton, Tag, Typography } from 'antd'
import Link from 'next/link'
import { useMemo } from 'react'

const { Text } = Typography

/** The window the API's work summary covers, which is the cycle time report's default. */
const CYCLE_TIME_DAYS = 90

export interface EmployeeOverviewProps {
  employee: EmployeeDetailsDto
  /**
   * Navigates to a section by id, so section ids stay defined on the page.
   */
  onNavigateToSection: (sectionId: string) => void
}

/**
 * A titled block on the overview.
 *
 * No empty state: every block here is rendered only when it has content, since
 * the metric tile above already reports a zero. Callers guard, so this just
 * shows a skeleton while loading.
 */
const SectionCard = ({
  title,
  isLoading,
  children,
}: {
  title: string
  isLoading: boolean
  children: React.ReactNode
}) => (
  <Flex vertical gap="small">
    <Text strong style={{ fontSize: 14 }}>
      {title}
    </Text>
    <Card size="small">
      {isLoading ? (
        <Skeleton active paragraph={{ rows: 2 }} title={false} />
      ) : (
        children
      )}
    </Card>
  </Flex>
)

/**
 * What this person is working on, at a glance.
 *
 * The work figures come from a summary the API counts by the same rules as the
 * sections' lists, so they agree with the lists without loading them.
 */
const EmployeeOverview = ({
  employee,
  onNavigateToSection,
}: EmployeeOverviewProps) => {
  const { data: memberships, isLoading: teamsLoading } =
    useGetEmployeeTeamMembershipsQuery(
      { employeeId: employee.id },
      { skip: !employee.id },
    )

  const { data: directReports, isLoading: reportsLoading } =
    useGetDirectReportsQuery(employee.id, { skip: !employee.id })

  const workQuery = useGetEmployeeWorkSummaryQuery(employee.id, {
    skip: !employee.id,
  })
  const workSummary = workQuery.data
  // Someone who may not see work items gets no work tiles, not an error.
  const workFailed =
    !workSummary &&
    loadFailed(workQuery) &&
    toApiResponseError(workQuery.error)?.status !== 403
  const workLoading = workQuery.isLoading && !workFailed

  const openWorkItemCount = workSummary?.openWorkItemsCount ?? 0
  const averageCycleTime = workSummary?.cycleTime.averageCycleTimeDays ?? null

  const sortedTeams = useMemo(
    () =>
      [...(memberships ?? [])].sort((a, b) =>
        caseInsensitiveCompare(a.team.name, b.team.name),
      ),
    [memberships],
  )

  const sortedReports = useMemo(
    () =>
      [...(directReports ?? [])].sort((a, b) =>
        caseInsensitiveCompare(a.displayName, b.displayName),
      ),
    [directReports],
  )

  return (
    <Flex vertical gap="large">
      {workFailed && (
        <LoadFailedAlert
          query={workQuery}
          title="Failed to load the assigned work figures."
        />
      )}
      {/* Tiles that would only ever read zero are omitted rather than shown
          empty — an overview should carry facts, not absences.

          MetricCard sets height: 100%, so tiles in a row match heights even
          when only one carries a secondary value. */}
      <Row gutter={[16, 16]} align="stretch">
        <Col xs={12} sm={12} md={6}>
          <MetricCard
            title="Teams"
            value={sortedTeams.length}
            loading={teamsLoading}
            onClick={() => onNavigateToSection('teams')}
          />
        </Col>
        {(workLoading || openWorkItemCount > 0) && (
          <Col xs={12} sm={12} md={6}>
            <MetricCard
              title="Assigned Work Items"
              value={openWorkItemCount}
              loading={workLoading}
              onClick={() => onNavigateToSection('work-items')}
            />
          </Col>
        )}
        {(workLoading || averageCycleTime !== null) && (
          <Col xs={12} sm={12} md={6}>
            <CycleTimeMetric
              value={averageCycleTime ?? 0}
              loading={workLoading}
              secondaryValue={
                <Text type="secondary">Last {CYCLE_TIME_DAYS} days</Text>
              }
              onClick={() => onNavigateToSection('cycle-time-report')}
            />
          </Col>
        )}
        {(reportsLoading || sortedReports.length > 0) && (
          <Col xs={12} sm={12} md={6}>
            <MetricCard
              title="Direct Reports"
              value={sortedReports.length}
              loading={reportsLoading}
            />
          </Col>
        )}
      </Row>

      {/* The tile above already says zero; an empty-state card here would only
          take up space. Same rule as Direct Reports. */}
      {(teamsLoading || sortedTeams.length > 0) && (
        <SectionCard title="Teams" isLoading={teamsLoading}>
          <Flex vertical gap={10}>
            {sortedTeams.map((m) => (
              <Flex
                key={m.team.id}
                align="center"
                gap="small"
                wrap
                justify="space-between"
              >
                <Link href={teamUrl(m.team)}>{m.team.name}</Link>
                <Flex gap={4} wrap>
                  {m.roles.length > 0 ? (
                    [...m.roles]
                      .sort((a, b) => caseInsensitiveCompare(a.name, b.name))
                      .map((r) => <Tag key={r.id}>{r.name}</Tag>)
                  ) : (
                    <Text type="secondary">Member</Text>
                  )}
                </Flex>
              </Flex>
            ))}
          </Flex>
        </SectionCard>
      )}

      {/* Most people manage nobody, so an empty-state card here would be noise
          on the majority of records rather than useful information. */}
      {(reportsLoading || sortedReports.length > 0) && (
        <SectionCard title="Direct Reports" isLoading={reportsLoading}>
          <Flex vertical gap={10}>
            {sortedReports.map((r) => (
              <Flex
                key={r.id}
                align="center"
                gap="small"
                wrap
                justify="space-between"
              >
                <Link href={`/organizations/employees/${r.key}`}>
                  {r.displayName}
                </Link>
                {r.jobTitle && <Text type="secondary">{r.jobTitle}</Text>}
              </Flex>
            ))}
          </Flex>
        </SectionCard>
      )}
    </Flex>
  )
}

export default EmployeeOverview
