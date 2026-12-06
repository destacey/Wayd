import React from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import {
  failedSubmits,
  refused,
} from '@/src/services/api-response-error-test-utils'
import SubmitIntakeRequestPage from './page'

const mockPush = vi.fn()
vi.mock('next/navigation', () => ({
  useRouter: () => ({ push: mockPush, back: vi.fn() }),
}))

// The markdown renderer and editor have their own suites; plain stand-ins keep this one on the form.
vi.mock('@/src/components/common/markdown', () => ({
  MarkdownRenderer: ({ markdown }: { markdown: string }) => (
    <div>{markdown}</div>
  ),
  MarkdownEditor: ({
    value,
    onChange,
  }: {
    value?: string
    onChange?: (v: string) => void
  }) => (
    <textarea
      aria-label="markdown"
      value={value ?? ''}
      onChange={(e) => onChange?.(e.target.value)}
    />
  ),
}))

vi.mock('@/src/components/common', () => ({
  PageTitle: ({ title }: { title: string }) => <h1>{title}</h1>,
}))

const mockError = vi.fn()

vi.mock(
  import('@/src/components/contexts/messaging'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useMessage: (() => ({
      error: mockError,
      success: vi.fn(),
    })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
  }),
)

let mockEmployeeId: string | null = 'e-1'
vi.mock('@/src/hooks', () => ({
  useDocumentTitle: vi.fn(),
  useLinkedEmployee: () => ({
    employeeId: mockEmployeeId,
    hasLinkedEmployee: mockEmployeeId !== null,
  }),
}))

vi.mock('@/src/components/hoc', () => ({
  authorizePage: (Component: React.ComponentType<any>) => Component,
  requireFeatureFlag: (Component: React.ComponentType<any>) => Component,
}))

const desk = (id: string, name: string, description: string) => ({
  id,
  key: 1,
  name,
  description,
  visibility: 'Open',
  isRequesterSelectable: true,
  isOpen: true,
  requesterMayAddParticipants: true,
  members: [
    { employee: { id: 'e-9', key: 9, name: 'Riley Reviewer' }, role: 'Agent' },
  ],
})

let mockDesks: any[] | undefined = []
let mockDesksQuery: { error?: unknown; isFetching?: boolean } = {}
const mockRefetchDesks = vi.fn()
// The channels the chosen desk offers.
let mockChannels: any[] = []
const mockCreate = vi.fn()

vi.mock('@/src/store/features/demand-management/demand-management-api', () => ({
  useGetIntakeDesksQuery: () => ({
    data: mockDesks,
    isLoading: false,
    isFetching: false,
    ...mockDesksQuery,
    refetch: mockRefetchDesks,
  }),
  useGetIntakeChannelsQuery: () => ({ data: mockChannels }),
  useGetIntakeEmployeeOptionsQuery: () => ({
    data: [
      { id: 'e-1', key: 1, name: 'Avery Example' },
      { id: 'e-2', key: 2, name: 'Blake Sample' },
    ],
  }),
  useGetNeedByBasesQuery: () => ({ data: [] }),
  useGetNeedByBasisFamiliesQuery: () => ({ data: [] }),
  useCreateIntakeRequestMutation: () => [mockCreate],
  useGetIntakeDeskWorkflowQuery: () => ({
    data: undefined,
    isLoading: false,
  }),
}))

const renderPage = async () =>
  await act(async () => render(<SubmitIntakeRequestPage />))

const clickButton = (name: string) =>
  userEvent.click(screen.getByRole('button', { name }))

/** Continues past the ask and the why-and-when steps, then submits from the check. */
const submitThroughSteps = async () => {
  await clickButton('Continue')
  await clickButton('Continue')
  await clickButton('Submit request')
}

describe('SubmitIntakeRequestPage', () => {
  beforeEach(() => {
    mockEmployeeId = 'e-1'
    mockDesks = []
    mockDesksQuery = {}
    mockRefetchDesks.mockClear()
    mockChannels = [{ id: 'c-1', name: 'Security', order: 1, isActive: true }]
    mockCreate.mockReset()
    mockPush.mockReset()
    mockError.mockClear()
  })

  it('says submitting needs a linked employee when the account has none', async () => {
    // Arrange
    mockEmployeeId = null
    mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]

    // Act
    await renderPage()

    // Assert
    expect(
      screen.getByText(/needs your account linked to an employee record/),
    ).toBeInTheDocument()
    expect(screen.queryByLabelText('Title')).not.toBeInTheDocument()
  })

  it('says no desk is taking requests when none is open', async () => {
    // Arrange / Act
    await renderPage()

    // Assert
    expect(
      screen.getByText('No desk is taking requests right now.'),
    ).toBeInTheDocument()
  })

  it('asks no desk question when one desk is open, and offers no way back to one', async () => {
    // Arrange
    mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]

    // Act
    await renderPage()

    // Assert
    expect(
      screen.getByRole('heading', { name: 'Submit a Request – IT' }),
    ).toBeInTheDocument()
    expect(
      screen.queryByText('What kind of request is this?'),
    ).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: 'Back' }),
    ).not.toBeInTheDocument()
    expect(screen.getByLabelText('Title')).toBeInTheDocument()
  })

  it('asks for the desk first when several are open, in their own words and with their reviewers', async () => {
    // Arrange
    mockDesks = [
      desk('d-1', 'IT', 'Laptops, access and software'),
      desk('d-2', 'Product', 'Changes to what we sell'),
    ]

    // Act
    await renderPage()

    // Assert — the rest of the form waits for the answer
    expect(
      screen.getByText('What kind of request is this?'),
    ).toBeInTheDocument()
    expect(screen.getByText('Changes to what we sell')).toBeInTheDocument()
    expect(
      screen.getByText('Reviewed by the IT desk · Riley Reviewer'),
    ).toBeInTheDocument()
    expect(screen.queryByLabelText('Title')).not.toBeInTheDocument()
    expect(
      screen.getByRole('heading', { name: 'Submit a Request' }),
    ).toBeInTheDocument()

    // Act
    await userEvent.click(screen.getByText('Changes to what we sell'))

    // Assert — the title names the chosen desk for the rest of the form
    expect(await screen.findByLabelText('Title')).toBeInTheDocument()
    expect(
      screen.getByRole('heading', { name: 'Submit a Request – Product' }),
    ).toBeInTheDocument()
  })

  it('goes back to the desk question from the first step', async () => {
    // Arrange
    mockDesks = [
      desk('d-1', 'IT', 'Laptops, access and software'),
      desk('d-2', 'Product', 'Changes to what we sell'),
    ]
    await renderPage()
    await userEvent.click(screen.getByText('Changes to what we sell'))

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Back' }))

    // Assert
    expect(
      screen.getByText('What kind of request is this?'),
    ).toBeInTheDocument()
  })

  it('drops a channel chosen for one desk when the requester goes back for another', async () => {
    // Arrange
    mockDesks = [
      desk('d-1', 'IT', 'Laptops, access and software'),
      desk('d-2', 'Product', 'Changes to what we sell'),
    ]
    mockCreate.mockReturnValue({
      unwrap: () => Promise.resolve({ id: 'r-1', key: 42 }),
    })
    await renderPage()
    await userEvent.click(screen.getByText('Laptops, access and software'))
    await userEvent.click(screen.getByLabelText('Where did this come from?'))
    await userEvent.click(screen.getByTitle('Security'))
    await userEvent.click(screen.getByRole('button', { name: 'Back' }))

    // Act — the other desk offers no channel
    mockChannels = []
    await userEvent.click(screen.getByText('Changes to what we sell'))
    await userEvent.type(screen.getByLabelText('Title'), 'Export invoices')
    await userEvent.type(
      screen.getAllByLabelText('markdown')[0],
      'Finance needs a CSV export',
    )
    await submitThroughSteps()

    // Assert
    expect(mockCreate).toHaveBeenCalledWith(
      expect.objectContaining({ deskId: 'd-2', channelId: undefined }),
    )
  })

  it('tells the requester the title is visible to everyone', async () => {
    // Arrange
    mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]

    // Act
    await renderPage()

    // Assert
    expect(
      screen.getByText(
        /sees the title, even when the detail is kept to the desk/,
      ),
    ).toBeInTheDocument()
  })

  it('submits for the signed-in employee without naming them as requester, then opens the request', async () => {
    // Arrange
    mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]
    mockCreate.mockReturnValue({
      unwrap: () => Promise.resolve({ id: 'r-1', key: 42 }),
    })
    await renderPage()
    await userEvent.type(screen.getByLabelText('Title'), 'New laptop')
    await userEvent.type(
      screen.getAllByLabelText('markdown')[0],
      'Mine is five years old',
    )
    await userEvent.click(screen.getByLabelText('Where did this come from?'))
    await userEvent.click(screen.getByTitle('Security'))

    // Act
    await submitThroughSteps()

    // Assert
    expect(mockCreate).toHaveBeenCalledWith(
      expect.objectContaining({
        deskId: 'd-1',
        requesterId: undefined,
        title: 'New laptop',
        description: 'Mine is five years old',
        channelId: 'c-1',
        needBy: undefined,
      }),
    )
    expect(mockPush).toHaveBeenCalledWith('/demand-management/requests/42')
  })

  it('asks nothing about the channel for a desk offering none, and sends none', async () => {
    // Arrange
    mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]
    mockChannels = []
    mockCreate.mockReturnValue({
      unwrap: () => Promise.resolve({ id: 'r-1', key: 42 }),
    })
    await renderPage()
    await userEvent.type(screen.getByLabelText('Title'), 'New laptop')
    await userEvent.type(
      screen.getAllByLabelText('markdown')[0],
      'Mine is five years old',
    )

    // Act
    await submitThroughSteps()

    // Assert
    expect(
      screen.queryByLabelText('Where did this come from?'),
    ).not.toBeInTheDocument()
    expect(mockCreate).toHaveBeenCalledWith(
      expect.objectContaining({ deskId: 'd-1', channelId: undefined }),
    )
  })

  it('sends the chosen desk and the person it is for when submitting on their behalf', async () => {
    // Arrange
    mockDesks = [
      desk('d-1', 'IT', 'Laptops, access and software'),
      desk('d-2', 'Product', 'Changes to what we sell'),
    ]
    mockCreate.mockReturnValue({
      unwrap: () => Promise.resolve({ id: 'r-2', key: 43 }),
    })
    await renderPage()
    await userEvent.click(screen.getByText('Changes to what we sell'))
    await userEvent.type(await screen.findByLabelText('Title'), 'Bulk export')
    await userEvent.type(screen.getAllByLabelText('markdown')[0], 'For finance')
    await userEvent.click(screen.getByLabelText('Where did this come from?'))
    await userEvent.click(screen.getByTitle('Security'))
    const requester = screen
      .getByText('Requested by')
      .closest('.ant-form-item')!
      .querySelector('.ant-select')!
    await userEvent.click(requester.querySelector('input')!)
    await userEvent.click(screen.getByTitle('Blake Sample'))

    // Act
    await submitThroughSteps()

    // Assert
    expect(mockCreate).toHaveBeenCalledWith(
      expect.objectContaining({ deskId: 'd-2', requesterId: 'e-2' }),
    )
  })

  it('keeps the requester on the ask until it is complete', async () => {
    // Arrange
    mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]
    await renderPage()

    // Act
    await clickButton('Continue')

    // Assert
    expect(screen.getByText('What are you asking for?')).toBeVisible()
    expect(
      screen.getByText('Why does it matter, and by when?'),
    ).not.toBeVisible()
    expect(
      screen.queryByRole('button', { name: 'Submit request' }),
    ).not.toBeInTheDocument()
  })

  it('shows what will be sent before it is submitted', async () => {
    // Arrange
    mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]
    await renderPage()
    await userEvent.type(screen.getByLabelText('Title'), 'New laptop')
    await userEvent.type(screen.getAllByLabelText('markdown')[0], 'Old one')
    await userEvent.click(screen.getByLabelText('Where did this come from?'))
    await userEvent.click(screen.getByTitle('Security'))

    // Act
    await clickButton('Continue')
    await clickButton('Continue')

    // Assert
    expect(
      screen.getByRole('heading', { name: 'Check and submit' }),
    ).toBeInTheDocument()
    expect(screen.getAllByText('New laptop').length).toBeGreaterThan(0)
    expect(screen.getByText('No date given')).toBeInTheDocument()
    expect(mockCreate).not.toHaveBeenCalled()
  })

  it('takes the requester back to the step a rejected field is on', async () => {
    // Arrange
    mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]
    mockCreate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { Title: ['A request with this title is already open.'] },
          }),
        ),
    })
    await renderPage()
    await userEvent.type(screen.getByLabelText('Title'), 'New laptop')
    await userEvent.type(screen.getAllByLabelText('markdown')[0], 'Old one')
    await userEvent.click(screen.getByLabelText('Where did this come from?'))
    await userEvent.click(screen.getByTitle('Security'))

    // Act
    await submitThroughSteps()

    // Assert
    expect(mockCreate).toHaveBeenCalled()
    expect(screen.getByText('What are you asking for?')).toBeVisible()
  })

  it('takes the requester to the need-by a 422 names', async () => {
    // Arrange
    mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]
    mockCreate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { 'NeedBy.Date': ['The need-by date has passed.'] },
          }),
        ),
    })
    await renderPage()
    await userEvent.type(screen.getByLabelText('Title'), 'New laptop')
    await userEvent.type(screen.getAllByLabelText('markdown')[0], 'Old one')
    await userEvent.click(screen.getByLabelText('Where did this come from?'))
    await userEvent.click(screen.getByTitle('Security'))

    // Act
    await submitThroughSteps()

    // Assert
    expect(screen.getByText('Why does it matter, and by when?')).toBeVisible()
    expect(
      await screen.findByText('The need-by date has passed.'),
    ).toBeInTheDocument()
    expect(mockError).toHaveBeenCalledWith(
      'Correct the validation error(s) to continue.',
    )
  })

  it('shows the messages of a 422 naming no field on the form', async () => {
    // Arrange
    mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]
    mockCreate.mockReturnValue({
      unwrap: () =>
        Promise.reject(
          refused({
            status: 422,
            errors: { DeskId: ['That desk has stopped taking requests.'] },
          }),
        ),
    })
    await renderPage()
    await userEvent.type(screen.getByLabelText('Title'), 'New laptop')
    await userEvent.type(screen.getAllByLabelText('markdown')[0], 'Old one')
    await userEvent.click(screen.getByLabelText('Where did this come from?'))
    await userEvent.click(screen.getByTitle('Security'))

    // Act
    await submitThroughSteps()

    // Assert
    expect(mockError).toHaveBeenCalledWith(
      'That desk has stopped taking requests.',
    )
    expect(
      screen.getByRole('heading', { name: 'Check and submit' }),
    ).toBeVisible()
  })

  it.each(failedSubmits('Failed to submit the request.'))(
    'stays on the check when the submit fails: %s',
    async (_, error, shown) => {
      // Arrange
      mockDesks = [desk('d-1', 'IT', 'Laptops, access and software')]
      mockCreate.mockReturnValue({ unwrap: () => Promise.reject(error) })
      await renderPage()
      await userEvent.type(screen.getByLabelText('Title'), 'New laptop')
      await userEvent.type(screen.getAllByLabelText('markdown')[0], 'Old one')
      await userEvent.click(screen.getByLabelText('Where did this come from?'))
      await userEvent.click(screen.getByTitle('Security'))

      // Act
      await submitThroughSteps()

      // Assert
      expect(mockError).toHaveBeenCalledWith(shown)
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockPush).not.toHaveBeenCalled()
    },
  )

  it('offers a retry, rather than saying no desk is open, when the desks fail to load', async () => {
    // Arrange
    mockDesks = undefined
    mockDesksQuery = { error: refused({ status: 500 }) }
    await renderPage()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    // Assert
    expect(screen.getByText('Failed to load the desks')).toBeInTheDocument()
    expect(
      screen.queryByText('No desk is taking requests right now.'),
    ).toBeNull()
    expect(mockRefetchDesks).toHaveBeenCalledTimes(1)
  })

  it('shows the skeleton, not the error, while a retry of the desks runs', async () => {
    // Arrange
    mockDesks = undefined
    mockDesksQuery = { error: refused({ status: 500 }), isFetching: true }

    // Act
    await renderPage()

    // Assert
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
    expect(
      screen.queryByText('No desk is taking requests right now.'),
    ).toBeNull()
  })
})
