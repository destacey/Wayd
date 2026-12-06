'use client'

import { PageActions } from '@/src/components/common'
import { RecordLayout } from '@/src/components/common/record'
import type { RecordSection } from '@/src/components/common/record'
import { StatusHistoryTag } from '@/src/components/common/status-workflows'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage, requireFeatureFlag } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import {
  useGetVersionActivitiesQuery,
  useGetVersionQuery,
  useGetVersionStatusHistoryQuery,
  useGetVersionWorkflowActionsQuery,
  useLazyGetVersionActivitiesQuery,
} from '@/src/store/features/product-management/versions-api'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { useGetDeploymentsQuery } from '@/src/store/features/product-management/deployments-api'
import { useGetReleasePackagesQuery } from '@/src/store/features/product-management/release-packages-api'
import { DeploymentsGrid } from '../../deployments/_components'
import { ReleasePackagesGrid } from '../../release-packages/_components'
import { Button, MenuProps, Result } from 'antd'
import type { ItemType } from 'antd/es/menu/interface'
import { toApiResponseError } from '@/src/utils'
import { notFound, useRouter, useSearchParams } from 'next/navigation'
import { use, useState } from 'react'
import CorrectVersionDatesForm from '../_components/correct-version-dates-form'
import CutVersionForm from '../_components/cut-version-form'
import { versionActionAvailability } from '../_components/version-actions'
import EditVersionForm from '../_components/edit-version-form'
import MarkVersionReleasedForm from '../_components/mark-version-released-form'
import MoveVersionTargetDateForm from '../_components/move-version-target-date-form'
import RevertVersionForm from '../_components/revert-version-form'
import DeleteVersionForm from '../_components/delete-version-form'
import WithdrawVersionForm from '../_components/withdraw-version-form'
import VersionFacts from './_components/version-facts'
import VersionOverview from './_components/version-overview'
import VersionStatusHistory from './_components/version-status-history'
import VersionDetailsLoading from './loading'

enum VersionSections {
  Overview = 'overview',
  Packages = 'packages',
  Deployments = 'deployments',
  StatusHistory = 'status-history',
  Activities = 'activities',
}

const VersionDetailsPage = (props: { params: Promise<{ key: string }> }) => {
  const { key } = use(props.params)

  const [isEditOpen, setIsEditOpen] = useState<boolean>(false)
  const [isCutOpen, setIsCutOpen] = useState<boolean>(false)
  const [isCorrectDatesOpen, setIsCorrectDatesOpen] = useState<boolean>(false)
  const [isMarkReleasedOpen, setIsMarkReleasedOpen] = useState<boolean>(false)
  const [isWithdrawOpen, setIsWithdrawOpen] = useState<boolean>(false)
  const [isDeleteOpen, setIsDeleteOpen] = useState<boolean>(false)
  const [isRevertOpen, setIsRevertOpen] = useState<boolean>(false)
  const [isMoveTargetDateOpen, setIsMoveTargetDateOpen] =
    useState<boolean>(false)

  const router = useRouter()

  // The active section lives in the URL (?section=), owned by RecordLayout. Read
  // here to hold the activity query back until its section is open, and because
  // sectionActions renders for whichever section that is.
  const searchParams = useSearchParams()
  const activeSection = searchParams.get('section') ?? VersionSections.Overview

  const { hasPermissionClaim } = useAuth()
  const canUpdateVersion = hasPermissionClaim('Permissions.Delivery.Update')
  const canDeleteVersion = hasPermissionClaim('Permissions.Delivery.Delete')
  const canViewDeployments = hasPermissionClaim('Permissions.Delivery.View')
  const canViewPackages = hasPermissionClaim('Permissions.Delivery.View')

  const {
    data: version,
    error,
    isLoading,
    isFetching,
    refetch,
  } = useGetVersionQuery(key)

  const { data: statusHistory, isLoading: statusHistoryLoading } =
    useGetVersionStatusHistoryQuery(key)

  // Only someone who can act needs to know what the workflow allows. Until it
  // answers, the lifecycle actions are held back; if it fails, they are offered
  // and the server has the last word.
  const { data: workflowActions, isError: workflowActionsFailed } =
    useGetVersionWorkflowActionsQuery(key, { skip: !canUpdateVersion })
  const allowedActions = workflowActionsFailed
    ? undefined
    : (workflowActions?.map((a) => a.action) ?? [])

  // Skipped without the claim: the section is not offered, so the request would only ever 403.
  const { data: deployments, isLoading: deploymentsLoading } =
    useGetDeploymentsQuery(
      { versionId: version?.id },
      { skip: !version?.id || !canViewDeployments },
    )

  // Filtered by version rather than by product: the product-wide filter would list packages this
  // version was never part of, which reads as a wrong answer rather than a broad one.
  const { data: packages, isLoading: packagesLoading } =
    useGetReleasePackagesQuery(
      { containingVersionId: version?.id },
      { skip: !version?.id || !canViewPackages },
    )

  const activitiesQuery = useGetVersionActivitiesQuery(
    { idOrKey: version?.id ?? '', page: 1, pageSize: ACTIVITY_LOG_PAGE_SIZE },
    { skip: !version?.id || activeSection !== VersionSections.Activities },
  )
  const [fetchActivityLogPage] = useLazyGetVersionActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: version?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `version-${version?.key ?? key}-activity`,
  })

  useDocumentTitle(version ? `${version.number} - Version` : 'Version')

  if (toApiResponseError(error)?.status === 404) {
    notFound()
  }

  // Checked before the error: a Retry keeps the error until it settles, and
  // the skeleton is what shows it is under way.
  if (isLoading) {
    return <VersionDetailsLoading />
  }

  // A failed refetch counts too: the version's dialogs act on the copy they open
  // on, so one opened on the copy from before the failure would act on what the
  // refetch replaced.
  if (error) {
    if (isFetching) return <VersionDetailsLoading />
    return (
      <Result
        status="error"
        title="Failed to load the version"
        subTitle="Something went wrong fetching this version."
        extra={
          <Button type="primary" onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  if (!version) {
    return <VersionDetailsLoading />
  }

  const available = versionActionAvailability(version, allowedActions)

  const canCut = canUpdateVersion && available.canCut
  const canRelease = canUpdateVersion && available.canRelease
  const canWithdraw = canUpdateVersion && available.canWithdraw
  const canMoveTargetDate = canUpdateVersion && available.canMoveTargetDate
  const canCorrectDates = canUpdateVersion && available.canCorrectDates
  const canRevert = canUpdateVersion && available.canRevert

  const actionsMenuItems: MenuProps['items'] = (() => {
    const groups: ItemType[][] = []

    // Editing the record and correcting what was written down: neither moves the version.
    const corrections: ItemType[] = []
    if (canUpdateVersion) {
      corrections.push({
        key: 'edit',
        label: 'Edit',
        onClick: () => setIsEditOpen(true),
      })
    }
    if (canCorrectDates) {
      corrections.push({
        key: 'correct-dates',
        label: 'Correct Dates',
        onClick: () => setIsCorrectDatesOpen(true),
      })
    }
    if (corrections.length > 0) {
      groups.push(corrections)
    }

    // The lifecycle moves: each records something that happened.
    //
    // Kept apart from the corrections above because they are not the same kind of act -- a
    // correction says the record was wrong, a move says the version changed.
    const lifecycle: ItemType[] = []
    if (canCut) {
      lifecycle.push({
        key: 'cut',
        label: 'Cut',
        onClick: () => setIsCutOpen(true),
      })
    }
    if (canRelease) {
      lifecycle.push({
        key: 'version',
        label: 'Mark Released',
        onClick: () => setIsMarkReleasedOpen(true),
      })
    }
    if (canMoveTargetDate) {
      lifecycle.push({
        key: 'move-target-date',
        label: 'Move Target Date',
        onClick: () => setIsMoveTargetDateOpen(true),
      })
    }
    if (canRevert) {
      lifecycle.push({
        key: 'revert',
        label: 'Revert Version',
        danger: true,
        onClick: () => setIsRevertOpen(true),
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
    if (canDeleteVersion) {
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
    { id: VersionSections.Overview, label: 'Overview' },
    ...(canViewPackages
      ? [{ id: VersionSections.Packages, label: 'Packages' }]
      : []),
    ...(canViewDeployments
      ? [{ id: VersionSections.Deployments, label: 'Deployments' }]
      : []),
    { id: VersionSections.StatusHistory, label: 'Status History' },
    { id: VersionSections.Activities, label: 'Activity' },
  ]

  const renderSection = (section: string) => {
    if (section === VersionSections.Activities) {
      return <ActivityLogTimeline {...activityLog.timelineProps} />
    }

    if (section === VersionSections.Packages) {
      return (
        <ReleasePackagesGrid
          packages={packages ?? []}
          isLoading={packagesLoading}
          emptyMessage="This version has not shipped inside a package."
        />
      )
    }

    if (section === VersionSections.Deployments) {
      return (
        <DeploymentsGrid
          deployments={deployments ?? []}
          isLoading={deploymentsLoading}
          emptyMessage="This version has not been deployed on its own. If it shipped inside a package, its deployments are on that package."
        />
      )
    }

    if (section === VersionSections.StatusHistory) {
      return (
        <VersionStatusHistory
          idOrKey={key}
          transitions={statusHistory}
          isLoading={statusHistoryLoading}
        />
      )
    }

    return <VersionOverview version={version} />
  }

  return (
    <>
      <RecordLayout
        sections={sections}
        defaultSection={VersionSections.Overview}
        record={{
          name: version.number,
          subtitle: version.name ?? 'Version Details',
          parent: [
            { label: 'Versions', href: '/product-management/versions' },
            {
              label: version.product.name,
              href: `/product-management/products/${version.product.key}`,
            },
          ],
          recordKey: String(version.key),
          tags: (
            <StatusHistoryTag
              status={version.status}
              onOpenHistory={() =>
                router.replace(`?section=${VersionSections.StatusHistory}`, {
                  scroll: false,
                })
              }
            />
          ),
          actions:
            actionsMenuItems.length > 0 ? (
              <PageActions actionItems={actionsMenuItems} />
            ) : undefined,
        }}
        facts={<VersionFacts version={version} />}
        sectionActions={
          activeSection === VersionSections.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : undefined
        }
      >
        {(section) => renderSection(section)}
      </RecordLayout>

      {isEditOpen && (
        <EditVersionForm
          version={version}
          onFormComplete={() => {
            setIsEditOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsEditOpen(false)}
        />
      )}
      {isCorrectDatesOpen && (
        <CorrectVersionDatesForm
          version={version}
          onFormComplete={() => {
            setIsCorrectDatesOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsCorrectDatesOpen(false)}
        />
      )}
      {isCutOpen && (
        <CutVersionForm
          version={version}
          onFormComplete={() => {
            setIsCutOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsCutOpen(false)}
        />
      )}
      {isMarkReleasedOpen && (
        <MarkVersionReleasedForm
          version={version}
          onFormComplete={() => {
            setIsMarkReleasedOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsMarkReleasedOpen(false)}
        />
      )}
      {isWithdrawOpen && (
        <WithdrawVersionForm
          version={version}
          onFormComplete={() => {
            setIsWithdrawOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsWithdrawOpen(false)}
        />
      )}
      {isDeleteOpen && (
        <DeleteVersionForm
          version={version}
          onFormComplete={() => {
            setIsDeleteOpen(false)
            router.push('/product-management/versions')
          }}
          onFormCancel={() => setIsDeleteOpen(false)}
        />
      )}
      {isRevertOpen && (
        <RevertVersionForm
          version={version}
          onFormComplete={() => {
            setIsRevertOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsRevertOpen(false)}
        />
      )}
      {isMoveTargetDateOpen && (
        <MoveVersionTargetDateForm
          version={version}
          onFormComplete={() => {
            setIsMoveTargetDateOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsMoveTargetDateOpen(false)}
        />
      )}
    </>
  )
}

const VersionDetailsPageWithAuthorization = requireFeatureFlag(
  authorizePage(VersionDetailsPage, 'Permission', 'Permissions.Delivery.View'),
  'product-management',
)

export default VersionDetailsPageWithAuthorization
