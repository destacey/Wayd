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
  stateForNewInstance: true,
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
