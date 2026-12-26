import { areaForPath } from './area-for-path'

describe('areaForPath', () => {
  it.each([
    ['/planning/roadmaps', 'Roadmaps'],
    ['/planning/story-maps/12', 'StoryMaps'],
    ['/planning/poker-sessions/4', 'PlanningPoker'],
    ['/demand-management/desks/2', 'DemandManagement'],
    ['/organizations/employees/7', 'TimeAway'],
    ['/planning/roadmaps-archive', undefined],
    ['/', undefined],
  ])('answers %s with %s', (pathname, expected) => {
    expect(areaForPath(pathname)).toBe(expected)
  })
})
