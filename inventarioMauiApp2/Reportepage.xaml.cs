using inventarioMauiApp2.Services;
using Microsoft.Data.SqlClient;
using System.Collections.ObjectModel;

namespace inventarioMauiApp2;

[QueryProperty(nameof(CadenaConexion), "CadenaConexion")]
public partial class ReportePage : ContentPage
{
    private string _cadenaConexion = string.Empty;

    public string CadenaConexion
    {
        set
        {
            _cadenaConexion = Uri.UnescapeDataString(value ?? "");
        }
    }

    public ObservableCollection<CategoriaResumenModel> ResumenCategorias { get; set; } = new();

    public ObservableCollection<ReporteProductoItem> ProductosReporte { get; set; } = new();

    public ReportePage()
    {
        InitializeComponent();

        LblServidorActivo.Text = "Reporte conectado a SQL Server";

        CvCategoriasResumen.ItemsSource = ResumenCategorias;
        CvReporteProductos.ItemsSource = ProductosReporte;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (!string.IsNullOrWhiteSpace(_cadenaConexion))
        {
            await CargarDashboardAsync();
        }
    }

    // ACTUALIZAR DASHBOARD
    private async void OnActualizarReporteClicked(object? sender, EventArgs e)
    {
        await CargarDashboardAsync();
    }

    // GENERAR REPORTE PDF
    private async void OnImprimirPdfClicked(object? sender, EventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_cadenaConexion))
            {
                await DisplayAlertAsync(
                    "Sin conexión",
                    "No se encontró la conexión con SQL Server.",
                    "Aceptar");

                return;
            }

            // Copiar los datos del Dashboard
            var productos = ProductosReporte.ToList();
            var categorias = ResumenCategorias.ToList();

            if (productos.Count == 0)
            {
                await DisplayAlertAsync(
                    "Sin datos",
                    "Primero actualiza el Dashboard para cargar los productos.",
                    "Aceptar");

                return;
            }

            // Obtener servidor y base de datos
            var conexion = new SqlConnectionStringBuilder(_cadenaConexion);

            string servidor = conexion.DataSource;
            string baseDatos = conexion.InitialCatalog;

            // Calcular indicadores
            decimal valorTotal = productos.Sum(p => p.ValorTotal);
            int totalUnidades = productos.Sum(p => p.Stock);
            int totalProductos = productos.Count;
            int productosCriticos = productos.Count(p => p.Stock <= 5);

            // Generar y abrir PDF
            string rutaPdf = await ReportePdfService.GenerarYVisualizarPdfAsync(
                servidor,
                baseDatos,
                valorTotal,
                totalUnidades,
                totalProductos,
                productosCriticos,
                categorias,
                productos);

            await DisplayAlertAsync(
                "Reporte generado",
                "El PDF se ha generado correctamente.\n\n" + rutaPdf,
                "Aceptar");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Error al generar PDF",
                "No se pudo generar el reporte:\n\n" + ex.Message,
                "Aceptar");
        }
    }

    // CARGAR INFORMACIÓN DESDE SQL SERVER
    private async Task CargarDashboardAsync()
    {
        try
        {
            var listaTemporal = new List<ReporteProductoItem>();

            using SqlConnection conn = new(_cadenaConexion);
            await conn.OpenAsync();

            string query = @"
                SELECT ProductoID, CodigoBarras, Producto, CategoriaID,
                       Categoria, Precio, Stock, ValorInventario, EstadoStock
                FROM vw_ReporteInventario
                ORDER BY Stock DESC, ValorInventario DESC;";

            using SqlCommand cmd = new(query, conn);
            using SqlDataReader reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                listaTemporal.Add(new ReporteProductoItem
                {
                    ProductoID = reader.GetInt32(0),
                    CodigoBarras = reader.GetString(1),
                    Nombre = reader.GetString(2),
                    CategoriaID = reader.GetInt32(3),
                    CategoriaNombre = reader.GetString(4),
                    Precio = reader.GetDecimal(5),
                    Stock = reader.GetInt32(6),
                    ValorTotal = reader.GetDecimal(7),
                    EstadoStock = reader.GetString(8)
                });
            }

            // INDICADORES PRINCIPALES
            decimal valorTotal = listaTemporal.Sum(x => x.ValorTotal);
            int totalUnidades = listaTemporal.Sum(x => x.Stock);
            int totalProductos = listaTemporal.Count;
            int productosCriticos = listaTemporal.Count(x => x.Stock <= 5);

            LblValorTotal.Text = $"RD$ {valorTotal:N2}";
            LblTotalUnidades.Text = $"{totalUnidades:N0} uds";
            LblTotalProductos.Text = totalProductos.ToString();
            LblStockBajo.Text = $"{productosCriticos} críticos";

            // RESUMEN POR CATEGORÍAS
            ResumenCategorias.Clear();

            var grupos = listaTemporal
                .GroupBy(p => p.CategoriaNombre)
                .Select(g => new
                {
                    Categoria = g.Key,
                    Valor = g.Sum(x => x.ValorTotal),
                    Unidades = g.Sum(x => x.Stock),
                    CantidadProductos = g.Count()
                })
                .OrderByDescending(x => x.Valor)
                .ToList();

            foreach (var grupo in grupos)
            {
                double porcentaje = valorTotal > 0
                    ? (double)(grupo.Valor / valorTotal)
                    : 0;

                ResumenCategorias.Add(new CategoriaResumenModel
                {
                    CategoriaNombre = grupo.Categoria,
                    ValorTotal = grupo.Valor,
                    Porcentaje = porcentaje,
                    ValorFormateado = $"RD$ {grupo.Valor:N2} ({porcentaje:P0})",
                    DetalleItems = $"{grupo.CantidadProductos} productos • {grupo.Unidades} unidades en stock"
                });
            }

            // PRODUCTOS CON SEMÁFORO
            ProductosReporte.Clear();

            foreach (var producto in listaTemporal)
            {
                ProductosReporte.Add(producto);
            }
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Error al generar reporte",
                "No se pudo cargar el Dashboard: " + ex.Message,
                "Aceptar");
        }
    }
}

// MODELO PARA EL RESUMEN DE CATEGORÍAS
public class CategoriaResumenModel
{
    public string CategoriaNombre { get; set; } = string.Empty;

    public decimal ValorTotal { get; set; }

    public double Porcentaje { get; set; }

    public string ValorFormateado { get; set; } = string.Empty;

    public string DetalleItems { get; set; } = string.Empty;
}

// MODELO PARA LOS PRODUCTOS DEL REPORTE
public class ReporteProductoItem
{
    public int ProductoID { get; set; }

    public string CodigoBarras { get; set; } = string.Empty;

    public string Nombre { get; set; } = string.Empty;

    public int CategoriaID { get; set; }

    public string CategoriaNombre { get; set; } = string.Empty;

    public decimal Precio { get; set; }

    public int Stock { get; set; }

    public decimal ValorTotal { get; set; }

    public string EstadoStock { get; set; } = string.Empty;

    public string CalculoDetalle =>
        $"{Stock} uds × RD$ {Precio:N2}";

    public string ValorTotalFormateado =>
        $"RD$ {ValorTotal:N2}";

    // SEMÁFORO DE INVENTARIO
    public string SemaforoIcono =>
        Stock == 0 ? "🔴" :
        Stock <= 5 ? "🟡" : "🟢";

    public string TextoEstado =>
        Stock == 0 ? "🔴 AGOTADO" :
        Stock <= 5 ? "🟡 STOCK BAJO" :
        "🟢 ÓPTIMO";

    public Color ColorEstadoFondo =>
        Stock == 0
            ? Color.FromArgb("#450A0A")
            : Stock <= 5
                ? Color.FromArgb("#451A03")
                : Color.FromArgb("#064E3B");

    public Color ColorEstadoTexto =>
        Stock == 0
            ? Color.FromArgb("#EF4444")
            : Stock <= 5
                ? Color.FromArgb("#F59E0B")
                : Color.FromArgb("#10B981");

    public Color ColorEstadoBorde =>
        Stock == 0
            ? Color.FromArgb("#EF4444")
            : Stock <= 5
                ? Color.FromArgb("#F59E0B")
                : Color.FromArgb("#10B981");
}