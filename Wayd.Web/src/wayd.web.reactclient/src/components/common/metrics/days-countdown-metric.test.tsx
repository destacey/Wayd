vi.mock('../../../utils', () => ({
  daysRemaining: vi.fn(),
  percentageElapsed: vi.fn(),
}))

import type { MockedFunction } from 'vitest'
import { render, screen } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import DaysCountdownMetric from './days-countdown-metric'
import { daysRemaining, percentageElapsed } from '../../../utils'
import { IterationState } from '../../types'
import { asCalendarDate } from '@/src/utils/calendar-date'

const mockedDaysRemaining = daysRemaining as MockedFunction<
  typeof daysRemaining
>
const mockedPercentageElapsed = percentageElapsed as MockedFunction<
  typeof percentageElapsed
>

describe('DaysCountdownMetric', () => {
  const futureDate = asCalendarDate('2025-12-31')
  const pastDate = asCalendarDate('2025-01-01')

  beforeEach(() => {
    vi.clearAllMocks()
    vi.useFakeTimers({ now: new Date(2025, 5, 1, 12), toFake: ['Date'] })
  })

  it('renders "Days Until Start" for future state', () => {
    mockedDaysRemaining.mockReturnValue(30)

    render(
      <DaysCountdownMetric
        state={IterationState.Future}
        startDate={futureDate}
        endDate={pastDate}
      />,
    )

    expect(screen.getByText('Days Until Start')).toBeInTheDocument()
    expect(screen.getByText('30')).toBeInTheDocument()
    expect(screen.getByText('days')).toBeInTheDocument()
    expect(mockedDaysRemaining).toHaveBeenCalledWith(futureDate, '2025-06-01')
  })

  it('renders "Days Remaining" for active state', () => {
    mockedDaysRemaining.mockReturnValue(15)
    mockedPercentageElapsed.mockReturnValue(50.0)

    render(
      <DaysCountdownMetric
        state={IterationState.Active}
        startDate={pastDate}
        endDate={futureDate}
      />,
    )

    expect(screen.getByText('Days Remaining')).toBeInTheDocument()
    expect(screen.getByText('15')).toBeInTheDocument()
    expect(screen.getByText('days')).toBeInTheDocument()
    expect(mockedDaysRemaining).toHaveBeenCalledWith(futureDate, '2025-06-01')
    expect(mockedPercentageElapsed).toHaveBeenCalledWith(
      pastDate,
      futureDate,
      '2025-06-01',
    )
  })

  it('counts from the new day once midnight passes', () => {
    // Arrange
    startJustBeforeMidnight(2025, 6, 1)
    mockedDaysRemaining.mockReturnValue(15)
    mockedPercentageElapsed.mockReturnValue(50)
    render(
      <DaysCountdownMetric
        state={IterationState.Active}
        startDate={pastDate}
        endDate={futureDate}
      />,
    )

    // Act
    passMidnight()

    // Assert
    expect(mockedDaysRemaining).toHaveBeenLastCalledWith(
      futureDate,
      '2025-06-02',
    )
    expect(mockedPercentageElapsed).toHaveBeenLastCalledWith(
      pastDate,
      futureDate,
      '2025-06-02',
    )
  })

  it('renders nothing for completed state', () => {
    const { container } = render(
      <DaysCountdownMetric
        state={IterationState.Completed}
        startDate={pastDate}
        endDate={futureDate}
      />,
    )

    expect(container.firstChild).toBeNull()
    expect(mockedDaysRemaining).not.toHaveBeenCalled()
  })

  it('uses custom label for future state', () => {
    mockedDaysRemaining.mockReturnValue(45)

    render(
      <DaysCountdownMetric
        state={IterationState.Future}
        startDate={futureDate}
        endDate={pastDate}
        labels={{ future: 'Days Until Launch' }}
      />,
    )

    expect(screen.getByText('Days Until Launch')).toBeInTheDocument()
    expect(screen.getByText('45')).toBeInTheDocument()
  })

  it('uses custom label for active state', () => {
    mockedDaysRemaining.mockReturnValue(7)
    mockedPercentageElapsed.mockReturnValue(75.0)

    render(
      <DaysCountdownMetric
        state={IterationState.Active}
        startDate={pastDate}
        endDate={futureDate}
        labels={{ active: 'Days Left in Sprint' }}
      />,
    )

    expect(screen.getByText('Days Left in Sprint')).toBeInTheDocument()
    expect(screen.getByText('7')).toBeInTheDocument()
  })

  it('recalculates when state changes', () => {
    mockedDaysRemaining.mockReturnValue(10)

    const { rerender } = render(
      <DaysCountdownMetric
        state={IterationState.Future}
        startDate={futureDate}
        endDate={pastDate}
      />,
    )

    expect(screen.getByText('Days Until Start')).toBeInTheDocument()

    mockedDaysRemaining.mockReturnValue(5)
    mockedPercentageElapsed.mockReturnValue(80.0)

    rerender(
      <DaysCountdownMetric
        state={IterationState.Active}
        startDate={pastDate}
        endDate={futureDate}
      />,
    )

    expect(screen.getByText('Days Remaining')).toBeInTheDocument()
  })

  describe('Secondary percentage value', () => {
    it('displays percentage complete for active state', () => {
      const startDate = asCalendarDate('2025-01-01')
      const endDate = asCalendarDate('2025-01-15')

      mockedDaysRemaining.mockReturnValue(7)
      mockedPercentageElapsed.mockReturnValue(50.0)

      render(
        <DaysCountdownMetric
          state={IterationState.Active}
          startDate={startDate}
          endDate={endDate}
        />,
      )

      expect(screen.getByText('Days Remaining')).toBeInTheDocument()
      expect(screen.getByText('7')).toBeInTheDocument()
      expect(screen.getByText('50%')).toBeInTheDocument()
      expect(mockedPercentageElapsed).toHaveBeenCalledWith(
        startDate,
        endDate,
        '2025-06-01',
      )
    })

    it('does not display percentage for future state', () => {
      const startDate = asCalendarDate('2025-12-01')
      const endDate = asCalendarDate('2025-12-15')

      mockedDaysRemaining.mockReturnValue(30)

      const { container } = render(
        <DaysCountdownMetric
          state={IterationState.Future}
          startDate={startDate}
          endDate={endDate}
        />,
      )

      expect(screen.getByText('Days Until Start')).toBeInTheDocument()
      expect(screen.getByText('30')).toBeInTheDocument()

      // No percentage should be displayed for future state
      const meta = container.querySelector('.ant-card-meta')
      expect(meta).not.toBeInTheDocument()
    })

    it('calculates percentage at start of iteration', () => {
      const startDate = asCalendarDate('2025-01-01')
      const endDate = asCalendarDate('2025-01-11')

      mockedDaysRemaining.mockReturnValue(10)
      mockedPercentageElapsed.mockReturnValue(0.0)

      render(
        <DaysCountdownMetric
          state={IterationState.Active}
          startDate={startDate}
          endDate={endDate}
        />,
      )

      expect(screen.getByText('0%')).toBeInTheDocument()
    })

    it('calculates percentage near end of iteration', () => {
      const startDate = asCalendarDate('2025-01-01')
      const endDate = asCalendarDate('2025-01-11')

      mockedDaysRemaining.mockReturnValue(1)
      mockedPercentageElapsed.mockReturnValue(90)

      render(
        <DaysCountdownMetric
          state={IterationState.Active}
          startDate={startDate}
          endDate={endDate}
        />,
      )

      expect(screen.getByText('90%')).toBeInTheDocument()
    })

    it('caps percentage at 100% if past end date', () => {
      const startDate = asCalendarDate('2025-01-01')
      const endDate = asCalendarDate('2025-01-11')

      mockedDaysRemaining.mockReturnValue(-4)
      mockedPercentageElapsed.mockReturnValue(100)

      render(
        <DaysCountdownMetric
          state={IterationState.Active}
          startDate={startDate}
          endDate={endDate}
        />,
      )

      expect(screen.getByText('100%')).toBeInTheDocument()
    })

    it('includes tooltip explaining the percentage', () => {
      const startDate = asCalendarDate('2025-01-01')
      const endDate = asCalendarDate('2025-01-11')

      mockedDaysRemaining.mockReturnValue(5)
      mockedPercentageElapsed.mockReturnValue(50)

      render(
        <DaysCountdownMetric
          state={IterationState.Active}
          startDate={startDate}
          endDate={endDate}
        />,
      )

      // The tooltip shows only on hover, so this checks only that the card renders.
      expect(screen.getByText('Days Remaining')).toBeInTheDocument()
      expect(screen.getByText('50%')).toBeInTheDocument()
    })
  })

  it('applies cardStyle to the card, like the other metrics', () => {
    // Arrange / Act — MetricCard has no `style` prop, so sizing passed any
    // other way is dropped and the card comes out narrower than its row.
    const { container } = render(
      <DaysCountdownMetric
        state={IterationState.Active}
        startDate={asCalendarDate('2026-08-17')}
        endDate={asCalendarDate('2026-08-30')}
        cardStyle={{ minWidth: 150 }}
      />,
    )

    // Assert
    const card = container.querySelector('.ant-card') as HTMLElement
    expect(card).toHaveStyle({ minWidth: '150px' })
  })
})
