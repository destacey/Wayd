import {
  KpiSnapshotFrequency,
  KpiWindowKind,
} from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import KpiBackfillForm, { describeSnapshotRun } from './kpi-backfill-form'
import { failedSubmits } from '@/src/services/api-response-error-test-utils'

const mockSuccess = vi.fn()
const mockError = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: mockError, success: mockSuccess }),
}))

// Only the permission check the hook makes; the rest of the auth context is unused.
vi.mock(import('@/src/components/contexts/auth'), () => ({
  default: (() => ({
    hasPermissionClaim: () => true,
  })) as unknown as typeof import('@/src/components/contexts/auth').default,
}))

vi.mock(import('@/src/hooks'), async (importOriginal) =>
  (await import('@/src/hooks/use-modal-form-test-utils')).alwaysValidModalForm(
    importOriginal,
  ),
)

const mockBackfill = vi.fn()
vi.mock('@/src/store/features/common/kpis-api', () => ({
  useBackfillKpiMutation: () => [mockBackfill],
}))

const target = {
  subjectType: 'organization.team' as const,
  subjectId: 'team-1',
  kpiId: 'kpi-1',
}

describe('describeSnapshotRun', () => {
  it('counts the values computed', () => {
    // Act
    const text = describeSnapshotRun({
      recorded: 12,
      noValue: 0,
      settled: 0,
      removed: 0,
    })

    // Assert
    expect(text).toBe('12 values computed.')
  })

  it('names the days left as gaps', () => {
    // Act
    const text = describeSnapshotRun({
      recorded: 1,
      noValue: 3,
      settled: 0,
      removed: 0,
    })

    // Assert
    expect(text).toBe('1 value computed; 3 days had no value.')
  })
})

const renderForm = async () => {
  const onFormComplete = vi.fn()
  await act(async () => {
    render(
      <KpiBackfillForm
        target={target}
        measurementWindow={{
          kind: KpiWindowKind.Cumulative,
          anchorDate: asCalendarDate('2026-02-16'),
        }}
        metric={{
          metricCode: 'work.team-cycle-time',
          metricName: 'Team cycle time',
          frequency: KpiSnapshotFrequency.Weekly,
        }}
        onFormComplete={onFormComplete}
        onFormCancel={vi.fn()}
      />,
    )
  })
  return { onFormComplete }
}

describe('KpiBackfillForm', () => {
  beforeEach(() => {
    mockError.mockReset()
    mockBackfill.mockReset()
    mockSuccess.mockReset()
  })

  it.each(
    failedSubmits(
      'An error occurred while computing the history. Please try again.',
    ),
  )('stays open when computing fails: %s', async (_, error, shown) => {
    // Arrange
    mockBackfill.mockReturnValue({ unwrap: () => Promise.reject(error) })
    const { onFormComplete } = await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Compute' }))

    // Assert
    await waitFor(() => expect(mockError).toHaveBeenCalledWith(shown))
    expect(mockSuccess).not.toHaveBeenCalled()
    expect(onFormComplete).not.toHaveBeenCalled()
  })

  it('computes the history from the anchor date by default', async () => {
    // Arrange
    mockBackfill.mockReturnValue({
      unwrap: () =>
        Promise.resolve({ recorded: 38, noValue: 2, settled: 0, removed: 0 }),
    })
    const { onFormComplete } = await renderForm()

    // Act
    await userEvent.click(screen.getByRole('button', { name: 'Compute' }))

    // Assert
    expect(mockBackfill).toHaveBeenCalledWith({
      ...target,
      request: { from: '2026-02-16' },
    })
    expect(mockSuccess).toHaveBeenCalledWith(
      '38 values computed; 2 days had no value.',
    )
    expect(onFormComplete).toHaveBeenCalled()
  })
})
