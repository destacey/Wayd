'use client'

import { PageActions } from '@/src/components/common'
import { RecordLayout } from '@/src/components/common/record'
import type { RecordSection } from '@/src/components/common/record'
import { StatusHistoryTag } from '@/src/components/common/status-workflows'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage, requireFeatureFlag } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import {
  useGetReleasePackageActivitiesQuery,
  useGetReleasePackageQuery,
  useGetReleasePackageStatusHistoryQuery,
  useGetReleasePackageWorkflowActionsQuery,
  useLazyGetReleasePackageActivitiesQuery,
} from '@/src/store/features/product-management/release-packages-api'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { useGetDeploymentsQuery } from '@/src/store/features/product-management/deployments-api'
import { Button, MenuProps, Result } from 'antd'
import type { ItemType } from 'antd/es/menu/interface'
import { toApiResponseError } from '@/src/utils'
import { notFound, useRouter, useSearchParams } from 'next/navigation'
import { use, useState } from 'react'
import { DeploymentsGrid } from '../../deployments/_components'
import CorrectReleasePackageDatesForm from '../_components/correct-release-package-dates-form'
import MarkReleasePackageReleasedForm from '../_components/mark-release-package-released-form'
import { releasePackageActionAvailability } from '../_components/release-package-actions'
import SetReleasePackageManifestForm from '../_components/set-release-package-manifest-form'
import DeleteReleasePackageForm from '../_components/delete-release-package-form'
import WithdrawReleasePackageForm from '../_components/withdraw-release-package-form'
import ReleasePackageFacts from './_components/release-package-facts'
import ReleasePackageManifest from './_components/release-package-manifest'
import ReleasePackageStatusHistory from './_components/release-package-status-history'
import ReleasePackageDetailsLoading from './loading'

enum ReleasePackageSections {
  Manifest = 'manifest',
  Deployments = 'deployments',
  StatusHistory = 'status-history',
  Activities = 'activities',
}

const ReleasePackageDetailsPage = (props: {
  params: Promise<{ key: string }>
}) => {
  const { key } = use(props.params)

  const [isManifestOpen, setIsManifestOpen] = useState<boolean>(false)
  const [isReleaseOpen, setIsReleaseOpen] = useState<boolean>(false)
  const [isCorrectDatesOpen, setIsCorrectDatesOpen] = useState<boolean>(false)
  const [isWithdrawOpen, setIsWithdrawOpen] = useState<boolean>(false)
  const [isDeleteOpen, setIsDeleteOpen] = useState<boolean>(false)

  const router = useRouter()

  // The active section lives in the URL (?section=), owned by RecordLayout. Read
  // here to hold the activity query back until its section is open, and because
  // sectionActions renders for whichever section that is.
  const searchParams = useSearchParams()
  const activeSection =
    searchParams.get('section') ?? ReleasePackageSections.Manifest

  const { hasPermissionClaim } = useAuth()
  const canUpdatePackage = hasPermissionClaim('Permissions.Delivery.Update')
  const canDeletePackage = hasPermissionClaim('Permissions.Delivery.Delete')
  const canViewDeployments = hasPermissionClaim('Permissions.Delivery.View')

  const {
    data: releasePackage,
    error,
    isLoading,
    isFetching,
    refetch,
  } = useGetReleasePackageQuery(key)

  const { data: statusHistory, isLoading: statusHistoryLoading } =
    useGetReleasePackageStatusHistoryQuery(key)

  // Only someone who can act needs to know what the workflow allows. Until it
  // answers, the lifecycle actions are held back; if it fails, they are offered
  // and the server has the last word.
  const { data: workflowActions, isError: workflowActionsFailed } =
    useGetReleasePackageWorkflowActionsQuery(key, { skip: !canUpdatePackage })
  const allowedActions = workflowActionsFailed
    ? undefined
    : (workflowActions?.map((a) => a.action) ?? [])

  // Skipped without the claim: the section is not offered, so the request would only ever 403.
  const { data: deployments, isLoading: deploymentsLoading } =
    useGetDeploymentsQuery(
      { packageId: releasePackage?.id },
      { skip: !releasePackage?.id || !canViewDeployments },
    )

  const activitiesQuery = useGetReleasePackageActivitiesQuery(
    {
      idOrKey: releasePackage?.id ?? '',
      page: 1,
      pageSize: ACTIVITY_LOG_PAGE_SIZE,
    },
    {
      skip:
        !releasePackage?.id ||
        activeSection !== ReleasePackageSections.Activities,
    },
  )
  const [fetchActivityLogPage] = useLazyGetReleasePackageActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: releasePackage?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `release-package-${releasePackage?.key ?? key}-activity`,
  })

  useDocumentTitle(
    releasePackage ? `${releasePackage.version} - Package` : 'Release Package',
  )

  if (toApiResponseError(error)?.status === 404) {
    notFound()
  }

  // Checked before the error: a Retry keeps the error until it settles, and
  // the skeleton is what shows it is under way.
  if (isLoading) {
    return <ReleasePackageDetailsLoading />
  }

  // A failed refetch counts too: Set Manifest saves every line from the package
  // it opens on, so a dialog opened on the copy from before the failure would
  // undo whatever the refetch was for.
  if (error) {
    if (isFetching) return <ReleasePackageDetailsLoading />
    return (
      <Result
        status="error"
        title="Failed to load the release package"
        subTitle="Something went wrong fetching this package."
        extra={
          <Button type="primary" onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  if (!releasePackage) {
    return <ReleasePackageDetailsLoading />
  }

  const available = releasePackageActionAvailability(
    releasePackage,
    allowedActions,
  )

  const canEditManifest = canUpdatePackage && available.canEditManifest
  const canRelease = canUpdatePackage && available.canRelease
  const canWithdraw = canUpdatePackage && available.canWithdraw
  const canCorrectDates = canUpdatePackage && available.canCorrectDates

  const actionsMenuItems: MenuProps['items'] = (() => {
    const groups: ItemType[][] = []

    const edits: ItemType[] = []
    if (canEditManifest) {
      edits.push({
        key: 'edit-manifest',
        label: 'Edit Manifest',
        // Saves every line from the package as loaded, so not while a reload is on the way.
        disabled: isFetching,
        onClick: () => setIsManifestOpen(true),
      })
    }
    if (canCorrectDates) {
      edits.push({
        key: 'correct-dates',
        label: 'Correct Dates',
        onClick: () => setIsCorrectDatesOpen(true),
      })
    }
    groups.push(edits)

    // The lifecycle moves: each records something that happened to the package.
    const lifecycle: ItemType[] = []
    if (canRelease) {
      lifecycle.push({
        key: 'release',
        label: 'Mark Released',
        onClick: () => setIsReleaseOpen(true),
      })
    }
    if (canWithdraw) {
      lifecycle.push({
        key: 'withdraw',
        label: 'Withdraw',
        danger: true,
        onClick: () => setIsWithdrawOpen(true),
      })
    }
    if (lifecycle.length > 0) {
      groups.push(lifecycle)
    }
    if (canDeletePackage) {
      groups.push([
        {
          key: 'delete',
          label: 'Delete',
          danger: true,
          onClick: () => setIsDeleteOpen(true),
        },
      ])
    }

    return groups
      .filter((group) => group.length > 0)
      .flatMap((group, index) =>
        index === 0
          ? group
          : [{ type: 'divider' as const, key: `divider-${index}` }, ...group],
      )
  })()

  const sections: RecordSection[] = [
    { id: ReleasePackageSections.Manifest, label: 'Manifest' },
    ...(canViewDeployments
      ? [{ id: ReleasePackageSections.Deployments, label: 'Deployments' }]
      : []),
    { id: ReleasePackageSections.StatusHistory, label: 'Status History' },
    { id: ReleasePackageSections.Activities, label: 'Activity' },
  ]

  const renderSection = (section: string) => {
    if (section === ReleasePackageSections.Activities) {
      return <ActivityLogTimeline {...activityLog.timelineProps} />
    }

    if (section === ReleasePackageSections.Deployments) {
      return (
        <DeploymentsGrid
          deployments={deployments ?? []}
          isLoading={deploymentsLoading}
          emptyMessage="This package has not been deployed."
        />
      )
    }

    if (section === ReleasePackageSections.StatusHistory) {
      return (
        <ReleasePackageStatusHistory
          idOrKey={key}
          transitions={statusHistory}
          isLoading={statusHistoryLoading}
        />
      )
    }

    return (
      <ReleasePackageManifest components={releasePackage.components ?? []} />
    )
  }

  return (
    <>
      <RecordLayout
        sections={sections}
        defaultSection={ReleasePackageSections.Manifest}
        record={{
          name: releasePackage.version,
          subtitle: releasePackage.name ?? 'Release Package Details',
          parent: [
            {
              label: 'Release Packages',
              href: '/product-management/release-packages',
            },
          ],
          recordKey: String(releasePackage.key),
          tags: (
            <StatusHistoryTag
              status={releasePackage.status}
              onOpenHistory={() =>
                router.replace(
                  `?section=${ReleasePackageSections.StatusHistory}`,
                  { scroll: false },
                )
              }
            />
          ),
          actions:
            actionsMenuItems.length > 0 ? (
              <PageActions actionItems={actionsMenuItems} />
            ) : undefined,
        }}
        facts={<ReleasePackageFacts releasePackage={releasePackage} />}
        sectionActions={
          activeSection === ReleasePackageSections.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : undefined
        }
      >
        {(section) => renderSection(section)}
      </RecordLayout>

      {isManifestOpen && (
        <SetReleasePackageManifestForm
          releasePackage={releasePackage}
          onFormComplete={() => {
            setIsManifestOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsManifestOpen(false)}
        />
      )}
      {isReleaseOpen && (
        <MarkReleasePackageReleasedForm
          releasePackage={releasePackage}
          onFormComplete={() => {
            setIsReleaseOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsReleaseOpen(false)}
        />
      )}
      {isCorrectDatesOpen && (
        <CorrectReleasePackageDatesForm
          releasePackage={releasePackage}
          onFormComplete={() => {
            setIsCorrectDatesOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsCorrectDatesOpen(false)}
        />
      )}
      {isWithdrawOpen && (
        <WithdrawReleasePackageForm
          releasePackage={releasePackage}
          onFormComplete={() => {
            setIsWithdrawOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsWithdrawOpen(false)}
        />
      )}
      {isDeleteOpen && (
        <DeleteReleasePackageForm
          releasePackage={releasePackage}
          onFormComplete={() => {
            setIsDeleteOpen(false)
            router.push('/product-management/release-packages')
          }}
          onFormCancel={() => setIsDeleteOpen(false)}
        />
      )}
    </>
  )
}

const ReleasePackageDetailsPageWithAuthorization = requireFeatureFlag(
  authorizePage(
    ReleasePackageDetailsPage,
    'Permission',
    'Permissions.Delivery.View',
  ),
  'product-management',
)

export default ReleasePackageDetailsPageWithAuthorization
