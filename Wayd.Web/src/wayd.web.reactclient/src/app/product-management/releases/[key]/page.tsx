'use client'

import { PageActions } from '@/src/components/common'
import { RecordLayout } from '@/src/components/common/record'
import type { RecordSection } from '@/src/components/common/record'
import { StatusHistoryTag } from '@/src/components/common/status-workflows'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage, requireFeatureFlag } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import {
  useGetReleaseActivitiesQuery,
  useGetReleaseQuery,
  useGetReleaseStatusHistoryQuery,
  useGetReleaseWorkflowActionsQuery,
  useLazyGetReleaseActivitiesQuery,
} from '@/src/store/features/product-management/releases-api'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { Button, MenuProps, Result } from 'antd'
import type { ItemType } from 'antd/es/menu/interface'
import { toApiResponseError } from '@/src/utils'
import { notFound, useRouter, useSearchParams } from 'next/navigation'
import { use, useState } from 'react'
import CorrectReleaseDatesForm from '../_components/correct-release-dates-form'
import EditReleaseForm from '../_components/edit-release-form'
import MarkReleaseReleasedForm from '../_components/mark-release-released-form'
import MoveReleaseTargetDateForm from '../_components/move-release-target-date-form'
import { releaseActionAvailability } from '../_components/release-actions'
import RevertReleaseForm from '../_components/revert-release-form'
import SetReleaseContentsForm from '../_components/set-release-contents-form'
import DeleteReleaseForm from '../_components/delete-release-form'
import WithdrawReleaseForm from '../_components/withdraw-release-form'
import ReleaseContents from './_components/release-contents'
import ReleaseFacts from './_components/release-facts'
import ReleaseOverview from './_components/release-overview'
import ReleaseStatusHistory from './_components/release-status-history'
import ReleaseDetailsLoading from './loading'

enum ReleaseSections {
  Overview = 'overview',
  Contents = 'contents',
  StatusHistory = 'status-history',
  Activities = 'activities',
}

const ReleaseDetailsPage = (props: { params: Promise<{ key: string }> }) => {
  const { key } = use(props.params)

  const [isEditOpen, setIsEditOpen] = useState<boolean>(false)
  const [isContentsOpen, setIsContentsOpen] = useState<boolean>(false)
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
  const activeSection = searchParams.get('section') ?? ReleaseSections.Overview

  const { hasPermissionClaim } = useAuth()
  const canUpdateRelease = hasPermissionClaim('Permissions.Releases.Update')
  const canDeleteRelease = hasPermissionClaim('Permissions.Releases.Delete')

  const {
    data: release,
    error,
    isLoading,
    isFetching,
    refetch,
  } = useGetReleaseQuery(key)

  const { data: statusHistory, isLoading: statusHistoryLoading } =
    useGetReleaseStatusHistoryQuery(key)

  // Only someone who can act needs to know what the workflow allows. Until it
  // answers, the lifecycle actions are held back; if it fails, they are offered
  // and the server has the last word.
  const { data: workflowActions, isError: workflowActionsFailed } =
    useGetReleaseWorkflowActionsQuery(key, { skip: !canUpdateRelease })
  const allowedActions = workflowActionsFailed
    ? undefined
    : (workflowActions?.map((a) => a.action) ?? [])

  const activitiesQuery = useGetReleaseActivitiesQuery(
    { idOrKey: release?.id ?? '', page: 1, pageSize: ACTIVITY_LOG_PAGE_SIZE },
    { skip: !release?.id || activeSection !== ReleaseSections.Activities },
  )
  const [fetchActivityLogPage] = useLazyGetReleaseActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: release?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `release-${release?.key ?? key}-activity`,
  })

  useDocumentTitle(release ? `${release.version} - Release` : 'Release')

  if (toApiResponseError(error)?.status === 404) {
    notFound()
  }

  // Checked before the error: a Retry keeps the error until it settles, and
  // the skeleton is what shows it is under way.
  if (isLoading) {
    return <ReleaseDetailsLoading />
  }

  // A failed refetch counts too: Set Contents saves the whole list from the
  // release it opens on, so a dialog opened on the copy from before the failure
  // would undo whatever the refetch was for.
  if (error) {
    if (isFetching) return <ReleaseDetailsLoading />
    return (
      <Result
        status="error"
        title="Failed to load the release"
        subTitle="Something went wrong fetching this release."
        extra={
          <Button type="primary" onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  if (!release) {
    return <ReleaseDetailsLoading />
  }

  const available = releaseActionAvailability(release, allowedActions)

  const canEditContents = canUpdateRelease && available.canEditContents
  const canRelease = canUpdateRelease && available.canRelease
  const canWithdraw = canUpdateRelease && available.canWithdraw
  const canMoveTargetDate = canUpdateRelease && available.canMoveTargetDate
  const canCorrectDates = canUpdateRelease && available.canCorrectDates
  const canRevert = canUpdateRelease && available.canRevert

  const actionsMenuItems: MenuProps['items'] = (() => {
    const groups: ItemType[][] = []

    // Editing the record and correcting what was written down: neither moves the release.
    const corrections: ItemType[] = []
    if (canUpdateRelease) {
      corrections.push({
        key: 'edit',
        label: 'Edit',
        onClick: () => setIsEditOpen(true),
      })
    }
    if (canEditContents) {
      corrections.push({
        key: 'contents',
        label: 'Edit Contents',
        // Saves the whole list from the release as loaded, so not while a reload is on the way.
        disabled: isFetching,
        onClick: () => setIsContentsOpen(true),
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
    // correction says the record was wrong, a move says the release changed.
    const lifecycle: ItemType[] = []
    if (canRelease) {
      lifecycle.push({
        key: 'release',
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
        label: 'Revert Release',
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
    if (canDeleteRelease) {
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
    { id: ReleaseSections.Overview, label: 'Overview' },
    { id: ReleaseSections.Contents, label: 'Contents' },
    { id: ReleaseSections.StatusHistory, label: 'Status History' },
    { id: ReleaseSections.Activities, label: 'Activity' },
  ]

  const renderSection = (section: string) => {
    if (section === ReleaseSections.Activities) {
      return <ActivityLogTimeline {...activityLog.timelineProps} />
    }

    if (section === ReleaseSections.Contents) {
      return <ReleaseContents release={release} />
    }

    if (section === ReleaseSections.StatusHistory) {
      return (
        <ReleaseStatusHistory
          idOrKey={key}
          transitions={statusHistory}
          isLoading={statusHistoryLoading}
        />
      )
    }

    return <ReleaseOverview release={release} />
  }

  return (
    <>
      <RecordLayout
        sections={sections}
        defaultSection={ReleaseSections.Overview}
        record={{
          name: release.version,
          subtitle: release.name ?? 'Release Details',
          parent: [
            { label: 'Releases', href: '/product-management/releases' },
            // A release spanning product lines has no product, so the crumb is omitted rather than
            // pointing nowhere.
            ...(release.product
              ? [
                  {
                    label: release.product.name,
                    href: `/product-management/products/${release.product.key}`,
                  },
                ]
              : []),
          ],
          recordKey: String(release.key),
          tags: (
            <StatusHistoryTag
              status={release.status}
              onOpenHistory={() =>
                router.replace(`?section=${ReleaseSections.StatusHistory}`, {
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
        facts={<ReleaseFacts release={release} />}
        sectionActions={
          activeSection === ReleaseSections.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : undefined
        }
      >
        {(section) => renderSection(section)}
      </RecordLayout>

      {isEditOpen && (
        <EditReleaseForm
          release={release}
          onFormComplete={() => {
            setIsEditOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsEditOpen(false)}
        />
      )}
      {isContentsOpen && (
        <SetReleaseContentsForm
          release={release}
          onFormComplete={() => {
            setIsContentsOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsContentsOpen(false)}
        />
      )}
      {isCorrectDatesOpen && (
        <CorrectReleaseDatesForm
          release={release}
          onFormComplete={() => {
            setIsCorrectDatesOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsCorrectDatesOpen(false)}
        />
      )}
      {isMarkReleasedOpen && (
        <MarkReleaseReleasedForm
          release={release}
          onFormComplete={() => {
            setIsMarkReleasedOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsMarkReleasedOpen(false)}
        />
      )}
      {isWithdrawOpen && (
        <WithdrawReleaseForm
          release={release}
          onFormComplete={() => {
            setIsWithdrawOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsWithdrawOpen(false)}
        />
      )}
      {isDeleteOpen && (
        <DeleteReleaseForm
          release={release}
          onFormComplete={() => {
            setIsDeleteOpen(false)
            router.push('/product-management/releases')
          }}
          onFormCancel={() => setIsDeleteOpen(false)}
        />
      )}
      {isRevertOpen && (
        <RevertReleaseForm
          release={release}
          onFormComplete={() => {
            setIsRevertOpen(false)
            refetch()
          }}
          onFormCancel={() => setIsRevertOpen(false)}
        />
      )}
      {isMoveTargetDateOpen && (
        <MoveReleaseTargetDateForm
          release={release}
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

const ReleaseDetailsPageWithAuthorization = requireFeatureFlag(
  authorizePage(ReleaseDetailsPage, 'Permission', 'Permissions.Releases.View'),
  'product-management',
)

export default ReleaseDetailsPageWithAuthorization
