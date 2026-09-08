"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";

type Props = {
  initialQuery?: string;
  autoFocus?: boolean;
  className?: string;
};

/**
 * Search input.
 *
 * Submits as a real GET form navigation to /search rather than fetching and
 * rendering results in place. That keeps every result set on its own
 * server-rendered, linkable URL — the behaviour the whole SEO design depends
 * on — and it means search still works if JavaScript fails to load.
 */
export function SearchBar({ initialQuery = "", autoFocus = false, className = "" }: Props) {
  const router = useRouter();
  const [value, setValue] = useState(initialQuery);

  function onSubmit(e: FormEvent) {
    e.preventDefault();
    const q = value.trim();
    router.push(q ? `/search?q=${encodeURIComponent(q)}` : "/search");
  }

  return (
    <form
      onSubmit={onSubmit}
      role="search"
      // action is set so the form still submits without JavaScript; the
      // onSubmit handler only upgrades it to a client-side navigation.
      action="/search"
      method="get"
      className={`flex gap-2 ${className}`}
    >
      <label htmlFor="q" className="sr-only">
        Search for a book by title, author or ISBN
      </label>
      <input
        id="q"
        name="q"
        type="search"
        value={value}
        onChange={(e) => setValue(e.target.value)}
        autoFocus={autoFocus}
        placeholder="Search by title, author or ISBN"
        className="min-w-0 flex-1 rounded-md border border-slate-300 px-3 py-2 text-sm text-slate-900 placeholder:text-slate-400 focus:border-slate-900 focus:outline-none"
      />
      <button
        type="submit"
        className="shrink-0 rounded-md bg-slate-900 px-4 py-2 text-sm font-medium text-white transition-colors hover:bg-slate-700"
      >
        Search
      </button>
    </form>
  );
}
