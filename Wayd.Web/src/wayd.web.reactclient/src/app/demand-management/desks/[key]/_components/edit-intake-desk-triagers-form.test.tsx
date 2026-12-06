import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'
import {
  IntakeDeskRole,
  IntakeDeskVisibility,
} from '@/src/services/api/wayd.schemas'
import EditIntakeDeskTriagersForm from './edit-intake-desk-triagers-form'

const mockError = vi.fn()

const mockHasPermissionClaim = vi.fn(() => true)

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: mockHasPermissionClaim }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useMessage: () => ({ error: mockError, success: vi.fn() }),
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

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const mockUpdate = vi.fn()
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdateIntakeDeskMutation: () => [mockUpdate],
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/demand-management/demand-management-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/demand-management/demand-management-api')
    >),
  }),
)

const desk = (triagers: string[] = ['e-1']) =>
  ({
    id: 'd-1',
    key: 1,
    name: 'IT',
    description: 'Laptops, access and software',
    visibility: IntakeDeskVisibility.Open,
    isOpen: true,
    isRequesterSelectable: true,
    requesterMayAddParticipants: true,
    members: [
      {
        employee: { id: 'e-1', key: 1, name: 'Avery' },
        role: IntakeDeskRole.Admin,
        isTriager: triagers.includes('e-1'),
      },
      {
        employee: { id: 'e-2', key: 2, name: 'Blake' },
        role: IntakeDeskRole.Agent,
        isTriager: triagers.includes('e-2'),
      },
    ],
    canManage: true,
    canAdminister: false,
    canDelete: false,
    revision: 4,
  }) as any

const renderForm = async (d = desk()) => {
  let container: HTMLElement = document.body
  await act(async () => {
    container = render(
      <EditIntakeDeskTriagersForm
        desk={d}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    ).baseElement
  })
  return container
}

const moveButtons = (container: HTMLElement) =>
  Array.from(
    container.querySelectorAll<HTMLButtonElement>(
      '.ant-transfer-actions button',
    ),
  )

describe('EditIntakeDeskTriagersForm', () => {
  beforeEach(() => {
    mockUpdate.mockReset()
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve() })
  })

  it('saves an agent moved into triage beside the triagers the desk had', async () => {
    // Arrange
    const container = await renderForm()
    await userEvent.click(screen.getByText('Blake'))
    await userEvent.click(moveButtons(container)[0])

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({
        expectedRevision: 4,
        triagerIds: expect.arrayContaining(['e-1', 'e-2']),
      }),
    )
  })

  it('saves nobody when every triager is moved out', async () => {
    // Arrange
    const container = await renderForm()
    await userEvent.click(screen.getByText('Avery'))
    await userEvent.click(moveButtons(container)[1])

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({ triagerIds: [] }),
    )
  })

  it('does not warn while someone triages', async () => {
    // Arrange / Act
    await renderForm(desk(['e-1']))

    // Assert
    expect(
      screen.queryByText(
        'Nobody is told about new requests; they are triaged from the board.',
      ),
    ).toBeNull()
  })

  it('warns when the desk has nobody triaging', async () => {
    // Arrange / Act
    await renderForm(desk([]))

    // Assert
    expect(
      screen.getByText(
        'Nobody is told about new requests; they are triaged from the board.',
      ),
    ).toBeInTheDocument()
  })

  it.each(failedSubmits('Failed to update the triagers.'))(
    'stays open when the save fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockError.mockClear()
      mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await renderForm()

      // Act
      await userEvent.click(screen.getByRole('button', { name: 'Save' }))

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )
})
