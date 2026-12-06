import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { DndContext } from '@dnd-kit/core'
import { SortableContext } from '@dnd-kit/sortable'
import type { WorkTypeLevelDto } from '@/src/services/api/wayd.schemas'
import WorkTypeLevelCard from './work-type-level-card'

// The form's own behaviour has its own suite; this one checks when it opens.
vi.mock(import('./edit-work-type-level-form'), () => ({
  default: (() => (
    <div data-testid="edit-level-form" />
  )) as unknown as typeof import('./edit-work-type-level-form').default,
}))

const level = {
  id: 1,
  name: 'Epic',
  order: 1,
  tier: { id: 0, name: 'Portfolio' },
} as WorkTypeLevelDto

const renderCard = () =>
  render(
    <DndContext>
      <SortableContext items={[level.id]}>
        <WorkTypeLevelCard
          level={level}
          canUpdateWorkTypeLevels={true}
          canOrder={true}
          refreshLevels={vi.fn()}
        />
      </SortableContext>
    </DndContext>,
  )

describe('WorkTypeLevelCard', () => {
  it('keeps the edit form closed until asked for', () => {
    // Arrange / Act
    renderCard()

    // Assert
    expect(screen.queryByTestId('edit-level-form')).not.toBeInTheDocument()
  })

  it('opens the edit form from its button', async () => {
    // Arrange
    renderCard()

    // Act
    await userEvent.click(screen.getByTitle('Edit work type level'))

    // Assert
    expect(screen.getByTestId('edit-level-form')).toBeInTheDocument()
  })
})
