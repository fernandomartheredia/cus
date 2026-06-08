import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "CUS Salud Digital",
  description: "Carga, gestion y emision digital de fichas CUS"
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="es">
      <body>{children}</body>
    </html>
  );
}
