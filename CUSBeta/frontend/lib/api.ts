"use client";

import { clearSession, getAccessToken } from "@/lib/session";

const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5087";
const AUTH_PATHS = new Set(["/api/auth/bootstrap-status", "/api/auth/bootstrap", "/api/auth/login", "/api/auth/refresh"]);

export class ApiError extends Error {
  status: number;
  details: unknown;

  constructor(message: string, status: number, details: unknown) {
    super(message);
    this.status = status;
    this.details = details;
  }
}

export async function apiFetch<T>(path: string, options: RequestInit = {}): Promise<T> {
  const token = getAccessToken();
  const headers = new Headers(options.headers);
  const isFormData = options.body instanceof FormData;
  const isAuthPath = AUTH_PATHS.has(path);

  if (!token && !isAuthPath) {
    clearSession();
    if (typeof window !== "undefined") {
      window.location.replace("/login");
    }

    throw new ApiError("Sesion requerida.", 401, null);
  }

  if (!isFormData && !headers.has("Content-Type") && options.body) {
    headers.set("Content-Type", "application/json");
  }

  if (token) {
    headers.set("Authorization", `Bearer ${token}`);
  }

  const response = await fetch(`${API_URL}${path}`, {
    ...options,
    headers,
    cache: "no-store"
  });

  if (!response.ok) {
    const body = await response.json().catch(() => null);
    if (response.status === 401 && !isAuthPath) {
      clearSession();
      if (typeof window !== "undefined") {
        window.location.replace("/login");
      }
    }

    const message =
      (body && typeof body === "object" && "title" in body && String(body.title)) ||
      `HTTP ${response.status}`;
    throw new ApiError(message, response.status, body);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export async function downloadPdf(cusFormId: string) {
  const token = getAccessToken();
  const response = await fetch(`${API_URL}/api/cus-forms/${cusFormId}/pdf`, {
    headers: token ? { Authorization: `Bearer ${token}` } : undefined
  });

  if (!response.ok) {
    throw new ApiError("No se pudo descargar el PDF", response.status, await response.text());
  }

  const disposition = response.headers.get("Content-Disposition") ?? "";
  const match = /filename="?([^"]+)"?/i.exec(disposition);
  const fileName = match?.[1] ?? `ficha-cus-${cusFormId}.pdf`;
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(url);
}
