'use client'

import { useCallback, useEffect, useState } from 'react'

export interface UseLocalStorageStateOptions {
  /**
   * The version of the stored data's shape. The value is stored under `key:vN`;
   * keys from other versions are removed, so a changed shape starts from the
   * default instead of parsing stale data.
   */
  version?: number
}

/**
 * Reads the stored value, or the default. With a version and nothing stored
 * under it, adopts the unversioned value and removes every other version's key.
 */
function readLocalStorage<T>(
  key: string,
  versionedKey: string,
  version: number | undefined,
  defaultValue: T,
): T {
  if (typeof window === 'undefined') {
    return defaultValue
  }
  try {
    const storedValue = window.localStorage.getItem(versionedKey)
    if (storedValue !== null && storedValue !== 'undefined') {
      return JSON.parse(storedValue)
    }

    if (version !== undefined) {
      const unversionedValue = window.localStorage.getItem(key)
      let valueToReturn = defaultValue

      if (unversionedValue !== null) {
        try {
          valueToReturn = JSON.parse(unversionedValue)
          window.localStorage.setItem(versionedKey, unversionedValue)
        } catch {
          valueToReturn = defaultValue
        }
      }

      // Collected first: removing a key while iterating shifts the indexes.
      const keysToRemove: string[] = []
      for (let i = 0; i < window.localStorage.length; i++) {
        const storageKey = window.localStorage.key(i)
        if (
          (storageKey?.startsWith(`${key}:v`) && storageKey !== versionedKey) ||
          storageKey === key
        ) {
          keysToRemove.push(storageKey)
        }
      }
      keysToRemove.forEach((k) => window.localStorage.removeItem(k))

      return valueToReturn
    }

    return defaultValue
  } catch (error) {
    console.error(`Error reading localStorage key "${versionedKey}":`, error)
    return defaultValue
  }
}

export const useLocalStorageState = <T>(
  key: string,
  defaultValue: T,
  options?: UseLocalStorageStateOptions,
): [T, React.Dispatch<React.SetStateAction<T>>] => {
  const version = options?.version
  const versionedKey = version !== undefined ? `${key}:v${version}` : key

  const [value, setValue] = useState<T>(() =>
    readLocalStorage(key, versionedKey, version, defaultValue),
  )

  // Re-reads storage during render when the key changes, rather than in an effect. See
  // https://react.dev/learn/you-might-not-need-an-effect#adjusting-some-state-when-a-prop-changes
  const [prevVersionedKey, setPrevVersionedKey] = useState(versionedKey)

  if (prevVersionedKey !== versionedKey) {
    const newValue = readLocalStorage(key, versionedKey, version, defaultValue)
    setPrevVersionedKey(versionedKey)
    setValue(newValue)
  }

  useEffect(() => {
    try {
      if (value === undefined) {
        window.localStorage.removeItem(versionedKey)
        return
      }
      window.localStorage.setItem(versionedKey, JSON.stringify(value))
    } catch (error) {
      console.error(`Error writing localStorage key "${versionedKey}":`, error)
    }
  }, [versionedKey, value])

  // Follows writes from other tabs and windows.
  useEffect(() => {
    const handleStorageChange = (event: StorageEvent) => {
      if (event.key === versionedKey) {
        try {
          const newValue = event.newValue
            ? JSON.parse(event.newValue)
            : defaultValue
          setValue(newValue)
        } catch (error) {
          console.error(
            `Error parsing localStorage key "${versionedKey}" on storage event:`,
            error,
          )
        }
      }
    }

    window.addEventListener('storage', handleStorageChange, { passive: true })
    return () => {
      window.removeEventListener('storage', handleStorageChange)
    }
  }, [versionedKey, defaultValue])

  const setLocalStorageValue = useCallback(
    (newValue: React.SetStateAction<T>) => {
      setValue((prevValue) => {
        const valueToStore =
          typeof newValue === 'function'
            ? (newValue as (prevState: T) => T)(prevValue)
            : newValue

        // Keeps the same reference for an equal value, so nothing re-renders.
        if (JSON.stringify(prevValue) === JSON.stringify(valueToStore)) {
          return prevValue
        }

        return valueToStore
      })
    },
    [],
  )

  return [value, setLocalStorageValue]
}
