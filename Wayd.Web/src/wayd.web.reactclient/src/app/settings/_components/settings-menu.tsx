'use client'

import { Input, Menu } from 'antd'
import type { ItemType, MenuItemType } from 'antd/es/menu/interface'
import { usePathname } from 'next/navigation'
import { useMemo, useState } from 'react'
import { findMenuKeysByPathname } from '@/src/app/_components/menu/menu-helper'
import useSettingsMenuItems, { labelText } from './use-settings-menu-items'
import styles from './settings-menu.module.css'

/**
 * Keeps a group whose own name matches whole, and a group with matching
 * children narrowed to just those children.
 */
const filterMenu = (
  items: ItemType<MenuItemType>[],
  query: string,
): ItemType<MenuItemType>[] => {
  const needle = query.trim().toLowerCase()
  if (!needle) return items

  const matches = (item: ItemType<MenuItemType>) =>
    labelText(item).toLowerCase().includes(needle)

  return items.reduce((acc: ItemType<MenuItemType>[], item) => {
    if (item == null) return acc
    const children = (item as { children?: ItemType<MenuItemType>[] }).children
    if (!children) {
      if (matches(item)) acc.push(item)
      return acc
    }
    if (matches(item)) {
      acc.push(item)
      return acc
    }
    const hits = children.filter((child) => child != null && matches(child))
    if (hits.length > 0) {
      acc.push({ ...item, children: hits } as ItemType<MenuItemType>)
    }
    return acc
  }, [])
}

/**
 * The settings navigation.
 *
 * Built from the same helpers as the app sider, but with flat, always-open
 * group headings rather than collapsible submenus: always-open saves a click on
 * every move between groups, the common way people work in settings.
 *
 * The filter box narrows the rail in place. Do not make it search the app; the
 * global search (Ctrl+K) does that.
 */
const SettingsMenu = ({
  onNavigate,
}: {
  /** Called when an item is picked, so a drawer holding the menu can close. */
  onNavigate?: () => void
}) => {
  const { menuItems, routeKeyMap } = useSettingsMenuItems()
  const pathname = usePathname()
  const [query, setQuery] = useState('')

  const { selectedKeys } = findMenuKeysByPathname(pathname, routeKeyMap)

  const visibleItems = useMemo(
    () => filterMenu(menuItems, query),
    [menuItems, query],
  )

  const searching = query.trim().length > 0

  return (
    <div className={styles.nav}>
      <div className={styles.header}>
        <Input
          allowClear
          size="small"
          placeholder="Find a setting"
          value={query}
          onChange={(e) => setQuery(e.target.value)}
          aria-label="Find a setting"
        />
      </div>

      <Menu
        mode="inline"
        items={visibleItems}
        selectedKeys={selectedKeys}
        onClick={onNavigate}
        className={styles.menu}
      />

      {searching && visibleItems.length === 0 && (
        <p className={styles.empty}>No settings match “{query}”.</p>
      )}
    </div>
  )
}

export default SettingsMenu
