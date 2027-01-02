import type { Mock } from 'vitest'
import React from 'react'
import { render, screen } from '@testing-library/react'
import { IterationState } from '../../types'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import PlanningIntervalCard from './planning-interval-card'
import { useGetPlanningIntervalIterationsQuery } from '@/src/store/features/planning/planning-interval-api'
import { asCalendarDate } from '@/src/utils/calendar-date'

vi.mock('@/src/store/features/planning/planning-interval-api', () => ({
  useGetPlanningIntervalIterationsQuery: vi.fn(),
}))

vi.mock('next/link', () => {
  const MockedLink = ({
    children,
    href,
  }: {
    children: React.ReactNode
    href: string
  }) => <a href={href}>{children}</a>
  MockedLink.displayName = 'Link'
  return { default: MockedLink }
})

const mockIterationsQuery =
  useGetPlanningIntervalIterationsQuery as unknown as Mock

const createPlanningInterval = (overrides: Record<string, unknown> = {}) =>
  ({
    id: 'pi-1',
    key: 42,
    name: '23.4',
    start: asCalendarDate('2026-01-01'),
    end: asCalendarDate('2026-03-31'),
    state: { id: IterationState.Active, name: 'Active' },
    ...overrides,
  }) as any

describe('PlanningIntervalCard', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    mockIterationsQuery.mockReturnValue({ data: [] })
  })

  // Every state lands on Overview; what each state shows is the record page's rule.
  it.each([
    ['Future', IterationState.Future],
    ['Active', IterationState.Active],
    ['Completed', IterationState.Completed],
  ])('links %s planning intervals to the record', (name, id) => {
    // Arrange / Act
    render(
      <PlanningIntervalCard
        planningInterval={createPlanningInterval({ state: { id, name } })}
      />,
    )

    // Assert
    expect(screen.getByRole('link', { name: 'Overview' })).toHaveAttribute(
      'href',
      '/planning/planning-intervals/42',
    )
    expect(
      screen.queryByRole('link', { name: 'Details' }),
    ).not.toBeInTheDocument()
  })

  it.each([
    ['Future', IterationState.Future, 'days until start'],
    ['Active', IterationState.Active, 'days remaining'],
  ])(
    'counts a day fewer for a %s planning interval once midnight passes',
    (name, id, label) => {
      // Arrange
      startJustBeforeMidnight(2026, 3, 10)
      const day = asCalendarDate('2026-03-20')
      render(
        <PlanningIntervalCard
          planningInterval={createPlanningInterval({
            state: { id, name },
            start: day,
            end: day,
          })}
        />,
      )
      const before = screen.queryByText(`(10 ${label})`)

      // Act
      passMidnight()

      // Assert
      expect(before).not.toBeNull()
      expect(screen.getByText(`(9 ${label})`)).toBeInTheDocument()
    },
  )

  it('links Plan Review to the section rather than a page', () => {
    // Arrange / Act
    render(
      <PlanningIntervalCard
        planningInterval={createPlanningInterval({
          state: { id: IterationState.Active, name: 'Active' },
        })}
      />,
    )

    // Assert
    expect(screen.getByRole('link', { name: 'Plan Review' })).toHaveAttribute(
      'href',
      '/planning/planning-intervals/42?section=plan-review',
    )
  })
})
