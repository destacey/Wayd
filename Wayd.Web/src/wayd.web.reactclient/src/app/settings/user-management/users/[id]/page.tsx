'use client'

import { InactiveTag, PageActions } from '@/src/components/common'
import { personInitials } from '@/src/components/common/record-initials'
import { RecordLayout, RecordSection } from '@/src/components/common/record'
import useAuth from '@/src/components/contexts/auth'
import { authorizePage } from '@/src/components/hoc'
import { useDocumentTitle } from '@/src/hooks'
import { useGetAuthProvidersQuery } from '@/src/store/features/common/auth-providers-api'
import {
  useGetUserActivitiesQuery,
  useGetUserQuery,
  useLazyGetUserActivitiesQuery,
} from '@/src/store/features/user-management/users-api'
import { isOwnAccount } from '../_components/is-own-account'
import {
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogExportButton,
  ActivityLogTimeline,
  useActivityLog,
} from '@/src/components/common/activities'
import { Button, Result, Space } from 'antd'
import type { ItemType } from 'antd/es/menu/interface'
import { notFound, useSearchParams } from 'next/navigation'
import { use, useState } from 'react'
import { toApiResponseError } from '@/src/utils'
import {
  ConvertToLocalAccountForm,
  EditUserForm,
  ManageUserRolesForm,
  ResetPasswordForm,
  StageProviderMigrationForm,
  StageSignInTenantForm,
  UserAccountActionForm,
  useUserAccountActions,
} from '../_components'
import UserDetailsLoading from './loading'
import { StagedLinkTag, UserOverview } from './_components'

enum UserSections {
  Overview = 'overview',
  Activities = 'activities',
}

/** The dialogs this record can open. One value, not one boolean each. */
type DialogId =
  | 'edit'
  | 'manage-roles'
  | 'reset-password'
  | 'stage-provider-migration'
  | 'stage-sign-in-tenant'
  | 'convert-to-local'

const UserDetailsPage = (props: { params: Promise<{ id: string }> }) => {
  const { id } = use(props.params)

  const [dialog, setDialog] = useState<DialogId | null>(null)

  const { hasPermissionClaim, user: authUser } = useAuth()
  const canUpdateUser = hasPermissionClaim('Permissions.Users.Update')
  const canUpdateUserRoles = hasPermissionClaim('Permissions.UserRoles.Update')

  const {
    getAccountActionMenuItems,
    pendingAction,
    chooseAccountAction,
    closeAccountAction,
  } = useUserAccountActions()
  const {
    data: user,
    isLoading,
    isFetching,
    error,
    refetch,
  } = useGetUserQuery(id)

  const searchParams = useSearchParams()
  const activeSection = searchParams.get('section') ?? UserSections.Overview

  const activitiesQuery = useGetUserActivitiesQuery(
    {
      idOrKey: user?.id ?? '',
      page: 1,
      pageSize: ACTIVITY_LOG_PAGE_SIZE,
    },
    {
      skip: !user?.id || activeSection !== UserSections.Activities,
    },
  )
  const [fetchActivityLogPage] = useLazyGetUserActivitiesQuery()

  const activityLog = useActivityLog({
    idOrKey: user?.id,
    query: activitiesQuery,
    fetchPage: fetchActivityLogPage,
    exportFilename: `user-${user?.userName ?? id}-activity`,
  })
  const { data: authProviders } = useGetAuthProvidersQuery()
  const oidcProviders = authProviders?.oidc ?? []
  // Whether a staged link has expired is judged against when the page opened;
  // a link that lapses while it is open reads as pending until it reloads.
  const [now] = useState(() => Date.now())

  const isLocalUser = user?.loginProvider === 'Wayd'
  const isEntraUser = user?.loginProvider === 'MicrosoftEntraId'
  const isOidcUser = !isLocalUser
  const hasPendingMigration = !!user?.pendingMigrationTenantId
  const hasPendingProviderMigration = !!user?.pendingMigrationProviderId
  // An Entra user with no active identity can't sign in yet; their pending
  // tenant is the link their next sign-in completes, not a move to cancel.
  const awaitsFirstEntraSignIn = isEntraUser && !user?.hasActiveIdentity
  // Only offer "Change Identity Provider" when an enabled OIDC provider exists
  // that differs from the user's current one. The public auth/providers
  // endpoint returns only enabled providers, so no extra filter is needed.
  const canChangeProvider =
    oidcProviders.length > 0 &&
    oidcProviders.some((p) => p.name !== user?.loginProvider)

  const fullName = user ? `${user.firstName} ${user.lastName}` : ''
  useDocumentTitle(user ? `${fullName} - User Details` : 'User Details')

  const actionsMenuItems: ItemType[] = (() => {
    if (!user) return []

    const items: ItemType[] = []
    if (canUpdateUser) {
      items.push({
        key: 'edit',
        label: 'Edit',
        onClick: () => setDialog('edit'),
      })
      items.push(
        ...getAccountActionMenuItems({
          id: user.id,
          userName: user.userName!,
          firstName: user.firstName!,
          lastName: user.lastName!,
          isActive: user.isActive,
          isLockedOut:
            !!user.lockoutEnd && new Date(user.lockoutEnd) > new Date(),
        }),
      )
    }

    const secondaryItems: ItemType[] = []
    if (canUpdateUser && isLocalUser) {
      secondaryItems.push({
        key: 'reset-password',
        label: 'Reset Password',
        onClick: () => setDialog('reset-password'),
      })
    }
    if (canUpdateUser && awaitsFirstEntraSignIn) {
      secondaryItems.push({
        key: 'stage-sign-in-tenant',
        label: 'Set Sign-in Tenant',
        onClick: () => setDialog('stage-sign-in-tenant'),
      })
    }
    // Staging a tenant migration is a bulk action on the provider page.
    // Cancelling one user's pending migration stays here, where the pending
    // state is visible.
    if (
      canUpdateUser &&
      isEntraUser &&
      hasPendingMigration &&
      !awaitsFirstEntraSignIn
    ) {
      secondaryItems.push({
        key: 'cancel-migration',
        label: 'Cancel Pending Migration',
        onClick: () =>
          chooseAccountAction({
            action: 'cancel-tenant-migration',
            userId: user.id,
            userName: fullName,
          }),
      })
    }
    if (canUpdateUser && canChangeProvider) {
      secondaryItems.push({
        key: 'change-provider',
        label: hasPendingProviderMigration
          ? 'Replace Pending Provider Migration'
          : 'Change Identity Provider',
        onClick: () => setDialog('stage-provider-migration'),
      })
      if (hasPendingProviderMigration) {
        secondaryItems.push({
          key: 'cancel-provider-migration',
          label: 'Cancel Pending Provider Migration',
          onClick: () =>
            chooseAccountAction({
              action: 'cancel-provider-migration',
              userId: user.id,
              userName: fullName,
            }),
        })
      }
    }
    if (canUpdateUser && isOidcUser) {
      secondaryItems.push({
        key: 'convert-to-local',
        label: 'Convert to Local Account',
        onClick: () => setDialog('convert-to-local'),
      })
    }
    // Your own roles are changed by another administrator, never by you.
    if (canUpdateUserRoles && !isOwnAccount(user, authUser?.username)) {
      secondaryItems.push({
        key: 'manage-roles',
        label: 'Manage Roles',
        onClick: () => setDialog('manage-roles'),
      })
    }
    if (secondaryItems.length > 0 && items.length > 0) {
      items.push({ key: 'divider', type: 'divider' })
    }
    items.push(...secondaryItems)
    return items
  })()

  // No facts panel, which is closed by default and holds reference material
  // beside content. An account's own fields are what the page is for, so they
  // and its identity history stack in Overview.
  const sections: RecordSection[] = [
    { id: UserSections.Overview, label: 'Overview' },
    { id: UserSections.Activities, label: 'Activity' },
  ]

  if (toApiResponseError(error)?.status === 404) {
    return notFound()
  }

  // Checked before the error: a Retry keeps the error until it settles, and
  // the skeleton is what shows it is under way.
  if (isLoading) {
    return <UserDetailsLoading />
  }

  // A failed refetch counts too, so the page never offers its dialogs on the
  // copy from before the failure.
  if (error) {
    if (isFetching) return <UserDetailsLoading />
    return (
      <Result
        status="error"
        title="Failed to load the user"
        subTitle="Something went wrong fetching this user."
        extra={
          <Button type="primary" onClick={() => refetch()}>
            Retry
          </Button>
        }
      />
    )
  }

  if (!user) {
    return <UserDetailsLoading />
  }

  // A staged migration is a state of the account, so it reads in the identity
  // bar beside the active tag rather than as a banner one section owns — it
  // stays visible whichever section is open, and disappears when the rebind
  // completes on the user's next sign-in. A link staged more than 14 days ago
  // reads as expired: the sign-in no longer completes it.
  const tags = (
    <Space size={4} wrap>
      <InactiveTag isActive={user.isActive} />
      {hasPendingMigration &&
        (awaitsFirstEntraSignIn ? (
          <StagedLinkTag
            label="First sign-in"
            expiresAt={user.pendingMigrationTenantExpiresAt}
            now={now}
            renewal="Use Set Sign-in Tenant to give them another 14 days."
          />
        ) : (
          <StagedLinkTag
            label="Tenant migration"
            expiresAt={user.pendingMigrationTenantExpiresAt}
            now={now}
            renewal="Stage them again with Migrate Users to New Tenant on the provider's page."
          />
        ))}
      {hasPendingProviderMigration && (
        <StagedLinkTag
          label="Provider migration"
          expiresAt={user.pendingMigrationProviderExpiresAt}
          now={now}
          renewal="Use Replace Pending Provider Migration with the same provider to give them another 14 days."
        />
      )}
    </Space>
  )

  return (
    <>
      <RecordLayout
        sections={sections}
        defaultSection={UserSections.Overview}
        record={{
          name: fullName,
          avatar: {
            initials: personInitials(user.firstName, user.lastName),
          },
          parent: {
            label: 'Users',
            href: '/settings/user-management/users',
          },
          subtitle: 'User Details',
          tags,
          actions:
            actionsMenuItems.length > 0 ? (
              <PageActions actionItems={actionsMenuItems} />
            ) : undefined,
        }}
        sectionActions={
          activeSection === UserSections.Activities ? (
            <ActivityLogExportButton activityLog={activityLog} />
          ) : undefined
        }
      >
        {(section) =>
          section === UserSections.Activities ? (
            <ActivityLogTimeline {...activityLog.timelineProps} />
          ) : (
            <UserOverview user={user} />
          )
        }
      </RecordLayout>

      {dialog === 'edit' && (
        <EditUserForm
          user={user}
          onFormUpdate={() => setDialog(null)}
          onFormCancel={() => setDialog(null)}
        />
      )}
      {dialog === 'manage-roles' && (
        <ManageUserRolesForm
          userId={user.id}
          onFormComplete={() => setDialog(null)}
          onFormCancel={() => setDialog(null)}
        />
      )}
      {dialog === 'reset-password' && (
        <ResetPasswordForm
          userId={user.id}
          userName={fullName}
          onFormComplete={() => setDialog(null)}
          onFormCancel={() => setDialog(null)}
        />
      )}
      {dialog === 'stage-provider-migration' && (
        <StageProviderMigrationForm
          userId={user.id}
          userName={fullName}
          currentLoginProvider={user.loginProvider}
          currentPendingProviderId={user.pendingMigrationProviderId}
          onFormComplete={() => setDialog(null)}
          onFormCancel={() => setDialog(null)}
        />
      )}
      {dialog === 'stage-sign-in-tenant' && (
        <StageSignInTenantForm
          userId={user.id}
          userName={fullName}
          currentTenantId={user.pendingMigrationTenantId}
          onFormComplete={() => setDialog(null)}
          onFormCancel={() => setDialog(null)}
        />
      )}
      {dialog === 'convert-to-local' && (
        <ConvertToLocalAccountForm
          userId={user.id}
          userName={fullName}
          onFormComplete={() => setDialog(null)}
          onFormCancel={() => setDialog(null)}
        />
      )}
      {pendingAction && (
        <UserAccountActionForm
          {...pendingAction}
          onFormComplete={closeAccountAction}
          onFormCancel={closeAccountAction}
        />
      )}
    </>
  )
}

const UserDetailsPageWithAuthorization = authorizePage(
  UserDetailsPage,
  'Permission',
  'Permissions.Users.View',
)

export default UserDetailsPageWithAuthorization
