import { configureStore } from '@reduxjs/toolkit'
import { apiSlice } from '../apiSlice'
import { rolesApi } from './roles-api'
import { usersApi } from './users-api'
import { refused } from '@/src/services/api-response-error-test-utils'

const getRole = vi.fn()
const upsertRole = vi.fn()
const updatePermissions = vi.fn()
const deleteRole = vi.fn()
const getUser = vi.fn()
const getUserRoles = vi.fn()
const getRoleUsers = vi.fn()

// The generated role client, so each endpoint's calls can be counted.
vi.mock(import('@/src/services/api/roles'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    rolesGetByIdWithPermissions: (...args: unknown[]) => getRole(...args),
    rolesCreateOrUpdate: (...args: unknown[]) => upsertRole(...args),
    rolesUpdatePermissions: (...args: unknown[]) => updatePermissions(...args),
    rolesDelete: (...args: unknown[]) => deleteRole(...args),
    rolesGetUsers: (...args: unknown[]) => getRoleUsers(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/roles'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/roles')>),
}))

// The user endpoints a role change invalidates, so their refetches can be counted.
vi.mock(import('@/src/services/api/users'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    usersGetUser: (...args: unknown[]) => getUser(...args),
    usersGetRoles: (...args: unknown[]) => getUserRoles(...args),
  } satisfies Partial<
    Record<keyof typeof import('@/src/services/api/users'), unknown>
  > as unknown as Partial<typeof import('@/src/services/api/users')>),
}))

const createStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })

/** Lets an invalidation's refetch start before the test counts calls. */
const flush = () => new Promise((resolve) => setTimeout(resolve, 0))

describe('rolesApi', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  describe('upsertRole', () => {
    it.each([
      ['refetches after a rename', null, 1],
      ['refetches nothing after a 422', refused({ status: 422 }), 0],
      ['refetches after a 409', refused({ status: 409 }), 1],
    ])('%s', async (_, failure, refetches) => {
      // Arrange — a user's record and assignable roles both name the role.
      getUser.mockResolvedValue({ id: 'u-1', roles: [] })
      getUserRoles.mockResolvedValue([])
      if (failure) upsertRole.mockRejectedValue(failure)
      else upsertRole.mockResolvedValue('r-3')
      const store = createStore()
      const userRecord = store.dispatch(
        usersApi.endpoints.getUser.initiate('u-1'),
      )
      const userRoles = store.dispatch(
        usersApi.endpoints.getUserRoles.initiate({
          id: 'u-1',
          includeUnassigned: true,
        }),
      )
      await Promise.all([userRecord, userRoles])
      getUser.mockClear()
      getUserRoles.mockClear()

      // Act
      await store.dispatch(
        rolesApi.endpoints.upsertRole.initiate({ id: 'r-3', name: 'Readers' }),
      )
      await flush()

      // Assert
      expect(upsertRole).toHaveBeenCalledTimes(1)
      expect(getUser).toHaveBeenCalledTimes(refetches)
      expect(getUserRoles).toHaveBeenCalledTimes(refetches)
      userRecord.unsubscribe()
      userRoles.unsubscribe()
    })

    it("refetches every members grid, which lists each member's roles", async () => {
      // Arrange
      getRoleUsers.mockResolvedValue([])
      upsertRole.mockResolvedValue('r-3')
      const store = createStore()
      const otherRole = store.dispatch(
        rolesApi.endpoints.getRoleUsers.initiate('r-5'),
      )
      await otherRole
      getRoleUsers.mockClear()

      // Act
      await store.dispatch(
        rolesApi.endpoints.upsertRole.initiate({ id: 'r-3', name: 'Viewers' }),
      )
      await flush()

      // Assert
      expect(getRoleUsers).toHaveBeenCalledWith('r-5')
      otherRole.unsubscribe()
    })
  })

  describe('updatePermissions', () => {
    it('refetches the role changed and no other', async () => {
      // Arrange
      getRole.mockImplementation(async (id: string) => ({
        id,
        name: id,
        permissions: [],
      }))
      updatePermissions.mockResolvedValue(null)
      const store = createStore()
      const changed = store.dispatch(rolesApi.endpoints.getRole.initiate('r-3'))
      const other = store.dispatch(rolesApi.endpoints.getRole.initiate('r-8'))
      await Promise.all([changed, other])
      getRole.mockClear()

      // Act
      await store.dispatch(
        rolesApi.endpoints.updatePermissions.initiate({
          roleId: 'r-3',
          permissions: ['Permissions.Users.View'],
        }),
      )
      await flush()

      // Assert
      expect(getRole).toHaveBeenCalledTimes(1)
      expect(getRole).toHaveBeenCalledWith('r-3')
      changed.unsubscribe()
      other.unsubscribe()
    })

    it('refetches nothing when the change is refused', async () => {
      // Arrange
      getRole.mockResolvedValue({ id: 'r-3', name: 'Readers' })
      updatePermissions.mockRejectedValue(refused({ status: 400 }))
      const store = createStore()
      const subscription = store.dispatch(
        rolesApi.endpoints.getRole.initiate('r-3'),
      )
      await subscription
      getRole.mockClear()

      // Act
      await store.dispatch(
        rolesApi.endpoints.updatePermissions.initiate({
          roleId: 'r-3',
          permissions: [],
        }),
      )
      await flush()

      // Assert
      expect(updatePermissions).toHaveBeenCalledTimes(1)
      expect(getRole).not.toHaveBeenCalled()
      subscription.unsubscribe()
    })
  })

  describe('deleteRole', () => {
    it("refetches each user's assignable roles", async () => {
      // Arrange
      getUserRoles.mockResolvedValue([])
      deleteRole.mockResolvedValue(null)
      const store = createStore()
      const subscription = store.dispatch(
        usersApi.endpoints.getUserRoles.initiate({
          id: 'u-1',
          includeUnassigned: true,
        }),
      )
      await subscription
      getUserRoles.mockClear()

      // Act
      await store.dispatch(rolesApi.endpoints.deleteRole.initiate('r-3'))
      await flush()

      // Assert
      expect(getUserRoles).toHaveBeenCalledTimes(1)
      subscription.unsubscribe()
    })

    it("leaves the deleted role's own page alone", async () => {
      // Arrange — the roles list refetching proves the delete invalidated.
      getRole.mockResolvedValue({ id: 'r-3', name: 'Viewer' })
      getUserRoles.mockResolvedValue([])
      deleteRole.mockResolvedValue(null)
      const store = createStore()
      const rolePage = store.dispatch(
        rolesApi.endpoints.getRole.initiate('r-3'),
      )
      const userRoles = store.dispatch(
        usersApi.endpoints.getUserRoles.initiate({
          id: 'u-1',
          includeUnassigned: true,
        }),
      )
      await Promise.all([rolePage, userRoles])
      getRole.mockClear()
      getUserRoles.mockClear()

      // Act
      await store.dispatch(rolesApi.endpoints.deleteRole.initiate('r-3'))
      await flush()

      // Assert
      expect(getUserRoles).toHaveBeenCalledTimes(1)
      expect(getRole).not.toHaveBeenCalled()
      rolePage.unsubscribe()
      userRoles.unsubscribe()
    })
  })
})
