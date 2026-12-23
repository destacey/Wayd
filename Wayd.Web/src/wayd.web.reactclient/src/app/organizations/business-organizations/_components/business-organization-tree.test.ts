import { BusinessOrganizationTreeNodeDto } from '@/src/services/api/wayd.schemas'
import {
  buildBusinessOrganizationTree,
  findNode,
  levelsOf,
} from './business-organization-tree'

const node = (
  id: string,
  level: number,
  parentId?: string,
): BusinessOrganizationTreeNodeDto => ({
  id,
  key: level,
  code: id.toUpperCase(),
  name: id,
  parentId,
  level,
})

const TREE = buildBusinessOrganizationTree([
  node('company', 1),
  node('retail', 2, 'company'),
  node('wholesale', 2, 'company'),
  node('stores', 3, 'retail'),
])

describe('buildBusinessOrganizationTree', () => {
  it('nests each organization beneath its parent, in the order given', () => {
    // Assert
    expect(TREE.map((n) => n.id)).toEqual(['company'])
    expect(TREE[0].children.map((n) => n.id)).toEqual(['retail', 'wholesale'])
    expect(TREE[0].children[0].children.map((n) => n.id)).toEqual(['stores'])
  })
})

describe('levelsOf', () => {
  it('counts the organization and its deepest branch', () => {
    // Act / Assert
    expect(levelsOf(TREE[0])).toBe(3)
    expect(levelsOf(findNode(TREE, 'wholesale')!)).toBe(1)
  })
})

describe('findNode', () => {
  it('finds an organization at any depth, and nothing for an unknown id', () => {
    // Act / Assert
    expect(findNode(TREE, 'stores')?.level).toBe(3)
    expect(findNode(TREE, 'gone')).toBeUndefined()
  })
})
