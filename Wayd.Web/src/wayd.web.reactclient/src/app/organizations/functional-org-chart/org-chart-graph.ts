import {
  OrganizationChartEdgeData,
  OrganizationChartGraphData,
  OrganizationChartNodeData,
} from '@/src/components/common/organization-chart'
import { caseInsensitiveCompare } from '@/src/components/common/wayd-grid'
import {
  BusinessOrganizationReferenceDto,
  OrganizationalUnitDto,
} from '@/src/services/api/wayd.schemas'
import { teamUrl } from '@/src/utils'

export const OWNER_NODE_TYPE = 'Business Organization'

/** What a node of the chart shows: a team, a team of teams or the business organization that owns them. */
export interface OrgChartNode {
  key: number
  name: string
  /** The kind of node: Team, Team of Teams or {@link OWNER_NODE_TYPE}. */
  type: string
  /** Where the node leads; absent when the viewer cannot open it. */
  href?: string
}

export type OrgChartGraph = OrganizationChartGraphData<
  OrgChartNode,
  Record<string, any>,
  Record<string, any>
>

export interface OrgChartGraphOptions {
  /** Shows only the teams this business organization owns. */
  ownerId?: string
  /** Puts each team graph beneath the business organization that owns it. */
  groupByOwner?: boolean
  /** Whether the viewer can open a business organization. */
  canOpenOwners?: boolean
}

/**
 * The business organizations that own the chart's teams, by name. An owner is
 * set only at the top of a graph, so the top units name them all.
 */
export const ownersOf = (
  topUnits: OrganizationalUnitDto[],
): BusinessOrganizationReferenceDto[] => {
  const owners = new Map(
    topUnits.flatMap(({ owner }) =>
      owner ? [[owner.organization.id, owner.organization] as const] : [],
    ),
  )
  return [...owners.values()].sort((a, b) =>
    caseInsensitiveCompare(a.name, b.name),
  )
}

/** Flattens the chart's units into the nodes and edges the chart draws. */
export const buildOrgChartGraph = (
  topUnits: OrganizationalUnitDto[],
  { ownerId, groupByOwner, canOpenOwners }: OrgChartGraphOptions = {},
): OrgChartGraph => {
  const shown = ownerId
    ? topUnits.filter(({ owner }) => owner?.organization.id === ownerId)
    : topUnits

  const nodes = new Map<string, OrganizationChartNodeData<OrgChartNode>>()
  const edges = new Map<string, OrganizationChartEdgeData>()

  const connect = (source: string, target: string) => {
    const id = `${source}-${target}`
    edges.set(id, { id, source, target, sourcePort: '1', targetPort: '0' })
  }

  const addUnit = (unit: OrganizationalUnitDto) => {
    if (nodes.has(unit.id)) return
    const { id, key, name, type } = unit
    nodes.set(id, {
      id,
      data: {
        key,
        name,
        type: type.name,
        href: teamUrl({ key, type: type.name }),
      },
    })
    for (const child of unit.children ?? []) {
      if (child.id === id) continue
      connect(id, child.id)
      addUnit(child)
    }
  }

  if (groupByOwner) {
    for (const { id, key, name } of ownersOf(shown)) {
      nodes.set(id, {
        id,
        data: {
          key,
          name,
          type: OWNER_NODE_TYPE,
          href: canOpenOwners
            ? `/organizations/business-organizations/${key}`
            : undefined,
        },
      })
    }
  }

  for (const unit of shown) {
    if (groupByOwner && unit.owner) connect(unit.owner.organization.id, unit.id)
    addUnit(unit)
  }

  return { nodes: [...nodes.values()], edges: [...edges.values()] }
}
