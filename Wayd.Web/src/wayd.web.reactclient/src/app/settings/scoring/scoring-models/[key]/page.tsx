'use client'

import {
  LoadFailedAlert,
  PageActions,
  loadFailed,
} from '@/src/components/common'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import useAuth from '@/src/components/contexts/auth'
import { useMessage } from '@/src/components/contexts/messaging'
import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks/use-document-title'
import {
  useGetScoringModelActivitiesQuery,
  useGetScoringModelQuery,
  useGetScoringModelVersionQuery,
  useGetScoringModelVersionsQuery,
  useLazyGetScoringModelActivitiesQuery,
} from '@/src/store/features/scoring/scoring-models-api'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { apiErrorMessage } from '@/src/utils'
import type { ItemType } from 'antd/es/menu/interface'
import {
  notFound,
  usePathname,
  useRouter,
  useSearchParams,
} from 'next/navigation'
import { use, useEffect, useState } from 'react'
import ChangeScoringModelStateForm, {
  ScoringModelStateAction,
} from '../_components/change-scoring-model-state-form'
import DeleteScoringModelForm from '../_components/delete-scoring-model-form'
import DeleteScoringModelVersionForm from '../_components/delete-scoring-model-version-form'
import ScoringModelVersionForm from '../_components/scoring-model-version-form'
import EditScoringModelForm from '../_components/edit-scoring-model-form'
import ScoringModelCriteriaList from '../_components/scoring-model-criteria-list'
import ScoringModelOutputsList from '../_components/scoring-model-outputs-list'
import ScoringModelTestPanel from '../_components/scoring-model-test-panel'
import ScoringScalesList from '../_components/scoring-scales-list'
import ScoringModelDetailsLoading from './loading'
import { ScoringModelFacts, ScoringModelVersionPicker } from './_components'

enum ScoringModelSections {
  Criteria = 'criteria',
  RatingScale = 'rating-scale',
  Outputs = 'outputs',
  Activities = 'activities',
  Test = 'test',
}

/** The dialogs this record can open. One value, not one boolean each. */
type DialogId =
  | 'edit'
  | 'activate'
  | 'archive'
  | 'delete'
  | 'new-version'
  | 'edit-change-note'
  | 'delete-version'

/** The URL parameter naming the version on show; absent, the page shows the one the model is shown by. */
const VERSION_PARAM = 'version'

const ScoringModelDetailsPage = (props: {
  params: Promise<{ key: number }>
}) => {
  const { key } = use(props.params)

  const [dialog, setDialog] = useState<DialogId | null>(null)

  const messageApi = useMessage()
  const router = useRouter()
  const pathname = usePathname()

  // The model as it is shown by default: its current version, or its draft until one is activated.
  const {
    data: presented,
    isLoading,
    error,
    refetch,
  } = useGetScoringModelQuery(key.toString())
  const versionsQuery = useGetScoringModelVersionsQuery(key.toString())
  const versions = versionsQuery.data ?? []

  // The active section lives in the URL (?section=), owned by RecordLayout. Read
  // here to hold the activity query back until its section is open, and because
  // sectionActions renders for whichever section that is.
  const searchParams = useSearchParams()
  const activeSection =
    searchParams.get('section') ?? ScoringModelSections.Criteria

  // Another version than the presented one is read on its own; an unknown number falls back to the presented one.
  const requestedVersion = Number(searchParams.get(VERSION_PARAM))
  const selected = versions.find((v) => v.version === requestedVersion)
  const viewsOtherVersion =
    !!selected && !!presented && selected.id !== presented.versionId
  // currentData, not data: data keeps the last version read while the next one loads, and would show it.
  const otherVersionQuery = useGetScoringModelVersionQuery(selected?.id ?? '', {
    skip: !viewsOtherVersion,
  })
  const otherVersion = otherVersionQuery.currentData
  const scoringModel = viewsOtherVersion ? otherVersion : presented
  const reloadShown = viewsOtherVersion ? otherVersionQuery.refetch : refetch

  const currentVersion = versions.find((v) => v.state?.name === 'Active')
  const draftVersion = versions.find((v) => v.state?.name === 'Proposed')

  const showVersion = (version: number | null) => {
    const params = new URLSearchParams(searchParams.toString())
    if (version === null) params.delete(VERSION_PARAM)
    else params.set(VERSION_PARAM, String(version))
    const query = params.toString()
    router.replace(query ? `${pathname}?${query}` : pathname, {
      scroll: false,
    })
  }

  const activitiesQuery = useGetScoringModelActivitiesQuery(
    {
      idOrKey: scoringModel?.id ?? '',
      page: 1,
      pageSize: ACTIVITY_LOG_PAGE_SIZE,
    },
    {
      skip:
        !scoringModel?.id || activeSection !== ScoringModelSections.Activities,
    },
  )
  const [fetchActivityLogPage] = useLazyGetScoringModelActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: scoringModel?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `scoring-model-${scoringModel?.key ?? key}-activity`,
  })

  const { hasPermissionClaim } = useAuth()
  const canUpdate = hasPermissionClaim('Permissions.ScoringModels.Update')
  const canDelete = hasPermissionClaim('Permissions.ScoringModels.Delete')

  // Only a draft version's definition is editable: once a version has been
  // used for scoring, changing its criteria would silently rewrite past scores.
  const modelState = presented?.state?.name
  const isDraft = scoringModel?.versionState?.name === 'Proposed'
  const canManage = canUpdate && isDraft && modelState !== 'Archived'

  useDocumentTitle(
    scoringModel
      ? `${scoringModel.name} - Scoring Model Details`
      : 'Scoring Model Details',
  )

  useEffect(() => {
    if (error) {
      messageApi.error(
        apiErrorMessage(
          error,
          'An error occurred while loading scoring model details',
        ),
      )
    }
  }, [error, messageApi])

  // Without the list, the version actions and the picker cannot show.
  useEffect(() => {
    if (versionsQuery.error) {
      messageApi.error(
        apiErrorMessage(
          versionsQuery.error,
          'An error occurred while loading the scoring model versions',
        ),
      )
    }
  }, [versionsQuery.error, messageApi])

  const actionsMenuItems: ItemType[] = (() => {
    // A model that never had a version activated is deleted whole; once it has, only a later draft can go.
    const canBeDeleted = modelState === 'Proposed'
    const canDeleteVersion = isDraft && versions.length > 1
    // Archiving with a draft open would strand it, and the server refuses it.
    const canBeArchived =
      modelState === 'Active' && !!currentVersion && !draftVersion
    const canCreateVersion = canBeArchived

    const modelItems: ItemType[] = []
    const versionItems: ItemType[] = []
    const stateItems: ItemType[] = []

    if (canUpdate && modelState !== 'Archived') {
      modelItems.push({
        key: 'edit',
        label: 'Edit',
        onClick: () => setDialog('edit'),
      })
    }
    if (canDelete && canBeDeleted) {
      modelItems.push({
        key: 'delete',
        label: 'Delete',
        onClick: () => setDialog('delete'),
      })
    }

    if (canUpdate && canCreateVersion) {
      versionItems.push({
        key: 'new-version',
        label: 'New Version',
        onClick: () => setDialog('new-version'),
      })
    }
    if (canManage) {
      versionItems.push({
        key: 'edit-change-note',
        label: 'Edit Change Note',
        onClick: () => setDialog('edit-change-note'),
      })
    }
    if (canManage && canDeleteVersion) {
      versionItems.push({
        key: 'delete-version',
        label: `Delete Version ${scoringModel?.version}`,
        onClick: () => setDialog('delete-version'),
      })
    }

    if (canManage) {
      stateItems.push({
        key: 'activate',
        label: currentVersion
          ? `Activate Version ${scoringModel?.version}`
          : 'Activate',
        onClick: () => setDialog('activate'),
      })
    }
    if (canUpdate && canBeArchived) {
      stateItems.push({
        key: 'archive',
        label: 'Archive',
        onClick: () => setDialog('archive'),
      })
    }

    return [modelItems, versionItems, stateItems]
      .filter((group) => group.length > 0)
      .flatMap((group, index) =>
        index === 0
          ? group
          : [{ key: `divider-${index}`, type: 'divider' as const }, ...group],
      )
  })()

  const closeDialog = (changed: boolean) => {
    setDialog(null)
    if (changed) refetch()
  }

  // Version numbers label each entry raised on a version; the model's own entries carry none.
  const versionById = new Map(versions.map((v) => [v.id, v.version]))
  const versionOfEntry = (entry: {
    aggregateType: string
    aggregateId: string
  }) => {
    if (entry.aggregateType !== 'ScoringModel') return undefined
    const version = versionById.get(entry.aggregateId)
    return version === undefined ? undefined : `version ${version}`
  }

  // Counts come from the record's own query rather than one per section, so
  // the rail renders complete on first paint and cannot disagree with the
  // section beside it.
  const sections: RecordSection[] = [
    {
      id: ScoringModelSections.Criteria,
      label: 'Criteria',
      count: scoringModel?.criteria?.length,
    },
    {
      id: ScoringModelSections.RatingScale,
      label: 'Rating Scales',
      count: scoringModel?.scales?.length,
    },
    {
      id: ScoringModelSections.Outputs,
      label: 'Outputs',
      count: scoringModel?.outputs?.length,
    },
    { id: ScoringModelSections.Activities, label: 'Activity' },
  ]

  // Test is a tool rather than record content — it previews what the model
  // would produce without saving anything — so it sits in the rail's Reports
  // group below the divider rather than among the sections.
  const reports: RecordSection[] = [
    { id: ScoringModelSections.Test, label: 'Test' },
  ]

  const renderSection = (section: string) => {
    switch (section as ScoringModelSections) {
      case ScoringModelSections.Criteria:
        return (
          <ScoringModelCriteriaList
            scoringModel={scoringModel!}
            canManage={canManage}
            loadData={reloadShown}
          />
        )
      case ScoringModelSections.RatingScale:
        return (
          <ScoringScalesList
            scoringModel={scoringModel!}
            canManage={canManage}
            loadData={reloadShown}
          />
        )
      case ScoringModelSections.Outputs:
        return (
          <ScoringModelOutputsList
            scoringModel={scoringModel!}
            canManage={canManage}
            loadData={reloadShown}
          />
        )
      case ScoringModelSections.Activities:
        return (
          <ActivityLogTimeline
            {...activityLog.timelineProps}
            entryContext={versionOfEntry}
          />
        )
      case ScoringModelSections.Test:
        return <ScoringModelTestPanel scoringModel={scoringModel!} />
      default:
        return null
    }
  }

  if (viewsOtherVersion && !otherVersion && loadFailed(otherVersionQuery)) {
    return (
      <LoadFailedAlert
        query={otherVersionQuery}
        title={`Failed to load version ${requestedVersion}.`}
      />
    )
  }

  // A requested version is resolved through the list, so wait for it rather than show the default version first.
  const awaitsRequestedVersion =
    searchParams.has(VERSION_PARAM) && versionsQuery.isLoading
  if (
    isLoading ||
    awaitsRequestedVersion ||
    (viewsOtherVersion && !otherVersion)
  ) {
    return <ScoringModelDetailsLoading />
  }

  if (!presented || !scoringModel) {
    return notFound()
  }

  return (
    <>
      <RecordLayout
        sections={sections}
        reports={reports}
        defaultSection={ScoringModelSections.Criteria}
        record={{
          name: scoringModel.name,
          recordKey: String(scoringModel.key),
          parent: {
            label: 'Scoring Models',
            href: '/settings/scoring/scoring-models',
          },
          subtitle: 'Scoring Model Details',
          tags: (
            <ScoringModelVersionPicker
              versions={versions}
              value={scoringModel.version}
              onChange={(version) =>
                showVersion(version === presented.version ? null : version)
              }
            />
          ),
          actions:
            actionsMenuItems.length > 0 ? (
              <PageActions actionItems={actionsMenuItems} />
            ) : undefined,
        }}
        facts={<ScoringModelFacts scoringModel={scoringModel} />}
        sectionActions={
          activeSection === ScoringModelSections.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : undefined
        }
      >
        {(section) => renderSection(section)}
      </RecordLayout>

      {dialog === 'edit' && (
        <EditScoringModelForm
          scoringModelId={scoringModel.id}
          onFormComplete={() => closeDialog(true)}
          onFormCancel={() => closeDialog(false)}
        />
      )}
      {(dialog === 'activate' || dialog === 'archive') && (
        <ChangeScoringModelStateForm
          scoringModel={scoringModel}
          stateAction={
            dialog === 'activate'
              ? ScoringModelStateAction.Activate
              : ScoringModelStateAction.Archive
          }
          currentVersion={
            dialog === 'activate' ? currentVersion?.version : undefined
          }
          onFormComplete={() => {
            closeDialog(true)
            // The activated version is now the one shown by default.
            if (dialog === 'activate') showVersion(null)
          }}
          onFormCancel={() => closeDialog(false)}
        />
      )}
      {dialog === 'new-version' && currentVersion && (
        <ScoringModelVersionForm
          mode="create"
          scoringModelId={presented.id}
          currentVersion={currentVersion.version}
          onFormComplete={() => {
            closeDialog(true)
            showVersion(Math.max(...versions.map((v) => v.version)) + 1)
          }}
          onFormCancel={() => closeDialog(false)}
        />
      )}
      {dialog === 'edit-change-note' && (
        <ScoringModelVersionForm
          mode="edit"
          versionId={scoringModel.versionId}
          version={scoringModel.version}
          changeNote={scoringModel.changeNote}
          onFormComplete={() => closeDialog(true)}
          onFormCancel={() => closeDialog(false)}
        />
      )}
      {dialog === 'delete-version' && (
        <DeleteScoringModelVersionForm
          scoringModelId={presented.id}
          scoringModelName={scoringModel.name}
          versionId={scoringModel.versionId}
          version={scoringModel.version}
          onFormComplete={() => {
            closeDialog(true)
            showVersion(null)
          }}
          onFormCancel={() => closeDialog(false)}
        />
      )}
      {dialog === 'delete' && (
        <DeleteScoringModelForm
          scoringModel={scoringModel}
          onFormComplete={() => {
            setDialog(null)
            router.push('/settings/scoring/scoring-models')
          }}
          onFormCancel={() => closeDialog(false)}
        />
      )}
    </>
  )
}

const ScoringModelDetailsPageWithAuthorization = authorizePage(
  ScoringModelDetailsPage,
  'Permission',
  'Permissions.ScoringModels.View',
)

export default ScoringModelDetailsPageWithAuthorization
