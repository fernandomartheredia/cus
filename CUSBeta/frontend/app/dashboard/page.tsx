"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { AppShell } from "@/components/AppShell";
import { AuthGate } from "@/components/AuthGate";
import { apiFetch } from "@/lib/api";
import type { Patient } from "@/types/api";

export default function DashboardPage() {
  const [patients, setPatients] = useState<Patient[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    apiFetch<Patient[]>("/api/patients")
      .then(setPatients)
      .catch((err) => setError(err instanceof Error ? err.message : "Error al cargar pacientes."));
  }, []);

  return (
    <AuthGate>
      <AppShell>
        <div className="pageHeader">
          <div>
            <h1>Panel operativo</h1>
            <p>Carga y emision de fichas CUS para atencion diaria.</p>
          </div>
          <div className="buttonRow">
            <Link className="secondaryButton" href="/patients">
              Nuevo paciente
            </Link>
            <Link className="primaryButton" href="/cus/new">
              Nueva ficha
            </Link>
          </div>
        </div>

        {error && <div className="error">{error}</div>}

        <section className="grid three" style={{ marginBottom: 22 }}>
          <div className="metric">
            <span>Pacientes recientes</span>
            <strong>{patients.length}</strong>
          </div>
          <div className="metric">
            <span>PDF</span>
            <strong>Backend</strong>
          </div>
          <div className="metric">
            <span>Canales</span>
            <strong>Email / WhatsApp</strong>
          </div>
        </section>

        <section className="panel">
          <div className="pageHeader">
            <div>
              <h1>Pacientes</h1>
              <p>Ultimos registros cargados.</p>
            </div>
          </div>
          <table className="table">
            <thead>
              <tr>
                <th>Paciente</th>
                <th>DNI</th>
                <th>Nacimiento</th>
                <th>Contacto</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              {patients.map((patient) => (
                <tr key={patient.id}>
                  <td>
                    {patient.lastName}, {patient.firstName}
                  </td>
                  <td>{patient.dni ?? "-"}</td>
                  <td>{patient.birthDate}</td>
                  <td>{patient.email ?? patient.phone ?? "-"}</td>
                  <td>
                    <Link className="ghostButton" href={`/cus/new?patientId=${patient.id}`}>
                      Ficha CUS
                    </Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      </AppShell>
    </AuthGate>
  );
}
