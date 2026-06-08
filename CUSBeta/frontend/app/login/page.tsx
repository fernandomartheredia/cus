"use client";

import { FormEvent, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { apiFetch, ApiError } from "@/lib/api";
import { saveSession } from "@/lib/session";
import type { TokenResponse } from "@/types/api";

type BootstrapStatus = {
  bootstrapAvailable: boolean;
};

export default function LoginPage() {
  const router = useRouter();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [bootstrapAvailable, setBootstrapAvailable] = useState(false);
  const [showBootstrap, setShowBootstrap] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const [bootstrap, setBootstrap] = useState({
    email: "",
    password: "",
    firstName: "",
    lastName: "",
    dni: "",
    licenseNumber: "",
    licenseProvince: "Argentina",
    specialty: "",
    phone: ""
  });

  useEffect(() => {
    apiFetch<BootstrapStatus>("/api/auth/bootstrap-status")
      .then((result) => setBootstrapAvailable(result.bootstrapAvailable))
      .catch(() => setBootstrapAvailable(false));
  }, []);

  async function submitLogin(event: FormEvent) {
    event.preventDefault();
    setLoading(true);
    setError(null);
    try {
      const response = await apiFetch<TokenResponse>("/api/auth/login", {
        method: "POST",
        body: JSON.stringify({ email, password })
      });
      saveSession(response);
      router.push("/dashboard");
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "No se pudo iniciar sesion.");
    } finally {
      setLoading(false);
    }
  }

  async function submitBootstrap(event: FormEvent) {
    event.preventDefault();
    setLoading(true);
    setError(null);
    try {
      const response = await apiFetch<TokenResponse>("/api/auth/bootstrap", {
        method: "POST",
        body: JSON.stringify(bootstrap)
      });
      saveSession(response);
      router.push("/dashboard");
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "No se pudo crear el primer usuario.");
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="loginPage">
      <section className="loginPanel">
        <div className="loginIntro">
          <span className="brandMark">CUS</span>
          <h1>Sistema CUS</h1>
          <p>Gestion digital segura para cargar fichas, generar PDF y compartir documentacion sanitaria con trazabilidad.</p>
          <div className="notice">
            Los accesos, descargas y envios quedan auditados en backend.
          </div>
        </div>

        <div className="loginForms">
          <form className="grid" onSubmit={submitLogin}>
            <div className="pageHeader">
              <div>
                <h1>Ingreso medico</h1>
                <p>Usa tu email institucional y contrasena.</p>
              </div>
            </div>

            {error && <div className="error">{error}</div>}

            <div className="field">
              <label>Email</label>
              <input type="email" value={email} onChange={(event) => setEmail(event.target.value)} required />
            </div>

            <div className="field">
              <label>Contrasena</label>
              <input type="password" value={password} onChange={(event) => setPassword(event.target.value)} required />
            </div>

            <div className="buttonRow">
              <button className="primaryButton" disabled={loading}>
                {loading ? "Procesando..." : "Ingresar"}
              </button>
              {bootstrapAvailable && (
                <button type="button" className="secondaryButton" onClick={() => setShowBootstrap((value) => !value)}>
                  Primer medico
                </button>
              )}
            </div>
          </form>

          {bootstrapAvailable && showBootstrap && (
            <form className="grid" onSubmit={submitBootstrap} style={{ marginTop: 28 }}>
              <h2>Crear primer administrador medico</h2>
              <div className="grid two">
                <div className="field">
                  <label>Email</label>
                  <input
                    type="email"
                    value={bootstrap.email}
                    onChange={(event) => setBootstrap({ ...bootstrap, email: event.target.value })}
                    required
                  />
                </div>
                <div className="field">
                  <label>Contrasena</label>
                  <input
                    type="password"
                    value={bootstrap.password}
                    onChange={(event) => setBootstrap({ ...bootstrap, password: event.target.value })}
                    minLength={10}
                    required
                  />
                </div>
                <div className="field">
                  <label>Nombre</label>
                  <input
                    value={bootstrap.firstName}
                    onChange={(event) => setBootstrap({ ...bootstrap, firstName: event.target.value })}
                    required
                  />
                </div>
                <div className="field">
                  <label>Apellido</label>
                  <input
                    value={bootstrap.lastName}
                    onChange={(event) => setBootstrap({ ...bootstrap, lastName: event.target.value })}
                    required
                  />
                </div>
                <div className="field">
                  <label>DNI</label>
                  <input value={bootstrap.dni} onChange={(event) => setBootstrap({ ...bootstrap, dni: event.target.value })} required />
                </div>
                <div className="field">
                  <label>Matricula</label>
                  <input
                    value={bootstrap.licenseNumber}
                    onChange={(event) => setBootstrap({ ...bootstrap, licenseNumber: event.target.value })}
                    required
                  />
                </div>
                <div className="field">
                  <label>Provincia matricula</label>
                  <input
                    value={bootstrap.licenseProvince}
                    onChange={(event) => setBootstrap({ ...bootstrap, licenseProvince: event.target.value })}
                    required
                  />
                </div>
                <div className="field">
                  <label>Especialidad</label>
                  <input value={bootstrap.specialty} onChange={(event) => setBootstrap({ ...bootstrap, specialty: event.target.value })} />
                </div>
              </div>
              <button className="primaryButton" disabled={loading}>
                Crear y entrar
              </button>
            </form>
          )}
        </div>
      </section>
    </div>
  );
}
