import {
  OrganizationalUnitDto,
  TeamOwnerDto,
} from '@/src/services/api/wayd.schemas'
import { buildOrgChartGraph, ownersOf } from './org-chart-graph'

const ownedBy = (id: string, key: number, name: string): TeamOwnerDto => ({
  organization: { id, key, name, code: id.toUpperCase() },
  isSet: true,
})
const retail = ownedBy('retail', 2, 'Retail')
const wholesale = ownedBy('wholesale', 3, 'alpha Wholesale')

const unit = (
  id: string,
  type: 'Team' | 'Team of Teams',
  owner?: TeamOwnerDto,
  children: OrganizationalUnitDto[] = [],
): OrganizationalUnitDto => ({
  id,
  key: 10,
  name: id,
  code: id.toUpperCase(),
  type: { id: 1, name: type },
  level: 0,
  path: id,
  owner,
  children,
})

const units = [
  unit('tribe', 'Team of Teams', retail, [unit('squad', 'Team', retail)]),
  unit('solo', 'Team', wholesale),
  unit('other', 'Team', retail),
]

const ids = (items: { id?: string }[] | undefined) => items?.map((i) => i.id)

describe('ownersOf', () => {
  it('names each owner once, by name whatever its case', () => {
    // Act
    const owners = ownersOf(units)

    // Assert
    expect(ids(owners)).toEqual(['wholesale', 'retail'])
  })

  it('is empty while business organizations are off', () => {
    // Act
    const owners = ownersOf([unit('solo', 'Team')])

    // Assert
    expect(owners).toEqual([])
  })
})

describe('buildOrgChartGraph', () => {
  it('draws every unit beneath its parent', () => {
    // Act
    const { nodes, edges } = buildOrgChartGraph(units)

    // Assert
    expect(ids(nodes)).toEqual(['tribe', 'squad', 'solo', 'other'])
    expect(ids(edges)).toEqual(['tribe-squad'])
    expect(nodes?.map((n) => n.data?.href)).toEqual([
      '/organizations/team-of-teams/10',
      '/organizations/teams/10',
      '/organizations/teams/10',
      '/organizations/teams/10',
    ])
  })

  it('shows only the graphs the chosen organization owns', () => {
    // Act
    const { nodes } = buildOrgChartGraph(units, { ownerId: 'retail' })

    // Assert
    expect(ids(nodes)).toEqual(['tribe', 'squad', 'other'])
  })

  it('puts each graph beneath its owner, connecting only the top of it', () => {
    // Act
    const { nodes, edges } = buildOrgChartGraph(units, { groupByOwner: true })

    // Assert
    expect(ids(nodes)?.slice(0, 2)).toEqual(['wholesale', 'retail'])
    expect(ids(edges)).toEqual([
      'retail-tribe',
      'tribe-squad',
      'wholesale-solo',
      'retail-other',
    ])
  })

  it.each([
    [true, '/organizations/business-organizations/2'],
    [false, undefined],
  ])(
    'links an owner only for a viewer who can open it: %s',
    (canOpenOwners, href) => {
      // Act
      const { nodes } = buildOrgChartGraph(units, {
        ownerId: 'retail',
        groupByOwner: true,
        canOpenOwners,
      })

      // Assert
      expect(nodes?.[0].data).toMatchObject({ name: 'Retail', href })
    },
  )
})
