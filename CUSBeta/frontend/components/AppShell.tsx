"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { clearSession, getCurrentUser } from "@/lib/session";

export function AppShell({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const user = typeof window !== "undefined" ? getCurrentUser() : null;

  function logout() {
    clearSession();
    router.push("/login");
  }

  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="brand">
          <span className="brandMark">CUS</span>
          <span>Salud Digital</span>
        </div>
        <nav className="nav">
          <Link href="/dashboard">Panel</Link>
          <Link href="/patients">Pacientes</Link>
          <Link href="/cus/new">Nueva ficha</Link>
        </nav>
        <div className="sidebarFooter">
          <div>
            <strong>{user?.displayName ?? "Usuario"}</strong>
            <span>{user?.email}</span>
          </div>
          <button className="ghostButton" onClick={logout}>
            Salir
          </button>
        </div>
      </aside>
      <main className="main">{children}</main>
    </div>
  );
}
