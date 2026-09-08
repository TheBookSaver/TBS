"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { readConsentCookie } from "@/lib/consent";

type Categories = {
  analytics: boolean;
  marketing: boolean;
};

/**
 * Cookie and analytics consent banner.
 *
 * A client component that mounts after hydration and decides visibility from
 * a readable cookie. The server-rendered HTML is therefore identical for every
 * visitor and stays cacheable — rendering banner state on the server would
 * make every page personalised.
 *
 * Non-blocking by design. A modal would lift consent rates, but it also blocks
 * the content from the visitor and from Googlebot, which renders pages without
 * interacting with them. A bar leaves the page usable and indexable while a
 * decision is outstanding, and no non-essential cookie is written until one is
 * made.
 */
export function ConsentBanner() {
  const [visible, setVisible] = useState(false);
  const [showDetail, setShowDetail] = useState(false);
  const [saving, setSaving] = useState(false);
  const [categories, setCategories] = useState<Categories>({
    // Both start off. Pre-ticked boxes do not constitute consent under GDPR,
    // and a pre-selected "on" is the single most commonly penalised dark
    // pattern in cookie banners.
    analytics: false,
    marketing: false,
  });

  useEffect(() => {
    // Runs only after mount, so it never affects the server-rendered output.
    if (readConsentCookie() === null) setVisible(true);
  }, []);

  async function save(decision: Categories) {
    setSaving(true);
    try {
      await fetch("/api/consent", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        // Needed for the subject cookie to be sent and set. Without it the
        // decision is recorded against a fresh subject on every visit and the
        // banner never stops appearing.
        credentials: "same-origin",
        body: JSON.stringify(decision),
      });

      setVisible(false);
    } catch {
      // Keep the banner up. Silently hiding it after a failed save would
      // suggest a choice was stored when nothing was, leaving no record and no
      // way to honour it.
      setSaving(false);
    }
  }

  if (!visible) return null;

  return (
    <div
      role="dialog"
      aria-modal="false"
      aria-labelledby="consent-heading"
      className="fixed inset-x-0 bottom-0 z-50 border-t border-slate-200 bg-white shadow-lg"
    >
      <div className="mx-auto max-w-5xl px-4 py-4 sm:px-6">
        <h2 id="consent-heading" className="text-sm font-semibold text-slate-900">
          Cookies on The Book Saver
        </h2>

        <p className="mt-1 text-sm text-slate-600">
          We use cookies that are necessary for the site to work. With your
          permission we would also like to use analytics cookies to understand
          how the site is used. You can change your mind at any time.{" "}
          <Link href="/privacy" className="underline hover:no-underline">
            Privacy policy
          </Link>
        </p>

        {showDetail && (
          <fieldset className="mt-4 space-y-3 border-t border-slate-100 pt-4">
            <legend className="sr-only">Cookie categories</legend>

            <label className="flex items-start gap-3 opacity-60">
              <input
                type="checkbox"
                checked
                disabled
                className="mt-0.5"
                aria-describedby="necessary-desc"
              />
              <span className="text-sm">
                <span className="font-medium text-slate-900">Necessary</span>
                <span id="necessary-desc" className="block text-slate-600">
                  {/*
                    Shown disabled rather than omitted, so the visitor can see
                    what is being stored. It is not presented as a choice,
                    because it is not one — these are exempt from consent, and
                    offering a toggle that cannot be turned off is misleading.
                  */}
                  Required for the site to function, including remembering this
                  choice. Always on.
                </span>
              </span>
            </label>

            <label className="flex items-start gap-3">
              <input
                type="checkbox"
                checked={categories.analytics}
                onChange={(e) =>
                  setCategories((c) => ({ ...c, analytics: e.target.checked }))
                }
                className="mt-0.5"
                aria-describedby="analytics-desc"
              />
              <span className="text-sm">
                <span className="font-medium text-slate-900">Analytics</span>
                <span id="analytics-desc" className="block text-slate-600">
                  Helps us see which books and features are used, so we can
                  improve them.
                </span>
              </span>
            </label>

            <label className="flex items-start gap-3">
              <input
                type="checkbox"
                checked={categories.marketing}
                onChange={(e) =>
                  setCategories((c) => ({ ...c, marketing: e.target.checked }))
                }
                className="mt-0.5"
                aria-describedby="marketing-desc"
              />
              <span className="text-sm">
                <span className="font-medium text-slate-900">Marketing</span>
                <span id="marketing-desc" className="block text-slate-600">
                  Lets us measure campaigns and show more relevant promotions.
                </span>
              </span>
            </label>
          </fieldset>
        )}

        <div className="mt-4 flex flex-wrap items-center gap-2">
          {/*
            Reject and Accept are visually identical in weight and sit side by
            side. Regulators across the EU and UK have repeatedly found that a
            prominent "Accept" beside a muted or buried "Reject" invalidates
            the consent obtained, so this symmetry is a compliance requirement
            rather than a stylistic choice.
          */}
          <button
            type="button"
            disabled={saving}
            onClick={() => save({ analytics: false, marketing: false })}
            className="rounded-md border border-slate-300 px-4 py-2 text-sm font-medium text-slate-900 transition-colors hover:bg-slate-50 disabled:opacity-50"
          >
            Reject all
          </button>

          <button
            type="button"
            disabled={saving}
            onClick={() => save({ analytics: true, marketing: true })}
            className="rounded-md border border-slate-300 px-4 py-2 text-sm font-medium text-slate-900 transition-colors hover:bg-slate-50 disabled:opacity-50"
          >
            Accept all
          </button>

          {showDetail ? (
            <button
              type="button"
              disabled={saving}
              onClick={() => save(categories)}
              className="rounded-md bg-slate-900 px-4 py-2 text-sm font-medium text-white transition-colors hover:bg-slate-700 disabled:opacity-50"
            >
              Save choices
            </button>
          ) : (
            <button
              type="button"
              onClick={() => setShowDetail(true)}
              className="px-2 py-2 text-sm text-slate-600 underline hover:no-underline"
              aria-expanded={showDetail}
            >
              Manage preferences
            </button>
          )}
        </div>
      </div>
    </div>
  );
}
