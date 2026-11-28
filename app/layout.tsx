import type { Metadata, Viewport } from "next";
import { Alegreya, Atkinson_Hyperlegible_Next } from "next/font/google";
import "./globals.css";

// Self-hosted at build time, so the offline student page has its fonts too.
const display = Alegreya({ variable: "--font-alegreya", subsets: ["latin"] });
const text = Atkinson_Hyperlegible_Next({ variable: "--font-atkinson", subsets: ["latin"] });

export const metadata: Metadata = {
  title: "Knowledge Empire",
  description: "Explore a syllabus as a fog-of-war map, with lecturer-approved questions and offline play.",
};

export const viewport: Viewport = {
  themeColor: "#1b2836",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="en" className={`${display.variable} ${text.variable} h-full antialiased`}>
      <body className="min-h-full flex flex-col">{children}</body>
    </html>
  );
}
