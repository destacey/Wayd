import { BusinessOrganizationTreeNodeDto } from '@/src/services/api/wayd.schemas'

/** A business organization with those directly beneath it on the same day. */
export interface BusinessOrganizationNode extends BusinessOrganizationTreeNodeDto {
  children: BusinessOrganizationNode[]
}

/** Nests the API's flat tree, keeping its order. */
export const buildBusinessOrganizationTree = (
  organizations: BusinessOrganizationTreeNodeDto[],
): BusinessOrganizationNode[] => {
  const nodes = new Map<string, BusinessOrganizationNode>(
    organizations.map((o) => [o.id, { ...o, children: [] }]),
  )
  const roots: BusinessOrganizationNode[] = []

  for (const node of nodes.values()) {
    const parent = node.parentId ? nodes.get(node.parentId) : undefined
    if (parent) parent.children.push(node)
    else roots.push(node)
  }

  return roots
}

/** How many levels an organization and everything beneath it take up. */
export const levelsOf = (node: BusinessOrganizationNode): number =>
  1 + Math.max(0, ...node.children.map(levelsOf))

/** The node with the id, anywhere in the tree. */
export const findNode = (
  nodes: BusinessOrganizationNode[],
  id: string | undefined,
): BusinessOrganizationNode | undefined => {
  for (const node of nodes) {
    if (node.id === id) return node
    const found = findNode(node.children, id)
    if (found) return found
  }
  return undefined
}
