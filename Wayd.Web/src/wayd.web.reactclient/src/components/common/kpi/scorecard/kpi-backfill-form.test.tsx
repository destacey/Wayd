import type { UseModalFormOptions } from '@/src/hooks'
import {
  KpiSnapshotFrequency,
  KpiWindowKind,
} from '@/src/services/api/wayd.schemas'
import { asCalendarDate } from '@/src/utils/calendar-date'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import KpiBackfillForm, { describeSnapshotRun } from './kpi-backfill-form'

const mockSuccess = vi.fn()
vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: vi.fn(), success: mockSuccess }),
}))

// Submit through validateFields, as the real hook does, with a real form instance.
vi.mock(import('@/src/hooks'), async () => {
  const { Form } = await vi.importActual<typeof import('antd')>('antd')
  return {
    useModalForm: <TValues,>({
      onSubmit,
      onComplete,
    }: UseModalFormOptions<TValues>) => {
      const [form] = Form.useForm<TValues>()
      return {
        form,
        isOpen: true,
        isValid: true,
        isSaving: false,
        handleOk: async () => {
          const values = await form.validateFields().catch(() => null)
          if (values && (await onSubmit(values, form))) onComplete()
        },
        handleCancel: vi.fn(),
      }
    },
  }
})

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

describe('KpiBackfillForm', () => {
  beforeEach(() => {
    mockBackfill.mockReset()
    mockSuccess.mockReset()
  })

  it('computes the history from the anchor date by default', async () => {
    // Arrange
    mockBackfill.mockReturnValue({
      unwrap: () =>
        Promise.resolve({ recorded: 38, noValue: 2, settled: 0, removed: 0 }),
    })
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
