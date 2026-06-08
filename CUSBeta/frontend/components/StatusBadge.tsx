import type { CusForm } from "@/types/api";

const labels: Record<CusForm["status"], string> = {
  Draft: "Borrador",
  Completed: "Completa",
  PdfGenerated: "PDF generado",
  Sent: "Enviada",
  Cancelled: "Cancelada"
};

export function StatusBadge({ status }: { status: CusForm["status"] }) {
  return <span className={`badge badge-${status}`}>{labels[status]}</span>;
}
