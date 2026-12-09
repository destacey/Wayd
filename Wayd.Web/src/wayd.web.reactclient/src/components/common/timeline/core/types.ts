// Shared, variant-agnostic types for WaydTimeline. Data and geometry only — no
// React, no app/domain coupling.

/** The two layout variants. Only the layout strategy branches on this. */
export type TimelineVariant = 'timeline' | 'gantt'

/** Kind of item drawn on the chart. */
export type ItemKind = 'range' | 'milestone' | 'background'

/**
 * A single chart item, normalized to epoch-millisecond bounds so all core math
 * is plain number arithmetic (no Date/string/dayjs ambiguity — that conversion
 * happens at the adapter boundary, not in core).
 */
export interface TimelineItem<T = unknown> {
  id: string
  kind: ItemKind
  /** Inclusive start, epoch ms. */
  start: number
  /** Exclusive end, epoch ms. For milestones, equals `start`. */
  end: number
  /** Display label shown on the bar (first-class; default renderer uses it). */
  label?: string
  /** Optional full tooltip/title text. Falls back to label when omitted. */
  tooltip?: string
  /** Bar background color (any CSS color). Text contrast is auto-derived. */
  color?: string | null
  /** Group this item belongs to; undefined = ungrouped. */
  groupId?: string
  /**
   * Tree level of this item (1-based; top tier = 1). Drives the drill level:
   * at level N, range items at exactly N render as bars and decorations at or
   * above N show. Set by the adapter for hierarchical data; omitted = 1.
   */
  treeLevel?: number
  /** Optional deterministic ordering hint (lower = earlier in packing/placement). */
  order?: number
  /**
   * Packed before every other item in its row, whatever its start, so it
   * takes the top lane: a parent's own span drawn above the children that
   * fill it in. Packing otherwise goes by start date, which would hand the
   * top lane to whichever child happens to begin first.
   */
  pinToTop?: boolean
  /** Progress 0..100, if the item supports a progress handle. */
  progress?: number
  /** Opaque payload the render layer / consumer carries through (DTO, etc.). */
  data?: T
}

/** A group (row header / lane container). May nest via `parentId`. */
export interface TimelineGroup<T = unknown> {
  id: string
  parentId?: string
  /** Tree level of this group (1-based; top tier = 1). Set by the adapter;
   *  defaults to the parent-chain depth + 1 when omitted. */
  treeLevel?: number
  /** Display label shown in the left group column. */
  label?: string
  /** Collapsed groups pack descendants onto the parent lane (timeline variant). */
  collapsed?: boolean
  order?: number
  data?: T
}

/**
 * Result of lane-packing within a single group (or the ungrouped set):
 * each item assigned a 0-based lane index; `laneCount` = lanes needed.
 */
export interface PackResult {
  /** itemId -> lane index (0-based). */
  lanes: Map<string, number>
  /** Number of lanes used (max laneIndex + 1; 0 if no items). */
  laneCount: number
}

/**
 * A resolved, renderable row produced by a layout strategy. The render layer
 * consumes these without knowing which variant produced them.
 */
export interface ResolvedRow {
  /**
   * Stable, unique identity for this row, used as the React key and for
   * label-measurement lookup. In the timeline variant a row IS a group, so this
   * is the group id; in the gantt variant a row is a single record, so it's the
   * item id (groups can hold many item-rows, which would otherwise collide).
   * Falls back to a positional id when neither exists (ungrouped packed row).
   */
  rowKey?: string
  /** Group id this row represents, or a synthetic id for ungrouped/packed rows. */
  groupId?: string
  /** Vertical offset of the row, px from the top of the chart body. */
  top: number
  /** Row height, px: top inset + lanes (min one) + row padding, grown to fit a
   *  wrapped group label. */
  height: number
  /** Number of stacked lanes within this row. */
  laneCount: number
  /** Items placed in this row, with their lane index. */
  items: Array<{ item: TimelineItem; lane: number }>
  /** Nesting depth for indenting group labels (0 = top level). */
  depth: number
  /**
   * Vertical headroom reserved at the top of the row, px — used so a row-scoped
   * background (timebox) shows its label band above the packed item bars. Item
   * lanes are offset down by this amount.
   */
  topInset?: number
}
