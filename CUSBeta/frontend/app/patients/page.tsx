"use client";

import Link from "next/link";
import { FormEvent, useEffect, useMemo, useState } from "react";
import { AppShell } from "@/components/AppShell";
import { AuthGate } from "@/components/AuthGate";
import { apiFetch } from "@/lib/api";
import type { Patient, PatientPayload } from "@/types/api";

const emptyPatient: PatientPayload = {
  dni: "",
  firstName: "",
  lastName: "",
  birthDate: "",
  sex: "M",
  birthPlace: "",
  address: "",
  city: "",
  province: "",
  phone: "",
  email: "",
  guardian: null
};

export default function PatientsPage() {
  const [patients, setPatients] = useState<Patient[]>([]);
  const [form, setForm] = useState<PatientPayload>(emptyPatient);
  const [query, setQuery] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [saved, setSaved] = useState<string | null>(null);

  const filteredPatients = useMemo(() => patients, [patients]);

  async function loadPatients(value = query) {
    const suffix = value ? `?query=${encodeURIComponent(value)}` : "";
    const result = await apiFetch<Patient[]>(`/api/patients${suffix}`);
    setPatients(result);
  }

  useEffect(() => {
    loadPatients("").catch((err) => setError(err instanceof Error ? err.message : "Error al cargar pacientes."));
  }, []);

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setSaved(null);

    if (!form.firstName.trim() || !form.lastName.trim() || !form.birthDate) {
      setError("Nombre, apellido y fecha de nacimiento son obligatorios.");
      return;
    }

    try {
      const patient = await apiFetch<Patient>("/api/patients", {
        method: "POST",
        body: JSON.stringify(form)
      });
      setSaved(`Paciente creado: ${patient.lastName}, ${patient.firstName}`);
      setForm(emptyPatient);
      await loadPatients("");
    } catch (err) {
      setError(err instanceof Error ? err.message : "No se pudo crear el paciente.");
    }
  }

  async function search(event: FormEvent) {
    event.preventDefault();
    setError(null);
    try {
      await loadPatients(query);
    } catch (err) {
      setError(err instanceof Error ? err.message : "No se pudo buscar.");
    }
  }

  return (
    <AuthGate>
      <AppShell>
        <div className="pageHeader">
          <div>
            <h1>Pacientes</h1>
            <p>Alta, busqueda y seleccion para ficha CUS.</p>
          </div>
          <Link className="primaryButton" href="/cus/new">
            Nueva ficha
          </Link>
        </div>

        <div className="grid two">
          <section className="panel">
            <h2>Alta de paciente</h2>
            {error && <div className="error">{error}</div>}
            {saved && <div className="notice">{saved}</div>}
            <form className="grid" onSubmit={submit}>
              <div className="grid two">
                <div className="field">
                  <label>DNI</label>
                  <input value={form.dni ?? ""} onChange={(event) => setForm({ ...form, dni: event.target.value })} />
                </div>
                <div className="field">
                  <label>Sexo</label>
                  <select value={form.sex} onChange={(event) => setForm({ ...form, sex: event.target.value })}>
                    <option value="M">Masculino</option>
                    <option value="F">Femenino</option>
                    <option value="X">X</option>
                  </select>
                </div>
                <div className="field">
                  <label>Nombre</label>
                  <input value={form.firstName} onChange={(event) => setForm({ ...form, firstName: event.target.value })} required />
                </div>
                <div className="field">
                  <label>Apellido</label>
                  <input value={form.lastName} onChange={(event) => setForm({ ...form, lastName: event.target.value })} required />
                </div>
                <div className="field">
                  <label>Fecha de nacimiento</label>
                  <input
                    type="date"
                    value={form.birthDate}
                    onChange={(event) => setForm({ ...form, birthDate: event.target.value })}
                    required
                  />
                </div>
                <div className="field">
                  <label>Lugar de nacimiento</label>
                  <input value={form.birthPlace ?? ""} onChange={(event) => setForm({ ...form, birthPlace: event.target.value })} />
                </div>
                <div className="field">
                  <label>Telefono</label>
                  <input value={form.phone ?? ""} onChange={(event) => setForm({ ...form, phone: event.target.value })} />
                </div>
                <div className="field">
                  <label>Email</label>
                  <input type="email" value={form.email ?? ""} onChange={(event) => setForm({ ...form, email: event.target.value })} />
                </div>
              </div>
              <div className="field">
                <label>Domicilio</label>
                <input value={form.address ?? ""} onChange={(event) => setForm({ ...form, address: event.target.value })} />
              </div>
              <div className="grid two">
                <div className="field">
                  <label>Ciudad</label>
                  <input value={form.city ?? ""} onChange={(event) => setForm({ ...form, city: event.target.value })} />
                </div>
                <div className="field">
                  <label>Provincia</label>
                  <input value={form.province ?? ""} onChange={(event) => setForm({ ...form, province: event.target.value })} />
                </div>
              </div>
              <button className="primaryButton">Crear paciente</button>
            </form>
          </section>

          <section className="panel">
            <form className="buttonRow" onSubmit={search} style={{ marginBottom: 18 }}>
              <div className="field" style={{ flex: 1 }}>
                <label>Buscar</label>
                <input value={query} onChange={(event) => setQuery(event.target.value)} placeholder="DNI, apellido o nombre" />
              </div>
              <button className="secondaryButton">Buscar</button>
            </form>
            <table className="table">
              <thead>
                <tr>
                  <th>Paciente</th>
                  <th>DNI</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {filteredPatients.map((patient) => (
                  <tr key={patient.id}>
                    <td>
                      {patient.lastName}, {patient.firstName}
                    </td>
                    <td>{patient.dni ?? "-"}</td>
                    <td>
                      <Link className="ghostButton" href={`/cus/new?patientId=${patient.id}`}>
                        Usar
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>
        </div>
      </AppShell>
    </AuthGate>
  );
}
