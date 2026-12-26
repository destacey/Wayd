'use client'

import {
  LoadFailedAlert,
  loadFailed,
  PageActions,
} from '@/src/components/common'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage, requireFeatureFlag } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import {
  useGetBusinessOrganizationActivitiesQuery,
  useGetBusinessOrganizationQuery,
  useLazyGetBusinessOrganizationActivitiesQuery,
} from '@/src/store/features/organizations/business-organizations-api'
import { toApiResponseError } from '@/src/utils'
import { notFound, useRouter, useSearchParams } from 'next/navigation'
import { use } from 'react'
import { BusinessOrganizationStateTag } from '../_components'
import BusinessOrganizationFacts from './_components/business-organization-facts'
import BusinessOrganizationOverview from './_components/business-organization-overview'
import BusinessOrganizationParentHistory from './_components/business-organization-parent-history'
import BusinessOrganizationTeams from './_components/business-organization-teams'
import useBusinessOrganizationActions from './_components/use-business-organization-actions'
import BusinessOrganizationLoading from './loading'

const LIST_HREF = '/organizations/business-organizations'

enum Sections {
  Overview = 'overview',
  Teams = 'teams',
  ParentHistory = 'parent-history',
  Activities = 'activities',
}

const BusinessOrganizationPage = (props: {
  params: Promise<{ key: string }>
}) => {
  const { key } = use(props.params)
  const router = useRouter()
  const { hasPermissionClaim } = useAuth()
  const canViewTeams = hasPermissionClaim('Permissions.Teams.View')

  const query = useGetBusinessOrganizationQuery(key)
  const organization = query.currentData

  useDocumentTitle(
    organization
      ? `${organization.name} - Business Organization`
      : 'Business Organization',
  )

  // The active section is RecordLayout's; it is read here so that the activity
  // loads only once its section is open.
  const isActivityOpen =
    useSearchParams().get('section') === Sections.Activities
  const activitiesQuery = useGetBusinessOrganizationActivitiesQuery(
    {
      idOrKey: organization?.id ?? '',
      page: 1,
      pageSize: ACTIVITY_LOG_PAGE_SIZE,
    },
    { skip: !organization || !isActivityOpen },
  )
  const [fetchActivityLogPage] = useLazyGetBusinessOrganizationActivitiesQuery()
  const activityLog = useActivityLog({
    idOrKey: organization?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `business-organization-${organization?.key ?? key}-activity`,
  })

  const { actionItems, dialogs } = useBusinessOrganizationActions(
    organization,
    () => router.push(LIST_HREF),
  )

  if (toApiResponseError(query.error)?.status === 404) notFound()

  if (!organization && loadFailed(query)) {
    return (
      <div className="page-gutters">
        <LoadFailedAlert
          query={query}
          title="The business organization could not be loaded."
        />
      </div>
    )
  }

  if (!organization) return <BusinessOrganizationLoading />

  const sections: RecordSection[] = [
    { id: Sections.Overview, label: 'Overview' },
    ...(canViewTeams ? [{ id: Sections.Teams, label: 'Teams' }] : []),
    // The top of the tree never has a parent.
    ...(organization.isRoot
      ? []
      : [
          {
            id: Sections.ParentHistory,
            label: 'Parent History',
            count: organization.parentPeriods.length,
          },
        ]),
    { id: Sections.Activities, label: 'Activity' },
  ]

  const renderSection = (section: string) => {
    switch (section) {
      case Sections.Teams:
        return canViewTeams ? (
          <BusinessOrganizationTeams organization={organization} />
        ) : null
      case Sections.ParentHistory:
        return <BusinessOrganizationParentHistory organization={organization} />
      case Sections.Activities:
        return !activitiesQuery.currentData && loadFailed(activitiesQuery) ? (
          <LoadFailedAlert
            query={activitiesQuery}
            title="The activity could not be loaded."
          />
        ) : (
          <ActivityLogTimeline
            {...activityLog.timelineProps}
            raisedOnHref={(record) => `${LIST_HREF}/${record.key}`}
          />
        )
      default:
        return <BusinessOrganizationOverview organization={organization} />
    }
  }

  return (
    <>
      <RecordLayout
        sections={sections}
        defaultSection={Sections.Overview}
        record={{
          name: organization.name,
          recordKey: organization.code,
          parent: { label: 'Business Organizations', href: LIST_HREF },
          subtitle: 'Business Organization Details',
          descriptor: organization.levelLabel ?? undefined,
          tags: <BusinessOrganizationStateTag state={organization.state} />,
          actions:
            actionItems.length > 0 ? (
              <PageActions actionItems={actionItems} />
            ) : undefined,
        }}
        facts={<BusinessOrganizationFacts organization={organization} />}
        sectionActions={
          isActivityOpen ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : undefined
        }
      >
        {renderSection}
      </RecordLayout>
      {dialogs}
    </>
  )
}

const BusinessOrganizationPageWithAuthorization = requireFeatureFlag(
  authorizePage(
    BusinessOrganizationPage,
    'Permission',
    'Permissions.BusinessOrganizations.View',
  ),
  'business-organizations',
)

export default BusinessOrganizationPageWithAuthorization
