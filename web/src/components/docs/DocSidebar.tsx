import Link from "next/link";
import { articleHref, categoriesFor } from "../../content/docs/catalog";
import type { DocProduct } from "../../content/docs/types";
import { productMeta } from "../../content/docs/types";

export function DocSidebar({ product, current }: { product: DocProduct; current?: string }) {
  const label = `${productMeta[product].name} guides`;
  return (
    <>
      <nav aria-label={label} className="docs-side docs-side-desktop">
        <SidebarLinks current={current} product={product} />
      </nav>
      <details className="docs-menu">
        <summary>Browse {productMeta[product].name} guides</summary>
        <nav aria-label={`${label} (menu)`} className="docs-side">
          <SidebarLinks current={current} product={product} />
        </nav>
      </details>
    </>
  );
}

function SidebarLinks({ product, current }: { product: DocProduct; current?: string }) {
  const groups = categoriesFor(product);
  return (
    <>
      <Link href={`/docs/${product}`}>{productMeta[product].name}</Link>
      {groups.map((group) => (
        <div key={group.category}>
          <h2>{group.category}</h2>
          {group.articles.map((article) => (
            <Link aria-current={article.slug === current ? "page" : undefined} href={articleHref(article)} key={article.slug}>
              {article.title}
            </Link>
          ))}
        </div>
      ))}
    </>
  );
}
