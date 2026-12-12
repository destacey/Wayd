import { render, screen } from '@testing-library/react'
import { WorkItemDetailsDto } from '@/src/services/api/wayd.schemas'
import WorkItemDescription from './work-item-description'

const workItem = (
  text: Partial<
    Pick<
      WorkItemDetailsDto,
      'description' | 'acceptanceCriteria' | 'reproSteps'
    >
  >,
): WorkItemDetailsDto =>
  ({
    id: 'w-1',
    key: 'ID-1',
    title: 'Sample work item',
    tags: [],
    ...text,
  }) as unknown as WorkItemDetailsDto

describe('WorkItemDescription', () => {
  it('renders each field as Markdown', () => {
    // Arrange
    const item = workItem({
      description: 'The **description**',
      acceptanceCriteria: '- It works',
      reproSteps: '1. Open it',
    })

    // Act
    render(<WorkItemDescription workItem={item} />)

    // Assert
    expect(screen.getByText('description').tagName).toBe('STRONG')
    expect(screen.getByText('It works').closest('li')).not.toBeNull()
    expect(screen.getByText('Repro Steps')).toBeInTheDocument()
    expect(screen.getByText('Open it').closest('ol')).not.toBeNull()
  })

  it('marks a missing description and criteria and leaves out missing repro steps', () => {
    // Arrange
    const item = workItem({})

    // Act
    render(<WorkItemDescription workItem={item} />)

    // Assert
    expect(screen.getByText('Description')).toBeInTheDocument()
    expect(screen.getByText('Acceptance Criteria')).toBeInTheDocument()
    expect(screen.getAllByText('Not provided')).toHaveLength(2)
    expect(screen.queryByText('Repro Steps')).toBeNull()
  })

  it('shows images as links rather than loading them', () => {
    // Arrange
    const item = workItem({
      description: '![Screenshot](https://dev.azure.com/o/a.png)',
    })

    // Act
    const { container } = render(<WorkItemDescription workItem={item} />)

    // Assert
    expect(container.querySelector('img')).toBeNull()
    expect(screen.getByRole('link', { name: 'Screenshot' })).toBeInTheDocument()
  })
})
