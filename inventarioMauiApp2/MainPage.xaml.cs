using inventarioMauiApp2;
using Microsoft.Data.SqlClient;
using System.Collections.ObjectModel;

namespace inventarioMauiApp2;

public partial class MainPage : ContentPage
{
    private const string SqlUser = "yaleiny";
    private const string SqlPass = "pasiola26";
    private const string SqlDb = "InventarioDB1";
    private const int SqlPort = 1433;

    public ObservableCollection<CategoriaModel> Categorias { get; set; } = new();

    private readonly List<ProductoModel> _todosLosProductos = new();

    public ObservableCollection<ProductoModel> ProductosFiltrados { get; set; } = new();

    private int _productoEnEdicionId = 0;

    public MainPage()
    {
        InitializeComponent();
        PickerCategorias.ItemsSource = Categorias;
        CvProductos.ItemsSource = ProductosFiltrados;
    }

    private string ObtenerCadenaConexion()
    {
        string ip = TxtServerIp.Text?.Trim() ?? "10.0.0.15";

        return $"Server={ip},{SqlPort};Database={SqlDb};User Id={SqlUser};Password={SqlPass};TrustServerCertificate=True;Encrypt=False;Connect Timeout=5;";
    }

    // ABRIR DASHBOARD
    private async void OnAbrirReporteClicked(object? sender, EventArgs e)
    {
        try
        {
            string cadenaConexion = ObtenerCadenaConexion();

            await Shell.Current.GoToAsync($"{nameof(ReportePage)}?CadenaConexion={Uri.EscapeDataString(cadenaConexion)}");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "Aceptar");
        }
    }

    private async void OnProbarConexionClicked(object? sender, EventArgs e)
    {
        await CargarDatosIniciales();
    }

    private async Task CargarDatosIniciales()
    {
        try
        {
            await CargarCategorias();
            await CargarProductos();

            await DisplayAlertAsync(
                "Conexión exitosa",
                "Base de datos conectada correctamente.",
                "Aceptar");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Error de conexión",
                ex.Message,
                "Aceptar");
        }
    }

    // CARGAR CATEGORÍAS
    private async Task CargarCategorias()
    {
        Categorias.Clear();

        using SqlConnection conn = new(ObtenerCadenaConexion());
        await conn.OpenAsync();

        string query = "SELECT CategoriaID, Nombre, Descripcion FROM Categorias ORDER BY Nombre ASC";

        using SqlCommand cmd = new(query, conn);
        using SqlDataReader reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            Categorias.Add(new CategoriaModel
            {
                CategoriaID = reader.GetInt32(0),
                Nombre = reader.GetString(1),
                Descripcion = reader.IsDBNull(2) ? "" : reader.GetString(2)
            });
        }
    }

    // CARGAR PRODUCTOS
    private async Task CargarProductos()
    {
        _todosLosProductos.Clear();

        using SqlConnection conn = new(ObtenerCadenaConexion());
        await conn.OpenAsync();

        string query = @"
            SELECT p.ProductoID, p.CategoriaID, p.CodigoBarras,
                   p.Nombre, p.Precio, p.Stock, c.Nombre AS CategoriaNombre
            FROM Productos p
            INNER JOIN Categorias c ON p.CategoriaID = c.CategoriaID
            ORDER BY p.ProductoID DESC";

        using SqlCommand cmd = new(query, conn);
        using SqlDataReader reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            _todosLosProductos.Add(new ProductoModel
            {
                ProductoID = reader.GetInt32(0),
                CategoriaID = reader.GetInt32(1),
                CodigoBarras = reader.GetString(2),
                Nombre = reader.GetString(3),
                Precio = reader.GetDecimal(4),
                Stock = reader.GetInt32(5),
                CategoriaNombre = reader.GetString(6)
            });
        }

        FiltrarCatalogo(TxtBuscarGlobal?.Text);
    }

    // BÚSQUEDA
    private void OnBuscarGlobalTextChanged(object? sender, TextChangedEventArgs e)
    {
        FiltrarCatalogo(e.NewTextValue);
    }

    private void FiltrarCatalogo(string? filtro)
    {
        string criterio = (filtro ?? "").Trim().ToLower();

        var coincidentes = string.IsNullOrWhiteSpace(criterio)
            ? _todosLosProductos
            : _todosLosProductos.Where(p =>
                p.Nombre.ToLower().Contains(criterio) ||
                p.CodigoBarras.ToLower().Contains(criterio) ||
                p.CategoriaNombre.ToLower().Contains(criterio) ||
                p.CategoriaID.ToString() == criterio
            ).ToList();

        ProductosFiltrados.Clear();

        foreach (var prod in coincidentes)
        {
            ProductosFiltrados.Add(prod);
        }
    }

    // COMPROBAR CÓDIGO DUPLICADO
    private async Task<bool> ExisteCodigoBarrasAsync(
        string codigo, int idActual, SqlConnection conn)
    {
        string query = @"
            SELECT COUNT(1)
            FROM Productos
            WHERE CodigoBarras = @CodigoBarras
            AND ProductoID != @ProductoID";

        using SqlCommand cmd = new(query, conn);

        cmd.Parameters.AddWithValue("@CodigoBarras", codigo);
        cmd.Parameters.AddWithValue("@ProductoID", idActual);

        int count = Convert.ToInt32(await cmd.ExecuteScalarAsync());

        return count > 0;
    }

    // GUARDAR O ACTUALIZAR
    private async void OnGuardarClicked(object? sender, EventArgs e)
    {
        if (PickerCategorias.SelectedItem is not CategoriaModel catSeleccionada)
        {
            await DisplayAlertAsync("Validación",
                "Debe seleccionar una categoría.", "Aceptar");
            return;
        }

        string codigo = TxtCodigoBarras.Text?.Trim() ?? "";
        string nombre = TxtNombre.Text?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(codigo) ||
            string.IsNullOrWhiteSpace(nombre))
        {
            await DisplayAlertAsync("Campo requerido",
                "Complete el código de barras y el nombre.", "Aceptar");
            return;
        }

        if (!decimal.TryParse(TxtPrecio.Text, out decimal precio) || precio < 0)
        {
            await DisplayAlertAsync("Valor inválido",
                "Ingrese un precio válido.", "Aceptar");
            return;
        }

        if (!int.TryParse(TxtStock.Text, out int stock) || stock < 0)
        {
            await DisplayAlertAsync("Valor inválido",
                "Ingrese una cantidad de stock válida.", "Aceptar");
            return;
        }

        try
        {
            using SqlConnection conn = new(ObtenerCadenaConexion());
            await conn.OpenAsync();

            if (await ExisteCodigoBarrasAsync(codigo, _productoEnEdicionId, conn))
            {
                await DisplayAlertAsync("Código duplicado",
                    "Ese código de barras ya está registrado.", "Aceptar");
                return;
            }

            if (_productoEnEdicionId == 0)
            {
                string insertSql = @"
                    INSERT INTO Productos
                    (CategoriaID, CodigoBarras, Nombre, Precio, Stock)
                    VALUES
                    (@CategoriaID, @CodigoBarras, @Nombre, @Precio, @Stock)";

                using SqlCommand cmd = new(insertSql, conn);

                cmd.Parameters.AddWithValue("@CategoriaID", catSeleccionada.CategoriaID);
                cmd.Parameters.AddWithValue("@CodigoBarras", codigo);
                cmd.Parameters.AddWithValue("@Nombre", nombre);
                cmd.Parameters.AddWithValue("@Precio", precio);
                cmd.Parameters.AddWithValue("@Stock", stock);

                await cmd.ExecuteNonQueryAsync();

                await DisplayAlertAsync("Guardado",
                    "Producto registrado correctamente.", "Aceptar");
            }
            else
            {
                string updateSql = @"
                    UPDATE Productos
                    SET CategoriaID = @CategoriaID,
                        CodigoBarras = @CodigoBarras,
                        Nombre = @Nombre,
                        Precio = @Precio,
                        Stock = @Stock
                    WHERE ProductoID = @ProductoID";

                using SqlCommand cmd = new(updateSql, conn);

                cmd.Parameters.AddWithValue("@CategoriaID", catSeleccionada.CategoriaID);
                cmd.Parameters.AddWithValue("@CodigoBarras", codigo);
                cmd.Parameters.AddWithValue("@Nombre", nombre);
                cmd.Parameters.AddWithValue("@Precio", precio);
                cmd.Parameters.AddWithValue("@Stock", stock);
                cmd.Parameters.AddWithValue("@ProductoID", _productoEnEdicionId);

                await cmd.ExecuteNonQueryAsync();

                await DisplayAlertAsync("Actualizado",
                    "Producto actualizado correctamente.", "Aceptar");
            }

            LimpiarFormulario();
            await CargarProductos();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error SQL", ex.Message, "Aceptar");
        }
    }

    // EDITAR PRODUCTO
    private void OnEditarClicked(object? sender, EventArgs e)
    {
        if (sender is Button btn &&
            btn.CommandParameter is ProductoModel prod)
        {
            _productoEnEdicionId = prod.ProductoID;

            TxtCodigoBarras.Text = prod.CodigoBarras;
            TxtNombre.Text = prod.Nombre;
            TxtPrecio.Text = prod.Precio.ToString("0.00");
            TxtStock.Text = prod.Stock.ToString();

            PickerCategorias.SelectedItem =
                Categorias.FirstOrDefault(c =>
                    c.CategoriaID == prod.CategoriaID);

            LblModoFormulario.Text = $"Editando Producto #{prod.ProductoID}";
            BtnGuardar.Text = "Actualizar Cambios";
            BtnGuardar.BackgroundColor = Color.FromArgb("#F59E0B");
        }
    }

    // ELIMINAR PRODUCTO
    private async void OnEliminarClicked(object? sender, EventArgs e)
    {
        if (sender is Button btn &&
            btn.CommandParameter is int productoId)
        {
            var item = _todosLosProductos.FirstOrDefault(
                p => p.ProductoID == productoId);

            string nombreItem = item?.Nombre ?? $"ID {productoId}";

            bool confirmar = await DisplayAlertAsync(
                "Confirmar eliminación",
                $"¿Deseas eliminar '{nombreItem}'?",
                "Sí, eliminar",
                "Cancelar");

            if (!confirmar) return;

            try
            {
                using SqlConnection conn = new(ObtenerCadenaConexion());
                await conn.OpenAsync();

                string deleteSql =
                    "DELETE FROM Productos WHERE ProductoID = @ProductoID";

                using SqlCommand cmd = new(deleteSql, conn);
                cmd.Parameters.AddWithValue("@ProductoID", productoId);

                await cmd.ExecuteNonQueryAsync();

                await DisplayAlertAsync("Eliminado",
                    "Producto eliminado correctamente.", "Aceptar");

                if (_productoEnEdicionId == productoId)
                {
                    LimpiarFormulario();
                }

                await CargarProductos();
            }
            catch (Exception ex)
            {
                await DisplayAlertAsync("Error al eliminar",
                    ex.Message, "Aceptar");
            }
        }
    }

    // LIMPIAR FORMULARIO
    private void OnLimpiarClicked(object? sender, EventArgs e)
    {
        LimpiarFormulario();
    }

    private void LimpiarFormulario()
    {
        _productoEnEdicionId = 0;

        TxtCodigoBarras.Text = string.Empty;
        TxtNombre.Text = string.Empty;
        TxtPrecio.Text = string.Empty;
        TxtStock.Text = string.Empty;

        PickerCategorias.SelectedItem = null;

        LblModoFormulario.Text = "Nuevo Producto";
        LblModoFormulario.TextColor = Color.FromArgb("#94A3B8");

        BtnGuardar.Text = "Guardar";
        BtnGuardar.BackgroundColor = Color.FromArgb("#10B981");
    }
}

// MODELO DE CATEGORÍAS
public class CategoriaModel
{
    public int CategoriaID { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
}

// MODELO DE PRODUCTOS
public class ProductoModel
{
    public int ProductoID { get; set; }
    public int CategoriaID { get; set; }
    public string CodigoBarras { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public decimal Precio { get; set; }
    public int Stock { get; set; }
    public string CategoriaNombre { get; set; } = string.Empty;

    public string CategoriaDetalle =>
        $"Categoría: {CategoriaNombre} (ID: {CategoriaID})";
}