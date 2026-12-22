import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ScoringModelVersionListDto } from '@/src/services/api/wayd.schemas'
import ScoringModelVersionPicker from './scoring-model-version-picker'

const version = (
  number: number,
  state: string,
  changeNote: string | null = null,
): ScoringModelVersionListDto => ({
  id: `version-${number}`,
  version: number,
  state: { id: 0, name: state },
  changeNote,
  criterionCount: 4,
  scaleCount: 1,
  outputCount: 1,
})

describe('ScoringModelVersionPicker', () => {
  it('names a model with one version in a tag', () => {
    // Arrange / Act
    render(
      <ScoringModelVersionPicker
        versions={[version(1, 'Proposed')]}
        value={1}
        onChange={vi.fn()}
      />,
    )

    // Assert
    expect(screen.getByText('Version 1 · Draft')).toBeInTheDocument()
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()
  })

  it('lists every version by its number and state', async () => {
    // Arrange
    const user = userEvent.setup()
    render(
      <ScoringModelVersionPicker
        versions={[
          version(3, 'Proposed', 'Added Strategic Fit'),
          version(2, 'Active'),
          version(1, 'Superseded'),
        ]}
        value={2}
        onChange={vi.fn()}
      />,
    )

    // Act
    await user.click(screen.getByRole('combobox', { name: 'Version' }))

    // Assert
    await screen.findByText('Version 3 · Draft')
    const options = Array.from(
      document.querySelectorAll('.ant-select-item-option-content'),
    ).map((option) => option.textContent)
    expect(options).toEqual([
      'Version 3 · Draft',
      'Version 2 · Current',
      'Version 1 · Superseded',
    ])
  })

  it('switches to the version chosen', async () => {
    // Arrange
    const user = userEvent.setup()
    const onChange = vi.fn()
    render(
      <ScoringModelVersionPicker
        versions={[
          version(3, 'Proposed', 'Added Strategic Fit'),
          version(2, 'Active'),
          version(1, 'Superseded'),
        ]}
        value={2}
        onChange={onChange}
      />,
    )

    // Act
    await user.click(screen.getByRole('combobox', { name: 'Version' }))
    await user.click(await screen.findByText('Version 1 · Superseded'))

    // Assert
    expect(onChange).toHaveBeenCalledWith(1, expect.anything())
  })
})
