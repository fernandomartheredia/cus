"use client";

import { FormEvent, MouseEvent, Suspense, useEffect, useMemo, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { AppShell } from "@/components/AppShell";
import { AuthGate } from "@/components/AuthGate";
import { apiFetch } from "@/lib/api";
import type { CusForm, Patient } from "@/types/api";

type ClinicalForm = {
  weightKg: string;
  heightCm: string;
  bloodPressure: string;
  vaccinationComplete: boolean;
  physicalExam: string;
  vision: string;
  hearing: string;
  dental: string;
  cardiovascular: string;
  respiratory: string;
  neurological: string;
  osteoarticular: string;
  allergies: string;
  medication: string;
};

const today = new Date().toISOString().slice(0, 10);

const emptyClinical: ClinicalForm = {
  weightKg: "",
  heightCm: "",
  bloodPressure: "",
  vaccinationComplete: true,
  physicalExam: "Sin particularidades",
  vision: "",
  hearing: "",
  dental: "",
  cardiovascular: "",
  respiratory: "",
  neurological: "",
  osteoarticular: "",
  allergies: "",
  medication: ""
};

export default function NewCusPage() {
  return (
    <Suspense fallback={<div className="loading">Cargando formulario...</div>}>
      <NewCusContent />
    </Suspense>
  );
}

function NewCusContent() {
  const router = useRouter();
  const search = useSearchParams();
  const [patients, setPatients] = useState<Patient[]>([]);
  const [patientId, setPatientId] = useState(search.get("patientId") ?? "");
  const [issueDate, setIssueDate] = useState(today);
  const [validUntil, setValidUntil] = useState("");
  const [aptitudeStatus, setAptitudeStatus] = useState("Apt");
  const [observations, setObservations] = useState("");
  const [clinical, setClinical] = useState<ClinicalForm>(emptyClinical);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const bmi = useMemo(() => {
    const weight = Number(clinical.weightKg);
    const height = Number(clinical.heightCm) / 100;
    if (!weight || !height) {
      return null;
    }

    return Number((weight / (height * height)).toFixed(1));
  }, [clinical.weightKg, clinical.heightCm]);

  useEffect(() => {
    apiFetch<Patient[]>("/api/patients")
      .then(setPatients)
      .catch((err) => setError(err instanceof Error ? err.message : "No se pudieron cargar pacientes."));
  }, []);

  function updateClinical<Key extends keyof ClinicalForm>(key: Key, value: ClinicalForm[Key]) {
    setClinical((current) => ({ ...current, [key]: value }));
  }

  async function submit(event: FormEvent | MouseEvent, complete: boolean) {
    event.preventDefault();
    setError(null);

    if (!patientId) {
      setError("Selecciona un paciente.");
      return;
    }

    if (!clinical.weightKg || !clinical.heightCm || !clinical.physicalExam) {
      setError("Peso, talla y examen fisico son obligatorios.");
      return;
    }

    setLoading(true);
    try {
      const clinicalData: Record<string, unknown> = {
        weightKg: Number(clinical.weightKg),
        heightCm: Number(clinical.heightCm),
        bmi,
        bloodPressure: clinical.bloodPressure,
        vaccinationComplete: clinical.vaccinationComplete,
        physicalExam: clinical.physicalExam,
        vision: clinical.vision,
        hearing: clinical.hearing,
        dental: clinical.dental,
        cardiovascular: clinical.cardiovascular,
        respiratory: clinical.respiratory,
        neurological: clinical.neurological,
        osteoarticular: clinical.osteoarticular,
        allergies: clinical.allergies,
        medication: clinical.medication
      };

      const form = await apiFetch<CusForm>("/api/cus-forms", {
        method: "POST",
        body: JSON.stringify({
          patientId,
          issueDate,
          validUntil: validUntil || null,
          clinicalData,
          observations,
          aptitudeStatus
        })
      });

      if (complete) {
        await apiFetch<CusForm>(`/api/cus-forms/${form.id}/complete`, { method: "POST" });
      }

      router.push(`/cus/${form.id}`);
    } catch (err) {
      setError(err instanceof Error ? err.message : "No se pudo guardar la ficha.");
    } finally {
      setLoading(false);
    }
  }

  return (
    <AuthGate>
      <AppShell>
        <div className="pageHeader">
          <div>
            <h1>Nueva ficha CUS</h1>
            <p>Formulario clinico versionado para generacion posterior del PDF.</p>
          </div>
        </div>

        {error && <div className="error" style={{ marginBottom: 18 }}>{error}</div>}

        <form className="grid" onSubmit={(event) => submit(event, false)}>
          <section className="panel grid">
            <h2>Paciente y vigencia</h2>
            <div className="grid three">
              <div className="field">
                <label>Paciente</label>
                <select value={patientId} onChange={(event) => setPatientId(event.target.value)} required>
                  <option value="">Seleccionar</option>
                  {patients.map((patient) => (
                    <option key={patient.id} value={patient.id}>
                      {patient.lastName}, {patient.firstName} {patient.dni ? `- DNI ${patient.dni}` : ""}
                    </option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label>Fecha de emision</label>
                <input type="date" value={issueDate} onChange={(event) => setIssueDate(event.target.value)} required />
              </div>
              <div className="field">
                <label>Valida hasta</label>
                <input type="date" value={validUntil} onChange={(event) => setValidUntil(event.target.value)} />
              </div>
            </div>
          </section>

          <section className="panel grid">
            <h2>Examen fisico</h2>
            <div className="grid three">
              <div className="field">
                <label>Peso kg</label>
                <input value={clinical.weightKg} onChange={(event) => updateClinical("weightKg", event.target.value)} required />
              </div>
              <div className="field">
                <label>Talla cm</label>
                <input value={clinical.heightCm} onChange={(event) => updateClinical("heightCm", event.target.value)} required />
              </div>
              <div className="field">
                <label>IMC</label>
                <input value={bmi ?? ""} readOnly />
              </div>
              <div className="field">
                <label>Presion arterial</label>
                <input value={clinical.bloodPressure} onChange={(event) => updateClinical("bloodPressure", event.target.value)} />
              </div>
              <div className="field">
                <label>Vacunacion completa</label>
                <select
                  value={clinical.vaccinationComplete ? "yes" : "no"}
                  onChange={(event) => updateClinical("vaccinationComplete", event.target.value === "yes")}
                >
                  <option value="yes">Si</option>
                  <option value="no">No</option>
                </select>
              </div>
              <div className="field">
                <label>Aptitud</label>
                <select value={aptitudeStatus} onChange={(event) => setAptitudeStatus(event.target.value)}>
                  <option value="Apt">Apto</option>
                  <option value="AptWithObservations">Apto con observaciones</option>
                  <option value="NotApt">No apto</option>
                  <option value="Pending">Pendiente</option>
                </select>
              </div>
            </div>

            <div className="field">
              <label>Examen fisico general</label>
              <textarea value={clinical.physicalExam} onChange={(event) => updateClinical("physicalExam", event.target.value)} required />
            </div>
          </section>

          <section className="panel grid">
            <h2>Evaluaciones por sistema</h2>
            <div className="grid two">
              <div className="field">
                <label>Vision</label>
                <input value={clinical.vision} onChange={(event) => updateClinical("vision", event.target.value)} />
              </div>
              <div className="field">
                <label>Audicion</label>
                <input value={clinical.hearing} onChange={(event) => updateClinical("hearing", event.target.value)} />
              </div>
              <div className="field">
                <label>Odontologia</label>
                <input value={clinical.dental} onChange={(event) => updateClinical("dental", event.target.value)} />
              </div>
              <div className="field">
                <label>Cardiovascular</label>
                <input value={clinical.cardiovascular} onChange={(event) => updateClinical("cardiovascular", event.target.value)} />
              </div>
              <div className="field">
                <label>Respiratorio</label>
                <input value={clinical.respiratory} onChange={(event) => updateClinical("respiratory", event.target.value)} />
              </div>
              <div className="field">
                <label>Neurologico</label>
                <input value={clinical.neurological} onChange={(event) => updateClinical("neurological", event.target.value)} />
              </div>
              <div className="field">
                <label>Osteoarticular</label>
                <input value={clinical.osteoarticular} onChange={(event) => updateClinical("osteoarticular", event.target.value)} />
              </div>
              <div className="field">
                <label>Alergias</label>
                <input value={clinical.allergies} onChange={(event) => updateClinical("allergies", event.target.value)} />
              </div>
            </div>
            <div className="field">
              <label>Medicacion habitual</label>
              <input value={clinical.medication} onChange={(event) => updateClinical("medication", event.target.value)} />
            </div>
            <div className="field">
              <label>Observaciones</label>
              <textarea value={observations} onChange={(event) => setObservations(event.target.value)} />
            </div>
          </section>

          <div className="buttonRow">
            <button className="secondaryButton" disabled={loading}>
              Guardar borrador
            </button>
            <button type="button" className="primaryButton" disabled={loading} onClick={(event) => submit(event, true)}>
              Guardar y completar
            </button>
          </div>
        </form>
      </AppShell>
    </AuthGate>
  );
}
