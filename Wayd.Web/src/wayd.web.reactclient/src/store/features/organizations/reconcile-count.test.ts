import { type CountedList, createCountSync } from './reconcile-count'

type Status = CountedList['list']['status']

const rows = (length: number) => Array.from({ length }, () => ({}))

/** Loads a list and a count in the order given, then settles one more count request over the pair. */
const settle = async (
  newer: 'list' | 'count',
  list: { status: Status; length?: number },
  count: { status: Status; value?: number },
) => {
  const sync = createCountSync()
  const setCount = vi.fn()
  const reloadList = vi.fn()
  const inStep = (): CountedList => ({
    list: { status: 'fulfilled', data: [] },
    count: { status: 'fulfilled', data: 0 },
    setCount: vi.fn(),
    reloadList: vi.fn(),
  })
  const loads = [
    () => sync.listRequested('k', Promise.resolve(), inStep),
    () => sync.countRequested('k', Promise.resolve(), inStep),
  ]
  for (const load of newer === 'count' ? loads : loads.reverse()) await load()

  // A failed request leaves the order of what is cached as it was.
  await sync.countRequested('k', Promise.reject(new Error('offline')), () => ({
    list: {
      status: list.status,
      data: list.length === undefined ? undefined : rows(list.length),
    },
    count: { status: count.status, data: count.value },
    setCount,
    reloadList,
  }))
  return { setCount, reloadList }
}

describe('createCountSync', () => {
  it.each<
    [
      string,
      'list' | 'count',
      Parameters<typeof settle>[1],
      Parameters<typeof settle>[2],
      number,
    ]
  >([
    [
      'the list is newer',
      'list',
      { status: 'fulfilled', length: 3 },
      { status: 'fulfilled', value: 1 },
      3,
    ],
    [
      'a newer count request failed',
      'list',
      { status: 'fulfilled', length: 3 },
      { status: 'rejected', value: 1 },
      3,
    ],
    [
      'no count has loaded',
      'count',
      { status: 'fulfilled', length: 3 },
      { status: 'rejected' },
      3,
    ],
    [
      'the list is newer and empty',
      'list',
      { status: 'fulfilled', length: 0 },
      { status: 'fulfilled', value: 1 },
      0,
    ],
  ])('sets the count when %s', async (_, newer, list, count, expected) => {
    // Act
    const { setCount, reloadList } = await settle(newer, list, count)

    // Assert
    expect(setCount).toHaveBeenCalledExactlyOnceWith(expected)
    expect(reloadList).not.toHaveBeenCalled()
  })

  it.each<[string, Status]>([
    ['is older', 'fulfilled'],
    ['is older and its last reload failed', 'rejected'],
  ])('reloads the list when it %s', async (_, status) => {
    // Act
    const { setCount, reloadList } = await settle(
      'count',
      { status, length: 1 },
      { status: 'fulfilled', value: 5 },
    )

    // Assert
    expect(reloadList).toHaveBeenCalledTimes(1)
    expect(setCount).not.toHaveBeenCalled()
  })

  it.each<[string, Parameters<typeof settle>[1], Parameters<typeof settle>[2]]>(
    [
      [
        'they agree',
        { status: 'fulfilled', length: 2 },
        { status: 'fulfilled', value: 2 },
      ],
      [
        'the list is loading',
        { status: 'pending', length: 1 },
        { status: 'fulfilled', value: 2 },
      ],
      [
        'the count is loading',
        { status: 'fulfilled', length: 1 },
        { status: 'pending', value: 2 },
      ],
      [
        'no list is cached',
        { status: 'uninitialized' },
        { status: 'fulfilled', value: 2 },
      ],
      [
        'the list failed and no count has loaded',
        { status: 'rejected', length: 1 },
        { status: 'rejected' },
      ],
    ],
  )('changes nothing when %s', async (_, list, count) => {
    // Act
    const results = [
      await settle('list', list, count),
      await settle('count', list, count),
    ]

    // Assert
    for (const { setCount, reloadList } of results) {
      expect(setCount).not.toHaveBeenCalled()
      expect(reloadList).not.toHaveBeenCalled()
    }
  })

  it('does not reconcile when a list fails, which could reload it forever', async () => {
    // Arrange
    const read = vi.fn()

    // Act
    await createCountSync().listRequested(
      'k',
      Promise.reject(new Error('offline')),
      read,
    )

    // Assert
    expect(read).not.toHaveBeenCalled()
  })
})
