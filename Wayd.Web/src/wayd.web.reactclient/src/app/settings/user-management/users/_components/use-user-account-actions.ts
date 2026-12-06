'use client'

import { useState } from 'react'
import type { ItemType } from 'antd/es/menu/interface'
import useAuth from '@/src/components/contexts/auth'
import type { UserAccountAction } from './user-account-action-form'

interface UserAccountInfo {
  id: string
  userName: string
  firstName: string
  lastName: string
  isActive: boolean
  isLockedOut: boolean
}

/** An account action the user chose from a menu, awaiting confirmation. */
export interface PendingAccountAction {
  action: UserAccountAction
  userId: string
  userName: string
}

/**
 * The unlock, activate and deactivate menu items for a user, and the action
 * chosen from them. The page renders a `UserAccountActionForm` for
 * `pendingAction` and calls `closeAccountAction` when it closes.
 */
export default function useUserAccountActions() {
  const { user: authUser } = useAuth()
  const [pendingAction, setPendingAction] =
    useState<PendingAccountAction | null>(null)

  const getAccountActionMenuItems = (user: UserAccountInfo): ItemType[] => {
    const items: ItemType[] = []
    const choose = (action: UserAccountAction) => () =>
      setPendingAction({
        action,
        userId: user.id,
        userName: `${user.firstName} ${user.lastName}`,
      })
    const isCurrentUser = !!authUser && user.userName === authUser.username

    if (user.isLockedOut) {
      items.push({
        key: 'unlock',
        label: 'Unlock Account',
        onClick: choose('unlock'),
      })
    }

    if (user.isActive) {
      items.push({
        key: 'deactivate',
        label: 'Deactivate Account',
        disabled: isCurrentUser,
        title: isCurrentUser
          ? 'You cannot deactivate your own account'
          : undefined,
        onClick: choose('deactivate'),
      })
    } else {
      items.push({
        key: 'activate',
        label: 'Activate Account',
        onClick: choose('activate'),
      })
    }

    return items
  }

  return {
    getAccountActionMenuItems,
    pendingAction,
    chooseAccountAction: setPendingAction,
    closeAccountAction: () => setPendingAction(null),
  }
}
