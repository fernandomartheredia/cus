export type AuthUser = {
  id: string;
  email: string;
  role: string;
  doctorId?: string | null;
  displayName?: string | null;
};

export type TokenResponse = {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAt: string;
  user: AuthUser;
};

export type Patient = {
  id: string;
  dni?: string | null;
  firstName: string;
  lastName: string;
  birthDate: string;
  sex: string;
  birthPlace?: string | null;
  address?: string | null;
  city?: string | null;
  province?: string | null;
  phone?: string | null;
  email?: string | null;
  createdAt: string;
  updatedAt: string;
};

export type PatientPayload = {
  dni?: string;
  firstName: string;
  lastName: string;
  birthDate: string;
  sex: string;
  birthPlace?: string;
  address?: string;
  city?: string;
  province?: string;
  phone?: string;
  email?: string;
  guardian?: {
    firstName: string;
    lastName: string;
    dni?: string;
    relationship: string;
    phone?: string;
    email?: string;
  } | null;
};

export type CusForm = {
  id: string;
  templateId: string;
  patientId: string;
  doctorId: string;
  status: "Draft" | "Completed" | "PdfGenerated" | "Sent" | "Cancelled";
  issueDate: string;
  validUntil?: string | null;
  clinicalData: Record<string, unknown>;
  observations?: string | null;
  aptitudeStatus: "Pending" | "Apt" | "AptWithObservations" | "NotApt";
  createdAt: string;
  updatedAt: string;
  completedAt?: string | null;
  latestPdf?: PdfFile | null;
};

export type PdfFile = {
  id: string;
  cusFormId: string;
  fileName: string;
  sizeBytes: number;
  sha256Hash: string;
  version: number;
  generatedAt: string;
};
