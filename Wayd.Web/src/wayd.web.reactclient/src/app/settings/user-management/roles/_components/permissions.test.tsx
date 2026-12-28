import { render, screen, fireEvent } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import type { MockInstance } from 'vitest'
import { RoleDto } from '@/src/services/api/wayd.schemas'
import Permissions from './permissions'

const mockHasPermissionClaim = vi.fn()
const mockPermissionsQuery = vi.fn()
const mockSuccess = vi.fn()
const mockError = vi.fn()
const mockUpdatePermissions = vi.fn()

// Only the permission check the panel makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// Only the toasts the panel shows.
vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ success: mockSuccess, error: mockError }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/components/contexts/messaging'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/components/contexts/messaging')
    >),
  }),
)

// The permission catalogue.
vi.mock(
  import('@/src/store/features/user-management/permissions-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetPermissionsQuery: () => mockPermissionsQuery(),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/permissions-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/permissions-api')
    >),
  }),
)

// The save the panel makes.
vi.mock(
  import('@/src/store/features/user-management/roles-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdatePermissionsMutation: () => [mockUpdatePermissions],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/user-management/roles-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/user-management/roles-api')
    >),
  }),
)

const role = { id: 'r1', name: 'Delivery Lead' } as RoleDto

const PERMISSIONS = [
  {
    name: 'Permissions.Projects.View',
    description: 'View projects',
    category: 'PPM',
    resource: 'Projects',
  },
  {
    name: 'Permissions.Projects.Update',
    description: 'Update projects',
    category: 'PPM',
    resource: 'Projects',
  },
]

/** Stands in for the record section rail, which is what the guard must catch. */
const Rail = () => (
  <div role="tablist">
    <div role="tab" aria-selected="true">
      Permissions
    </div>
    <div role="tab" aria-selected="false">
      Users
    </div>
  </div>
)

const renderWithRail = () =>
  render(
    <>
      <Rail />
      <Permissions role={role} permissions={[]} isSystemRole={false} />
    </>,
  )

/**
 * Puts the editor into a dirty state.
 *
 * The switches live inside collapse panels, so this uses Select All instead —
 * it sets every permission in one go, which is a change against the role's
 * empty starting set.
 */
const makeDirty = () => {
  fireEvent.click(screen.getByRole('button', { name: 'Manage Permissions' }))
  fireEvent.click(screen.getByText('Select All'))
}

describe('Permissions', () => {
  let confirmSpy: MockInstance<typeof window.confirm>

  beforeEach(() => {
    mockHasPermissionClaim.mockReturnValue(true)
    mockPermissionsQuery.mockReturnValue({
      data: PERMISSIONS,
      isLoading: false,
    })
    mockSuccess.mockClear()
    mockError.mockClear()
    mockUpdatePermissions.mockReset()
    mockUpdatePermissions.mockReturnValue({
      unwrap: () => Promise.resolve(null),
    })
    confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(true)
  })

  /** The second permission is one the Admin role goes without. */
  const withholdFromAdmin = () =>
    mockPermissionsQuery.mockReturnValue({
      data: [
        { ...PERMISSIONS[0], isRoot: false },
        { ...PERMISSIONS[1], isRoot: true },
      ],
      isLoading: false,
    })

  it('leaves those permissions out of Select All', async () => {
    // Arrange
    withholdFromAdmin()
    renderWithRail()

    // Act
    makeDirty()
    fireEvent.click(screen.getByRole('button', { name: 'Save Permissions' }))

    // Assert
    await vi.waitFor(() =>
      expect(mockUpdatePermissions).toHaveBeenCalledWith({
        roleId: 'r1',
        permissions: ['Permissions.Projects.View'],
      }),
    )
    expect(await screen.findByText('Manage Permissions')).toBeInTheDocument()
  })

  it('says which permissions the Admin role goes without', async () => {
    // Arrange
    withholdFromAdmin()
    renderWithRail()

    // Act
    fireEvent.click(screen.getByRole('button', { name: 'Manage Permissions' }))
    fireEvent.click(screen.getByText('Expand All'))

    // Assert
    const tag = await screen.findByText('Not in Admin')
    expect(tag.parentElement).toHaveTextContent('Update projects')
  })

  describe('unsaved-changes guard', () => {
    it('does not prompt while nothing has changed', () => {
      // Arrange
      renderWithRail()

      // Act — move to the other section without editing anything
      fireEvent.click(screen.getByText('Users'))

      // Assert
      expect(confirmSpy).not.toHaveBeenCalled()
    })

    it('prompts when a section change would discard edits', () => {
      // Arrange — the rail's entries are role="tab" buttons, not anchors, so
      // the anchor guard alone never saw them.
      renderWithRail()
      makeDirty()

      // Act
      fireEvent.click(screen.getByText('Users'))

      // Assert
      expect(confirmSpy).toHaveBeenCalledWith(
        expect.stringContaining('unsaved permission changes'),
      )
    })

    it('does not prompt when re-selecting the section already open', () => {
      // Arrange — clicking the current section changes nothing, so a prompt
      // would be pure friction.
      renderWithRail()
      makeDirty()

      // Act
      fireEvent.click(screen.getByText('Permissions'))

      // Assert
      expect(confirmSpy).not.toHaveBeenCalled()
    })

    it('prompts on a keyboard section change too', () => {
      // Arrange — the rail handles Enter and Space, which produce no click
      renderWithRail()
      makeDirty()

      // Act
      fireEvent.keyDown(screen.getByText('Users'), { key: 'Enter' })

      // Assert
      expect(confirmSpy).toHaveBeenCalled()
    })

    it('ignores keys that do not activate a rail entry', () => {
      // Arrange
      renderWithRail()
      makeDirty()

      // Act
      fireEvent.keyDown(screen.getByText('Users'), { key: 'ArrowDown' })

      // Assert
      expect(confirmSpy).not.toHaveBeenCalled()
    })
  })

  describe('saving', () => {
    const save = async () => {
      render(<Permissions role={role} permissions={[]} isSystemRole={false} />)
      makeDirty()
      await userEvent.click(
        screen.getByRole('button', { name: 'Save Permissions' }),
      )
    }

    it('saves every permission chosen and leaves edit mode', async () => {
      // Act
      await save()

      // Assert
      expect(mockUpdatePermissions).toHaveBeenCalledWith({
        roleId: 'r1',
        permissions: [
          'Permissions.Projects.View',
          'Permissions.Projects.Update',
        ],
      })
      expect(mockSuccess).toHaveBeenCalledWith('Permissions saved successfully')
      expect(
        screen.queryByRole('button', { name: 'Save Permissions' }),
      ).not.toBeInTheDocument()
    })

    it.each(failedSubmits('Failed to save permissions'))(
      '%s and keeps the edits',
      async (_, error, toast) => {
        // Arrange
        mockUpdatePermissions.mockReturnValue({
          unwrap: () => Promise.reject(error),
        })

        // Act
        await save()

        // Assert
        expect(mockError).toHaveBeenCalledTimes(1)
        expect(mockError).toHaveBeenCalledWith(toast)
        expect(mockSuccess).not.toHaveBeenCalled()
        expect(
          await screen.findByRole('button', { name: 'Save Permissions' }),
        ).toBeInTheDocument()
      },
    )

    it('holds Manage Permissions while the role reloads', () => {
      // Act — a save sends the whole list, so not one started from a copy about to be replaced.
      render(
        <Permissions
          role={role}
          permissions={[]}
          isSystemRole={false}
          isReloading
        />,
      )

      // Assert
      expect(
        screen.getByRole('button', { name: 'Manage Permissions' }),
      ).toBeDisabled()
    })

    it('holds Save Permissions while the role reloads', () => {
      // Arrange
      const { rerender } = render(
        <Permissions role={role} permissions={[]} isSystemRole={false} />,
      )
      makeDirty()

      // Act
      rerender(
        <Permissions
          role={role}
          permissions={[]}
          isSystemRole={false}
          isReloading
        />,
      )

      // Assert
      expect(
        screen.getByRole('button', { name: 'Save Permissions' }),
      ).toBeDisabled()
    })
  })

  describe('the permission catalogue', () => {
    it('offers a retry when it fails to load, rather than show no permissions', async () => {
      // Arrange
      const refetch = vi.fn()
      mockPermissionsQuery.mockReturnValue({
        data: undefined,
        isLoading: false,
        isFetching: false,
        error: refused({ status: 500 }),
        refetch,
      })
      render(<Permissions role={role} permissions={[]} isSystemRole={false} />)

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

      // Assert
      expect(
        screen.getByText('Failed to load the permissions.'),
      ).toBeInTheDocument()
      expect(refetch).toHaveBeenCalledTimes(1)
    })
  })
})
