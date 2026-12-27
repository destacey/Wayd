import React from 'react'
import { render, screen } from '@testing-library/react'
import MessagingPage from './page'

// No permission held, so the rows carry no actions.
vi.mock(import('@/src/components/contexts/auth'), async (importOriginal) => ({
  ...(await importOriginal()),
  ...({
    default: () => ({ hasPermissionClaim: () => false }),
  } satisfies Partial<
    Record<keyof typeof import('@/src/components/contexts/auth'), unknown>
  > as unknown as Partial<typeof import('@/src/components/contexts/auth')>),
}))

// The page itself, not its permission wrapper.
vi.mock(import('@/src/components/hoc'), async (importOriginal) => ({
  ...(await importOriginal()),
  authorizePage: ((Component: React.ComponentType<any>) =>
    Component) as unknown as typeof import('@/src/components/hoc').authorizePage,
}))

// The document title and load failures are not under test.
vi.mock(import('@/src/hooks'), async (importOriginal) => ({
  ...(await importOriginal()),
  useDocumentTitle: vi.fn(),
  useLoadFailureToast: vi.fn(),
}))

// The replay and discard actions are tested with their hook.
vi.mock(
  import('./_components/use-dead-letter-actions'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    default: () => ({ handleReplay: vi.fn(), handleDiscard: vi.fn() }),
  }),
)

const mockDeadLetters = {
  items: [
    {
      id: 'm-1',
      messageType: 'IntakeRequestCreatedEventV2',
      exceptionMessage: null,
      hiddenArea: 'DemandManagement',
    },
    {
      id: 'm-2',
      messageType: 'PersonSyncedEvent',
      exceptionMessage: 'The host was unreachable',
      hiddenArea: null,
    },
  ],
  totalCount: 2,
  totalPages: 1,
}

// One failed message whose content is hidden, and one whose is not.
vi.mock(
  import('@/src/store/features/admin/messaging-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    ...({
      useGetMessagingCountsQuery: () => ({ refetch: vi.fn() }),
      useGetDeadLettersQuery: () => ({
        data: mockDeadLetters,
        currentData: mockDeadLetters,
        isFetching: false,
        refetch: vi.fn(),
      }),
    } satisfies Partial<
      Record<
        keyof typeof import('@/src/store/features/admin/messaging-api'),
        unknown
      >
    > as unknown as Partial<
      typeof import('@/src/store/features/admin/messaging-api')
    >),
  }),
)

describe('MessagingPage', () => {
  it('says which exception messages need admin access', async () => {
    // Arrange / Act
    render(<MessagingPage />)

    // Assert
    expect(await screen.findByText('Needs admin access')).toBeInTheDocument()
    expect(screen.getByText('The host was unreachable')).toBeInTheDocument()
  })
})
