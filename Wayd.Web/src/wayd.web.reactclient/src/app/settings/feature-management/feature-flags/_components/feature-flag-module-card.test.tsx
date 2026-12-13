import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { FeatureFlagModule } from '@/src/services/api/wayd.schemas'
import FeatureFlagModuleCard from './feature-flag-module-card'
import { flagDto, moduleDto } from './test-data'

const productModule = moduleDto(
  FeatureFlagModule.ProductManagement,
  'Product Management',
  4,
)
const incidents = flagDto({
  id: 2,
  name: 'incident-management',
  displayName: 'Incident Management',
  description: 'Severity scales and incident records.',
  module: FeatureFlagModule.ProductManagement,
  moduleName: 'product-management',
  isEnabled: true,
})

describe('FeatureFlagModuleCard', () => {
  it('shows each flag with its key, description and switch', () => {
    // Arrange / Act
    render(
      <FeatureFlagModuleCard
        group={{ module: productModule, moduleOff: false, flags: [incidents] }}
        canUpdate
        onToggle={vi.fn()}
      />,
    )

    // Assert
    expect(
      screen.getByText('Product Management description'),
    ).toBeInTheDocument()
    expect(screen.getByText('incident-management')).toBeInTheDocument()
    expect(
      screen.getByText('Severity scales and incident records.'),
    ).toBeInTheDocument()
    expect(
      screen.getByRole('switch', { name: 'Incident Management' }),
    ).toBeChecked()
    expect(screen.getByText('1 of 1 on')).toBeInTheDocument()
  })

  it('passes the flag and its new state to onToggle', async () => {
    // Arrange
    const onToggle = vi.fn()
    render(
      <FeatureFlagModuleCard
        group={{ module: productModule, moduleOff: false, flags: [incidents] }}
        canUpdate
        onToggle={onToggle}
      />,
    )

    // Act
    await userEvent.click(
      screen.getByRole('switch', { name: 'Incident Management' }),
    )

    // Assert
    expect(onToggle).toHaveBeenCalledWith(incidents, false)
  })

  it('disables the flags and points to the Modules page while the module is off', () => {
    // Arrange / Act
    render(
      <FeatureFlagModuleCard
        group={{
          module: productModule,
          moduleOff: true,
          flags: [{ ...incidents, isModuleEnabled: false }],
        }}
        canUpdate
        onToggle={vi.fn()}
      />,
    )

    // Assert
    const toggle = screen.getByRole('switch', { name: 'Incident Management' })
    expect(toggle).toBeDisabled()
    expect(toggle).toHaveAccessibleDescription(
      'Product Management is off. Turn it on in Modules to use these features.',
    )
    expect(screen.getByRole('link', { name: 'Modules' })).toHaveAttribute(
      'href',
      '/settings/system/modules',
    )
  })

  it('disables every switch without the update permission', () => {
    // Arrange / Act
    render(
      <FeatureFlagModuleCard
        group={{
          module: productModule,
          moduleOff: false,
          flags: [incidents, flagDto({ id: 3, name: 'other' })],
        }}
        canUpdate={false}
        onToggle={vi.fn()}
      />,
    )

    // Assert
    screen
      .getAllByRole('switch')
      .forEach((toggle) => expect(toggle).toBeDisabled())
  })
})
