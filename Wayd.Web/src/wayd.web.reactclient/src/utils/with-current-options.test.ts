import { withCurrentOptions } from './with-current-options'

describe('withCurrentOptions', () => {
  it('names a current value the list lacks', () => {
    // Act
    const options = withCurrentOptions(
      [{ value: 'emp-1', label: 'Addison Waldow' }],
      [{ id: 'emp-9', name: 'Riley Reporter' }],
    )

    // Assert
    expect(options).toEqual([
      { value: 'emp-1', label: 'Addison Waldow' },
      { value: 'emp-9', label: 'Riley Reporter' },
    ])
  })

  it('keeps the list’s own option for a value it has', () => {
    // Act
    const options = withCurrentOptions(
      [{ value: 'emp-1', label: 'Addison Waldow (Ops)' }],
      [{ id: 'emp-1', name: 'Addison Waldow' }],
    )

    // Assert
    expect(options).toEqual([{ value: 'emp-1', label: 'Addison Waldow (Ops)' }])
  })

  it('adds a value named twice once, and skips an empty one', () => {
    // Arrange — the reporter can also be the commander, who may be unset.
    const reporter = { id: 'emp-9', name: 'Riley Reporter' }

    // Act
    const options = withCurrentOptions([], [reporter, reporter, null])

    // Assert
    expect(options).toEqual([{ value: 'emp-9', label: 'Riley Reporter' }])
  })
})
