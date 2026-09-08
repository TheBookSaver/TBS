import type { Metadata } from "next";
import Link from "next/link";
import { Geist, Geist_Mono } from "next/font/google";
import "./globals.css";
import { ConsentBanner } from "@/components/ConsentBanner";
import { RegionProvider } from "@/components/RegionProvider";
import { RegionSwitcher } from "@/components/RegionSwitcher";
import { SearchBar } from "@/components/SearchBar";

const geistSans = Geist({
  variable: "--font-geist-sans",
  subsets: ["latin"],
});

const geistMono = Geist_Mono({
  variable: "--font-geist-mono",
  subsets: ["latin"],
});

const SITE_URL = process.env.NEXT_PUBLIC_SITE_URL ?? "http://localhost:3000";

export const metadata: Metadata = {
  // Makes every relative canonical and Open Graph URL in child pages resolve
  // to an absolute one. Without it Next emits relative canonicals, which
  // crawlers may resolve against the wrong host.
  metadataBase: new URL(SITE_URL),
  title: {
    default: "The Book Saver — compare book prices",
    template: "%s | The Book Saver",
  },
  description:
    "Compare book prices across merchants in Ireland and the UK. Find the cheapest offer and track price drops.",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html
      lang="en"
      className={`${geistSans.variable} ${geistMono.variable} h-full antialiased`}
    >
      <body className="min-h-full flex flex-col">
        {/*
          Wraps everything so prices anywhere in the tree can convert. The
          provider holds no server state and renders nothing itself, so the
          server output stays identical for every visitor and pages remain
          cacheable.
        */}
        <RegionProvider>
          <header className="border-b border-slate-200">
            <div className="mx-auto flex max-w-7xl flex-wrap items-center gap-x-6 gap-y-3 px-4 py-3 sm:px-6 lg:px-8">
              <Link href="/" className="text-lg font-semibold text-slate-900">
                The Book Saver
              </Link>

              {/* Present on every page, so search is always one action away. */}
              <div className="order-3 w-full sm:order-2 sm:w-auto sm:flex-1 sm:max-w-md">
                <SearchBar />
              </div>

              <nav className="order-2 flex items-center gap-4 text-sm sm:order-3">
                <Link href="/search" className="text-slate-700 hover:underline">
                  Browse
                </Link>
                <Link href="/deals" className="text-slate-700 hover:underline">
                  Deals
                </Link>
              </nav>

              <div className="order-4">
                <RegionSwitcher />
              </div>
            </div>
          </header>

          {children}
        </RegionProvider>

        {/*
          Rendered on every page. The component itself decides whether to
          appear, from a cookie read after hydration, so the server output is
          identical for all visitors and stays cacheable.
        */}
        <ConsentBanner />
      </body>
    </html>
  );
}
