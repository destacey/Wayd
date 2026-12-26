'use client'

import { LoadFailedAlert, loadFailed } from '@/src/components/common'
import { useGetBusinessOrganizationTreeQuery } from '@/src/store/features/organizations/business-organizations-api'
import type { CalendarDate } from '@/src/utils'
import { TreeSelect } from 'antd'
import { useEffect, useEffectEvent } from 'react'
import {
  buildBusinessOrganizationTree,
  BusinessOrganizationNode,
  findNode,
  levelsOf,
} from './business-organization-tree'

export interface BusinessOrganizationTreeSelectProps {
  /** Injected by Form.Item. */
  value?: string
  /** Injected by Form.Item. */
  onChange?: (value: string | undefined) => void
  /** Injected by Form.Item. */
  id?: string
  /** The day whose tree is offered; the server's today when absent. */
  asAt?: CalendarDate
  /**
   * The organization being placed. It and everything beneath it are left out,
   * and a parent it would not fit under is shown but cannot be chosen. Absent
   * for a new organization, which takes up one level.
   */
  placing?: string
  /**
   * Whether an owner is being chosen rather than a parent. An owner has
   * nothing placed beneath it, so one at any level can be chosen. `placing`
   * still leaves out an organization that cannot take over from itself.
   */
  asOwner?: boolean
}

interface TreeSelectNode {
  value: string
  title: string
  selectable: boolean
  children: TreeSelectNode[]
}

/**
 * Titles are plain strings: antd shows and searches the title, and has no text
 * for either when it is a node.
 */
const toTreeData = (
  nodes: BusinessOrganizationNode[],
  placing: string | undefined,
  deepestParentLevel: number,
): TreeSelectNode[] =>
  nodes
    .filter((node) => node.id !== placing)
    .map((node) => {
      const fits = node.level <= deepestParentLevel
      return {
        value: node.id,
        title: `${node.name} (${node.code})${fits ? '' : ' · no level left beneath'}`,
        selectable: fits,
        children: toTreeData(node.children, placing, deepestParentLevel),
      }
    })

const canChoose = (nodes: TreeSelectNode[], id: string): boolean =>
  nodes.some((node) =>
    node.value === id ? node.selectable : canChoose(node.children, id),
  )

/**
 * Picks a business organization from the tree as it is on a day. A choice that
 * cannot be made on the day is cleared when the day changes. The server
 * still checks every later day, which one day's tree cannot show.
 */
const BusinessOrganizationTreeSelect = ({
  value,
  onChange,
  id,
  asAt,
  placing,
  asOwner = false,
}: BusinessOrganizationTreeSelectProps) => {
  const query = useGetBusinessOrganizationTreeQuery(asAt)
  const tree = query.currentData

  const roots = buildBusinessOrganizationTree(tree?.organizations ?? [])
  const placed = findNode(roots, placing)
  const treeData = toTreeData(
    roots,
    placing,
    asOwner
      ? Infinity
      : (tree?.maxLevels ?? 0) - (placed ? levelsOf(placed) : 1),
  )

  const isGone =
    tree !== undefined && value !== undefined && !canChoose(treeData, value)
  const clear = useEffectEvent(() => onChange?.(undefined))
  useEffect(() => {
    if (isGone) clear()
  }, [isGone])

  if (!tree && loadFailed(query)) {
    return (
      <LoadFailedAlert
        query={query}
        title="The business organizations could not be loaded."
      />
    )
  }

  return (
    <TreeSelect
      id={id}
      // The id would show in place of a name until the day's tree arrives.
      value={tree ? value : undefined}
      onChange={onChange}
      treeData={treeData}
      loading={query.isFetching}
      placeholder="Select a business organization"
      notFoundContent="No business organizations that day"
      allowClear={asOwner}
      treeLine
      treeDefaultExpandAll
      style={{ width: '100%' }}
      showSearch={{ treeNodeFilterProp: 'title' }}
      popupMatchSelectWidth={false}
      styles={{
        popup: {
          root: {
            minWidth: 380,
            maxWidth: 640,
            maxHeight: 400,
            overflow: 'auto',
          },
        },
      }}
    />
  )
}

export default BusinessOrganizationTreeSelect
