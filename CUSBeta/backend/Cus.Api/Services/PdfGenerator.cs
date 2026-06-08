using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Cus.Api.Services;

public sealed class PdfGenerator
{
    public byte[] Generate(CusPdfModel model)
    {
        var lines = new List<PdfLine>
        {
            new("CERTIFICADO UNICO DE SALUD", true),
            new($"Ficha: {model.FormId}", false),
            new($"Fecha de emision: {model.IssueDate:dd/MM/yyyy}", false),
            new(model.ValidUntil is null ? "Validez: no informada" : $"Validez hasta: {model.ValidUntil:dd/MM/yyyy}", false),
            new("", false),
            new("Datos del paciente", true),
            new($"Apellido y nombre: {model.PatientLastName}, {model.PatientFirstName}", false),
            new($"DNI: {model.PatientDni ?? "No informado"}", false),
            new($"Fecha de nacimiento: {model.PatientBirthDate:dd/MM/yyyy}", false),
            new($"Sexo: {model.PatientSex}", false),
            new($"Domicilio: {model.PatientAddress ?? "No informado"}", false),
            new("", false),
            new("Profesional interviniente", true),
            new($"Medico: {model.DoctorLastName}, {model.DoctorFirstName}", false),
            new($"Matricula: {model.DoctorLicenseNumber} - {model.DoctorLicenseProvince}", false),
            new($"Especialidad: {model.DoctorSpecialty ?? "No informada"}", false),
            new("", false),
            new("Evaluacion CUS", true)
        };

        foreach (var item in model.ClinicalData.OrderBy(x => x.Key))
        {
            lines.Add(new($"{Humanize(item.Key)}: {FormatJsonValue(item.Value)}", false));
        }

        lines.Add(new("", false));
        lines.Add(new("Resultado", true));
        lines.Add(new($"Aptitud: {HumanizeAptitude(model.AptitudeStatus)}", false));
        lines.Add(new($"Observaciones: {model.Observations ?? "Sin observaciones"}", false));
        lines.Add(new("", false));
        lines.Add(new("Firma y sello", true));
        lines.Add(new("Este documento fue generado digitalmente por el sistema CUS.", false));
        lines.Add(new("Verifique identidad, firma y sello profesional segun normativa institucional vigente.", false));
        lines.Add(new($"Hash documental: {model.DocumentHashPlaceholder}", false));

        return SimplePdfDocument.Create(lines);
    }

    public static string Sha256(byte[] content)
        => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    private static string FormatJsonValue(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.ToString(),
            JsonValueKind.True => "Si",
            JsonValueKind.False => "No",
            JsonValueKind.Null => "No informado",
            JsonValueKind.Array => string.Join(", ", value.EnumerateArray().Select(FormatJsonValue)),
            JsonValueKind.Object => string.Join("; ", value.EnumerateObject().Select(p => $"{Humanize(p.Name)}: {FormatJsonValue(p.Value)}")),
            _ => value.ToString()
        };
    }

    private static string HumanizeAptitude(string value)
        => value switch
        {
            "Apt" => "Apto",
            "AptWithObservations" => "Apto con observaciones",
            "NotApt" => "No apto",
            _ => "Pendiente"
        };

    private static string Humanize(string value)
    {
        var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["weightKg"] = "Peso (kg)",
            ["heightCm"] = "Talla (cm)",
            ["bmi"] = "IMC",
            ["bloodPressure"] = "Presion arterial",
            ["vaccinationComplete"] = "Vacunacion completa",
            ["physicalExam"] = "Examen fisico",
            ["vision"] = "Vision",
            ["hearing"] = "Audicion",
            ["dental"] = "Odontologia",
            ["cardiovascular"] = "Cardiovascular",
            ["respiratory"] = "Respiratorio",
            ["neurological"] = "Neurologico",
            ["osteoarticular"] = "Osteoarticular",
            ["allergies"] = "Alergias",
            ["medication"] = "Medicacion"
        };

        if (known.TryGetValue(value, out var label))
        {
            return label;
        }

        var builder = new StringBuilder();
        foreach (var ch in value)
        {
            if (char.IsUpper(ch) && builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(ch);
        }

        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(builder.ToString().Replace('_', ' '));
    }

    private sealed record PdfLine(string Text, bool Bold);

    private static class SimplePdfDocument
    {
        private const int PageWidth = 595;
        private const int PageHeight = 842;
        private const int MarginLeft = 44;
        private const int MarginTop = 58;
        private const int LineHeight = 16;
        private const int MaxChars = 92;

        public static byte[] Create(IReadOnlyList<PdfLine> lines)
        {
            var pages = Paginate(lines);
            var objects = new List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                "",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>"
            };

            var pageObjectIds = new List<int>();
            var contentObjectIds = new List<int>();

            foreach (var page in pages)
            {
                var pageObjectId = objects.Count + 1;
                var contentObjectId = objects.Count + 2;
                pageObjectIds.Add(pageObjectId);
                contentObjectIds.Add(contentObjectId);

                var content = RenderPage(page);
                objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageWidth} {PageHeight}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObjectId} 0 R >>");
                objects.Add($"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}\nendstream");
            }

            objects[1] = $"<< /Type /Pages /Count {pages.Count} /Kids [{string.Join(' ', pageObjectIds.Select(id => $"{id} 0 R"))}] >>";

            using var memory = new MemoryStream();
            using var writer = new StreamWriter(memory, Encoding.ASCII, leaveOpen: true);
            writer.NewLine = "\n";
            writer.WriteLine("%PDF-1.4");
            var offsets = new List<long> { 0 };

            for (var i = 0; i < objects.Count; i++)
            {
                writer.Flush();
                offsets.Add(memory.Position);
                writer.WriteLine($"{i + 1} 0 obj");
                writer.WriteLine(objects[i]);
                writer.WriteLine("endobj");
            }

            writer.Flush();
            var xrefOffset = memory.Position;
            writer.WriteLine("xref");
            writer.WriteLine($"0 {objects.Count + 1}");
            writer.WriteLine("0000000000 65535 f ");
            for (var i = 1; i < offsets.Count; i++)
            {
                writer.WriteLine($"{offsets[i]:0000000000} 00000 n ");
            }

            writer.WriteLine("trailer");
            writer.WriteLine($"<< /Size {objects.Count + 1} /Root 1 0 R >>");
            writer.WriteLine("startxref");
            writer.WriteLine(xrefOffset);
            writer.WriteLine("%%EOF");
            writer.Flush();
            return memory.ToArray();
        }

        private static List<List<PdfLine>> Paginate(IReadOnlyList<PdfLine> lines)
        {
            var pages = new List<List<PdfLine>>();
            var current = new List<PdfLine>();
            var remainingLines = 43;

            foreach (var line in lines.SelectMany(Wrap))
            {
                if (remainingLines <= 0)
                {
                    pages.Add(current);
                    current = [];
                    remainingLines = 43;
                }

                current.Add(line);
                remainingLines--;
            }

            if (current.Count > 0)
            {
                pages.Add(current);
            }

            return pages.Count == 0 ? [[]] : pages;
        }

        private static IEnumerable<PdfLine> Wrap(PdfLine line)
        {
            var clean = Clean(line.Text);
            if (clean.Length <= MaxChars)
            {
                yield return new PdfLine(clean, line.Bold);
                yield break;
            }

            var remaining = clean;
            while (remaining.Length > MaxChars)
            {
                var splitAt = remaining.LastIndexOf(' ', MaxChars);
                if (splitAt <= 0)
                {
                    splitAt = MaxChars;
                }

                yield return new PdfLine(remaining[..splitAt], line.Bold);
                remaining = remaining[splitAt..].TrimStart();
            }

            if (remaining.Length > 0)
            {
                yield return new PdfLine(remaining, line.Bold);
            }
        }

        private static string RenderPage(IReadOnlyList<PdfLine> lines)
        {
            var y = PageHeight - MarginTop;
            var sb = new StringBuilder();
            sb.AppendLine("q");
            sb.AppendLine("0.90 0.95 1 rg");
            sb.AppendLine("36 780 523 38 re f");
            sb.AppendLine("0.2 0.35 0.55 RG");
            sb.AppendLine("36 780 523 38 re S");
            sb.AppendLine("Q");
            sb.AppendLine("BT");
            sb.AppendLine("/F2 14 Tf");
            sb.AppendLine($"{MarginLeft} 795 Td (Sistema CUS - Documento sanitario digital) Tj");
            sb.AppendLine("ET");

            foreach (var line in lines)
            {
                var font = line.Bold ? "/F2 12 Tf" : "/F1 10 Tf";
                sb.AppendLine("BT");
                sb.AppendLine(font);
                sb.AppendLine($"1 0 0 1 {MarginLeft} {y} Tm ({Escape(line.Text)}) Tj");
                sb.AppendLine("ET");
                y -= line.Bold ? LineHeight + 3 : LineHeight;
            }

            sb.AppendLine("BT");
            sb.AppendLine("/F1 8 Tf");
            sb.AppendLine($"1 0 0 1 {MarginLeft} 28 Tm (Generado: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC) Tj");
            sb.AppendLine("ET");
            return sb.ToString();
        }

        private static string Clean(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "";
            }

            var normalized = value.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var ch in normalized)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (category != UnicodeCategory.NonSpacingMark && ch <= 127)
                {
                    sb.Append(ch);
                }
            }

            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static string Escape(string value)
            => value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    }
}

public sealed record CusPdfModel(
    string FormId,
    DateOnly IssueDate,
    DateOnly? ValidUntil,
    string PatientFirstName,
    string PatientLastName,
    string? PatientDni,
    DateOnly PatientBirthDate,
    string PatientSex,
    string? PatientAddress,
    string DoctorFirstName,
    string DoctorLastName,
    string DoctorLicenseNumber,
    string DoctorLicenseProvince,
    string? DoctorSpecialty,
    IReadOnlyDictionary<string, JsonElement> ClinicalData,
    string? Observations,
    string AptitudeStatus,
    string DocumentHashPlaceholder);
