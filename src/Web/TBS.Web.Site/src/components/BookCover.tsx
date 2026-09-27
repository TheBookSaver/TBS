import Image from "next/image";

type Props = {
  src: string | null | undefined;
  title: string;
  /** Renders the cover at higher priority for the largest above-the-fold image. */
  priority?: boolean;
  sizes?: string;
};

/**
 * Book cover with a deterministic local placeholder.
 *
 * The placeholder is inline SVG rather than a remote service: it costs no
 * network request, works offline, and cannot become a third-party dependency
 * on the critical rendering path of every page.
 *
 * The wrapper fixes a 2:3 aspect ratio and the image fills it. Reserving the
 * space before the image loads is what prevents the grid reflowing as covers
 * arrive — Cumulative Layout Shift is a Core Web Vitals metric and therefore a
 * ranking factor, so this is an SEO concern as much as a visual one.
 *
 * The image is contained, not cropped. Book jackets are not uniformly 2:3 —
 * they range from squat hardbacks to tall trade paperbacks — so object-cover
 * would silently clip the top and bottom of anything that did not match the
 * box. Clipping a cover is worse than letterboxing it: the title and author
 * are usually set near the edges. The image pipeline makes the same choice,
 * fitting each variant inside its box rather than cropping to fill it, so
 * contain is also what keeps the two ends consistent.
 */
export function BookCover({ src, title, priority = false, sizes }: Props) {
  if (!src) {
    return (
      <div
        className="relative aspect-[2/3] w-full overflow-hidden rounded-md bg-slate-100"
        // Decorative: the title is already announced by the adjacent heading,
        // so repeating it here would make screen readers say it twice.
        aria-hidden="true"
      >
        <svg
          viewBox="0 0 200 300"
          className="h-full w-full"
          preserveAspectRatio="xMidYMid slice"
        >
          <rect width="200" height="300" fill="#e2e8f0" />
          <rect x="16" y="16" width="168" height="268" fill="#cbd5e1" rx="4" />
          <path d="M40 40h120v8H40zM40 60h96v8H40zM40 80h110v8H40z" fill="#94a3b8" />
          <circle cx="100" cy="180" r="28" fill="#94a3b8" />
          <path d="M86 172h28v6H86zM86 184h20v6H86z" fill="#e2e8f0" />
        </svg>
      </div>
    );
  }

  return (
    <div className="relative aspect-[2/3] w-full overflow-hidden rounded-md bg-white">
      <Image
        src={src}
        alt={`Cover of ${title}`}
        fill
        sizes={sizes ?? "(min-width: 1024px) 20vw, (min-width: 640px) 33vw, 50vw"}
        className="object-contain"
        priority={priority}
      />
    </div>
  );
}
