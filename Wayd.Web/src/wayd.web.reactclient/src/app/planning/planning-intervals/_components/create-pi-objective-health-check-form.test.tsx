import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { startClockAt } from '@/src/hooks/use-today-test-utils'
import CreateHealthCheckForm from './create-pi-objective-health-check-form'

vi.mock(
  import('@/src/components/contexts/messaging'),
  () =>
    ({
      useMessage: () => ({ success: vi.fn(), error: vi.fn() }),
    }) as unknown as typeof import('@/src/components/contexts/messaging'),
)

vi.mock(
  import('@/src/components/contexts/auth'),
  () =>
    ({
      default: () => ({ hasPermissionClaim: () => true }),
    }) as unknown as typeof import('@/src/components/contexts/auth'),
)

vi.mock(
  import('@/src/components/common/markdown'),
  () =>
    ({
      MarkdownEditor: () => null,
    }) as unknown as typeof import('@/src/components/common/markdown'),
)

vi.mock(
  import('@/src/store/features/common/health-checks-api'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      useGetHealthStatusesQuery: () => ({ data: [] }),
    }) as unknown as typeof import('@/src/store/features/common/health-checks-api'),
)

vi.mock(
  import('@/src/store/features/planning/pi-objective-health-checks-api'),
  async (importOriginal) =>
    ({
      ...(await importOriginal()),
      useCreateObjectiveHealthCheckMutation: () => [vi.fn()],
    }) as unknown as typeof import('@/src/store/features/planning/pi-objective-health-checks-api'),
)

describe('CreateHealthCheckForm', () => {
  it('counts a preset from the day it is picked, not the day the page loaded', async () => {
    // Arrange
    startClockAt(new Date(2026, 2, 10, 12))
    render(
      <CreateHealthCheckForm
        planningIntervalId="pi-1"
        objectiveId="o-1"
        onFormCreate={vi.fn()}
        onFormCancel={vi.fn()}
      />,
    )

    // Act
    await userEvent.click(screen.getByLabelText('Expiration'))
    await userEvent.click(await screen.findByText('Tomorrow'))

    // Assert
    expect(screen.getByLabelText('Expiration')).toHaveValue('2026-03-11 23:59')
  })
})
