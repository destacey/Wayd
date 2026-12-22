import { render, screen } from '@testing-library/react'
import MetricSetCard from './metric-set-card'
import { cycleTime, setMetric } from './test-data'

describe('MetricSetCard', () => {
  it('rounds a ratio to a whole percentage rather than cutting it off', () => {
    // Arrange
    const metric = setMetric({
      code: 'work.team-predictability',
      name: 'Predictability',
      kind: 'Ratio',
    })

    // Act
    render(
      <MetricSetCard
        metric={metric}
        value={{ code: metric.code, value: 0.976 }}
        periodNoun="sprints"
      />,
    )

    // Assert
    expect(screen.getByText('98')).toBeInTheDocument()
    expect(screen.queryByText('97')).not.toBeInTheDocument()
  })

  it('rounds a duration to one decimal rather than cutting it off', () => {
    // Arrange
    const metric = cycleTime()

    // Act
    const { container } = render(
      <MetricSetCard
        metric={metric}
        value={{ code: metric.code, value: 5.67 }}
        periodNoun="sprints"
      />,
    )

    // Assert
    // Statistic draws the whole and decimal parts in separate elements.
    expect(
      container.querySelector('.ant-statistic-content-value'),
    ).toHaveTextContent('5.7')
  })
})
