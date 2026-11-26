using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace inventarioMauiApp2.Services;

public static class ReportePdfService
{
    public static async Task<string> GenerarYVisualizarPdfAsync(
        string serverIp,
        string baseDatos,
        decimal valorTotal,
        int totalUnidades,
        int totalProductos,
        int productosCriticos,
        IEnumerable<CategoriaResumenModel> categorias,
        IEnumerable<ReporteProductoItem> productos)
    {
        try
        {
            QuestPDF.Settings.License = LicenseType.Community;
            QuestPDF.Settings.UseSystemFonts = true;
            QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
        }
        catch { }

        var categoriasLista = categorias.ToList();
        var productosLista = productos.ToList();

        string outputDir = FileSystem.CacheDirectory;
        string fileName = $"Reporte_Inventario_{DateTime.Now:yyyyMMdd_HHmmssfff}.pdf";
        string filePath = Path.Combine(outputDir, fileName);

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(20);
                page.DefaultTextStyle(x => x.FontFamily("Lato").FontColor("#1E293B").FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("SISTEMA DE GESTIÓN DE INVENTARIO")
                                .Bold().FontSize(15).FontColor("#0284C7");
                            c.Item().Text("REPORTE EJECUTIVO Y AUDITORÍA DE STOCK")
                                .Bold().FontSize(11).FontColor("#1E293B");
                            c.Item().Text($"Base de Datos: {baseDatos} • Servidor: {serverIp}")
                                .FontSize(9).FontColor("#64748B");
                        });

                        row.ConstantItem(180).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Fecha: {DateTime.Now:dd/MM/yyyy}").FontSize(8);
                            c.Item().Text($"Hora: {DateTime.Now:hh:mm:ss tt}").FontSize(8);
                            c.Item().Text("Vista: vw_ReporteInventario").FontSize(8).FontColor("#8B5CF6").Bold();
                        });
                    });

                    col.Item().PaddingVertical(10).Row(row =>
                    {
                        // Tarjeta 1: VALOR TOTAL
                        row.RelativeItem().Border(1).BorderColor("#CBD5E1").Background("#F8FAFC").Padding(8).Column(c =>
                        {
                            c.Item().Text("VALOR TOTAL").FontSize(8).FontColor("#64748B").Bold();
                            c.Item().Text($"RD$ {valorTotal:N2}").FontSize(12).FontColor("#0284C7").Bold();
                            c.Item().Text("Capital inventariado").FontSize(7).FontColor("#94A3B8");
                        });

                        // Tarjeta 2: STOCK FÍSICO
                        row.RelativeItem().Border(1).BorderColor("#CBD5E1").Background("#F8FAFC").Padding(8).Column(c =>
                        {
                            c.Item().Text("STOCK FÍSICO").FontSize(8).FontColor("#64748B").Bold();
                            c.Item().Text($"{totalUnidades:N0} uds").FontSize(12).FontColor("#16A34A").Bold();
                            c.Item().Text("Unidades disponibles").FontSize(7).FontColor("#94A3B8");
                        });

                        // Tarjeta 3: VARIEDAD SKUs
                        row.RelativeItem().Border(1).BorderColor("#CBD5E1").Background("#F8FAFC").Padding(8).Column(c =>
                        {
                            c.Item().Text("VARIEDAD SKUs").FontSize(8).FontColor("#64748B").Bold();
                            c.Item().Text($"{totalProductos} artículos").FontSize(12).FontColor("#1E293B").Bold();
                            c.Item().Text("Productos registrados").FontSize(7).FontColor("#94A3B8");
                        });

                        // Tarjeta 4: ALERTAS SEMÁFORO
                        row.RelativeItem().Border(1).BorderColor("#CBD5E1").Background("#F8FAFC").Padding(8).Column(c =>
                        {
                            c.Item().Text("ALERTAS SEMÁFORO").FontSize(8).FontColor("#64748B").Bold();
                            c.Item().Text($"{productosCriticos} críticos").FontSize(12).FontColor("#DC2626").Bold();
                            c.Item().Text("Agotados o hasta 5 uds").FontSize(7).FontColor("#94A3B8");
                        });
                    });
                });

                page.Content().Column(col =>
                {
                    // Tabla Resumen de Categorías
                    col.Item().PaddingTop(5).Text("Resumen por Categoría").Bold().FontSize(10).FontColor("#1E293B");
                    col.Item().PaddingTop(4).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(4);
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(1);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background("#1E293B").Padding(4).Text("Categoría").FontColor("#FFFFFF").Bold();
                            header.Cell().Background("#1E293B").Padding(4).Text("Productos y Stock").FontColor("#FFFFFF").Bold();
                            header.Cell().Background("#1E293B").Padding(4).AlignRight().Text("Valor (RD$)").FontColor("#FFFFFF").Bold();
                            header.Cell().Background("#1E293B").Padding(4).AlignRight().Text("%").FontColor("#FFFFFF").Bold();
                        });

                        for (int i = 0; i < categoriasLista.Count; i++)
                        {
                            var cat = categoriasLista[i];
                            string bg = i % 2 == 0 ? "#FFFFFF" : "#F8FAFC";

                            table.Cell().Background(bg).Padding(4).Text(cat.CategoriaNombre);
                            table.Cell().Background(bg).Padding(4).Text(cat.DetalleItems);
                            table.Cell().Background(bg).Padding(4).AlignRight().Text($"RD$ {cat.ValorTotal:N2}");
                            table.Cell().Background(bg).Padding(4).AlignRight().Text(cat.Porcentaje.ToString("P1"));
                        }
                    });

                    // Tabla Detalle de Productos
                    col.Item().PaddingTop(12).Text("Detalle de Productos e Inventario").Bold().FontSize(10).FontColor("#1E293B");
                    col.Item().PaddingTop(4).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(20);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(1.5f);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(2);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background("#0F172A").Padding(4).Text("#").FontColor("#FFFFFF").Bold();
                            header.Cell().Background("#0F172A").Padding(4).Text("Código").FontColor("#FFFFFF").Bold();
                            header.Cell().Background("#0F172A").Padding(4).Text("Producto").FontColor("#FFFFFF").Bold();
                            header.Cell().Background("#0F172A").Padding(4).Text("Categoría").FontColor("#FFFFFF").Bold();
                            header.Cell().Background("#0F172A").Padding(4).AlignRight().Text("Precio").FontColor("#FFFFFF").Bold();
                            header.Cell().Background("#0F172A").Padding(4).AlignRight().Text("Stock").FontColor("#FFFFFF").Bold();
                            header.Cell().Background("#0F172A").Padding(4).AlignRight().Text("Valor").FontColor("#FFFFFF").Bold();
                            header.Cell().Background("#0F172A").Padding(4).AlignCenter().Text("Estado").FontColor("#FFFFFF").Bold();
                        });

                        for (int i = 0; i < productosLista.Count; i++)
                        {
                            var p = productosLista[i];
                            string bg = i % 2 == 0 ? "#FFFFFF" : "#F8FAFC";

                            string estadoTexto = p.Stock == 0 ? "AGOTADO" : p.Stock <= 5 ? "BAJO" : "ÓPTIMO";
                            string estadoColor = p.Stock == 0 ? "#DC2626" : p.Stock <= 5 ? "#D97706" : "#16A34A";

                            table.Cell().Background(bg).Padding(3).Text((i + 1).ToString());
                            table.Cell().Background(bg).Padding(3).Text(p.CodigoBarras);
                            table.Cell().Background(bg).Padding(3).Text(p.Nombre);
                            table.Cell().Background(bg).Padding(3).Text(p.CategoriaNombre);
                            table.Cell().Background(bg).Padding(3).AlignRight().Text($"RD$ {p.Precio:N2}");
                            table.Cell().Background(bg).Padding(3).AlignRight().Text(p.Stock.ToString());
                            table.Cell().Background(bg).Padding(3).AlignRight().Text($"RD$ {p.ValorTotal:N2}");
                            table.Cell().Background(bg).Padding(3).AlignCenter().Text(estadoTexto).Bold().FontColor(estadoColor);
                        }
                    });
                });

                page.Footer().Column(col =>
                {
                    col.Item().LineHorizontal(1).LineColor("#CBD5E1");
                    col.Item().PaddingTop(4).Row(row =>
                    {
                        row.RelativeItem().Text("InventarioMauiApp1 • Reporte desde SQL Server")
                            .FontSize(8).FontColor("#64748B");
                        row.RelativeItem().AlignRight().Text(x =>
                        {
                            x.Span("Página ");
                            x.CurrentPageNumber();
                            x.Span(" de ");
                            x.TotalPages();
                        });
                    });
                });
            });
        });

        document.GeneratePdf(filePath);
        await AbrirPdfParaImpresionAsync(filePath);
        return filePath;
    }

    private static async Task AbrirPdfParaImpresionAsync(string filePath)
    {
        await Launcher.Default.OpenAsync(new OpenFileRequest("Reporte de Inventario", new ReadOnlyFile(filePath)));
    }
}
