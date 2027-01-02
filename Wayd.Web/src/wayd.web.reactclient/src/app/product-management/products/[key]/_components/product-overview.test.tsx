import { render, screen, within } from '@testing-library/react'
import {
  passMidnight,
  startJustBeforeMidnight,
} from '@/src/hooks/use-today-test-utils'
import { ProductDto, VersionDto } from '@/src/services/api/wayd.schemas'
import { toInstant } from '@/src/utils/instant'
import ProductOverview from './product-overview'

// The map has its own suite, and needs the whole dependency graph.
vi.mock(import('./product-dependency-map-card'), () => ({
  default: () => <></>,
}))

describe('ProductOverview', () => {
  it('drops a version from the ninety days once midnight passes', () => {
    // Arrange
    startJustBeforeMidnight(2026, 3, 10)
    const version = {
      id: 'v-1',
      releasedAt: toInstant(new Date(2025, 11, 10, 12)),
    } as VersionDto
    render(
      <ProductOverview
        product={{ id: 'p-1', isReleasable: true } as ProductDto}
        childProducts={[{ id: 'p-2' }, { id: 'p-3' }] as ProductDto[]}
        childProductsLoading={false}
        onNavigateToSection={vi.fn()}
        productsSectionId="products"
        versions={[version]}
      />,
    )
    const tile = within(
      screen.getByText('Releases (90d)').closest('.ant-card') as HTMLElement,
    )
    const before = tile.queryByText('1')

    // Act
    passMidnight()

    // Assert
    expect(before).not.toBeNull()
    expect(tile.getByText('0')).toBeInTheDocument()
  })
})
