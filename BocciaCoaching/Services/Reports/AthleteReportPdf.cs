using System.Reflection;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BocciaCoaching.Services.Reports
{
    /// <summary>
    /// ES: Dibuja el informe PDF del atleta siguiendo una plantilla (los componentes, en su orden).
    /// Usa el mismo lenguaje visual de los informes que la app ya generaba (stats_pdf_builder):
    /// logo horizontal arriba con doble línea azul, títulos con barra lateral, KPIs en tarjetas,
    /// tablas con encabezado oscuro y filas cebra, y pie con numeración.
    /// </summary>
    public static class AthleteReportPdf
    {
        // Colores de marca (los mismos del generador de la app).
        private const string Primary = "#477D9E";
        private const string Dark = "#2F536A";
        private const string Secondary = "#A9D9DB";
        private const string Cream = "#F2F7ED";
        private const string Text = "#2C3A4B";
        private const string Muted = "#6D7580";
        private const string Line = "#DADEE3";
        private const string RowAlt = "#F4F6F9";
        private const string Good = "#1C7A3A";
        private const string Warning = "#DA821E";
        private const string Bad = "#C8191C";

        private static readonly string[] Months = { "ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic" };

        /// <summary>ES: Logo horizontal azul, embebido en el ensamblado (el mismo de la app).</summary>
        private static readonly Lazy<SvgImage?> Logo = new(() =>
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                var name = asm.GetManifestResourceNames()
                    .FirstOrDefault(n => n.EndsWith("logo-horizontal-azul.svg", StringComparison.OrdinalIgnoreCase));
                if (name == null) return null;
                using var stream = asm.GetManifestResourceStream(name)!;
                using var reader = new StreamReader(stream);
                return SvgImage.FromText(reader.ReadToEnd());
            }
            catch
            {
                return null;
            }
        });

        public static byte[] Generate(ReportTemplateDto template, AthleteReportData data)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.MarginHorizontal(38);
                    page.MarginVertical(30);
                    page.DefaultTextStyle(x => x.FontSize(9).FontColor(Text));

                    // ── Cabecera de todas las páginas: logo + título y doble línea de marca ──
                    page.Header().Column(header =>
                    {
                        header.Item().Row(row =>
                        {
                            if (Logo.Value is { } logo)
                                row.ConstantItem(96).AlignMiddle().Svg(logo);
                            else
                                row.ConstantItem(96).AlignMiddle().Text("Boccia Coaching").FontSize(11).Bold().FontColor(Dark);
                            row.RelativeItem().AlignRight().AlignMiddle().Column(c =>
                            {
                                c.Item().AlignRight().Text("Informe del atleta").FontSize(10).Bold().FontColor(Dark);
                                c.Item().AlignRight().Text(data.AthleteName).FontSize(8.5f).FontColor(Muted);
                            });
                        });
                        header.Item().PaddingTop(8).Height(2.2f).Background(Primary);
                        header.Item().Height(1.2f).Background(Secondary);
                        header.Item().Height(10);
                    });

                    page.Content().Column(column =>
                    {
                        column.Spacing(4);
                        foreach (var component in template.Components)
                            Render(column, component, data);
                    });

                    // ── Pie: marca, fecha de generación y numeración ──
                    page.Footer().PaddingTop(8).BorderTop(0.8f).BorderColor(Line).PaddingTop(6).Row(row =>
                    {
                        row.AutoItem().Text("Boccia Coaching").FontSize(8).Bold().FontColor(Primary);
                        row.AutoItem().Text($"  ·  Generado el {Date(data.GeneratedAt)}").FontSize(8).FontColor(Muted);
                        row.RelativeItem().AlignRight().Text(t =>
                        {
                            t.Span("Página ").FontSize(8).FontColor(Muted);
                            t.CurrentPageNumber().FontSize(8).FontColor(Muted);
                            t.Span(" de ").FontSize(8).FontColor(Muted);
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
                case "strength": KindSummary(column, c, d, "strength", "Control de fuerza"); break;
                case "direction": KindSummary(column, c, d, "direction", "Control de dirección"); break;
                case "saremas": KindSummary(column, c, d, "saremas", "Evaluación SAREMAS+"); break;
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
            column.Item().PaddingTop(2).Background(Cream).BorderLeft(3).BorderColor(Primary).Padding(14).Column(col =>
            {
                col.Item().Text(c.Title ?? "Informe del atleta").FontSize(17).Bold().FontColor(Dark);
                col.Item().PaddingTop(3).Text(d.AthleteName).FontSize(12).FontColor(Text);
                col.Item().PaddingTop(2).Text($"Periodo: del {Date(d.From)} al {Date(d.To)}").FontSize(8.5f).FontColor(Muted);
            });
        }

        private static void Athlete(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            SectionTitle(column, c.Title ?? "Perfil del deportista");
            column.Item().Border(0.8f).BorderColor(Line).Padding(10).Row(row =>
            {
                void Cell(string label, string value)
                {
                    row.RelativeItem().Column(cc =>
                    {
                        cc.Item().Text(label.ToUpperInvariant()).FontSize(6.8f).FontColor(Muted).LetterSpacing(0.08f);
                        cc.Item().PaddingTop(2).Text(value).FontSize(9.5f).Bold().FontColor(Dark);
                    });
                }

                Cell("Categoría", d.Category ?? "—");
                Cell("Edad", d.Age is { } a ? $"{a} años" : "—");
                Cell("Equipos", d.Teams.Count == 0 ? "—" : string.Join(", ", d.Teams));
                Cell("Entrenador", d.Coaches.Count == 0 ? "—" : string.Join(", ", d.Coaches));
            });
        }

        private static void Kpis(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            var percents = d.Evaluations.Where(e => e.Percent != null).Select(e => e.Percent!.Value).ToList();
            SectionTitle(column, c.Title ?? "Resumen del periodo");
            column.Item().Row(row =>
            {
                Kpi(row, d.Evaluations.Count.ToString(), "Evaluaciones");
                row.ConstantItem(6);
                Kpi(row, percents.Count == 0 ? "—" : $"{percents.Average():0.#}%", "Promedio general");
                row.ConstantItem(6);
                Kpi(row, percents.Count == 0 ? "—" : $"{percents.Max():0.#}%", "Mejor resultado");
                row.ConstantItem(6);
                Kpi(row, d.SessionsCompleted.ToString(), "Sesiones completadas");
                row.ConstantItem(6);
                Kpi(row, d.WellnessCount.ToString(), "Registros de bienestar");
            });
        }

        private static void Evolution(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            var rows = d.Evaluations.Take(c.Limit ?? 15).ToList();
            SectionTitle(column, c.Title ?? "Evaluaciones del periodo");
            if (rows.Count == 0)
            {
                Empty(column, "Sin evaluaciones en el periodo.");
                return;
            }
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(1.5f);
                    cols.RelativeColumn(2.2f);
                    cols.RelativeColumn(2.2f);
                    cols.RelativeColumn(1f);
                    cols.RelativeColumn(1.1f);
                    cols.RelativeColumn(2.6f);
                });
                table.Header(h =>
                {
                    foreach (var title in new[] { "Fecha", "Evaluación", "Equipo", "Lanz.", "Puntos", "Resultado" })
                        h.Cell().Background(Dark).PaddingHorizontal(5).PaddingVertical(4)
                            .Text(title).FontSize(8).Bold().FontColor(Colors.White);
                });
                var i = 0;
                foreach (var e in rows)
                {
                    var bg = i++ % 2 == 1 ? RowAlt : "#FFFFFF";
                    table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(4).Text(Date(e.Date)).FontSize(8);
                    table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(4).Text(KindName(e.Kind)).FontSize(8);
                    table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(4).Text(e.TeamName ?? "—").FontSize(8);
                    table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(4).Text(e.Throws.ToString()).FontSize(8);
                    table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(4).Text(e.Points.ToString()).FontSize(8);
                    table.Cell().Background(bg).PaddingHorizontal(5).PaddingVertical(3).Element(x => Bar(x, e.Percent));
                }
            });
        }

        private static void KindSummary(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d, string kind, string name)
        {
            var rows = d.OfKind(kind).ToList();
            var percents = rows.Where(e => e.Percent != null).Select(e => e.Percent!.Value).ToList();
            SectionTitle(column, c.Title ?? name);
            if (rows.Count == 0)
            {
                Empty(column, "Sin evaluaciones de este tipo en el periodo.");
                return;
            }
            column.Item().Row(row =>
            {
                Kpi(row, rows.Count.ToString(), rows.Count == 1 ? "Evaluación" : "Evaluaciones");
                row.ConstantItem(6);
                Kpi(row, percents.Count == 0 ? "—" : $"{percents.Average():0.#}%", "Promedio");
                row.ConstantItem(6);
                Kpi(row, percents.Count == 0 ? "—" : $"{percents.Max():0.#}%", "Mejor");
                row.ConstantItem(6);
                Kpi(row, Date(rows.First().Date), "Última evaluación");
            });
            if (percents.Count > 1)
            {
                // Tendencia: primera vs última (en orden cronológico).
                var first = rows.Last().Percent;
                var last = rows.First().Percent;
                if (first is { } f && last is { } l)
                {
                    var delta = l - f;
                    var (word, color) = delta >= 1 ? ("mejoró", Good) : delta <= -1 ? ("bajó", Warning) : ("se mantuvo", Muted);
                    column.Item().PaddingTop(2).Text(t =>
                    {
                        t.Span("Tendencia del periodo: ").FontSize(8).FontColor(Muted);
                        t.Span($"{word} {Math.Abs(delta):0.#} puntos").FontSize(8).Bold().FontColor(color);
                        t.Span($" (de {f:0.#}% a {l:0.#}%).").FontSize(8).FontColor(Muted);
                    });
                }
            }
        }

        private static void Wellness(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            SectionTitle(column, c.Title ?? "Bienestar diario");
            if (d.WellnessCount == 0)
            {
                Empty(column, "Sin registros de bienestar en el periodo.");
                return;
            }
            column.Item().Text($"{d.WellnessCount} registros diarios · escala de 1 (pésimo) a 5 (excelente).").FontSize(8).FontColor(Muted);
            column.Item().PaddingTop(4).Border(0.8f).BorderColor(Line).Padding(10).Column(col =>
            {
                void Item(string label, double? value)
                {
                    col.Item().PaddingVertical(2).Row(row =>
                    {
                        row.ConstantItem(86).AlignMiddle().Text(label).FontSize(8.5f).FontColor(Text);
                        var v = value ?? 0;
                        var color = v >= 4 ? Good : v >= 2.5 ? Primary : Bad;
                        row.RelativeItem().AlignMiddle().Height(7).Row(bar =>
                        {
                            var filled = (float)Math.Clamp(v / 5 * 100, 0, 100);
                            if (filled > 0) bar.RelativeItem(filled).Background(color);
                            if (filled < 100) bar.RelativeItem(100 - filled).Background("#E7EBF0");
                        });
                        row.ConstantItem(30).AlignRight().AlignMiddle()
                            .Text(value is { } x ? x.ToString("0.0") : "—").FontSize(9).Bold().FontColor(Dark);
                    });
                }

                Item("Sueño", d.WellnessSleep);
                Item("Estrés", d.WellnessStress);
                Item("Fatiga", d.WellnessFatigue);
                Item("Dolor muscular", d.WellnessMusclePain);
                Item("Ánimo", d.WellnessMood);
            });
        }

        private static void Training(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            SectionTitle(column, c.Title ?? "Entrenamientos");
            var total = d.SessionsCompleted + d.SessionsScheduled + d.SessionsCancelled;
            if (total == 0)
            {
                Empty(column, "Sin sesiones en el periodo.");
                return;
            }
            column.Item().Row(row =>
            {
                Kpi(row, d.SessionsCompleted.ToString(), "Completadas");
                row.ConstantItem(6);
                Kpi(row, d.SessionsScheduled.ToString(), "Programadas");
                row.ConstantItem(6);
                Kpi(row, d.SessionsCancelled.ToString(), "Canceladas");
                row.ConstantItem(6);
                Kpi(row, $"{d.SessionsCompleted * 100.0 / total:0.#}%", "Cumplimiento");
            });
        }

        private static void Achievements(ColumnDescriptor column, ReportComponentDto c, AthleteReportData d)
        {
            var rows = d.Achievements.Take(c.Limit ?? 10).ToList();
            SectionTitle(column, c.Title ?? "Palmarés");
            if (rows.Count == 0)
            {
                Empty(column, "Sin torneos registrados en el periodo.");
                return;
            }
            var i = 0;
            foreach (var a in rows)
            {
                var bg = i++ % 2 == 1 ? RowAlt : "#FFFFFF";
                column.Item().Background(bg).PaddingHorizontal(5).PaddingVertical(4).Row(row =>
                {
                    row.ConstantItem(64).Text(Date(a.Date)).FontSize(8).FontColor(Muted);
                    row.RelativeItem().Text($"{a.Tournament}{(a.Location is { Length: > 0 } l ? $" · {l}" : "")}").FontSize(8.5f);
                    row.ConstantItem(90).AlignRight().Text(Medal(a.Medal, a.Position)).FontSize(8.5f).Bold().FontColor(Dark);
                });
            }
        }

        private static void Notes(ColumnDescriptor column, ReportComponentDto c)
        {
            SectionTitle(column, c.Title ?? "Notas");
            column.Item().Background(Cream).Padding(10)
                .Text(string.IsNullOrWhiteSpace(c.Text) ? "—" : c.Text!).FontSize(8.5f).LineHeight(1.4f).FontColor(Text);
        }

        private static void Signature(ColumnDescriptor column, ReportComponentDto c)
        {
            column.Item().PaddingTop(34).Row(row =>
            {
                void Box(string label)
                {
                    row.RelativeItem().Column(cc =>
                    {
                        cc.Item().BorderTop(0.9f).BorderColor(Muted).PaddingTop(4)
                            .AlignCenter().Text(label).FontSize(8.5f).FontColor(Muted);
                    });
                }

                Box(c.Title ?? "Entrenador");
                row.ConstantItem(46);
                Box("Recibe");
            });
        }

        // ── Piezas comunes (el estilo de los informes de la app) ──────

        /// <summary>ES: Título con la barra lateral azul, como _sectionTitle del generador de la app.</summary>
        private static void SectionTitle(ColumnDescriptor column, string title) =>
            column.Item().PaddingTop(10).PaddingBottom(6).BorderLeft(3).BorderColor(Primary).PaddingLeft(8)
                .Text(title).FontSize(12.5f).Bold().FontColor(Dark);

        /// <summary>ES: Tarjeta KPI: valor grande oscuro y etiqueta pequeña gris.</summary>
        private static void Kpi(RowDescriptor row, string value, string label) =>
            row.RelativeItem().Border(0.8f).BorderColor(Line).PaddingHorizontal(8).PaddingVertical(7).Column(cc =>
            {
                cc.Item().Text(value).FontSize(12.5f).Bold().FontColor(Dark);
                cc.Item().PaddingTop(2).Text(label).FontSize(7.2f).FontColor(Muted);
            });

        private static void Empty(ColumnDescriptor column, string text) =>
            column.Item().Text(text).FontSize(8.5f).FontColor(Muted);

        /// <summary>ES: Barra de porcentaje (verde ≥70, ámbar ≥50, rojo &lt;50) con el número al lado.</summary>
        private static void Bar(IContainer container, double? percent)
        {
            if (percent is not { } p)
            {
                container.Text("—").FontSize(8).FontColor(Muted);
                return;
            }
            var color = p >= 70 ? Good : p >= 50 ? Warning : Bad;
            var filled = Math.Clamp((float)p, 0f, 100f);
            container.Row(row =>
            {
                row.RelativeItem().AlignMiddle().Height(6).Row(bar =>
                {
                    if (filled > 0) bar.RelativeItem(filled).Background(color);
                    if (filled < 100) bar.RelativeItem(100 - filled).Background("#E7EBF0");
                });
                row.ConstantItem(34).AlignRight().AlignMiddle().Text($"{p:0.#}%").FontSize(8).Bold().FontColor(color);
            });
        }

        private static string Date(DateTime d) => $"{d.Day} {Months[d.Month - 1]} {d.Year}";

        private static string KindName(string kind) => kind switch
        {
            "strength" => "Fuerza",
            "direction" => "Dirección",
            "saremas" => "SAREMAS+",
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
