import React from 'react'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import type { FormInstance } from 'antd'
import {
  IntakeRequestDetailsDto,
  IntakeRequestSubstanceDto,
  NeedByBasis,
  NeedByBasisFamily,
} from '@/src/services/api/wayd.schemas'
import EditIntakeRequestForm from './edit-intake-request-form'
import { asCalendarDate } from '@/src/utils/calendar-date'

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

// The markdown renderer and editor have their own suites; plain stand-ins keep this one on the form.
vi.mock(import('@/src/components/common/markdown'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    MarkdownEditor: ({ value }: { value?: string }) => (
      <textarea aria-label="markdown" readOnly value={value ?? ''} />
    ),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/common/markdown'), unknown>
  > as unknown as Partial<typeof import('@/src/components/common/markdown')>),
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

const formHolder: { current?: FormInstance } = {}

// The real hook, valid from the start; the form instance is kept so a test can set a value no control here
// reaches under jsdom.
vi.mock(import('@/src/hooks'), async (importOriginal) => {
  const hooks = await (
    await import('@/src/hooks/use-modal-form-test-utils')
  ).alwaysValidModalForm(importOriginal)
  return {
    ...hooks,
    useModalForm: ((options) => {
      const result = hooks.useModalForm(options)
      formHolder.current = result.form as FormInstance
      return result
    }) as typeof hooks.useModalForm,
  }
})

const mockUpdate = vi.fn()
// What the request's desk offers, undefined while it loads; the request's own channel is looked up among every channel.
let mockDeskChannels:
  | {
      id: string
      name: string
      order: number
      isActive: boolean
    }[]
  | undefined = [{ id: 'c-1', name: 'Security', order: 1, isActive: true }]
// Every channel, archived ones included; undefined while it loads.
let mockAllChannels:
  { id: string; name: string; order: number; isActive: boolean }[] | undefined
vi.mock(
  import('@/src/store/features/demand-management/demand-management-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useUpdateIntakeRequestMutation: () => [mockUpdate],
      useGetNeedByBasesQuery: () => ({
        data: [
          {
            id: 4,
            code: 'Commitment',
            name: 'Commitment',
            description: 'A commitment someone here made.',
            order: 4,
            family: 'ChosenByUs',
            recordsCommitment: true,
          },
        ],
      }),
      useGetNeedByBasisFamiliesQuery: () => ({
        data: [{ id: 2, code: 'ChosenByUs', name: 'We chose it', order: 2 }],
      }),
      // Active employees only; the committer below has left.
      useGetIntakeEmployeeOptionsQuery: () => ({
        data: [{ id: 'e-1', key: 1, name: 'Avery Example' }],
      }),
      useGetIntakeChannelsQuery: (args?: { deskId?: string }) => ({
        data: args?.deskId ? mockDeskChannels : mockAllChannels,
      }),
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

const request = {
  summary: {
    id: 'r-42',
    key: 42,
    title: 'Rotate the VPN certificates',
    desk: { id: 'd-1', key: 1, name: 'IT' },
    requester: { id: 'e-1', key: 1, name: 'Avery Example' },
    channel: { id: 'c-1', name: 'Security' },
    needBy: {
      date: asCalendarDate('2026-12-31'),
      basis: NeedByBasis.Commitment,
      family: NeedByBasisFamily.ChosenByUs,
      reference: 'Steering committee',
      committedBy: { id: 'e-9', key: 9, name: 'Morgan Former' },
      committedOn: asCalendarDate('2026-09-03'),
    },
  },
  substance: null,
  canEdit: true,
  canRemoveParticipants: false,
  canDelete: false,
  canAddParticipants: false,
} as unknown as IntakeRequestDetailsDto

const substance = {
  description: 'The certificates expire in March.',
  submittedBy: { id: 'e-1', key: 1, name: 'Avery Example' },
  participants: [],
} as unknown as IntakeRequestSubstanceDto

const renderForm = async (r: IntakeRequestDetailsDto = request) =>
  await act(async () =>
    render(
      <EditIntakeRequestForm
        request={r}
        substance={substance}
        onFormComplete={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    ),
  )

describe('EditIntakeRequestForm', () => {
  beforeEach(() => {
    mockUpdate.mockReset()
    mockError.mockClear()
    mockDeskChannels = [
      { id: 'c-1', name: 'Security', order: 1, isActive: true },
    ]
    mockAllChannels = [
      { id: 'c-1', name: 'Security', order: 1, isActive: true },
      { id: 'c-2', name: 'Support', order: 2, isActive: true },
    ]
  })

  it('opens on a saved commitment with every follow-up shown and filled', async () => {
    // Arrange / Act
    await renderForm()

    // Assert
    expect(
      await screen.findByText('Who did we promise it to?'),
    ).toBeInTheDocument()
    expect(screen.getByDisplayValue('Steering committee')).toBeInTheDocument()
    expect(screen.getByText('Who made the commitment?')).toBeInTheDocument()
  })

  it('names a committer who has since left rather than showing their id', async () => {
    // Arrange / Act
    await renderForm()

    // Assert
    expect(await screen.findAllByText(/Morgan Former/)).toHaveLength(1)
    expect(screen.queryByText('e-9')).not.toBeInTheDocument()
  })

  it('sends no need-by once the date is cleared', async () => {
    // Arrange
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    await renderForm()
    await act(async () =>
      formHolder.current!.setFieldValue(['needBy', 'date'], null),
    )

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({ id: 'r-42', needBy: undefined }),
    )
  })

  it('puts a need-by validation error on its field', async () => {
    // Arrange
    mockUpdate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { 'NeedBy.Reference': ['Reference is too long.'] },
          }),
        ),
    })
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(formHolder.current!.getFieldError(['needBy', 'reference'])).toEqual([
      'Reference is too long.',
    ])
  })

  it('keeps a channel the desk no longer offers', async () => {
    // Arrange — the request moved to a desk that offers only Support
    mockDeskChannels = [
      { id: 'c-2', name: 'Support', order: 2, isActive: true },
    ]
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({ channelId: 'c-1' }),
    )
  })

  it('asks nothing about the channel on a desk offering none, for a request with none', async () => {
    // Arrange
    mockDeskChannels = []
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    await renderForm({
      ...request,
      summary: { ...request.summary, channel: undefined },
    } as unknown as IntakeRequestDetailsDto)

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(
      screen.queryByText('Where did this come from?'),
    ).not.toBeInTheDocument()
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({ channelId: undefined }),
    )
  })

  it("names the request's channel while the desk's channels load", async () => {
    // Arrange
    mockDeskChannels = undefined
    mockAllChannels = undefined

    // Act
    await renderForm()

    // Assert
    expect(screen.getByTitle('Security')).toBeInTheDocument()
    expect(screen.queryByText('c-1')).toBeNull()
  })

  it('keeps the channel on a desk offering none while the full list has not loaded', async () => {
    // Arrange — without the request's own channel in the options, the field would hide and saving would clear it
    mockDeskChannels = []
    mockAllChannels = undefined
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(screen.getByText('Where did this come from?')).toBeInTheDocument()
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({ channelId: 'c-1' }),
    )
  })

  it('lets a channel be cleared on a desk offering none', async () => {
    // Arrange
    mockDeskChannels = []
    mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve(null) })
    await renderForm()

    // Act
    await act(async () =>
      formHolder.current!.setFieldValue('channelId', undefined),
    )
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))

    // Assert
    expect(mockUpdate).toHaveBeenCalledWith(
      expect.objectContaining({ channelId: undefined }),
    )
  })

  it('requires a channel on a desk offering some', async () => {
    // Arrange
    await renderForm()

    await act(async () =>
      formHolder.current!.setFieldValue('channelId', undefined),
    )

    // Act
    const validation = act(() => formHolder.current!.validateFields())

    // Assert
    await expect(validation).rejects.toMatchObject({
      errorFields: [{ name: ['channelId'], errors: ['Choose a channel.'] }],
    })
  })

  it.each(failedSubmits('Failed to update the request.'))(
    'stays open when the save fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await renderForm()

      // Act
      await act(async () => {
        await userEvent.click(screen.getByRole('button', { name: 'Save' }))
      })

      // Assert
      await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
      expect(mockError).toHaveBeenCalledTimes(1)
    },
  )
})
