using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BocciaCoaching.Services.Reports
{
    /// <summary>
    /// ES: Dibuja el informe PDF del atleta siguiendo una plantilla (los componentes, en su orden).
    /// El diseño es sobrio: encabezado azul de la marca, tarjetas con bordes suaves y tablas limpias.
    /// </summary>
    public static class AthleteReportPdf
    {
        private const string Brand = "#2F5D78";
        private const string BrandSoft = "#EAF3FD";
        private const string Line = "#E2E7EC";
        private const string Muted = "#5F6E7A";

        private static readonly string[] Months = { "ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic" };

        public static byte[] Generate(ReportTemplateDto template, AthleteReportData data)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(34);
                    page.DefaultTextStyle(x => x.FontSize(10).FontColor("#1E2A32"));
                    page.Content().Column(column =>
                    {
                        column.Spacing(14);
                        foreach (var component in template.Components)
                            Render(column, component, data);
                    });
                    page.Footer().PaddingTop(6).Row(row =>
                    {
                        row.RelativeItem().Text(t =>
                        {
                            t.Span("Boccia Coaching · informe generado el ").FontSize(8).FontColor(Muted);
                            t.Span(Date(data.GeneratedAt)).FontSize(8).FontColor(Muted);
                        });
                        row.ConstantItem(60).AlignRight().Text(t =>
                        {
                            t.CurrentPageNumber().FontSize(8).FontColor(Muted);
                            t.Span(" / ").FontSize(8).FontColor(Muted);
                            t.TotalPages().FontSize(8).FontColor(Muted);
                        });
                    });
                });
            });
            return document.GeneratePdf();
        }

        private static void Render(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            switch (c.Type)
            {
                case "cover": Cover(column, c, d); break;
                case "athlete": Athlete(column, c, d); break;
                case "kpis": Kpis(column, c, d); break;
                case "evolution": Evolution(column, c, d); break;
                case "strength": KindSummary(column, c, d, "strength", "Fuerza"); break;
                case "direction": KindSummary(column, c, d, "direction", "Dirección"); break;
                case "saremas": KindSummary(column, c, d, "saremas", "SAREMAS"); break;
                case "wellness": Wellness(column, c, d); break;
                case "training": Training(column, c, d); break;
                case "achievements": Achievements(column, c, d); break;
                case "notes": Notes(column, c); break;
                case "signature": Signature(column, c); break;
            }
        }

        // ── Componentes ───────────────────────────────────────────────

        private static void Cover(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            column.Item().Background(Brand).Padding(16).Column(col =>
            {
                col.Item().Text(c.Title ?? "Informe del atleta").FontSize(18).Bold().FontColor(Colors.White);
                col.Item().PaddingTop(4).Text(d.AthleteName).FontSize(13).FontColor(Colors.White);
                col.Item().PaddingTop(2).Text($"Del {Date(d.From)} al {Date(d.To)}").FontSize(9).FontColor("#CFE0EC");
            });
        }

        private static void Athlete(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            Section(column, c.Title ?? "Datos del atleta", body =>
            {
                body.Item().Row(row =>
                {
                    void Cell(string label, string value)
                    {
                        row.RelativeItem().Column(cc =>
                        {
                            cc.Item().Text(label).FontSize(8).FontColor(Muted);
                            cc.Item().Text(value).FontSize(10);
                        });
                    }

                    Cell("Categoría", d.Category ?? "—");
                    Cell("Edad", d.Age is { } a ? $"{a} años" : "—");
                    Cell("Equipos", d.Teams.Count == 0 ? "—" : string.Join(", ", d.Teams));
                    Cell("Entrenador", d.Coaches.Count == 0 ? "—" : string.Join(", ", d.Coaches));
                });
            });
        }

        private static void Kpis(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            var percents = d.Evaluations.Where(e => e.Percent != null).Select(e => e.Percent!.Value).ToList();
            Section(column, c.Title ?? "Indicadores del periodo", body =>
            {
                body.Item().Row(row =>
                {
                    void Kpi(string value, string label)
                    {
                        row.RelativeItem().Border(1).BorderColor(Line).Padding(10).Column(cc =>
                        {
                            cc.Item().AlignCenter().Text(value).FontSize(16).Bold().FontColor(Brand);
                            cc.Item().AlignCenter().Text(label).FontSize(8).FontColor(Muted);
                        });
                        row.ConstantItem(8);
                    }

                    Kpi(d.Evaluations.Count.ToString(), "Evaluaciones");
                    Kpi(percents.Count == 0 ? "—" : $"{percents.Average():0.#}%", "Promedio general");
                    Kpi(d.SessionsCompleted.ToString(), "Sesiones completadas");
                    Kpi(d.WellnessCount.ToString(), "Registros de bienestar");
                });
            });
        }

        private static void Evolution(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            var rows = d.Evaluations.Take(c.Limit ?? 15).ToList();
            Section(column, c.Title ?? "Evaluaciones del periodo", body =>
            {
                if (rows.Count == 0)
                {
                    Empty(body, "Sin evaluaciones en el periodo.");
                    return;
                }
                body.Item().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(64);
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(2);
                        cols.ConstantColumn(44);
                        cols.ConstantColumn(40);
                        cols.RelativeColumn(2);
                    });
                    table.Header(h =>
                    {
                        foreach (var title in new[] { "Fecha", "Prueba", "Equipo", "Lanz.", "Puntos", "Resultado" })
                            h.Cell().BorderBottom(1).BorderColor(Line).PaddingBottom(3)
                                .Text(title).FontSize(8).Bold().FontColor(Muted);
                    });
                    foreach (var e in rows)
                    {
                        table.Cell().PaddingVertical(3).Text(Date(e.Date)).FontSize(9);
                        table.Cell().PaddingVertical(3).Text(KindName(e.Kind)).FontSize(9);
                        table.Cell().PaddingVertical(3).Text(e.TeamName ?? "—").FontSize(9);
                        table.Cell().PaddingVertical(3).Text(e.Throws.ToString()).FontSize(9);
                        table.Cell().PaddingVertical(3).Text(e.Points.ToString()).FontSize(9);
                        table.Cell().PaddingVertical(3).Element(x => Bar(x, e.Percent));
                    }
                });
            });
        }

        private static void KindSummary(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d, string kind, string name)
        {
            var rows = d.OfKind(kind).ToList();
            var percents = rows.Where(e => e.Percent != null).Select(e => e.Percent!.Value).ToList();
            Section(column, c.Title ?? $"Resumen de {name}", body =>
            {
                if (rows.Count == 0)
                {
                    Empty(body, $"Sin evaluaciones de {name.ToLowerInvariant()} en el periodo.");
                    return;
                }
                body.Item().Row(row =>
                {
                    row.RelativeItem().Text($"{rows.Count} {(rows.Count == 1 ? "evaluación" : "evaluaciones")}").FontSize(9);
                    row.RelativeItem().Text(percents.Count == 0 ? "" : $"Promedio: {percents.Average():0.#}%").FontSize(9);
                    row.RelativeItem().Text(percents.Count == 0 ? "" : $"Mejor: {percents.Max():0.#}%").FontSize(9);
                    row.RelativeItem().Text($"Última: {Date(rows.First().Date)}").FontSize(9);
                });
                if (percents.Count > 0)
                    body.Item().PaddingTop(4).Element(x => Bar(x, percents.Average()));
            });
        }

        private static void Wellness(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            Section(column, c.Title ?? "Bienestar", body =>
            {
                if (d.WellnessCount == 0)
                {
                    Empty(body, "Sin registros de bienestar en el periodo.");
                    return;
                }
                body.Item().Text($"{d.WellnessCount} registros diarios (escala 1 a 5; 5 es mejor).").FontSize(8).FontColor(Muted);
                body.Item().PaddingTop(4).Row(row =>
                {
                    void Item(string label, double? value)
                    {
                        row.RelativeItem().Column(cc =>
                        {
                            cc.Item().Text(label).FontSize(8).FontColor(Muted);
                            cc.Item().Text(value is { } v ? v.ToString("0.0") : "—").FontSize(12).Bold()
                                .FontColor(value is { } x && x < 2.5 ? "#C8191C" : Brand);
                        });
                    }

                    Item("Sueño", d.WellnessSleep);
                    Item("Estrés", d.WellnessStress);
                    Item("Fatiga", d.WellnessFatigue);
                    Item("Dolor muscular", d.WellnessMusclePain);
                    Item("Ánimo", d.WellnessMood);
                });
            });
        }

        private static void Training(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            Section(column, c.Title ?? "Entrenamientos", body =>
            {
                var total = d.SessionsCompleted + d.SessionsScheduled + d.SessionsCancelled;
                if (total == 0)
                {
                    Empty(body, "Sin sesiones en el periodo.");
                    return;
                }
                body.Item().Row(row =>
                {
                    row.RelativeItem().Text($"Completadas: {d.SessionsCompleted}").FontSize(9);
                    row.RelativeItem().Text($"Programadas: {d.SessionsScheduled}").FontSize(9);
                    row.RelativeItem().Text($"Canceladas: {d.SessionsCancelled}").FontSize(9);
                    row.RelativeItem().Text($"Cumplimiento: {(d.SessionsCompleted * 100.0 / total):0.#}%").FontSize(9).Bold();
                });
            });
        }

        private static void Achievements(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            var rows = d.Achievements.Take(c.Limit ?? 10).ToList();
            Section(column, c.Title ?? "Logros", body =>
            {
                if (rows.Count == 0)
                {
                    Empty(body, "Sin torneos registrados en el periodo.");
                    return;
                }
                foreach (var a in rows)
                    body.Item().PaddingVertical(2).Row(row =>
                    {
                        row.ConstantItem(64).Text(Date(a.Date)).FontSize(9).FontColor(Muted);
                        row.RelativeItem().Text($"{a.Tournament}{(a.Location is { Length: > 0 } l ? $" · {l}" : "")}").FontSize(9);
                        row.ConstantItem(110).AlignRight().Text(Medal(a.Medal, a.Position)).FontSize(9).Bold().FontColor(Brand);
                    });
            });
        }

        private static void Notes(ColumnDescriptor column, ReportComponentDto c)
        {
            Section(column, c.Title ?? "Notas", body =>
            {
                body.Item().Text(string.IsNullOrWhiteSpace(c.Text) ? "—" : c.Text!).FontSize(9).LineHeight(1.35f);
            });
        }

        private static void Signature(ColumnDescriptor column, ReportComponentDto c)
        {
            column.Item().PaddingTop(26).Row(row =>
            {
                void Box(string label)
                {
                    row.RelativeItem().Column(cc =>
                    {
                        cc.Item().BorderTop(1).BorderColor("#9AA7B0").PaddingTop(4)
                            .AlignCenter().Text(label).FontSize(9).FontColor(Muted);
                    });
                    row.ConstantItem(40);
                }

                Box(c.Title ?? "Entrenador");
                Box("Recibe");
            });
        }

        // ── Piezas comunes ────────────────────────────────────────────

        private static void Section(ColumnDescriptor column, string title, Action<ColumnDescriptor> body)
        {
            column.Item().Border(1).BorderColor(Line).Column(col =>
            {
                col.Item().Background(BrandSoft).PaddingHorizontal(12).PaddingVertical(6)
                    .Text(title).FontSize(10).Bold().FontColor(Brand);
                col.Item().Padding(12).Column(body);
            });
        }

        private static void Empty(ColumnDescriptor body, string text) =>
            body.Item().Text(text).FontSize(9).FontColor(Muted);

        /// <summary>ES: Barra de porcentaje (verde ≥70, ámbar ≥50, rojo &lt;50) con el número al lado.</summary>
        private static void Bar(IContainer container, double? percent)
        {
            if (percent is not { } p)
            {
                container.Text("—").FontSize(9).FontColor(Muted);
                return;
            }
            var color = p >= 70 ? "#1C7A3A" : p >= 50 ? "#B96A00" : "#C8191C";
            var filled = Math.Clamp((float)p, 0f, 100f);
            container.Row(row =>
            {
                row.RelativeItem().AlignMiddle().Height(6).Row(bar =>
                {
                    if (filled > 0) bar.RelativeItem(filled).Background(color);
                    if (filled < 100) bar.RelativeItem(100 - filled).Background("#E4EAF0");
                });
                row.ConstantItem(34).AlignRight().Text($"{p:0.#}%").FontSize(9).Bold().FontColor(color);
            });
        }

        private static string Date(DateTime d) => $"{d.Day} {Months[d.Month - 1]} {d.Year}";

        private static string KindName(string kind) => kind switch
        {
            "strength" => "Fuerza",
            "direction" => "Dirección",
            "saremas" => "SAREMAS",
            _ => kind,
        };

        private static string Medal(string medal, int? position) => medal switch
        {
            "oro" => "Oro",
            "plata" => "Plata",
            "bronce" => "Bronce",
            _ => position is { } p ? $"Puesto {p}" : "Participación",
        };
    }
}
