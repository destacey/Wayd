import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { usersApi } from './users-api'
import { profileApi } from './profile-api'
import { rolesApi } from './roles-api'
import { oidcProvidersApi } from './oidc-providers-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getUsers = vi.fn()
const getUser = vi.fn()
const getRoles = vi.fn()
const updateUser = vi.fn()
const manageRoleUsers = vi.fn()
const manageUserRoles = vi.fn()
const deactivateUser = vi.fn()
const cancelTenantMigration = vi.fn()
const createUser = vi.fn()
const stageSignInTenant = vi.fn()
const getProfile = vi.fn()
const getRoleUsers = vi.fn()
const getPendingMigrations = vi.fn()
const getMigrationCandidates = vi.fn()

// The generated user client, so each endpoint's calls can be counted.
vi.mock(import('@/src/services/api/users'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    usersGetUsers: (...args: unknown[]) => getUsers(...args),
    usersGetUser: (...args: unknown[]) => getUser(...args),
    usersGetRoles: (...args: unknown[]) => getRoles(...args),
    usersUpdateUser: (...args: unknown[]) => updateUser(...args),
    usersManageRoleUsers: (...args: unknown[]) => manageRoleUsers(...args),
    usersManageUserRoles: (...args: unknown[]) => manageUserRoles(...args),
    usersDeactivateUser: (...args: unknown[]) => deactivateUser(...args),
    usersCancelTenantMigration: (...args: unknown[]) =>
      cancelTenantMigration(...args),
    usersCreateUser: (...args: unknown[]) => createUser(...args),
    usersStageSignInTenant: (...args: unknown[]) => stageSignInTenant(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/users'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/users')>),
}))

// The profile endpoint a user change invalidates, so its refetch can be counted.
vi.mock(import('@/src/services/api/profile'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    profileGet: (...args: unknown[]) => getProfile(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/profile'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/profile')>),
}))

// The role members endpoint a user change invalidates, so its refetch can be counted.
vi.mock(import('@/src/services/api/roles'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    rolesGetUsers: (...args: unknown[]) => getRoleUsers(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/roles'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/roles')>),
}))

// The migration endpoints a user change invalidates, so their refetches can be counted.
vi.mock(
  import('@/src/services/api/oidc-providers'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      oidcProvidersGetPendingMigrations: (...args: unknown[]) =>
        getPendingMigrations(...args),
      oidcProvidersGetMigrationCandidates: (...args: unknown[]) =>
        getMigrationCandidates(...args),
    } satisfies Partial<
      Record<keyof typeof import('@/src/services/api/oidc-providers'), unknown>
    > as unknown as Partial<
      typeof import('@/src/services/api/oidc-providers')
    >),
  }),
)

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

const user = (id: string, userName: string) => ({
  id,
  userName,
  firstName: 'Ada',
  lastName: 'Lovelace',
  isActive: true,
  loginProvider: 'Wayd',
  hasActiveIdentity: true,
  roles: [],
})

describe('usersApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  describe('getUsers', () => {
    it('sorts users by user name', async () => {
      // Arrange
      getUsers.mockResolvedValue([user('u-2', 'zed'), user('u-1', 'amy')])
      const store = createStore()

      // Act
      const result = await store.dispatch(
        usersApi.endpoints.getUsers.initiate(),
      )

      // Assert
      expect(result.data?.map((u) => u.id)).toEqual(['u-1', 'u-2'])
    })

    it('returns a failure as the client threw it', async () => {
      // Arrange
      const failure = refused({ status: 500 })
      getUsers.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        usersApi.endpoints.getUsers.initiate(),
      )

      // Assert
      expect(result.data).toBeUndefined()
      expect(result.error).toBe(failure)
    })
  })

  describe('updateUser', () => {
    it('returns a validation failure as the client threw it, for the form to mark its fields', async () => {
      // Arrange
      const failure = refused({
        status: 422,
        errors: { Email: ['Email is invalid.'] },
      })
      updateUser.mockRejectedValue(failure)
      const store = createStore()

      // Act
      const result = await store.dispatch(
        usersApi.endpoints.updateUser.initiate({
          id: 'u-1',
          firstName: 'Ada',
          lastName: 'Lovelace',
          email: 'nope',
        }),
      )

      // Assert
      expect(result.error).toBe(failure)
    })

    it.each([
      ['refetches nothing after a 400', refused({ status: 400 }), 0],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches after a server failure', refused({ status: 500 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange
      getUser.mockResolvedValue(user('u-7', 'ada'))
      updateUser.mockRejectedValue(failure)
      const store = createStore()
      const subscription = store.dispatch(
        usersApi.endpoints.getUser.initiate('u-7'),
      )
      await subscription
      getUser.mockClear()

      // Act
      await store.dispatch(
        usersApi.endpoints.updateUser.initiate({
          id: 'u-7',
          firstName: 'Ada',
          lastName: 'Lovelace',
          email: 'ada@example.com',
        }),
      )
      await flush()

      // Assert
      expect(updateUser).toHaveBeenCalledTimes(1)
      expect(getUser).toHaveBeenCalledTimes(refetches)
      subscription.unsubscribe()
    })

    it("refetches the caller's profile and the role members grids", async () => {
      // Arrange — an admin editing their own account sees it on their profile.
      getProfile.mockResolvedValue(user('u-7', 'ada'))
      getRoleUsers.mockResolvedValue([user('u-7', 'ada')])
      updateUser.mockResolvedValue(null)
      const store = createStore()
      const profile = store.dispatch(profileApi.endpoints.getProfile.initiate())
      const members = store.dispatch(
        rolesApi.endpoints.getRoleUsers.initiate('r-3'),
      )
      await Promise.all([profile, members])
      getProfile.mockClear()
      getRoleUsers.mockClear()

      // Act
      await store.dispatch(
        usersApi.endpoints.updateUser.initiate({
          id: 'u-7',
          firstName: 'Ada',
          lastName: 'King',
          email: 'ada@example.com',
        }),
      )
      await flush()

      // Assert
      expect(getProfile).toHaveBeenCalledTimes(1)
      expect(getRoleUsers).toHaveBeenCalledTimes(1)
      profile.unsubscribe()
      members.unsubscribe()
    })
  })

  describe('getUser', () => {
    it('refetches a user whose load failed when they are changed', async () => {
      // Arrange — the failed load has no result to name its id.
      getUser.mockRejectedValueOnce(refused({ status: 500 }))
      updateUser.mockResolvedValue(null)
      const store = createStore()
      const subscription = store.dispatch(
        usersApi.endpoints.getUser.initiate('u-7'),
      )
      await subscription
      getUser.mockClear()
      getUser.mockResolvedValue(user('u-7', 'ada'))

      // Act
      await store.dispatch(
        usersApi.endpoints.updateUser.initiate({
          id: 'u-7',
          firstName: 'Ada',
          lastName: 'Lovelace',
          email: 'ada@example.com',
        }),
      )
      await flush()

      // Assert
      expect(getUser).toHaveBeenCalledTimes(1)
      subscription.unsubscribe()
    })
  })

  describe('manageRoleUsers', () => {
    it("refetches the roles and record of each user added or removed, and no one else's", async () => {
      // Arrange
      getRoles.mockResolvedValue([])
      getUser.mockResolvedValue(user('u-1', 'amy'))
      manageRoleUsers.mockResolvedValue(null)
      const store = createStore()
      const subscriptions = [
        store.dispatch(usersApi.endpoints.getUserRoles.initiate({ id: 'u-1' })),
        store.dispatch(usersApi.endpoints.getUserRoles.initiate({ id: 'u-2' })),
        store.dispatch(usersApi.endpoints.getUserRoles.initiate({ id: 'u-9' })),
        store.dispatch(usersApi.endpoints.getUser.initiate('u-2')),
      ]
      await Promise.all(subscriptions)
      getRoles.mockClear()
      getUser.mockClear()

      // Act
      await store.dispatch(
        usersApi.endpoints.manageRoleUsers.initiate({
          roleId: 'r-3',
          userIdsToAdd: ['u-1'],
          userIdsToRemove: ['u-2'],
        }),
      )
      await flush()

      // Assert
      expect(getRoles.mock.calls.map(([id]) => id).sort()).toEqual([
        'u-1',
        'u-2',
      ])
      expect(getUser).toHaveBeenCalledWith('u-2')
      subscriptions.forEach((s) => s.unsubscribe())
    })

    it('refetches even when refused, since users before the failure were saved', async () => {
      // Arrange
      getRoles.mockResolvedValue([])
      manageRoleUsers.mockRejectedValue(
        refused({ status: 400, detail: 'Failed to add user u-2 to role.' }),
      )
      const store = createStore()
      const subscription = store.dispatch(
        usersApi.endpoints.getUserRoles.initiate({ id: 'u-1' }),
      )
      await subscription
      getRoles.mockClear()

      // Act
      await store.dispatch(
        usersApi.endpoints.manageRoleUsers.initiate({
          roleId: 'r-3',
          userIdsToAdd: ['u-1', 'u-2'],
          userIdsToRemove: [],
        }),
      )
      await flush()

      // Assert
      expect(manageRoleUsers).toHaveBeenCalledTimes(1)
      expect(getRoles).toHaveBeenCalledTimes(1)
      subscription.unsubscribe()
    })

    it("refetches other roles' members grids, which list each member's roles", async () => {
      // Arrange
      getRoleUsers.mockResolvedValue([])
      manageRoleUsers.mockResolvedValue(null)
      const store = createStore()
      const otherRole = store.dispatch(
        rolesApi.endpoints.getRoleUsers.initiate('r-5'),
      )
      await otherRole
      getRoleUsers.mockClear()

      // Act
      await store.dispatch(
        usersApi.endpoints.manageRoleUsers.initiate({
          roleId: 'r-3',
          userIdsToAdd: ['u-1'],
          userIdsToRemove: [],
        }),
      )
      await flush()

      // Assert
      expect(getRoleUsers).toHaveBeenCalledWith('r-5')
      otherRole.unsubscribe()
    })
  })

  describe('manageUserRoles', () => {
    it("refetches the user's record but not the caller's profile", async () => {
      // Arrange — nobody may change their own roles, so the caller's profile
      // cannot be the user changed.
      getProfile.mockResolvedValue(user('u-1', 'me'))
      getUser.mockResolvedValue(user('u-7', 'ada'))
      manageUserRoles.mockResolvedValue(null)
      const store = createStore()
      const profile = store.dispatch(profileApi.endpoints.getProfile.initiate())
      const record = store.dispatch(usersApi.endpoints.getUser.initiate('u-7'))
      await Promise.all([profile, record])
      getProfile.mockClear()
      getUser.mockClear()

      // Act
      await store.dispatch(
        usersApi.endpoints.manageUserRoles.initiate({
          userId: 'u-7',
          roleNames: ['Admin'],
        }),
      )
      await flush()

      // Assert
      expect(getUser).toHaveBeenCalledWith('u-7')
      expect(getProfile).not.toHaveBeenCalled()
      profile.unsubscribe()
      record.unsubscribe()
    })
  })

  describe("a provider's active migrations after a user is staged", () => {
    const change = {
      'staging their sign-in tenant': (
        store: ReturnType<typeof createStore>,
      ) => {
        stageSignInTenant.mockResolvedValue(null)
        return store.dispatch(
          usersApi.endpoints.stageSignInTenant.initiate({
            userId: 'u-1',
            tenantId: 't-new',
          }),
        )
      },
      'creating an Entra user': (store: ReturnType<typeof createStore>) => {
        createUser.mockResolvedValue('u-8')
        return store.dispatch(
          usersApi.endpoints.createUser.initiate({
            firstName: 'Ada',
            lastName: 'Lovelace',
            email: 'ada@example.com',
            loginProvider: 'MicrosoftEntraId',
            roles: ['Basic'],
          } as unknown as Parameters<
            typeof usersApi.endpoints.createUser.initiate
          >[0]),
        )
      },
    }

    it.each(Object.keys(change) as (keyof typeof change)[])(
      'refetches after %s',
      async (name) => {
        // Arrange — the list is keyed by provider, which the change does not name.
        getPendingMigrations.mockResolvedValue([])
        const store = createStore()
        const pending = store.dispatch(
          oidcProvidersApi.endpoints.getPendingTenantMigrations.initiate('p-4'),
        )
        await pending
        getPendingMigrations.mockClear()

        // Act
        await change[name](store)
        await flush()

        // Assert
        expect(getPendingMigrations).toHaveBeenCalledTimes(1)
        pending.unsubscribe()
      },
    )
  })

  describe("a provider's tenant migration lists after a change to a user", () => {
    const change = {
      'cancelling their tenant migration': (
        store: ReturnType<typeof createStore>,
      ) => {
        cancelTenantMigration.mockResolvedValue(null)
        return store.dispatch(
          usersApi.endpoints.cancelTenantMigration.initiate('u-1'),
        )
      },
      'deactivating them': (store: ReturnType<typeof createStore>) => {
        deactivateUser.mockResolvedValue(null)
        return store.dispatch(usersApi.endpoints.deactivateUser.initiate('u-1'))
      },
    }

    it.each(Object.keys(change) as (keyof typeof change)[])(
      'refetches after %s',
      async (name) => {
        // Arrange — both lists are keyed by provider, which the change does not name.
        getPendingMigrations.mockResolvedValue([])
        getMigrationCandidates.mockResolvedValue([])
        const store = createStore()
        const pending = store.dispatch(
          oidcProvidersApi.endpoints.getPendingTenantMigrations.initiate('p-4'),
        )
        const candidates = store.dispatch(
          oidcProvidersApi.endpoints.getTenantMigrationCandidates.initiate({
            providerId: 'p-4',
            sourceTenantId: 't-old',
          }),
        )
        await Promise.all([pending, candidates])
        getPendingMigrations.mockClear()
        getMigrationCandidates.mockClear()

        // Act
        await change[name](store)
        await flush()

        // Assert
        expect(getPendingMigrations).toHaveBeenCalledTimes(1)
        expect(getMigrationCandidates).toHaveBeenCalledTimes(1)
        pending.unsubscribe()
        candidates.unsubscribe()
      },
    )
  })
})
