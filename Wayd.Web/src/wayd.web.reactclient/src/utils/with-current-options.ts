interface SelectOption {
  value: string
  label: string
}

/**
 * A select's options plus each of the record's current values the list lacks, labelled with the name
 * the record carries. Without one, the select shows the raw id: before the list arrives, and for good
 * when the list leaves the value out — an inactive employee, a severity level from a set no longer
 * selected.
 */
export const withCurrentOptions = (
  options: SelectOption[],
  current: ({ id: string; name: string } | null | undefined)[],
): SelectOption[] => [
  ...options,
  ...current
    .filter((value) => !!value)
    .filter(
      (value, index, values) =>
        !options.some((option) => option.value === value.id) &&
        values.findIndex((other) => other.id === value.id) === index,
    )
    .map((value) => ({ value: value.id, label: value.name })),
]
