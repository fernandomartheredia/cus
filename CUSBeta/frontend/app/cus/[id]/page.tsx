"use client";

import { FormEvent, useEffect, useState } from "react";
import { useParams } from "next/navigation";
import { AppShell } from "@/components/AppShell";
import { AuthGate } from "@/components/AuthGate";
import { StatusBadge } from "@/components/StatusBadge";
import { apiFetch, downloadPdf } from "@/lib/api";
import type { CusForm } from "@/types/api";

type WhatsappResponse = {
  shareUrl: string;
  secureLink: string;
  expiresAt: string;
};

type EmailResponse = {
  status: string;
  deliveryEventId?: string | null;
  secureLink?: string | null;
};

export default function CusDetailPage() {
  const params = useParams<{ id: string }>();
  const id = params.id;
  const [form, setForm] = useState<CusForm | null>(null);
  const [email, setEmail] = useState("");
  const [phone, setPhone] = useState("");
  const [sendMode, setSendMode] = useState("SecureLink");
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  async function load() {
    const result = await apiFetch<CusForm>(`/api/cus-forms/${id}`);
    setForm(result);
  }

  useEffect(() => {
    load().catch((err) => setError(err instanceof Error ? err.message : "No se pudo cargar la ficha."));
  }, [id]);

  async function runAction(action: () => Promise<void>) {
    setLoading(true);
    setError(null);
    setMessage(null);
    try {
      await action();
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : "No se pudo completar la accion.");
    } finally {
      setLoading(false);
    }
  }

  async function complete() {
    await apiFetch<CusForm>(`/api/cus-forms/${id}/complete`, { method: "POST" });
    setMessage("Ficha completada.");
  }

  async function generatePdf() {
    await apiFetch(`/api/cus-forms/${id}/generate-pdf`, { method: "POST" });
    setMessage("PDF generado.");
  }

  async function sendEmail(event: FormEvent) {
    event.preventDefault();
    await runAction(async () => {
      const response = await apiFetch<EmailResponse>(`/api/cus-forms/${id}/send-email`, {
        method: "POST",
        body: JSON.stringify({
          to: email,
          sendMode,
          subject: "Ficha CUS"
        })
      });
      setMessage(response.secureLink ? `Email enviado con enlace: ${response.secureLink}` : "Email enviado con adjunto.");
    });
  }

  async function shareWhatsapp(event: FormEvent) {
    event.preventDefault();
    await runAction(async () => {
      const response = await apiFetch<WhatsappResponse>(`/api/cus-forms/${id}/share-whatsapp`, {
        method: "POST",
        body: JSON.stringify({ phone })
      });
      setMessage(`Enlace seguro creado: ${response.secureLink}`);
      window.open(response.shareUrl, "_blank", "noopener,noreferrer");
    });
  }

  if (!form) {
    return (
      <AuthGate>
        <AppShell>
          <div className="loading">Cargando ficha...</div>
        </AppShell>
      </AuthGate>
    );
  }

  return (
    <AuthGate>
      <AppShell>
        <div className="pageHeader">
          <div>
            <h1>Ficha CUS</h1>
            <p>Identificador {form.id}</p>
          </div>
          <StatusBadge status={form.status} />
        </div>

        {error && <div className="error" style={{ marginBottom: 18 }}>{error}</div>}
        {message && <div className="notice" style={{ marginBottom: 18 }}>{message}</div>}

        <section className="panel" style={{ marginBottom: 22 }}>
          <dl>
            <div className="keyValue">
              <dt>Paciente</dt>
              <dd>{form.patientId}</dd>
            </div>
            <div className="keyValue">
              <dt>Fecha de emision</dt>
              <dd>{form.issueDate}</dd>
            </div>
            <div className="keyValue">
              <dt>Valida hasta</dt>
              <dd>{form.validUntil ?? "-"}</dd>
            </div>
            <div className="keyValue">
              <dt>Aptitud</dt>
              <dd>{form.aptitudeStatus}</dd>
            </div>
            <div className="keyValue">
              <dt>Observaciones</dt>
              <dd>{form.observations ?? "-"}</dd>
            </div>
            <div className="keyValue">
              <dt>PDF</dt>
              <dd>{form.latestPdf ? `${form.latestPdf.fileName} - v${form.latestPdf.version}` : "Pendiente"}</dd>
            </div>
          </dl>
        </section>

        <section className="panel grid" style={{ marginBottom: 22 }}>
          <h2>Datos clinicos</h2>
          <div className="grid two">
            {Object.entries(form.clinicalData).map(([key, value]) => (
              <div className="keyValue" key={key}>
                <dt>{key}</dt>
                <dd>{formatValue(value)}</dd>
              </div>
            ))}
          </div>
        </section>

        <section className="panel grid" style={{ marginBottom: 22 }}>
          <h2>Documento</h2>
          <div className="buttonRow">
            <button className="secondaryButton" disabled={loading || form.status !== "Draft"} onClick={() => runAction(complete)}>
              Completar
            </button>
            <button className="primaryButton" disabled={loading || form.status === "Draft"} onClick={() => runAction(generatePdf)}>
              Generar PDF
            </button>
            <button className="ghostButton" disabled={loading || !form.latestPdf} onClick={() => runAction(() => downloadPdf(id))}>
              Descargar PDF
            </button>
          </div>
        </section>

        <div className="grid two">
          <section className="panel">
            <h2>Email</h2>
            <form className="grid" onSubmit={sendEmail}>
              <div className="field">
                <label>Destinatario</label>
                <input type="email" value={email} onChange={(event) => setEmail(event.target.value)} required />
              </div>
              <div className="field">
                <label>Modo</label>
                <select value={sendMode} onChange={(event) => setSendMode(event.target.value)}>
                  <option value="SecureLink">Enlace seguro</option>
                  <option value="Attachment">PDF adjunto</option>
                </select>
              </div>
              <button className="primaryButton" disabled={loading || !form.latestPdf}>
                Enviar email
              </button>
            </form>
          </section>

          <section className="panel">
            <h2>WhatsApp</h2>
            <form className="grid" onSubmit={shareWhatsapp}>
              <div className="field">
                <label>Telefono</label>
                <input value={phone} onChange={(event) => setPhone(event.target.value)} placeholder="549..." required />
              </div>
              <button className="primaryButton" disabled={loading || !form.latestPdf}>
                Compartir
              </button>
            </form>
          </section>
        </div>
      </AppShell>
    </AuthGate>
  );
}

function formatValue(value: unknown) {
  if (value === true) {
    return "Si";
  }

  if (value === false) {
    return "No";
  }

  if (value === null || value === undefined || value === "") {
    return "-";
  }

  if (typeof value === "object") {
    return JSON.stringify(value);
  }

  return String(value);
}
