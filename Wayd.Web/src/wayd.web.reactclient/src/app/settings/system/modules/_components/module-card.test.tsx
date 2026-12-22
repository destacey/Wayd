import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ModuleDto } from '@/src/services/api/wayd.schemas'
import ModuleCard from './module-card'

const demand: ModuleDto = {
  name: 'demand-management',
  displayName: 'Demand Management',
  description: 'Intake requests and the desks that review them.',
  isEnabled: false,
  requiredModules: [],
  requiredPlatform: ['Employees'],
  requiredBy: [],
}

describe('ModuleCard', () => {
  it('shows the module, its key and what it requires', () => {
    // Arrange / Act
    render(
      <ModuleCard
        module={demand}
        canUpdate
        isSaving={false}
        onChange={vi.fn()}
      />,
    )

    // Assert
    expect(screen.getByText('Demand Management')).toBeInTheDocument()
    expect(screen.getByText('demand-management')).toBeInTheDocument()
    expect(screen.getByText('Employees (platform)')).toBeInTheDocument()
    expect(
      screen.getByRole('switch', { name: 'Demand Management module' }),
    ).not.toBeChecked()
  })

  it('turns a module on without asking', async () => {
    // Arrange
    const onChange = vi.fn()
    render(
      <ModuleCard
        module={demand}
        canUpdate
        isSaving={false}
        onChange={onChange}
      />,
    )

    // Act
    await userEvent.click(
      screen.getByRole('switch', { name: 'Demand Management module' }),
    )

    // Assert
    expect(onChange).toHaveBeenCalledWith(demand, true)
  })

  it('asks before turning a module off', async () => {
    // Arrange
    const onChange = vi.fn()
    const on = { ...demand, isEnabled: true }
    render(
      <ModuleCard module={on} canUpdate isSaving={false} onChange={onChange} />,
    )

    // Act
    await userEvent.click(
      screen.getByRole('switch', { name: 'Demand Management module' }),
    )
    expect(onChange).not.toHaveBeenCalled()
    await userEvent.click(
      await screen.findByRole('button', { name: 'Turn off' }),
    )

    // Assert
    expect(onChange).toHaveBeenCalledWith(on, false)
  })

  it.each([false, true])(
    'keeps keyboard focus on the switch when a change from %s is saved',
    async (startsOn) => {
      // Arrange
      const card = (isEnabled: boolean, isSaving: boolean) => (
        <ModuleCard
          module={{ ...demand, isEnabled }}
          canUpdate
          isSaving={isSaving}
          onChange={vi.fn()}
        />
      )
      const { rerender } = render(card(startsOn, false))
      const toggle = screen.getByRole('switch')
      toggle.focus()

      // Act — a browser drops focus from the switch while it is disabled
      rerender(card(startsOn, true))
      toggle.blur()
      rerender(card(!startsOn, false))

      // Assert
      expect(screen.getByRole('switch')).toBe(toggle)
      expect(toggle).toHaveFocus()
    },
  )

  it('leaves focus alone when the viewer has moved on', () => {
    // Arrange
    const card = (isSaving: boolean) => (
      <>
        <button>Elsewhere</button>
        <ModuleCard
          module={demand}
          canUpdate
          isSaving={isSaving}
          onChange={vi.fn()}
        />
      </>
    )
    const { rerender } = render(card(true))
    const elsewhere = screen.getByRole('button', { name: 'Elsewhere' })
    elsewhere.focus()

    // Act
    rerender(card(false))

    // Assert
    expect(elsewhere).toHaveFocus()
  })

  it('names the modules that require it', () => {
    // Arrange / Act
    render(
      <ModuleCard
        module={{
          ...demand,
          requiredBy: [{ name: 'work', displayName: 'Work Management' }],
        }}
        canUpdate
        isSaving={false}
        onChange={vi.fn()}
      />,
    )

    // Assert
    expect(screen.getByText('Required by:')).toBeInTheDocument()
    expect(screen.getByText('Work Management')).toBeInTheDocument()
  })

  it('disables the switch without the update permission', () => {
    // Arrange / Act
    render(
      <ModuleCard
        module={{ ...demand, isEnabled: true }}
        canUpdate={false}
        isSaving={false}
        onChange={vi.fn()}
      />,
    )

    // Assert
    expect(
      screen.getByRole('switch', { name: 'Demand Management module' }),
    ).toBeDisabled()
  })
})
