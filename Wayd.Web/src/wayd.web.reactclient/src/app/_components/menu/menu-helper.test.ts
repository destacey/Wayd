import {
  buildRouteKeyMap,
  findMenuKeysByPathname,
  Item,
  menuItem,
} from './menu-helper'

const testMenuItems: Item[] = [
  menuItem('Home', 'home', '/'),
  menuItem('Organizations', 'org', undefined, undefined, [
    menuItem('Employees', 'org.employees', '/organizations/employees'),
    {
      ...menuItem('Teams', 'org.teams', '/organizations/teams'),
      alsoMatches: ['/organizations/team-of-teams'],
    },
  ]),
  menuItem('Planning', 'plan', undefined, undefined, [
    menuItem('Planning Intervals', 'plan.planning-intervals', '/planning/planning-intervals'),
    menuItem('Roadmaps', 'plan.roadmaps', '/planning/roadmaps'),
  ]),
  menuItem('PPM', 'ppm', undefined, undefined, [
    menuItem('Projects Dashboard', 'ppm.dashboards.projects', '/ppm/dashboards/projects'),
    menuItem('Portfolios', 'ppm.portfolios', '/ppm/portfolios'),
    menuItem('Projects', 'ppm.projects', '/ppm/projects'),
  ]),
  menuItem('Settings', 'settings', '/settings'),
]

describe('buildRouteKeyMap', () => {
  it('should map routes to their menu keys', () => {
    const map = buildRouteKeyMap(testMenuItems)

    expect(map.get('/')).toBe('home')
    expect(map.get('/organizations/teams')).toBe('org.teams')
    expect(map.get('/ppm/projects')).toBe('ppm.projects')
    expect(map.get('/settings')).toBe('settings')
  })

  it('should include nested children', () => {
    const map = buildRouteKeyMap(testMenuItems)

    expect(map.get('/ppm/dashboards/projects')).toBe('ppm.dashboards.projects')
    expect(map.get('/organizations/employees')).toBe('org.employees')
  })

  it('should map the routes an item also matches to its key', () => {
    // Act
    const map = buildRouteKeyMap(testMenuItems)

    // Assert
    expect(map.get('/organizations/team-of-teams')).toBe('org.teams')
  })

  it('should skip items without routes', () => {
    const map = buildRouteKeyMap(testMenuItems)

    // Parent items 'org' and 'ppm' have no route
    expect(map.has('org')).toBe(false)
    expect(map.has('ppm')).toBe(false)
  })
})

describe('findMenuKeysByPathname', () => {
  const routeKeyMap = buildRouteKeyMap(testMenuItems)

  it('should match exact route', () => {
    const result = findMenuKeysByPathname('/ppm/projects', routeKeyMap)

    expect(result.selectedKeys).toEqual(['ppm.projects'])
    expect(result.openKeys).toEqual(['ppm'])
  })

  it('should match home route exactly', () => {
    const result = findMenuKeysByPathname('/', routeKeyMap)

    expect(result.selectedKeys).toEqual(['home'])
    expect(result.openKeys).toEqual([])
  })

  it('should not match home route as prefix for other paths', () => {
    const result = findMenuKeysByPathname('/organizations/teams', routeKeyMap)

    expect(result.selectedKeys).toEqual(['org.teams'])
    // Should not include 'home'
    expect(result.openKeys).toEqual(['org'])
  })

  it('should match detail pages to their parent route via prefix', () => {
    const result = findMenuKeysByPathname('/ppm/projects/NETMIGRATION', routeKeyMap)

    expect(result.selectedKeys).toEqual(['ppm.projects'])
    expect(result.openKeys).toEqual(['ppm'])
  })

  it('should use longest prefix match', () => {
    // /ppm/dashboards/projects is more specific than /ppm
    const result = findMenuKeysByPathname('/ppm/dashboards/projects/some-detail', routeKeyMap)

    expect(result.selectedKeys).toEqual(['ppm.dashboards.projects'])
    expect(result.openKeys).toEqual(['ppm'])
  })

  it('should select an item for a route it also matches, over an item listed before it', () => {
    // Act — Employees is listed first and shares the /organizations segment
    const result = findMenuKeysByPathname('/organizations/team-of-teams/5', routeKeyMap)

    // Assert
    expect(result.selectedKeys).toEqual(['org.teams'])
    expect(result.openKeys).toEqual(['org'])
  })

  it('should break a shared-segment tie by the item listed first', () => {
    // Act — risks share only /planning, and more letters with roadmaps than planning intervals
    const result = findMenuKeysByPathname('/planning/risks/5', routeKeyMap)

    // Assert
    expect(result.selectedKeys).toEqual(['plan.planning-intervals'])
    expect(result.openKeys).toEqual(['plan'])
  })

  it('should select Employees for an employee detail page', () => {
    // Act
    const result = findMenuKeysByPathname('/organizations/employees/42', routeKeyMap)

    // Assert
    expect(result.selectedKeys).toEqual(['org.employees'])
    expect(result.openKeys).toEqual(['org'])
  })

  it('should return empty arrays for completely unknown pathname', () => {
    const result = findMenuKeysByPathname('/unknown/page', routeKeyMap)

    expect(result.selectedKeys).toEqual([])
    expect(result.openKeys).toEqual([])
  })

  it('should not include openKeys for top-level items', () => {
    const result = findMenuKeysByPathname('/settings', routeKeyMap)

    expect(result.selectedKeys).toEqual(['settings'])
    expect(result.openKeys).toEqual([])
  })

  it('should match settings sub-pages to settings', () => {
    const result = findMenuKeysByPathname('/settings/user-management/users', routeKeyMap)

    expect(result.selectedKeys).toEqual(['settings'])
    expect(result.openKeys).toEqual([])
  })
})
