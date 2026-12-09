import { notFound } from 'next/navigation'
import { getDocBySlug } from '@/src/services/docs'
import DocsPageContent from '../docs-page-content'

interface DocsPageProps {
  params: Promise<{ slug?: string[] }>
}

export default async function DocsPage({ params }: DocsPageProps) {
  const { slug = [] } = await params

  // A directory's index wins over a leaf page of the same path. Which one loaded
  // decides how relative links resolve.
  let doc = null
  let isIndex = false

  if (slug.length === 0) {
    doc = getDocBySlug(['index'])
    isIndex = true
  } else {
    doc = getDocBySlug([...slug, 'index'])
    if (doc) {
      isIndex = true
    } else {
      doc = getDocBySlug(slug)
    }
  }

  if (!doc) {
    notFound()
  }

  // The file's path for the remark plugin: an index page ends in 'index' so
  // its links resolve from inside the directory.
  const fileSlug = isIndex
    ? (slug.length === 0 ? ['index'] : [...slug, 'index'])
    : slug

  return <DocsPageContent content={doc.content} fileSlug={fileSlug} />
}

export async function generateMetadata({ params }: DocsPageProps) {
  const { slug = [] } = await params
  const doc = slug.length === 0
    ? getDocBySlug(['index'])
    : getDocBySlug([...slug, 'index']) || getDocBySlug(slug)

  return {
    title: doc ? `${doc.frontmatter.title} | Wayd Docs` : 'Wayd Documentation',
    description: doc?.frontmatter.description,
  }
}
